"""HTTP origin and cookie handling shared by the EventSeat smoke runners."""

import http.cookiejar
import os
import urllib.parse
import urllib.request


LOOPBACK = {"localhost", "127.0.0.1", "::1"}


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
