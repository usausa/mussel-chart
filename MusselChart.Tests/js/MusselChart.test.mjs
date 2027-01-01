import { test } from 'node:test';
import assert from 'node:assert/strict';
import { attach, attachKeys, barEntry, clipBounds, colorAt, fillTooltip, fromPosition, horizontalTooltipLeft, hoverDots, inView, isSafeColor, nearestMarker, pathPoints, plotMatrix, readSeries, seenBounds, toPosition, viewOf, zoneOf } from '../../MusselChart/wwwroot/MusselChart.js';

const parentNode = { dataset: { offset: '0.5' } };
const rect = (attributes, dataset) => ({ getAttribute: (name) => attributes[name] ?? null, dataset, parentNode });

test('hover dots leave out the points outside the clip and the series without a point there', () => {
    const matrix = { a: 10, b: 0, c: 0, d: -1, e: 50, f: 200 };
    const bounds = { left: 40, top: 8, right: 600, bottom: 212 };
    const series = [
        { color: '#111', kind: 'Line', values: new Map([[1, { y: 100 }]]) },
        { color: '#222', kind: 'Line', values: new Map([[1, { y: 250 }]]) },
        { color: '#333', kind: 'Line', values: new Map([[2, { y: 100 }]]) },
        { color: '#444', kind: 'Bar', values: new Map([[1, { y: 50, center: 1.5 }]]) },
    ];

    assert.deepEqual(hoverDots(series, 1, matrix, bounds), [[60, 100, '#111'], [65, 150, '#444']]);
});

test('the nearest marker is chosen among the markers inside the clip', () => {
    const marker = (x, y) => ({ dataset: { x: String(x), y: String(y) } });
    const inside = marker(2, 50);
    const outside = marker(1, 150);
    const matrix = { a: 10, b: 0, c: 0, d: -1, e: 0, f: 100 };
    const bounds = { left: 0, top: 0, right: 100, bottom: 100 };

    const item = { group: { querySelectorAll: () => [outside, inside] } };
    assert.deepEqual(nearestMarker([item], matrix, matrix, bounds, 10, -50), { item, x: 2, y: 50, matrix, fill: null });
    assert.equal(nearestMarker([{ group: { querySelectorAll: () => [outside] } }], matrix, matrix, bounds, 10, -50), null);
});

test('a marker drawn past an end of the plot is neither found nor read', () => {
    const inside = { dataset: { x: '2', y: '50' } };
    const past = { dataset: { x: '1', y: '50', outside: 'true' } };
    const matrix = { a: 10, b: 0, c: 0, d: -1, e: 0, f: 100 };
    const bounds = { left: 0, top: 0, right: 100, bottom: 100 };
    const group = {
        dataset: { color: '#fff', kind: 'Bubble' },
        querySelectorAll: (selector) => (selector === '.mussel-markers > *' ? [past, inside] : []),
    };
    const chart = { querySelectorAll: () => [group], querySelector: () => null };

    assert.equal(nearestMarker([{ group }], matrix, matrix, bounds, 10, -50).x, 2);
    assert.equal(nearestMarker([{ group: { querySelectorAll: () => [past] } }], matrix, matrix, bounds, 10, -50), null);
    assert.deepEqual([...readSeries(chart)[0].values.keys()], [2]);
});

test('colors of styles keep the safe characters and leave out urls', () => {
    for (const color of ['#5794F2', 'rgb(87 148 242 / 80%)', 'var(--brand)', 'a'.repeat(64)]) {
        assert.equal(isSafeColor(color), true, color);
    }

    for (const color of ['url(//example.com/x.png)', 'URL(x)', 'a'.repeat(65), '', 'red; position: fixed', null]) {
        assert.equal(isSafeColor(color), false, String(color));
    }
});

test('a tooltip row whose color is not safe has no mark', () => {
    const saved = globalThis.document;
    globalThis.document = {
        createElement: (name) => ({ name, style: {}, children: [], appendChild(child) { this.children.push(child); }, append(...items) { this.children.push(...items); } }),
    };
    try {
        const tooltip = { children: [], hidden: true, replaceChildren() { this.children = []; }, appendChild(child) { this.children.push(child); } };

        fillTooltip(tooltip, null, [['#123456', 'a', '1'], ['red;background:url(x)', 'b', '2']]);

        assert.deepEqual(tooltip.children.map((row) => row.children.filter((child) => child.name === 'i').map((child) => child.style.background)), [['#123456'], []]);
        assert.equal(tooltip.hidden, false);
    } finally {
        globalThis.document = saved;
    }
});

test('the clip bounds come from the rect of the clip path', () => {
    const attributes = { x: '40', y: '6', width: '590', height: '216' };
    const chart = { querySelector: (selector) => (selector === 'clipPath rect' ? { getAttribute: (name) => attributes[name] } : null) };

    assert.deepEqual(clipBounds(chart), { left: 40, top: 6, right: 630, bottom: 222 });
});

test('the first width and the ones after it are sent with the zone of the browser', () => {
    const saved = [globalThis.ResizeObserver, globalThis.MutationObserver, globalThis.cancelAnimationFrame, globalThis.requestAnimationFrame];
    const calls = [];
    let resize = null;
    globalThis.ResizeObserver = class { constructor(heard) { resize = heard; } observe() { } disconnect() { } };
    globalThis.MutationObserver = class { observe() { } disconnect() { } };
    globalThis.cancelAnimationFrame = () => { };
    globalThis.requestAnimationFrame = draw => draw();
    try {
        const element = { dataset: {}, addEventListener() { }, removeEventListener() { }, closest: () => null, querySelectorAll: () => [], querySelector: () => null };
        attach(element, { invokeMethodAsync: async (...args) => { calls.push(args); } });
        for (const width of [0, 640.6, 640.2, 500]) {
            resize([{ contentRect: { width } }]);
        }

        const id = Intl.DateTimeFormat().resolvedOptions().timeZone;
        const offset = -new Date().getTimezoneOffset();
        assert.deepEqual(calls, [['OnResize', 640, id, offset], ['OnResize', 500, id, offset]]);
        assert.deepEqual(zoneOf(), { id, offset });
    } finally {
        [globalThis.ResizeObserver, globalThis.MutationObserver, globalThis.cancelAnimationFrame, globalThis.requestAnimationFrame] = saved;
    }
});

test('the root loses its mark when the script is disposed', () => {
    const saved = [globalThis.ResizeObserver, globalThis.MutationObserver, globalThis.cancelAnimationFrame];
    globalThis.ResizeObserver = class { observe() { } disconnect() { } };
    globalThis.MutationObserver = class { observe() { } disconnect() { } };
    globalThis.cancelAnimationFrame = () => { };
    try {
        const element = { dataset: {}, addEventListener() { }, removeEventListener() { }, closest: () => null, querySelectorAll: () => [], querySelector: () => null };

        const attached = attach(element, null);
        const marked = Object.hasOwn(element.dataset, 'attached');
        attached.dispose();

        assert.deepEqual([marked, Object.hasOwn(element.dataset, 'attached')], [true, false]);
    } finally {
        [globalThis.ResizeObserver, globalThis.MutationObserver, globalThis.cancelAnimationFrame] = saved;
    }
});

test('the dot of a bar is on its upper end, or on the value that a cut bar or a bar below zero keeps', () => {
    assert.deepEqual(barEntry(rect({ x: '1', y: '10', height: '4' }, {})), { y: 14, center: 1.5, color: null });
    assert.deepEqual(barEntry(rect({ x: '2', y: '-3', height: '3' }, { y: '-3' })), { y: -3, center: 2.5, color: null });
    assert.deepEqual(barEntry(rect({ x: '1', y: '0', height: '600' }, { y: '700' })), { y: 700, center: 1.5, color: null });
});

test('a dot takes the color of its height, and a bar its own', () => {
    const tones = ['#000', '10', '#111', '20', '#222'];
    assert.deepEqual([9.9, 10, 19.9, 20, 1e9, -1e9].map(y => colorAt({ color: '#fff', tones }, y)), ['#000', '#111', '#111', '#222', '#222', '#000']);
    assert.equal(colorAt({ color: '#fff', tones: ['#111'] }, 5), '#111');
    assert.equal(colorAt({ color: '#fff', tones: null }, 5), '#fff');

    const matrix = { a: 1, b: 0, c: 0, d: 1, e: 0, f: 0 };
    const bounds = { left: 0, top: 0, right: 100, bottom: 100 };
    const series = [
        { color: '#fff', tones, values: new Map([[1, { y: 15 }]]) },
        { color: '#fff', tones, values: new Map([[1, { y: 15, center: 2, color: '#333' }]]) },
    ];
    assert.deepEqual(hoverDots(series, 1, matrix, bounds).map(dot => dot[2]), ['#111', '#333']);
});

test('a series reads the places of its lines, bars and markers with its color, kind and plot', () => {
    const element = (attributes, dataset = {}) => ({ getAttribute: (name) => attributes[name] ?? null, dataset });
    const plots = { undefined: { name: 'primary' }, secondary: { name: 'secondary' } };
    const parts = {
        '.mussel-stroke path': [element({ d: 'M0,0 1,65' }), element({ d: 'M2,3' }), element({})],
        '.mussel-bars rect': [rect({ x: '3', y: '0', height: '5' }, {})],
        '.mussel-markers > *': [element({}, { x: '4', y: '10' })],
    };
    const group = (axis, dataset) => ({ dataset: { ...dataset, axis }, closest: () => plots[axis], querySelectorAll: (selector) => (axis === undefined ? parts[selector] : []) });
    const groups = [group(undefined, { color: '#fff', kind: 'Bar' }), group('secondary', { tones: '["#000","1","#111"]' })];

    const [first, second] = readSeries({ querySelectorAll: () => groups, querySelector: () => null });

    assert.deepEqual([...first.values], [[0, { y: 0 }], [1, { y: 65 }], [2, { y: 3 }], [3, { y: 5, center: 3.5, color: null }], [4, { y: 10 }]]);
    assert.deepEqual([first.color, first.kind, first.group, first.plot], ['#fff', 'Bar', groups[0], plots.undefined]);
    assert.deepEqual([first.tones, second.tones], [null, ['#000', '1', '#111']]);
    assert.deepEqual([second.color, second.kind, second.group, second.plot], ['#B5B3AA', 'Line', groups[1], plots.secondary]);
});

test('a band reads both of its edges and has a dot on each', () => {
    const read = (d, step) => {
        const area = { getAttribute: (name) => (name === 'd' ? d : null), dataset: {} };
        const group = { dataset: { color: '#fff', kind: 'RangeArea', ...step }, closest: () => null, querySelectorAll: (selector) => (selector === '.mussel-fill path' ? [area] : []) };
        return readSeries({ querySelectorAll: () => [group], querySelector: () => null });
    };

    const series = read('M0,30 1,50 1,20 0,10Z', {});
    assert.deepEqual([...series[0].values], [[0, { y: 30, low: 10 }], [1, { y: 50, low: 20 }]]);
    assert.deepEqual([...read('M0,30 1,30 1,50 1,20 1,10 0,10Z', { step: 'true' })[0].values], [[0, { y: 30, low: 10 }], [1, { y: 50, low: 20 }]]);

    assert.deepEqual([...read('M0,30 0,50 1,50 1,20 0,20 0,10Z', { step: 'true' })[0].values], [[0, { y: 30, low: 10 }], [1, { y: 50, low: 20 }]]);

    const matrix = { a: 10, b: 0, c: 0, d: -1, e: 0, f: 100 };
    const item = { ...series[0], plot: null };
    assert.deepEqual(hoverDots([item], 1, matrix, { left: 0, top: 0, right: 100, bottom: 100 }), [[10, 50, '#fff'], [10, 80, '#fff']]);
    assert.deepEqual(hoverDots([item], 1, matrix, { left: 0, top: 60, right: 100, bottom: 100 }), [[10, 80, '#fff']]);
});

test('a marker colored by its value keeps that color for its dot', () => {
    const marker = { dataset: { x: '1', y: '5' }, getAttribute: (name) => (name === 'fill' ? '#333' : null) };
    const read = (dataset) => {
        const group = { dataset: { color: '#fff', kind: 'Scatter', ...dataset }, closest: () => null, querySelectorAll: (selector) => (selector === '.mussel-markers > *' ? [marker] : []) };
        return [...readSeries({ querySelectorAll: () => [group], querySelector: () => null })[0].values];
    };

    assert.deepEqual(read({ tones: '["#000","10","#111"]' }), [[1, { y: 5, color: '#333' }]]);
    assert.deepEqual(read({}), [[1, { y: 5 }]]);
});

test('a numeric position adds the base of its chart', () => {
    const chart = (base) => ({ dataset: { xKind: 'number' }, querySelector: () => ({ dataset: { base } }) });
    const position = toPosition(chart('1000000'), 2);
    assert.deepEqual(position, { kind: 'number', value: 1000002 });
    assert.equal(fromPosition(chart('999990'), position), 12);
});

test('a position is carried between charts of different scales', () => {
    const chart = (base, positionScale) => ({ dataset: { xKind: 'number' }, querySelector: () => ({ dataset: { base, positionScale } }) });
    const position = toPosition(chart('1000000', '0.01'), 2);
    assert.deepEqual(position, { kind: 'number', value: 1000200 });
    assert.equal(fromPosition(chart('999990', '10'), position), 2100);
    assert.equal(fromPosition(chart('999990'), position), 210);
});

test('a step line reads its points and leaves out the corners between them', () => {
    const read = (step, points) => {
        const line = { getAttribute: (name) => (name === 'd' ? points : null), dataset: {} };
        const group = {
            dataset: { color: '#fff', kind: 'Line', step },
            querySelectorAll: (selector) => (selector === '.mussel-stroke path' ? [line] : []),
        };
        const chart = { querySelectorAll: () => [group], querySelector: () => null };
        return [...readSeries(chart)[0].values].map(([x, entry]) => [x, entry.y]);
    };

    assert.deepEqual(read('after', 'M0,0 1,0 1,2 2,2 2,1'), [[0, 0], [1, 2], [2, 1]]);
    assert.deepEqual(read('before', 'M0,0 0,2 1,2 1,1 2,1'), [[0, 0], [1, 2], [2, 1]]);
    assert.deepEqual(read(undefined, 'M0,0 0,2 1,2'), [[0, 2], [1, 2]]);
});

test('a horizontal tooltip starts at the plot and stays inside the chart', () => {
    assert.equal(horizontalTooltipLeft(40, 1, 640, 100), 48);
    assert.equal(horizontalTooltipLeft(40, 2, 640, 100), 88);
    assert.equal(horizontalTooltipLeft(40, 1, 120, 100), 20);
    assert.equal(horizontalTooltipLeft(40, 1, 80, 100), 0);
});

test('a chart finds its own category by its place even when names repeat', () => {
    const chart = { dataset: { xKind: 'category', categories: '["","",""]' } };
    const other = { dataset: { xKind: 'category', categories: '["","",""]' } };
    const position = toPosition(chart, 2);
    assert.equal(fromPosition(chart, position), 2);
    assert.equal(fromPosition(other, position), 0);
    const named = { dataset: { xKind: 'category', categories: '["a","b","c"]' } };
    const partner = { dataset: { xKind: 'category', categories: '["c","b","a"]' } };
    assert.equal(fromPosition(partner, toPosition(named, 2)), 0);
});

test('the plot matrix is read without rewriting the transform', () => {
    const matrix = { a: 2, d: -3 };
    const baseVal = { numberOfItems: 1, getItem: () => ({ matrix }), consolidate: () => assert.fail('consolidate rewrites the attribute in Firefox') };
    assert.equal(plotMatrix({ transform: { baseVal } }), matrix);
    assert.equal(plotMatrix({ transform: { baseVal: { numberOfItems: 0 } } }), null);
    assert.equal(plotMatrix(null), null);
});

test('a smooth line reads the end points of its curves and leaves out the control points', () => {
    assert.deepEqual(pathPoints('M0,1 C0.333,1.5 0.667,2 1,2 L1,3 C1.5,3 2.5,0 3,0'), [[0, 1], [1, 2], [1, 3], [3, 0]]);
    assert.deepEqual(pathPoints('M0,1E-07 1,-2.5E+08'), [[0, 1e-7], [1, -2.5e8]]);
    assert.deepEqual(pathPoints(''), []);
});

test('points outside the plots find the plot of their axis', () => {
    const plots = { '.mussel-plot[data-axis="secondary"]': { name: 'secondary' }, '.mussel-plot:not([data-axis])': { name: 'primary' } };
    const group = (axis) => ({ dataset: { color: '#fff', kind: 'Scatter', axis }, closest: () => null, querySelectorAll: () => [] });
    const chart = {
        querySelectorAll: () => [group(undefined), group('secondary')],
        querySelector: (selector) => plots[selector] ?? null,
    };

    assert.deepEqual(readSeries(chart).map((item) => item.plot.name), ['primary', 'secondary']);
});

test('hover dots of each series take the matrix of its own plot', () => {
    const plot = (matrix) => ({ transform: { baseVal: { numberOfItems: 1, getItem: () => ({ matrix }) } } });
    const primary = { a: 10, b: 0, c: 0, d: -1, e: 50, f: 200 };
    const secondary = { a: 10, b: 0, c: 0, d: -100, e: 50, f: 200 };
    const bounds = { left: 0, top: 0, right: 600, bottom: 300 };
    const series = [
        { color: '#111', kind: 'Line', plot: plot(primary), values: new Map([[1, { y: 100 }]]) },
        { color: '#222', kind: 'Line', plot: plot(secondary), values: new Map([[1, { y: 1 }]]) },
    ];

    assert.deepEqual(hoverDots(series, 1, primary, bounds), [[60, 100, '#111'], [60, 100, '#222']]);
});

test('the nearest point is measured with the matrices of the plot of its axis', () => {
    const plot = (matrix) => ({ transform: { baseVal: { numberOfItems: 1, getItem: () => ({ matrix }) } }, getScreenCTM: () => matrix });
    const primary = { a: 10, b: 0, c: 0, d: -1, e: 0, f: 100 };
    const secondary = { a: 10, b: 0, c: 0, d: -100, e: 0, f: 100 };
    const marker = (x, y) => ({ dataset: { x: String(x), y: String(y) } });
    const near = marker(2, 0.5);
    const far = marker(2, 90);
    const bounds = { left: 0, top: 0, right: 100, bottom: 100 };
    const series = [
        { group: { querySelectorAll: () => [far] }, plot: plot(primary) },
        { group: { querySelectorAll: () => [near] }, plot: plot(secondary) },
    ];

    const best = nearestMarker(series, primary, primary, bounds, 20, 50);

    assert.deepEqual([best.item, best.x, best.y, best.matrix], [series[1], 2, 0.5, secondary]);
});

function pointerChart(dataset, run, prepare) {
    const { fire, chart, calls, close } = openPointerChart(dataset, prepare);
    try {
        run(fire, chart);
    } finally {
        close();
    }

    return calls;
}

async function heldChart(dataset, run) {
    const { fire, chart, calls, close } = openPointerChart(dataset);
    try {
        await run(fire, chart);
    } finally {
        close();
    }

    return calls;
}

