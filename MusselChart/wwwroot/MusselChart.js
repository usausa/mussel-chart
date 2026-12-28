const SVG_NS = 'http://www.w3.org/2000/svg';
const TAP_SLOP = 5;
const NOWHERE = { x: -1e6, y: -1e6 };
const CHANGES = { subtree: true, childList: true, attributes: true };
const tips = new WeakMap();
let shiftCount = 0;

export function attach(element, dotnet) {
    const state = { width: 0, frame: 0, target: null, last: null };
    state.observer = new ResizeObserver(entries => {
        const width = Math.floor(entries[0].contentRect.width);
        if (width <= 0 || width === state.width) {
            return;
        }

        state.width = width;
        cancelAnimationFrame(state.frame);
        state.frame = requestAnimationFrame(() => dotnet.invokeMethodAsync('OnResize', width).catch(() => { }));
    });
    state.observer.observe(element);

    state.track = e => {
        if (element.dataset.trackball !== 'hover' || isScrollBar(e.target)) {
            state.leave();
            return;
        }

        if (element.dataset.hover === 'item') {
            trackItem(element, state, e);
        } else {
            track(element, e);
        }
    };
    state.follow = () => {
        const last = state.last;
        const target = document.elementFromPoint(last.clientX, last.clientY);
        if (!element.contains(target)) {
            state.leave();
            return;
        }

        const previous = state.target;
        state.target = null;
        state.track({ clientX: last.clientX, clientY: last.clientY, target });
        if ((previous !== null) && (state.target === null)) {
            hide(element);
        }
    };
    state.mutations = new MutationObserver(records => {
        if (records.every(record => isOwn(record.target))) {
            return;
        }

        if (state.pin !== null) {
            state.repin();
        } else if (state.last !== null) {
            state.follow();
        }
    });
    state.flow = e => {
        if (isOwn(e.target)) {
            return;
        }

        if (state.pin !== null) {
            state.repin();
        } else if (state.last === null) {
            hide(element);
        } else {
            state.follow();
        }
    };
    state.move = e => {
        if (element.dataset.trackball !== 'hover' || isShifted(element)) {
            return;
        }

        const entered = state.last === null;
        state.last = { clientX: e.clientX, clientY: e.clientY };
        if (entered) {
            state.mutations.observe(element, CHANGES);
            members(element).filter(chart => chart === element || !isPinned(chart)).forEach(forgetQuestion);
        }

        if (state.pin === null) {
            state.track(e);
        } else if (entered) {
            state.repin();
        }
    };
    state.leave = () => {
        state.target = null;
        state.last = null;
        if (state.pin === null) {
            state.mutations.disconnect();
        }

        members(element).filter(chart => !isPinned(chart)).forEach(hide);
    };
    state.pin = null;
    state.fix = pin => {
        const tooltip = element.querySelector('.mussel-tooltip');
        state.pin = pin;
        tips.get(element).pinned = true;
        tooltip.classList.add('mussel-pinned');
        tooltip.scrollTop = 0;
        state.mutations.observe(element, CHANGES);
        window.addEventListener('pointerdown', state.away, true);
        window.addEventListener('pointerup', state.aside, true);
        window.addEventListener('keydown', state.quit, true);
        state.repin();
    };
    state.repin = () => {
        if (element.dataset.pin === undefined) {
            state.lose();
        } else if (isShifted(element)) {
            hide(element);
        } else if (!showPin(element, state.pin)) {
            state.lose();
        } else if (state.last !== null && state.pin.color === undefined) {
            members(element).filter(chart => !isPinned(chart)).forEach(chart => show(chart, state.pin.position, false));
        }
    };
    state.release = () => {
        if (state.pin === null) {
            return;
        }

        state.pin = null;
        tips.get(element).pinned = false;
        element.querySelector('.mussel-tooltip')?.classList.remove('mussel-pinned');
        window.removeEventListener('pointerdown', state.away, true);
        window.removeEventListener('pointerup', state.aside, true);
        window.removeEventListener('keydown', state.quit, true);
        if (state.last === null) {
            state.mutations.disconnect();
        }

        hide(element);
    };
    state.lose = () => {
        state.release();
        if (state.last !== null) {
            state.follow();
        }
    };
    state.dismiss = () => {
        state.release();
        if (state.last !== null) {
            state.leave();
        }
    };
    state.outside = null;
    state.away = e => {
        const root = element.closest('.mussel-view') ?? element;
        state.outside = e.isPrimary && e.button === 0 && !root.contains(e.target) ? { id: e.pointerId, x: e.clientX, y: e.clientY } : null;
    };
    state.aside = e => {
        const { outside } = state;
        if (outside?.id === e.pointerId && Math.hypot(e.clientX - outside.x, e.clientY - outside.y) < TAP_SLOP) {
            state.dismiss();
        }
    };
    state.quit = e => {
        if (e.key === 'Escape' && !state.press?.dragging) {
            e.preventDefault();
            e.stopPropagation();
            state.dismiss();
        }
    };
    state.taps = 0;
    state.strike = press => {
        const turn = ++state.taps;
        const pin = element.dataset.pin === undefined ? null : findPin(element, press);
        const same = state.pin !== null && pin !== null && isSamePin(element, state.pin, pin);
        if (pin !== null && !same) {
            state.fix(pin);
        } else if (state.pin !== null && !(same && press.select)) {
            state.dismiss();
        }

        const point = press.inside ? toViewBox(press.svg, press.x, press.y) : NOWHERE;
        if (!press.select || point === null) {
            return;
        }

        dotnet.invokeMethodAsync('OnTapAsync', point.x, point.y).then(picked => {
            if (turn !== state.taps || state.pin === null) {
                return;
            }

            if (same && picked !== true) {
                state.dismiss();
            } else if (picked === false) {
                state.lose();
            }
        }).catch(() => { });
    };
    state.held = null;
    state.ranges = new MutationObserver(() => state.settle());
    state.hold = shift => {
        const held = {};
        state.held = held;
        beginShift(element);
        showShift(element, shift);
        state.ranges.observe(element, { attributeFilter: ['data-range'] });
        dotnet.invokeMethodAsync('OnPanAsync', shift).catch(() => { }).then(() => {
            if (state.held === held) {
                state.settle();
            }
        });
    };
    state.settle = () => {
        if (state.held !== null) {
            state.held = null;
            state.ranges.disconnect();
            endShift(element);
        }
    };
    state.press = null;
    state.tap = null;
    state.begin = press => {
        press.dragging = true;
        element.classList.add(press.drag.kind === 'pan' ? 'mussel-panning' : 'mussel-ranging');
        window.addEventListener('keydown', state.escape, true);
        window.addEventListener('scroll', state.scroll, true);
    };
    state.stop = () => {
        const press = state.press;
        state.press = null;
        if (press?.dragging) {
            endDrag(element, state, press);
        }
    };
    state.down = e => {
        state.tap = e.pointerType === 'touch' || isOwn(e.target) ? null : { x: e.clientX, y: e.clientY };
        state.stop();
        state.settle();
        if (!e.isPrimary || e.button !== 0) {
            return;
        }

        const svg = element.querySelector('svg');
        const inside = svg !== null && svg.contains(e.target);
        if (!inside && !e.target.classList?.contains('mussel-wide')) {
            return;
        }

        const select = element.dataset.select !== undefined;
        const drag = state.tap === null ? null : startDrag(element, svg, e);
        if (!select && element.dataset.pin === undefined && drag === null) {
            return;
        }

        const press = { id: e.pointerId, x: e.clientX, y: e.clientY, svg, target: e.target, inside, moved: false, select, drag, dragging: false };
        state.press = press;
        if (drag !== null) {
            element.setPointerCapture(e.pointerId);
        }

        if (drag?.kind === 'pan') {
            state.leave();
            state.begin(press);
            beginShift(element);
            state.drift(e);
        }
    };
    state.mouse = e => {
        if (e.shiftKey && state.press !== null && state.press.drag !== null) {
            e.preventDefault();
        }
    };
    state.drift = e => {
        const press = state.press;
        if (press === null || press.id !== e.pointerId) {
            return;
        }

        if (!press.moved && Math.hypot(e.clientX - press.x, e.clientY - press.y) >= TAP_SLOP) {
            press.moved = true;
            if (press.drag !== null) {
                state.begin(press);
            }
        }

        if (press.dragging) {
            press.last = { clientX: e.clientX, clientY: e.clientY };
            drawDrag(element, press, e);
        }
    };
    state.up = e => {
        const press = state.press;
        if (press === null || press.id !== e.pointerId) {
            return;
        }

        const drawn = press.dragging ? drawDrag(element, press, e) : null;
        state.stop();
        if (drawn !== null && press.drag.kind === 'pan' && Math.abs(drawn) >= TAP_SLOP) {
            state.hold(drawn);
            return;
        }

        if (drawn !== null && press.drag.kind !== 'pan' && drawn.end - drawn.start >= TAP_SLOP) {
            dotnet.invokeMethodAsync(press.drag.kind === 'zoom' ? 'OnValueZoomAsync' : 'OnRangeAsync', drawn.start, drawn.end).catch(() => { });
            return;
        }

        if (!press.moved && Math.hypot(e.clientX - press.x, e.clientY - press.y) < TAP_SLOP) {
            state.strike(press);
        }
    };
    state.double = e => {
        const { tap } = state;
        const { range, zoom } = element.dataset;
        if (tap === null || Math.hypot(e.clientX - tap.x, e.clientY - tap.y) >= TAP_SLOP || (range === undefined && zoom !== 'in')) {
            return;
        }

        const point = toViewBox(element.querySelector('svg'), e.clientX, e.clientY);
        if (point !== null && isInPlot(element, point)) {
            dotnet.invokeMethodAsync('OnDoubleTapAsync').catch(() => { });
        }
    };
    state.escape = e => {
        if (e.key === 'Escape' && state.press?.dragging) {
            e.preventDefault();
            e.stopPropagation();
            state.stop();
        }
    };
    state.scroll = () => {
        const press = state.press;
        if (press?.dragging) {
            drawDrag(element, press, press.last);
        }
    };
    element.addEventListener('pointermove', state.move);
    element.addEventListener('pointerdown', state.move);
    element.addEventListener('pointerleave', state.leave);
    element.addEventListener('pointercancel', state.leave);
    element.addEventListener('pointerdown', state.down);
    element.addEventListener('mousedown', state.mouse);
    element.addEventListener('pointermove', state.drift);
    element.addEventListener('pointerup', state.up);
    element.addEventListener('pointercancel', state.stop);
    element.addEventListener('dblclick', state.double);
    element.addEventListener('scroll', state.flow, true);

    state.starts = new MutationObserver(() => state.place());
    state.place = () => {
        if (element.dataset.scroll === 'end') {
            state.starts.disconnect();
            scrollToEnd(element);
        }
    };
    state.starts.observe(element, { attributeFilter: ['data-scroll'] });
    state.place();

    tips.set(element, createTip(dotnet));
    element.dataset.attached = '';
    return { dispose: () => detach(element, state) };
}

