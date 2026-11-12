"""Run the opt-in, 50-user booking regression against isolated loopback Kestrel."""

import argparse
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
import http.client
import json
import math
import os
from pathlib import Path
import platform
import re
import subprocess
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid

from smoke_phase1_http import (
    ADMIN, REGISTER, TOKEN, HiddenInputs, create_event, post, request, require, showtime_fields, sign_in_admin,
)
from smoke_support import client, smoke_origin


USER_COUNT = 50
AUDIT_SQL = Path(__file__).with_name("stress_holds_audit.sql")


@dataclass
class Session:
    opener: urllib.request.OpenerDirector
    email: str
    token: str
    key: str


@dataclass
class Attempt:
    status: int | None
    elapsed: float
    body: dict
    error: str | None = None


def sql(psql, query, **variables):
    command = [psql, "-X", "-w", "-At", "-F", "|", "-h", "127.0.0.1", "-v", "ON_ERROR_STOP=1"]
    for name, value in variables.items():
        command.extend(("-v", f"{name}={value}"))
    env = dict(os.environ, PGHOSTADDR="127.0.0.1", PGOPTIONS="-c default_transaction_read_only=on",
               PGCLIENTENCODING="UTF8")
    result = subprocess.run([*command, "-f", "-"], input=query, encoding="utf-8", capture_output=True,
                            timeout=15, env=env, check=False)
    require(result.returncode == 0, "PostgreSQL audit query failed")
    return result.stdout.strip().splitlines()


def prepare_fixture(base, admin, run_id):
    form, _ = request(admin, base, ADMIN + "/create", 200)
    event_path, event_id = create_event(base, admin, form, {
        "Title": f"Stress Lab {run_id}", "Slug": f"stress-{run_id}", "Category": "Stress Lab",
        "Description": "EventSeat loopback fixture.",
    })
    form, _ = request(admin, base, event_path + "/showtimes/create", 200)
    fields, _ = showtime_fields(form)
    fields["SeatsJson"] = '[{"label":"A1","row":1,"column":1,"price":175000}]'
    post(admin, base, event_path + "/showtimes/save", 302, form, **fields)
    draft, _ = request(admin, base, event_path, 200)
    post(admin, base, event_path + "/publish", 302, draft)
    show_id = str(uuid.UUID(fields["Id"]))
    seats = json.loads(request(client(), base, f"/api/showtimes/{show_id}/seats", 200)[0])["seats"]
    require(len(seats) == 1 and seats[0]["status"] == "Available", "the fixture must have one available seat")
    return f"/Events/Details/{event_id}", show_id, str(uuid.UUID(seats[0]["id"]))


def register(base, public_path, email):
    user = client()
    password = f"Test!1{uuid.uuid4().hex}"
    form, _ = request(user, base, REGISTER, 200)
    post(user, base, REGISTER, 302, form, **{
        "Input.Email": email, "Input.Password": password, "Input.ConfirmPassword": password,
    })
    detail, _ = request(user, base, public_path, 200)
    token = HiddenInputs(detail).fields.get(TOKEN)
    require(token and 'id="seat-hold-form"' in detail, "a test User did not receive the booking form")
    return Session(user, email, token, str(uuid.uuid4()))


def compete(session, gate, base, payload):
    req = urllib.request.Request(base + "/api/holds", data=payload, method="POST", headers={
        "Content-Type": "application/json", "RequestVerificationToken": session.token, "Idempotency-Key": session.key,
    })
    gate.wait()
    start = time.perf_counter()
    status = None
    try:
        try:
            response = session.opener.open(req, timeout=30)
        except urllib.error.HTTPError as error:
            response = error
        with response:
            status = response.status
            raw = response.read()
        elapsed = time.perf_counter() - start
        body = json.loads(raw)
        return Attempt(status, elapsed, body) if isinstance(body, dict) else Attempt(status, elapsed, {}, "InvalidJson")
    except (OSError, ValueError, http.client.HTTPException) as error:
        cause = error.reason if isinstance(error, urllib.error.URLError) else error
        return Attempt(status, time.perf_counter() - start, {}, type(cause).__name__)