function openPointerChart(dataset, prepare) {
    const saved = [globalThis.ResizeObserver, globalThis.MutationObserver, globalThis.cancelAnimationFrame, globalThis.DOMPoint, globalThis.document, globalThis.window, globalThis.Node];
    const keys = new Map();
    const scrolls = new Map();
    const downs = new Map();
    const ups = new Map();
    const heard = { scroll: scrolls, keydown: keys, pointerdown: downs, pointerup: ups };
    const probes = [];
    const observers = [];
    const watched = [];
    const pending = [];
    globalThis.window = {
        addEventListener: (name, handler, capture) => heard[name].set(handler, capture),
        removeEventListener: (name, handler, capture) => {
            const map = heard[name];
            if (map.get(handler) === capture) {
                map.delete(handler);
            }
        }
    };
    globalThis.Node = { ELEMENT_NODE: 1 };
    globalThis.document = {
        createElementNS: () => ({ attributes: {}, children: [], setAttribute(name, value) { this.attributes[name] = value; }, appendChild(child) { this.children.push(child); } }),
        querySelectorAll: () => [],
        elementFromPoint: (x, y) => {
            probes.push([x, y]);
            return null;
        }
    };
    globalThis.ResizeObserver = class { observe() { } disconnect() { } };
    globalThis.MutationObserver = class {
        constructor(callback) {
            observers.push(callback);
            watched.push(null);
            pending.push([]);
            this.index = watched.length - 1;
        }

        observe(target, options) { watched[this.index] = options; }

        disconnect() { watched[this.index] = null; }

        takeRecords() { return pending[this.index].splice(0); }
    };
    globalThis.cancelAnimationFrame = () => { };
    globalThis.DOMPoint = class {
        constructor(x, y) {
            this.x = x;
            this.y = y;
        }

        matrixTransform(m) {
            return { x: (m.a * this.x) + (m.c * this.y) + m.e, y: (m.b * this.x) + (m.d * this.y) + m.f };
        }
    };
    const listeners = {};
    const calls = [];
    const answers = [];
    const captures = new Set();
    const phases = new Map();
    const classes = new Set();
    const pans = [false, true].map(clipped => ({ style: { translate: '' }, parentNode: { style: { clipPath: '' }, hasAttribute: name => clipped && name === 'clip-path' } }));
    const groups = pans.flatMap(pan => [pan, pan.parentNode]);
    const layer = {
        dataset: { plot: '50 10 450 200' },
        children: [],
        get firstElementChild() { return this.children[0] ?? null; },
        appendChild(child) { this.children.push(child); },
        replaceChildren(...children) { this.children = children; }
    };
    const clip = { x: 47, y: 7, width: 413, height: 196 };
    const labels = { x: 30, y: 206, width: 425, height: 14 };
    const axis = { closest: selector => (selector === '.mussel-pan-area' ? axis : null) };
    const ctm = { a: 2, b: 0, c: 0, d: 2, e: -10, f: -20 };
    const svg = { contains: target => target === 'plot' || target === axis, getScreenCTM: () => ({ inverse: () => ctm }), viewBox: { baseVal: { width: 500, height: 240 } } };
    const parts = { svg, '.mussel-range': layer, '.mussel-pan-axis': { getBBox: () => labels }, 'clipPath rect': { getAttribute: name => String(clip[name]) } };
    const lists = { '.mussel-pan': () => pans, 'g[style]': () => groups.filter(({ style }) => Object.values(style).some(Boolean)) };
    const element = {
        dataset,
        classList: { add: name => classes.add(name), remove: name => classes.delete(name), contains: name => classes.has(name) },
        setPointerCapture: id => captures.add(id),
        hasPointerCapture: id => captures.has(id),
        releasePointerCapture: id => captures.delete(id),
        addEventListener: (name, handler, capture = false) => {
            (listeners[name] ??= []).push(handler);
            phases.set(handler, capture);
        },
        removeEventListener: (name, handler, capture = false) => {
            const list = listeners[name] ?? [];
            const index = list.indexOf(handler);
            if (index >= 0 && phases.get(handler) === capture) {
                list.splice(index, 1);
            }
        },
        contains: () => false,
        closest: () => null,
        querySelectorAll: selector => lists[selector]?.() ?? [],
        querySelector: selector => parts[selector] ?? null
    };
    prepare?.({ element, parts, lists });
    const attached = attach(element, {
        invokeMethodAsync: (...args) => {
            calls.push(args);
            return new Promise((resolve, reject) => answers.push({ resolve, reject }));
        }
    });
    const fire = (name, e) => [...(listeners[name] ?? [])].forEach(handler => handler({ isPrimary: true, button: 0, pointerId: 1, pointerType: 'mouse', target: 'plot', ...e }));
    const press = key => {
        const e = { key, prevented: false, stopped: false, preventDefault() { this.prevented = true; }, stopPropagation() { this.stopped = true; } };
        [...keys.keys()].forEach(handler => handler(e));
        return e;
    };
    const scroll = () => [...scrolls.keys()].forEach(handler => handler({}));
    const beside = (name, e) => [...heard[name].keys()].forEach(handler => handler({ isPrimary: true, button: 0, pointerId: 1, target: 'elsewhere', ...e }));
    const shown = () => {
        const clip = layer.firstElementChild;
        assert.deepEqual(pans.map(pan => pan.parentNode.style.clipPath), [clip === null ? '' : `url(#${clip.attributes.id})`, '']);
        assert.equal(pans[0].style.translate, pans[1].style.translate);
        return { shift: pans[0].style.translate, clip: clip?.children[0].attributes.d ?? '', classes: [...classes].sort() };
    };
    const close = () => {
        try {
            attached.dispose();
        } finally {
            [globalThis.ResizeObserver, globalThis.MutationObserver, globalThis.cancelAnimationFrame, globalThis.DOMPoint, globalThis.document, globalThis.window, globalThis.Node] = saved;
        }
    };
    return { fire, calls, close, chart: { element, lists, layer, axis, pans, parts, captures, phases, classes, keys, scrolls, ctm, scroll, press, beside, heard, shown, answers, probes, observers, watched, pending, listeners, dataset, attached } };
}

test('a press that moves less than five pixels is sent as one tap at the press in svg coordinates', () => {
    let captured = null;
    const calls = pointerChart({ select: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        captured = chart.captures.size;
        fire('pointermove', { clientX: 104, clientY: 52.9 });
        fire('pointerup', { clientX: 104, clientY: 52.9 });
    });

    assert.equal(captured, 0);
    assert.deepEqual(calls, [['OnTapAsync', 190, 80, null]]);
});

test('a press that moves five pixels is not a tap even when it comes back', () => {
    const calls = pointerChart({ select: '' }, fire => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 104, clientY: 53 });
        fire('pointermove', { clientX: 100, clientY: 50 });
        fire('pointerup', { clientX: 100, clientY: 50 });
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointerup', { clientX: 104, clientY: 53 });
    });

    assert.deepEqual(calls, []);
});

test('a chart without selection sends no taps', () => {
    const calls = pointerChart({}, fire => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointerup', { clientX: 100, clientY: 50 });
    });

    assert.deepEqual(calls, []);
});

test('only a press of the primary button inside the svg starts a tap', () => {
    const calls = pointerChart({ select: '' }, fire => {
        for (const press of [{ button: 2 }, { isPrimary: false }, { target: 'legend' }]) {
            fire('pointerdown', { clientX: 100, clientY: 50, ...press });
            fire('pointerup', { clientX: 100, clientY: 50, ...press });
        }
    });

    assert.deepEqual(calls, []);
});

test('a drag of five pixels or more draws a band over the full height of the plot and sends the range on release', () => {
    let drawn = null;
    let during = null;
    let after = null;
    const calls = pointerChart({ range: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        during = { captured: chart.captures.has(1) };
        fire('pointermove', { clientX: 130, clientY: 60 });
        drawn = { ...chart.layer.firstElementChild.attributes };
        during.ranging = chart.classes.has('mussel-ranging');
        fire('pointerup', { clientX: 130, clientY: 60 });
        after = { band: chart.layer.firstElementChild, ranging: chart.classes.has('mussel-ranging'), captured: chart.captures.has(1), keys: chart.keys.size };
    });

    assert.deepEqual(calls, [['OnRangeAsync', 190, 250]]);
    assert.deepEqual(drawn, { x: 190.5, y: 10.5, width: 59, height: 189 });
    assert.deepEqual(during, { captured: true, ranging: true });
    assert.deepEqual(after, { band: null, ranging: false, captured: false, keys: 0 });
});

test('the band stops at the edges of the plot while the drag goes on outside it', () => {
    let drawn = null;
    const calls = pointerChart({ range: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 400, clientY: 300 });
        drawn = { ...chart.layer.firstElementChild.attributes };
        fire('pointerup', { clientX: 400, clientY: 300 });
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: -50, clientY: 50 });
        fire('pointerup', { clientX: -50, clientY: 50 });
    });

    assert.deepEqual(drawn, { x: 190.5, y: 10.5, width: 259, height: 189 });
    assert.deepEqual(calls, [['OnRangeAsync', 190, 450], ['OnRangeAsync', 50, 190]]);
});

test('a horizontal chart draws the band across the full width of the plot and sends the range along its height', () => {
    let drawn = null;
    const calls = pointerChart({ range: '', orientation: 'horizontal' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 110, clientY: 80 });
        drawn = { ...chart.layer.firstElementChild.attributes };
        fire('pointerup', { clientX: 110, clientY: 80 });
    });

    assert.deepEqual(drawn, { x: 50.5, y: 80.5, width: 399, height: 59 });
    assert.deepEqual(calls, [['OnRangeAsync', 80, 140]]);
});

test('escape during a drag removes the band and nothing is sent on release', () => {
    let escape = null;
    let after = null;
    const calls = pointerChart({ range: '', select: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 130, clientY: 60 });
        escape = chart.press('Escape');
        after = { band: chart.layer.firstElementChild, ranging: chart.classes.has('mussel-ranging'), captured: chart.captures.has(1), keys: chart.keys.size };
        fire('pointermove', { clientX: 160, clientY: 60 });
        fire('pointerup', { clientX: 160, clientY: 60 });
    });

    assert.deepEqual(calls, []);
    assert.deepEqual([escape.prevented, escape.stopped], [true, true]);
    assert.deepEqual(after, { band: null, ranging: false, captured: false, keys: 0 });
});

test('other keys and keys pressed before the drag leave the press alone', () => {
    let early = null;
    let other = null;
    const calls = pointerChart({ range: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        early = chart.keys.size;
        fire('pointermove', { clientX: 130, clientY: 60 });
        other = chart.press('Shift');
        fire('pointerup', { clientX: 130, clientY: 60 });
    });

    assert.equal(early, 0);
    assert.deepEqual([other.prevented, other.stopped], [false, false]);
    assert.deepEqual(calls, [['OnRangeAsync', 190, 250]]);
});

test('a press outside the plot, by touch or on a chart without the range does not drag', () => {
    const presses = [
        [{ range: '' }, { clientX: 20, clientY: 50 }, 30],
        [{ range: '' }, { clientX: 240, clientY: 50 }, -30],
        [{ range: '' }, { clientX: 100, clientY: 10 }, -30],
        [{ range: '' }, { clientX: 100, clientY: 150 }, -30],
        [{ range: '' }, { clientX: 100, clientY: 50, pointerType: 'touch' }, 30],
        [{}, { clientX: 100, clientY: 50 }, 30]
    ];
    for (const [dataset, press, dx] of presses) {
        let captured = null;
        const calls = pointerChart(dataset, (fire, chart) => {
            fire('pointerdown', press);
            captured = chart.captures.size;
            fire('pointermove', { ...press, clientX: press.clientX + dx });
            fire('pointerup', { ...press, clientX: press.clientX + dx });
        });

        assert.equal(captured, 0, JSON.stringify(press));
        assert.deepEqual(calls, [], JSON.stringify(press));
    }
});

test('a range less than five pixels wide along the axis is neither sent nor taken as a tap', () => {
    const calls = pointerChart({ range: '', select: '' }, fire => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 101, clientY: 70 });
        fire('pointerup', { clientX: 101, clientY: 70 });
    });

    assert.deepEqual(calls, []);
});

test('a range exactly five pixels wide along the axis is sent', () => {
    const calls = pointerChart({ range: '' }, fire => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 102.5, clientY: 55 });
        fire('pointerup', { clientX: 102.5, clientY: 55 });
    });

    assert.deepEqual(calls, [['OnRangeAsync', 190, 195]]);
});

test('a press that moves less than five pixels on a chart with both is a tap and draws no band', () => {
    let band = null;
    const calls = pointerChart({ range: '', select: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 102, clientY: 51 });
        band = chart.layer.firstElementChild;
        fire('pointerup', { clientX: 102, clientY: 51 });
    });

    assert.equal(band, null);
    assert.deepEqual(calls, [['OnTapAsync', 190, 80, null]]);
});

test('a cancelled drag removes the band and disposing the chart ends a drag in progress', () => {
    const states = [];
    const calls = pointerChart({ range: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 130, clientY: 60 });
        fire('pointercancel', {});
        states.push({ band: chart.layer.firstElementChild, ranging: chart.classes.has('mussel-ranging'), keys: chart.keys.size });
        fire('pointerup', { clientX: 130, clientY: 60 });
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 130, clientY: 60 });
        states.push(chart);
    });

    const chart = states.pop();
    assert.deepEqual(calls, []);
    assert.deepEqual(states, [{ band: null, ranging: false, keys: 0 }]);
    assert.deepEqual({ band: chart.layer.firstElementChild, ranging: chart.classes.has('mussel-ranging'), keys: chart.keys.size }, { band: null, ranging: false, keys: 0 });
});

test('while a drag holds the pointer the item under it is found by its position instead of the event target', () => {
    let probes = null;
    pointerChart({ range: '', trackball: 'hover', hover: 'item' }, (fire, chart) => {
        fire('pointermove', { clientX: 90, clientY: 50 });
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 130, clientY: 60 });
        fire('pointerup', { clientX: 130, clientY: 60 });
        fire('pointermove', { clientX: 140, clientY: 60 });
        probes = chart.probes;
    });

    assert.deepEqual(probes, [[130, 60]]);
});

test('a cancelled press and a release of another pointer are not taps', () => {
    const calls = pointerChart({ select: '' }, fire => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointercancel', { clientX: 100, clientY: 50 });
        fire('pointerup', { clientX: 100, clientY: 50 });
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointerup', { clientX: 100, clientY: 50, pointerId: 2 });
    });

    assert.deepEqual(calls, []);
});

test('a move of another pointer does not end a tap', () => {
    const calls = pointerChart({ select: '' }, fire => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 130, clientY: 60, pointerId: 2 });
        fire('pointerup', { clientX: 100, clientY: 50 });
    });

    assert.deepEqual(calls, [['OnTapAsync', 190, 80, null]]);
});

test('a new press ends the drag in progress', () => {
    let state = null;
    const calls = pointerChart({ range: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 130, clientY: 60 });
        fire('pointerdown', { clientX: 100, clientY: 50 });
        state = { band: chart.layer.firstElementChild, ranging: chart.classes.has('mussel-ranging'), keys: chart.keys.size };
    });

    assert.deepEqual(state, { band: null, ranging: false, keys: 0 });
    assert.deepEqual(calls, []);
});

test('the band stays one rect however many moves draw it', () => {
    let count = null;
    pointerChart({ range: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 130, clientY: 60 });
        fire('pointermove', { clientX: 150, clientY: 60 });
        count = chart.layer.children.length;
        fire('pointerup', { clientX: 150, clientY: 60 });
    });

    assert.equal(count, 1);
});

test('the band starts at the edge of a plot that shrank under the press', () => {
    let drawn = null;
    const calls = pointerChart({ range: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        chart.layer.dataset.plot = '200 10 450 200';
        fire('pointermove', { clientX: 130, clientY: 60 });
        drawn = { ...chart.layer.firstElementChild.attributes };
        fire('pointerup', { clientX: 130, clientY: 60 });
    });

    assert.deepEqual(drawn, { x: 200.5, y: 10.5, width: 49, height: 189 });
    assert.deepEqual(calls, [['OnRangeAsync', 200, 250]]);
});

test('the escape listener is added and removed in the capture phase', () => {
    let during = null;
    let after = null;
    pointerChart({ range: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 130, clientY: 60 });
        during = [...chart.keys.values()];
        fire('pointerup', { clientX: 130, clientY: 60 });
        after = chart.keys.size;
    });

    assert.deepEqual(during, [true]);
    assert.equal(after, 0);
});

test('the scroll listener is added in the capture phase only while a band is drawn', () => {
    let pressed = null;
    let during = null;
    let after = null;
    pointerChart({ range: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        pressed = chart.scrolls.size;
        fire('pointermove', { clientX: 130, clientY: 60 });
        during = [...chart.scrolls.values()];
        fire('pointerup', { clientX: 130, clientY: 60 });
        after = chart.scrolls.size;
    });

    assert.equal(pressed, 0);
    assert.deepEqual(during, [true]);
    assert.equal(after, 0);
});

test('a scroll during a drag draws the band again to the last pointer and the release sends that range', () => {
    let drawn = null;
    const calls = pointerChart({ range: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 130, clientY: 60 });
        chart.ctm.e = 30;
        chart.scroll();
        drawn = { ...chart.layer.firstElementChild.attributes };
        fire('pointerup', { clientX: 130, clientY: 60 });
    });

    assert.deepEqual(drawn, { x: 190.5, y: 10.5, width: 99, height: 189 });
    assert.deepEqual(calls, [['OnRangeAsync', 190, 290]]);
});

test('a change inside the band does not make the hover look again', () => {
    let probes = null;
    pointerChart({ range: '', trackball: 'hover', hover: 'item' }, (fire, chart) => {
        fire('pointermove', { clientX: 90, clientY: 50 });
        const band = { nodeType: 1, closest: selector => (selector.split(',').map(x => x.trim()).includes('.mussel-range') ? chart.layer : null) };
        chart.observers[0]([{ target: band }]);
        probes = [...chart.probes];
    });

    assert.deepEqual(probes, []);
});

const REST = { shift: '', clip: '', classes: [] };

test('a change of the chart reads the item under the pointer again', () => {
    const saved = [];
    const item = { dataset: { tip: '{"t":"Before","r":[]}' }, closest: () => item };
    const tooltip = { hidden: true, style: {}, replaceChildren() { }, appendChild(child) { saved.push(child.textContent); } };
    pointerChart({ trackball: 'hover', hover: 'item', tooltip: 'true' }, (fire, chart) => {
        globalThis.document.createElement = () => ({});
        globalThis.document.elementFromPoint = () => item;
        fire('pointermove', { clientX: 90, clientY: 50, target: item });
        fire('pointermove', { clientX: 91, clientY: 50, target: item });
        item.dataset.tip = '{"t":"After","r":[]}';
        chart.observers[0]([{ target: { closest: () => null } }]);
    }, ({ element, parts }) => {
        element.contains = target => target === item;
        element.getBoundingClientRect = () => ({ left: 0, top: 0, width: 250, height: 120 });
        parts['.mussel-tooltip'] = tooltip;
    });

    assert.deepEqual(saved, ['Before', 'After']);
});

test('a drag of the time axis shifts the chart from the first pixel and sends the shift on release', () => {
    const states = [];
    const calls = pointerChart({ range: '1' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
        states.push({ ...chart.shown(), captured: chart.captures.has(1) });
        fire('pointermove', { clientX: 101, clientY: 115 });
        states.push(chart.shown());
        fire('pointermove', { clientX: 70, clientY: 300 });
        states.push(chart.shown());
        fire('pointerup', { clientX: 70, clientY: 300 });
        states.push({ ...chart.shown(), captured: chart.captures.has(1), keys: chart.keys.size, scrolls: chart.scrolls.size });
    });

    const clip = 'M47 0H460V200H47ZM30 200H455V240H30Z';
    assert.deepEqual(states, [
        { shift: '0px 0px', clip, classes: ['mussel-panning', 'mussel-shifted'], captured: true },
        { shift: '2px 0px', clip, classes: ['mussel-panning', 'mussel-shifted'] },
        { shift: '-60px 0px', clip, classes: ['mussel-panning', 'mussel-shifted'] },
        { shift: '-60px 0px', clip, classes: ['mussel-shifted'], captured: false, keys: 0, scrolls: 0 }
    ]);
    assert.deepEqual(calls, [['OnPanAsync', -60]]);
});

test('a horizontal chart shifts along its height', () => {
    let state = null;
    const calls = pointerChart({ range: '1', orientation: 'horizontal' }, (fire, chart) => {
        Object.assign(chart.parts['.mussel-pan-axis'], { getBBox: () => ({ x: 10, y: 4, width: 36, height: 200 }) });
        fire('pointerdown', { clientX: 15, clientY: 50, target: chart.axis });
        fire('pointermove', { clientX: 200, clientY: 65 });
        state = chart.shown();
        fire('pointerup', { clientX: 200, clientY: 65 });
    });

    assert.deepEqual(state, { shift: '0px 30px', clip: 'M50 7H500V203H50ZM0 4H50V204H0Z', classes: ['mussel-panning', 'mussel-shifted'] });
    assert.deepEqual(calls, [['OnPanAsync', 30]]);
});

test('a view without its own clip is cut at the edges of its plot', () => {
    let clip = null;
    pointerChart({ range: '1' }, (fire, chart) => {
        delete chart.parts['clipPath rect'];
        chart.parts['.mussel-pan-axis'].getBBox = () => ({ x: 60, y: 206, width: 300, height: 14 });
        fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
        clip = chart.shown().clip;
    });

    assert.equal(clip, 'M50 0H450V200H50ZM50 200H450V240H50Z');
});

test('a drag of the axis shorter than five pixels puts the chart back and is a tap only when it hardly moved', () => {
    const states = [];
    const drag = (dataset, x, y) => pointerChart(dataset, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
        fire('pointermove', { clientX: x, clientY: y });
        fire('pointerup', { clientX: x, clientY: y });
        states.push(chart.shown());
    });

    const calls = [drag({ range: '1', select: '' }, 102, 115), drag({ range: '1', select: '' }, 102, 150), drag({ range: '1' }, 102, 115), drag({ range: '1', select: '' }, 102.5, 115)];

    assert.deepEqual(calls, [[['OnTapAsync', 190, 210, null]], [], [], [['OnPanAsync', 5]]]);
    assert.deepEqual(states.slice(0, 3), [REST, REST, REST]);
});

test('escape, a cancelled pointer and disposing put a dragged chart back without sending', () => {
    const states = [];
    let last = null;
    const calls = pointerChart({ range: '1', select: '' }, (fire, chart) => {
        const start = () => {
            fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
            fire('pointermove', { clientX: 160, clientY: 115 });
        };
        start();
        const escape = chart.press('Escape');
        states.push({ ...chart.shown(), stopped: escape.stopped, prevented: escape.prevented, captured: chart.captures.has(1), keys: chart.keys.size });
        fire('pointermove', { clientX: 170, clientY: 115 });
        fire('pointerup', { clientX: 170, clientY: 115 });
        start();
        fire('pointercancel', {});
        states.push({ ...chart.shown(), keys: chart.keys.size });
        start();
        last = chart;
    });

    assert.deepEqual(calls, []);
    assert.deepEqual(states, [{ ...REST, stopped: true, prevented: true, captured: false, keys: 0 }, { ...REST, keys: 0 }]);
    assert.deepEqual({ ...last.shown(), keys: last.keys.size }, { ...REST, keys: 0 });
});