function detach(element, state) {
    state.observer.disconnect();
    state.mutations.disconnect();
    state.starts.disconnect();
    cancelAnimationFrame(state.frame);
    element.removeEventListener('pointermove', state.move);
    element.removeEventListener('pointerdown', state.move);
    element.removeEventListener('pointerleave', state.leave);
    element.removeEventListener('pointercancel', state.leave);
    element.removeEventListener('pointerdown', state.down);
    element.removeEventListener('mousedown', state.mouse);
    element.removeEventListener('pointermove', state.drift);
    element.removeEventListener('pointerup', state.up);
    element.removeEventListener('pointercancel', state.stop);
    element.removeEventListener('dblclick', state.double);
    element.removeEventListener('scroll', state.flow, true);
    state.stop();
    state.settle();
    state.release();

    hide(element);
    tips.delete(element);
    delete element.dataset.attached;
}

function createTip(dotnet) {
    const tip = { dotnet, shown: null, wanted: null, asking: null, turn: 0, version: 0, text: null, pinned: false };
    tip.changes = new MutationObserver(records => countChange(tip, records));
    return tip;
}

function countChange(tip, records) {
    if (!records.every(record => isOwn(record.target))) {
        tip.version++;
    }
}

function isPinned(chart) {
    return tips.get(chart)?.pinned === true;
}

