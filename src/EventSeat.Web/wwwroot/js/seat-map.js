(() => {
    const panel = document.getElementById('seat-map');
    if (!panel) return;

    const heading = document.getElementById('seat-map-heading');
    const showtime = document.getElementById('seat-map-showtime');
    const status = document.getElementById('seat-map-status');
    const retry = document.getElementById('seat-map-retry');
    const content = document.getElementById('seat-map-content');
    const seats = document.getElementById('seat-map-seats');
    const viewport = seats.parentElement;
    const login = document.getElementById('seat-map-login');
    const form = document.getElementById('seat-hold-form');
    const submit = document.getElementById('seat-hold-submit');
    const selectionSummary = document.getElementById('seat-selection-summary');
    const message = document.getElementById('seat-hold-message');
    const currentHolds = document.getElementById('current-holds');
    const holdChoice = document.getElementById('current-hold-choice');
    const holdSummary = document.getElementById('current-hold-summary');
    const timer = document.getElementById('current-hold-timer');
    const confirmation = document.getElementById('seat-confirm-feedback');
    const confirmSubmit = document.getElementById('seat-confirm-submit');
    const releaseSubmit = document.getElementById('seat-release-submit');
    const confirmMessage = document.getElementById('seat-confirm-message');
    const confirmRetry = document.getElementById('seat-confirm-retry');
    const showtimeButtons = [...document.querySelectorAll('[data-seat-map-url]')];
    const currency = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' });
    const statusLabels = new Map([
        ['Available', 'Còn trống'], ['Selected', 'Đã chọn'], ['Held', 'Đang giữ'],
        ['HeldByMe', 'Ghế của bạn'], ['Booked', 'Đã đặt'],
    ]);
    const pendingRequests = new Map();
    const guid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;
    const emptyGuid = '00000000-0000-0000-0000-000000000000';
    let active;
    let pendingConfirmation = confirmation ? readPendingConfirmation() : null;
    let confirming = false;

    function setText(element, text) {
        if (element.textContent !== text) element.textContent = text;
    }

    function readPendingConfirmation() {
        try {
            const attempt = JSON.parse(sessionStorage.getItem(confirmation.dataset.storageKey));
            return guid.test(attempt?.holdId) && guid.test(attempt?.key) ? attempt : null;
        } catch {
            return null;
        }
    }

    function savePendingConfirmation(attempt) {
        pendingConfirmation = attempt;
        try {
            if (attempt) sessionStorage.setItem(confirmation.dataset.storageKey, JSON.stringify(attempt));
            else sessionStorage.removeItem(confirmation.dataset.storageKey);
        } catch {
            // A retry is still possible in this tab if browser storage is disabled.
        }
    }

    function renderConfirmation(chosen) {
        confirmSubmit.disabled = !chosen || !active?.ready || active.closed || active.posting
            || confirming || Boolean(pendingConfirmation);
        confirmRetry.hidden = !pendingConfirmation || confirming;
        confirmRetry.disabled = Boolean(active?.posting);
    }

    function updateUrl(state) {
        const url = new URL(location.href);
        url.searchParams.set('showtimeId', state.id);
        if (state.holdId) url.searchParams.set('holdId', state.holdId);
        else url.searchParams.delete('holdId');
        history.replaceState(null, '', url);
        if (login) {
            const target = new URL(login.href);
            target.searchParams.set('returnUrl', url.pathname + url.search);
            login.href = target;
        }
    }

    function createSeat(state, seat) {
        const item = document.createElement('li');
        item.className = 'seat-map-seat';
        item.style.gridRowStart = seat.row;
        item.style.gridColumnStart = seat.column;
        const label = document.createElement('strong');
        label.textContent = seat.label;
        const position = document.createElement('span');
        position.className = 'visually-hidden';
        position.textContent = 'Hàng ' + seat.row + ', cột ' + seat.column;
        const price = document.createElement('span');
        price.textContent = currency.format(seat.price);
        const availability = document.createElement('small');

        let button;
        if (form) {
            button = document.createElement('button');
            button.type = 'button';
            button.className = 'seat-map-choice';
            item.classList.add('seat-map-selectable');
            button.append(label, position, price, availability);
            item.append(button);
            button.addEventListener('click', () => {
                if (button.getAttribute('aria-disabled') === 'true') return;
                if (!state.selected.delete(seat.id)) state.selected.add(seat.id);
                render(state);
            });
        } else {
            item.append(label, position, price, availability);
        }

        seats.append(item);
        return { item, button, availability };
    }

    function render(state) {
        const holds = state.holds.filter(hold => hold.deadline > performance.now());
        const mine = new Set(holds.flatMap(hold => hold.items.map(seat => seat.seatId)));
        for (const seat of state.seats) {
            if (seat.status !== 'Available' || mine.has(seat.id)) state.selected.delete(seat.id);
        }

        const pending = pendingRequests.get(state.id);
        for (const seat of state.seats) {
            if (!state.elements.has(seat.id)) state.elements.set(seat.id, createSeat(state, seat));
            const { item, button, availability } = state.elements.get(seat.id);
            const selected = state.selected.has(seat.id);
            const seatStatus = seat.status === 'Booked' ? 'Booked'
                : mine.has(seat.id) ? 'HeldByMe' : selected ? 'Selected' : seat.status;
            item.dataset.status = seatStatus;
            setText(availability, statusLabels.get(seatStatus) ?? 'Chưa rõ trạng thái');
            if (button) {
                const disabled = !state.ready || state.posting || confirming || Boolean(pending) || mine.has(seat.id)
                    || seat.status !== 'Available' || (!selected && state.selected.size >= 8);
                button.setAttribute('aria-disabled', String(disabled));
                button.setAttribute('aria-pressed', String(selected));
            }
        }
        if (!form) return;

        const selected = state.seats.filter(seat => state.selected.has(seat.id));
        setText(selectionSummary, selected.length
            ? selected.map(seat => seat.label).join(', ') + ' · ' + currency.format(selected.reduce((sum, seat) => sum + seat.price, 0))
            : 'Chọn từ 1 đến 8 ghế. Giữ tối đa 5 phút.');
        submit.disabled = state.posting || confirming || (!pending && (!state.ready || !selected.length));
        setText(submit, state.posting ? 'Đang giữ ghế…' : pending ? 'Gửi lại yêu cầu' : 'Giữ ghế');
        renderHolds(state, holds);
    }

    function renderHolds(state, holds) {
        const chosen = holds.find(hold => hold.holdId === state.holdId);
        renderConfirmation(chosen);
        if (releaseSubmit) releaseSubmit.disabled = !chosen || state.posting || confirming;
        if (!chosen && state.holdId && state.holdsLoaded) {
            state.holdId = '';
            updateUrl(state);
        }
        currentHolds.hidden = holds.length === 0;
        if (holdChoice.options.length !== holds.length + 1
            || holds.some((hold, index) => holdChoice.options[index + 1].value !== hold.holdId)) {
            holdChoice.replaceChildren(new Option('Chọn lượt giữ ghế', ''),
                ...holds.map(hold => new Option(hold.items.map(seat => seat.label).join(', '), hold.holdId)));
        }
        holdChoice.value = chosen?.holdId ?? '';
        if (!chosen) {
            setText(holdSummary, '');
            setText(timer, '');
            return;
        }
        setText(holdSummary, chosen.items.map(seat => seat.label + ' (' + currency.format(seat.price) + ')').join(', ')
            + ' · Tổng ' + currency.format(chosen.total));
        const seconds = Math.max(0, Math.ceil((chosen.deadline - performance.now()) / 1000));
        setText(timer, 'Còn ' + Math.floor(seconds / 60) + ':' + String(seconds % 60).padStart(2, '0'));
    }

    function withDeadline(hold) {
        return { ...hold, deadline: performance.now() + (Date.parse(hold.expiresAt) - Date.parse(hold.serverNow)) };
    }

    async function sync(state) {
        if (state !== active || state.read || state.posting || state.closed || confirming) return;
        const request = new AbortController();
        state.read = request;
        const signal = AbortSignal.any([request.signal, AbortSignal.timeout(8000)]);
        const stillCurrent = () => state === active && state.read === request;
        const readJson = async url => {
            const response = await fetch(url, { signal, credentials: 'same-origin' });
            return { status: response.status, body: response.ok ? await response.json() : null };
        };
        try {
            const currentUrl = form && new URL(form.dataset.currentUrl, location.href);
            currentUrl?.searchParams.set('showtimeId', state.id);
            const [map, owned] = await Promise.all([
                readJson(state.button.dataset.seatMapUrl),
                currentUrl ? readJson(currentUrl).catch(() => null) : null,
            ]);
            if (!stillCurrent()) return;
            if (map.status === 404) {
                state.closed = true;
                state.holdId = '';
                pendingRequests.delete(state.id);
                updateUrl(state);
                content.hidden = true;
                retry.hidden = true;
                if (confirmation) renderConfirmation(null);
                setText(status, 'Suất diễn này không còn mở bán hoặc không còn hiển thị.');
                return;
            }
            if (!map.body) throw new Error('Seat map request failed');

            state.seats = map.body.seats;
            if (owned?.body) {
                state.holds = owned.body.map(withDeadline);
                state.holdsLoaded = true;
            }
            state.ready = !form || Boolean(owned?.body);
            content.hidden = !state.seats.length;
            retry.hidden = state.ready;
            setText(status, !state.seats.length ? 'Suất diễn này chưa có ghế trong sơ đồ.'
                : !state.ready ? 'Chưa đồng bộ được lượt giữ ghế. Thử tải lại.'
                : state.seats.length + ' ghế trong sơ đồ');
            render(state);
        } catch {
            if (!stillCurrent()) return;
            state.ready = false;
            retry.hidden = false;
            setText(status, 'Chưa tải được sơ đồ ghế. Kiểm tra kết nối và thử lại.');
            render(state);
        } finally {
            if (state.read === request) state.read = null;
        }
    }

    function loadMap(button, holdId = '', shouldFocus = true) {
        if (active?.posting || confirming) return;
        if (active?.button === button) {
            if (shouldFocus) heading.focus();
            sync(active);
            return;
        }
        active?.read?.abort();
        active = {
            button, id: button.dataset.showtimeId, holdId, ready: false,
            seats: [], selected: new Set(), holds: [], elements: new Map(),
        };
        updateUrl(active);
        setText(showtime, button.dataset.showtimeLabel);
        setText(status, 'Đang tải sơ đồ ghế…');
        if (form) setText(message, '');
        retry.hidden = true;
        content.hidden = true;
        seats.replaceChildren();
        viewport.scrollTop = 0;
        viewport.scrollLeft = 0;
        panel.hidden = false;
        if (shouldFocus) heading.focus();
        sync(active);
    }

    async function submitHold(event) {
        event.preventDefault();
        const state = active;
        if (!state || submit.disabled || state.closed) return;
        const pending = pendingRequests.get(state.id)
            ?? { key: crypto.randomUUID(), seatIds: [...state.selected] };
        pendingRequests.set(state.id, pending);
        state.posting = true;
        state.read?.abort();
        state.read = null;
        setText(message, '');
        render(state);
        try {
            const response = await fetch(form.action, {
                method: 'POST',
                credentials: 'same-origin',
                signal: AbortSignal.timeout(12000),
                headers: {
                    'Content-Type': 'application/json',
                    'Idempotency-Key': pending.key,
                    'RequestVerificationToken': form.querySelector('[name="__RequestVerificationToken"]').value,
                },
                body: JSON.stringify({ showtimeId: state.id, seatIds: pending.seatIds }),
            });
            const result = await response.json();
            if (response.ok || (result.code && response.status < 500)) pendingRequests.delete(state.id);
            if (response.ok) {
                const hold = withDeadline(result);
                state.selected.clear();
                state.holds = state.holds.filter(item => item.holdId !== hold.holdId);
                state.holds.push(hold);
                state.holdsLoaded = true;
                state.holdId = hold.deadline > performance.now() ? hold.holdId : '';
                updateUrl(state);
                setText(message, state.holdId ? 'Đã giữ ghế.' : 'Lượt giữ ghế này đã hết hạn. Bạn có thể chọn lại.');
            } else {
                const rejected = new Set(result.seatIds);
                const labels = state.seats.filter(seat => rejected.has(seat.id)).map(seat => seat.label);
                setText(message, labels.length ? 'Ghế không còn khả dụng: ' + labels.join(', ') + '.'
                    : result.title ?? 'Chưa thể giữ ghế. Vui lòng thử lại.');
            }
        } catch {
            setText(message, 'Chưa nhận được kết quả. Gửi lại yêu cầu để kiểm tra.');
        } finally {
            state.posting = false;
            state.ready = false;
            render(state);
            sync(state);
        }
    }

    function startConfirmation() {
        if (confirmSubmit.disabled) return;
        const hold = active.holds.find(item => item.holdId === active.holdId && item.deadline > performance.now());
        if (!hold) {
            render(active);
            return;
        }
        savePendingConfirmation({ holdId: hold.holdId, key: crypto.randomUUID() });
        submitConfirmation();
    }

    async function submitConfirmation() {
        if (!pendingConfirmation || confirming || active?.posting) return;
        const attempt = pendingConfirmation;
        confirming = true;
        if (active) {
            active.read?.abort();
            active.read = null;
            render(active);
        } else {
            renderConfirmation(null);
        }
        confirmation.hidden = false;
        setText(confirmMessage, 'Đang xác nhận đặt vé…');
        try {
            const response = await fetch(confirmation.dataset.confirmUrl.replace(emptyGuid, attempt.holdId), {
                method: 'POST',
                credentials: 'same-origin',
                signal: AbortSignal.timeout(12000),
                headers: {
                    'Idempotency-Key': attempt.key,
                    'RequestVerificationToken': confirmation.querySelector('[name="__RequestVerificationToken"]').value,
                },
            });
            const result = await response.json();
            if (response.ok && guid.test(result.orderId)) {
                savePendingConfirmation(null);
                location.assign(confirmation.dataset.orderUrl.replace(emptyGuid, result.orderId));
                return;
            }
            if (response.status === 404 || response.status === 409
                || (response.status === 400 && result.code === 'VALIDATION_ERROR')) {
                savePendingConfirmation(null);
            }
            setText(confirmMessage, result.title ?? 'Chưa nhận được kết quả. Gửi lại xác nhận để kiểm tra.');
        } catch {
            setText(confirmMessage, 'Chưa nhận được kết quả. Gửi lại xác nhận để kiểm tra.');
        } finally {
            confirming = false;
            if (active) {
                active.ready = false;
                render(active);
                sync(active);
            } else {
                renderConfirmation(null);
            }
        }
    }

    showtimeButtons.forEach(button => {
        button.addEventListener('click', () => loadMap(button));
    });
    retry.addEventListener('click', () => sync(active));
    form?.addEventListener('submit', submitHold);
    async function submitRelease() {
        const state = active;
        if (!state || !state.holdId || !releaseSubmit || releaseSubmit.disabled || state.closed) return;
        const holdId = state.holdId;
        state.posting = true;
        state.read?.abort();
        state.read = null;
        setText(message, 'Đang hủy giữ ghế…');
        render(state);
        try {
            const url = releaseSubmit.dataset.releaseUrl.replace(emptyGuid, holdId);
            const token = form?.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';
            const response = await fetch(url, {
                method: 'DELETE',
                credentials: 'same-origin',
                headers: { RequestVerificationToken: token },
            });
            if (response.status === 204 || response.status === 404) {
                state.holdId = '';
                state.holds = state.holds.filter(h => h.holdId !== holdId);
                updateUrl(state);
                setText(message, 'Đã hủy giữ ghế và trả ghế về trạng thái còn trống.');
            } else {
                const body = await response.json().catch(() => null);
                setText(message, body?.message ?? 'Chưa thể hủy lượt giữ ghế này.');
            }
        } catch {
            setText(message, 'Mất kết nối khi hủy giữ ghế. Vui lòng thử lại.');
        } finally {
            state.posting = false;
            state.ready = false;
            render(state);
            sync(state);
        }
    }

    confirmSubmit?.addEventListener('click', startConfirmation);
    releaseSubmit?.addEventListener('click', submitRelease);
    confirmRetry?.addEventListener('click', submitConfirmation);
    holdChoice?.addEventListener('change', () => {
        active.holdId = holdChoice.value;
        updateUrl(active);
        render(active);
    });
    document.addEventListener('visibilitychange', () => {
        if (!document.hidden && active) sync(active);
    });
    setInterval(() => {
        if (!document.hidden && active) sync(active);
    }, 4000);
    if (form) setInterval(() => {
        if (!document.hidden && active && !active.closed) render(active);
    }, 1000);

    const query = new URLSearchParams(location.search);
    const fromUrl = showtimeButtons.find(button => button.dataset.showtimeId === query.get('showtimeId')?.toLowerCase());
    if (fromUrl) loadMap(fromUrl, query.get('holdId')?.toLowerCase(), false);
    else if (showtimeButtons.length > 0) loadMap(showtimeButtons[0], query.get('holdId')?.toLowerCase(), false);
    if (pendingConfirmation) {
        panel.hidden = false;
        confirmation.hidden = false;
        setText(confirmMessage, 'Chưa nhận được kết quả lần xác nhận trước. Bạn có thể gửi lại để kiểm tra.');
        renderConfirmation(null);
    }
})();
