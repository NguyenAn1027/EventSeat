(() => {
    let request;
    async function refresh(url, push) {
        request?.abort();
        const controller = request = new AbortController();
        const current = document.getElementById('dashboard');
        current.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(url, {signal: controller.signal});
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            const next = page.getElementById('dashboard');
            if (!next || response.redirected) return location.assign(url);
            current.replaceWith(next);
            if (push) history.pushState(null, '', url);
        } catch (error) {
            if (error.name !== 'AbortError') location.assign(url);
        }
    }
    document.addEventListener('submit', event => {
        if (!event.target.closest('#dashboard')) return;
        event.preventDefault();
        const url = new URL(event.target.action);
        url.search = new URLSearchParams(new FormData(event.target));
        refresh(url, true);
    });
    document.addEventListener('click', event => {
        const link = event.target.closest('#dashboard a');
        if (!link || link.pathname !== location.pathname || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        refresh(link.href, true);
    });
    window.addEventListener('popstate', () => refresh(location.href, false));
})();