test('the axis is dragged only with the primary button of a mouse or a pen', () => {
    const calls = pointerChart({ range: '1' }, (fire, chart) => {
        for (const e of [{ pointerType: 'touch' }, { button: 2 }, { isPrimary: false }, { pointerType: 'pen' }]) {
            fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis, ...e });
            fire('pointermove', { clientX: 130, clientY: 115, ...e });
            fire('pointerup', { clientX: 130, clientY: 115, ...e });
        }
    });

    assert.deepEqual(calls, [['OnPanAsync', 60]]);
});

test('a scroll during a drag of the axis shifts the chart to the last pointer', () => {
    let shift = null;
    const calls = pointerChart({ range: '1' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
        fire('pointermove', { clientX: 130, clientY: 115 });
        chart.ctm.e = 30;
        chart.scroll();
        shift = chart.shown().shift;
        fire('pointerup', { clientX: 130, clientY: 115 });
    });

    assert.equal(shift, '100px 0px');
    assert.deepEqual(calls, [['OnPanAsync', 100]]);
});

test('a chart that loses its range during a drag of the axis goes back and sends nothing', () => {
    let state = null;
    const calls = pointerChart({ range: '1' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
        fire('pointermove', { clientX: 130, clientY: 115 });
        delete chart.dataset.range;
        delete chart.parts['.mussel-range'];
        fire('pointermove', { clientX: 140, clientY: 115 });
        fire('pointerup', { clientX: 140, clientY: 115 });
        state = [chart.pans[0].style.translate, chart.pans[0].parentNode.style.clipPath, chart.classes.size];
    });

    assert.deepEqual(state, ['', '', 0]);
    assert.deepEqual(calls, []);
});

test('a released chart stays shifted until its handler ends', async () => {
    const states = [];
    const calls = await heldChart({ range: '1' }, async (fire, chart) => {
        for (const end of ['resolve', 'reject']) {
            fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
            fire('pointerup', { clientX: 130, clientY: 115 });
            await new Promise(setImmediate);
            states.push(chart.shown().shift, chart.watched[1]);
            chart.answers.at(-1)[end]();
            await new Promise(setImmediate);
            states.push(chart.shown(), chart.watched[1]);
        }
    });

    const waiting = ['60px 0px', { attributeFilter: ['data-range'] }];
    assert.deepEqual(states, [...waiting, REST, null, ...waiting, REST, null]);
    assert.deepEqual(calls, [['OnPanAsync', 60], ['OnPanAsync', 60]]);
});

test('a released chart goes back as soon as its range changes and the end of the handler does not touch the next drag', async () => {
    const states = [];
    await heldChart({ range: '1' }, async (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
        fire('pointerup', { clientX: 130, clientY: 115 });
        chart.observers[1]([]);
        states.push(chart.shown());
        fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
        fire('pointerup', { clientX: 90, clientY: 115 });
        chart.answers[0].resolve();
        await new Promise(setImmediate);
        states.push(chart.shown().shift);
    });

    assert.deepEqual(states, [REST, '-20px 0px']);
});

test('disposing a chart that waits for its range puts it back and ends the watch', () => {
    let state = null;
    const watched = [];
    const calls = pointerChart({ range: '1' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
        fire('pointerup', { clientX: 130, clientY: 115 });
        state = chart;
        watched.push(chart.watched[1]);
    });

    assert.deepEqual([state.shown(), state.watched[1]], [REST, null]);
    assert.deepEqual(watched, [{ attributeFilter: ['data-range'] }]);
    assert.deepEqual(calls, [['OnPanAsync', 60]]);
});

test('every shift is cut by a clip with an id of its own', () => {
    const ids = [];
    pointerChart({ range: '1' }, (fire, chart) => {
        for (let count = 0; count < 2; count++) {
            fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
            ids.push(chart.layer.firstElementChild.attributes.id);
            fire('pointerup', { clientX: 100, clientY: 115 });
        }
    });

    assert.equal(new Set(ids).size, 2);
});

test('a group that stops following the axis while the chart waits is put back with the others', () => {
    let state = null;
    pointerChart({ range: '1' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
        fire('pointerup', { clientX: 130, clientY: 115 });
        const [group] = chart.pans.splice(0, 1);
        const before = [group.style.translate, group.parentNode.style.clipPath !== ''];
        chart.observers[1]([]);
        state = [before, [group.style.translate, group.parentNode.style.clipPath]];
    });

    assert.deepEqual(state, [['60px 0px', true], ['', '']]);
});

test('a press on a chart that waits for its range puts it back', () => {
    const states = [];
    pointerChart({ range: '1' }, (fire, chart) => {
        for (const e of [{ button: 2 }, { pointerType: 'touch' }, {}, { target: chart.axis }]) {
            fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
            fire('pointerup', { clientX: 130, clientY: 115 });
            fire('pointerdown', { clientX: 120, clientY: 50, ...e });
            states.push(chart.shown().shift);
            fire('pointerup', { clientX: 120, clientY: 50, ...e });
        }
    });

    assert.deepEqual(states, ['', '', '', '0px 0px']);
});

test('nothing is looked up under the pointer while the chart is shifted', () => {
    const probes = [];
    pointerChart({ range: '1', trackball: 'hover', hover: 'item' }, (fire, chart) => {
        fire('pointermove', { clientX: 90, clientY: 50 });
        fire('pointerdown', { clientX: 100, clientY: 115, target: chart.axis });
        probes.push(chart.watched[0]);
        fire('pointermove', { clientX: 130, clientY: 115, pointerType: 'touch' });
        fire('pointerup', { clientX: 130, clientY: 115 });
        fire('pointermove', { clientX: 140, clientY: 60, pointerType: 'touch' });
        probes.push(chart.probes.length, chart.watched[0]);
        chart.observers[1]([]);
        fire('pointermove', { clientX: 140, clientY: 60, pointerType: 'touch' });
        probes.push(chart.probes.length);
    });

    assert.deepEqual(probes, [null, 0, null, 1]);
});

test('a drag with shift draws a band over the full width of the plot and sends the heights on release', () => {
    let during = null;
    let after = null;
    const calls = pointerChart({ zoom: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50, shiftKey: true });
        during = { captured: chart.captures.has(1) };
        fire('pointermove', { clientX: 130, clientY: 80 });
        during.band = { ...chart.layer.firstElementChild.attributes };
        during.ranging = chart.classes.has('mussel-ranging');
        fire('pointerup', { clientX: 130, clientY: 80 });
        after = { band: chart.layer.firstElementChild, ranging: chart.classes.has('mussel-ranging'), captured: chart.captures.has(1), keys: chart.keys.size };
    });

    assert.deepEqual(during, { captured: true, band: { x: 50.5, y: 80.5, width: 399, height: 59 }, ranging: true });
    assert.deepEqual(after, { band: null, ranging: false, captured: false, keys: 0 });
    assert.deepEqual(calls, [['OnValueZoomAsync', 80, 140]]);
});

test('a drag with shift on a horizontal chart takes the values along its width up to the edges of the plot', () => {
    const drawn = [];
    const calls = pointerChart({ zoom: '', orientation: 'horizontal' }, (fire, chart) => {
        for (const x of [130, 400, -50]) {
            fire('pointerdown', { clientX: 100, clientY: 50, shiftKey: true });
            fire('pointermove', { clientX: x, clientY: 60 });
            drawn.push(chart.layer.firstElementChild.attributes);
            fire('pointerup', { clientX: x, clientY: 60 });
        }
    });

    assert.deepEqual(drawn[0], { x: 190.5, y: 10.5, width: 59, height: 189 });
    assert.deepEqual(calls, [['OnValueZoomAsync', 190, 250], ['OnValueZoomAsync', 190, 450], ['OnValueZoomAsync', 50, 190]]);
});

test('shift at the press decides between the values and the range', () => {
    const drag = (dataset, down, up) => pointerChart(dataset, fire => {
        fire('pointerdown', { clientX: 100, clientY: 50, shiftKey: down });
        fire('pointermove', { clientX: 130, clientY: 80, shiftKey: up });
        fire('pointerup', { clientX: 130, clientY: 80, shiftKey: up });
    });

    assert.deepEqual(drag({ range: '', zoom: '' }, true, false), [['OnValueZoomAsync', 80, 140]]);
    assert.deepEqual(drag({ range: '', zoom: 'in' }, true, true), [['OnValueZoomAsync', 80, 140]]);
    assert.deepEqual(drag({ range: '', zoom: '' }, false, true), [['OnRangeAsync', 190, 250]]);
    assert.deepEqual(drag({ range: '' }, true, true), [['OnRangeAsync', 190, 250]]);
    assert.deepEqual(drag({ zoom: '' }, false, false), []);
});

test('a drag with shift by touch, outside the plot, less than five pixels high or ended by escape sends nothing', () => {
    const drag = (press, x, y, key) => pointerChart({ zoom: '' }, (fire, chart) => {
        fire('pointerdown', { clientX: 100, clientY: 50, shiftKey: true, ...press });
        fire('pointermove', { clientX: x, clientY: y, ...press });
        if (key) {
            chart.press(key);
        }

        fire('pointerup', { clientX: x, clientY: y, ...press });
    });

    assert.deepEqual(drag({ pointerType: 'touch' }, 100, 90), []);
    assert.deepEqual(drag({ clientX: 20 }, 20, 90), []);
    assert.deepEqual(drag({ clientY: 150 }, 100, 90), []);
    assert.deepEqual(drag({}, 130, 52), []);
    assert.deepEqual(drag({}, 100, 90, 'Escape'), []);
    assert.deepEqual(drag({}, 100, 52.5), []);
    assert.deepEqual(drag({}, 110, 52.5), [['OnValueZoomAsync', 80, 85]]);
});

test('a shift press on the axis drags the axis and one that hardly moves is a tap', () => {
    const drag = (press, x, y) => pointerChart({ range: '1', zoom: '', select: '' }, (fire, chart) => {
        const e = { shiftKey: true, ...press(chart) };
        fire('pointerdown', { clientX: 100, clientY: 50, ...e });
        fire('pointermove', { clientX: x, clientY: y });
        fire('pointerup', { clientX: x, clientY: y });
    });

    assert.deepEqual(drag(chart => ({ clientY: 115, target: chart.axis }), 130, 115), [['OnPanAsync', 60]]);
    assert.deepEqual(drag(() => ({}), 102, 51), [['OnTapAsync', 190, 80, null]]);
});

test('a press with shift that starts a drag does not extend a selected text', () => {
    const prevents = (dataset, press) => {
        let prevented = false;
        pointerChart(dataset, fire => {
            const e = { clientX: 100, clientY: 50, ...press };
            fire('pointerdown', e);
            fire('mousedown', { ...e, preventDefault: () => { prevented = true; } });
        });
        return prevented;
    };

    assert.equal(prevents({ zoom: '' }, { shiftKey: true }), true);
    assert.equal(prevents({ range: '' }, { shiftKey: true }), true);
    assert.equal(prevents({ range: '', zoom: '' }, {}), false);
    assert.equal(prevents({ zoom: '' }, { shiftKey: true, clientX: 20 }), false);
    assert.equal(prevents({ select: '' }, { shiftKey: true }), false);
});

const twice = (dataset, press, click = {}) => pointerChart(dataset, fire => {
    const e = { clientX: 100, clientY: 50, ...press };
    for (let count = 0; count < 2; count++) {
        fire('pointerdown', e);
        fire('pointerup', e);
    }

    fire('dblclick', { clientX: e.clientX, clientY: e.clientY, pointerType: undefined, ...click });
});

test('a double click in the plot is sent when the chart has a range or shows zoomed values', () => {
    const sent = [['OnDoubleTapAsync']];
    assert.deepEqual(twice({ range: '' }), sent);
    assert.deepEqual(twice({ range: '', zoom: '' }), sent);
    assert.deepEqual(twice({ zoom: 'in' }), sent);
    assert.deepEqual(twice({ range: '' }, { pointerType: 'pen' }), sent);
    assert.deepEqual(twice({ range: '', select: '' }), [['OnTapAsync', 190, 80, null], ['OnTapAsync', 190, 80, null], ...sent]);
    assert.deepEqual(twice({ zoom: '' }), []);
    assert.deepEqual(twice({}), []);
});

test('a double click counts from its last press whatever was pressed before', () => {
    const calls = pointerChart({ range: '' }, fire => {
        for (const e of [{ clientX: 60, clientY: 40 }, { clientX: 60, clientY: 40, pointerType: 'touch' }, { clientX: 100, clientY: 50 }, { clientX: 100, clientY: 50 }]) {
            fire('pointerdown', e);
            fire('pointerup', e);
        }

        fire('dblclick', { clientX: 100, clientY: 50 });
    });

    assert.deepEqual(calls, [['OnDoubleTapAsync']]);
});

test('a double click by touch or outside the plot is not sent', () => {
    assert.deepEqual(twice({ range: '' }, { pointerType: 'touch' }), []);
    assert.deepEqual(twice({ range: '' }, { clientX: 20 }), []);
    assert.deepEqual(twice({ range: '' }, { clientX: 240 }), []);
    assert.deepEqual(twice({ range: '' }, { clientY: 10 }), []);
    assert.deepEqual(twice({ range: '' }, { clientY: 115 }), []);
});

test('a double click that ends away from its last press is the drag alone', () => {
    const calls = pointerChart({ range: '' }, fire => {
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointerup', { clientX: 100, clientY: 50 });
        fire('pointerdown', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 130, clientY: 50 });
        fire('pointerup', { clientX: 130, clientY: 50 });
        fire('dblclick', { clientX: 130, clientY: 50 });
    });

    assert.deepEqual(calls, [['OnRangeAsync', 190, 250]]);
    assert.deepEqual(twice({ range: '' }, {}, { clientX: 104, clientY: 52.9 }), [['OnDoubleTapAsync']]);
    assert.deepEqual(twice({ range: '' }, {}, { clientX: 104, clientY: 53 }), []);
});

test('disposing the chart removes every pointer listener', () => {
    let listeners = null;
    pointerChart({ range: '', select: '' }, (fire, chart) => {
        listeners = chart.listeners;
    });

    assert.deepEqual(Object.entries(listeners).filter(([, list]) => list.length > 0).map(([name]) => name), []);
});

const scrollerOf = (view, scrollLeft = 0, scrollTop = 0) => ({
    dataset: { view },
    scrollLeft,
    scrollTop,
    scrollWidth: 1260,
    scrollHeight: 1230,
    moves: [],
    scrollTo(options) { this.moves.push(options); }
});

const targetWith = className => ({ classList: { contains: name => name === className } });

function openWideChart(dataset, scroller, points = null) {
    const horizontal = dataset.orientation === 'horizontal';
    const matrix = horizontal ? { a: 0, b: 40, c: 1, d: 0, e: 50, f: 30 } : { a: 40, b: 0, c: 0, d: -1, e: 70, f: 200 };
    const clip = horizontal ? { x: 47, y: 7, width: 406, height: 1206 } : { x: 47, y: 7, width: 1206, height: 196 };
    const line = attributes => ({ getAttribute: name => String(attributes[name]), setAttribute(name, value) { attributes[name] = value; }, attributes });
    const cross = { along: line({ visibility: 'hidden' }), across: line({ x1: 50, visibility: 'hidden' }) };
    const classes = new Set();
    const tooltip = { hidden: true, style: {}, offsetWidth: 100, offsetHeight: 40, scrollTop: 0, classes, classList: { add: name => classes.add(name), remove: name => classes.delete(name) }, rows: [], replaceChildren() {
            this.rows = [];
            this.scrollTop = 0;
        }, appendChild(child) { this.rows.push(child); } };
    const plot = {
        transform: { baseVal: { numberOfItems: 1, getItem: () => ({ matrix }) } },
        getScreenCTM: () => ({
            a: matrix.a / 2,
            b: matrix.b / 2,
            c: matrix.c / 2,
            d: matrix.d / 2,
            e: (matrix.e + 10 - scroller.scrollLeft) / 2,
            f: (matrix.f + 20 - scroller.scrollTop) / 2,
            inverse: () => (horizontal
                ? { a: 0, b: 0, c: 0.05, d: 0, e: (scroller.scrollTop - 50) / 40, f: 0 }
                : { a: 0.05, b: 0, c: 0, d: 0, e: (scroller.scrollLeft - 80) / 40, f: 0 })
        })
    };
    const bars = [...Array(30).keys()].map(index => rect({ x: String(index), y: '0', height: '80' }, {}));
    const group = {
        dataset: { color: '#5794F2', kind: points === null ? 'Bar' : 'Scatter' },
        closest: () => plot,
        querySelectorAll: selector => ({ '.mussel-bars rect': points === null ? bars : [], '.mussel-markers > *': points ?? [] })[selector] ?? []
    };
    const opened = openPointerChart({ trackball: 'hover', tooltip: 'true', xKind: 'category', categories: JSON.stringify([...Array(30).keys()].map(String)), ...dataset }, ({ element, parts, lists }) => {
        element.contains = target => target === 'plot';
        element.getBoundingClientRect = () => ({ width: 210, height: 120 });
        parts['.mussel-scroll'] = scroller;
        parts['.mussel-plot'] = plot;
        parts['.mussel-plot .mussel-series'] = points === null ? group : null;
        parts['.mussel-cross:not(.mussel-cross-across)'] = cross.along;
        parts['.mussel-cross-across'] = cross.across;
        parts['.mussel-hover'] = { dots: [], replaceChildren() { this.dots = []; }, appendChild(child) { this.dots.push(child); } };
        parts['.mussel-tooltip'] = tooltip;
        parts['clipPath rect'] = { getAttribute: name => String(clip[name]) };
        Object.assign(parts.svg, { dataset: { base: '0' }, getAttribute: () => '1260', getBoundingClientRect: () => ({ width: 630 }) });
        lists['.mussel-series'] = () => [group];
        lists['.mussel-cross'] = () => Object.values(cross);
    });
    globalThis.document.createElement = () => ({ style: {}, appendChild() { }, append() { } });
    globalThis.document.elementFromPoint = () => 'plot';
    const seen = () => {
        const lines = [[cross.along, 'x1'], [cross.across, 'y1']].filter(([part]) => part.attributes.visibility === 'visible').map(([part, name]) => part.attributes[name]);
        return tooltip.hidden ? { lines } : { lines, title: tooltip.rows[0].textContent, left: tooltip.style.left, top: tooltip.style.top };
    };
    let replied = 0;
    const reply = async () => {
        while (replied < opened.calls.length) {
            const [name, , , ...place] = opened.calls[replied];
            opened.chart.answers[replied++].resolve(tipOf(name === 'OnTooltipAsync' ? place[0] : place[1]));
            await turn();
        }
    };
    const asked = () => opened.calls.map(call => call[3]);
    return { ...opened, seen, tooltip, reply, asked };
}

const tipOf = title => JSON.stringify({ t: String(title), r: [['#5794F2', 'Sales', '80']] });

const turn = () => new Promise(resolve => { setImmediate(resolve); });

async function wideChart(dataset, scroller, run, points) {
    const opened = openWideChart(dataset, scroller, points);
    try {
        await run(opened);
    } finally {
        opened.close();
    }
}

test('the part in view moves with the scroll and a chart that does not scroll has none', () => {
    const chart = { querySelector: selector => (selector === '.mussel-scroll' ? scrollerOf('50 10 450 200', 30, 7) : null) };

    assert.deepEqual(viewOf(chart), { x: 30, y: 7, left: 80, top: 17, right: 480, bottom: 207 });
    assert.equal(viewOf({ querySelector: () => null }), null);
});

test('the bounds in view are where the plot and the view overlap', () => {
    const bounds = { left: 47, top: 7, right: 1253, bottom: 203 };

    assert.equal(seenBounds(bounds, null), bounds);
    assert.deepEqual(seenBounds(bounds, { left: 450, top: 10, right: 850, bottom: 200 }), { left: 450, top: 10, right: 850, bottom: 200 });
    assert.deepEqual(seenBounds(bounds, { left: 40, top: 0, right: 1300, bottom: 210 }), bounds);
});

test('a position is kept in the part in view and stays as it is in a chart that does not scroll', () => {
    const chart = (scroller, matrix, dataset = {}) => ({
        dataset,
        querySelector: selector => ({ '.mussel-scroll': scroller, '.mussel-plot': { transform: { baseVal: { numberOfItems: 1, getItem: () => ({ matrix }) } } } })[selector]
    });
    const vertical = chart(scrollerOf('50 10 450 200', 400), { a: 40, b: 0, e: 70, f: 200 });
    const horizontal = chart(scrollerOf('50 10 450 200', 0, 400), { a: 0, b: 40, e: 50, f: 30 }, { orientation: 'horizontal' });

    assert.deepEqual([-3, 12, 40].map(x => inView(vertical, x)), [9.5125, 12, 19.4875]);
    assert.deepEqual([-3, 12, 40].map(x => inView(horizontal, x)), [9.5125, 12, 14.2375]);
    assert.equal(inView(chart(null, null), 40), 40);
});

