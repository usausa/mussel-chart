import { test } from 'node:test';
import assert from 'node:assert/strict';
import { arcPath, arcToCubics, canDrawAt, escapeXml, num, outerBox, parseColor, pathSegments, pixelBox, sweepPieces, transformPath, unrolledLayout } from '../../MusselChart/wwwroot/MusselChartExport.js';

const near = (actual, expected, message) => assert.ok(Math.abs(actual - expected) < 1e-6, `${message ?? ''} ${actual} is not ${expected}`);
const nearBounds = (actual, expected) => {
    for (const side of ['left', 'top', 'right', 'bottom']) {
        near(actual[side], expected[side], side);
    }
};
const cubicAt = (startX, startY, curve, t) => {
    const s = 1 - t;
    const x = (s * s * s * startX) + (3 * s * s * t * curve[0]) + (3 * s * t * t * curve[2]) + (t * t * t * curve[4]);
    const y = (s * s * s * startY) + (3 * s * s * t * curve[1]) + (3 * s * t * t * curve[3]) + (t * t * t * curve[5]);
    return [x, y];
};

test('numbers keep two decimals and never write a negative zero', () => {
    assert.equal(num(1.234), '1.23');
    assert.equal(num(-1.236), '-1.24');
    assert.equal(num(2.5), '2.5');
    assert.equal(num(100), '100');
    assert.equal(num(-0.004), '0');
});

test('xml text escapes the markup characters and drops the characters xml cannot hold', () => {
    const tab = String.fromCharCode(9);
    const face = String.fromCodePoint(0x1F600);
    assert.equal(escapeXml('a<b>&"c"'), 'a&lt;b&gt;&amp;&quot;c&quot;');
    assert.equal(escapeXml(`x${String.fromCharCode(1)}y${tab}z`), `xy${tab}z`);
    assert.equal(escapeXml(`a${String.fromCharCode(0xD800)}b${String.fromCharCode(0xFFFE)}c`), 'abc');
    assert.equal(escapeXml(face), face);
    assert.equal(escapeXml(12), '12');
});

test('colors are read from hex and from rgb in either syntax', () => {
    assert.deepEqual(parseColor('#ABC'), { r: 170, g: 187, b: 204, a: 1 });
    assert.deepEqual(parseColor('#11223380'), { r: 17, g: 34, b: 51, a: 128 / 255 });
    assert.deepEqual(parseColor('rgb(1, 2, 3)'), { r: 1, g: 2, b: 3, a: 1 });
    assert.deepEqual(parseColor('rgba(10, 20, 30, 0.5)'), { r: 10, g: 20, b: 30, a: 0.5 });
    assert.deepEqual(parseColor('rgb(10 20 30 / 25%)'), { r: 10, g: 20, b: 30, a: 0.25 });
    assert.deepEqual(parseColor('rgb(300, -5, 0)'), { r: 255, g: 0, b: 0, a: 1 });
    assert.deepEqual(parseColor(' Transparent '), { r: 0, g: 0, b: 0, a: 0 });
    near(parseColor('rgb(50% 0% 0%)').r, 127.5);
});

test('colors that are not hex or rgb are left to the browser', () => {
    for (const value of ['#12345', '#GGG', 'red', 'hsl(0 0% 0%)', 'rgb(1, 2)', 'rgb(1, 2, 3, 4, 5)', 'rgb(a, b, c)']) {
        assert.equal(parseColor(value), null, value);
    }
});

test('path data reads implicit commands relative points and exponents', () => {
    assert.deepEqual(pathSegments('m10 20 5 5h3v-2z'), [
        { type: 'M', values: [10, 20] },
        { type: 'L', values: [15, 25] },
        { type: 'L', values: [18, 25] },
        { type: 'L', values: [18, 23] },
        { type: 'Z', values: [] },
    ]);
    assert.deepEqual(pathSegments('M10 20L15 25Zl1 1'), [
        { type: 'M', values: [10, 20] },
        { type: 'L', values: [15, 25] },
        { type: 'Z', values: [] },
        { type: 'L', values: [11, 21] },
    ]);
    assert.deepEqual(pathSegments('M1e2-1.5e-1.5.5'), [
        { type: 'M', values: [100, -0.15] },
        { type: 'L', values: [0.5, 0.5] },
    ]);
});

test('arc flags may be written without separators', () => {
    assert.deepEqual(pathSegments('M0 0A5 5 0 1110 0'), [
        { type: 'M', values: [0, 0] },
        { type: 'A', values: [5, 5, 0, 1, 1, 10, 0] },
    ]);
    assert.deepEqual(pathSegments('M0 0a-5-5 30 0 0 10 0'), [
        { type: 'M', values: [0, 0] },
        { type: 'A', values: [5, 5, 30, 0, 0, 10, 0] },
    ]);
});