function requestTip(chart, point, ask, place) {
    const tip = tips.get(chart);
    if (tip === undefined) {
        return;
    }

    countChange(tip, tip.changes.takeRecords());
    tip.changes.observe(chart, CHANGES);
    const key = `${tip.version} ${point}`;
    if (key === tip.shown) {
        tip.turn++;
        tip.wanted = null;
        place();
        return;
    }

    tip.wanted = { key, ask, place };
    if (tip.asking === null) {
        answerTip(chart, tip);
    }
}

function forgetQuestion(chart) {
    const tip = tips.get(chart);
    if (tip !== undefined) {
        tip.asking = null;
    }
}

async function answerTip(chart, tip) {
    while (tip.wanted !== null) {
        const asked = tip.wanted;
        const { turn } = tip;
        tip.wanted = null;
        tip.asking = asked;
        const answer = await asked.ask(tip.dotnet).catch(() => null);
        if (tip.asking !== asked) {
            return;
        }

        if (answer !== null && turn === tip.turn) {
            writeTooltip(chart, answer);
            asked.place();
            tip.shown = asked.key;
        }

        if (tip.wanted?.key === tip.shown) {
            tip.wanted = null;
        }
    }

    tip.asking = null;
}

function writeTooltip(chart, text) {
    const tip = tips.get(chart);
    const tooltip = chart.querySelector('.mussel-tooltip');
    if (text === tip.text && !tooltip.hidden) {
        return;
    }

    const { t, r } = JSON.parse(text);
    const { scrollTop } = tooltip;
    fillTooltip(tooltip, t, r);
    tooltip.scrollTop = scrollTop;
    tip.text = text;
}

function hideTip(chart) {
    const tip = tips.get(chart);
    if (tip !== undefined) {
        tip.turn++;
        tip.shown = null;
        tip.wanted = null;
        tip.changes.disconnect();
    }

    const tooltip = chart.querySelector('.mussel-tooltip');
    if (tooltip) {
        tooltip.hidden = true;
    }
}

export function toViewBox(svg, clientX, clientY) {
    const ctm = svg.getScreenCTM();
    return ctm ? new DOMPoint(clientX, clientY).matrixTransform(ctm.inverse()) : null;
}

function readBox(text) {
    const [left, top, right, bottom] = text.split(' ').map(Number);
    return { left, top, right, bottom };
}

function readPlot(layer) {
    return readBox(layer.dataset.plot);
}

export function viewOf(chart) {
    const scroller = chart.querySelector('.mussel-scroll');
    if (scroller === null) {
        return null;
    }

    const { left, top, right, bottom } = readBox(scroller.dataset.view);
    const { scrollLeft: x, scrollTop: y } = scroller;
    return { x, y, left: left + x, top: top + y, right: right + x, bottom: bottom + y };
}

function isScrollBar(target) {
    return Boolean(target?.classList?.contains('mussel-scroll'));
}

function scrollToEnd(chart) {
    const scroller = chart.querySelector('.mussel-scroll');
    const end = chart.dataset.orientation === 'horizontal' ? { top: scroller?.scrollHeight } : { left: scroller?.scrollWidth };
    scroller?.scrollTo({ ...end, behavior: 'instant' });
}

function isInPlot(element, point) {
    const plot = viewOf(element) ?? readPlot(element.querySelector('.mussel-range'));
    return point.x >= plot.left && point.x <= plot.right && point.y >= plot.top && point.y <= plot.bottom;
}

function startDrag(element, svg, e) {
    const { range, zoom } = element.dataset;
    const kind = e.target.closest?.('.mussel-pan-area') ? 'pan' : e.shiftKey && zoom !== undefined ? 'zoom' : range !== undefined ? 'range' : null;
    const point = kind === null ? null : toViewBox(svg, e.clientX, e.clientY);
    if (point === null || (kind !== 'pan' && !isInPlot(element, point))) {
        return null;
    }

    const axis = (element.dataset.orientation === 'horizontal') === (kind === 'zoom') ? 'x' : 'y';
    return { kind, axis, start: point[axis] };
}