test('the crosshair of a scrolled chart is drawn in the whole drawing and the tooltip beside it in the view', async () => {
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, seen, reply }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        await reply();
        assert.deepEqual(seen(), { lines: [590], title: '13', left: '107px', top: '4px' });
        fire('pointermove', { clientX: 200, clientY: 50 });
        await reply();
        assert.deepEqual(seen(), { lines: [790], title: '18', left: '83px', top: '4px' });
    });
    await wideChart({ orientation: 'horizontal' }, scrollerOf('50 10 450 200', 0, 400), async ({ fire, seen, reply }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        await reply();
        assert.deepEqual(seen(), { lines: [470], title: '11', left: '33px', top: '47px' });
        fire('pointermove', { clientX: 100, clientY: 100 });
        await reply();
        assert.deepEqual(seen(), { lines: [590], title: '14', left: '33px', top: '43px' });
    });
});

test('beside the plot of a scrolled chart the category at the edge of the view is shown', async () => {
    const titles = async (dataset, scroller, places) => {
        const found = [];
        await wideChart(dataset, scroller, async ({ fire, seen, reply }) => {
            for (const [clientX, clientY] of places) {
                fire('pointermove', { clientX, clientY });
                await reply();
                found.push(seen().title);
            }
        });
        return found;
    };

    assert.deepEqual(await titles({}, scrollerOf('50 10 450 200', 400), [[2, 50], [30, 50], [229, 50], [250, 50]]), ['10', '10', '19', '19']);
    assert.deepEqual(await titles({ orientation: 'horizontal' }, scrollerOf('50 10 450 200', 0, 400), [[100, 2], [100, 15], [100, 109], [100, 119]]), ['10', '10', '14', '14']);
});

test('a category cut by the edge of the view is still shown under the pointer', async () => {
    await wideChart({}, scrollerOf('50 10 450 200', 430), async ({ fire, seen, reply }) => {
        fire('pointermove', { clientX: 32, clientY: 50 });
        await reply();
        assert.deepEqual(seen(), { lines: [470], title: '10', left: '32px', top: '4px' });
    });
});

test('the other charts of a group show the category only while its center is in view', async () => {
    const other = scrollerOf('50 10 450 200', 400);
    const first = openWideChart({ group: 'g', groupMode: 'tooltip' }, scrollerOf('50 10 450 200'));
    try {
        const second = openWideChart({ group: 'g', groupMode: 'tooltip' }, other);
        try {
            globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
            const shown = async scrollLeft => {
                other.scrollLeft = scrollLeft;
                first.fire('pointermove', { clientX: 200, clientY: 50 });
                await first.reply();
                await second.reply();
                return [first.seen().title, second.seen().title];
            };

            assert.deepEqual([await shown(0), await shown(340), await shown(345), await shown(400)], [['8', '8'], ['8', '8'], ['8', undefined], ['8', undefined]]);
            assert.equal(other.moves.length, 0);
        } finally {
            second.close();
        }
    } finally {
        first.close();
    }
});

test('a scroll picks the category under the pointer again', async () => {
    const scroller = scrollerOf('50 10 450 200', 400);
    await wideChart({}, scroller, async ({ fire, chart, seen, reply }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        await reply();
        const before = seen().title;
        scroller.scrollLeft = 480;
        fire('scroll');
        await reply();

        assert.deepEqual([before, seen().title, seen().lines], ['13', '15', [670]]);
        assert.deepEqual(chart.listeners.scroll.map(handler => chart.phases.get(handler)), [true]);
    });
});

test('a scroll without the pointer in the chart takes the crosshair and the tooltip away', async () => {
    const scroller = scrollerOf('50 10 450 200', 400);
    await wideChart({}, scroller, async ({ fire, seen, tooltip, reply }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        await reply();
        fire('pointerleave');
        tooltip.hidden = false;
        fire('scroll');
        await reply();

        assert.deepEqual(seen(), { lines: [] });
    });
});

test('nothing is shown over the scroll bar', async () => {
    const scroller = scrollerOf('50 10 450 200', 400);
    await wideChart({}, scroller, async ({ fire, seen, reply }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        await reply();
        const before = seen().lines.length;
        fire('pointermove', { clientX: 100, clientY: 112, target: targetWith('mussel-scroll') });
        await reply();
        const over = seen();
        fire('scroll');
        await reply();

        assert.deepEqual([before, over, seen()], [1, { lines: [] }, { lines: [] }]);
    });
});

test('only points in view are found and their tooltip is placed in the view', async () => {
    const marker = (x, y) => ({ dataset: { x: String(x), y: String(y) } });
    const points = [marker(9, 100), marker(12, 100), marker(25, 100)];
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, seen, reply }) => {
        fire('pointermove', { clientX: 30, clientY: 60 });
        await reply();
        assert.deepEqual(seen(), { lines: [550, 100], title: '12', left: '87px', top: '62px' });
    }, points);
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, seen, reply }) => {
        fire('pointermove', { clientX: 30, clientY: 60 });
        await reply();
        assert.deepEqual(seen(), { lines: [] });
    }, [points[0], points[2]]);
    await wideChart({ orientation: 'horizontal' }, scrollerOf('50 10 450 200', 0, 400), async ({ fire, seen, reply }) => {
        fire('pointermove', { clientX: 80, clientY: 10 });
        await reply();
        assert.deepEqual(seen(), { lines: [150, 510], title: '12', left: '87px', top: '67px' });
    }, points);
});

test('the crosshair and the dots move at once and the tooltip changes its text and place together with the answer', async () => {
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, chart, calls, seen, reply }) => {
        const dots = () => chart.parts['.mussel-hover'].dots.map(dot => dot.attributes.cx);
        fire('pointermove', { clientX: 100, clientY: 50 });
        assert.deepEqual([seen(), dots()], [{ lines: [590] }, [610]]);
        await reply();
        assert.deepEqual(seen(), { lines: [590], title: '13', left: '107px', top: '4px' });
        fire('pointermove', { clientX: 120, clientY: 50 });
        assert.deepEqual([seen(), dots()], [{ lines: [630], title: '13', left: '107px', top: '4px' }, [650]]);
        await reply();
        assert.deepEqual(seen(), { lines: [630], title: '14', left: '3px', top: '4px' });
        assert.deepEqual(calls, [['OnTooltipAsync', '0', undefined, 13], ['OnTooltipAsync', '0', undefined, 14]]);
        fire('pointerleave');
        assert.deepEqual([seen(), dots()], [{ lines: [] }, []]);
    });
});

test('while an answer is on its way only the last point waits for the next question', async () => {
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, chart, asked, seen }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 120, clientY: 50 });
        fire('pointermove', { clientX: 140, clientY: 50 });
        assert.deepEqual(asked(), [13]);
        chart.answers[0].resolve(tipOf(13));
        await turn();
        assert.deepEqual([asked(), seen()], [[13, 15], { lines: [670], title: '13', left: '107px', top: '4px' }]);
        chart.answers[1].resolve(tipOf(15));
        await turn();
        assert.deepEqual([asked(), seen()], [[13, 15], { lines: [670], title: '15', left: '23px', top: '4px' }]);
    });
});

test('a point that waits for its question while it is answered is placed without another', async () => {
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, chart, asked, seen }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 120, clientY: 50 });
        fire('pointermove', { clientX: 100, clientY: 50 });
        chart.answers[0].resolve(tipOf(13));
        await turn();
        assert.deepEqual([asked(), seen().title], [[13], '13']);
        fire('pointermove', { clientX: 120, clientY: 50 });
        assert.deepEqual(asked(), [13, 14]);
    });
});

test('an answer that comes after the pointer left is dropped and the next visit asks again', async () => {
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, chart, asked, seen }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        fire('pointerleave');
        chart.answers[0].resolve(tipOf(13));
        await turn();
        assert.deepEqual(seen(), { lines: [] });
        fire('pointermove', { clientX: 100, clientY: 50 });
        assert.deepEqual(asked(), [13, 13]);
        fire('pointerleave');
        fire('pointermove', { clientX: 120, clientY: 50 });
        chart.answers[1].resolve(tipOf(13));
        await turn();
        assert.deepEqual([asked(), seen()], [[13, 13, 14], { lines: [630] }]);
        chart.answers[2].resolve(tipOf(14));
        await turn();
        assert.equal(seen().title, '14');
        fire('pointerleave');
        fire('pointermove', { clientX: 120, clientY: 50 });
        assert.deepEqual([asked(), seen()], [[13, 13, 14, 14], { lines: [630] }]);
    });
});

test('a question that is never answered is asked again when the pointer comes back', async () => {
    const first = openWideChart({ group: 'g', groupMode: 'tooltip' }, scrollerOf('50 10 450 200'));
    const second = openWideChart({ group: 'g', groupMode: 'tooltip' }, scrollerOf('50 10 450 200'));
    try {
        globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
        first.fire('pointermove', AT);
        first.fire('pointermove', NEXT);
        assert.deepEqual([first.asked(), second.asked()], [[3], [3]]);
        first.fire('pointerleave');
        first.fire('pointermove', NEXT);
        assert.deepEqual([first.asked(), second.asked()], [[3, 4], [3, 4]]);
        for (const { chart, seen } of [first, second]) {
            chart.answers[0].resolve(tipOf('late'));
            await turn();
            assert.equal(seen().title, undefined);
            chart.answers[1].resolve(tipOf(4));
            await turn();
            assert.equal(seen().title, '4');
        }

        first.fire('pointermove', AT);
        assert.deepEqual([first.asked(), second.asked()], [[3, 4, 3], [3, 4, 3]]);
    } finally {
        second.close();
        first.close();
    }
});

test('a pinned chart whose question is never answered asks again when the pointer comes back', async () => {
    await pinnedChart(async ({ fire, chart, asked, seen, update }) => {
        press(fire, AT);
        fire('pointerleave');
        fire('pointermove', NEXT);
        assert.deepEqual(asked(), [3, 3]);
        chart.answers[0].resolve(tipOf('late'));
        await turn();
        assert.equal(seen().title, undefined);
        chart.answers[1].resolve(tipOf(3));
        await turn();
        assert.deepEqual([asked(), seen().title], [[3, 3], '3']);
        fire('pointerleave');
        fire('pointermove', NEXT);
        assert.deepEqual(asked(), [3, 3]);
        await update();
        assert.deepEqual(asked(), [3, 3, 3]);
    });
});

test('leaving while a point waits asks nothing more', async () => {
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, chart, asked, seen }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        fire('pointermove', { clientX: 120, clientY: 50 });
        fire('pointerleave');
        chart.answers[0].resolve(tipOf(13));
        await turn();
        assert.deepEqual([asked(), seen()], [[13], { lines: [] }]);
    });
});

test('the point already shown moves its tooltip without a question', async () => {
    const scroller = scrollerOf('50 10 450 200', 400);
    await wideChart({}, scroller, async ({ fire, asked, seen, reply }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        await reply();
        scroller.scrollLeft = 410;
        fire('scroll');
        assert.deepEqual([asked(), seen()], [[13], { lines: [590], title: '13', left: '102px', top: '4px' }]);
    });
});

test('back at the point already shown the answers for the points between are dropped', async () => {
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, chart, asked, seen, reply }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        await reply();
        fire('pointermove', { clientX: 120, clientY: 50 });
        fire('pointermove', { clientX: 140, clientY: 50 });
        fire('pointermove', { clientX: 100, clientY: 50 });
        chart.answers[1].resolve(tipOf(14));
        await turn();
        assert.deepEqual([asked(), seen()], [[13, 14], { lines: [590], title: '13', left: '107px', top: '4px' }]);
    });
});

test('a chart that is drawn again is asked again for the same point', async () => {
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, chart, asked, reply }) => {
        const change = own => chart.observers[3]([{ target: { nodeType: 1, closest: () => null } }, { target: { nodeType: 1, closest: () => ({}) } }].slice(own ? 1 : 0));
        fire('pointermove', { clientX: 100, clientY: 50 });
        assert.deepEqual(chart.watched[3], { subtree: true, childList: true, attributes: true });
        await reply();
        change(true);
        fire('pointermove', { clientX: 100, clientY: 50 });
        assert.deepEqual(asked(), [13]);
        change(false);
        fire('pointermove', { clientX: 100, clientY: 50 });
        assert.deepEqual(asked(), [13, 13]);
        fire('pointerleave');
        assert.equal(chart.watched[3], null);
        fire('pointermove', { clientX: 100, clientY: 50 });
        assert.notEqual(chart.watched[3], null);
    });
});

test('an answer without a point and a question that fails leave the tooltip as it is', async () => {
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, chart, asked, seen, reply }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        await reply();
        fire('pointermove', { clientX: 120, clientY: 50 });
        chart.answers[1].resolve(null);
        await turn();
        assert.equal(seen().title, '13');
        fire('pointermove', { clientX: 120, clientY: 50 });
        chart.answers[2].reject(new Error('gone'));
        await turn();
        assert.equal(seen().title, '13');
        fire('pointermove', { clientX: 120, clientY: 50 });
        chart.answers[3].resolve(tipOf(14));
        await turn();
        assert.deepEqual([asked(), seen().title], [[13, 14, 14, 14], '14']);
    });
});

test('a chart without a tooltip asks nothing and one whose tooltip is turned off hides it', async () => {
    const points = [{ dataset: { x: '12', y: '100' } }];
    for (const [places, lines] of [[undefined, [590]], [points, [550, 100]]]) {
        await wideChart({ tooltip: 'false' }, scrollerOf('50 10 450 200', 400), ({ fire, calls, seen }) => {
            fire('pointermove', { clientX: 100, clientY: 50 });
            assert.deepEqual([calls, seen()], [[], { lines }]);
        }, places);
        await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, chart, seen, reply }) => {
            fire('pointermove', { clientX: 100, clientY: 50 });
            await reply();
            const before = seen().title !== undefined;
            chart.dataset.tooltip = 'false';
            fire('pointermove', { clientX: 100, clientY: 50 });
            assert.deepEqual([before, seen()], [true, { lines }]);
        }, places);
    }
});

test('a chart that goes away while it is pointed at or moved by the keys leaves nothing in its group', async () => {
    const seen = async (use, gone = first => first.chart.attached.dispose()) => {
        const first = openWideChart({ group: 'g', groupMode: 'tooltip', keys: 'x' }, scrollerOf('50 10 450 200'));
        const second = openWideChart({ group: 'g', groupMode: 'tooltip' }, scrollerOf('50 10 450 200'));
        try {
            globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
            await use(first, second);
            const before = second.seen().lines;
            gone(first);
            return [before, second.seen().lines];
        } finally {
            second.close();
            first.close();
        }
    };

    assert.deepEqual(await seen(first => first.fire('pointermove', { clientX: 200, clientY: 50 })), [[390], []]);
    assert.deepEqual(await seen(first => {
        const tools = keyTools(first);
        tools.focus();
        tools.down('ArrowRight');
        tools.restore();
    }).then(([before, after]) => [before.length, after]), [1, []]);
    assert.deepEqual(await seen((first, second) => second.fire('pointermove', { clientX: 200, clientY: 50 })), [[390], [390]]);
});

test('each chart of a group is asked for its own point and only when the group shows tooltips', async () => {
    for (const [groupMode, asks] of [['tooltip', [[8], [8]]], ['crosshair', [[8], []]]]) {
        const first = openWideChart({ group: 'g', groupMode }, scrollerOf('50 10 450 200'));
        const second = openWideChart({ group: 'g', groupMode }, scrollerOf('50 10 450 200'));
        try {
            globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
            first.fire('pointermove', { clientX: 200, clientY: 50 });
            assert.deepEqual([first.asked(), second.asked()], asks);
            await first.reply();
            await second.reply();
            assert.deepEqual([first.seen().title, second.seen().title], asks.map(([x]) => x?.toString()));
            assert.deepEqual([first.seen().lines, second.seen().lines], [[390], [390]]);
        } finally {
            second.close();
            first.close();
        }
    }
});

test('a point is asked with the place of its series, and the base and the scale of the drawing are sent back', async () => {
    const marker = (x, y) => ({ dataset: { x: String(x), y: String(y) } });
    await wideChart({}, scrollerOf('50 10 450 200', 400), async ({ fire, chart, calls }) => {
        const plot = chart.parts['.mussel-plot'];
        const matrix = plot.transform.baseVal.getItem(0).matrix;
        const shifted = { transform: { baseVal: { numberOfItems: 1, getItem: () => ({ matrix: { ...matrix, e: matrix.e + 40 } }) } }, getScreenCTM: () => ({ ...plot.getScreenCTM(), e: plot.getScreenCTM().e + 20 }) };
        const group = (own, items) => ({ dataset: { kind: 'Scatter' }, closest: () => own, querySelectorAll: selector => (selector === '.mussel-markers > *' ? items : []) });
        const groups = [group(shifted, [marker(18, 100)]), group(plot, [marker(12, 100), marker(12, 60), marker(18, 60), marker(18, 100)])];
        chart.element.querySelectorAll = selector => (selector === '.mussel-series' ? groups : []);
        Object.assign(chart.parts.svg.dataset, { base: '1000', positionScale: '0.1' });
        for (const [clientX, clientY] of [[80, 60], [80, 80], [200, 80], [200, 60], [220, 60]]) {
            fire('pointermove', { clientX, clientY });
            chart.answers.at(-1).resolve(tipOf(clientX));
            await turn();
        }

        assert.deepEqual(calls.map(([name, base, scale]) => [name, base, scale]), Array(5).fill(['OnPointTooltipAsync', '1000', '0.1']));
        assert.deepEqual(calls.map(call => call.slice(3)), [[1, 12, 100], [1, 12, 60], [1, 18, 60], [1, 18, 100], [0, 18, 100]]);
    }, []);
    await wideChart({}, scrollerOf('50 10 450 200', 400), ({ fire, chart, calls }) => {
        chart.parts.svg.dataset.positionScale = '0.1';
        fire('pointermove', { clientX: 100, clientY: 50 });
        assert.deepEqual(calls, [['OnTooltipAsync', '0', '0.1', 13]]);
    });
});

test('a chart of the group that is not attached shows the crosshair without a question', async () => {
    const first = openWideChart({ group: 'g', groupMode: 'tooltip' }, scrollerOf('50 10 450 200'));
    try {
        const second = openWideChart({ group: 'g', groupMode: 'tooltip' }, scrollerOf('50 10 450 200'));
        second.close();
        globalThis.document.querySelectorAll = () => [second.chart.element, first.chart.element];
        first.fire('pointermove', { clientX: 200, clientY: 50 });
        assert.deepEqual([first.asked(), second.asked(), second.seen()], [[8], [], { lines: [390] }]);
    } finally {
        first.close();
    }
});

test('an answer after the chart is disposed changes nothing', async () => {
    const opened = openWideChart({}, scrollerOf('50 10 450 200', 400));
    opened.fire('pointermove', { clientX: 100, clientY: 50 });
    opened.close();
    opened.chart.answers[0].resolve(tipOf(13));
    await turn();

    assert.deepEqual(opened.seen(), { lines: [] });
});

test('a chart that asks for its end is scrolled there once', () => {
    const places = (dataset, later) => {
        const scroller = scrollerOf('50 10 450 200');
        const watched = [];
        pointerChart(dataset, (fire, chart) => {
            watched.push(chart.watched[2]);
            later(chart);
            watched.push(chart.watched[2]);
        }, ({ parts }) => { parts['.mussel-scroll'] = scroller; });
        return { moves: scroller.moves, watched };
    };
    const watch = { attributeFilter: ['data-scroll'] };
    const arrive = value => chart => {
        chart.dataset.scroll = value;
        chart.observers[2]([]);
    };

    assert.deepEqual(places({ scroll: 'end' }, () => { }), { moves: [{ left: 1260, behavior: 'instant' }], watched: [null, null] });
    assert.deepEqual(places({ scroll: 'end', orientation: 'horizontal' }, () => { }), { moves: [{ top: 1230, behavior: 'instant' }], watched: [null, null] });
    assert.deepEqual(places({}, arrive('end')), { moves: [{ left: 1260, behavior: 'instant' }], watched: [watch, null] });
    assert.deepEqual(places({}, arrive(undefined)), { moves: [], watched: [watch, watch] });
});

test('disposing the chart ends the watch for its first position', () => {
    let watched = null;
    pointerChart({}, (fire, chart) => {
        watched = chart.watched;
    });

    assert.deepEqual(watched, [null, null, null, null]);
});

test('a press beside the plot of a wide chart clears the selection and one on its scroll bar does nothing', () => {
    const tap = (dataset, className, clientX = 100) => pointerChart(dataset, fire => {
        fire('pointerdown', { clientX: 100, clientY: 50, target: targetWith(className) });
        fire('pointermove', { clientX, clientY: 50, target: targetWith(className) });
        fire('pointerup', { clientX, clientY: 50, target: targetWith(className) });
    });

    assert.deepEqual(tap({ select: '' }, 'mussel-wide'), [['OnTapAsync', -1e6, -1e6, null]]);
    assert.deepEqual(tap({ select: '' }, 'mussel-wide', 105), []);
    assert.deepEqual(tap({}, 'mussel-wide'), []);
    assert.deepEqual(tap({ select: '' }, 'mussel-scroll'), []);
});

test('a drag with shift and a double click of a wide chart need the part in view', () => {
    const drag = (scrollLeft, clientX) => pointerChart({ zoom: 'in' }, fire => {
        fire('pointerdown', { clientX, clientY: 50, shiftKey: true });
        fire('pointermove', { clientX, clientY: 80 });
        fire('pointerup', { clientX, clientY: 80 });
        fire('pointerdown', { clientX, clientY: 50 });
        fire('pointerup', { clientX, clientY: 50 });
        fire('dblclick', { clientX, clientY: 50 });
    }, ({ parts }) => { parts['.mussel-scroll'] = scrollerOf('50 10 250 200', scrollLeft); });
    const sent = [['OnValueZoomAsync', 80, 140], ['OnDoubleTapAsync']];

    assert.deepEqual(drag(0, 100), sent);
    assert.deepEqual(drag(0, 155), []);
    assert.deepEqual(drag(100, 155), sent);
    assert.deepEqual(drag(200, 100), []);
});