test('smooth curves reflect the control point of the curve before them', () => {
    assert.deepEqual(pathSegments('M0 0C10 0 20 10 30 10S50 20 60 20'), [
        { type: 'M', values: [0, 0] },
        { type: 'C', values: [10, 0, 20, 10, 30, 10] },
        { type: 'C', values: [40, 10, 50, 20, 60, 20] },
    ]);
    assert.deepEqual(pathSegments('M0 0Q10 10 20 0T40 0'), [
        { type: 'M', values: [0, 0] },
        { type: 'Q', values: [10, 10, 20, 0] },
        { type: 'Q', values: [30, -10, 40, 0] },
    ]);
    assert.deepEqual(pathSegments('M0 0S10 10 20 0').at(-1), { type: 'C', values: [0, 0, 10, 10, 20, 0] });
});

test('a path stops at the first value it cannot read', () => {
    assert.deepEqual(pathSegments('M0 0L10 10L5'), [
        { type: 'M', values: [0, 0] },
        { type: 'L', values: [10, 10] },
    ]);
    assert.deepEqual(pathSegments('M0 0A5 5 0 2 0 10 0'), [{ type: 'M', values: [0, 0] }]);
    assert.deepEqual(pathSegments('10 10'), []);
});

test('a path moves into the pixels of the page with its bounds', () => {
    const result = transformPath('M0 0L10 0L10 5', { a: 2, b: 0, c: 0, d: 2, e: 100, f: 50 });

    assert.equal(result.d, 'M100 50L120 50L120 60');
    assert.deepEqual(result.bounds, { left: 100, top: 50, right: 120, bottom: 60 });
    assert.deepEqual(result.dots, []);
});

test('a subpath of zero length becomes a dot at its start', () => {
    const result = transformPath('M5 5h0M10 10L20 10M30 30Z', { a: 2, b: 0, c: 0, d: 2, e: 1, f: 1 });

    assert.equal(result.d, 'M21 21L41 21');
    assert.deepEqual(result.dots, [[11, 11], [61, 61]]);
});

test('an arc stays an arc under a turn and flips its sweep in a mirror', () => {
    const turned = transformPath('M0 0A5 5 0 0 1 10 0', { a: 0, b: 2, c: -2, d: 0, e: 0, f: 0 });
    const mirrored = transformPath('M0 0A5 5 0 0 1 10 0', { a: 1, b: 0, c: 0, d: -1, e: 0, f: 0 });

    assert.equal(turned.d, 'M0 0A10 10 90 0 1 0 20');
    nearBounds(turned.bounds, { left: 0, top: 0, right: 10, bottom: 20 });
    assert.equal(mirrored.d, 'M0 0A5 5 0 0 0 10 0');
    nearBounds(mirrored.bounds, { left: 0, top: 0, right: 10, bottom: 5 });
});

test('an arc under a skew becomes curves and its bounds follow the skewed arc', () => {
    const result = transformPath('M0 0A5 5 0 0 1 10 0', { a: 1, b: 0, c: 0.5, d: 1, e: 0, f: 0 });

    assert.match(result.d, /^M0 0(C[^ACLMQZ]+)+$/);
    assert.ok(result.d.endsWith(' 10 0'));
    nearBounds(result.bounds, { left: 5 - Math.hypot(5, 2.5), top: -5, right: 10, bottom: 0 });
});

test('an arc becomes cubic curves whose points stay on the circle', () => {
    const curves = arcToCubics(0, 0, 5, 5, 0, 0, 1, 10, 0);

    assert.equal(curves.length, 2);
    let [x, y] = [0, 0];
    for (const curve of curves) {
        for (const t of [0.25, 0.5, 0.75]) {
            const [px, py] = cubicAt(x, y, curve, t);
            assert.ok(Math.abs(Math.hypot(px - 5, py) - 5) < 0.01, `${px} ${py}`);
            assert.ok(py <= 1e-9);
        }

        [x, y] = [curve[4], curve[5]];
    }

    near(curves[0][4], 5);
    near(curves[0][5], -5);
    assert.deepEqual(curves[1].slice(4), [10, 0]);
});

test('an arc too small for its ends grows to reach them and a flat arc is a line', () => {
    const grown = arcToCubics(0, 0, 1, 1, 0, 0, 1, 10, 0);
    const [x, y] = cubicAt(0, 0, grown[0], 0.5);

    near(grown[0][4], 5);
    near(grown[0][5], -5);
    assert.ok(Math.abs(Math.hypot(x - 5, y) - 5) < 0.01, `${x} ${y}`);
    assert.deepEqual(arcToCubics(0, 0, 0, 5, 0, 0, 1, 10, 0), [[0, 0, 10, 0, 10, 0]]);
    assert.deepEqual(arcToCubics(3, 4, 5, 5, 0, 0, 1, 3, 4), []);
});