function drawDrag(element, press, e) {
    return press.drag.kind === 'pan' ? drawPan(element, press, e) : drawRange(element, press, e);
}

function drawPan(element, press, e) {
    const point = element.dataset.range === undefined ? null : toViewBox(press.svg, e.clientX, e.clientY);
    if (point === null) {
        return null;
    }

    const shift = point[press.drag.axis] - press.drag.start;
    showShift(element, shift);
    return shift;
}

function drawRange(element, press, e) {
    const layer = element.querySelector('.mussel-range');
    const point = layer === null ? null : toViewBox(press.svg, e.clientX, e.clientY);
    if (point === null) {
        return null;
    }

    const plot = readPlot(layer);
    const { axis, start } = press.drag;
    const [low, high] = axis === 'x' ? [plot.left, plot.right] : [plot.top, plot.bottom];
    const begin = Math.min(Math.max(start, low), high);
    const end = Math.min(Math.max(point[axis], low), high);
    const range = { start: Math.min(begin, end), end: Math.max(begin, end) };
    let rect = layer.firstElementChild;
    if (rect === null) {
        rect = document.createElementNS(SVG_NS, 'rect');
        layer.appendChild(rect);
    }

    const [x, y, width, height] = axis === 'x'
        ? [range.start, plot.top, range.end - range.start, plot.bottom - plot.top]
        : [plot.left, range.start, plot.right - plot.left, range.end - range.start];
    rect.setAttribute('x', x + 0.5);
    rect.setAttribute('y', y + 0.5);
    rect.setAttribute('width', Math.max(width - 1, 0));
    rect.setAttribute('height', Math.max(height - 1, 0));
    return range;
}

function endDrag(element, state, press) {
    if (press.drag.kind === 'pan') {
        endShift(element);
        element.classList.remove('mussel-panning');
    } else {
        element.querySelector('.mussel-range')?.replaceChildren();
        element.classList.remove('mussel-ranging');
    }

    window.removeEventListener('keydown', state.escape, true);
    window.removeEventListener('scroll', state.scroll, true);
    if (element.hasPointerCapture(press.id)) {
        element.releasePointerCapture(press.id);
    }
}

function isShifted(element) {
    return element.classList.contains('mussel-shifted');
}

function beginShift(element) {
    const layer = element.querySelector('.mussel-range');
    const outline = shiftOutline(element, layer);
    const clip = document.createElementNS(SVG_NS, 'clipPath');
    const path = document.createElementNS(SVG_NS, 'path');
    const id = `mussel-pan-${++shiftCount}`;
    path.setAttribute('d', outline);
    clip.setAttribute('id', id);
    clip.appendChild(path);
    layer.replaceChildren(clip);
    for (const part of element.querySelectorAll('.mussel-pan')) {
        if (!part.parentNode.hasAttribute('clip-path')) {
            part.parentNode.style.clipPath = `url(#${id})`;
        }
    }

    element.classList.add('mussel-shifted');
}

function shiftOutline(element, layer) {
    const plot = readPlot(layer);
    const edge = element.querySelector('clipPath rect') === null ? plot : clipBounds(element);
    const { width, height } = element.querySelector('svg').viewBox.baseVal;
    const labels = element.querySelector('.mussel-pan-axis').getBBox();
    if (element.dataset.orientation === 'horizontal') {
        const top = Math.min(plot.top, labels.y);
        const bottom = Math.max(plot.bottom, labels.y + labels.height);
        return `M${plot.left} ${edge.top}H${width}V${edge.bottom}H${plot.left}ZM0 ${top}H${plot.left}V${bottom}H0Z`;
    }

    const left = Math.min(plot.left, labels.x);
    const right = Math.max(plot.right, labels.x + labels.width);
    return `M${edge.left} 0H${edge.right}V${plot.bottom}H${edge.left}ZM${left} ${plot.bottom}H${right}V${height}H${left}Z`;
}

function showShift(element, shift) {
    const translate = element.dataset.orientation === 'horizontal' ? `0px ${shift}px` : `${shift}px 0px`;
    for (const part of element.querySelectorAll('.mussel-pan')) {
        part.style.translate = translate;
    }
}

function endShift(element) {
    for (const { style } of element.querySelectorAll('g[style]')) {
        style.translate = '';
        style.clipPath = '';
    }

    element.classList.remove('mussel-shifted');
    element.querySelector('.mussel-range')?.replaceChildren();
}

function isOwn(node) {
    const element = node.nodeType === Node.ELEMENT_NODE ? node : node.parentElement;
    return Boolean(element?.closest('.mussel-hover, .mussel-tooltip, .mussel-cross, .mussel-range'));
}

function members(element) {
    const group = element.dataset.group;
    if (!group) {
        return [element];
    }

    return [...document.querySelectorAll('.mussel-chart')].filter(x => x.dataset.group === group);
}

