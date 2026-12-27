import { test } from 'node:test';
import assert from 'node:assert/strict';
import { attach, barEntry, clipBounds, compact, fillTooltip, formatPosition, formatTime, fromPosition, horizontalTooltipLeft, hoverEntries, inView, isSafeColor, nearestMarker, offsetAt, pathPoints, plotMatrix, readSeries, seenBounds, toPosition, viewOf } from '../../MusselChart/wwwroot/MusselChart.js';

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

test('a position is carried between charts of different scales', () => {
    const chart = (base, positionScale) => ({ dataset: { xKind: 'number' }, querySelector: () => ({ dataset: { base, positionScale } }) });
    const position = toPosition(chart('1000000', '0.01'), 2);
    assert.deepEqual(position, { kind: 'number', value: 1000200 });
    assert.equal(fromPosition(chart('999990', '10'), position), 2100);
    assert.equal(fromPosition(chart('999990'), position), 210);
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

test('a position written smaller is shown as the number or the second it stands for', () => {
    const chart = (dataset, base) => ({ dataset, querySelector: () => ({ dataset: { base, positionScale: '0.01' } }) });
    assert.equal(formatPosition(chart({ xKind: 'number', xFormat: 'N0', culture: 'en-US' }, '1000000'), 2), '1,000,200');
    assert.equal(formatPosition(chart({ offset: '0', timeFormat: 'HH:mm:ss' }, '0'), 0.29), '00:00:29');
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
    const probes = [];
    const observers = [];
    const watched = [];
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
        createElementNS: () => ({ attributes: {}, children: [], setAttribute(name, value) { this.attributes[name] = value; }, appendChild(child) { this.children.push(child); } }),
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
            this.index = watched.length - 1;
        }

        observe(target, options) { watched[this.index] = options; }

        disconnect() { watched[this.index] = null; }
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
    return { fire, calls, close, chart: { element, layer, axis, pans, parts, captures, phases, classes, keys, scrolls, ctm, scroll, press, shown, answers, probes, observers, watched, listeners, dataset } };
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

    assert.deepEqual(calls, [[['OnTapAsync', 190, 210]], [], [], [['OnPanAsync', 5]]]);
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
    assert.deepEqual(drag(() => ({}), 102, 51), [['OnTapAsync', 190, 80]]);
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
    assert.deepEqual(twice({ range: '', select: '' }), [['OnTapAsync', 190, 80], ['OnTapAsync', 190, 80], ...sent]);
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
    const tooltip = { hidden: true, style: {}, offsetWidth: 100, offsetHeight: 40, rows: [], replaceChildren() { this.rows = []; }, appendChild(child) { this.rows.push(child); } };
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
    const bars = [...Array(30).keys()].map(index => rect({ x: String(index), y: '0', height: '80' }, { v: '80' }));
    const group = {
        dataset: { title: 'Sales', color: '#5794F2', format: '', kind: points === null ? 'Bar' : 'Scatter' },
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
        parts['.mussel-hover'] = { replaceChildren() { }, appendChild() { } };
        parts['.mussel-tooltip'] = tooltip;
        parts['clipPath rect'] = { getAttribute: name => String(clip[name]) };
        Object.assign(parts.svg, { dataset: { base: '0', valueBase: '0' }, getAttribute: () => '1260', getBoundingClientRect: () => ({ width: 630 }) });
        lists['.mussel-series'] = () => [group];
        lists['.mussel-cross'] = () => Object.values(cross);
    });
    globalThis.document.createElement = () => ({ style: {}, appendChild() { }, append() { } });
    globalThis.document.elementFromPoint = () => 'plot';
    const seen = () => {
        const lines = [[cross.along, 'x1'], [cross.across, 'y1']].filter(([part]) => part.attributes.visibility === 'visible').map(([part, name]) => part.attributes[name]);
        return tooltip.hidden ? { lines } : { lines, title: tooltip.rows[0].textContent, left: tooltip.style.left, top: tooltip.style.top };
    };
    return { ...opened, seen, tooltip };
}

function wideChart(dataset, scroller, run, points) {
    const opened = openWideChart(dataset, scroller, points);
    try {
        run(opened);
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

test('the crosshair of a scrolled chart is drawn in the whole drawing and the tooltip beside it in the view', () => {
    wideChart({}, scrollerOf('50 10 450 200', 400), ({ fire, seen }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        assert.deepEqual(seen(), { lines: [590], title: '13', left: '107px', top: '4px' });
        fire('pointermove', { clientX: 200, clientY: 50 });
        assert.deepEqual(seen(), { lines: [790], title: '18', left: '83px', top: '4px' });
    });
    wideChart({ orientation: 'horizontal' }, scrollerOf('50 10 450 200', 0, 400), ({ fire, seen }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        assert.deepEqual(seen(), { lines: [470], title: '11', left: '33px', top: '47px' });
        fire('pointermove', { clientX: 100, clientY: 100 });
        assert.deepEqual(seen(), { lines: [590], title: '14', left: '33px', top: '43px' });
    });
});

test('beside the plot of a scrolled chart the category at the edge of the view is shown', () => {
    const titles = (dataset, scroller, places) => {
        const found = [];
        wideChart(dataset, scroller, ({ fire, seen }) => places.forEach(([clientX, clientY]) => {
            fire('pointermove', { clientX, clientY });
            found.push(seen().title);
        }));
        return found;
    };

    assert.deepEqual(titles({}, scrollerOf('50 10 450 200', 400), [[2, 50], [30, 50], [229, 50], [250, 50]]), ['10', '10', '19', '19']);
    assert.deepEqual(titles({ orientation: 'horizontal' }, scrollerOf('50 10 450 200', 0, 400), [[100, 2], [100, 15], [100, 109], [100, 119]]), ['10', '10', '14', '14']);
});

test('a category cut by the edge of the view is still shown under the pointer', () => {
    wideChart({}, scrollerOf('50 10 450 200', 430), ({ fire, seen }) => {
        fire('pointermove', { clientX: 32, clientY: 50 });
        assert.deepEqual(seen(), { lines: [470], title: '10', left: '32px', top: '4px' });
    });
});

test('the other charts of a group show the category only while its center is in view', () => {
    const other = scrollerOf('50 10 450 200', 400);
    const first = openWideChart({ group: 'g', groupMode: 'tooltip' }, scrollerOf('50 10 450 200'));
    try {
        const second = openWideChart({ group: 'g', groupMode: 'tooltip' }, other);
        try {
            globalThis.document.querySelectorAll = () => [first.chart.element, second.chart.element];
            const shown = scrollLeft => {
                other.scrollLeft = scrollLeft;
                first.fire('pointermove', { clientX: 200, clientY: 50 });
                return [first.seen().title, second.seen().title];
            };

            assert.deepEqual([0, 340, 345, 400].map(shown), [['8', '8'], ['8', '8'], ['8', undefined], ['8', undefined]]);
            assert.equal(other.moves.length, 0);
        } finally {
            second.close();
        }
    } finally {
        first.close();
    }
});

test('a scroll picks the category under the pointer again', () => {
    const scroller = scrollerOf('50 10 450 200', 400);
    wideChart({}, scroller, ({ fire, chart, seen }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        const before = seen().title;
        scroller.scrollLeft = 480;
        fire('scroll');

        assert.deepEqual([before, seen().title, seen().lines], ['13', '15', [670]]);
        assert.deepEqual(chart.listeners.scroll.map(handler => chart.phases.get(handler)), [true]);
    });
});

test('a scroll without the pointer in the chart takes the crosshair and the tooltip away', () => {
    const scroller = scrollerOf('50 10 450 200', 400);
    wideChart({}, scroller, ({ fire, seen, tooltip }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        fire('pointerleave');
        tooltip.hidden = false;
        fire('scroll');

        assert.deepEqual(seen(), { lines: [] });
    });
});

test('nothing is shown over the scroll bar', () => {
    const scroller = scrollerOf('50 10 450 200', 400);
    wideChart({}, scroller, ({ fire, seen }) => {
        fire('pointermove', { clientX: 100, clientY: 50 });
        const before = seen().lines.length;
        fire('pointermove', { clientX: 100, clientY: 112, target: targetWith('mussel-scroll') });
        const over = seen();
        fire('scroll');

        assert.deepEqual([before, over, seen()], [1, { lines: [] }, { lines: [] }]);
    });
});

test('only points in view are found and their tooltip is placed in the view', () => {
    const marker = (x, y) => ({ dataset: { x: String(x), y: String(y) } });
    const points = [marker(9, 100), marker(12, 100), marker(25, 100)];
    wideChart({}, scrollerOf('50 10 450 200', 400), ({ fire, seen }) => {
        fire('pointermove', { clientX: 30, clientY: 60 });
        assert.deepEqual(seen(), { lines: [550, 100], title: '12', left: '87px', top: '62px' });
    }, points);
    wideChart({}, scrollerOf('50 10 450 200', 400), ({ fire, seen }) => {
        fire('pointermove', { clientX: 30, clientY: 60 });
        assert.deepEqual(seen(), { lines: [] });
    }, [points[0], points[2]]);
    wideChart({ orientation: 'horizontal' }, scrollerOf('50 10 450 200', 0, 400), ({ fire, seen }) => {
        fire('pointermove', { clientX: 80, clientY: 10 });
        assert.deepEqual(seen(), { lines: [150, 510], title: '12', left: '87px', top: '67px' });
    }, points);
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

    assert.deepEqual(watched, [null, null, null]);
});

test('a press beside the plot of a wide chart clears the selection and one on its scroll bar does nothing', () => {
    const tap = (dataset, className, clientX = 100) => pointerChart(dataset, fire => {
        fire('pointerdown', { clientX: 100, clientY: 50, target: targetWith(className) });
        fire('pointermove', { clientX, clientY: 50, target: targetWith(className) });
        fire('pointerup', { clientX, clientY: 50, target: targetWith(className) });
    });

    assert.deepEqual(tap({ select: '' }, 'mussel-wide'), [['OnTapAsync', -1e6, -1e6]]);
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
