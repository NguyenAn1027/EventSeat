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
    const currency = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' });
    const statusLabels = new Map([
        ['Available', 'Còn trống'],
        ['Held', 'Đang giữ'],
        ['Booked', 'Đã đặt'],
    ]);
    let activeRequest;
    let selectedShowtime;

    function renderSeat(seat) {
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
        availability.textContent = statusLabels.get(seat.status) ?? 'Chưa rõ trạng thái';
        item.append(label, position, price, availability);
        return item;
    }

    async function loadMap(button) {
        selectedShowtime = button;
        activeRequest?.abort();
        const request = new AbortController();
        activeRequest = request;

        showtime.textContent = button.dataset.showtimeLabel;
        status.textContent = 'Đang tải sơ đồ ghế…';
        retry.hidden = true;
        content.hidden = true;
        seats.replaceChildren();
        panel.hidden = false;
        heading.focus();

        try {
            const response = await fetch(button.dataset.seatMapUrl, { signal: request.signal });
            if (request !== activeRequest) return;
            if (response.status === 404) {
                status.textContent = 'Suất diễn này không còn mở bán hoặc không còn hiển thị.';
                return;
            }
            if (!response.ok) throw new Error('Seat map request failed');

            const map = await response.json();
            if (request !== activeRequest) return;
            if (map.seats.length === 0) {
                status.textContent = 'Suất diễn này chưa có ghế trong sơ đồ.';
                return;
            }

            seats.replaceChildren(...map.seats.map(renderSeat));
            content.hidden = false;
            viewport.scrollTop = 0;
            viewport.scrollLeft = 0;
            status.textContent = map.seats.length + ' ghế trong sơ đồ';
        } catch {
            if (request !== activeRequest) return;
            status.textContent = 'Chưa tải được sơ đồ ghế. Kiểm tra kết nối và thử lại.';
            retry.hidden = false;
        } finally {
            if (request === activeRequest) activeRequest = undefined;
        }
    }

    document.querySelectorAll('[data-seat-map-url]').forEach(button => {
        button.addEventListener('click', () => loadMap(button));
        button.hidden = false;
    });
    retry.addEventListener('click', () => loadMap(selectedShowtime));
})();