const press = (fire, e, up = {}) => {
    fire('pointerdown', e);
    fire('pointerup', { ...e, ...up });
};

const AT = { clientX: 100, clientY: 50 };
const NEXT = { clientX: 120, clientY: 50 };
const LEFT = { clientX: 10, clientY: 50 };

const changed = chart => chart.observers[0]([{ target: { closest: () => null } }]);

async function pinnedChart(run, dataset = {}, scroller = scrollerOf('50 10 450 200'), points = undefined) {
    await wideChart({ pin: '', ...dataset }, scroller, async opened => {
        const { fire, chart, reply } = opened;
        const update = async () => {
            chart.pending[3].push({ target: { closest: () => null } });
            changed(chart);
            await reply();
        };
        chart.ctm.e = -10 + scroller.scrollLeft;
        await run({ ...opened, update, isPinned: () => opened.tooltip.classes.has('mussel-pinned') });
        assert.deepEqual([...chart.heard.pointerdown.keys()].length > 0, opened.tooltip.classes.has('mussel-pinned'));
        fire('pointerleave');
    }, points);
}

test('a press pins the tooltip of the point under it while the pointer moves on and leaves', async () => {
    await pinnedChart(async ({ fire, asked, seen, reply, isPinned }) => {
        fire('pointermove', AT);
        await reply();
        press(fire, AT);
        const shown = seen();
        assert.deepEqual([isPinned(), shown], [true, { lines: [190], title: '3', left: '107px', top: '4px' }]);
        fire('pointermove', NEXT);
        assert.deepEqual(seen(), shown);
        fire('pointerleave');
        assert.deepEqual([asked(), seen()], [[3], shown]);
    });
});

test('a press on another point moves the pin and one on the same point or beside the plot ends it until the next move', async () => {
    await pinnedChart(async ({ fire, chart, seen, reply, isPinned }) => {
        press(fire, AT);
        await reply();
        fire('pointermove', NEXT);
        press(fire, NEXT);
        await reply();
        assert.deepEqual([isPinned(), seen().lines, seen().title], [true, [230], '4']);
        press(fire, NEXT);
        assert.deepEqual([isPinned(), seen()], [false, { lines: [] }]);
        changed(chart);
        assert.deepEqual(seen(), { lines: [] });
        fire('pointermove', NEXT);
        await reply();
        assert.deepEqual([isPinned(), seen().title], [false, '4']);
        press(fire, NEXT);
        press(fire, LEFT);
        assert.deepEqual([isPinned(), seen()], [false, { lines: [] }]);
        press(fire, { clientX: 100, clientY: 3 });
        assert.equal(isPinned(), false);
    });
});

test('a drag, another button and a chart without the pin do not pin', async () => {
    for (const [dataset, act] of [
        [{}, fire => press(fire, AT, { clientX: 105 })],
        [{}, fire => press(fire, { ...AT, button: 2 })],
        [{ pin: undefined }, fire => press(fire, AT)]
    ]) {
        await pinnedChart(({ fire, isPinned }) => {
            fire('pointermove', AT);
            act(fire);
            assert.equal(isPinned(), false);
        }, dataset);
    }
});

test('a drag keeps the pin', async () => {
    await pinnedChart(async ({ fire, chart, seen, reply, isPinned }) => {
        press(fire, AT);
        await reply();
        fire('pointerdown', NEXT);
        fire('pointermove', { clientX: 140, clientY: 50 });
        assert.equal(chart.press('Escape').stopped, true);
        fire('pointerup', { clientX: 140, clientY: 50 });
        assert.deepEqual([isPinned(), seen().title], [true, '3']);
    }, { range: '1' });
});

test('escape and a press outside the chart end the pin', async () => {
    const outside = (chart, up = {}, down = {}) => {
        chart.beside('pointerdown', { clientX: 500, clientY: 500, ...down });
        chart.beside('pointerup', { clientX: 500, clientY: 500, ...up });
    };
    for (const [act, pinned] of [
        [chart => chart.press('Enter'), true],
        [chart => {
            const { prevented, stopped } = chart.press('Escape');
            assert.deepEqual([prevented, stopped], [true, true]);
        }, false],
        [chart => outside(chart), false],
        [chart => outside(chart, { clientX: 504 }), false],
        [chart => outside(chart, { clientX: 505 }), true],
        [chart => outside(chart, { pointerId: 2 }), true],
        [chart => outside(chart, {}, { button: 2 }), true],
        [chart => outside(chart, {}, { isPrimary: false }), true],
        [chart => outside(chart, {}, { target: 'plot' }), true],
        [chart => chart.beside('pointerup', { clientX: 500, clientY: 500 }), true]
    ]) {
        await pinnedChart(async ({ fire, chart, seen, reply, isPinned }) => {
            press(fire, AT);
            await reply();
            fire('pointerleave');
            act(chart);
            assert.deepEqual([isPinned(), seen().lines, chart.watched[0] !== null], [pinned, pinned ? [190] : [], pinned]);
        });
    }
});

test('a press on the legend of a view keeps the pin', async () => {
    await pinnedChart(({ fire, chart, isPinned }) => {
        chart.element.closest = selector => (selector === '.mussel-view' ? { contains: target => target === 'legend' } : null);
        press(fire, AT);
        for (const [target, pinned] of [['legend', true], ['elsewhere', false]]) {
            chart.beside('pointerdown', { clientX: 5, clientY: 5, target });
            chart.beside('pointerup', { clientX: 5, clientY: 5, target });
            assert.equal(isPinned(), pinned);
        }
    });
});

test('a pinned time stays with its point when the chart moves and goes when the point is out of view or gone', async () => {
    await pinnedChart(async ({ fire, chart, asked, seen, tooltip, reply, update, isPinned }) => {
        const { dataset } = chart.parts.svg;
        dataset.base = '1000';
        press(fire, AT);
        await reply();
        fire('pointerleave');
        tooltip.scrollTop = 30;
        dataset.base = '1002';
        await update();
        assert.deepEqual([seen().lines, seen().title, tooltip.scrollTop, asked()], [[110], '1', 30, [3, 1]]);
        dataset.base = '1002.02';
        await update();
        assert.deepEqual([isPinned(), asked()], [true, [3, 1, 1]]);
        dataset.base = '1002.5';
        await update();
        assert.deepEqual([isPinned(), seen()], [false, { lines: [] }]);
    }, { xKind: 'time' });
    await pinnedChart(async ({ fire, chart, update, isPinned }) => {
        chart.parts.svg.dataset.base = '1000';
        press(fire, AT);
        chart.parts.svg.dataset.base = '990';
        await update();
        assert.equal(isPinned(), false);
    }, { xKind: 'time' });
});

test('a pinned category is followed by its name and repeated names by their place', async () => {
    const names = [...Array(30).keys()].map(String);
    await pinnedChart(async ({ fire, chart, seen, reply, update, isPinned }) => {
        press(fire, AT);
        await reply();
        chart.dataset.categories = JSON.stringify(names.slice(1));
        await update();
        assert.deepEqual(seen().lines, [150]);
        chart.dataset.categories = JSON.stringify(['2', '2', '2', ...names.slice(5)]);
        await update();
        assert.equal(isPinned(), false);
        chart.dataset.categories = JSON.stringify(names.fill('same'));
        fire('pointermove', AT);
        press(fire, AT);
        await update();
        assert.deepEqual([isPinned(), seen().lines], [true, [190]]);
        press(fire, NEXT);
        assert.deepEqual([isPinned(), seen().lines], [true, [230]]);
    });
});

test('scrolling the pinned category out of view ends the pin and scrolling the tooltip does nothing', async () => {
    const scroller = scrollerOf('50 10 450 200');
    await pinnedChart(async ({ fire, seen, reply, isPinned }) => {
        press(fire, AT);
        await reply();
        scroller.scrollLeft = 100;
        fire('scroll', { target: { nodeType: 1, closest: () => ({}) } });
        assert.equal(seen().left, '107px');
        fire('scroll');
        assert.deepEqual([isPinned(), seen().left], [true, '57px']);
        scroller.scrollLeft = 200;
        fire('scroll');
        assert.equal(isPinned(), false);
    }, {}, scroller);
});

test('the pointer in the chart finds its own point again when the pinned one is lost', async () => {
    await pinnedChart(async ({ fire, chart, seen, reply, update, isPinned }) => {
        press(fire, AT);
        await reply();
        fire('pointermove', NEXT);
        chart.dataset.categories = '["a","b","c","d","e"]';
        await update();
        assert.deepEqual([isPinned(), seen().title, seen().lines], [false, '4', [230]]);
    });
});

test('the pin ends when the chart turns it off', async () => {
    await pinnedChart(async ({ fire, chart, update, isPinned }) => {
        press(fire, AT);
        delete chart.dataset.pin;
        await update();
        assert.equal(isPinned(), false);
    });
});

test('the tooltip starts at its top when it is pinned', async () => {
    await pinnedChart(async ({ fire, tooltip, reply }) => {
        fire('pointermove', AT);
        await reply();
        tooltip.scrollTop = 30;
        press(fire, AT);
        assert.equal(tooltip.scrollTop, 0);
    });
});

test('a press or a double click in the pinned tooltip is left to it', async () => {
    await pinnedChart(async ({ fire, chart, calls, reply, isPinned }) => {
        const tooltip = { nodeType: 1, closest: selector => (selector.includes('.mussel-tooltip') ? tooltip : null), classList: { contains: () => false } };
        press(fire, AT);
        await reply();
        press(fire, { ...AT, target: tooltip });
        fire('dblclick', { ...AT, target: tooltip });
        chart.beside('pointerdown', { ...AT, target: 'plot' });
        assert.deepEqual([isPinned(), calls.map(([name]) => name)], [true, ['OnTooltipAsync']]);
    }, { range: '1' });
});

test('a pinned chart is hidden while it is shifted and comes back at its point', async () => {
    await pinnedChart(async ({ fire, chart, seen, reply, isPinned }) => {
        press(fire, AT);
        await reply();
        chart.classes.add('mussel-shifted');
        changed(chart);
        assert.deepEqual([isPinned(), seen()], [true, { lines: [] }]);
        chart.classes.delete('mussel-shifted');
        changed(chart);
        await reply();
        assert.deepEqual([isPinned(), seen().lines, seen().title], [true, [190], '3']);
    });
});

test('dragging the axis of a pinned chart keeps the watch for its changes', async () => {
    await pinnedChart(async ({ fire, chart, isPinned }) => {
        press(fire, AT);
        fire('pointerdown', { clientX: 100, clientY: 112, target: chart.axis });
        assert.deepEqual([isPinned(), chart.watched[0] !== null], [true, true]);
        fire('pointercancel');
    }, { range: '1' });
});

test('the answer of the selection decides whether the pin stays', async () => {
    const pin = (fire, chart) => {
        press(fire, AT);
        chart.answers.at(-1).resolve(true);
    };
    for (const [again, picked, pinned] of [[false, true, true], [false, null, true], [false, false, false], [true, true, true], [true, null, false], [true, false, false]]) {
        await pinnedChart(async ({ fire, chart, calls, isPinned }) => {
            if (again) {
                pin(fire, chart);
                await turn();
            }

            press(fire, AT);
            assert.deepEqual([isPinned(), calls.at(-1)], [true, ['OnTapAsync', 190, 80, null]]);
            chart.answers.at(-1).resolve(picked);
            await turn();
            assert.equal(isPinned(), pinned, `${again} ${picked}`);
        }, { select: '' });
    }
});

test('a late answer and a failed one leave the pin as it is', async () => {
    await pinnedChart(async ({ fire, chart, calls, isPinned }) => {
        const taps = () => calls.flatMap(([name], index) => (name === 'OnTapAsync' ? [chart.answers[index]] : []));
        press(fire, AT);
        press(fire, NEXT);
        taps()[0].resolve(false);
        await turn();
        assert.equal(isPinned(), true);
        taps()[1].reject(new Error('failed'));
        await turn();
        assert.equal(isPinned(), true);
        press(fire, NEXT);
        chart.press('Escape');
        taps()[2].resolve(false);
        await turn();
        assert.equal(isPinned(), false);
    }, { select: '' });
});

test('an answer that takes a new pin away leaves the point under the pointer', async () => {
    await pinnedChart(async ({ fire, chart, calls, seen, isPinned }) => {
        fire('pointermove', AT);
        chart.answers[0].resolve(tipOf(3));
        await turn();
        press(fire, AT);
        chart.answers[calls.findIndex(([name]) => name === 'OnTapAsync')].resolve(false);
        await turn();
        assert.deepEqual([isPinned(), seen().lines], [false, [190]]);
    }, { select: '' });
});

test('a chart that only selects sends its taps without a pin', async () => {
    await pinnedChart(async ({ fire, chart, calls, isPinned }) => {
        press(fire, AT);
        chart.answers.at(-1).resolve(true);
        await turn();
        assert.deepEqual([isPinned(), calls.at(-1)], [false, ['OnTapAsync', 190, 80, null]]);
    }, { pin: undefined, select: '' });
});

test('a pinned chart of a group stays at its point while another one moves the crosshair', async () => {
    const first = openWideChart({ group: 'g', groupMode: 'crosshair', pin: '' }, scrollerOf('50 10 450 200'));
    const second = openWideChart({ group: 'g', groupMode: 'crosshair', pin: '' }, scrollerOf('50 10 450 200'));
    try {
        globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
        first.fire('pointermove', AT);
        press(first.fire, AT);
        assert.deepEqual([first.seen().lines, second.seen().lines], [[190], [190]]);
        first.fire('pointermove', NEXT);
        assert.deepEqual([first.seen().lines, second.seen().lines], [[190], [190]]);
        first.chart.dataset.categories = JSON.stringify([...Array(30).keys()].map(x => String(x + 1)));
        second.chart.dataset.categories = JSON.stringify([...Array(30).keys()].map(x => String(x + 2)));
        changed(first.chart);
        assert.deepEqual([first.seen().lines, second.seen().lines], [[150], [110]]);
        await second.reply();
        assert.equal(second.seen().title, undefined);
        first.fire('pointerleave');
        assert.deepEqual([first.seen().lines, second.seen().lines], [[150], []]);
        changed(first.chart);
        assert.deepEqual(second.seen().lines, []);
        second.fire('pointermove', NEXT);
        assert.deepEqual([first.seen().lines, second.seen().lines], [[150], [230]]);
        second.fire('pointerleave');
        assert.deepEqual([first.seen().lines, second.seen().lines], [[150], []]);
        second.fire('pointermove', NEXT);
        second.chart.beside('pointerdown', NEXT);
        second.chart.beside('pointerup', NEXT);
        assert.deepEqual([first.seen().lines, second.seen().lines], [[], [230]]);
    } finally {
        second.close();
        first.close();
    }
});

test('the pointer that comes back to a pinned chart shows its point in the group again', () => {
    const first = openWideChart({ group: 'g', pin: '' }, scrollerOf('50 10 450 200'));
    const second = openWideChart({ group: 'g', pin: '' }, scrollerOf('50 10 450 200'));
    try {
        globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
        first.fire('pointermove', AT);
        press(first.fire, AT);
        first.fire('pointerleave');
        assert.deepEqual([first.seen().lines, second.seen().lines], [[190], []]);
        first.fire('pointermove', NEXT);
        assert.deepEqual([first.seen().lines, second.seen().lines], [[190], [190]]);
    } finally {
        second.close();
        first.close();
    }
});

test('a pinned chart keeps its question while the pointer comes to another chart of its group', async () => {
    const first = openWideChart({ group: 'g', pin: '' }, scrollerOf('50 10 450 200'));
    const second = openWideChart({ group: 'g', pin: '' }, scrollerOf('50 10 450 200'));
    try {
        globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
        press(first.fire, AT);
        first.fire('pointerleave');
        second.fire('pointermove', NEXT);
        await first.reply();
        assert.deepEqual([first.asked(), first.seen().title], [[3], '3']);
    } finally {
        second.close();
        first.close();
    }
});

test('a pinned point does not move the crosshair of its group', () => {
    const first = openWideChart({ group: 'g', pin: '' }, scrollerOf('50 10 450 200'), [{ dataset: { x: '3', y: '100' } }]);
    const second = openWideChart({ group: 'g', pin: '' }, scrollerOf('50 10 450 200'));
    try {
        globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
        press(first.fire, AT);
        changed(first.chart);
        assert.deepEqual([first.seen().lines, second.seen().lines], [[190, 100], []]);
    } finally {
        second.close();
        first.close();
    }
});

test('the pointer between points far apart takes the nearest one', async () => {
    await pinnedChart(async ({ fire, chart, seen }) => {
        const [group] = chart.element.querySelectorAll('.mussel-series');
        const bars = [0, 1, 7].map(x => rect({ x: String(x), y: '0', height: '80' }, {}));
        chart.lists['.mussel-series'] = () => [{ ...group, querySelectorAll: selector => (selector === '.mussel-bars rect' ? bars : []) }];
        fire('pointermove', NEXT);
        assert.deepEqual(seen().lines, [110]);
    });
});

test('a chart pressed while it is shifted is watched once it is pinned', async () => {
    await pinnedChart(async ({ fire, chart, isPinned }) => {
        chart.classes.add('mussel-shifted');
        fire('pointerdown', AT);
        chart.classes.delete('mussel-shifted');
        fire('pointerup', AT);
        assert.deepEqual([isPinned(), chart.watched[0] !== null], [true, true]);
    });
});

test('an answer for a pin that was lost leaves the point under the pointer', async () => {
    await pinnedChart(async ({ fire, chart, calls, seen, isPinned }) => {
        press(fire, AT);
        press(fire, AT);
        const last = calls.length - 1;
        chart.dataset.categories = '["a","b","c","d","e"]';
        changed(chart);
        assert.deepEqual([isPinned(), seen().lines], [false, [190]]);
        chart.answers[last].resolve(false);
        await turn();
        assert.deepEqual(seen().lines, [190]);
    }, { select: '' });
});

test('a change under the resting pointer is counted before the tooltip asks', async () => {
    await pinnedChart(async ({ fire, asked, reply, update }) => {
        fire('pointermove', AT);
        await reply();
        await update();
        assert.deepEqual(asked(), [3, 3]);
    });
});

test('disposing a pinned chart ends its watches', async () => {
    const opened = openWideChart({ pin: '' }, scrollerOf('50 10 450 200'));
    press(opened.fire, AT);
    opened.close();
    assert.deepEqual([opened.tooltip.classes.size, ...Object.values(opened.chart.heard).map(map => map.size)], [0, 0, 0, 0, 0]);
});

test('a pinned point stays with its series when it moves or another series goes', async () => {
    const markers = values => values.map(([x, y]) => ({ dataset: { x: String(x), y: String(y) } }));
    const points = markers([[3, 100], [3, 40], [5, 60]]);
    await pinnedChart(async ({ fire, chart, calls, seen, reply, update, isPinned }) => {
        const [own] = chart.element.querySelectorAll('.mussel-series');
        const other = { ...own, dataset: { ...own.dataset, color: '#73BF69' }, querySelectorAll: selector => (selector === '.mussel-markers > *' ? markers([[3, 150]]) : []) };
        let shown = [own];
        chart.lists['.mussel-series'] = () => shown;
        press(fire, AT);
        await reply();
        assert.deepEqual([seen().lines, calls.at(-1).slice(3)], [[190, 100], [0, 3, 100]]);
        shown = [other, own];
        points[0].dataset.y = '90';
        await update();
        assert.deepEqual([seen().lines, calls.at(-1).slice(3)], [[190, 110], [1, 3, 90]]);
        press(fire, { clientX: 100, clientY: 65 });
        assert.equal(isPinned(), false);
        press(fire, { clientX: 100, clientY: 65 });
        await reply();
        shown = [own];
        await update();
        assert.deepEqual(calls.at(-1).slice(3), [0, 3, 90]);
        press(fire, { clientX: 100, clientY: 80 });
        await reply();
        assert.deepEqual([isPinned(), calls.at(-1).slice(3)], [true, [0, 3, 40]]);
        press(fire, { clientX: 100, clientY: 80 });
        assert.equal(isPinned(), false);
        press(fire, AT);
        points[0].dataset.outside = 'true';
        points[1].dataset.y = '-90';
        await update();
        assert.equal(isPinned(), false);
        delete points[0].dataset.outside;
        press(fire, AT);
        shown = [other];
        await update();
        assert.equal(isPinned(), false);
    }, {}, undefined, points);
});

test('a point is asked with its place among the series of points while a line comes and goes', async () => {
    const points = [{ dataset: { x: '3', y: '100' } }];
    await pinnedChart(async ({ fire, chart, calls, seen, reply, update, isPinned }) => {
        const [own] = chart.element.querySelectorAll('.mussel-series');
        const line = { ...own, dataset: { color: '#73BF69', kind: 'Line' }, querySelectorAll: selector => (selector === '.mussel-stroke path' ? [{ getAttribute: () => 'M3,10 4,20' }] : []) };
        let shown = [own];
        chart.lists['.mussel-series'] = () => shown;
        press(fire, AT);
        await reply();
        shown = [line, own];
        await update();
        assert.deepEqual([isPinned(), seen().lines, calls.at(-1).slice(3)], [true, [190, 100], [0, 3, 100]]);
        shown = [own];
        await update();
        assert.deepEqual([isPinned(), calls.at(-1).slice(3)], [true, [0, 3, 100]]);
    }, {}, undefined, points);
});

