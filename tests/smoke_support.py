"""HTTP origin, cookie handling and booking markup shared by the smoke runners."""

import http.cookiejar
import os
import urllib.parse
import urllib.request
import uuid
from html.parser import HTMLParser


LOOPBACK = {"localhost", "127.0.0.1", "::1"}


class BookingPage(HTMLParser):
    """Check the hooks used by seat-map.js independently of layout and CSS."""

    def __init__(self, source):
        super().__init__()
        self.ids = set()
        self.schedule = False
        self.closed = False
        self.shows = []
        self.feed(source)
        self.close()

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if attrs.get("id"):
            self.ids.add(attrs["id"])
        if attrs.get("aria-label") == "Suất diễn":
            self.schedule = True
        if tag == "button" and attrs.get("aria-controls") == "seat-map":
            self.shows.append((attrs.get("data-showtime-id"), attrs.get("data-seat-map-url")))

    def handle_data(self, data):
        if data.strip() == "Hiện không có suất còn mở bán.":
            self.closed = True

    def validate(self, expected_show=None):
        # Only the fixed demo event may have passed its sales cutoff.
        if self.closed and expected_show is None and not self.shows and not self.schedule:
            return
        if self.closed or not self.schedule or not self.shows:
            raise SystemExit("HTTP smoke failed: expected an open schedule with seat map controls")
        missing = {"seat-map", "seat-map-seats", "seat-live"} - self.ids
        if missing:
            raise SystemExit(f"HTTP smoke failed: missing seat map elements: {sorted(missing)}")
        for show_id, url in self.shows:
            try:
                show = uuid.UUID(show_id or "")
            except ValueError:
                raise SystemExit("HTTP smoke failed: invalid data-showtime-id") from None
            if url != f"/api/showtimes/{show}/seats":
                raise SystemExit(f"HTTP smoke failed: incorrect seat map URL for {show}")
        if expected_show is not None and expected_show not in {key for key, _ in self.shows}:
            raise SystemExit("HTTP smoke failed: the newly published showtime is missing")


def origin_parts(url):
    if any(ord(char) < 33 or ord(char) == 127 for char in url) or "\\" in url:
        raise ValueError("invalid HTTP(S) URL")
    parsed = urllib.parse.urlsplit(url)
    if (parsed.scheme not in {"http", "https"} or not parsed.hostname
            or parsed.username is not None or parsed.password is not None):
        raise ValueError("invalid HTTP(S) URL")
    default_port = 443 if parsed.scheme == "https" else 80
    return parsed, default_port if parsed.port is None else parsed.port


def origin_url(value):
    parsed, port = origin_parts(value)
    if parsed.path not in {"", "/"} or "?" in value or "#" in value or port == 0:
        raise ValueError("provide an origin without a path, query, fragment or credentials")
    host = f"[{parsed.hostname}]" if ":" in parsed.hostname else parsed.hostname
    default_port = 443 if parsed.scheme == "https" else 80
    authority = host if port == default_port else f"{host}:{port}"
    return f"{parsed.scheme}://{authority}"


def smoke_origin(value, staging=False):
    try:
        base = origin_url(value)
        if staging:
            approved = origin_url(os.environ.get("EVENTSEAT_SMOKE_STAGING_ORIGIN", ""))
            if base.startswith("https://") and base == approved:
                return base
        elif urllib.parse.urlsplit(base).hostname in LOOPBACK:
            return base
    except ValueError:
        pass
    if staging:
        raise ValueError("use the HTTPS origin set in EVENTSEAT_SMOKE_STAGING_ORIGIN")
    raise ValueError("use an HTTP(S) loopback origin for the seeded demo app")


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


class SameOriginRedirect(urllib.request.HTTPRedirectHandler):
    def __init__(self, base):
        self.origin = self.origin_of(base)

    @staticmethod
    def origin_of(url):
        parsed, port = origin_parts(url)
        return parsed.scheme, parsed.hostname, port

    def redirect_request(self, req, fp, code, msg, headers, newurl):
        try:
            if self.origin_of(newurl) != self.origin:
                return None
        except ValueError:
            return None
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def client(redirect_origin=None):
    redirect = SameOriginRedirect(redirect_origin) if redirect_origin else NoRedirect()
    return urllib.request.build_opener(
        urllib.request.ProxyHandler({}),
        urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()),
        redirect,
    )