function track(element, event) {
    const plot = element.querySelector('.mussel-plot');
    const ctm = plot?.getScreenCTM();
    if (!ctm) {
        return;
    }

    if (element.querySelector('.mussel-plot .mussel-series') === null) {
        showPoint(element, readSeries(element), ctm, event);
        return;
    }

    const point = new DOMPoint(event.clientX, event.clientY).matrixTransform(ctm.inverse());
    const position = toPosition(element, inView(element, point.x));
    for (const chart of members(element)) {
        if (!isPinned(chart)) {
            show(chart, position, chart === element);
        }
    }
}

function findPin(chart, press) {
    if (chart.dataset.hover === 'item') {
        const target = press.target.closest('[data-tip]');
        const bounds = target?.getBoundingClientRect();
        return target === null ? null : { target, key: itemKey(target), left: (press.x - bounds.left) / bounds.width, top: (press.y - bounds.top) / bounds.height };
    }

    const plot = chart.querySelector('.mussel-plot');
    const matrix = plotMatrix(plot);
    const ctm = plot?.getScreenCTM();
    const point = matrix && ctm ? toViewBox(press.svg, press.x, press.y) : null;
    const bounds = point === null ? null : seenBounds(clipBounds(chart), viewOf(chart));
    if (bounds === null || !contains(bounds, point.x, point.y)) {
        return null;
    }

    const series = readSeries(chart);
    if (series.every(isPoints)) {
        const best = nearestMarker(series, ctm, matrix, bounds, press.x, press.y);
        return best === null ? null : { position: toPosition(chart, best.x), y: best.y, color: best.item.color, index: series.indexOf(best.item) };
    }

    const { x } = new DOMPoint(press.x, press.y).matrixTransform(ctm.inverse());
    const found = nearest(series, fromPosition(chart, toPosition(chart, inView(chart, x))));
    return found === null ? null : { position: toPosition(chart, found) };
}

function isSamePin(chart, pin, other) {
    if (pin.key !== undefined || other.key !== undefined) {
        return findItem(chart, pin) === other.target;
    }

    return pin.index === other.index && pin.y === other.y && isNear(chart, pin.position, fromPosition(chart, pin.position), fromPosition(chart, other.position));
}

function isNear(chart, position, x, other) {
    const { a, b } = plotMatrix(chart.querySelector('.mussel-plot'));
    return Math.abs((x - other) * (a + b)) <= (position.kind === 'category' ? 0 : 1);
}

function showPin(chart, pin) {
    if (pin.key !== undefined) {
        return showPinnedItem(chart, pin);
    }

    if (pin.position.kind === 'category') {
        const categories = readCategories(chart);
        if (categories[pin.position.index] !== pin.position.value) {
            pin.position.index = categories.indexOf(pin.position.value);
        }
    }

    return pin.color === undefined ? show(chart, pin.position, true, true) : showPinnedPoint(chart, pin);
}

function showPinnedPoint(chart, pin) {
    const matrix = plotMatrix(chart.querySelector('.mussel-plot'));
    const series = matrix ? readSeries(chart) : [];
    const item = series[pin.index]?.color === pin.color ? series[pin.index] : series.find(x => x.color === pin.color);
    if (item === undefined || (chart.dataset.xKind ?? 'time') !== pin.position.kind) {
        return false;
    }

    const own = matrixOf(item, matrix);
    const target = fromPosition(chart, pin.position);
    const bounds = seenBounds(clipBounds(chart), viewOf(chart));
    let best = null;
    for (const marker of item.group.querySelectorAll('.mussel-markers > *')) {
        const x = Number(marker.dataset.x);
        const y = Number(marker.dataset.y);
        if (marker.dataset.outside !== 'true'
            && isNear(chart, pin.position, x, target)
            && contains(bounds, (own.a * x) + (own.c * y) + own.e, (own.b * x) + (own.d * y) + own.f)
            && (best === null || Math.abs(y - pin.y) < Math.abs(best.y - pin.y))) {
            best = { item, x, y, matrix: own };
        }
    }

    if (best === null) {
        return false;
    }

    pin.index = series.indexOf(item);
    pin.y = best.y;
    drawPoint(chart, series, best);
    return true;
}

function itemKey(target) {
    const { k, t, r } = JSON.parse(target.dataset.tip);
    return k ?? (t || r[0]?.[1] || '');
}

function findItem(chart, pin) {
    const isItem = target => target.dataset.tip !== undefined && itemKey(target) === pin.key;
    return chart.contains(pin.target) && isItem(pin.target) ? pin.target : [...chart.querySelectorAll('[data-tip]')].find(isItem) ?? null;
}

function showPinnedItem(chart, pin) {
    const target = findItem(chart, pin);
    if (target === null) {
        return false;
    }

    pin.target = target;
    showItem(chart, target);
    const { left, top, width, height } = target.getBoundingClientRect();
    placeItem(chart, left + (pin.left * width), top + (pin.top * height));
    return true;
}

export function inView(chart, x) {
    const view = viewOf(chart);
    const matrix = view === null ? null : plotMatrix(chart.querySelector('.mussel-plot'));
    if (matrix === null) {
        return x;
    }

    const [low, high, origin, scale] = chart.dataset.orientation === 'horizontal' ? [view.top, view.bottom, matrix.f, matrix.b] : [view.left, view.right, matrix.e, matrix.a];
    return Math.max(Math.min(x, (high - 0.5 - origin) / scale), (low + 0.5 - origin) / scale);
}

function isPoints(item) {
    return item.kind === 'Scatter' || item.kind === 'Bubble';
}

function readCategories(chart) {
    const text = chart.dataset.categories;
    return text ? JSON.parse(text) : [];
}

