"""Smoke test for catalog, booking, check-in, Live Monitor and Admin reports.

Set EVENTSEAT_SMOKE_ADMIN_EMAIL and EVENTSEAT_SMOKE_ADMIN_PASSWORD for a demo
Admin. The test checks in its own ticket when QR is available and pauses and resumes sales.
"""
import argparse
import base64
import datetime
import hashlib
import html
import json
import os
import re
import urllib.error
import urllib.parse
import urllib.request
import uuid
from html.parser import HTMLParser
from pathlib import Path

from smoke_support import BookingPage, client, smoke_origin


ADMIN = "/admin/events"
LOGIN = "/Identity/Account/Login"
REGISTER = "/Identity/Account/Register"
LOGOUT = "/Identity/Account/Logout"
TOKEN = "__RequestVerificationToken"


class HiddenInputs(HTMLParser):
    def __init__(self, source):
        super().__init__()
        self.fields = {}
        self.feed(source)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "input" and attrs.get("type") == "hidden" and attrs.get("name"):
            self.fields[attrs["name"]] = attrs.get("value", "")


def require(condition, message):
    if not condition:
        raise SystemExit(f"EventSeat HTTP smoke failed: {message}")


def request(session, base, path, status, fields=None, *, json_body=None, headers=None, method=None):
    if json_body is None:
        data = None if fields is None else urllib.parse.urlencode(fields).encode()
    else:
        data = json.dumps(json_body).encode()
        headers = {"Content-Type": "application/json", **(headers or {})}
    try:
        response = session.open(urllib.request.Request(base + path, data=data, headers=headers or {}, method=method), timeout=15)
    except urllib.error.HTTPError as error:
        response = error
    except (urllib.error.URLError, TimeoutError):
        raise SystemExit(f"EventSeat HTTP smoke failed: could not reach {path}") from None
    with response:
        require(response.status == status, f"{path}: expected HTTP {status}, got {response.status}")
        return html.unescape(response.read().decode()), response.headers.get("Location", "")


def post(session, base, path, status, source, **fields):
    token = HiddenInputs(source).fields.get(TOKEN)
    require(token, f"missing antiforgery token before {path}")
    return request(session, base, path, status, {TOKEN: token, **fields})


def sign_in_admin(base, admin, email, password):
    login, _ = request(admin, base, LOGIN, 200)
    _, returned = post(admin, base, LOGIN, 302, login, **{
        "Input.Email": email, "Input.Password": password, "returnUrl": ADMIN,
    })
    require(returned == ADMIN, "Admin sign-in did not return to management")


def create_event(base, admin, form, fields):
    _, path = post(admin, base, ADMIN + "/create", 302, form, **fields)
    require(path.startswith(ADMIN + "/"), "create did not redirect to Admin details")
    return path, str(uuid.UUID(path.rsplit("/", 1)[1]))


def showtime_fields(form):
    start = datetime.datetime.now(datetime.timezone(datetime.timedelta(hours=7))) + datetime.timedelta(minutes=90)
    close = start - datetime.timedelta(hours=1)
    return {
        "Id": HiddenInputs(form).fields["Id"],
        "StartsLocal": start.strftime("%Y-%m-%dT%H:%M"),
        "SalesCloseLocal": close.strftime("%Y-%m-%dT%H:%M"),
        "VenueName": "Hội trường smoke",
        "VenueAddress": "TP. Hồ Chí Minh",
    }, start


def confirm_order(base, guest, user, admin, public_path, hold, token):
    confirm = f'/api/holds/{hold["holdId"]}/confirm'
    headers = {"Idempotency-Key": str(uuid.uuid4()), "RequestVerificationToken": token}
    request(guest, base, confirm, 401, method="POST")
    request(user, base, confirm, 400, headers={"Idempotency-Key": headers["Idempotency-Key"]}, method="POST")

    other = client()
    email = f"checkout-smoke-{uuid.uuid4().hex}@example.invalid"
    password = f"Smoke!1{uuid.uuid4().hex}"
    registration, _ = request(other, base, REGISTER, 200)
    post(other, base, REGISTER, 302, registration, **{
        "Input.Email": email, "Input.Password": password, "Input.ConfirmPassword": password
    })
    other_detail, _ = request(other, base, public_path, 200)
    other_headers = {**headers, "RequestVerificationToken": HiddenInputs(other_detail).fields[TOKEN]}
    request(other, base, confirm, 404, headers=other_headers, method="POST")

    created, location = request(user, base, confirm, 201, headers=headers, method="POST")
    receipt = json.loads(created)
    require(location == f'/orders/{receipt["orderId"]}' and receipt["total"] == hold["total"]
            and receipt["ticketCount"] == len(hold["items"]), "unexpected checkout receipt")
    require(receipt["confirmedAt"].endswith("Z"), "confirmation time is not UTC")
    require(json.loads(request(user, base, confirm, 200, headers=headers, method="POST")[0]) == receipt,
            "confirm replay returned a different receipt")
    detail, _ = request(user, base, location, 200)
    require("Đơn đã xác nhận" in detail and "175.000" in detail, "order detail did not show the snapshot price")
    request(admin, base, location, 200)
    request(other, base, location, 404)
    return location, other, receipt