def summarize(attempts, duration):
    latency = sorted(attempt.elapsed * 1000 for attempt in attempts)
    codes = Counter()
    for attempt in attempts:
        code = attempt.body.get("code")
        if isinstance(code, str) and re.fullmatch(r"[A-Z0-9_]{1,64}", code):
            codes[code] += 1
    return {
        "requests": len(attempts),
        "statuses": dict(Counter(str(a.status) for a in attempts if a.status is not None)),
        "problem_codes": dict(codes),
        "errors": dict(Counter(a.error for a in attempts if a.error)),
        "http_5xx": sum(500 <= a.status < 600 for a in attempts if a.status is not None),
        "duration_ms": round(duration * 1000, 2),
        "latency_ms": {name: round(latency[math.ceil(p * len(latency)) - 1], 2)
                       for name, p in (("p50", 0.50), ("p95", 0.95), ("max", 1))},
    }


def audit(report, phase, psql, expected, **variables):
    rows = sql(psql, AUDIT_SQL.read_text(encoding="utf-8"), **variables)
    actual = {name: [int(total), int(matched)] for name, total, matched in (row.split("|") for row in rows)}
    report["sql"][phase] = {"expected": expected, "actual": actual}
    require(actual == expected, f"PostgreSQL {phase} audit did not match")