export function toPosition(chart, x) {
    const kind = chart.dataset.xKind ?? 'time';
    if (kind === 'category') {
        const categories = readCategories(chart);
        const index = Math.min(Math.max(Math.round(x), 0), categories.length - 1);
        return { kind, value: categories[index], index, source: chart };
    }

    const { base, scale } = positionBase(chart);
    return { kind, value: base + (x / scale) };
}

export function fromPosition(chart, position) {
    if (position.kind === 'category') {
        return position.source === chart ? position.index : readCategories(chart).indexOf(position.value);
    }

    const { base, scale } = positionBase(chart);
    return (position.value - base) * scale;
}

function positionBase(chart) {
    const data = chart.querySelector('svg').dataset;
    return { base: Number(data.base), scale: Number(data.positionScale ?? 1) };
}

function plotOf(chart, group) {
    return group.closest?.('.mussel-plot') ?? chart.querySelector(group.dataset.axis === 'secondary' ? '.mussel-plot[data-axis="secondary"]' : '.mussel-plot:not([data-axis])');
}

function matrixOf(item, matrix) {
    return (item.plot ? plotMatrix(item.plot) : null) ?? matrix;
}

export function readSeries(chart) {
    return [...chart.querySelectorAll('.mussel-series')].map(group => {
        const step = group.dataset.step !== undefined;
        const values = new Map();
        for (const line of group.querySelectorAll('.mussel-stroke path')) {
            pathPoints(line.getAttribute('d') ?? '').forEach(([x, y], index) => {
                if (!(step && (index % 2 === 1))) {
                    values.set(x, { y });
                }
            });
        }

        for (const rect of group.querySelectorAll('.mussel-bars rect')) {
            values.set(Number(rect.getAttribute('x')), barEntry(rect));
        }

        for (const marker of group.querySelectorAll('.mussel-markers > *')) {
            if (marker.dataset.outside !== 'true') {
                values.set(Number(marker.dataset.x), { y: Number(marker.dataset.y) });
            }
        }

        return {
            color: group.dataset.color ?? '#B5B3AA',
            kind: group.dataset.kind ?? 'Line',
            group,
            plot: plotOf(chart, group),
            values
        };
    });
}

export function pathPoints(d) {
    const points = [];
    let curve = false;
    let count = 0;
    for (const token of d.match(/[MLCZ]|[^MLCZ\s]+/g) ?? []) {
        if (token.length === 1 && 'MLCZ'.includes(token)) {
            curve = token === 'C';
            count = 0;
            continue;
        }

        count++;
        const comma = token.indexOf(',');
        if ((comma > 0) && !(curve && (count % 3 !== 0))) {
            points.push([Number(token.substring(0, comma)), Number(token.substring(comma + 1))]);
        }
    }

    return points;
}

function nearest(series, x) {
    let best = null;
    for (const item of series) {
        for (const key of item.values.keys()) {
            if (best === null || Math.abs(key - x) < Math.abs(best - x)) {
                best = key;
            }
        }
    }

    return best;
}

function show(chart, position, active, pinned = false) {
    const matrix = plotMatrix(chart.querySelector('.mussel-plot'));
    const series = readSeries(chart);
    if (isShifted(chart) || !matrix || series.length === 0 || (chart.dataset.xKind ?? 'time') !== position.kind || (!pinned && series.every(isPoints))) {
        hide(chart);
        return false;
    }

    const target = fromPosition(chart, position);
    const x = nearest(series, target);
    const horizontal = chart.dataset.orientation === 'horizontal';
    const bounds = clipBounds(chart);
    const view = viewOf(chart);
    const seen = seenBounds(bounds, view);
    const reach = view !== null && active ? Math.abs(horizontal ? matrix.b : matrix.a) / 2 : 0;
    const along = horizontal ? (matrix.b * x) + matrix.f : (matrix.a * x) + matrix.e;
    const near = pinned ? isNear(chart, position, x, target) : active || Math.abs(x - target) <= (position.kind === 'category' ? 0 : spacing(series));
    if (x === null || !near || !within(along, (horizontal ? seen.top : seen.left) - reach, (horizontal ? seen.bottom : seen.right) + reach)) {
        hide(chart);
        return false;
    }

    placeCross(chart, horizontal ? null : along, horizontal ? along : null);

    const hover = chart.querySelector('.mussel-hover');
    hover.replaceChildren();
    for (const [dotX, dotY, color] of hoverDots(series, x, matrix, bounds)) {
        addDot(hover, dotX, dotY, color);
    }

    if (chart.dataset.tooltip !== 'true' || (!active && chart.dataset.groupMode !== 'tooltip')) {
        hideTip(chart);
        return true;
    }

    const { base, positionScale } = chart.querySelector('svg').dataset;
    requestTip(chart, x, dotnet => dotnet.invokeMethodAsync('OnTooltipAsync', base, positionScale, x), () => placeAlong(chart, along));
    return true;
}