def ticket_qr(source):
    match = re.search(r'src="data:image/png;base64,([A-Za-z0-9+/=]+)"', source)
    return base64.b64decode(match.group(1), validate=True) if match else None


def check_tickets(base, guest, user, admin, other, order_path, require_qr):
    order, _ = request(user, base, order_path, 200)
    link = re.search(r'href="(/tickets/[0-9a-f-]{36})"', order)
    require(link, "order detail is missing the link to its ticket")
    path = link.group(1)
    history, _ = request(user, base, "/my-tickets", 200)
    require(path in history and order_path in history, "owner history did not group the ticket under its order")
    other_history, _ = request(other, base, "/my-tickets", 200)
    require(path not in other_history and "Bạn chưa có vé nào." in other_history, "ticket leaked into another history")
    request(guest, base, "/my-tickets", 302)
    request(admin, base, "/my-tickets", 403)
    request(guest, base, path, 302)
    request(other, base, path, 404)
    detail, _ = request(user, base, path, 200)
    admin_detail, _ = request(admin, base, path, 200)
    require("Vé ghế A1" in detail and "175.000" in detail and "(UTC+7)" in detail,
            "ticket detail did not show its seat, snapshot price and Vietnam time")
    png = ticket_qr(detail)
    if png is not None:
        require(png.startswith(b"\x89PNG\r\n\x1a\n"), "ticket QR is not a PNG")
        require(ticket_qr(admin_detail) == png, "admin saw a different QR")
        require(ticket_qr(request(user, base, path, 200)[0]) == png, "ticket QR changed on refresh")
    else:
        require(not require_qr, "ticket QR is required but the renderer did not return an image")
        require('id="ticket-qr-error"' in detail and "Tải lại mã QR" in detail,
                "ticket detail did not offer a retry when QR was unavailable")
    require("eventseat:ticket:v1:" not in detail, "raw QR payload appeared in the page markup")
    return path, png


def check_admin_tools(base, guest, user, admin, ticket_path, png, show_id):
    gate = "/admin/checkin"
    lab = "/admin/stress-lab"
    for path in (gate, lab):
        request(guest, base, path, 302)
        request(user, base, path, 403)

    monitor, _ = request(admin, base, lab, 200)
    for element in ("lab-run", "monitor-live", "monitor-grid", "monitor-export"):
        require(f'id="{element}"' in monitor, f"Stress Lab is missing #{element}")
    page, _ = request(admin, base, gate, 200)
    for element in ("gate-video", "scan-start", "gate-form", "qr-code"):
        require(f'id="{element}"' in page, f"check-in is missing #{element}")

    if png is not None:
        code, _ = request(user, base, ticket_path + "/qr-payload", 200)
        request(admin, base, gate, 400, {TOKEN: HiddenInputs(page).fields[TOKEN], "code": code})
        wrong, _ = post(admin, base, gate, 200, page, code=code, showtimeId="40000000-0000-0000-0000-000000000001")
        require('data-status="wrong_event"' in wrong, "a different event accepted this ticket")
        for expected in ("ok", "already_used"):
            page, _ = post(admin, base, gate, 200, page, code=code, showtimeId=show_id)
            require(f'data-status="{expected}"' in page, f"check-in did not report {expected}")


def check_admin_reports(base, guest, user, admin, event_id, show_id, order_path, receipt):
    confirmed_at = datetime.datetime.fromisoformat(receipt["confirmedAt"].replace("Z", "+00:00"))
    day = confirmed_at.astimezone(datetime.timezone(datetime.timedelta(hours=7))).date().isoformat()
    filters = urllib.parse.urlencode({"eventId": event_id, "showtimeId": show_id, "from": day, "to": day})
    orders = f"/admin/orders?{filters}"
    dashboard = f"/admin/dashboard?{filters}"
    for path in (orders, dashboard):
        _, location = request(guest, base, path, 302)
        target = urllib.parse.urlsplit(location)
        require(target.path == LOGIN and urllib.parse.parse_qs(target.query).get("ReturnUrl") == [path],
                "Admin report did not preserve the return URL")
        request(user, base, path, 403)
    order_list, _ = request(admin, base, orders, 200)
    require(f'href="{order_path}"' in order_list and "175.000" in order_list,
            "the filtered Admin list did not show the paused event's order")
    summary, _ = request(admin, base, dashboard, 200)
    for metric, value in (("order-count", "1"), ("ticket-count", "1"), ("revenue", "175.000 ₫")):
        require(re.search(rf'id="report-{metric}"[^>]*>{re.escape(value)}</dd>', summary),
                f"incorrect Admin report {metric}")


