const SVG_NS = 'http://www.w3.org/2000/svg';
const SUFFIXES = ['K', 'M', 'B', 'T'];
const TAP_SLOP = 5;
const NOWHERE = { x: -1e6, y: -1e6 };
const numberFormats = new Map();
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
        if (state.last !== null && !records.every(record => isOwn(record.target))) {
            state.follow();
        }
    });
    state.flow = () => {
        if (state.last === null) {
            hide(element);
        } else {
            state.follow();
        }
    };
    state.move = e => {
        if (element.dataset.trackball !== 'hover' || isShifted(element)) {
            return;
        }

        if (state.last === null) {
            state.mutations.observe(element, { subtree: true, childList: true, attributes: true });
        }

        state.last = { clientX: e.clientX, clientY: e.clientY };
        state.track(e);
    };
    state.leave = () => {
        state.target = null;
        state.last = null;
        state.mutations.disconnect();
        members(element).forEach(hide);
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
        state.tap = e.pointerType === 'touch' ? null : { x: e.clientX, y: e.clientY };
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
        if (!select && drag === null) {
            return;
        }

        const press = { id: e.pointerId, x: e.clientX, y: e.clientY, svg, inside, moved: false, select, drag, dragging: false };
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

        if (!press.select || press.moved || Math.hypot(e.clientX - press.x, e.clientY - press.y) >= TAP_SLOP) {
            return;
        }

        const point = press.inside ? toViewBox(press.svg, press.x, press.y) : NOWHERE;
        if (point !== null) {
            dotnet.invokeMethodAsync('OnTapAsync', point.x, point.y).catch(() => { });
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

    hide(element);
    delete element.dataset.attached;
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
        show(chart, position, chart === element);
    }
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

    return { kind, value: Number(chart.querySelector('svg').dataset.base) + x };
}

export function fromPosition(chart, position) {
    if (position.kind === 'category') {
        return position.source === chart ? position.index : readCategories(chart).indexOf(position.value);
    }

    return position.value - Number(chart.querySelector('svg').dataset.base);
}

function valueBase(chart, axis) {
    const data = chart.querySelector('svg').dataset;
    return axis === 'secondary'
        ? { base: Number(data.secondaryValueBase), scale: Number(data.secondaryValueScale ?? 1) }
        : { base: Number(data.valueBase), scale: Number(data.valueScale ?? 1) };
}

function plotOf(chart, group) {
    return group.closest?.('.mussel-plot') ?? chart.querySelector(group.dataset.axis === 'secondary' ? '.mussel-plot[data-axis="secondary"]' : '.mussel-plot:not([data-axis])');
}

function matrixOf(item, matrix) {
    return (item.plot ? plotMatrix(item.plot) : null) ?? matrix;
}