test('a ring arc starts at the top and turns clockwise in half turns at most', () => {
    assert.equal(arcPath(10, 10, 5, 0, 90), 'M10 5A5 5 0 0 1 15 10');

    const full = arcPath(0, 0, 1, 0, 360);
    assert.equal(full.split('A').length - 1, 2);
    assert.ok(full.startsWith('M0 -1A'));
});

test('a sweep is cut into pieces that blend the colors between the stops', () => {
    const red = { r: 255, g: 0, b: 0, a: 1 };
    const blue = { r: 0, g: 0, b: 255, a: 1 };

    const pieces = sweepPieces([{ angle: 0, color: red }, { angle: 4, color: blue }], 2);

    assert.deepEqual(pieces.map(x => [x.from, x.to]), [[0, 2], [2, 4]]);
    assert.deepEqual(pieces[0].color, { r: 191.25, g: 0, b: 63.75, a: 1 });
    assert.deepEqual(pieces[1].color, { r: 63.75, g: 0, b: 191.25, a: 1 });
});

test('pieces of the same color are merged and the first stop fills the start', () => {
    const green = { r: 0, g: 128, b: 0, a: 1 };

    assert.deepEqual(sweepPieces([{ angle: 10, color: green }, { angle: 100, color: green }], 2), [{ from: 0, to: 100, color: green }]);
});

test('colors of a sweep blend with their opacity and a clear stop stays clear', () => {
    const clear = { r: 0, g: 0, b: 0, a: 0 };
    const white = { r: 255, g: 255, b: 255, a: 1 };

    assert.deepEqual(sweepPieces([{ angle: 0, color: clear }, { angle: 2, color: white }], 2)[0].color, { r: 255, g: 255, b: 255, a: 0.5 });
    assert.deepEqual(sweepPieces([{ angle: 0, color: clear }, { angle: 2, color: clear }], 2)[0].color, clear);
});

test('stops that repeat an angle or go back draw nothing between them', () => {
    const red = { r: 255, g: 0, b: 0, a: 1 };
    const blue = { r: 0, g: 0, b: 255, a: 1 };

    assert.deepEqual(sweepPieces([{ angle: 0, color: red }, { angle: 0, color: blue }, { angle: 2, color: blue }], 2), [{ from: 0, to: 2, color: blue }]);
    assert.deepEqual(sweepPieces([{ angle: 4, color: red }, { angle: 2, color: blue }], 2), [{ from: 0, to: 4, color: red }]);
    assert.deepEqual(sweepPieces([], 2), []);
});

const rectAt = (left, top, width, height) => () => ({ left, top, width, height, right: left + width, bottom: top + height });
const sized = (width, height, rect) => ({ width: { baseVal: { value: width } }, height: { baseVal: { value: height } }, getBoundingClientRect: rect });
const scrollingChart = (orientation, drawing, still, height, rect) => {
    const before = {};
    const holder = {};
    const legend = {};
    const scroller = { firstElementChild: drawing, nextElementSibling: still, parentElement: holder, style: { height: `${height}px` }, getBoundingClientRect: rect };
    const parts = { '.mussel-at-end': [{}, {}], '.mussel-at-middle': [{}], '.mussel-legend-right': [{}] };
    return {
        root: { dataset: { orientation }, children: [before, holder, legend], querySelector: () => scroller, querySelectorAll: selector => parts[selector] },
        scroller, drawing, before, holder, legend, parts
    };
};

test('a chart that scrolls sideways is laid out at its whole width without the scroll bar', () => {
    const { root, scroller, drawing, before, holder, legend, parts } = scrollingChart('vertical', sized(1640, 228, rectAt(-290, 100, 1640, 228)), sized(640, 240), 240, rectAt(10, 100, 640, 240));

    const layout = unrolledLayout(root);

    assert.equal(layout.root, root);
    assert.equal(layout.scroller, scroller);
    assert.deepEqual([layout.right, layout.bottom], [1000, -12]);
    assert.deepEqual(layout.moves.get(drawing), { x: 300, y: 0 });
    assert.deepEqual(parts['.mussel-at-end'].map(part => layout.moves.get(part)), [{ x: 1000, y: 0 }, { x: 1000, y: 0 }]);
    assert.deepEqual(layout.moves.get(parts['.mussel-at-middle'][0]), { x: 500, y: -12 });
    assert.deepEqual(layout.moves.get(parts['.mussel-legend-right'][0]), { x: 1000, y: 0 });
    assert.deepEqual(layout.moves.get(legend), { x: 0, y: -12 });
    assert.deepEqual([layout.moves.has(before), layout.moves.has(holder)], [false, false]);
});

