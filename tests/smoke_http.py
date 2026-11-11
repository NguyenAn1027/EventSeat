"""Exercise a seeded local Development or Testing app, creating one demo user."""

import argparse
import http.cookiejar
import json
import urllib.error
import urllib.parse
import urllib.request
import uuid
from html.parser import HTMLParser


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
    except (urllib.error.URLError, TimeoutError) as error:
        raise SystemExit(f"HTTP smoke failed: {path}: {error}") from None
    with response:
        require(response.status == expected_status,
                f"{path} returned HTTP {response.status}, expected {expected_status}")
        return response.read().decode("utf-8") if expected_status == 200 else ""


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base_url", nargs="?", default="http://127.0.0.1:5080")
    base = parser.parse_args().base_url.rstrip("/")
    url = urllib.parse.urlsplit(base)
    if url.scheme not in ("http", "https") or url.hostname not in ("localhost", "127.0.0.1", "::1"):
        parser.error("use an HTTP(S) loopback URL for the seeded demo app")

    client = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
    checks = []
    for path, status in (("/health/live", "alive"), ("/health/ready", "ready")):
        require(json.loads(request(client, base, path)).get("status") == status,
                f"{path} did not report {status}")
    require('class="hero' in request(client, base, "/"), "home hero is missing")
    require(".hero" in request(client, base, "/css/site.css"), "published stylesheet is missing")
    listing = request(client, base, "/Events")
    require(listing.count('class="event-card"') == 2, "expected two Published demo events")
    query = urllib.parse.urlencode({"q": "Công nghệ"})
    filtered = request(client, base, "/Events/Search?" + query)
    require(filtered.count('class="event-card"') == 1, "search did not return the expected demo event")
    empty = request(client, base, "/Events/Search?q=not-found-123")
    require('class="empty-state"' in empty, "search empty state is missing")
    checks.append("Home, stylesheet, liveness, readiness, catalog, search partial and empty state")

    published = request(client, base, "/Events/Details/20000000-0000-0000-0000-000000000001")
    # The demo showtime has a fixed sales cutoff. Phase 1 smoke publishes a fresh showtime.
    require('aria-label="Suất diễn"' in published and
            ('class="showtime"' in published or 'Hiện không có suất còn mở bán.' in published),
            "Published detail is missing the showtime section or its closed-sales state")
    request(client, base, "/Events/Details/20000000-0000-0000-0000-000000000003", expected_status=404)
    checks.append("Published detail renders the schedule section and Draft returns HTTP 404")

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
