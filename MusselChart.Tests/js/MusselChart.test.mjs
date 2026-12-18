import { test } from 'node:test';
import assert from 'node:assert/strict';
import { attach, barEntry, clipBounds, compact, fillTooltip, formatPosition, formatTime, fromPosition, horizontalTooltipLeft, hoverEntries, isSafeColor, nearestMarker, offsetAt, pathPoints, plotMatrix, readSeries, toPosition } from '../../MusselChart/wwwroot/MusselChart.js';

const parentNode = { dataset: { offset: '0.5' } };
const rect = (attributes, dataset) => ({ getAttribute: (name) => attributes[name], dataset, parentNode });

test('compact notation moves to the next unit after rounding', () => {
    const cases = [
        [0, '0'],
        [0.004, '0.004'],
        [1234.567, '1,234.57'],
        [2.675, '2.68'],
        [1.005, '1.01'],
        [-2.675, '-2.68'],
        [12350, '12.4K'],
        [-12350, '-12.4K'],
        [9999.999, '10,000'],
        [12345, '12.3K'],
        [99995, '100K'],
        [999499, '999K'],
        [999999, '1M'],
        [-999999, '-1M'],
        [1234567, '1.23M'],
        [999999999, '1B'],
        [1e15, '1,000T'],
        [1e33, '1,000,000,000,000,000,000,000T'],
        [1e34, '10,000,000,000,000,000,000,000T'],
    ];
    for (const [value, expected] of cases) {
        assert.equal(compact(value, 'en-US'), expected, String(value));
    }
});

test('compact notation keeps three significant digits below one and an exponent below a millionth', () => {
    const cases = [
        [0.003, '0.003'],
        [0.0123, '0.0123'],
        [0.456, '0.456'],
        [0.12345, '0.123'],
        [-0.0123, '-0.0123'],
        [0.0004565, '0.000457'],
        [0.9996, '1'],
        [0.000001, '0.000001'],
        [0.0000012345, '0.00000123'],
        [1.23e-7, '1.23e-7'],
        [-1.235e-7, '-1.24e-7'],
        [1e-7, '1e-7'],
        [9.996e-7, '1e-6'],
        [5e-324, '5e-324'],
    ];
    for (const [value, expected] of cases) {
        assert.equal(compact(value, 'en-US'), expected, String(value));
    }

    assert.equal(compact(0.0123, 'de-DE'), '0,0123');
    assert.equal(compact(1.23e-7, 'de-DE'), '1,23e-7');
});

test('compact notation groups the thousands of four digits in every culture', () => {
    assert.equal(compact(1234.5, 'es-ES'), '1.234,5');
    assert.equal(compact(-1234.5, 'es-ES'), '-1.234,5');
    assert.equal(compact(1e15, 'es-ES'), '1.000T');
});

test('hover dots leave out the points outside the clip and keep their rows', () => {
    const matrix = { a: 10, b: 0, c: 0, d: -1, e: 50, f: 200 };
    const bounds = { left: 40, top: 8, right: 600, bottom: 212 };
    const series = [
        { title: 'in', color: '#111', format: '', kind: 'Line', values: new Map([[1, { y: 100, value: 100 }]]) },
        { title: 'out', color: '#222', format: '', kind: 'Line', values: new Map([[1, { y: 250, value: 250 }]]) },
    ];

    const { dots, rows } = hoverEntries(series, 1, matrix, bounds, 'en-US');

    assert.deepEqual(dots, [[60, 100, '#111']]);
    assert.deepEqual(rows, [['#111', 'in', '100'], ['#222', 'out', '250']]);
});

test('the nearest marker is chosen among the markers inside the clip', () => {
    const marker = (x, y) => ({ dataset: { x: String(x), y: String(y) } });
    const inside = marker(2, 50);
    const outside = marker(1, 150);
    const matrix = { a: 10, b: 0, c: 0, d: -1, e: 0, f: 100 };
    const bounds = { left: 0, top: 0, right: 100, bottom: 100 };

    assert.equal(nearestMarker([{ group: { querySelectorAll: () => [outside, inside] } }], matrix, matrix, bounds, 10, -50).marker, inside);
    assert.equal(nearestMarker([{ group: { querySelectorAll: () => [outside] } }], matrix, matrix, bounds, 10, -50), null);
});