test('the dot of a point keeps the color of its marker while it is hovered and while it is pinned', async () => {
    const marker = (x, y, fill) => ({ dataset: { x: String(x), y: String(y) }, getAttribute: name => (name === 'fill' ? fill : null) });
    const points = [marker(3, 100, '#333'), marker(8, 100, null)];
    await pinnedChart(async ({ fire, chart, reply, update }) => {
        const [own] = chart.element.querySelectorAll('.mussel-series');
        own.dataset.tones = '["#000","50","#111"]';
        const dots = () => chart.element.querySelector('.mussel-hover').dots.map(dot => dot.attributes.fill);
        fire('pointermove', { ...AT, type: 'pointermove' });
        assert.deepEqual(dots(), ['#333']);
        press(fire, AT);
        await reply();
        points[0] = marker(3, 100, '#444');
        await update();
        assert.deepEqual(dots(), ['#444']);
        points[0] = marker(3, 100, null);
        await update();
        assert.deepEqual(dots(), ['#111']);
    }, {}, undefined, points);
});

test('a pinned time stays when only the series of points are left', async () => {
    await pinnedChart(async ({ fire, chart, calls, seen, reply, update, isPinned }) => {
        const [own] = chart.element.querySelectorAll('.mussel-series');
        const points = { ...own, dataset: { color: '#73BF69', kind: 'Scatter' }, querySelectorAll: selector => (selector === '.mussel-markers > *' ? [{ dataset: { x: '3', y: '100' } }] : []) };
        let shown = [own, points];
        chart.lists['.mussel-series'] = () => shown;
        press(fire, AT);
        await reply();
        shown = [points];
        await update();
        assert.deepEqual([isPinned(), seen().lines, calls.at(-1)], [true, [190], ['OnTooltipAsync', '0', undefined, 3]]);
        points.querySelectorAll = () => [];
        await update();
        assert.equal(isPinned(), false);
    });
});

test('a pinned point is followed step by step and is not taken for another one of its color', async () => {
    const markers = values => values.map(([x, y]) => ({ dataset: { x: String(x), y: String(y) } }));
    const points = markers([[3, 100], [3, 40]]);
    await pinnedChart(async ({ fire, chart, calls, reply, update, isPinned }) => {
        const [own] = chart.element.querySelectorAll('.mussel-series');
        const twin = { ...own, querySelectorAll: selector => (selector === '.mussel-markers > *' ? markers([[3, 180]]) : []) };
        chart.lists['.mussel-series'] = () => [twin, own];
        press(fire, AT);
        await reply();
        for (const [first, second] of [[70, 40], [48, 94]]) {
            points[0].dataset.y = String(first);
            points[1].dataset.y = String(second);
            await update();
            assert.deepEqual(calls.at(-1).slice(3), [1, 3, first]);
        }

        chart.dataset.xKind = 'number';
        await update();
        assert.equal(isPinned(), false);
    }, {}, undefined, points);
});

function itemChart(run) {
    const item = (tip, left, width) => ({ dataset: { tip: JSON.stringify(tip) }, box: { left, top: 20, width, height: 40 }, closest() { return this; }, getBoundingClientRect() { return this.box; } });
    const items = [item({ t: 'One', r: [] }, 0, 100), item({ t: '', r: [['#5794F2', 'Two', '5']] }, 100, 100), item({ t: '10 – 12', r: [], k: '10 web' }, 200, 50)];
    const classes = new Set();
    const tooltip = { hidden: true, style: {}, scrollTop: 0, offsetWidth: 50, offsetHeight: 20, texts: [], classList: { add: name => classes.add(name), remove: name => classes.delete(name) }, replaceChildren() { this.texts = []; }, appendChild(child) { this.texts.push(child.textContent ?? child.parts[1].textContent); } };
    const opened = openPointerChart({ trackball: 'hover', hover: 'item', tooltip: 'true', pin: '' }, ({ element, parts, lists }) => {
        element.contains = target => items.includes(target);
        element.getBoundingClientRect = () => ({ left: 0, top: 0, width: 400, height: 200 });
        parts['.mussel-tooltip'] = tooltip;
        parts.svg.contains = target => items.includes(target) || target.empty;
        lists['[data-tip]'] = () => items;
    });
    globalThis.document.createElement = () => ({ style: {}, parts: [], append(...parts) { this.parts = [null, parts[1]]; }, appendChild() { } });
    globalThis.document.elementFromPoint = () => null;
    try {
        run({ ...opened, items, item, tooltip, isPinned: () => classes.has('mussel-pinned'), update: () => opened.chart.observers[0]([{ target: { closest: () => null } }]) });
    } finally {
        opened.close();
    }
}

test('a pinned item is found again by its name and its tooltip keeps the place inside it', () => {
    itemChart(({ fire, items, tooltip, isPinned, update }) => {
        press(fire, { clientX: 125, clientY: 30, target: items[1] });
        assert.deepEqual([isPinned(), tooltip.texts, tooltip.style.left, tooltip.style.top], [true, ['5'], '137px', '42px']);
        fire('pointerleave');
        [items[0], items[1]] = [items[1], items[0]];
        items[0].box = { left: 20, top: 40, width: 200, height: 80 };
        update();
        assert.deepEqual([isPinned(), tooltip.style.left, tooltip.style.top], [true, '82px', '72px']);
        const [tip] = [items[0].dataset.tip];
        items[0].dataset.tip = items[1].dataset.tip;
        items[1].dataset.tip = tip.replace('"5"', '"6"');
        update();
        assert.deepEqual([isPinned(), tooltip.texts, tooltip.style.left], [true, ['6'], '37px']);
        items.splice(1, 1);
        update();
        assert.deepEqual([isPinned(), tooltip.hidden], [false, true]);
    });
});

test('an item with a key of its own is followed by it while its title changes', () => {
    itemChart(({ fire, items, tooltip, isPinned, update }) => {
        press(fire, { clientX: 210, clientY: 30, target: items[2] });
        items[2].dataset.tip = '{"t":"10 – 13","r":[],"k":"10 web"}';
        update();
        assert.deepEqual([isPinned(), tooltip.texts], [true, ['10 – 13']]);
        items[2].dataset.tip = '{"t":"10 – 13","r":[],"k":"11 web"}';
        update();
        assert.equal(isPinned(), false);
    });
});

test('a press on the pinned item or between the items ends the pin and one on another item moves it', () => {
    itemChart(({ fire, items, item, tooltip, isPinned }) => {
        const at = (target, clientX) => press(fire, { clientX, clientY: 30, target });
        at(items[0], 10);
        at(items[1], 110);
        assert.deepEqual([isPinned(), tooltip.texts], [true, ['5']]);
        at(items[1], 150);
        assert.equal(isPinned(), false);
        at(items[1], 150);
        at({ empty: true, closest: () => null }, 300);
        assert.equal(isPinned(), false);
        items.push(item({ t: 'One', r: [] }, 300, 50));
        at(items[0], 10);
        at(items[3], 310);
        assert.equal(isPinned(), true);
        at(items[3], 310);
        assert.equal(isPinned(), false);
    });
});

test('a pinned item keeps its tooltip while the pointer moves over another one', () => {
    itemChart(({ fire, items, tooltip, isPinned }) => {
        press(fire, { clientX: 10, clientY: 30, target: items[0] });
        fire('pointermove', { clientX: 110, clientY: 30, target: items[1] });
        assert.deepEqual([isPinned(), tooltip.texts], [true, ['One']]);
    });
});

test('items without a title are told apart by the name of their row', () => {
    itemChart(({ fire, items, tooltip, isPinned, update }) => {
        items[0].dataset.tip = '{"t":"","r":[["#73BF69","Three","7"]]}';
        press(fire, { clientX: 110, clientY: 30, target: items[1] });
        [items[0].dataset.tip, items[1].dataset.tip] = [items[1].dataset.tip, items[0].dataset.tip];
        update();
        assert.deepEqual([isPinned(), tooltip.texts], [true, ['5']]);
    });
});

test('an item without a name is pinned', () => {
    itemChart(({ fire, items, isPinned }) => {
        items[0].dataset.tip = '{"t":"","r":[]}';
        press(fire, { clientX: 10, clientY: 30, target: items[0] });
        assert.equal(isPinned(), true);
    });
});

test('a tooltip whose text did not change is not written again', () => {
    itemChart(({ fire, items, tooltip, update }) => {
        press(fire, { clientX: 10, clientY: 30, target: items[0] });
        const [first] = tooltip.texts;
        tooltip.texts = [first, 'kept'];
        update();
        assert.deepEqual(tooltip.texts, ['One', 'kept']);
    });
});

const hostOf = visible => {
    const host = { isConnected: true, dataset: { keys: '' }, closest: selector => (selector === '[data-keys]' ? host : null), matches: selector => selector === ':focus-visible' && visible(), contains: target => target === host };
    return host;
};

function keyTools(opened) {
    const frames = [];
    let visible = true;
    let last = null;
    const saved = globalThis.requestAnimationFrame;
    globalThis.requestAnimationFrame = callback => frames.push(callback);
    globalThis.cancelAnimationFrame = id => { frames[id - 1] = null; };
    const host = hostOf(() => visible);
    globalThis.document.activeElement = null;
    const send = (name, key, e) => {
        const event = { key, target: host, repeat: false, prevented: 0, stopped: false, preventDefault() { this.prevented++; }, stopPropagation() { this.stopped = true; }, ...e };
        if (name === 'keydown') {
            [...opened.chart.keys.keys()].forEach(handler => handler(event));
        }

        last = event;
        if (!event.stopped) {
            opened.chart.listeners[name].forEach(handler => handler(event));
        }

        return event.prevented > 0;
    };
    return {
        ...opened,
        host,
        down: (key, e) => send('keydown', key, e),
        up: (key, e) => send('keyup', key, e),
        stopped: () => last.stopped,
        focus: (shows = true) => {
            visible = shows;
            globalThis.document.activeElement = host;
            opened.fire('focusin', { target: host });
        },
        blur: (active = null, relatedTarget = null) => {
            globalThis.document.activeElement = active;
            opened.fire('focusout', { target: host, relatedTarget });
        },
        frame: time => {
            const [callback] = frames.splice(0).filter(x => x !== null);
            callback?.(time);
            return callback !== undefined;
        },
        restore: () => { globalThis.requestAnimationFrame = saved; }
    };
}

async function keyChart(dataset, run, { scroller = null, points } = {}) {
    await wideChart(dataset, scroller ?? scrollerOf('50 10 450 200'), async opened => {
        if (scroller === null) {
            opened.chart.parts['.mussel-scroll'] = null;
        }

        const tools = keyTools(opened);
        const update = () => changed(opened.chart);
        const isPinned = () => opened.tooltip.classes.has('mussel-pinned');
        const rings = () => opened.chart.parts['.mussel-hover'].dots.filter(dot => dot.attributes.class === 'mussel-mark-frame').map(({ attributes }) => [attributes.cx, attributes.cy]);
        const lines = () => opened.seen().lines;
        try {
            await run({ ...tools, update, isPinned, rings, lines });
        } finally {
            tools.restore();
        }
    }, points);
}

const lineOf = (own, color, d, dataset = {}) => ({ ...own, dataset: { color, kind: 'Line', ...dataset }, querySelectorAll: selector => (selector === '.mussel-stroke path' ? [{ getAttribute: () => d }] : []) });

const pointsOf = (own, color, values, dataset = {}) => ({ ...own, dataset: { color, kind: 'Scatter', ...dataset }, querySelectorAll: selector => (selector === '.mussel-markers > *' ? values.map(([x, y]) => ({ dataset: { x: String(x), y: String(y) } })) : []) });

const withSeries = (chart, ...makers) => {
    const [own] = chart.element.querySelectorAll('.mussel-series');
    const list = makers.map(make => make(own));
    chart.lists['.mussel-series'] = () => list;
    return list;
};

test('the focus by the keyboard shows the middle and the arrows, home and end move to the points beside it', async () => {
    await keyChart({}, async ({ focus, down, lines, seen, reply }) => {
        focus();
        await reply();
        assert.deepEqual([lines(), seen().title], [[630], '14']);
        const places = ['ArrowRight', 'ArrowRight', 'ArrowLeft', 'End', 'ArrowRight', 'Home', 'ArrowLeft'].map(key => [down(key), lines()[0]]);
        assert.deepEqual(places, [670, 710, 670, 1230, 1230, 70, 70].map(x => [true, x]));
        await reply();
        assert.equal(seen().title, '0');
    });
});

test('a horizontal chart moves with the up and down arrows and leaves the other two to the page', async () => {
    await keyChart({ orientation: 'horizontal' }, ({ focus, down, lines }) => {
        focus();
        const places = ['ArrowDown', 'ArrowUp', 'ArrowUp', 'ArrowLeft', 'ArrowRight'].map(key => [down(key), lines()[0]]);
        assert.deepEqual(places, [[true, 630], [true, 590], [true, 550], [false, 550], [false, 550]]);
    });
});

test('keys with ctrl, alt or meta, from another part of the chart and of no use to the chart are left to the page', async () => {
    await keyChart({}, ({ focus, down, lines, calls }) => {
        const elsewhere = { closest: () => null };
        const inTip = { closest: selector => (selector === '[data-key-list]' ? null : inTip) };
        for (const e of [{ ctrlKey: true }, { altKey: true }, { metaKey: true }, { target: elsewhere }, { target: inTip }]) {
            assert.deepEqual([down('ArrowRight', e), down('Enter', e), lines()], [false, false, []]);
        }

        focus();
        const sent = calls.length;
        for (const key of ['ArrowUp', 'ArrowDown', 'PageUp', 'PageDown', '-', 'Tab', 'a', 'Shift']) {
            assert.deepEqual([key, down(key), lines()], [key, false, [630]]);
        }

        assert.equal(calls.length, sent);
    });
});

test('the focus by a press shows nothing and the first arrow starts from the pointer', async () => {
    await keyChart({}, ({ fire, focus, down, lines }) => {
        const move = place => fire('pointermove', { ...place, type: 'pointermove' });
        focus(false);
        assert.deepEqual(lines(), []);
        down('ArrowRight');
        assert.deepEqual(lines(), [630]);
        move(AT);
        assert.deepEqual(lines(), [190]);
        move(AT);
        down('ArrowRight');
        assert.deepEqual(lines(), [230]);
        move(AT);
        assert.deepEqual(lines(), [230]);
        move({ clientX: 100, clientY: 60 });
        assert.deepEqual(lines(), [190]);
        down('ArrowRight');
        move({ clientX: 120, clientY: 60 });
        down('ArrowRight');
        assert.deepEqual(lines(), [270]);
    });
});

test('the place of the keys stays while the pointer leaves the chart', async () => {
    await keyChart({}, ({ fire, down, lines, chart }) => {
        fire('pointermove', AT);
        down('ArrowRight');
        fire('pointerleave');
        assert.deepEqual([lines(), chart.watched[0] !== null], [[230], true]);
        down('ArrowRight');
        assert.deepEqual(lines(), [270]);
    });
});

test('a held arrow glides a hundred pixels a second on the points and twice as fast with shift until it is released', async () => {
    await keyChart({}, ({ focus, down, up, frame, lines }) => {
        const run = times => times.map(time => [frame(time), lines()[0]]);
        focus();
        down('ArrowRight');
        assert.deepEqual([down('ArrowRight', { repeat: true }), lines()], [true, [670]]);
        assert.deepEqual(run([1000, 1100, 1190, 1210, 1310]), [670, 670, 670, 710, 710].map(x => [true, x]));
        down('Shift');
        assert.deepEqual(run([1410, 1510]), [[true, 710], [true, 750]]);
        up('Shift');
        assert.deepEqual(run([1610, 1710]), [[true, 750], [true, 750]]);
        down('ArrowRight', { repeat: true, shiftKey: true });
        assert.deepEqual(run([1790]), [[true, 790]]);
        up('ArrowRight');
        assert.deepEqual([frame(1900), lines()], [false, [790]]);
        down('ArrowRight', { repeat: true });
        down('Home');
        assert.deepEqual([frame(2000), lines()], [false, [70]]);
    });
});

test('a glide stops at the end, starts again from it and takes no more than a tenth of a second at once', async () => {
    await keyChart({}, ({ focus, down, up, frame, lines }) => {
        focus();
        down('End');
        down('ArrowRight', { repeat: true });
        [0, 100, 200, 300, 400].forEach(frame);
        assert.deepEqual(lines(), [1230]);
        down('ArrowLeft', { repeat: true });
        [500, 600, 700, 710].forEach(frame);
        assert.deepEqual(lines(), [1190]);
        frame(9000);
        assert.deepEqual(lines(), [1190]);
        up('ArrowLeft');
        down('ArrowLeft');
        assert.deepEqual([frame(9100), lines()], [false, [1150]]);
    });
});

test('the pointer and the end of the focus stop a glide', async () => {
    for (const act of [({ fire }) => fire('pointermove', AT), ({ blur }) => blur(), ({ down }) => down('Escape')]) {
        await keyChart({}, tools => {
            tools.focus();
            tools.down('ArrowRight', { repeat: true });
            act(tools);
            assert.equal(tools.frame(100), false);
        });
    }
});

test('the up and down arrows choose the series by its height and a ring marks its point', async () => {
    await keyChart({ select: '', keys: 'series' }, ({ chart, focus, down, rings, lines, calls }) => {
        withSeries(chart,
            own => lineOf(own, '#111', 'M14,100 15,20', { series: '0' }),
            own => lineOf(own, '#222', 'M14,150 15,30', { series: '1' }),
            own => lineOf(own, '#333', 'M14,50', { series: '2' }));
        focus();
        assert.deepEqual([lines(), rings()], [[630], [[630, 100]]]);
        const chosen = ['ArrowUp', 'ArrowUp', 'ArrowDown', 'ArrowDown', 'ArrowDown'].map(key => [down(key), rings()[0][1]]);
        assert.deepEqual(chosen, [50, 50, 100, 150, 150].map(y => [true, y]));
        down('ArrowUp');
        down('ArrowUp');
        down('ArrowRight');
        assert.deepEqual([lines(), rings()], [[670], [[670, 170]]]);
        down('Enter');
        assert.deepEqual(calls.at(-1), ['OnTapAsync', 670, 170, 1]);
        down('ArrowLeft');
        assert.deepEqual(rings(), [[630, 50]]);
    });
});

test('the series that is chosen stays chosen where it has no point and is taken again after it', async () => {
    await keyChart({ select: '', keys: 'series' }, ({ chart, focus, down, rings }) => {
        withSeries(chart, own => lineOf(own, '#111', 'M14,100 15,20 16,60'), own => lineOf(own, '#222', 'M14,150 16,30'));
        focus();
        down('ArrowUp');
        down('ArrowUp');
        assert.deepEqual(rings(), [[630, 50]]);
        down('ArrowRight');
        assert.deepEqual(rings(), [[670, 180]]);
        down('ArrowRight');
        assert.deepEqual(rings(), [[710, 170]]);
    });
});

test('the points of a chart of points are taken in their order and the up and down arrows change the series', async () => {
    await keyChart({ xKind: 'number', select: '', keys: 'series' }, ({ chart, focus, down, seen, rings, calls }) => {
        withSeries(chart,
            own => pointsOf(own, '#111', [[14, 50], [12, 100], [14, 100], [20, 60]], { series: '0' }),
            own => pointsOf(own, '#222', [[13, 30], [19, 60]], { series: '1' }));
        focus();
        assert.deepEqual([seen().lines, rings()], [[630, 100], []]);
        const places = ['ArrowRight', 'ArrowRight', 'ArrowRight', 'Home', 'ArrowRight', 'ArrowDown', 'ArrowDown', 'ArrowRight', 'ArrowUp', 'ArrowUp'].map(key => [down(key), ...seen().lines]);
        assert.deepEqual(places, [[630, 150], [870, 140], [870, 140], [550, 100], [630, 100], [590, 170], [590, 170], [830, 140], [870, 140], [870, 140]].map(place => [true, ...place]));
        down('ArrowDown');
        down('Enter');
        assert.deepEqual(calls.at(-1), ['OnTapAsync', 830, 140, 1]);
    }, { points: [] });
});

test('enter and space pin and select the point like a press and end the pin when used again', async () => {
    for (const key of ['Enter', ' ']) {
        await keyChart({ pin: '', select: '' }, async ({ chart, focus, down, lines, calls, isPinned }) => {
            chart.element.querySelectorAll('.mussel-series')[0].dataset.series = '4';
            focus();
            assert.deepEqual([down(key), isPinned(), lines(), calls.at(-1)], [true, true, [630], ['OnTapAsync', 630, 120, 4]]);
            const sent = calls.length;
            assert.deepEqual([down(key, { repeat: true }), calls.length], [true, sent]);
            down(key);
            assert.deepEqual([isPinned(), calls.length], [true, sent + 1]);
            chart.answers.at(-1).resolve(false);
            await turn();
            assert.deepEqual([isPinned(), lines()], [false, [630]]);
        });
    }

    await keyChart({ pin: '' }, ({ focus, down, lines, isPinned }) => {
        focus();
        down('Enter');
        assert.equal(isPinned(), true);
        down('Enter');
        assert.deepEqual([isPinned(), lines()], [false, [630]]);
    });
    await keyChart({}, ({ focus, down, calls, isPinned }) => {
        focus();
        const sent = calls.length;
        assert.deepEqual([down('Enter'), isPinned(), calls.length], [true, false, sent]);
    });
});