export function readSeries(chart) {
    return [...chart.querySelectorAll('.mussel-series')].map(group => {
        const { base, scale } = valueBase(chart, group.dataset.axis);
        const step = group.dataset.step !== undefined;
        const values = new Map();
        for (const line of group.querySelectorAll('.mussel-stroke path')) {
            const originals = line.dataset.values?.split(' ');
            pathPoints(line.getAttribute('d') ?? '').forEach(([x, y], index) => {
                if (!(step && (index % 2 === 1))) {
                    values.set(x, { y, value: originals ? Number(originals[index]) : (y / scale) + base });
                }
            });
        }

        const range = group.dataset.kind === 'RangeBar';
        for (const rect of group.querySelectorAll('.mussel-bars rect')) {
            values.set(Number(rect.getAttribute('x')), barEntry(rect, range, base, scale));
        }

        for (const marker of group.querySelectorAll('.mussel-markers > *')) {
            if (marker.dataset.outside !== 'true') {
                values.set(Number(marker.dataset.x), markerEntry(marker, base, scale));
            }
        }

        return {
            title: group.dataset.title ?? '',
            color: group.dataset.color ?? '#B5B3AA',
            format: group.dataset.format ?? '',
            kind: group.dataset.kind ?? 'Line',
            group,
            plot: plotOf(chart, group),
            base,
            scale,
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

function show(chart, position, active) {
    const matrix = plotMatrix(chart.querySelector('.mussel-plot'));
    const series = readSeries(chart);
    if (isShifted(chart) || !matrix || series.length === 0 || (chart.dataset.xKind ?? 'time') !== position.kind || series.every(isPoints)) {
        hide(chart);
        return;
    }

    const target = fromPosition(chart, position);
    const x = nearest(series, target);
    const horizontal = chart.dataset.orientation === 'horizontal';
    const bounds = clipBounds(chart);
    const view = viewOf(chart);
    const seen = seenBounds(bounds, view);
    const reach = view !== null && active ? Math.abs(horizontal ? matrix.b : matrix.a) / 2 : 0;
    const along = horizontal ? (matrix.b * x) + matrix.f : (matrix.a * x) + matrix.e;
    const tolerance = position.kind === 'category' ? 0 : spacing(series);
    if (x === null || !within(along, (horizontal ? seen.top : seen.left) - reach, (horizontal ? seen.bottom : seen.right) + reach) || (!active && Math.abs(x - target) > tolerance)) {
        hide(chart);
        return;
    }

    placeCross(chart, horizontal ? null : along, horizontal ? along : null);

    const hover = chart.querySelector('.mussel-hover');
    hover.replaceChildren();
    const { dots, rows } = hoverEntries(series, x, matrix, bounds, chart.dataset.culture);
    for (const [dotX, dotY, color] of dots) {
        addDot(hover, dotX, dotY, color);
    }

    const tooltip = chart.querySelector('.mussel-tooltip');
    if (chart.dataset.tooltip !== 'true' || (!active && chart.dataset.groupMode !== 'tooltip')) {
        tooltip.hidden = true;
        return;
    }

    fillTooltip(tooltip, formatPosition(chart, x), rows);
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

export function hoverEntries(series, x, matrix, bounds, culture) {
    const dots = [];
    const rows = [];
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

        rows.push([item.color, item.title, formatEntry(item, entry, culture)]);
    }

    return { dots, rows };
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
                best = { item, marker, x, y, matrix: own };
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

    const own = best.matrix;
    const px = (own.a * best.x) + (own.c * best.y) + own.e;
    const py = (own.b * best.x) + (own.d * best.y) + own.f;
    placeCross(chart, px, py);
    const hover = chart.querySelector('.mussel-hover');
    hover.replaceChildren();
    addDot(hover, px, py, best.item.color);

    const tooltip = chart.querySelector('.mussel-tooltip');
    if (chart.dataset.tooltip !== 'true') {
        tooltip.hidden = true;
        return;
    }

    fillTooltip(tooltip, formatPosition(chart, best.x), [[best.item.color, best.item.title, formatEntry(best.item, markerEntry(best.marker, best.item.base, best.item.scale), chart.dataset.culture)]]);
    const svg = chart.querySelector('svg');
    const scale = svg.getBoundingClientRect().width / Number(svg.getAttribute('width') || 1);
    placeTooltip(chart, tooltip, (px - (view?.x ?? 0)) * scale, (py - (view?.y ?? 0)) * scale);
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

function formatEntry(item, entry, culture) {
    if (item.kind === 'RangeBar') {
        return `${formatValue(entry.low, item.format, culture)} – ${formatValue(entry.high, item.format, culture)}`;
    }

    const text = formatValue(entry.value, item.format, culture);
    return entry.size === undefined ? text : `${text} (${compact(Number(entry.size), culture)})`;
}

export function formatPosition(chart, x) {
    const kind = chart.dataset.xKind ?? 'time';
    if (kind === 'category') {
        return readCategories(chart)[x] ?? '';
    }

    const position = Number(chart.querySelector('svg').dataset.base) + x;
    if (kind === 'number') {
        return formatValue(position, chart.dataset.xFormat, chart.dataset.culture);
    }

    return formatTime(position, offsetAt(chart.dataset.offset, chart.dataset.offsetChanges, position), chart.dataset.timeFormat ?? 'HH:mm:ss');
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

    const bounds = element.getBoundingClientRect();
    const cross = element.querySelector('.mussel-cross');
    if (cross) {
        const svg = element.querySelector('svg');
        const x = (event.clientX - svg.getBoundingClientRect().left) * (Number(svg.getAttribute('width') || 1) / svg.getBoundingClientRect().width);
        cross.setAttribute('x1', x);
        cross.setAttribute('x2', x);
        cross.setAttribute('visibility', 'visible');
    }

    const tooltip = element.querySelector('.mussel-tooltip');
    if (!tooltip.hidden) {
        placeTooltip(element, tooltip, event.clientX - bounds.left, event.clientY - bounds.top);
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

    const tooltip = chart.querySelector('.mussel-tooltip');
    if (chart.dataset.tooltip !== 'true') {
        tooltip.hidden = true;
        return;
    }

    fillTooltip(tooltip, tip.t, tip.r);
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
    const tooltip = chart.querySelector('.mussel-tooltip');
    if (tooltip) {
        tooltip.hidden = true;
    }
}

function formatValue(value, format, culture) {
    let prefix = '';
    let suffix = '';
    let spec = format ?? '';
    const open = spec.indexOf('{');
    if (open >= 0) {
        const close = spec.indexOf('}', open);
        const inner = spec.substring(open + 1, close);
        const colon = inner.indexOf(':');
        prefix = spec.substring(0, open);
        suffix = spec.substring(close + 1);
        spec = colon >= 0 ? inner.substring(colon + 1) : '';
    }

    const kind = spec.charAt(0).toUpperCase();
    const digits = spec.length > 1 ? Number(spec.substring(1)) : 2;
    let text;
    if (kind === 'N' || kind === 'F') {
        text = numberFormat(culture, kind, digits).format(value);
    } else if (kind === 'P') {
        text = numberFormat(culture, 'P', digits).format(value);
    } else {
        text = compact(value, culture);
    }

    return prefix + text + suffix;
}

export function compact(value, culture) {
    const magnitude = Math.abs(value);
    if (!(magnitude > 0)) {
        return '0';
    }

    if (magnitude < 1e-6) {
        const [digits, power] = String(magnitude).split('e');
        let mantissa = roundDecimal(Number(digits), 2);
        let exponent = Number(power);
        if (mantissa >= 10) {
            mantissa = roundDecimal(mantissa / 10, 2);
            exponent++;
        }

        return `${numberFormat(culture, 'C', 2).format(value < 0 ? -mantissa : mantissa)}e${exponent}`;
    }

    if (magnitude < 1) {
        const places = 2 - Math.floor(Math.log10(magnitude));
        const small = roundDecimal(magnitude, places);
        return numberFormat(culture, 'C', places).format(value < 0 ? -small : small);
    }

    if (magnitude < 10000) {
        const plain = roundDecimal(magnitude, 2);
        return numberFormat(culture, 'C', 2).format(value < 0 ? -plain : plain);
    }

    let unit = 0;
    let scaled = magnitude / 1000;
    while (scaled >= 1000 && unit < SUFFIXES.length - 1) {
        scaled /= 1000;
        unit++;
    }

    let rounded = roundCompact(scaled);
    if (rounded >= 1000 && unit < SUFFIXES.length - 1) {
        unit++;
        rounded = roundCompact(rounded / 1000);
    }

    const shown = Number(rounded.toPrecision(15));
    const text = numberFormat(culture, 'C', rounded >= 100 ? 0 : 2).format(value < 0 ? -shown : shown);
    return text + SUFFIXES[unit];
}

function numberFormat(culture, kind, digits) {
    const key = `${culture ?? ''}|${kind}|${digits}`;
    let format = numberFormats.get(key);
    if (format === undefined) {
        format = new Intl.NumberFormat(culture || undefined, kind === 'C'
            ? { maximumFractionDigits: digits, useGrouping: true }
            : kind === 'P'
                ? { style: 'percent', minimumFractionDigits: digits, maximumFractionDigits: digits }
                : { minimumFractionDigits: digits, maximumFractionDigits: digits, useGrouping: kind === 'N' });
        numberFormats.set(key, format);
    }

    return format;
}

function roundCompact(value) {
    return value >= 100 ? Math.round(value) : roundDecimal(value, value >= 10 ? 1 : 2);
}

function roundDecimal(value, digits) {
    return Number(`${Math.round(Number(`${value}e${digits}`))}e-${digits}`);
}

export function horizontalTooltipLeft(plotLeft, scale, width, tooltipWidth) {
    return Math.max(Math.min((plotLeft * scale) + 8, width - tooltipWidth), 0);
}

function markerEntry(marker, base, scale) {
    const y = Number(marker.dataset.y);
    return { y, value: marker.dataset.v === undefined ? (y / scale) + base : Number(marker.dataset.v), size: marker.dataset.size };
}

export function barEntry(rect, range, base, scale) {
    const value = Number(rect.dataset.v);
    const center = Number(rect.getAttribute('x')) + Number(rect.parentNode.dataset.offset);
    const low = Number(rect.getAttribute('y'));
    if (range) {
        return rect.dataset.low === undefined
            ? { y: (value - base) * scale, value, low: (low / scale) + base, high: value, center }
            : { y: Number(rect.dataset.y), value, low: Number(rect.dataset.low), high: value, center };
    }

    const high = low + Number(rect.getAttribute('height'));
    return { y: rect.dataset.y === undefined ? (value < 0 ? low : high) : Number(rect.dataset.y), value, center };
}

export function plotMatrix(plot) {
    const list = plot?.transform?.baseVal;
    return list?.numberOfItems > 0 ? list.getItem(0).matrix : null;
}

export function offsetAt(offset, changes, seconds) {
    const list = changes ? changes.split(' ') : [];
    let low = 0;
    let high = list.length;
    while (low < high) {
        const middle = (low + high) >> 1;
        if (seconds < Number(list[middle].split(',')[0])) {
            high = middle;
        } else {
            low = middle + 1;
        }
    }

    return low < list.length ? Number(list[low].split(',')[1]) : Number(offset ?? 0);
}

export function formatTime(seconds, offset, format) {
    const date = new Date((seconds + (offset * 60)) * 1000);
    const pad = (n, width) => String(n).padStart(width, '0');
    return format.replace(/yyyy|HH|mm|ss|M|d/g, token => {
        switch (token) {
            case 'yyyy': return String(date.getUTCFullYear());
            case 'HH': return pad(date.getUTCHours(), 2);
            case 'mm': return pad(date.getUTCMinutes(), 2);
            case 'ss': return pad(date.getUTCSeconds(), 2);
            case 'M': return String(date.getUTCMonth() + 1);
            default: return String(date.getUTCDate());
        }
    });
}