test('a chart that scrolls down is laid out at its whole height', () => {
    const { root, drawing, legend, parts } = scrollingChart('horizontal', sized(628, 900, rectAt(10, 60, 628, 900)), sized(640, 240), 200, rectAt(10, 110, 640, 200));

    const layout = unrolledLayout(root);

    assert.deepEqual([layout.right, layout.bottom], [0, 700]);
    assert.deepEqual(layout.moves.get(drawing), { x: 0, y: 50 });
    assert.deepEqual(layout.moves.get(parts['.mussel-at-end'][0]), { x: 0, y: 700 });
    assert.deepEqual(layout.moves.get(parts['.mussel-at-middle'][0]), { x: 0, y: 350 });
    assert.deepEqual(layout.moves.get(parts['.mussel-legend-right'][0]), { x: 0, y: 0 });
    assert.deepEqual(layout.moves.get(legend), { x: 0, y: 700 });
});

test('a chart that scrolls moves by the pixels of a page drawn at another scale', () => {
    const { root, drawing, legend, parts } = scrollingChart('vertical', sized(1640, 228, rectAt(-140, 50, 820, 114)), sized(640, 240), 240, rectAt(10, 50, 320, 120));

    const layout = unrolledLayout(root);

    assert.deepEqual([layout.right, layout.bottom], [500, -6]);
    assert.deepEqual(layout.moves.get(drawing), { x: 150, y: 0 });
    assert.deepEqual(layout.moves.get(parts['.mussel-at-end'][0]), { x: 500, y: 0 });
    assert.deepEqual(layout.moves.get(parts['.mussel-at-middle'][0]), { x: 250, y: -6 });
    assert.deepEqual(layout.moves.get(legend), { x: 0, y: -6 });
});

test('a chart that does not scroll keeps its layout', () => {
    const root = { querySelector: () => null };

    assert.deepEqual(unrolledLayout(root), { root, scroller: null, right: 0, bottom: 0, moves: new Map() });
});

test('an image keeps the size of the frame when nothing sticks out more than a pixel', () => {
    assert.deepEqual(outerBox({ left: -0.5, top: 0, right: 506.9, bottom: 48 }, 506, 48), { x: 0, y: 0, width: 506, height: 48 });
    assert.deepEqual(outerBox(null, 506, 48), { x: 0, y: 0, width: 506, height: 48 });
});

test('an image grows by whole pixels for what sticks out more than a pixel', () => {
    assert.deepEqual(outerBox({ left: -3.2, top: -1.5, right: 512.13, bottom: 50 }, 506, 48), { x: -4, y: -2, width: 517, height: 52 });
});

test('an edge is compared at the precision of the written numbers', () => {
    assert.deepEqual(outerBox({ left: -1.000004, top: 0, right: 507.0000038, bottom: 48 }, 506, 48), { x: 0, y: 0, width: 506, height: 48 });
    assert.deepEqual(outerBox({ left: 0, top: 0, right: 508.0000038, bottom: 48 }, 506, 48), { x: 0, y: 0, width: 508, height: 48 });
});

test('a drawing inside a page takes the whole pixels the browser draws it on', () => {
    const box = { left: 10.25, top: 20.75, right: 110.75, bottom: 28.25 };
    assert.deepEqual(pixelBox(box, true, true), { left: 10, top: 21, right: 111, bottom: 28 });
    assert.deepEqual(pixelBox(box, true, false), { left: 10, top: 21, right: 111, bottom: 28.5 });
    assert.deepEqual(pixelBox(box, false, true), { left: 10, top: 21, right: 110.5, bottom: 28 });
    const thin = { left: 10.1, top: 20.6, right: 10.3, bottom: 28.6 };
    assert.equal(pixelBox(thin, true, true), thin);
    const flat = { left: 10.1, top: 20.6, right: 14.3, bottom: 20.7 };
    assert.equal(pixelBox(flat, true, true), flat);
});

test('a canvas can draw at a point only when the pixel reads back', () => {
    const pixels = new Map();
    const context = {
        fillStyle: '',
        fillRect(x, y) {
            pixels.set(`${x},${y}`, this.fillStyle);
        },
        getImageData(x, y) {
            return { data: pixels.get(`${x},${y}`) === '#010203' ? [1, 2, 3, 255] : [0, 0, 0, 0] };
        },
        clearRect(x, y) {
            pixels.delete(`${x},${y}`);
        },
    };

    assert.equal(canDrawAt(context, 5, 5), true);
    assert.equal(pixels.size, 0);
    assert.equal(canDrawAt({ ...context, getImageData: () => ({ data: [0, 0, 0, 0] }) }, 5, 5), false);
    assert.equal(canDrawAt({ ...context, getImageData: () => { throw new Error('The canvas is too large.'); } }, 5, 5), false);
});