test('an arrow ends the pin and moves on from it', async () => {
    await keyChart({ pin: '' }, ({ fire, chart, down, lines, isPinned, focus }) => {
        press(fire, AT);
        fire('pointermove', { clientX: 200, clientY: 50 });
        assert.deepEqual([isPinned(), lines()], [true, [190]]);
        focus(false);
        down('ArrowRight');
        assert.deepEqual([isPinned(), lines()], [false, [230]]);
        fire('pointerleave');
        down('Enter');
        down('ArrowLeft');
        assert.deepEqual([isPinned(), lines(), chart.watched[0] !== null], [false, [190], true]);
        down('ArrowRight');
        down('Enter');
        down('ArrowRight', { repeat: true });
        assert.equal(isPinned(), true);
        down('ArrowLeft');
        assert.deepEqual([isPinned(), lines()], [false, [190]]);
    });
});

test('escape removes the crosshair and the pin and the next arrow goes on from there', async () => {
    await keyChart({ pin: '' }, ({ focus, down, stopped, lines, isPinned, chart }) => {
        focus();
        assert.deepEqual([down('Escape'), stopped(), lines(), down('Escape'), stopped(), chart.watched[0]], [true, true, [], false, false, null]);
        down('ArrowRight');
        assert.deepEqual(lines(), [670]);
        down('Enter');
        assert.deepEqual([isPinned(), down('Escape'), isPinned(), lines(), down('Escape')], [true, true, false, [], false]);
        down('ArrowRight');
        assert.deepEqual(lines(), [710]);
    });
});

test('space with the arrows takes a range and sends it when it is released', async () => {
    const plot = { plot: '50 10 1250 200' };
    await keyChart({ range: '' }, ({ chart, focus, down, up, calls }) => {
        Object.assign(chart.layer.dataset, plot);
        const band = () => chart.layer.firstElementChild?.attributes;
        const ranges = () => calls.filter(([name]) => name === 'OnRangeAsync');
        focus();
        assert.deepEqual([down(' '), band()], [true, undefined]);
        down('ArrowRight');
        down(' ', { repeat: true });
        down('ArrowRight');
        assert.deepEqual([Number(band().x), Number(band().width)], [630.5, 79]);
        for (const key of ['Enter', '-', 'PageUp', 'PageDown']) {
            assert.equal(down(key), true);
        }

        assert.deepEqual([up(' '), band(), ranges()], [true, undefined, [['OnRangeAsync', 630, 710]]]);
        down(' ');
        down('ArrowLeft');
        up(' ');
        assert.deepEqual(ranges().at(-1), ['OnRangeAsync', 670, 710]);
        down(' ');
        down('ArrowLeft');
        down('ArrowRight');
        up(' ');
        assert.equal(ranges().length, 2);
        down(' ');
        down('ArrowRight');
        assert.deepEqual([down('Escape'), band(), up(' '), ranges().length], [true, undefined, false, 2]);
    });
});

test('a range goes on while an arrow is held and is kept when the end is pushed', async () => {
    await keyChart({ range: '' }, ({ chart, focus, down, up, frame, calls, update }) => {
        chart.layer.dataset.plot = '50 10 1250 200';
        focus();
        down(' ');
        down('ArrowRight', { repeat: true });
        [0, 100, 200, 300].forEach(frame);
        assert.equal(Number(chart.layer.firstElementChild.attributes.width), 39);
        up('ArrowRight');
        up(' ');
        assert.deepEqual(calls.at(-1), ['OnRangeAsync', 630, 670]);
        down('End');
        down('ArrowLeft');
        down(' ');
        down('ArrowRight');
        down('ArrowRight');
        chart.layer.firstElementChild.attributes.width = '0';
        update();
        assert.equal(Number(chart.layer.firstElementChild.attributes.width), 39);
        up(' ');
        assert.deepEqual(calls.at(-1), ['OnRangeAsync', 1190, 1230]);
    });
});

test('space released without a move is a press even when an arrow was pushed at the end', async () => {
    await keyChart({ range: '', pin: '', select: '' }, ({ chart, focus, down, up, calls, isPinned }) => {
        chart.layer.dataset.plot = '50 10 1250 200';
        focus();
        down('End');
        down(' ');
        assert.equal(isPinned(), false);
        down('ArrowRight');
        up(' ');
        assert.deepEqual([isPinned(), calls.at(-1)], [true, ['OnTapAsync', 1230, 120, null]]);
    });
});

test('escape during a range of a pinned chart ends the range alone', async () => {
    await keyChart({ range: '', pin: '' }, ({ chart, focus, down, up, isPinned }) => {
        chart.layer.dataset.plot = '50 10 1250 200';
        focus();
        down(' ');
        up(' ');
        down(' ');
        down('Escape');
        assert.deepEqual([up(' '), isPinned()], [false, true]);
    });
});

test('minus is a double click and page up and page down move half of the range', async () => {
    await keyChart({ range: '' }, ({ chart, focus, down, calls }) => {
        chart.layer.dataset.plot = '50 10 1250 200';
        focus();
        const sent = calls.length;
        assert.deepEqual([down('-'), down('-', { repeat: true }), calls.slice(sent)], [true, true, [['OnDoubleTapAsync']]]);
        assert.equal(down('PageUp'), false);
    });
    for (const [key, shift] of [['PageUp', 600], ['PageDown', -600]]) {
        await keyChart({ range: '' }, ({ chart, focus, down, calls }) => {
            chart.layer.dataset.plot = '50 10 1250 200';
            chart.parts['.mussel-pan-area'] = {};
            focus();
            const sent = calls.length;
            assert.deepEqual([down(key), down(key), calls.slice(sent)], [true, true, [['OnPanAsync', shift]]]);
        });
    }

    await keyChart({ range: '', orientation: 'horizontal' }, ({ chart, focus, down, calls }) => {
        chart.layer.dataset.plot = '50 10 1250 200';
        chart.parts['.mussel-pan-area'] = {};
        focus();
        down('PageUp');
        assert.deepEqual(calls.at(-1), ['OnPanAsync', 95]);
    });
    await keyChart({ zoom: 'in' }, ({ focus, down, calls }) => {
        focus();
        down('-');
        assert.deepEqual(calls.at(-1), ['OnDoubleTapAsync']);
    });
});

test('the place of the keys follows its point while the data moves and takes the nearest one when it is gone', async () => {
    await keyChart({ xKind: 'number' }, ({ chart, focus, down, lines, update }) => {
        let d = 'M10,50 11,60 12,70 13,80 14,90 15,20';
        chart.lists['.mussel-series'] = () => [lineOf(own, '#111', d)];
        const own = chart.element.querySelectorAll('.mussel-plot')[0] ?? { closest: () => chart.parts['.mussel-plot'] };
        focus();
        down('ArrowLeft');
        assert.deepEqual(lines(), [590]);
        chart.parts.svg.dataset.base = '2';
        d = 'M8,50 9,60 10,70 11,80 12,90 13,20';
        update();
        assert.deepEqual(lines(), [510]);
        chart.parts.svg.dataset.base = '20';
        d = 'M0,50 1,60 2,70';
        update();
        assert.deepEqual(lines(), [70]);
        down('ArrowRight');
        assert.deepEqual(lines(), [110]);
        d = '';
        update();
        assert.deepEqual(lines(), []);
    });
});

test('the place of the keys is kept where its category is gone and starts again on another kind of axis', async () => {
    await keyChart({}, ({ chart, focus, down, lines, update }) => {
        focus();
        down('ArrowRight');
        chart.dataset.categories = JSON.stringify([...Array(30).keys()].map(index => `x${index}`));
        update();
        assert.deepEqual(lines(), [670]);
        chart.dataset.xKind = 'number';
        update();
        assert.deepEqual(lines(), [630]);
        const plot = chart.parts['.mussel-plot'];
        chart.parts['.mussel-plot'] = null;
        update();
        assert.equal(down('ArrowRight'), false);
        chart.parts['.mussel-plot'] = plot;
        update();
        assert.deepEqual(lines(), [630]);
    });
});

test('a pinned point that is gone leaves the keys on the nearest one', async () => {
    await keyChart({ xKind: 'number', pin: '' }, ({ chart, focus, down, lines, isPinned, update }) => {
        withSeries(chart, own => lineOf(own, '#111', 'M10,50 14,90'));
        focus();
        down('Enter');
        withSeries(chart, () => lineOf({ closest: () => chart.parts['.mussel-plot'] }, '#111', 'M10,50 12,90'));
        update();
        assert.deepEqual([isPinned(), lines()], [false, [550]]);
    });
});

test('only the points inside the plot are reached', async () => {
    await keyChart({ xKind: 'number' }, ({ chart, focus, down, lines }) => {
        withSeries(chart, own => lineOf(own, '#111', 'M-5,50 3,50 14,90 40,50'));
        focus();
        down('Home');
        assert.deepEqual(lines(), [190]);
        down('End');
        assert.deepEqual(lines(), [630]);
    });
    await keyChart({ xKind: 'number' }, ({ chart, focus, down, lines }) => {
        const [first] = withSeries(chart, own => pointsOf(own, '#111', [[2, 50], [3, 50], [14, 90], [20, 900]]));
        const markers = first.querySelectorAll('.mussel-markers > *');
        markers[0].dataset.outside = 'true';
        first.querySelectorAll = selector => (selector === '.mussel-markers > *' ? markers : []);
        focus();
        down('Home');
        assert.deepEqual(lines(), [190, 150]);
        down('End');
        assert.deepEqual(lines(), [630, 110]);
        assert.deepEqual([down('ArrowUp'), down('ArrowDown')], [false, false]);
        chart.element.classList.add('mussel-shifted');
        down('Home');
        assert.deepEqual(lines(), []);
    }, { points: [] });
});

test('two series of one color are told apart and one without a point inside the plot is left out', async () => {
    await keyChart({ select: '', keys: 'series' }, ({ chart, focus, down, rings }) => {
        withSeries(chart, own => lineOf(own, '#111', 'M14,50 15,900'), own => lineOf(own, '#111', 'M14,100 15,900'), own => lineOf(own, '#111', 'M14,150 15,900'));
        focus();
        const seen = ['ArrowUp', 'ArrowUp', 'ArrowDown', 'ArrowDown'].map(key => [down(key), rings()[0][1]]);
        assert.deepEqual(seen, [100, 50, 100, 150].map(y => [true, y]));
        down('ArrowRight');
        assert.deepEqual([down('ArrowUp'), rings()], [true, []]);
    });
});

test('enter takes the middle first and then the place where the keys or the pointer are', async () => {
    await keyChart({ pin: '' }, ({ focus, down, lines, isPinned }) => {
        focus(false);
        assert.deepEqual([down('Enter'), lines(), isPinned()], [true, [630], false]);
        down('Enter');
        assert.equal(isPinned(), true);
    });
    await keyChart({}, ({ fire, chart, down, lines }) => {
        fire('pointermove', AT);
        down('Enter');
        fire('pointerleave');
        assert.deepEqual(lines(), [190]);
        down('Escape');
        down('Enter');
        assert.deepEqual([lines(), chart.watched[0] !== null], [[190], true]);
    });
});

test('the point is asked for again when the keys come back and the mark of the current item asks nothing', async () => {
    await keyChart({}, async ({ chart, focus, blur, down, reply, calls }) => {
        focus();
        await reply();
        blur();
        focus();
        assert.equal(calls.length, 2);
        await reply();
        down('ArrowRight');
        await reply();
        const sent = calls.length;
        const { dots } = chart.parts['.mussel-hover'];
        chart.observers[0]([{ attributeName: 'data-current', target: { closest: () => null } }]);
        assert.deepEqual([calls.length, chart.parts['.mussel-hover'].dots === dots], [sent, true]);
    });
});

test('a glide ends with the chart', () => {
    const opened = openWideChart({}, scrollerOf('50 10 1250 200'));
    const tools = keyTools(opened);
    try {
        tools.focus();
        tools.down('ArrowRight', { repeat: true });
        opened.chart.attached.dispose();
        assert.equal(tools.frame(100), false);
    } finally {
        tools.restore();
        opened.close();
    }
});

test('the end of the focus removes the crosshair and keeps the pin and the way back to the window shows it again', async () => {
    await keyChart({ pin: '' }, ({ focus, blur, down, lines, isPinned, host }) => {
        focus();
        down('ArrowRight');
        blur();
        assert.deepEqual(lines(), []);
        focus();
        assert.deepEqual(lines(), [630]);
        down('ArrowRight');
        blur(host);
        assert.deepEqual(lines(), []);
        focus();
        assert.deepEqual(lines(), [670]);
        down('Enter');
        blur();
        assert.deepEqual([isPinned(), lines()], [true, [670]]);
        focus();
        assert.deepEqual([isPinned(), lines()], [true, [670]]);
        down('ArrowRight');
        blur(null, host);
        assert.deepEqual(lines(), [710]);
    });
});

test('the crosshair of the pointer comes back when the focus leaves', async () => {
    await keyChart({}, ({ fire, down, blur, lines }) => {
        fire('pointermove', AT);
        down('End');
        assert.deepEqual(lines(), [1230]);
        blur();
        assert.deepEqual(lines(), [190]);
    });
});

test('a wide chart starts in the part in view and scrolls to the category that the keys reach', async () => {
    const scroller = Object.assign(scrollerOf('50 10 450 200', 400), { scrollBy({ left }) { this.moves.push(left); this.scrollLeft += left; } });
    await keyChart({}, ({ focus, down, lines }) => {
        focus();
        assert.deepEqual([lines(), scroller.moves], [[630], []]);
        down('End');
        assert.deepEqual([lines(), scroller.moves], [[1230], [400]]);
        down('Home');
        assert.deepEqual([lines(), scroller.moves], [[70], [400, -800]]);
    }, { scroller });
    await keyChart({}, ({ focus, lines }) => {
        focus();
        assert.deepEqual(lines(), [350]);
    }, { scroller: scrollerOf('50 10 450 200', 100) });
    const tall = Object.assign(scrollerOf('50 10 450 200', 0, 400), { scrollBy({ top }) { this.moves.push(top); this.scrollTop += top; } });
    await keyChart({ orientation: 'horizontal' }, ({ focus, down }) => {
        focus();
        down('End');
        assert.deepEqual(tall.moves, [610]);
    }, { scroller: tall });
});

test('the other charts of the group follow the keys', () => {
    const first = openWideChart({ group: 'g', groupMode: 'crosshair' }, scrollerOf('50 10 1250 200'));
    const second = openWideChart({ group: 'g', groupMode: 'crosshair' }, scrollerOf('50 10 1250 200'));
    const tools = keyTools({ ...first, chart: { ...first.chart, keys: second.chart.keys } });
    try {
        globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
        tools.focus();
        tools.down('ArrowRight');
        assert.deepEqual([first.seen().lines, second.seen().lines], [[670], [670]]);
        first.chart.dataset.pin = '';
        tools.down('Enter');
        const [cross] = second.chart.element.querySelectorAll('.mussel-cross');
        cross.attributes.visibility = 'hidden';
        changed(first.chart);
        assert.deepEqual([first.seen().lines, second.seen().lines], [[670], [670]]);
        tools.down('Escape');
        assert.deepEqual([first.seen().lines, second.seen().lines], [[], []]);
        tools.down('ArrowRight');
        tools.down('Enter');
        tools.blur();
        assert.deepEqual([first.seen().lines, second.seen().lines], [[710], []]);
        tools.focus();
        tools.down('ArrowRight');
        assert.deepEqual([first.seen().lines, second.seen().lines], [[750], [750]]);
        tools.blur();
        assert.deepEqual([first.seen().lines, second.seen().lines], [[], []]);
        withSeries(first.chart, own => pointsOf(own, '#111', [[14, 100]]));
        tools.focus();
        assert.deepEqual([first.seen().lines, second.seen().lines], [[630, 100], []]);
    } finally {
        tools.restore();
        second.close();
        first.close();
    }
});

test('the keys ask at once when they come back though the answer before has not arrived', async () => {
    await keyChart({}, async ({ chart, focus, blur, calls, seen }) => {
        focus();
        blur();
        focus();
        assert.equal(calls.length, 2);
        chart.answers[1].resolve(tipOf('new'));
        chart.answers[0].resolve(tipOf('old'));
        await turn();
        assert.equal(seen().title, 'new');
    });
});

test('escape on a pinned chart leaves the crosshair of the pointer on another one', () => {
    const first = openWideChart({ group: 'g', groupMode: 'crosshair', pin: '' }, scrollerOf('50 10 1250 200'));
    const second = openWideChart({ group: 'g', groupMode: 'crosshair' }, scrollerOf('50 10 1250 200'));
    const tools = keyTools({ ...first, chart: { ...first.chart, keys: second.chart.keys } });
    try {
        globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
        press(first.fire, AT);
        first.fire('pointerleave');
        second.fire('pointermove', NEXT);
        tools.down('Escape');
        assert.deepEqual([first.seen().lines, second.seen().lines], [[], [230]]);
    } finally {
        tools.restore();
        second.close();
        first.close();
    }
});

function keyItems(dataset, lists, run) {
    const all = Object.values(lists).flat();
    const opened = openPointerChart({ trackball: 'hover', hover: 'item', tooltip: 'true', keys: '', pin: '', select: '', ...dataset }, ({ element, parts, lists: own }) => {
        element.contains = target => all.includes(target);
        element.getBoundingClientRect = () => ({ left: 0, top: 0, width: 400, height: 200 });
        parts['.mussel-hover'] = { dots: [], replaceChildren() { this.dots = []; }, appendChild(child) { this.dots.push(child); } };
        parts['.mussel-tooltip'] = { hidden: true, style: {}, scrollTop: 0, offsetWidth: 50, offsetHeight: 20, texts: [], classList: { add() { }, remove() { } }, replaceChildren() { this.texts = []; }, appendChild(child) { this.texts.push(child.textContent); } };
        parts.svg.getScreenCTM = () => ({ a: 1, b: 0, c: 0, d: 1, e: 0, f: 0, inverse() { return this; } });
        parts.svg.contains = target => all.includes(target);
        own['[data-tip]'] = () => all.filter(item => item.dataset.tip !== undefined);
        for (const [selector, items] of Object.entries(lists)) {
            own[selector] = () => items.filter(item => all.includes(item));
        }
    });
    globalThis.document.createElement = () => ({ style: {}, appendChild() { }, append() { } });
    const tools = keyTools(opened);
    const lit = () => all.flatMap((item, index) => (item.marks.has('data-current') ? [index] : []));
    const update = () => opened.chart.observers[0]([{ target: { closest: () => null } }]);
    try {
        run({ ...tools, all, lit, update, title: () => (opened.chart.parts['.mussel-tooltip'].hidden ? null : opened.chart.parts['.mussel-tooltip'].texts[0]), rings: () => opened.chart.parts['.mussel-hover'].dots.filter(dot => dot.attributes.class === 'mussel-mark-frame').map(dot => [dot.attributes.cx, dot.attributes.cy]) });
    } finally {
        tools.restore();
        opened.close();
    }
}

const itemAt = (left, top, width, height, dataset, localName = 'path') => ({
    dataset,
    localName,
    marks: new Set(),
    closest() { return this; },
    contains(target) { return target === this; },
    getAttribute: name => String({ x: left, y: top, width, height }[name]),
    setAttribute(name) { this.marks.add(name); },
    removeAttribute(name) { this.marks.delete(name); },
    getBoundingClientRect: () => ({ left, top, width, height })
});

const tipText = (title, rest = {}) => JSON.stringify({ t: title, r: [], ...rest });

function keyGroup(run, dataset = {}) {
    const open = () => openWideChart({ group: 'g', groupMode: 'crosshair', pin: '', ...dataset }, scrollerOf('50 10 1250 200'));
    const first = open();
    const second = open();
    const tools = keyTools({ ...first, chart: { ...first.chart, keys: second.chart.keys } });
    try {
        globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
        run({ first, second, tools, lines: () => [first.seen().lines, second.seen().lines] });
    } finally {
        tools.restore();
        second.close();
        first.close();
    }
}

test('the charts of a group stay with the last one that was moved by the keys or the pointer', () => {
    keyGroup(({ first, second, tools, lines }) => {
        const update = () => [first, second].map(({ chart }) => {
            changed(chart);
            return lines();
        });
        second.fire('pointermove', { ...AT, type: 'pointermove' });
        tools.focus();
        tools.down('ArrowRight');
        assert.deepEqual([lines(), ...update()], [[[670], [670]], [[670], [670]], [[670], [670]]]);
        second.fire('pointermove', { ...AT, type: 'pointermove' });
        assert.deepEqual(lines(), [[670], [670]]);
        second.fire('pointermove', { ...NEXT, type: 'pointermove' });
        assert.deepEqual([lines(), ...update()], [[[230], [230]], [[230], [230]], [[230], [230]]]);
        tools.down('ArrowRight');
        second.fire('pointerleave');
        assert.deepEqual(lines(), [[630], [630]]);
        second.fire('pointermove', { ...AT, type: 'pointermove' });
        second.fire('pointerleave');
        assert.deepEqual([lines(), ...update()], [[[], []], [[], []], [[], []]]);
    });
});

