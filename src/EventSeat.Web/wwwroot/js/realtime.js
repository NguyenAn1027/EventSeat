window.connectLive = function (path, indicator, event, receive, watch) {
    const badge = document.getElementById(indicator);
    if (!window.signalR || !badge) return;
    const fallback = badge.textContent;
    const hub = new signalR.HubConnectionBuilder().withUrl(path)
        .withAutomaticReconnect([0, 1000, 3000, 8000]).build();
    let timer, paused = false;
    function display(online) {
        badge.dataset.live = String(online);
        badge.textContent = online ? 'Trực tuyến' : fallback;
    }
    async function subscribe() {
        if (hub.state !== signalR.HubConnectionState.Connected || paused) return;
        try {
            if (watch) await watch(hub);
            display(true);
        } catch {
            display(false);
            await hub.stop();
        }
    }
    function retry() {
        display(false);
        clearTimeout(timer);
        if (!paused) timer = setTimeout(start, 5000);
    }
    async function start() {
        if (paused || hub.state !== signalR.HubConnectionState.Disconnected) return;
        try {
            await hub.start();
            await subscribe();
        } catch { retry(); }
    }
    hub.on(event, receive);
    hub.onreconnecting(() => display(false));
    hub.onreconnected(subscribe);
    hub.onclose(retry);
    window.addEventListener('pagehide', () => {
        paused = true;
        clearTimeout(timer);
        hub.stop();
    });
    window.addEventListener('pageshow', e => {
        if (e.persisted) {
            paused = false;
            start();
        }
    });
    start();
    return { subscribe };
};
