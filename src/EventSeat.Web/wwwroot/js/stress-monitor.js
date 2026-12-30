(() => {
    const get = id => document.getElementById('monitor-' + id);
    const grid = get('grid');
    if (!grid) return;
    const labels = { queued: 'Chờ', running: 'Đang chạy', won: 'Thắng', conflict: 'Xung đột', error: 'Lỗi' };
    const historyKey = 'eventseat.lab.v1';
    let runs = [], current, selected, cells = [], attempts = [];
    try { runs = JSON.parse(sessionStorage.getItem(historyKey) || '[]'); } catch { }
    function history() {
        get('history').hidden = !runs.length;
        const body = get('history').querySelector('tbody');
        body.replaceChildren();
        for (const r of runs) {
            const row = body.insertRow();
            for (const v of [r.time, r.seat, r.total, r.won, r.conflicts, r.errors, r.p95Ms, r.wallMs,
                r.passed ? 'Đạt' : 'Không đạt']) row.insertCell().textContent = v;
        }
    }
    history();
    get('export').onclick = () => {
        const rows = ['run,time,showtime,seat,total,request,status,ms,p95_ms,wall_ms,passed'];
        for (const r of runs) for (const a of r.attempts) {
            const values = [r.id, r.time, r.show, r.seat, r.total, a.number, a.status, a.ms, r.p95Ms, r.wallMs, r.passed];
            rows.push(values.map(v => '"' + String(v).replace(/"/g, '""').replace(/^[=+@\s-]/, "'$&") + '"').join(','));
        }
        const link = document.createElement('a');
        link.href = URL.createObjectURL(new Blob(['\uFEFF' + rows.join('\r\n')], { type: 'text/csv' }));
        link.download = 'eventseat-stress.csv';
        link.click();
        setTimeout(() => URL.revokeObjectURL(link.href), 1000);
    };
    function describe(a) {
        return '#' + a.number + ' · ' + labels[a.status] +
            (['queued', 'running'].includes(a.status) ? '' : ' · ' + a.ms + ' ms');
    }
    function select(i) {
        cells[selected]?.setAttribute('aria-pressed', 'false');
        selected = i;
        cells[i].setAttribute('aria-pressed', 'true');
        get('detail').textContent = describe(attempts[i]);
    }
    function update(a) {
        const i = a.number - 1;
        attempts[i] = a;
        cells[i].dataset.status = a.status;
        cells[i].title = describe(a);
        cells[i].setAttribute('aria-label', describe(a));
        if (selected === i) select(i);
    }
    function counts() {
        const count = status => attempts.filter(a => a.status === status).length;
        get('info').textContent = current.seat + '  ·  ' + attempts.length + ' yêu cầu  /  ' +
            Object.keys(labels).map(s => labels[s] + ' ' + count(s)).join('  ·  ');
    }
    window.connectLive?.('/live/monitor', 'monitor-live', 'Progress', (id, a) => {
        if (current?.id !== id) return;
        update(a);
        counts();
    });
    window.stressMonitor = {
        start(body, seat, show) {
            const id = crypto.randomUUID?.() ?? 'xxxxxxxx-xxxx-4xxx-8xxx-xxxxxxxxxxxx'.replace(/x/g,
                () => crypto.getRandomValues(new Uint8Array(1))[0].toString(16).slice(-1));
            current = { id, seat, show, time: new Date().toLocaleTimeString('vi-VN') };
            body.set('runId', id);
            selected = undefined;
            grid.replaceChildren();
            get('bars').replaceChildren();
            get('detail').textContent = 'Chọn một số để xem thời gian xử lý.';
            attempts = Array.from({length: Number(body.get('requestCount'))}, (_, i) => ({number:i+1, status:'queued'}));
            cells = attempts.map((a, i) => {
                const cell = document.createElement('button');
                cell.type = 'button';
                cell.textContent = a.number;
                cell.onclick = () => select(i);
                grid.append(cell);
                return cell;
            });
            attempts.forEach(update);
            counts();
            grid.parentElement.scrollIntoView({block:'start'});
        },
        finish(report) {
            const run = current;
            if (!report) {
                current = null;
                get('info').textContent = 'Chưa có báo cáo. Kiểm tra thông báo ở trên.';
                return;
            }
            report.attempts.forEach(update);
            counts();
            current = null;
            if (selected === undefined) select(Math.max(0, attempts.findIndex(a => a.status === 'won')));
            const bounds = [0, 50, 100, 250, 500, Infinity];
            for (let i = 0; i < bounds.length - 1; i++) {
                const n = attempts.filter(a => a.ms >= bounds[i] && a.ms < bounds[i+1]).length;
                const bar = document.createElement('div');
                bar.textContent = (i === 4 ? '≥500' : bounds[i] + '–<' + bounds[i+1]) + ' ms · ' + n;
                bar.style.setProperty('--share', (100 * n / report.total) + '%');
                get('bars').append(bar);
            }
            runs.unshift({...run, ...report});
            runs = runs.slice(0, 8);
            try { sessionStorage.setItem(historyKey, JSON.stringify(runs)); } catch { }
            history();
        }
    };
})();