def run_lab(args, base, email, password, report):
    metadata = sql(args.psql, """SELECT datname, current_setting('server_version'),
        datcollate, datctype, pg_encoding_to_char(encoding), current_setting('max_connections')
        FROM pg_database WHERE datname = current_database();""")
    database, version, collate, ctype, encoding, connections = metadata[0].split("|")
    require(database == os.environ.get("PGDATABASE"), "psql connected to an unexpected database")
    report["postgresql"] = dict(database=database, version=version, lc_collate=collate, lc_ctype=ctype,
                                encoding=encoding, max_connections=int(connections))
    ready, _ = request(client(), base, "/health/ready", 200)
    require(json.loads(ready).get("status") == "ready", "Kestrel is not ready")
    run_id = uuid.uuid4().hex[:12]
    admin = client()
    sign_in_admin(base, admin, email, password)
    public_path, show_id, seat_id = prepare_fixture(base, admin, run_id)
    available = sql(args.psql, """
        SELECT count(*) FROM "ShowtimeSeats" i JOIN "Showtimes" s ON s."Id" = i."ShowtimeId"
        WHERE s."Id" = :'show'::uuid AND i."Id" = :'seat'::uuid AND i."ActiveHoldId" IS NULL
          AND s."SalesCloseAt" > clock_timestamp() + interval '5 minutes'
          AND NOT EXISTS (SELECT 1 FROM "Tickets" t WHERE t."ShowtimeSeatId" = i."Id");
        """, show=show_id, seat=seat_id)
    require(available == ["1"], "the fixture must exist and be available in the audited database")

    payload = json.dumps({"showtimeId": show_id, "seatIds": [seat_id]}).encode("utf-8")
    emails = [f"stress-{run_id}-{i:02d}@example.invalid" for i in range(1, USER_COUNT + 1)]
    with ThreadPoolExecutor(max_workers=8) as setup:
        sessions = list(setup.map(lambda address: register(base, public_path, address), emails))
    users = sql(args.psql, """
        SELECT count(DISTINCT u."Id") FROM "AspNetUsers" u
        JOIN "AspNetUserRoles" ur ON ur."UserId" = u."Id" JOIN "AspNetRoles" r ON r."Id" = ur."RoleId"
        WHERE u."Email" LIKE :'email_pattern' AND r."Name" = 'User';
        """, email_pattern=f"stress-{run_id}-%@example.invalid")
    report["authenticated_users"] = int(users[0])
    require(users == [str(USER_COUNT)], "the run requires 50 distinct test users with role User")
    started = []
    gate = threading.Barrier(USER_COUNT + 1, action=lambda: started.append(time.perf_counter()), timeout=30)
    with ThreadPoolExecutor(max_workers=USER_COUNT) as workers:
        jobs = [workers.submit(compete, session, gate, base, payload) for session in sessions]
        gate.wait()
        attempts = [job.result() for job in jobs]
        duration = time.perf_counter() - started[0]

    report["http"] = summarize(attempts, duration)
    require(report["http"]["statuses"] == {"201": 1, "409": USER_COUNT - 1}
            and report["http"]["problem_codes"] == {"SEAT_UNAVAILABLE": USER_COUNT - 1}
            and not report["http"]["errors"], "expected one 201 and 49 seat conflicts with no errors")
    winner_index = next(index for index, attempt in enumerate(attempts) if attempt.status == 201)
    winner = sessions[winner_index]
    hold = attempts[winner_index].body
    hold_id = str(uuid.UUID(hold["holdId"]))
    require(len(hold["items"]) == 1 and hold["items"][0]["seatId"] == seat_id
            and hold["total"] == hold["items"][0]["price"] == 175000, "winner receipt did not match the test seat")
    report["winner"] = winner_index + 1
    identifiers = dict(hold=hold_id, show=show_id, seat=seat_id, total=hold["total"], winner_email=winner.email)
    audit(report, "hold", args.psql, {name: [1, 1] for name in ("holds", "pointer", "items", "hold_key")},
          confirmed="false", winner_key=winner.key, keys="{" + ",".join(s.key for s in sessions) + "}", **identifiers)

    confirm_key = str(uuid.uuid4())
    headers = {"Idempotency-Key": confirm_key, "RequestVerificationToken": winner.token}
    confirm = f"/api/holds/{hold_id}/confirm"
    created, location = request(winner.opener, base, confirm, 201, headers=headers, method="POST")
    replay, _ = request(winner.opener, base, confirm, 200, headers=headers, method="POST")
    receipt = json.loads(created)
    order_id = str(uuid.UUID(receipt["orderId"]))
    require(receipt == json.loads(replay) and receipt["ticketCount"] == 1 and receipt["total"] == hold["total"]
            and location == f"/orders/{order_id}", "confirmation replay did not return the original receipt")
    report["confirm_statuses"] = [201, 200]
    expected = {name: [1, 1] for name in ("order", "ticket", "sold_seat", "confirm_key")}
    expected.update({name: [0, 0] for name in ("duplicate_orders", "duplicate_tickets", "sold_with_pointer")})
    audit(report, "confirmation", args.psql, expected,
          confirmed="true", order_id=order_id, confirm_key=confirm_key, **identifiers)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base_url")
    parser.add_argument("--allow-stress", action="store_true")
    parser.add_argument("--psql", default="psql")
    parser.add_argument("--revision", required=True, help="source SHA or working tree label")
    parser.add_argument("--dotnet", required=True, help="SDK and runtime versions")
    parser.add_argument("--pool-size", type=int, required=True, help="configured Npgsql maximum pool size")
    args = parser.parse_args()
    try:
        base = smoke_origin(args.base_url)
    except ValueError as error:
        parser.error(str(error))
    environment = os.environ.get("ASPNETCORE_ENVIRONMENT")
    if (not args.allow_stress or urllib.parse.urlsplit(base).hostname != "127.0.0.1"
            or environment not in {"Testing", "Development"}):
        parser.error("enable --allow-stress in Testing or Development with a 127.0.0.1 origin")
    if (not re.fullmatch(r"eventseat_stress_[a-z0-9_]+", os.environ.get("PGDATABASE", ""))
            or not os.environ.get("PGPORT", "").isdecimal() or args.pool_size < 1):
        parser.error("set PGDATABASE to a dedicated eventseat_stress_* database, PGPORT and --pool-size")
    email = os.environ.get("EVENTSEAT_SMOKE_ADMIN_EMAIL")
    password = os.environ.get("EVENTSEAT_SMOKE_ADMIN_PASSWORD")
    if not (email and password):
        parser.error("set EVENTSEAT_SMOKE_ADMIN_EMAIL and EVENTSEAT_SMOKE_ADMIN_PASSWORD")

    report = {"revision": args.revision, "origin": base, "os": platform.platform(), "environment": environment,
              "dotnet": args.dotnet, "pool_size": args.pool_size, "sql": {}, "passed": False}
    try:
        run_lab(args, base, email, password, report)
        report["passed"] = True
    except SystemExit as error:
        report["failure"] = str(error)
    except (ValueError, TypeError, KeyError, IndexError, OSError, subprocess.TimeoutExpired, threading.BrokenBarrierError) as error:
        report["failure"] = type(error).__name__
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0 if report["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
