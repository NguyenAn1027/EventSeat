(() => {
    const byId = id => document.getElementById(id);
    const form = byId('stress-form');
    if (!form) return;
    const event = byId('lab-event');
    const show = byId('lab-show');
    const options = [...show.options];
    const grid = byId('seat-map-seats');
    const run = byId('lab-run');
    const notice = byId('lab-notice');
    const report = byId('lab-report');
    const status = byId('lab-state');
    const names = { Available: 'Còn trống', Held: 'Đang giữ', Booked: 'Đã đặt', Selected: 'Đang chọn' };
    const { layout, hideTip, part, refreshTip } = createSeatLayout((state, seat) => {
        if (busy || loading) return;
        selected = seat;
        notice.hidden = report.hidden = true;
        render();
    });
    const number = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 1 });
    let map, selected, loading = false, busy = false;
    function warn(text) {
        notice.hidden = !text;
        notice.textContent = text;
    }
    function render() {
        for (const seat of map.seats) {
            const el = map.elements.get(seat.id);
            const chosen = seat === selected;
            const code = chosen ? 'Selected' : seat.status;
            el.item.dataset.status = code;
            el.button.setAttribute('aria-pressed', String(chosen));
            el.button.setAttribute('aria-disabled', String(busy || seat.status !== 'Available'));
            el.button.setAttribute('aria-label', el.description + ' · ' + names[code]);
            refreshTip(el.button);
        }
        byId('lab-label').textContent = selected?.label ?? '—';
        status.textContent = busy ? 'Đang tranh ghế…' : selected ? 'Còn trống' : 'Chọn ghế trống';
        run.disabled = loading || busy || !selected;
    }

    async function load(preferred) {
        loading = true;
        form.querySelectorAll('select,button,fieldset').forEach(el => el.disabled = true);
        hideTip();
        grid.replaceChildren();
        byId('seat-prices').replaceChildren();
        status.textContent = 'Đang tải…';
        selected = null;
        byId('lab-label').textContent = '—';
        try {
            const response = await fetch(show.selectedOptions[0].dataset.map, { cache: 'no-store' });
            if (!response.ok) throw new Error();
            const { seats } = await response.json();
            map = { seats, elements: new Map() };
            if (seats.length) layout(map);
            selected = preferred ? seats.find(s => s.id === preferred && s.status === 'Available')
                : seats.find(s => s.status === 'Available');
            return seats.find(s => s.id === preferred)?.status;
        } catch {
            map = { seats: [], elements: new Map() };
            warn('Không tải được sơ đồ. Hãy tải lại ghế hoặc chọn suất khác.');
        } finally {
            loading = false;
            form.querySelectorAll('select,button,fieldset').forEach(el => el.disabled = false);
            render();
            if (!map.seats.some(s => s.status === 'Available')) status.textContent = map.seats.length ? 'Hết ghế trống' : 'Chưa có dữ liệu';
        }
    }
    function changeShow() {
        report.hidden = true;
        warn('');
        load();
    }
    function changeEvent() {
        show.replaceChildren(...options.filter(option => option.dataset.event === event.value));
        show.selectedIndex = 0;
        changeShow();
    }
    function draw(r, label, after) {
        const passed = r.passed && after === 'Available';
        byId('lab-title').textContent = 'Kết quả · Ghế ' + label;
        byId('lab-context').textContent = event.selectedOptions[0].text + ' · ' + show.selectedOptions[0].text
            + ' · ' + r.total + ' lượt thử';
        byId('lab-verdict').textContent = passed ? '✓ Đạt' : 'Cần kiểm tra';
        report.dataset.pass = passed;
        const bars = byId('lab-bars'), counts = byId('lab-counts');
        bars.replaceChildren();
        counts.replaceChildren();
        for (const [name, value, color] of [['Giữ thành công', r.won, '#167457'],
            ['Xung đột', r.conflicts, '#e4a23e'], ['Lỗi', r.errors, '#c5444a']]) {
            const bar = part('span', '');
            bar.style.width = value * 100 / r.total + '%';
            bar.style.backgroundColor = color;
            bars.append(bar);
            const line = part('div', name);
            line.style.setProperty('--dot', color);
            line.append(part('b', value));
            counts.append(line);
        }
        byId('lab-audit').textContent = 'Trước: trống · Khi kiểm tra: ' + r.active + ' lượt giữ hợp lệ · Sau: '
            + (names[after] ?? 'chưa xác minh') + (r.cleaned ? ' · Đã dọn dữ liệu thử' : ' · Chưa dọn xong');
        const chart = byId('lab-latency');
        chart.replaceChildren();
        for (const [name, value] of [['Thấp nhất', r.minMs], ['Trung bình', r.avgMs], ['P95', r.p95Ms], ['Cao nhất', r.maxMs]]) {
            const row = part('div', name);
            const track = part('span', '');
            const bar = part('i', '');
            bar.style.width = 100 * value / Math.max(0.1, r.maxMs) + '%';
            track.append(bar);
            row.append(track, part('b', number.format(value)));
            chart.append(row);
        }
        byId('lab-time').textContent = 'Chuẩn bị: ' + number.format(r.setupMs) + ' ms · Tranh ghế: '
            + number.format(r.wallMs) + ' ms · Kết nối dành cho bài thử: ' + r.workers
            + ' · Giao dịch mở đồng thời cao nhất: ' + r.peak;
        const warning = byId('lab-warning');
        warning.textContent = [r.workers < r.total ? 'Giới hạn kết nối khiến một số lượt phải xếp hàng.' : '',
            r.errorCode ? 'Mã lỗi đầu tiên: ' + r.errorCode : ''].filter(Boolean).join(' ');
        warning.hidden = !warning.textContent;
        report.hidden = false;
        if (!window.stressMonitor) report.scrollIntoView({ block: 'nearest' });
    }
    event.addEventListener('change', changeEvent);
    show.addEventListener('change', changeShow);
    byId('lab-reload').addEventListener('click', changeShow);
    form.querySelector('fieldset').addEventListener('change', () => report.hidden = true);
    form.addEventListener('submit', async e => {
        e.preventDefault();
        if (!selected || busy || loading) return;
        const id = selected.id;
        const body = new FormData(form);
        body.set('seatId', id);
        window.stressMonitor?.start(body, selected.label, show.value);
        busy = true;
        warn('');
        report.hidden = true;
        form.querySelectorAll('select,fieldset,#lab-reload').forEach(el => el.disabled = true);
        form.classList.add('is-running');
        run.textContent = 'Đang kiểm thử…';
        render();
        let result;
        try {
            const response = await fetch(form.action, { method: 'POST', body });
            const data = await response.json();
            if (response.ok) result = data;
            else warn(data.message ?? 'Không thể chạy. Hãy tải lại trang.');
        } catch {
            warn('Không nhận được kết quả. Kiểm tra kết nối hoặc đăng nhập lại.');
        } finally {
            form.classList.remove('is-running');
            run.textContent = 'Chạy kiểm thử';
            busy = false;
            window.stressMonitor?.finish(result?.report);
            const after = await load(id);
            if (result) draw(result.report, result.label, after);
        }
    });
    changeEvent();
})();