test('a marker drawn past an end of the plot is neither found nor read', () => {
    const inside = { dataset: { x: '2', y: '50' } };
    const past = { dataset: { x: '1', y: '50', outside: 'true' } };
    const matrix = { a: 10, b: 0, c: 0, d: -1, e: 0, f: 100 };
    const bounds = { left: 0, top: 0, right: 100, bottom: 100 };
    const group = {
        dataset: { title: 'p', color: '#fff', format: '', kind: 'Bubble' },
        querySelectorAll: (selector) => (selector === '.mussel-markers > *' ? [past, inside] : []),
    };
    const chart = { querySelectorAll: () => [group], querySelector: () => ({ dataset: { valueBase: '0' } }) };

    assert.equal(nearestMarker([{ group }], matrix, matrix, bounds, 10, -50).marker, inside);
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

test('times are written as Unix seconds plus the time zone offset', () => {
    assert.equal(formatTime(1803859200, 0, 'M/d'), '3/1');
    assert.equal(formatTime(1803859200, 540, 'yyyy-M-d HH:mm'), '2027-3-1 09:00');
});

test('a time before an offset change uses the earlier offset', () => {
    assert.equal(offsetAt('60', '1792890000,120', 1792889999), 120);
    assert.equal(offsetAt('60', '1792890000,120', 1792890000), 60);
    assert.equal(offsetAt('540', undefined, 1792889999), 540);
});

test('a time between two offset changes uses the offset of its period', () => {
    const changes = '1772953200,-300 1793512800,-240';
    assert.equal(offsetAt('-300', changes, 1772953199), -300);
    assert.equal(offsetAt('-300', changes, 1772953200), -240);
    assert.equal(offsetAt('-300', changes, 1793512799), -240);
    assert.equal(offsetAt('-300', changes, 1793512800), -300);
});

test('the root loses its mark when the script is disposed', () => {
    const saved = [globalThis.ResizeObserver, globalThis.MutationObserver, globalThis.cancelAnimationFrame];
    globalThis.ResizeObserver = class { observe() { } disconnect() { } };
    globalThis.MutationObserver = class { observe() { } disconnect() { } };
    globalThis.cancelAnimationFrame = () => { };
    try {
        const element = { dataset: {}, addEventListener() { }, removeEventListener() { }, querySelectorAll: () => [], querySelector: () => null };

        const attached = attach(element, null);
        const marked = Object.hasOwn(element.dataset, 'attached');
        attached.dispose();

        assert.deepEqual([marked, Object.hasOwn(element.dataset, 'attached')], [true, false]);
    } finally {
        [globalThis.ResizeObserver, globalThis.MutationObserver, globalThis.cancelAnimationFrame] = saved;
    }
});

test('a range bar takes its low end from the rect and puts the dot on the high end', () => {
    assert.deepEqual(barEntry(rect({ x: '1', y: '12345.67', height: '4.45' }, { v: '12350.12' }), true, 0, 1), { y: 12350.12, value: 12350.12, low: 12345.67, high: 12350.12, center: 1.5 });
    assert.deepEqual(barEntry(rect({ x: '1', y: '0', height: '7' }, { v: '-5' }), true, -12, 1), { y: 7, value: -5, low: -12, high: -5, center: 1.5 });
});

test('a range bar shows its ends with the value base, and every bar keeps its dot in the plot', () => {
    assert.deepEqual(barEntry(rect({ x: '2', y: '-3', height: '3' }, { v: '-3' }), false, 0, 1), { y: -3, value: -3, center: 2.5 });
    assert.deepEqual(barEntry(rect({ x: '1', y: '0', height: '75' }, { v: '1234567955' }), true, 1234567880, 1), { y: 75, value: 1234567955, low: 1234567880, high: 1234567955, center: 1.5 });
    assert.deepEqual(barEntry(rect({ x: '1', y: '-210', height: '275' }, { v: '1234567955' }), false, 1234567890, 1), { y: 65, value: 1234567955, center: 1.5 });
});

test('a bar cut at the end of the value axis puts the dot on its value', () => {
    assert.deepEqual(barEntry(rect({ x: '1', y: '0', height: '600' }, { v: '700', y: '700' }), false, 0, 1), { y: 700, value: 700, center: 1.5 });
    assert.deepEqual(barEntry(rect({ x: '1', y: '-600', height: '580' }, { v: '-700', y: '-700' }), false, 0, 1), { y: -700, value: -700, center: 1.5 });
});

test('a log axis passes the original values of range bars and markers', () => {
    assert.deepEqual(barEntry(rect({ x: '1', y: '-400', height: '402' }, { v: '100', y: '2', low: '0' }), true, 0, 1), { y: 2, value: 100, low: 0, high: 100, center: 1.5 });
    const element = (dataset) => ({ getAttribute: () => null, dataset });
    const markers = [element({ x: '1', y: '2', v: '100' }), element({ x: '2', y: '-0.301029996', v: '0.5' })];
    const group = {
        dataset: { title: 's', color: '#fff', format: '', kind: 'Scatter' },
        querySelectorAll: (selector) => (selector === '.mussel-markers > *' ? markers : []),
    };
    const chart = { querySelectorAll: () => [group], querySelector: () => ({ dataset: { valueBase: '0' } }) };

    const [series] = readSeries(chart);

    assert.deepEqual([...series.values], [[1, { y: 2, value: 100, size: undefined }], [2, { y: -0.301029996, value: 0.5, size: undefined }]]);
});

test('a range bar undoes the value scale of its axis', () => {
    assert.deepEqual(barEntry(rect({ x: '1', y: '-50', height: '250' }, { v: '3' }), true, 1, 100), { y: 200, value: 3, low: 0.5, high: 3, center: 1.5 });
});

test('series values undo the value scale of their axis', () => {
    const element = (attributes, dataset = {}) => ({ getAttribute: (name) => attributes[name] ?? null, dataset });
    const lines = [element({ d: 'M0,0 1,250' })];
    const markers = [element({}, { x: '3', y: '50' })];
    const group = (axis) => ({
        dataset: { title: 't', color: '#fff', format: '', kind: 'Line', axis },
        closest: () => null,
        querySelectorAll: (selector) => (selector === '.mussel-stroke path' ? lines : (selector === '.mussel-markers > *' ? markers : [])),
    });
    const chart = {
        querySelectorAll: () => [group(undefined), group('secondary')],
        querySelector: () => ({ dataset: { valueBase: '1', valueScale: '100', secondaryValueBase: '2', secondaryValueScale: '10' } }),
    };

    const [primary, secondary] = readSeries(chart);

    assert.deepEqual([...primary.values], [[0, { y: 0, value: 1 }], [1, { y: 250, value: 3.5 }], [3, { y: 50, value: 1.5, size: undefined }]]);
    assert.deepEqual([...secondary.values], [[0, { y: 0, value: 2 }], [1, { y: 250, value: 27 }], [3, { y: 50, value: 7, size: undefined }]]);
});

test('a numeric position adds the base of its chart', () => {
    const chart = (base) => ({ dataset: { xKind: 'number' }, querySelector: () => ({ dataset: { base } }) });
    const position = toPosition(chart('1000000'), 2);
    assert.deepEqual(position, { kind: 'number', value: 1000002 });
    assert.equal(fromPosition(chart('999990'), position), 12);
});

test('series values add the value base unless the line keeps its own values', () => {
    const element = (attributes, dataset = {}) => ({ getAttribute: (name) => attributes[name] ?? null, dataset });
    const lines = [element({ d: 'M0,0 1,65' }), element({ d: 'M2,3' }, { values: '7' })];
    const markers = [element({}, { x: '3', y: '10', size: '2' })];
    const group = {
        dataset: { title: 'a', color: '#fff', format: '', kind: 'Line' },
        querySelectorAll: (selector) => (selector === '.mussel-stroke path' ? lines : (selector === '.mussel-markers > *' ? markers : [])),
    };
    const chart = { querySelectorAll: () => [group], querySelector: () => ({ dataset: { valueBase: '1234567890' } }) };

    const [series] = readSeries(chart);

    assert.deepEqual([...series.values], [[0, { y: 0, value: 1234567890 }], [1, { y: 65, value: 1234567955 }], [2, { y: 3, value: 7 }], [3, { y: 10, value: 1234567900, size: '2' }]]);
});

test('a step line reads its points and leaves out the corners between them', () => {
    const read = (step, points) => {
        const line = { getAttribute: (name) => (name === 'd' ? points : null), dataset: {} };
        const group = {
            dataset: { title: 's', color: '#fff', format: '', kind: 'Line', step },
            querySelectorAll: (selector) => (selector === '.mussel-stroke path' ? [line] : []),
        };
        const chart = { querySelectorAll: () => [group], querySelector: () => ({ dataset: { valueBase: '0' } }) };
        return [...readSeries(chart)[0].values].map(([x, entry]) => [x, entry.y]);
    };

    assert.deepEqual(read('after', 'M0,0 1,0 1,2 2,2 2,1'), [[0, 0], [1, 2], [2, 1]]);
    assert.deepEqual(read('before', 'M0,0 0,2 1,2 1,1 2,1'), [[0, 0], [1, 2], [2, 1]]);
    assert.deepEqual(read(undefined, 'M0,0 0,2 1,2'), [[0, 2], [1, 2]]);
});

test('a series of range bars reads its bars as ranges', () => {
    const bars = [rect({ x: '1', y: '0', height: '5' }, { v: '-5' })];
    const group = {
        dataset: { title: 'r', color: '#fff', format: '', kind: 'RangeBar' },
        querySelectorAll: (selector) => (selector === '.mussel-bars rect' ? bars : []),
    };
    const chart = { querySelectorAll: () => [group], querySelector: () => ({ dataset: { valueBase: '-10' } }) };

    const [series] = readSeries(chart);

    assert.deepEqual([...series.values], [[1, { y: 5, value: -5, low: -10, high: -5, center: 1.5 }]]);
});

test('a position is written with the base of its chart, and a time with the offset of its period', () => {
    const chart = (dataset, base) => ({ dataset, querySelector: () => ({ dataset: { base } }) });
    assert.equal(formatPosition(chart({ xKind: 'number', xFormat: 'N0', culture: 'en-US' }, '1000000'), 2), '1,000,002');
    const time = chart({ offset: '60', offsetChanges: '1792890000,120', timeFormat: 'HH:mm:ss' }, '1792889000');
    assert.equal(formatPosition(time, 999), '02:59:59');
    assert.equal(formatPosition(time, 1000), '02:00:00');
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

test('a series of the second axis reads its values with the value base and the plot of its axis', () => {
    const element = (attributes) => ({ getAttribute: (name) => attributes[name] ?? null, dataset: {} });
    const lines = [element({ d: 'M0,0 1,5' })];
    const primaryPlot = { name: 'primary' };
    const secondaryPlot = { name: 'secondary' };
    const group = (axis, plot) => ({
        dataset: { title: 't', color: '#fff', format: '', kind: 'Line', axis },
        closest: () => plot,
        querySelectorAll: (selector) => (selector === '.mussel-stroke path' ? lines : []),
    });
    const chart = {
        querySelectorAll: () => [group(undefined, primaryPlot), group('secondary', secondaryPlot)],
        querySelector: () => ({ dataset: { valueBase: '100', secondaryValueBase: '0.5' } }),
    };

    const [primary, secondary] = readSeries(chart);

    assert.deepEqual([...primary.values], [[0, { y: 0, value: 100 }], [1, { y: 5, value: 105 }]]);
    assert.deepEqual([...secondary.values], [[0, { y: 0, value: 0.5 }], [1, { y: 5, value: 5.5 }]]);
    assert.deepEqual([primary.plot, secondary.plot], [primaryPlot, secondaryPlot]);
});

test('points outside the plots find the plot of their axis', () => {
    const plots = { '.mussel-plot[data-axis="secondary"]': { name: 'secondary' }, '.mussel-plot:not([data-axis])': { name: 'primary' } };
    const group = (axis) => ({ dataset: { title: 'p', color: '#fff', format: '', kind: 'Scatter', axis }, closest: () => null, querySelectorAll: () => [] });
    const chart = {
        querySelectorAll: () => [group(undefined), group('secondary')],
        querySelector: (selector) => plots[selector] ?? { dataset: { valueBase: '0', secondaryValueBase: '0' } },
    };

    assert.deepEqual(readSeries(chart).map((item) => item.plot.name), ['primary', 'secondary']);
});

test('hover dots of each series take the matrix of its own plot', () => {
    const plot = (matrix) => ({ transform: { baseVal: { numberOfItems: 1, getItem: () => ({ matrix }) } } });
    const primary = { a: 10, b: 0, c: 0, d: -1, e: 50, f: 200 };
    const secondary = { a: 10, b: 0, c: 0, d: -100, e: 50, f: 200 };
    const bounds = { left: 0, top: 0, right: 600, bottom: 300 };
    const series = [
        { title: 'p', color: '#111', format: '', kind: 'Line', plot: plot(primary), values: new Map([[1, { y: 100, value: 100 }]]) },
        { title: 's', color: '#222', format: '', kind: 'Line', plot: plot(secondary), values: new Map([[1, { y: 1, value: 1 }]]) },
    ];

    const { dots } = hoverEntries(series, 1, primary, bounds, 'en-US');

    assert.deepEqual(dots, [[60, 100, '#111'], [60, 100, '#222']]);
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

    assert.equal(best.marker, near);
    assert.equal(best.matrix, secondary);
});

function pointerChart(dataset, run) {
    const saved = [globalThis.ResizeObserver, globalThis.MutationObserver, globalThis.cancelAnimationFrame, globalThis.DOMPoint, globalThis.document, globalThis.window, globalThis.Node];
    const keys = new Map();
    const scrolls = new Map();
    const probes = [];
    const observers = [];
    globalThis.window = {
        addEventListener: (name, handler, capture) => (name === 'scroll' ? scrolls : keys).set(handler, capture),
        removeEventListener: (name, handler, capture) => {
            const map = name === 'scroll' ? scrolls : keys;
            if (map.get(handler) === capture) {
                map.delete(handler);
            }
        }
    };
    globalThis.Node = { ELEMENT_NODE: 1 };
    globalThis.document = {
        createElementNS: () => ({ attributes: {}, setAttribute(name, value) { this.attributes[name] = value; } }),
        elementFromPoint: (x, y) => {
            probes.push([x, y]);
            return null;
        }
    };
    globalThis.ResizeObserver = class { observe() { } disconnect() { } };
    globalThis.MutationObserver = class {
        constructor(callback) {
            observers.push(callback);
        }

        observe() { }

        disconnect() { }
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
    try {
        const listeners = {};
        const calls = [];
        const captures = new Set();
        const classes = new Set();
        const layer = {
            dataset: { plot: '50 10 450 200' },
            children: [],
            get firstElementChild() { return this.children[0] ?? null; },
            appendChild(child) { this.children.push(child); },
            replaceChildren() { this.children = []; }
        };
        const ctm = { a: 2, b: 0, c: 0, d: 2, e: -10, f: -20 };
        const svg = { contains: target => target === 'plot', getScreenCTM: () => ({ inverse: () => ctm }) };
        const element = {
            dataset,
            classList: { add: name => classes.add(name), remove: name => classes.delete(name) },
            setPointerCapture: id => captures.add(id),
            hasPointerCapture: id => captures.has(id),
            releasePointerCapture: id => captures.delete(id),
            addEventListener: (name, handler) => (listeners[name] ??= []).push(handler),
            removeEventListener: (name, handler) => {
                const list = listeners[name] ?? [];
                const index = list.indexOf(handler);
                if (index >= 0) {
                    list.splice(index, 1);
                }
            },
            contains: () => false,
            querySelectorAll: () => [],
            querySelector: selector => (selector === 'svg' ? svg : selector === '.mussel-range' ? layer : null)
        };
        const attached = attach(element, { invokeMethodAsync: (...args) => { calls.push(args); return Promise.resolve(); } });
        const fire = (name, e) => [...(listeners[name] ?? [])].forEach(handler => handler({ isPrimary: true, button: 0, pointerId: 1, pointerType: 'mouse', target: 'plot', ...e }));
        const press = key => {
            const e = { key, prevented: false, stopped: false, preventDefault() { this.prevented = true; }, stopPropagation() { this.stopped = true; } };
            [...keys.keys()].forEach(handler => handler(e));
            return e;
        };
        const scroll = () => [...scrolls.keys()].forEach(handler => handler({}));
        run(fire, { layer, captures, classes, keys, scrolls, ctm, scroll, press, probes, observers, listeners });
        attached.dispose();
        return calls;
    } finally {
        [globalThis.ResizeObserver, globalThis.MutationObserver, globalThis.cancelAnimationFrame, globalThis.DOMPoint, globalThis.document, globalThis.window, globalThis.Node] = saved;
    }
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
    assert.deepEqual(calls, [['OnTapAsync', 190, 80]]);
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
    assert.deepEqual(calls, [['OnTapAsync', 190, 80]]);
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

    assert.deepEqual(calls, [['OnTapAsync', 190, 80]]);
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

test('disposing the chart removes every pointer listener', () => {
    let listeners = null;
    pointerChart({ range: '', select: '' }, (fire, chart) => {
        listeners = chart.listeners;
    });

    assert.deepEqual(Object.entries(listeners).filter(([, list]) => list.length > 0).map(([name]) => name), []);
});
