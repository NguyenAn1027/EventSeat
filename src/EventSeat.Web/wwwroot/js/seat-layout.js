// Shared layout, focus and tooltip behaviour for the customer and admin maps.
function createSeatLayout(onChoose) {
    const seats = document.getElementById('seat-map-seats');
    const currency = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' });
    const tip = document.getElementById('seat-tip');
    const prices = document.getElementById('seat-prices');
    let pointed;

    function hideTip() {
        pointed = null;
        tip.hidden = true;
    }

    function showTip(item) {
        pointed = item;
        tip.textContent = item.getAttribute('aria-label');
        tip.hidden = false;
        const box = item.getBoundingClientRect();
        const left = box.left + (box.width - tip.offsetWidth) / 2;
        tip.style.left = Math.max(8, Math.min(left, innerWidth - tip.offsetWidth - 8)) + 'px';
        tip.style.top = (box.top > tip.offsetHeight + 10
            ? box.top - tip.offsetHeight - 8 : box.bottom + 8) + 'px';
    }

    window.addEventListener('scroll', hideTip, true);
    window.addEventListener('resize', hideTip);
    seats.addEventListener('keydown', event => {
        if (event.key === 'Escape') hideTip();
    });

    function part(tag, text) {
        const node = document.createElement(tag);
        node.textContent = text;
        return node;
    }

    // A price band can span several rows. Mixed-price rows use individual seat borders.
    function layout(state) {
        const tiers = [...new Set(state.seats.map(s => s.price))].sort((a, b) => b - a);
        const rows = new Map();
        const columns = Math.max(...state.seats.map(s => s.column));
        seats.style.setProperty('--columns', columns);
        seats.classList.toggle('with-aisle', columns === 10);
        for (const seat of state.seats) {
            if (!rows.has(seat.row)) rows.set(seat.row, []);
            rows.get(seat.row).push(seat);
        }
        const labels = new Map(tiers.map(price => [price, []]));
        const bands = [];
        for (const [row, group] of rows) {
            const { price } = group[0];
            const uniform = group.every(s => s.price === price);
            const prefix = group[0].label.match(/^([A-Z]+)\d+$/)?.[1];
            const name = prefix && group.every(s => s.label === prefix + s.column) ? prefix : String(row);
            for (const seat of group) {
                const el = createSeat(state, seat, name, columns);
                el.item.dataset.tier = tiers.indexOf(seat.price) % 6;
                state.elements.set(seat.id, el);
            }
            if (!uniform) continue;
            labels.get(price).push(name);
            const last = bands.at(-1);
            if (last && last.price === price && last.end === row) last.end++;
            else bands.push({ start: row, end: row + 1, price });
        }
        for (const band of bands) {
            const bg = document.createElement('li');
            bg.className = 'seat-band';
            bg.setAttribute('aria-hidden', 'true');
            bg.dataset.tier = tiers.indexOf(band.price) % 6;
            bg.style.gridRow = band.start + ' / ' + band.end;
            seats.append(bg);
        }
        prices.replaceChildren(...tiers.map((price, i) => {
            const names = labels.get(price);
            const prefix = names.length && names.length <= 3 ? names.join(', ') + ' · ' : '';
            const li = part('li', prefix + currency.format(price));
            li.dataset.tier = i % 6;
            return li;
        }));
    }

    function createSeat(state, seat, row, columns) {
        const item = document.createElement('li');
        item.className = 'seat-map-seat';
        item.style.gridRowStart = seat.row;
        item.style.gridColumnStart = columns === 10 && seat.column > 5 ? seat.column + 1 : seat.column;
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'seat-map-choice';
        button.append(part('strong', seat.label));
        item.append(button);
        button.addEventListener('pointerenter', event => {
            if (event.pointerType === 'mouse') showTip(button);
        });
        button.addEventListener('pointerleave', hideTip);
        button.addEventListener('focus', () => showTip(button));
        button.addEventListener('blur', hideTip);
        button.addEventListener('click', () => {
            if (button.getAttribute('aria-disabled') === 'true') {
                showTip(button);
                return;
            }
            onChoose(state, seat);
        });
        seats.append(item);
        const description = seat.label + ' · Hàng ' + row + ', cột ' + seat.column + ' · ' + currency.format(seat.price);
        return { item, button, description };
    }

    function refreshTip(button) {
        if (pointed === button) showTip(button);
    }
    return { layout, hideTip, refreshTip, part };
}