function placeAlong(chart, along) {
    const horizontal = chart.dataset.orientation === 'horizontal';
    const view = viewOf(chart);
    const tooltip = chart.querySelector('.mussel-tooltip');
    const svg = chart.querySelector('svg');
    const scale = svg.getBoundingClientRect().width / Number(svg.getAttribute('width') || 1);
    const place = (along - (view === null ? 0 : horizontal ? view.y : view.x)) * scale;
    if (horizontal) {
        const height = chart.getBoundingClientRect().height;
        let top = place + 12;
        if (top + tooltip.offsetHeight > height) {
            top = place - 12 - tooltip.offsetHeight;
        }

        tooltip.style.left = `${horizontalTooltipLeft(Number(chart.querySelector('.mussel-cross-across').getAttribute('x1')), scale, chart.getBoundingClientRect().width, tooltip.offsetWidth)}px`;
        tooltip.style.top = `${Math.max(top, 0)}px`;
        return;
    }

    const width = chart.getBoundingClientRect().width;
    let left = place + 12;
    if (left + tooltip.offsetWidth > width) {
        left = place - 12 - tooltip.offsetWidth;
    }

    tooltip.style.left = `${Math.max(left, 0)}px`;
    tooltip.style.top = '4px';
}

export function hoverDots(series, x, matrix, bounds) {
    const dots = [];
    for (const item of series) {
        const entry = item.values.get(x);
        if (entry === undefined) {
            continue;
        }

        const along = entry.center ?? x;
        const own = matrixOf(item, matrix);
        const dotX = (own.a * along) + (own.c * entry.y) + own.e;
        const dotY = (own.b * along) + (own.d * entry.y) + own.f;
        if (contains(bounds, dotX, dotY)) {
            dots.push([dotX, dotY, item.color]);
        }
    }

    return dots;
}

export function nearestMarker(series, ctm, matrix, bounds, clientX, clientY) {
    let best = null;
    let distance = Infinity;
    for (const item of series) {
        const own = matrixOf(item, matrix);
        const screen = item.plot?.getScreenCTM?.() ?? ctm;
        for (const marker of item.group.querySelectorAll('.mussel-markers > *')) {
            const x = Number(marker.dataset.x);
            const y = Number(marker.dataset.y);
            if (marker.dataset.outside === 'true' || !contains(bounds, (own.a * x) + (own.c * y) + own.e, (own.b * x) + (own.d * y) + own.f)) {
                continue;
            }

            const dx = (screen.a * x) + (screen.c * y) + screen.e - clientX;
            const dy = (screen.b * x) + (screen.d * y) + screen.f - clientY;
            const current = (dx * dx) + (dy * dy);
            if (current < distance) {
                distance = current;
                best = { item, x, y, matrix: own };
            }
        }
    }

    return best;
}

export function clipBounds(chart) {
    const rect = chart.querySelector('clipPath rect');
    const left = Number(rect.getAttribute('x'));
    const top = Number(rect.getAttribute('y'));
    return { left, top, right: left + Number(rect.getAttribute('width')), bottom: top + Number(rect.getAttribute('height')) };
}

export function seenBounds(bounds, view) {
    return view === null ? bounds : {
        left: Math.max(bounds.left, view.left),
        top: Math.max(bounds.top, view.top),
        right: Math.min(bounds.right, view.right),
        bottom: Math.min(bounds.bottom, view.bottom)
    };
}

function within(value, low, high) {
    return value >= low - 1 && value <= high + 1;
}

function contains(bounds, x, y) {
    return within(x, bounds.left, bounds.right) && within(y, bounds.top, bounds.bottom);
}

function showPoint(chart, series, ctm, event) {
    const matrix = plotMatrix(chart.querySelector('.mussel-plot'));
    const view = viewOf(chart);
    const best = matrix ? nearestMarker(series, ctm, matrix, seenBounds(clipBounds(chart), view), event.clientX, event.clientY) : null;
    if (best === null) {
        hide(chart);
        return;
    }

    drawPoint(chart, series, best);
}

function drawPoint(chart, series, best) {
    const own = best.matrix;
    const px = (own.a * best.x) + (own.c * best.y) + own.e;
    const py = (own.b * best.x) + (own.d * best.y) + own.f;
    placeCross(chart, px, py);
    const hover = chart.querySelector('.mussel-hover');
    hover.replaceChildren();
    addDot(hover, px, py, best.item.color);

    if (chart.dataset.tooltip !== 'true') {
        hideTip(chart);
        return;
    }

    const { x, y } = best;
    const index = series.filter(isPoints).indexOf(best.item);
    const { base, positionScale } = chart.querySelector('svg').dataset;
    requestTip(chart, `${index} ${x} ${y}`, dotnet => dotnet.invokeMethodAsync('OnPointTooltipAsync', base, positionScale, index, x, y), () => placeAt(chart, px, py));
}

function placeAt(chart, px, py) {
    const view = viewOf(chart);
    const svg = chart.querySelector('svg');
    const scale = svg.getBoundingClientRect().width / Number(svg.getAttribute('width') || 1);
    placeTooltip(chart, chart.querySelector('.mussel-tooltip'), (px - (view?.x ?? 0)) * scale, (py - (view?.y ?? 0)) * scale);
}

function placeCross(chart, x, y) {
    const line = chart.querySelector('.mussel-cross:not(.mussel-cross-across)');
    const across = chart.querySelector('.mussel-cross-across');
    if (x !== null) {
        line.setAttribute('x1', x);
        line.setAttribute('x2', x);
    }

    if (y !== null) {
        across.setAttribute('y1', y);
        across.setAttribute('y2', y);
    }

    line.setAttribute('visibility', x !== null ? 'visible' : 'hidden');
    across.setAttribute('visibility', y !== null ? 'visible' : 'hidden');
}