def verify_persistence(base, admin, evidence):
    try:
        before = json.loads(evidence.read_text(encoding="utf-8"))
        booking = before["booking"]
        order_id = uuid.UUID(booking["order_id"])
        ticket_id = uuid.UUID(booking["ticket_id"])
        qr_digest = booking["qr_sha256"]
        require(before["origin"] == base, "persistence evidence belongs to a different origin")
        require(re.fullmatch(r"[0-9a-f]{64}", qr_digest), "invalid QR digest in persistence evidence")
    except (OSError, KeyError, TypeError, ValueError):
        raise SystemExit("EventSeat HTTP smoke failed: invalid persistence evidence") from None

    ticket_path = f"/tickets/{ticket_id}"
    order, _ = request(admin, base, f"/orders/{order_id}", 200)
    require(f'href="{ticket_path}"' in order, "the original order no longer links to the original ticket")
    png = ticket_qr(request(admin, base, ticket_path, 200)[0])
    require(png is not None and hashlib.sha256(png).hexdigest() == qr_digest,
            "the original QR image did not survive restart")
    print(json.dumps({"origin": base, "order_and_ticket_persisted": True, "qr_matches": True}, indent=2))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base_url", nargs="?", default="http://127.0.0.1:5080")
    parser.add_argument("--require-qr", action="store_true", help="require configured QR signing and an image")
    parser.add_argument("--staging", action="store_true", help="use the approved HTTPS staging origin")
    persistence = parser.add_mutually_exclusive_group()
    persistence.add_argument("--record-persistence", action="store_true", help="record test order and ticket IDs and QR digest")
    persistence.add_argument("--verify-persistence", type=Path, help="verify the original order, ticket and QR after restart")
    args = parser.parse_args()
    try:
        base = smoke_origin(args.base_url, args.staging)
    except ValueError as error:
        parser.error(str(error))
    admin_email = os.environ.get("EVENTSEAT_SMOKE_ADMIN_EMAIL")
    admin_password = os.environ.get("EVENTSEAT_SMOKE_ADMIN_PASSWORD")
    if not (admin_email and admin_password):
        parser.error("set EVENTSEAT_SMOKE_ADMIN_EMAIL and EVENTSEAT_SMOKE_ADMIN_PASSWORD")

    if args.verify_persistence:
        admin = client()
        sign_in_admin(base, admin, admin_email, admin_password)
        verify_persistence(base, admin, args.verify_persistence)
        return

    checks = []
    guest, user, admin = client(), client(), client()
    _, location = request(guest, base, ADMIN, 302)
    target = urllib.parse.urlsplit(location)
    require(target.path == LOGIN and urllib.parse.parse_qs(target.query).get("ReturnUrl") == [ADMIN],
            "anonymous Admin challenge did not preserve the return URL")
    request(guest, base, ADMIN + "/create", 302, {})
    checks.append("Guest is redirected to Vietnamese login for Admin GET and POST")

    suffix = uuid.uuid4().hex[:10]
    user_email, user_password = f"phase1-smoke-{suffix}@example.invalid", f"Smoke!1{uuid.uuid4().hex}"
    registration, _ = request(user, base, REGISTER, 200)
    require("Tạo tài khoản" in registration, "Vietnamese registration is missing")
    _, returned = post(user, base, REGISTER, 302, registration, **{
        "Input.Email": user_email, "Input.Password": user_password, "Input.ConfirmPassword": user_password,
        "returnUrl": "https://example.invalid/outside",
    })
    require(returned == "/", "registration accepted a non-local return URL")
    signed_in, _ = request(user, base, "/", 200)
    require(f'action="{LOGOUT}"' in signed_in, "registration did not sign in")
    request(user, base, ADMIN, 403)
    post(user, base, f"{ADMIN}/20000000-0000-0000-0000-000000000003/publish", 403, signed_in)
    request(user, base, LOGOUT, 400, {})
    post(user, base, LOGOUT, 302, signed_in)
    request(user, base, ADMIN, 302)
    login, _ = request(user, base, LOGIN, 200)
    post(user, base, LOGIN, 302, login, **{"Input.Email": user_email, "Input.Password": user_password})
    request(user, base, ADMIN, 403)
    checks.append("User can register, sign out and sign in; Admin access is 403; logout requires CSRF")

    sign_in_admin(base, admin, admin_email, admin_password)
    form, _ = request(admin, base, ADMIN + "/create", 200)
    title, category = f"Đêm diễn smoke {suffix}", f"Nghệ thuật {suffix}"
    event = dict(Title=title, Slug=f"smoke-{suffix}", Category=category, Description="Dữ liệu kiểm thử Phase 1.")
    request(admin, base, ADMIN + "/create", 400, event)
    admin_path, event_id = create_event(base, admin, form, event)
    public_path = f"/Events/Details/{event_id}"
    search = "/Events/Search?" + urllib.parse.urlencode({"q": title.upper(), "category": category})
    draft, _ = request(admin, base, admin_path, 200)
    require("status-draft" in draft, "new event is not Draft")
    require(title not in request(guest, base, "/Events", 200)[0], "Draft appeared in catalog")
    require("empty-state" in request(guest, base, search, 200)[0], "Draft appeared in search")
    request(guest, base, public_path, 404)
    post(admin, base, admin_path + "/publish", 400, draft)
    checks.append("Admin creates Draft with CSRF; guest cannot see it; publish requires a showtime")

    form, _ = request(admin, base, admin_path + "/showtimes/create", 200)
    fields, start = showtime_fields(form)
    show_id = fields["Id"]
    seat_map_path = f"/api/showtimes/{show_id}/seats"
    show_save = admin_path + "/showtimes/save"
    post(admin, base, show_save, 400, form, **fields, SeatsJson='[{"label":"A1","row":1,"column":1,"price":-1}]')
    fields["SeatsJson"] = '[{"label":"A1","row":1,"column":1,"price":175000},{"label":"A2","row":1,"column":2,"price":250000}]'
    post(admin, base, show_save, 302, form, **fields)
    draft, _ = request(admin, base, admin_path, 200)
    require("2 ghế" in draft and "175.000" in draft, "showtime inventory did not render")
    request(guest, base, public_path, 404)
    request(guest, base, seat_map_path, 404)
    checks.append("Admin cannot save invalid pricing; a valid Draft showtime has two seats and a price")

    post(admin, base, admin_path + "/publish", 302, draft)
    catalog, _ = request(guest, base, "/Events", 200)
    partial, _ = request(guest, base, search, 200)
    public, _ = request(guest, base, public_path, 200)
    require(title in catalog and f'value="{category}"' in catalog, "Published event/category missing")
    require(title in partial and "<html" not in partial, "Published Fetch partial did not match")
    require("Hội trường smoke" in public and "175.000" in public and start.strftime("%d/%m/%Y · %H:%M") in public,
            "public details did not show Vietnam time, venue and price")
    checks.append("Published event is visible in catalog, Fetch partial and public detail")

    booking = BookingPage(public)
    booking.validate(show_id)
    require("seat-map-login" in booking.ids, "guest has no sign-in link to hold seats")
    body, _ = request(guest, base, seat_map_path, 200)
    seat_map = json.loads(body)
    seats = seat_map["seats"]
    require(seat_map["serverNow"].endswith("Z"), "seat map did not return a UTC server timestamp")
    require(len({uuid.UUID(seat["id"]) for seat in seats}) == 2, "seat map did not return distinct inventory IDs")
    require([(seat["label"], seat["row"], seat["column"], seat["price"], seat["status"]) for seat in seats] ==
            [("A1", 1, 1, 175000, "Available"), ("A2", 1, 2, 250000, "Available")],
            "seat map did not return the configured labels, positions, prices and status")

    current = f"/api/holds/current?showtimeId={show_id}"
    request(guest, base, current, 401)
    signed_in_detail, _ = request(user, base, public_path, 200)
    customer = BookingPage(signed_in_detail)
    customer.validate(show_id)
    require({"seat-hold-form", "seat-hold-submit"} <= customer.ids, "customer hold controls missing")
    token = HiddenInputs(signed_in_detail).fields[TOKEN]
    headers = {"RequestVerificationToken": token, "Idempotency-Key": str(uuid.uuid4())}
    payload = {"showtimeId": show_id, "seatIds": [seats[0]["id"]]}
    held = json.loads(request(user, base, "/api/holds", 201, json_body=payload, headers=headers)[0])
    replay = json.loads(request(user, base, "/api/holds", 201, json_body=payload, headers=headers)[0])
    require(held["holdId"] == replay["holdId"] and held["expiresAt"] == replay["expiresAt"],
            "replay changed the hold ID or expiry")
    owned = json.loads(request(user, base, current, 200)[0])
    require(len(owned) == 1 and owned[0]["holdId"] == held["holdId"] and owned[0]["total"] == 175000,
            "current hold did not restore the owner and snapshot")
    held_map = json.loads(request(guest, base, seat_map_path, 200)[0])
    require([seat["status"] for seat in held_map["seats"]] == ["Held", "Available"],
            "public seat map did not project the active hold")
    checks.append("User holds a seat, replays the key, and restores the hold from current")

    order_path, other, receipt = confirm_order(base, guest, user, admin, public_path, held, token)
    booked_map = json.loads(request(guest, base, seat_map_path, 200)[0])
    require([seat["status"] for seat in booked_map["seats"]] == ["Booked", "Available"],
            "public seat map did not project the booked seat")
    require(json.loads(request(user, base, current, 200)[0]) == [], "current returned a converted hold")
    new_key = {**headers, "Idempotency-Key": str(uuid.uuid4())}
    request(user, base, "/api/holds", 409, json_body=payload, headers=new_key)
    checks.append("Checkout is atomic and replayable, and order details are restricted to Owner or Admin")
    ticket_path, png = check_tickets(base, guest, user, admin, other, order_path,
                                    args.require_qr or args.record_persistence)
    check_admin_tools(base, guest, user, admin, ticket_path, png, show_id)
    checks.append("Check-in and Live Monitor require Admin and render their controls")
    if png is not None:
        checks.append("The issued QR is accepted once and rejected on the second check-in")
    remaining_hold = json.loads(request(user, base, "/api/holds", 201,
                                        json_body={"showtimeId": show_id, "seatIds": [seats[1]["id"]]},
                                        headers=new_key)[0])

    details, _ = request(admin, base, admin_path, 200)
    require("status-published" in details and "Thêm suất diễn" not in details, "published Admin controls are wrong")
    request(admin, base, admin_path + f"/showtimes/{show_id}/edit", 409)
    post(admin, base, show_save, 409, details, **fields)
    post(admin, base, admin_path + "/delete", 409, details)
    edit, _ = request(admin, base, admin_path + "/edit", 200)
    event["Title"] += " cập nhật"
    post(admin, base, admin_path + "/edit", 302, edit, **event)
    require(event["Title"] in request(guest, base, public_path, 200)[0], "public metadata did not update")
    post(admin, base, admin_path + "/archive", 409, details)
    post(admin, base, admin_path + "/pause", 302, details)
    request(guest, base, public_path, 200)
    require(json.loads(request(guest, base, seat_map_path, 200)[0])["salesPaused"], "pause missing")
    require(len(json.loads(request(user, base, current, 200)[0])) == 1, "pause lost active hold")
    blocked, _ = request(user, base, "/api/holds", 409, json_body=payload,
                         headers={**headers, "Idempotency-Key": str(uuid.uuid4())})
    require(json.loads(blocked)["code"] == "SALES_PAUSED", "pause did not block new sales")
    request(user, base, order_path, 200)
    require(ticket_path in request(user, base, "/my-tickets", 200)[0], "pause hid a confirmed ticket")
    require(ticket_qr(request(user, base, ticket_path, 200)[0]) == png, "pause changed ticket QR")
    post(admin, base, admin_path + "/publish", 409, details)
    check_admin_reports(base, guest, user, admin, event_id, show_id, order_path, receipt)
    checks.append("Filtered reports count confirmed sales only")
    request(user, base, f'/api/holds/{remaining_hold["holdId"]}/confirm', 201,
            headers={**headers, "Idempotency-Key": str(uuid.uuid4())}, method="POST")
    post(admin, base, admin_path + "/archive", 409, details)
    post(admin, base, admin_path + "/resume", 302, details)
    require(not json.loads(request(guest, base, seat_map_path, 200)[0])["salesPaused"], "resume failed")
    checks.append("Archive protects active holds and tickets. Pause allows existing confirmation, resume reopens sales")
    evidence = {"origin": base, "passed": len(checks), "checks": checks}
    if args.record_persistence:
        evidence["booking"] = {
            "order_id": receipt["orderId"],
            "ticket_id": ticket_path.rsplit("/", 1)[1],
            "qr_sha256": hashlib.sha256(png).hexdigest(),
        }
    print(json.dumps(evidence, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
