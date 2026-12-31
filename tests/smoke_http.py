"""Exercise a seeded local Development or Testing app, creating one demo user."""

import argparse
import json
import urllib.error
import urllib.parse
import urllib.request
import uuid
from html.parser import HTMLParser

from smoke_support import BookingPage, client as new_client, smoke_origin


class AntiforgeryToken(HTMLParser):
    def __init__(self, html):
        super().__init__()
        self.value = None
        self.feed(html)

    def handle_starttag(self, tag, attributes):
        attrs = dict(attributes)
        if tag == "input" and attrs.get("name") == "__RequestVerificationToken":
            self.value = attrs.get("value")


def require(condition, message):
    if not condition:
        raise SystemExit(f"HTTP smoke failed: {message}")


def antiforgery_fields(html):
    token = AntiforgeryToken(html).value
    require(token, "page is missing an antiforgery token")
    return {"__RequestVerificationToken": token}


def request(client, base, path, *, fields=None, expected_status=200):
    data = None if fields is None else urllib.parse.urlencode(fields).encode()
    try:
        response = client.open(base + path, data=data, timeout=15)
    except urllib.error.HTTPError as error:
        response = error
    except (urllib.error.URLError, TimeoutError):
        raise SystemExit(f"HTTP smoke failed: could not reach {path}") from None
    with response:
        require(response.status == expected_status,
                f"{path} returned HTTP {response.status}, expected {expected_status}")
        return response.read().decode("utf-8") if expected_status == 200 else ""


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base_url", nargs="?", default="http://127.0.0.1:5080")
    parser.add_argument("--staging", action="store_true", help="use the approved HTTPS staging origin")
    args = parser.parse_args()
    try:
        base = smoke_origin(args.base_url, args.staging)
    except ValueError as error:
        parser.error(str(error))

    client = new_client(redirect_origin=base)
    checks = []
    for path, status in (("/health/live", "alive"), ("/health/ready", "ready")):
        require(json.loads(request(client, base, path)).get("status") == status,
                f"{path} did not report {status}")
    require('class="hero' in request(client, base, "/"), "home hero is missing")
    require(".hero" in request(client, base, "/css/site.css"), "published stylesheet is missing")
    # A previous sales smoke run leaves published events with valid tickets.
    missing = {f"20000000-0000-0000-0000-{n:012d}" for n in (1, 2, 4, 5, 6)}
    for page in range(1, 10001):
        listing = request(client, base, "/Events" if page == 1 else f"/Events?page={page}")
        missing = {event_id for event_id in missing if event_id not in listing}
        if not missing or "Trang tiếp" not in listing:
            break
    require(not missing, f"missing public demo events: {sorted(missing)}")
    query = urllib.parse.urlencode({"q": "Công nghệ"})
    filtered = request(client, base, "/Events/Search?" + query)
    require(filtered.count('class="event-card"') == 1, "search did not return the expected demo event")
    empty = request(client, base, "/Events/Search?q=not-found-123")
    require('class="empty-state"' in empty, "search empty state is missing")
    checks.append("Home, stylesheet, liveness, readiness, catalog, search partial and empty state")

    published = request(client, base, "/Events/Details/20000000-0000-0000-0000-000000000001")
    BookingPage(published).validate()
    request(client, base, "/Events/Details/20000000-0000-0000-0000-000000000003", expected_status=404)
    checks.append("Published detail has seat controls or closed sales, and Draft returns HTTP 404")

    email = f"phase0-{uuid.uuid4().hex}@example.invalid"
    password = f"Demo!1{uuid.uuid4().hex}"
    register = "/Identity/Account/Register"
    login = "/Identity/Account/Login"
    logout = "/Identity/Account/Logout"
    signed_in_marker = f'action="{logout}'
    fields = antiforgery_fields(request(client, base, register))
    fields.update({"Input.Email": email, "Input.Password": password, "Input.ConfirmPassword": password})
    registered = request(client, base, register, fields=fields)
    require(signed_in_marker in registered, "registration did not sign in the demo user")
    logged_out = request(client, base, logout + "?returnUrl=/", fields=antiforgery_fields(registered))
    require(signed_in_marker not in logged_out and f'href="{login}"' in logged_out, "logout did not end the session")
    checks.append("Register and logout use antiforgery tokens and authentication cookies")

    fields = antiforgery_fields(request(client, base, login))
    fields.update({"Input.Email": email, "Input.Password": password, "Input.RememberMe": "false"})
    logged_in = request(client, base, login, fields=fields)
    require(signed_in_marker in logged_in, "login did not sign in the demo user")
    checks.append("Demo user can sign in again after logout")

    request(client, base, logout, fields={}, expected_status=400)
    checks.append("Logout without an antiforgery token returns HTTP 400")
    print(json.dumps({"checks": checks}, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