function addDot(parent, x, y, color) {
    const dot = document.createElementNS(SVG_NS, 'circle');
    dot.setAttribute('cx', x);
    dot.setAttribute('cy', y);
    dot.setAttribute('r', '3.5');
    dot.setAttribute('fill', color);
    parent.appendChild(dot);
}

function spacing(series) {
    const keys = [...series[0].values.keys()].sort((a, b) => a - b);
    let minimum = Infinity;
    for (let i = 1; i < keys.length; i++) {
        minimum = Math.min(minimum, keys[i] - keys[i - 1]);
    }

    return Number.isFinite(minimum) ? minimum : 1;
}

function trackItem(element, state, event) {
    const captured = state.press !== null && state.press.drag !== null;
    const hit = event.pointerType === 'touch' || captured ? document.elementFromPoint(event.clientX, event.clientY) : event.target;
    const target = hit?.closest?.('[data-tip]') ?? null;
    if (target === null || !element.contains(target)) {
        if (state.target !== null) {
            state.target = null;
            hide(element);
        }

        return;
    }

    if (target !== state.target) {
        state.target = target;
        showItem(element, target);
    }

    placeItem(element, event.clientX, event.clientY);
}

function placeItem(chart, clientX, clientY) {
    const bounds = chart.getBoundingClientRect();
    const cross = chart.querySelector('.mussel-cross');
    if (cross) {
        const svg = chart.querySelector('svg');
        const x = (clientX - svg.getBoundingClientRect().left) * (Number(svg.getAttribute('width') || 1) / svg.getBoundingClientRect().width);
        cross.setAttribute('x1', x);
        cross.setAttribute('x2', x);
        cross.setAttribute('visibility', 'visible');
    }

    const tooltip = chart.querySelector('.mussel-tooltip');
    if (!tooltip.hidden) {
        placeTooltip(chart, tooltip, clientX - bounds.left, clientY - bounds.top);
    }
}

function showItem(chart, target) {
    const tip = JSON.parse(target.dataset.tip);
    const hover = chart.querySelector('.mussel-hover');
    hover?.replaceChildren();
    if (hover && tip.l) {
        const line = document.createElementNS(SVG_NS, 'line');
        line.setAttribute('class', 'mussel-mark-line');
        line.setAttribute('x1', tip.l[0]);
        line.setAttribute('y1', tip.l[1]);
        line.setAttribute('x2', tip.l[2]);
        line.setAttribute('y2', tip.l[3]);
        hover.appendChild(line);
    }

    if (hover && tip.m) {
        for (const [x, y, color] of tip.m) {
            addDot(hover, x, y, color);
        }
    }

    if (hover && target.dataset.mark) {
        const mark = document.createElementNS(SVG_NS, 'rect');
        mark.setAttribute('class', `mussel-mark-${target.dataset.mark}`);
        for (const name of ['x', 'y', 'width', 'height']) {
            mark.setAttribute(name, target.getAttribute(name));
        }

        hover.appendChild(mark);
    }

    if (chart.dataset.tooltip !== 'true') {
        chart.querySelector('.mussel-tooltip').hidden = true;
        return;
    }

    writeTooltip(chart, target.dataset.tip);
}

export function isSafeColor(color) {
    return typeof color === 'string' && /^[A-Za-z0-9 #(),.%/-]{1,64}$/.test(color) && !color.toLowerCase().includes('url(');
}

export function fillTooltip(tooltip, title, rows) {
    tooltip.replaceChildren();
    if (title) {
        const header = document.createElement('div');
        header.className = 'mussel-tooltip-time';
        header.textContent = title;
        tooltip.appendChild(header);
    }

    for (const [color, name, value] of rows) {
        const line = document.createElement('div');
        line.className = 'mussel-tooltip-row';
        if (isSafeColor(color)) {
            const mark = document.createElement('i');
            mark.style.background = color;
            line.appendChild(mark);
        }

        const label = document.createElement('span');
        label.textContent = name;
        const text = document.createElement('b');
        text.textContent = value;
        line.append(label, text);
        tooltip.appendChild(line);
    }

    tooltip.hidden = false;
}

function placeTooltip(chart, tooltip, x, y) {
    const bounds = chart.getBoundingClientRect();
    let left = x + 12;
    if (left + tooltip.offsetWidth > bounds.width) {
        left = x - 12 - tooltip.offsetWidth;
    }

    let top = y + 12;
    if (top + tooltip.offsetHeight > bounds.height) {
        top = y - 12 - tooltip.offsetHeight;
    }

    tooltip.style.left = `${Math.max(left, 0)}px`;
    tooltip.style.top = `${Math.max(top, 0)}px`;
}

function hide(chart) {
    for (const cross of chart.querySelectorAll('.mussel-cross')) {
        cross.setAttribute('visibility', 'hidden');
    }

    chart.querySelector('.mussel-hover')?.replaceChildren();
    hideTip(chart);
}

export function horizontalTooltipLeft(plotLeft, scale, width, tooltipWidth) {
    return Math.max(Math.min((plotLeft * scale) + 8, width - tooltipWidth), 0);
}

export function barEntry(rect) {
    const { y } = rect.dataset;
    return {
        y: y === undefined ? Number(rect.getAttribute('y')) + Number(rect.getAttribute('height')) : Number(y),
        center: Number(rect.getAttribute('x')) + Number(rect.parentNode.dataset.offset)
    };
}

export function plotMatrix(plot) {
    const list = plot?.transform?.baseVal;
    return list?.numberOfItems > 0 ? list.getItem(0).matrix : null;
}
