(() => {
    const get = name => document.getElementById('builder-' + name);
    const root = document.getElementById('builder');
    const json = document.getElementById('SeatsJson');
    const venue = document.getElementById('VenueId');
    const form = json.form;
    const currency = new Intl.NumberFormat('vi-VN');
    const selected = new Set(), cache = new Map();
    let seats = [], original = [], undo = [], redo = [], dirty = false, current, request = 0;
    const alphabet = n => n > 0 ? alphabet(Math.floor((n - 1) / 26)) + String.fromCharCode(65 + (n - 1) % 26) : '';
    const valid = (x, low, high) => Number.isInteger(x) && x >= low && x <= high;
    const price = () => get('price').valueAsNumber;
    const notice = text => get('status').textContent = text;

    function updateSelection() {
        for (const button of get('map').children)
            button.setAttribute('aria-pressed', selected.has(button.textContent));
        for (const name of ['apply', 'hide', 'restore', 'clear']) get(name).disabled = !selected.size;
        get('redo').disabled = !redo.length;
        get('undo').disabled = !undo.length;
        notice(selected.size ? 'Đã chọn ' + selected.size + ' ghế. Chọn thao tác bên dưới.'
            : 'Chọn từng ghế hoặc chọn một vùng theo hàng để chỉnh sửa.');
    }

    function draw() {
        selected.clear();
        const rows = [...new Set(seats.map(s => s.row))].sort((a,b) => a-b);
        for (const name of ['from','to']) {
            const select = get(name);
            select.replaceChildren(...rows.map(r => new Option(alphabet(r) + ' · ' + r, r)));
        }
        get('to').value = rows.at(-1);
        const enabled = seats.filter(s => !s.hidden);
        const prices = [...new Set(enabled.map(s => s.price))].sort((a,b) => b-a);
        const map = get('map');
        map.style.gridTemplateColumns = 'repeat(' + Math.max(...seats.map(s => s.column)) + ', minmax(3rem,1fr))';
        map.replaceChildren();
        for (const seat of seats) {
            const b = document.createElement('button');
            b.type = 'button';
            b.textContent = seat.label;
            b.style.gridArea = seat.row + ' / ' + seat.column;
            b.dataset.hidden = Boolean(seat.hidden);
            b.dataset.tier = prices.indexOf(seat.price) % 6;
            b.title = seat.label + ' · ' + (seat.hidden ? 'Đã ẩn' : currency.format(seat.price) + ' ₫');
            b.setAttribute('aria-label', b.title);
            b.onclick = () => {
                if (!selected.delete(seat.label)) selected.add(seat.label);
                updateSelection();
            };
            map.append(b);
        }
        get('legend').replaceChildren(...prices.map((p,i) => {
            const item = document.createElement('button');
            item.type = 'button';
            item.dataset.tier = i % 6;
            item.onclick = () => { get('price').value = p; get('price').focus(); };
            item.textContent = currency.format(p) + ' ₫ · ' + enabled.filter(s => s.price === p).length + ' ghế';
            return item;
        }));
        get('summary').textContent = enabled.length + ' ghế mở bán · ' + prices.length + ' mức giá';
        get('value').textContent = 'Nếu bán hết · ' + currency.format(enabled.reduce((sum,s) => sum + s.price, 0)) + ' ₫';
        // The server resolves venue seats by label and verifies their original coordinates.
        json.value = JSON.stringify(enabled.map(({label,row,column,price}) => ({label,row,column,price})));
        updateSelection();
    }

    function edit(next) {
        if (!next.some(s => !s.hidden)) return notice('Cần giữ lại ít nhất một ghế mở bán.');
        dirty = true;
        redo = [];
        undo.push(seats);
        if (undo.length > 20) undo.shift();
        seats = next;
        draw();
    }

    get('generate').onclick = () => {
        const rows = get('rows').valueAsNumber, cols = get('cols').valueAsNumber;
        if (!valid(rows,1,300) || !valid(cols,1,300) || rows * cols > 300)
            return notice('Sơ đồ cần từ 1 đến 300 ghế. Hãy kiểm tra số hàng và số cột.');
        if (!valid(price(),0,999999999999)) return notice('Nhập giá vé nguyên hợp lệ.');
        if (dirty && !confirm('Thay sơ đồ đang chỉnh sửa bằng sơ đồ mới?')) return;
        edit(Array.from({length: rows * cols}, (_,i) => {
            const row = Math.floor(i / cols) + 1, column = i % cols + 1;
            return {row,column,label:alphabet(row) + column,price:price()};
        }));
    };
    get('range').onclick = () => {
        const a = Number(get('from').value), b = Number(get('to').value);
        selected.clear();
        for (const s of seats) if (s.row >= Math.min(a,b) && s.row <= Math.max(a,b)) selected.add(s.label);
        updateSelection();
    };
    get('clear').onclick = () => { selected.clear(); updateSelection(); };
    get('undo').onclick = () => { redo.push(seats); seats = undo.pop(); draw(); };
    get('redo').onclick = () => { undo.push(seats); seats = redo.pop(); draw(); };
    get('preset').onchange = event => {
        if (event.target.value) [get('rows').value, get('cols').value] = event.target.value.split('x');
    };
    get('rows').oninput = get('cols').oninput = () => {
        const size = get('rows').value + 'x' + get('cols').value;
        get('preset').value = [...get('preset').options].some(o => o.value === size) ? size : '';
    };
    get('row').onclick = () => { get('to').value = get('from').value; get('range').click(); };
    get('all').onclick = () => { seats.forEach(s => selected.add(s.label)); updateSelection(); };
    const preview = createSeatLayout((state, seat) => {
        const {item,button} = state.elements.get(seat.id);
        const selected = item.dataset.status !== 'Selected';
        item.dataset.status = selected ? 'Selected' : 'Available';
        button.setAttribute('aria-pressed', selected);
    });
    get('preview').onclick = () => {
        const state = {seats: seats.filter(s => !s.hidden).map(s => ({...s,id:s.label})), elements:new Map()};
        get('dialog').showModal();
        preview.hideTip();
        document.getElementById('seat-map-seats').replaceChildren();
        preview.layout(state);
        for (const {item,button,description} of state.elements.values()) {
            item.dataset.status = 'Available';
            button.setAttribute('aria-label', description);
            button.setAttribute('aria-pressed', 'false');
        }
    };
    for (const action of ['apply','hide','restore']) get(action).onclick = () => {
        if (action === 'apply' && !valid(price(),0,999999999999)) return notice('Giá vé cần là số nguyên từ 0 đến 999.999.999.999.');
        edit(seats.map(s => !selected.has(s.label) ? s : action === 'apply'
            ? {...s,price:price()} : {...s,hidden:action === 'hide'}));
    };

    function importSeats() {
        try {
            const data = JSON.parse(json.value);
            if (!Array.isArray(data) || !data.length || data.length > 300) throw Error();
            const labels = new Set(), positions = new Set();
            for (const s of data) {
                const pos = s.row + ':' + s.column;
                if (typeof s.label !== 'string' || !/^[A-Z0-9][A-Z0-9-]{0,11}$/.test(s.label)
                    || !valid(s.row,1,300) || !valid(s.column,1,300) || !valid(s.price,0,999999999999)
                    || labels.has(s.label) || positions.has(pos)) throw Error();
                labels.add(s.label);
                positions.add(pos);
            }
            if (current) {
                const byLabel = new Map(data.map(s => [s.label,s]));
                if (data.some(s => !original.some(t => t.label === s.label && t.row === s.row && t.column === s.column))) throw Error();
                seats = original.map(s => ({...s, price:byLabel.get(s.label)?.price ?? 250000, hidden:!labels.has(s.label)}));
            } else seats = data;
            undo = []; redo = [];
            draw();
            root.hidden = false;
        } catch {
            root.hidden = true;
            get('json').open = true;
        }
    }

    async function loadVenue() {
        const id = root.dataset.fixed || venue?.value || '';
        const initial = current === undefined;
        get('preset').value = '6x10';
        get('rows').value = 6;
        get('cols').value = 10;
        if (!initial && !root.hidden) cache.set(current, seats);
        current = id;
        const version = ++request;
        const save = form.querySelector('[type=submit]');
        save.disabled = true;
        root.hidden = true;
        get('json').hidden = true;
        try {
            if (id) {
                const url = new URL(root.dataset.url, location.origin);
                url.searchParams.set('venueId', id);
                const response = await fetch(url);
                if (!response.ok) throw Error();
                const geometry = await response.json();
                if (version !== request) return;
                if (!geometry.length) throw Error();
                original = geometry;
            } else original = [];
            for (const control of root.querySelectorAll('button,input,select')) control.disabled = false;
            get('shape').hidden = Boolean(id);
            get('rows').disabled = get('cols').disabled = Boolean(id);
            get('note').textContent = id ? 'Giữ nguyên vị trí gốc. Ẩn ghế để loại khỏi suất này.'
                : 'Tối đa 300 ghế. Sơ đồ mới dùng giá bên dưới. Ghế ẩn sẽ không được tạo tại địa điểm mới.';
            get('json').open = false;
            if (initial) importSeats();
            else {
                undo = []; redo = [];
                seats = cache.get(id) ?? original.map(s => ({...s,price:250000}));
                if (seats.length) { draw(); root.hidden = false; }
                else { json.value = ''; get('json').open = true; }
            }
            save.disabled = false;
        } catch {
            if (version !== request) return;
            root.hidden = false;
            get('note').textContent = 'Không tải được sơ đồ địa điểm. Chọn lại địa điểm hoặc tải lại trang.';
            for (const control of root.querySelectorAll('button,input,select')) control.disabled = true;
            return;
        } finally {
            if (version === request) get('json').hidden = false;
        }
    }
    for (const input of root.querySelectorAll('input')) {
        input.addEventListener('keydown', event => {
            if (event.key === 'Enter') event.preventDefault();
        });
    }
    form.addEventListener('submit', event => {
        if (form.querySelector('[type=submit]').disabled) event.preventDefault();
        if (!event.defaultPrevented) dirty = false;
    });
    form.addEventListener('input', event => {
        if (!root.contains(event.target)) dirty = true;
    });
    window.addEventListener('beforeunload', event => {
        if (dirty) { event.preventDefault(); event.returnValue = true; }
    });
    json.addEventListener('change', importSeats);
    venue?.addEventListener('change', loadVenue);
    loadVenue();
})();