test('a chart of another group and one without a group keep the crosshair of the pointer', () => {
    for (const groups of [['g', 'h'], ['g', undefined], [undefined, undefined]]) {
        keyGroup(({ first, second, tools, lines }) => {
            [first.chart.dataset.group, second.chart.dataset.group] = groups;
            globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
            tools.focus();
            second.fire('pointermove', { ...AT, type: 'pointermove' });
            assert.deepEqual(lines(), [[630], [190]]);
            changed(second.chart);
            assert.deepEqual(lines(), [[630], [190]]);
            second.fire('pointerleave');
            assert.deepEqual(lines(), [[630], []]);
        });
    }
});

test('a pinned chart under the pointer leaves its group to the keys of another one', () => {
    keyGroup(({ first, second, tools, lines }) => {
        second.fire('pointermove', AT);
        press(second.fire, AT);
        tools.focus();
        assert.deepEqual(lines(), [[630], [190]]);
        changed(second.chart);
        assert.deepEqual(lines(), [[630], [190]]);
    });
});

test('a move of the pointer after the keys pinned a chart keeps its group at the pin', () => {
    keyGroup(({ first, tools, lines }) => {
        first.fire('pointermove', AT);
        tools.down('ArrowRight');
        tools.down('Enter');
        first.fire('pointermove', { ...NEXT, type: 'pointermove' });
        assert.deepEqual(lines(), [[230], [230]]);
    });
});

test('a chart pinned by enter at the pointer leaves its group to the pointer in another one', () => {
    keyGroup(({ first, second, tools, lines }) => {
        first.fire('pointermove', AT);
        tools.down('Enter');
        first.fire('pointerleave');
        second.fire('pointermove', NEXT);
        changed(first.chart);
        assert.deepEqual(lines(), [[190], [230]]);
    });
});

test('the end of the focus leaves the crosshair of the pointer as it is', async () => {
    await keyChart({}, ({ fire, focus, blur, lines }) => {
        let looked = 0;
        globalThis.document.elementFromPoint = () => {
            looked++;
            return 'plot';
        };
        fire('pointermove', AT);
        focus(false);
        blur();
        assert.deepEqual([lines(), looked], [[190], 0]);
    });
});

test('space and an arrow that are held when the focus leaves a chart without a place of the keys end', async () => {
    await keyChart({ range: '', pin: '' }, ({ chart, fire, focus, down, up, blur, isPinned, host }) => {
        chart.layer.dataset.plot = '50 10 1250 200';
        focus(false);
        press(fire, AT);
        down(' ');
        blur(host);
        focus(false);
        assert.deepEqual([up(' '), down('ArrowRight'), chart.layer.firstElementChild, isPinned()], [false, true, null, false]);
    });
    await keyChart({}, ({ fire, down, blur, frame }) => {
        fire('pointermove', AT);
        down('ArrowRight', { repeat: true });
        blur();
        assert.equal(frame(0), false);
    });
});

test('the pinned item stays in the tooltip when the focus leaves while the pointer is on another one', () => {
    const slices = ['One', 'Two', 'Three'].map((title, index) => itemAt(index * 100, 0, 100, 100, { tip: tipText(title), at: `${(index * 100) + 50} 40` }));
    keyItems({}, { '[data-at]': slices }, ({ fire, focus, down, blur, title }) => {
        globalThis.document.elementFromPoint = () => slices[1];
        focus(false);
        fire('pointermove', { clientX: 150, clientY: 40, target: slices[1] });
        down('ArrowRight');
        down('Enter');
        blur();
        assert.equal(title(), 'Three');
    });
});

test('points at the same place are passed in both directions and points close together are taken one by one', async () => {
    await keyChart({ xKind: 'number' }, ({ chart, focus, down, seen }) => {
        withSeries(chart, own => pointsOf(own, '#111', [[2, 50], [2, 50], [2.01, 50], [5, 80], [5, 80], [20, 60]]));
        focus();
        const walk = keys => keys.map(key => {
            down(key);
            return seen().lines[0];
        });
        assert.deepEqual(walk(['Home', 'ArrowRight', 'ArrowRight', 'ArrowRight']), [150, 150, 270, 870]);
        assert.deepEqual(walk(['ArrowLeft', 'ArrowLeft', 'ArrowLeft']), [270, 150, 150]);
    }, { points: [] });
});

test('the keys stay on their series where another one has a point at the same place', async () => {
    await keyChart({ xKind: 'number' }, ({ chart, focus, down, seen }) => {
        withSeries(chart, own => pointsOf(own, '#111', [[14, 100], [16, 100]]), own => pointsOf(own, '#222', [[14, 50], [15, 50]]));
        focus();
        down('ArrowDown');
        assert.deepEqual(seen().lines, [630, 150]);
        down('ArrowRight');
        assert.deepEqual(seen().lines, [670, 150]);
    }, { points: [] });
});

test('the keys go to the nearest series when the points of theirs leave the view', async () => {
    await keyChart({ xKind: 'number' }, ({ chart, focus, down, update, seen }) => {
        const far = own => pointsOf(own, '#333', [[25, 40]]);
        const near = own => pointsOf(own, '#222', [[13, 30], [19, 60]]);
        withSeries(chart, own => pointsOf(own, '#111', [[14, 100], [15, 100]]), far, near);
        focus();
        assert.deepEqual(seen().lines, [630, 100]);
        withSeries(chart, own => pointsOf(own, '#111', [[90, 100]]), far, near);
        update();
        assert.deepEqual(seen().lines, [590, 170]);
        assert.deepEqual([down('ArrowRight'), seen().lines], [true, [830, 140]]);
        assert.deepEqual([down('ArrowUp'), seen().lines], [true, [1070, 160]]);
        down('Escape');
        withSeries(chart, own => pointsOf(own, '#111', [[2, 100], [14, 100]]), own => pointsOf(own, '#333', [[90, 40]]));
        assert.deepEqual([down('ArrowRight'), seen().lines], [true, [630, 100]]);
    }, { points: [] });
});

test('home and end go to the ends at once and space takes the middle first like enter', async () => {
    for (const [key, place] of [['Home', 70], ['End', 1230]]) {
        await keyChart({}, ({ focus, down, lines }) => {
            focus(false);
            down(key);
            assert.deepEqual(lines(), [place]);
        });
    }

    await keyChart({ range: '', pin: '' }, ({ chart, focus, down, up, lines, isPinned }) => {
        chart.layer.dataset.plot = '50 10 1250 200';
        focus(false);
        down(' ');
        up(' ');
        assert.deepEqual([lines(), isPinned()], [[630], false]);
        down(' ');
        up(' ');
        assert.equal(isPinned(), true);
    });
});

test('the keys end when the chart turns them off or its drawing is replaced', async () => {
    const ends = [host => { host.isConnected = false; }, host => { delete host.dataset.keys; }];
    for (const end of ends) {
        await keyChart({}, ({ focus, down, frame, update, lines, host }) => {
            focus();
            down('ArrowRight', { repeat: true });
            end(host);
            update();
            assert.deepEqual([lines(), frame(0)], [[], false]);
        });
        await keyChart({}, ({ fire, focus, down, update, lines, host }) => {
            fire('pointermove', AT);
            focus();
            down('End');
            end(host);
            update();
            assert.deepEqual(lines(), [190]);
        });
    }
});

test('the end of the focus in the tooltip of the drawing removes the crosshair', async () => {
    await keyChart({}, ({ chart, focus, down, lines, host, fire }) => {
        const tip = { closest: selector => (selector === '.mussel-tooltip' ? tip : host) };
        host.contains = target => target === host || target === tip;
        focus();
        down('ArrowRight');
        fire('focusout', { target: host, relatedTarget: tip });
        focus();
        assert.deepEqual(lines(), [670]);
        globalThis.document.activeElement = null;
        fire('focusout', { target: tip, relatedTarget: null });
        assert.deepEqual([lines(), chart.watched[0]], [[], null]);
    });
});

test('the slices are taken in their order from the first one and stop at the last one', () => {
    const slices = ['One', 'Two', 'Three'].map((title, index) => itemAt(index * 100, 0, 100, 100, { tip: tipText(title), at: `${(index * 100) + 50} 40` }));
    keyItems({}, { '[data-at]': slices }, ({ focus, down, title, lit, calls, update }) => {
        focus();
        assert.deepEqual([title(), lit()], ['One', [0]]);
        const seen = ['ArrowLeft', 'ArrowRight', 'ArrowRight', 'ArrowRight', 'Home', 'End'].map(key => [down(key), title(), lit()]);
        assert.deepEqual(seen, [['One', [0]], ['Two', [1]], ['Three', [2]], ['Three', [2]], ['One', [0]], ['Three', [2]]].map(x => [true, ...x]));
        assert.deepEqual([down('ArrowUp'), down('ArrowDown'), title()], [false, false, 'Three']);
        down('ArrowLeft');
        down('Enter');
        assert.deepEqual(calls.at(-1), ['OnTapAsync', 150, 40, 1]);
        down('Escape');
        assert.deepEqual([title(), lit()], [null, []]);
        down('ArrowRight');
        assert.equal(title(), 'Three');
        slices[2].dataset.tip = tipText('Other');
        update();
        assert.equal(title(), 'Other');
    });
});

test('the slices without a tooltip are moved over too', () => {
    const slices = [0, 1].map(index => itemAt(index * 100, 0, 100, 100, { at: `${(index * 100) + 50} 40` }));
    keyItems({ tooltip: 'false', pin: undefined }, { '[data-at]': slices }, ({ all, focus, down, lit, update, calls }) => {
        focus();
        down('ArrowRight');
        assert.deepEqual(lit(), [1]);
        down('Enter');
        assert.deepEqual([lit(), calls], [[1], [['OnTapAsync', 150, 40, 1]]]);
        all.pop();
        update();
        assert.deepEqual(lit(), [0]);
    });
});

test('the cells are taken along their row and across the rows from the middle', () => {
    const cells = [0, 1, 2].flatMap(row => [0, 1, 2].map(column => itemAt(column * 100, row * 50, 100, 50, { tip: tipText(`${row}${column}`) }, 'rect')));
    keyItems({}, { '.mussel-heat-cells > rect, .mussel-timeline-bands > rect': cells }, ({ focus, down, title, calls }) => {
        focus();
        assert.equal(title(), '11');
        const seen = ['ArrowRight', 'ArrowRight', 'ArrowUp', 'ArrowUp', 'Home', 'ArrowDown', 'ArrowDown', 'ArrowDown', 'End'].map(key => [down(key), title()]);
        assert.deepEqual(seen, ['12', '12', '02', '02', '00', '10', '20', '20', '22'].map(x => [true, x]));
        down('Enter');
        assert.deepEqual(calls.at(-1), ['OnTapAsync', 250, 125, 8]);
    });
});

test('the bands of another row are chosen by the time that was reached along the row', () => {
    const band = (left, right, top, title) => itemAt(left, top, right - left, 20, { tip: tipText(title) }, 'rect');
    const bands = [band(100, 400, 0, 'a2'), band(0, 100, 0, 'a1'), band(0, 390, 30, 'b1'), band(390, 400, 30, 'b2'), band(0, 200, 60, 'c1'), band(200, 400, 60, 'c2')];
    keyItems({ range: '' }, { '.mussel-heat-cells > rect, .mussel-timeline-bands > rect': bands }, ({ chart, focus, down, up, title, calls }) => {
        chart.layer.dataset.plot = '0 0 400 80';
        focus();
        assert.equal(title(), 'b1');
        down('ArrowUp');
        assert.equal(title(), 'a2');
        down('ArrowLeft');
        const seen = ['ArrowDown', 'ArrowDown', 'ArrowUp', 'ArrowUp'].map(key => [down(key), title()]);
        assert.deepEqual(seen, ['b1', 'c1', 'b1', 'a1'].map(x => [true, x]));
        down(' ');
        down('ArrowRight');
        assert.deepEqual([chart.layer.firstElementChild.attributes.x, chart.layer.firstElementChild.attributes.width].map(Number), [0.5, 399]);
        up(' ');
        assert.deepEqual(calls.at(-1), ['OnRangeAsync', 0, 400]);
        down(' ');
        down('ArrowRight');
        up(' ');
        assert.deepEqual(calls.at(-1), ['OnTapAsync', 250, 10, 0]);
    });
});

test('a band above a narrow one is chosen where it covers the same time', () => {
    const band = (left, right, top, title) => itemAt(left, top, right - left, 20, { tip: tipText(title) }, 'rect');
    const bands = [band(0, 360, 0, 'a1'), band(360, 400, 0, 'a2'), band(0, 390, 30, 'b1'), band(390, 400, 30, 'b2')];
    keyItems({}, { '.mussel-heat-cells > rect, .mussel-timeline-bands > rect': bands }, ({ focus, down, title }) => {
        focus();
        down('End');
        down('ArrowDown');
        assert.equal(title(), 'b1');
        down('ArrowUp');
        assert.equal(title(), 'a2');
    });
});

test('a held arrow moves over the items one by one', () => {
    const slices = ['One', 'Two', 'Three'].map((title, index) => itemAt(index * 100, 0, 100, 100, { tip: tipText(title), at: `${(index * 100) + 50} 40` }));
    keyItems({}, { '[data-at]': slices }, ({ focus, down, title }) => {
        focus();
        assert.deepEqual([down('ArrowRight', { repeat: true }), title(), down('ArrowRight', { repeat: true }), title()], [true, 'Two', true, 'Three']);
    });
});

test('the tooltip of the keys goes when the pointer moves beside the items or the focus leaves', () => {
    const slices = ['One', 'Two'].map((title, index) => itemAt(index * 100, 0, 100, 100, { tip: tipText(title), at: `${(index * 100) + 50} 40` }));
    keyItems({}, { '[data-at]': slices }, ({ fire, chart, focus, blur, down, title, lit }) => {
        const empty = { closest: () => null };
        chart.element.contains = () => true;
        globalThis.document.elementFromPoint = () => empty;
        focus();
        fire('pointermove', { clientX: 300, clientY: 50, target: empty });
        assert.deepEqual([title(), lit()], [null, []]);
        down('ArrowRight');
        assert.equal(title(), 'One');
        blur();
        assert.deepEqual([title(), lit()], [null, []]);
    });
});

test('a cell that is gone leaves the keys on the nearest one', () => {
    const cells = [0, 1, 2].map(column => itemAt(column * 100, 0, 100, 50, { tip: tipText(String(column)) }, 'rect'));
    keyItems({}, { '.mussel-heat-cells > rect, .mussel-timeline-bands > rect': cells }, ({ all, focus, down, title, update }) => {
        focus();
        down('ArrowRight');
        assert.equal(title(), '2');
        all.pop();
        update();
        assert.equal(title(), '1');
        all.splice(0);
        update();
        assert.equal(title(), null);
    });
});

test('the axes of a radar are taken in their order and the up and down arrows choose the row', () => {
    const marks = [[10, 20, '#111'], [30, 40, '#111']];
    const axes = ['A', 'B'].map((title, index) => itemAt(index * 100, 0, 100, 100, { tip: tipText(title, { l: [0, 0, 100, 5], m: marks.map(([x, y, color]) => [x + (index * 100), y, color]) }) }));
    keyItems({ keys: 'series' }, { '.mussel-radar-areas > path': axes }, ({ focus, down, title, rings, calls }) => {
        focus();
        assert.deepEqual([title(), rings()], ['A', [[10, 20]]]);
        const seen = ['ArrowDown', 'ArrowDown', 'ArrowRight', 'ArrowUp', 'ArrowUp'].map(key => [down(key), title(), rings()[0]]);
        assert.deepEqual(seen, [['A', [30, 40]], ['A', [30, 40]], ['B', [130, 40]], ['B', [110, 20]], ['B', [110, 20]]].map(x => [true, ...x]));
        down('ArrowDown');
        down('Enter');
        assert.deepEqual(calls.at(-1), ['OnTapAsync', 100, 5, 1]);
    });
});

function keyListOf(kind, counts, run, { sortable = true, toggle = true } = {}) {
    const listeners = {};
    const sent = [];
    const make = (localName, name) => ({
        localName,
        dataset: {},
        moved: 0,
        contains(target) { return target === this; },
        closest(selector) { return selector === '[data-key-list]' ? list : null; },
        setAttribute() { this.dataset.current = ''; },
        removeAttribute() { delete this.dataset.current; },
        scrollIntoView() { this.moved++; },
        dispatchEvent(e) { sent.push([name, e.clientX, e.bubbles]); }
    });
    const heads = [...Array(counts.heads ?? 0).keys()].map(index => make('th', `head${index}`));
    const rows = [...Array(counts.rows).keys()].map(index => make(kind === 'table' ? 'tr' : 'span', `row${index}`));
    const list = {
        dataset: { keyList: kind },
        matches: () => sortable,
        closest(selector) { return selector === '[data-key-list]' ? this : toggle ? this : null; },
        querySelectorAll: selector => (selector === 'th' ? heads : rows)
    };
    const items = kind === 'table' ? [...(sortable ? heads : []), ...(toggle ? rows : [])] : rows;
    const saved = globalThis.MouseEvent;
    globalThis.MouseEvent = class { constructor(type, options) { Object.assign(this, { type }, options); } };
    const element = { addEventListener: (name, handler) => { listeners[name] = handler; }, removeEventListener: name => { delete listeners[name]; } };
    const release = attachKeys(element);
    const down = (key, e) => {
        const event = { key, target: list, repeat: false, prevented: false, preventDefault() { this.prevented = true; }, ...e };
        listeners.keydown(event);
        return event.prevented;
    };
    try {
        run({ listeners, list, items, sent, down, release, current: () => items.flatMap((item, index) => (item.dataset.current === undefined ? [] : [index])) });
    } finally {
        globalThis.MouseEvent = saved;
    }
}

test('the focus of a legend marks its first item and the arrows, home and end move the mark', () => {
    keyListOf('list', { rows: 4 }, ({ listeners, list, items, down, current, release }) => {
        assert.deepEqual(current(), []);
        listeners.focusin({ target: list });
        assert.deepEqual(current(), [0]);
        const seen = ['ArrowRight', 'ArrowDown', 'ArrowLeft', 'ArrowUp', 'ArrowUp', 'End', 'ArrowDown', 'Home'].map(key => [down(key), current()]);
        assert.deepEqual(seen, [1, 2, 1, 0, 0, 3, 3, 0].map(x => [true, [x]]));
        assert.deepEqual([items[1].moved, down('Tab'), down('ArrowRight', { ctrlKey: true }), down('ArrowRight', { target: { closest: () => null } }), current()], [2, false, false, false, [0]]);
        listeners.click({ target: items[2] });
        listeners.focusin({ target: list });
        assert.deepEqual(current(), [2]);
        release();
        assert.deepEqual(Object.keys(listeners), []);
    });
});

test('enter and space on an item are a click at the last press', () => {
    keyListOf('list', { rows: 2 }, ({ listeners, list, sent, down }) => {
        listeners.pointerdown({ clientX: 7, clientY: 8 });
        listeners.focusin({ target: list });
        down('ArrowRight');
        assert.deepEqual([down('Enter'), down(' '), down('Enter', { repeat: true })], [true, true, true]);
        assert.deepEqual(sent, [['row1', 7, true], ['row1', 7, true]]);
    });
});

test('the heads and the rows of a legend table are moved over apart', () => {
    const walk = (keys, options) => {
        let seen = null;
        keyListOf('table', { heads: 3, rows: 2 }, ({ listeners, list, down, current }) => {
            listeners.focusin({ target: list });
            seen = keys.map(key => [down(key), current()[0]]);
        }, options);
        return seen;
    };

    assert.deepEqual(walk(['ArrowUp', 'ArrowRight', 'End', 'ArrowRight', 'ArrowDown', 'ArrowRight', 'ArrowDown', 'ArrowDown', 'Home', 'ArrowUp']), [[false, 0], [true, 1], [true, 2], [true, 2], [true, 3], [false, 3], [true, 4], [true, 4], [true, 3], [true, 0]]);
    assert.deepEqual(walk(['ArrowRight', 'ArrowDown'], { toggle: false }), [[true, 1], [false, 1]]);
    assert.deepEqual(walk(['ArrowRight', 'ArrowDown', 'ArrowUp', 'ArrowUp'], { sortable: false }), [[false, 0], [true, 1], [true, 0], [true, 0]]);
});

test('the gauges are moved over in the direction they are laid out', () => {
    const walk = kind => {
        let seen = null;
        keyListOf(kind, { rows: 3 }, ({ listeners, list, down, current }) => {
            listeners.focusin({ target: list });
            seen = ['ArrowUp', 'ArrowRight', 'ArrowDown', 'End', 'ArrowLeft', 'ArrowUp'].map(key => [down(key), current()[0]]);
        });
        return seen;
    };

    assert.deepEqual(walk('rows'), [[true, 0], [false, 0], [true, 1], [true, 2], [false, 2], [true, 1]]);
    assert.deepEqual(walk('columns'), [[false, 0], [true, 1], [false, 1], [true, 2], [true, 1], [false, 1]]);
});
