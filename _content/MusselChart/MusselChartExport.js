const SVG_NS = 'http://www.w3.org/2000/svg';
const TRANSIENT = '.mussel-tooltip, .mussel-cross, .mussel-hover, .mussel-range, .mussel-pan-area, .mussel-live-ring';
const LEGEND = '.mussel-legend, .mussel-legend-table, .mussel-view-legend';
const CONTAINERS = new Set(['svg', 'g', 'a', 'switch']);
const SHAPES = new Set(['rect', 'circle', 'ellipse', 'line', 'polyline', 'polygon', 'path']);
const SIDES = ['Top', 'Right', 'Bottom', 'Left'];
const COMMANDS = 'MmLlHhVvCcSsQqTtAaZz';
const PARAMETERS = { M: 2, L: 2, H: 1, V: 1, C: 6, S: 4, Q: 4, T: 2, A: 7, Z: 0 };
const NUMBER = /[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?/y;
const REFERENCE = /url\(\s*(['"]?)[^'")]*#([^'")]+)\1\s*\)/;
const ELLIPSIS = String.fromCharCode(0x2026);
const IDENTITY = { a: 1, b: 0, c: 0, d: 1, e: 0, f: 0 };
const NOWHERE = { left: 0, top: 0, right: 0, bottom: 0 };
const OBJECT_BOUNDING_BOX = 2;
const PERCENTAGE = 2;
const SWEEP_STEP = 2;
const SWEEP_OVERLAP = 0.5;
const results = new WeakMap();

export async function exportView(root, id, format, legend, background, fonts, scale, quality) {
    if (!root.isConnected) {
        return 0;
    }

    finishAnimations(root);
    const shown = frameOf(root, legend);
    if (shown === null) {
        return 0;
    }

    const result = addResult(root, id);
    const layout = unrolledLayout(root);
    const frame = { ...shown, right: shown.right + layout.right, bottom: shown.bottom + layout.bottom };
    const state = createState(frame, legend, layout);
    const shifted = stripShift(root);
    try {
        walk(root, state);
    } finally {
        for (const [style, translate, holder, clip] of shifted) {
            style.translate = translate;
            holder.clipPath = clip;
        }
    }

    const view = viewBoxOf(state, root, frame);
    const fill = background ? themeColor(root, state) : null;
    const css = fonts ? await embedFonts(state.families, new Map()) : '';
    const language = root.closest('[lang]')?.getAttribute('lang') ?? '';
    const text = compose(state, view, fill, css, language);
    if (format === 'svg') {
        result.blob = new Blob([text], { type: 'image/svg+xml' });
    } else {
        const image = await rasterize(text, view.width, view.height, { format, scale, quality });
        if (image.tooLarge) {
            return -1;
        }

        result.blob = image.blob;
    }

    return 1;
}

function addResult(root, id) {
    const result = { blob: null };
    let stored = results.get(root);
    if (!stored) {
        stored = new Map();
        results.set(root, stored);
    }

    stored.set(id, result);
    return result;
}

export function takeExport(root, id) {
    const stored = results.get(root);
    const blob = stored?.get(id)?.blob ?? new Blob([]);
    stored?.delete(id);
    return blob;
}

export function dropExport(root, id) {
    results.get(root)?.delete(id);
}

export function num(value) {
    const rounded = Math.round(value * 100) / 100;
    return String(Object.is(rounded, -0) ? 0 : rounded);
}

function fine(value) {
    const rounded = Math.round(value * 10000) / 10000;
    return String(Object.is(rounded, -0) ? 0 : rounded);
}

function alpha(value) {
    return String(Math.round(value * 1000) / 1000);
}

export function escapeXml(text) {
    let result = '';
    for (const ch of String(text)) {
        const code = ch.codePointAt(0);
        if (((code < 32) && (code !== 9) && (code !== 10) && (code !== 13)) || ((code >= 0xD800) && (code <= 0xDFFF)) || (code === 0xFFFE) || (code === 0xFFFF)) {
            continue;
        }

        result += ch === '&' ? '&amp;' : ch === '<' ? '&lt;' : ch === '>' ? '&gt;' : ch === '"' ? '&quot;' : ch;
    }

    return result;
}

export function parseColor(text) {
    const value = String(text).trim().toLowerCase();
    if (value === 'transparent') {
        return { r: 0, g: 0, b: 0, a: 0 };
    }

    const hexMatch = /^#([0-9a-f]+)$/.exec(value);
    if (hexMatch) {
        let digits = hexMatch[1];
        if ((digits.length === 3) || (digits.length === 4)) {
            digits = [...digits].map(digit => digit + digit).join('');
        }

        if ((digits.length !== 6) && (digits.length !== 8)) {
            return null;
        }

        const channel = index => parseInt(digits.slice(index, index + 2), 16);
        return { r: channel(0), g: channel(2), b: channel(4), a: digits.length === 8 ? channel(6) / 255 : 1 };
    }

    const functionMatch = /^rgba?\(([^)]*)\)$/.exec(value);
    if (!functionMatch) {
        return null;
    }

    const parts = functionMatch[1].split(/[\s,/]+/).filter(part => part !== '');
    if ((parts.length < 3) || (parts.length > 4)) {
        return null;
    }

    const channel = part => part.endsWith('%') ? parseFloat(part) * 2.55 : parseFloat(part);
    const opacity = parts.length === 4 ? (parts[3].endsWith('%') ? parseFloat(parts[3]) / 100 : parseFloat(parts[3])) : 1;
    const color = { r: channel(parts[0]), g: channel(parts[1]), b: channel(parts[2]), a: opacity };
    if (![color.r, color.g, color.b, color.a].every(Number.isFinite)) {
        return null;
    }

    return { r: clamp(color.r, 0, 255), g: clamp(color.g, 0, 255), b: clamp(color.b, 0, 255), a: clamp(color.a, 0, 1) };
}

export function pathSegments(d) {
    const segments = [];
    let index = 0;
    let command = '';
    let previous = '';
    let x = 0;
    let y = 0;
    let startX = 0;
    let startY = 0;
    let controlX = 0;
    let controlY = 0;
    const skip = () => {
        while ((index < d.length) && (isSpace(d.charCodeAt(index)) || (d[index] === ','))) {
            index++;
        }
    };
    const number = () => {
        skip();
        NUMBER.lastIndex = index;
        const match = NUMBER.exec(d);
        if (match === null) {
            return null;
        }

        index = NUMBER.lastIndex;
        return Number(match[0]);
    };
    const flag = () => {
        skip();
        const ch = d[index];
        if ((ch !== '0') && (ch !== '1')) {
            return null;
        }

        index++;
        return ch === '1' ? 1 : 0;
    };
    while (true) {
        skip();
        if (index >= d.length) {
            break;
        }

        if (COMMANDS.includes(d[index])) {
            command = d[index];
            index++;
        } else if ((command === '') || (command === 'Z') || (command === 'z')) {
            break;
        }

        const upper = command.toUpperCase();
        const values = [];
        for (let i = 0; i < PARAMETERS[upper]; i++) {
            const value = (upper === 'A') && ((i === 3) || (i === 4)) ? flag() : number();
            if (value === null) {
                return segments;
            }

            values.push(value);
        }

        const relative = command !== upper;
        const originX = relative ? x : 0;
        const originY = relative ? y : 0;
        switch (upper) {
            case 'M':
                x = originX + values[0];
                y = originY + values[1];
                startX = x;
                startY = y;
                segments.push({ type: 'M', values: [x, y] });
                command = relative ? 'l' : 'L';
                break;
            case 'L':
                x = originX + values[0];
                y = originY + values[1];
                segments.push({ type: 'L', values: [x, y] });
                break;
            case 'H':
                x = originX + values[0];
                segments.push({ type: 'L', values: [x, y] });
                break;
            case 'V':
                y = originY + values[0];
                segments.push({ type: 'L', values: [x, y] });
                break;
            case 'C':
            case 'S': {
                const reflect = (upper === 'S') && ((previous === 'C') || (previous === 'S'));
                const first = upper === 'C'
                    ? [originX + values[0], originY + values[1]]
                    : [reflect ? (2 * x) - controlX : x, reflect ? (2 * y) - controlY : y];
                const rest = upper === 'C' ? values.slice(2) : values;
                const curve = [first[0], first[1], originX + rest[0], originY + rest[1], originX + rest[2], originY + rest[3]];
                segments.push({ type: 'C', values: curve });
                controlX = curve[2];
                controlY = curve[3];
                x = curve[4];
                y = curve[5];
                break;
            }
            case 'Q':
            case 'T': {
                const reflect = (upper === 'T') && ((previous === 'Q') || (previous === 'T'));
                const control = upper === 'Q'
                    ? [originX + values[0], originY + values[1]]
                    : [reflect ? (2 * x) - controlX : x, reflect ? (2 * y) - controlY : y];
                const end = upper === 'Q' ? values.slice(2) : values;
                const curve = [control[0], control[1], originX + end[0], originY + end[1]];
                segments.push({ type: 'Q', values: curve });
                controlX = curve[0];
                controlY = curve[1];
                x = curve[2];
                y = curve[3];
                break;
            }
            case 'A':
                x = originX + values[5];
                y = originY + values[6];
                segments.push({ type: 'A', values: [Math.abs(values[0]), Math.abs(values[1]), values[2], values[3], values[4], x, y] });
                break;
            default:
                segments.push({ type: 'Z', values: [] });
                x = startX;
                y = startY;
                break;
        }

        previous = upper;
    }

    return segments;
}

export function transformPath(d, m) {
    const determinant = (m.a * m.d) - (m.b * m.c);
    const scale = Math.sqrt(Math.abs(determinant));
    const keep = similarity(m);
    const turn = Math.atan2(m.b, m.a) * 180 / Math.PI;
    const dots = [];
    let text = '';
    let bounds = null;
    let current = '';
    let drawn = false;
    let zero = true;
    let startX = 0;
    let startY = 0;
    let x = 0;
    let y = 0;
    const point = (px, py, track = true) => {
        const [tx, ty] = apply(m, px, py);
        if (track) {
            bounds = include(bounds, tx, ty);
        }

        return `${num(tx)} ${num(ty)}`;
    };
    const flush = () => {
        if (drawn && zero) {
            dots.push(apply(m, startX, startY));
        } else if (drawn) {
            text += current;
        }

        current = '';
        drawn = false;
        zero = true;
    };
    for (const { type, values } of pathSegments(d)) {
        switch (type) {
            case 'M':
                flush();
                startX = values[0];
                startY = values[1];
                x = startX;
                y = startY;
                current = `M${point(x, y)}`;
                break;
            case 'L':
                zero &&= (values[0] === x) && (values[1] === y);
                drawn = true;
                current += `L${point(values[0], values[1])}`;
                x = values[0];
                y = values[1];
                break;
            case 'C':
            case 'Q': {
                zero &&= values.every((value, i) => value === (i % 2 === 0 ? x : y));
                drawn = true;
                const points = [];
                for (let i = 0; i < values.length; i += 2) {
                    points.push(point(values[i], values[i + 1]));
                }

                current += type + points.join(' ');
                x = values[values.length - 2];
                y = values[values.length - 1];
                break;
            }
            case 'A': {
                const [rx, ry, rotation, large, sweep, endX, endY] = values;
                zero &&= (endX === x) && (endY === y);
                drawn = true;
                if ((endX === x) && (endY === y)) {
                    break;
                }

                if ((rx === 0) || (ry === 0)) {
                    current += `L${point(endX, endY)}`;
                } else if (keep) {
                    const arc = arcCenter(x, y, rx, ry, rotation, large, sweep, endX, endY);
                    const angle = determinant < 0 ? turn - rotation : turn + rotation;
                    current += `A${num(arc.rx * scale)} ${num(arc.ry * scale)} ${fine(angle)} ${large} ${determinant < 0 ? 1 - sweep : sweep} ${point(endX, endY)}`;
                    bounds = arcBounds(bounds, arc, m);
                } else {
                    for (const curve of arcToCubics(x, y, rx, ry, rotation, large, sweep, endX, endY)) {
                        current += `C${point(curve[0], curve[1], false)} ${point(curve[2], curve[3], false)} ${point(curve[4], curve[5])}`;
                    }

                    const arc = arcCenter(x, y, rx, ry, rotation, large, sweep, endX, endY);
                    bounds = arc === null ? bounds : arcBounds(bounds, arc, m);
                }

                x = endX;
                y = endY;
                break;
            }
            default:
                drawn = true;
                current += 'Z';
                x = startX;
                y = startY;
                break;
        }
    }

    flush();
    return { d: text, bounds, dots };
}

export function arcToCubics(x1, y1, rx, ry, rotation, large, sweep, x2, y2) {
    if ((x1 === x2) && (y1 === y2)) {
        return [];
    }

    const arc = arcCenter(x1, y1, rx, ry, rotation, large, sweep, x2, y2);
    if (arc === null) {
        return [[x1, y1, x2, y2, x2, y2]];
    }

    const count = Math.max(1, Math.ceil((Math.abs(arc.delta) / (Math.PI / 2)) - 1e-9));
    const step = arc.delta / count;
    const factor = 4 / 3 * Math.tan(step / 4);
    const cos = Math.cos(arc.phi);
    const sin = Math.sin(arc.phi);
    const at = t => {
        const ex = arc.rx * Math.cos(t);
        const ey = arc.ry * Math.sin(t);
        return [arc.cx + (cos * ex) - (sin * ey), arc.cy + (sin * ex) + (cos * ey)];
    };
    const tangent = t => {
        const ex = -arc.rx * Math.sin(t);
        const ey = arc.ry * Math.cos(t);
        return [(cos * ex) - (sin * ey), (sin * ex) + (cos * ey)];
    };
    const curves = [];
    let t = arc.theta;
    let [startX, startY] = [x1, y1];
    for (let i = 0; i < count; i++) {
        const next = t + step;
        const [endX, endY] = i === count - 1 ? [x2, y2] : at(next);
        const [dx1, dy1] = tangent(t);
        const [dx2, dy2] = tangent(next);
        curves.push([startX + (factor * dx1), startY + (factor * dy1), endX - (factor * dx2), endY - (factor * dy2), endX, endY]);
        [startX, startY] = [endX, endY];
        t = next;
    }

    return curves;
}

export function arcPath(cx, cy, radius, from, to) {
    const at = angle => {
        const radians = angle * Math.PI / 180;
        return `${cx + (radius * Math.sin(radians))} ${cy - (radius * Math.cos(radians))}`;
    };
    let d = `M${at(from)}`;
    for (let start = from; start < to;) {
        const end = Math.min(to, start + 180);
        d += `A${radius} ${radius} 0 0 1 ${at(end)}`;
        start = end;
    }

    return d;
}

export function sweepPieces(stops, step) {
    const pieces = [];
    const push = (from, to, color) => {
        const last = pieces[pieces.length - 1];
        if ((last !== undefined) && (Math.abs(last.to - from) < 1e-9) && sameColor(last.color, color)) {
            last.to = to;
            return;
        }

        pieces.push({ from, to, color });
    };
    if (stops.length === 0) {
        return pieces;
    }

    if (stops[0].angle > 0) {
        push(0, stops[0].angle, stops[0].color);
    }

    for (let i = 0; i + 1 < stops.length; i++) {
        const from = stops[i];
        const to = stops[i + 1];
        const span = to.angle - from.angle;
        if (span <= 0) {
            continue;
        }

        const count = Math.max(1, Math.ceil((span / step) - 1e-9));
        for (let j = 0; j < count; j++) {
            push(from.angle + (span * j / count), from.angle + (span * (j + 1) / count), mix(from.color, to.color, (j + 0.5) / count));
        }
    }

    return pieces;
}

export function canDrawAt(context, x, y) {
    try {
        context.fillStyle = '#010203';
        context.fillRect(x, y, 1, 1);
        const probe = context.getImageData(x, y, 1, 1).data;
        context.clearRect(x, y, 1, 1);
        return (probe[0] === 1) && (probe[1] === 2) && (probe[2] === 3);
    } catch {
        return false;
    }
}

function finishAnimations(root) {
    for (const animation of root.getAnimations({ subtree: true })) {
        try {
            if (Number.isFinite(animation.effect?.getComputedTiming().endTime)) {
                animation.finish();
            }
        } catch {
        }
    }
}

function stripShift(root) {
    const shifted = [];
    for (const { style, parentNode } of root.querySelectorAll('.mussel-shifted .mussel-pan')) {
        shifted.push([style, style.translate, parentNode.style, parentNode.style.clipPath]);
        style.translate = '';
        parentNode.style.clipPath = '';
    }

    return shifted;
}

export function unrolledLayout(root) {
    const scroller = root.querySelector('.mussel-scroll');
    const layout = { root, scroller, right: 0, bottom: 0, moves: new Map() };
    if (scroller === null) {
        return layout;
    }

    const horizontal = root.dataset.orientation === 'horizontal';
    const drawing = scroller.firstElementChild;
    const shown = scroller.getBoundingClientRect();
    const whole = drawing.getBoundingClientRect();
    const scale = whole.width / drawing.width.baseVal.value;
    const height = parseFloat(scroller.style.height);
    const bar = horizontal ? 0 : (height - drawing.height.baseVal.value) * scale;
    const x = horizontal ? 0 : (drawing.width.baseVal.value - scroller.nextElementSibling.width.baseVal.value) * scale;
    const y = horizontal ? (drawing.height.baseVal.value - height) * scale : 0;
    layout.right = x;
    layout.bottom = y - bar;
    const move = (parts, right, down) => {
        for (const part of parts) {
            layout.moves.set(part, { x: right, y: down });
        }
    };
    const parts = [...root.children];
    move(parts.slice(parts.indexOf(scroller.parentElement) + 1), 0, layout.bottom);
    move([drawing], shown.left - whole.left, shown.top - whole.top);
    move(root.querySelectorAll('.mussel-at-end'), x, y);
    move(root.querySelectorAll('.mussel-at-middle'), x / 2, (y / 2) - bar);
    move(root.querySelectorAll('.mussel-legend-right'), x, 0);
    return layout;
}

function frameOf(root, legend) {
    let frame = null;
    if (!legend && [...root.children].some(child => child.matches(LEGEND))) {
        for (const child of root.children) {
            if (child.matches(LEGEND) || child.matches(TRANSIENT)) {
                continue;
            }

            const rect = child.getBoundingClientRect();
            if ((rect.width > 0) && (rect.height > 0)) {
                frame = unite(frame, rectOf(rect));
            }
        }
    }

    frame ??= rectOf(root.getBoundingClientRect());
    return ((frame.right - frame.left) >= 1) && ((frame.bottom - frame.top) >= 1) ? frame : null;
}

function createState(frame, legend, layout) {
    return {
        ...layout,
        x: frame.left,
        y: frame.top,
        scaleX: 1,
        scaleY: 1,
        legend,
        parts: [],
        defs: [],
        keys: new Map(),
        prefix: `mussel-${Math.random().toString(36).slice(2, 8)}-`,
        count: 0,
        stack: [{ bounds: null }],
        clip: null,
        families: new Set(),
        ascents: new Map(),
        shifts: new Map(),
        colors: new Map(),
        context: null,
    };
}

function viewBoxOf(state, root, frame) {
    const width = Math.max(1, Math.ceil(frame.right - frame.left - 0.05));
    const height = Math.max(1, Math.ceil(frame.bottom - frame.top - 0.05));
    const content = state.stack[0].bounds;
    const clip = ancestorClip(root, state);
    return outerBox(clip === null ? content : intersection(content, clip), width, height);
}

export function outerBox(visible, width, height) {
    if (visible === null) {
        return { x: 0, y: 0, width, height };
    }

    const edge = value => Math.round(value * 100) / 100;
    const left = edge(visible.left) < -1 ? Math.floor(edge(visible.left)) : 0;
    const top = edge(visible.top) < -1 ? Math.floor(edge(visible.top)) : 0;
    const right = edge(visible.right) > width + 1 ? Math.ceil(edge(visible.right)) : width;
    const bottom = edge(visible.bottom) > height + 1 ? Math.ceil(edge(visible.bottom)) : height;
    return { x: left, y: top, width: right - left, height: bottom - top };
}

function ancestorClip(root, state) {
    let clip = null;
    for (let element = root.parentElement; (element !== null) && (element !== document.body) && (element !== document.documentElement); element = element.parentElement) {
        const style = getComputedStyle(element);
        if ((style.overflowX !== 'visible') || (style.overflowY !== 'visible')) {
            const box = insetBox(outputRect(element.getBoundingClientRect(), state), style, false);
            clip = clip === null ? box : intersection(clip, box) ?? { left: 0, top: 0, right: 0, bottom: 0 };
        }
    }

    return clip;
}

function compose(state, view, fill, css, language) {
    const box = `${view.x} ${view.y} ${view.width} ${view.height}`;
    const defs = (css ? `<style>${escapeXml(css)}</style>` : '') + state.defs.join('');
    const lang = language === '' ? '' : ` xml:lang="${escapeXml(language)}"`;
    let text = `<svg xmlns="${SVG_NS}"${lang} width="${view.width}" height="${view.height}" viewBox="${box}">`;
    if (defs !== '') {
        text += `<defs>${defs}</defs>`;
    }

    if (fill !== null) {
        text += `<rect x="${view.x}" y="${view.y}" width="${view.width}" height="${view.height}" fill="${hex(fill)}"/>`;
    }

    return `${text}${state.parts.join('')}</svg>`;
}

function themeColor(root, state) {
    const probe = document.createElement('div');
    probe.style.cssText = 'position:absolute;left:-100000px;top:0;width:1px;height:1px;background-color:Canvas';
    probe.style.colorScheme = getComputedStyle(document.documentElement).colorScheme;
    document.body.append(probe);
    const canvas = color(state, getComputedStyle(probe).backgroundColor) ?? { r: 255, g: 255, b: 255, a: 1 };
    probe.remove();
    let result = { r: canvas.r, g: canvas.g, b: canvas.b, a: 1 };
    const chain = [];
    for (let element = root; element !== null; element = element.parentElement) {
        chain.unshift(element);
    }

    for (const element of chain) {
        const background = color(state, getComputedStyle(element).backgroundColor);
        if ((background !== null) && (background.a > 0)) {
            result = {
                r: (background.r * background.a) + (result.r * (1 - background.a)),
                g: (background.g * background.a) + (result.g * (1 - background.a)),
                b: (background.b * background.a) + (result.b * (1 - background.a)),
                a: 1,
            };
        }
    }

    return result;
}

function walk(node, state) {
    const { x, y, scaleX, scaleY } = state;
    const move = state.moves.get(node);
    if (move) {
        state.x = x - move.x;
        state.y = y - move.y;
    }

    if (node instanceof SVGElement) {
        if (node.ownerSVGElement === null) {
            walkOuterSvg(node, state);
        } else {
            walkSvg(node, state);
        }
    } else if (node instanceof HTMLElement) {
        walkHtml(node, state);
    }

    state.x = x;
    state.y = y;
    state.scaleX = scaleX;
    state.scaleY = scaleY;
}

function skipped(element, state) {
    return element.matches(TRANSIENT) || (!state.legend && element.matches(LEGEND));
}

function walkHtml(element, state) {
    if (skipped(element, state)) {
        return;
    }

    const style = getComputedStyle(element);
    const opacity = Number(style.opacity);
    if ((style.display === 'none') || !(opacity > 0)) {
        return;
    }

    const rect = outputRect(element.getBoundingClientRect(), state);
    if (element === state.root) {
        rect.right += state.right;
        rect.bottom += state.bottom;
    }

    const visible = style.visibility === 'visible';
    const index = open(state);
    if (visible && (style.display !== 'contents') && !clippedAway(rect, state)) {
        paintBox(state, style, rect);
    }

    const clip = (element !== state.scroller) && (style.display !== 'contents') && ((style.overflowX !== 'visible') || (style.overflowY !== 'visible')) ? { rect: insetBox(rect, style, false) } : null;
    const outer = state.clip;
    if (clip !== null) {
        state.clip = outer === null ? clip.rect : intersection(outer, clip.rect) ?? NOWHERE;
    }

    for (const child of element.childNodes) {
        if (child.nodeType === Node.TEXT_NODE) {
            if (visible) {
                htmlText(child, element, style, state);
            }
        } else {
            walk(child, state);
        }
    }

    state.clip = outer;
    close(state, index, opacity < 1 ? ` opacity="${alpha(opacity)}"` : '', clip, null);
}

function walkOuterSvg(svg, state) {
    if (skipped(svg, state)) {
        return;
    }

    const style = getComputedStyle(svg);
    const opacity = Number(style.opacity);
    if ((style.display === 'none') || !(opacity > 0)) {
        return;
    }

    const box = outputRect(svg.getBoundingClientRect(), state);
    const rect = pixelBox(box, fills(svg.width), fills(svg.height));
    if (rect !== box) {
        const scaleX = (rect.right - rect.left) / (box.right - box.left);
        const scaleY = (rect.bottom - rect.top) / (box.bottom - box.top);
        state.x += box.left - (rect.left / scaleX);
        state.y += box.top - (rect.top / scaleY);
        state.scaleX = scaleX;
        state.scaleY = scaleY;
    }

    const clip = (style.overflowX !== 'visible') || (style.overflowY !== 'visible') ? { rect: insetBox(rect, style, true) } : null;
    if ((clip !== null) && clippedAway(rect, state)) {
        return;
    }

    const index = open(state);
    if (style.visibility === 'visible') {
        paintBox(state, style, rect);
    }

    for (const child of svg.children) {
        walk(child, state);
    }

    close(state, index, opacity < 1 ? ` opacity="${alpha(opacity)}"` : '', clip, null);
}

export function pixelBox(box, wide, high) {
    const left = Math.round(box.left);
    const top = Math.round(box.top);
    const right = wide ? Math.round(box.right) : left + (box.right - box.left);
    const bottom = high ? Math.round(box.bottom) : top + (box.bottom - box.top);
    return (right > left) && (bottom > top) ? { left, top, right, bottom } : box;
}

function fills(length) {
    return length.baseVal.unitType === PERCENTAGE;
}

function clippedAway(rect, state) {
    return (state.clip !== null) && (intersection(rect, state.clip) === null);
}

function walkSvg(element, state) {
    const name = element.localName;
    if ((!CONTAINERS.has(name) && !SHAPES.has(name) && (name !== 'text') && (name !== 'foreignObject')) || skipped(element, state)) {
        return;
    }

    const style = getComputedStyle(element);
    const opacity = Number(style.opacity);
    if ((style.display === 'none') || !(opacity > 0)) {
        return;
    }

    const effect = effectsOf(element, style, state, opacity);
    const index = open(state);
    if (CONTAINERS.has(name)) {
        const viewport = name === 'svg' ? nestedViewport(element, style, state) : null;
        const inner = viewport === null ? -1 : open(state);
        for (const child of element.children) {
            walk(child, state);
        }

        if (viewport !== null) {
            close(state, inner, '', { rect: viewport }, null);
        }
    } else if (style.visibility === 'visible') {
        if (name === 'text') {
            svgText(element, style, state);
        } else if (name === 'foreignObject') {
            sweep(element, state);
        } else {
            svgShape(element, style, state);
        }
    }

    close(state, index, effect.attributes, effect.clip, effect.filter);
}

function nestedViewport(svg, style, state) {
    if ((style.overflowX === 'visible') && (style.overflowY === 'visible')) {
        return null;
    }

    const matrix = screenMatrix(svg.parentElement, state);
    if ((matrix === null) || (!axisAligned(matrix) && !swapped(matrix))) {
        return null;
    }

    return transformedRect({ x: svg.x.baseVal.value, y: svg.y.baseVal.value, width: svg.width.baseVal.value, height: svg.height.baseVal.value }, matrix);
}

function svgShape(element, style, state) {
    const matrix = screenMatrix(element, state);
    if (matrix === null) {
        return;
    }

    const result = shapeMarkup(state, element, style, renderedGeometry(element), matrix, false);
    if (result !== null) {
        emit(state, result.markup, result.bounds);
    }
}

function svgText(element, style, state) {
    const content = collapse(element.textContent ?? '');
    const matrix = content === '' ? null : screenMatrix(element, state);
    if (matrix === null) {
        return;
    }

    const box = boxOf(element);
    const fill = paint(state, style, 'fill', matrix, box);
    const stroke = paint(state, style, 'stroke', matrix, box);
    if ((fill === null) && (stroke === null)) {
        return;
    }

    const x = firstLength(element.x) + firstLength(element.dx);
    const y = firstLength(element.y) + firstLength(element.dy) + baselineShift(style, state);
    const placement = placeText(matrix, x, y);
    let markup = `<text${placement.attributes}${fontAttributes(style, state, placement.scale)}`;
    if (style.textAnchor !== 'start') {
        markup += ` text-anchor="${style.textAnchor}"`;
    }

    markup += fill === null ? ' fill="none"' : paintText('fill', fill);
    if (stroke !== null) {
        markup += paintText('stroke', stroke) + strokeAttributes(style, placement.general ? IDENTITY : matrix).attributes;
    }

    const size = parseFloat(style.fontSize);
    const extent = box === null ? null : extentOf(element, box);
    const bounds = extent === null ? outputRect(element.getBoundingClientRect(), state) : transformedRect({ x: extent.left, y: y - (size * 0.5), width: extent.right - extent.left, height: size * 0.4 }, matrix);
    emit(state, `${markup}>${escapeXml(content)}</text>`, bounds);
}

function extentOf(element, box) {
    let left = Infinity;
    let right = -Infinity;
    for (let index = 0; index < element.getNumberOfChars(); index++) {
        const extent = element.getExtentOfChar(index);
        left = Math.min(left, extent.x);
        right = Math.max(right, extent.x + extent.width);
    }

    return left <= right ? { left, right } : { left: box.x, right: box.x + box.width };
}

function placeText(matrix, x, y) {
    if (near(matrix.a, matrix.d, matrix) && near(matrix.b, -matrix.c, matrix)) {
        const [px, py] = apply(matrix, x, y);
        const angle = Math.atan2(matrix.b, matrix.a) * 180 / Math.PI;
        const rotate = Math.abs(angle) < 0.01 ? '' : ` transform="rotate(${fine(angle)} ${num(px)} ${num(py)})"`;
        return { attributes: ` x="${num(px)}" y="${num(py)}"${rotate}`, scale: Math.hypot(matrix.a, matrix.b), general: false };
    }

    return { attributes: ` x="${num(x)}" y="${num(y)}" transform="matrix(${matrixText(matrix)})"`, scale: 1, general: true };
}

function firstLength(animated) {
    const list = animated.baseVal;
    return list.numberOfItems > 0 ? list.getItem(0).value : 0;
}

function baselineShift(style, state) {
    const baseline = style.dominantBaseline;
    if (!baseline || (baseline === 'auto') || (baseline === 'alphabetic')) {
        return 0;
    }

    const key = `${fontShorthand(style)}|${baseline}`;
    if (!state.shifts.has(key)) {
        const svg = document.createElementNS(SVG_NS, 'svg');
        svg.setAttribute('width', '0');
        svg.setAttribute('height', '0');
        svg.style.cssText = 'position:absolute;left:-100000px;top:0;visibility:hidden';
        const make = value => {
            const text = document.createElementNS(SVG_NS, 'text');
            applyFont(text.style, style);
            text.style.dominantBaseline = value;
            text.textContent = 'Hg';
            svg.append(text);
            return text;
        };
        const shifted = make(baseline);
        const plain = make('alphabetic');
        document.body.append(svg);
        state.shifts.set(key, shifted.getBBox().y - plain.getBBox().y);
        svg.remove();
    }

    return state.shifts.get(key);
}

function sweep(element, state) {
    const shape = (element.dataset.sweep ?? '').split(' ').map(Number);
    const matrix = screenMatrix(element.parentElement, state);
    if ((shape.length !== 5) || !shape.every(Number.isFinite) || (shape[2] <= 0) || (shape[3] <= 0) || (matrix === null)) {
        return;
    }

    const [cx, cy, radius, thickness, start] = shape;
    const stops = [];
    for (const item of (element.dataset.stops ?? '').split(';')) {
        const space = item.indexOf(' ');
        const angle = Number(item.slice(0, space));
        const value = space > 0 ? color(state, item.slice(space + 1)) : null;
        if (Number.isFinite(angle) && (value !== null)) {
            stops.push({ angle, color: value });
        }
    }

    const pieces = sweepPieces(stops, SWEEP_STEP);
    const width = thickness * Math.sqrt(Math.abs((matrix.a * matrix.d) - (matrix.b * matrix.c)));
    let markup = '';
    let bounds = null;
    pieces.forEach((piece, i) => {
        if (piece.color.a <= 0) {
            return;
        }

        const end = piece.to + ((piece.color.a >= 1) && (i < pieces.length - 1) ? SWEEP_OVERLAP : 0);
        const path = transformPath(arcPath(cx, cy, radius, start + piece.from, start + end), matrix);
        markup += `<path d="${path.d}"${paintText('stroke', { value: hex(piece.color), opacity: piece.color.a })}/>`;
        bounds = unite(bounds, inflate(path.bounds, width / 2));
    });
    if (markup !== '') {
        emit(state, `<g fill="none" stroke-width="${num(width)}">${markup}</g>`, bounds);
    }
}

function htmlText(node, element, style, state) {
    const raw = node.data;
    let start = 0;
    let end = raw.length;
    while ((start < end) && isSpace(raw.charCodeAt(start))) {
        start++;
    }

    while ((end > start) && isSpace(raw.charCodeAt(end - 1))) {
        end--;
    }

    const fill = start === end ? null : colorPaint(state, style.color, style, 1);
    if (fill === null) {
        return;
    }

    const range = document.createRange();
    range.setStart(node, start);
    range.setEnd(node, end);
    const rects = [...range.getClientRects()].filter(rect => (rect.width > 0) && (rect.height > 0));
    if (rects.length === 0) {
        return;
    }

    const lines = rects.length === 1 ? [{ start, end, rect: rectOf(rects[0]) }] : lineRuns(node, start, end, range);
    const block = blockOf(element);
    const font = fontAttributes(style, state, 1);
    const ascent = ascentOf(style, state);
    const size = parseFloat(style.fontSize);
    for (const line of lines) {
        if (clippedAway(outputRect(line.rect, state), state)) {
            continue;
        }

        let text = collapse(raw.slice(line.start, line.end));
        let x = line.rect.left;
        let anchor = '';
        const baseline = line.rect.top + ascent;
        let bounds = { left: line.rect.left, top: baseline - (size * 0.5), right: line.rect.right, bottom: baseline - (size * 0.1) };
        const shortened = lines.length === 1 ? truncate(node, line, block, style, state, range) : null;
        if (shortened !== null) {
            text = shortened.text + ELLIPSIS;
            bounds = { ...bounds, right: shortened.right };
        } else {
            const align = alignOf(node, block);
            if (align === 'end') {
                x = line.rect.right;
                anchor = ' text-anchor="end"';
            } else if (align === 'middle') {
                x = (line.rect.left + line.rect.right) / 2;
                anchor = ' text-anchor="middle"';
            }
        }

        const content = escapeXml(transformText(text, style.textTransform));
        emit(state, `<text x="${num(x - state.x)}" y="${num(baseline - state.y)}"${font}${anchor}${paintText('fill', fill)}>${content}</text>`, outputRect(bounds, state));
    }
}

function lineRuns(node, start, end, range) {
    const raw = node.data;
    const lines = [];
    let current = null;
    for (let i = start; i < end;) {
        const next = i + (raw.codePointAt(i) > 0xFFFF ? 2 : 1);
        if (!isSpace(raw.charCodeAt(i))) {
            range.setStart(node, i);
            range.setEnd(node, next);
            const rect = range.getBoundingClientRect();
            if ((rect.width > 0) || (rect.height > 0)) {
                if ((current === null) || (Math.abs(rect.top - current.rect.top) > (rect.height / 2))) {
                    current = { start: i, end: next, rect: rectOf(rect) };
                    lines.push(current);
                } else {
                    current.end = next;
                    current.rect = unite(current.rect, rectOf(rect));
                }
            }
        }

        i = next;
    }

    return lines;
}

function truncate(node, line, block, style, state, range) {
    const blockStyle = getComputedStyle(block);
    if ((blockStyle.textOverflow !== 'ellipsis') || (blockStyle.overflowX === 'visible')) {
        return null;
    }

    const limit = block.getBoundingClientRect().right - parseFloat(blockStyle.borderRightWidth) - parseFloat(blockStyle.paddingRight);
    if (line.rect.right <= limit + 0.5) {
        return null;
    }

    const context = canvasContext(state);
    context.font = fontShorthand(style);
    const available = limit - line.rect.left - context.measureText(ELLIPSIS).width;
    const raw = node.data;
    const stops = [];
    for (let i = line.start; i < line.end; i += raw.codePointAt(i) > 0xFFFF ? 2 : 1) {
        stops.push(i);
    }

    stops.push(line.end);
    let low = 0;
    let high = stops.length - 1;
    while (low < high) {
        const middle = Math.ceil((low + high) / 2);
        range.setStart(node, line.start);
        range.setEnd(node, stops[middle]);
        if (range.getBoundingClientRect().width <= available) {
            low = middle;
        } else {
            high = middle - 1;
        }
    }

    return { text: collapse(raw.slice(line.start, stops[low])), right: limit };
}

function blockOf(element) {
    let current = element;
    while (current.parentElement !== null) {
        const display = getComputedStyle(current).display;
        if ((display !== 'inline') && (display !== 'contents')) {
            return current;
        }

        current = current.parentElement;
    }

    return current;
}

function alignOf(node, block) {
    const align = getComputedStyle(block).textAlign;
    const end = (align === 'right') || (align === 'end') || (align === '-webkit-right');
    const middle = (align === 'center') || (align === '-webkit-center');
    if ((!end && !middle) || (collapse(block.textContent ?? '') !== collapse(node.data))) {
        return 'start';
    }

    return end ? 'end' : 'middle';
}

function ascentOf(style, state) {
    const key = fontShorthand(style);
    if (!state.ascents.has(key)) {
        const probe = document.createElement('div');
        probe.style.cssText = 'position:absolute;left:-100000px;top:0;visibility:hidden;white-space:nowrap;line-height:normal';
        applyFont(probe.style, style);
        const text = document.createElement('span');
        text.textContent = 'Hg';
        const mark = document.createElement('span');
        mark.style.cssText = 'display:inline-block;width:0;height:0';
        probe.append(text, mark);
        document.body.append(probe);
        state.ascents.set(key, mark.getBoundingClientRect().top - text.getBoundingClientRect().top);
        probe.remove();
    }

    return state.ascents.get(key);
}

function applyFont(target, style) {
    target.fontFamily = style.fontFamily;
    target.fontSize = style.fontSize;
    target.fontWeight = style.fontWeight;
    target.fontStyle = style.fontStyle;
    target.fontStretch = style.fontStretch;
}

function fontShorthand(style) {
    return `${style.fontStyle} ${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
}

function fontAttributes(style, state, scale) {
    for (const family of style.fontFamily.split(',')) {
        state.families.add(normalizeFamily(family));
    }

    let text = ` font-family="${escapeXml(style.fontFamily)}" font-size="${num(parseFloat(style.fontSize) * scale)}"`;
    if (style.fontWeight !== '400') {
        text += ` font-weight="${style.fontWeight}"`;
    }

    if (style.fontStyle !== 'normal') {
        text += ` font-style="${style.fontStyle}"`;
    }

    const spacing = parseFloat(style.letterSpacing);
    if (Number.isFinite(spacing) && (spacing !== 0)) {
        text += ` letter-spacing="${num(spacing * scale)}"`;
    }

    return text;
}

function transformText(text, transform) {
    switch (transform) {
        case 'uppercase':
            return text.toUpperCase();
        case 'lowercase':
            return text.toLowerCase();
        case 'capitalize':
            return text.replace(/(^|\s)(\S)/g, (match, space, letter) => space + letter.toUpperCase());
        default:
            return text;
    }
}

function paintBox(state, style, rect) {
    if ((rect.right <= rect.left) || (rect.bottom <= rect.top)) {
        return;
    }

    let markup = '';
    const background = colorPaint(state, style.backgroundColor, style, 1);
    if (background !== null) {
        markup += `<rect${rectAttributes(rect)}${paintText('fill', background)}/>`;
    }

    for (const side of SIDES) {
        const width = parseFloat(style[`border${side}Width`]);
        const kind = style[`border${side}Style`];
        const border = (width > 0) && (kind !== 'none') && (kind !== 'hidden') ? colorPaint(state, style[`border${side}Color`], style, 1) : null;
        if (border === null) {
            continue;
        }

        const band = {
            left: side === 'Right' ? rect.right - width : rect.left,
            top: side === 'Bottom' ? rect.bottom - width : rect.top,
            right: side === 'Left' ? rect.left + width : rect.right,
            bottom: side === 'Top' ? rect.top + width : rect.bottom,
        };
        if ((kind === 'dashed') || (kind === 'dotted')) {
            const horizontal = (side === 'Top') || (side === 'Bottom');
            const middleX = (band.left + band.right) / 2;
            const middleY = (band.top + band.bottom) / 2;
            const dash = kind === 'dashed' ? width * 3 : width;
            const ends = horizontal
                ? ` x1="${num(band.left)}" y1="${num(middleY)}" x2="${num(band.right)}" y2="${num(middleY)}"`
                : ` x1="${num(middleX)}" y1="${num(band.top)}" x2="${num(middleX)}" y2="${num(band.bottom)}"`;
            markup += `<line${ends}${paintText('stroke', border)} stroke-width="${num(width)}" stroke-dasharray="${num(dash)} ${num(dash)}"/>`;
        } else {
            markup += `<rect${rectAttributes(band)}${paintText('fill', border)}/>`;
        }
    }

    if (markup !== '') {
        emit(state, markup, rect);
    }
}

function effectsOf(element, style, state, opacity) {
    const result = { attributes: opacity < 1 ? ` opacity="${alpha(opacity)}"` : '', clip: null, filter: null };
    const clipTarget = referenced(style.clipPath);
    const maskTarget = referenced([style.maskImage, style.webkitMaskImage, style.getPropertyValue('mask')].find(value => value?.includes('url(')));
    const filterTarget = referenced(style.filter);
    const matrix = (clipTarget === null) && (maskTarget === null) && (filterTarget === null) ? null : screenMatrix(element, state);
    if (matrix === null) {
        return result;
    }

    if (clipTarget instanceof SVGClipPathElement) {
        const clip = clipDefinition(state, clipTarget, matrix, element);
        result.clip = clip === null ? { always: true, id: null, rect: null } : { always: true, id: clip.id, rect: clip.bounds };
    }

    if (maskTarget instanceof SVGMaskElement) {
        const mask = maskDefinition(state, maskTarget, matrix, element);
        if (mask !== null) {
            result.attributes += ` mask="url(#${mask.id})"`;
        }
    }

    if (filterTarget instanceof SVGFilterElement) {
        const filter = filterDefinition(state, filterTarget, matrix, element);
        if (filter !== null) {
            result.attributes += ` filter="url(#${filter.id})"`;
            result.filter = filter;
        }
    }

    return result;
}

function referenced(value) {
    const match = typeof value === 'string' ? REFERENCE.exec(value) : null;
    return match === null ? null : document.getElementById(match[2]);
}

function clipDefinition(state, clip, matrix, element) {
    let space = multiply(matrix, ownMatrix(clip));
    if (clip.clipPathUnits.baseVal === OBJECT_BOUNDING_BOX) {
        const box = boxOf(element);
        if (box === null) {
            return null;
        }

        space = multiply(space, boxMatrix(box));
    }

    return define(state, `clip|${clip.id}|${matrixKey(space)}`, id => {
        const content = staticContent(clip, space, state, true);
        return { markup: `<clipPath id="${id}">${content.markup}</clipPath>`, bounds: content.bounds };
    });
}

function maskDefinition(state, mask, matrix, element) {
    const bounding = (mask.maskUnits.baseVal === OBJECT_BOUNDING_BOX) || (mask.maskContentUnits.baseVal === OBJECT_BOUNDING_BOX);
    const box = bounding ? boxOf(element) : null;
    const region = regionOf(mask, mask.maskUnits.baseVal, box);
    if ((region === null) || (bounding && (box === null))) {
        return null;
    }

    const space = mask.maskContentUnits.baseVal === OBJECT_BOUNDING_BOX ? multiply(matrix, boxMatrix(box)) : matrix;
    return define(state, `mask|${mask.id}|${matrixKey(matrix)}|${boxKey(box)}`, id => {
        const content = staticContent(mask, space, state, false);
        return { markup: `<mask id="${id}" maskUnits="userSpaceOnUse"${rectAttributes(transformedRect(region, matrix))}>${content.markup}</mask>` };
    });
}

function filterDefinition(state, filter, matrix, element) {
    const bounding = (filter.filterUnits.baseVal === OBJECT_BOUNDING_BOX) || (filter.primitiveUnits.baseVal === OBJECT_BOUNDING_BOX);
    const box = bounding ? boxOf(element) : null;
    const region = regionOf(filter, filter.filterUnits.baseVal, box);
    if ((region === null) || (bounding && (box === null))) {
        return null;
    }

    const scaleX = Math.hypot(matrix.a, matrix.b) * (filter.primitiveUnits.baseVal === OBJECT_BOUNDING_BOX ? box.width : 1);
    const scaleY = Math.hypot(matrix.c, matrix.d) * (filter.primitiveUnits.baseVal === OBJECT_BOUNDING_BOX ? box.height : 1);
    return define(state, `filter|${filter.id}|${matrixKey(matrix)}|${boxKey(box)}`, id => {
        let primitives = '';
        let spread = 0;
        for (const child of filter.children) {
            if (child instanceof SVGFEGaussianBlurElement) {
                const deviationX = child.stdDeviationX.baseVal * scaleX;
                const deviationY = child.stdDeviationY.baseVal * scaleY;
                spread = Math.max(spread, 3 * Math.max(deviationX, deviationY));
                const extra = ['in', 'result', 'edgeMode']
                    .filter(name => child.hasAttribute(name))
                    .map(name => ` ${name}="${escapeXml(child.getAttribute(name))}"`)
                    .join('');
                primitives += `<feGaussianBlur stdDeviation="${num(deviationX)} ${num(deviationY)}"${extra}/>`;
            } else {
                primitives += new XMLSerializer().serializeToString(child);
            }
        }

        const area = transformedRect(region, matrix);
        return { markup: `<filter id="${id}" filterUnits="userSpaceOnUse"${rectAttributes(area)}>${primitives}</filter>`, spread, area };
    });
}

function regionOf(element, units, box) {
    const lengths = [element.x.baseVal, element.y.baseVal, element.width.baseVal, element.height.baseVal];
    if (units !== OBJECT_BOUNDING_BOX) {
        return { x: lengths[0].value, y: lengths[1].value, width: lengths[2].value, height: lengths[3].value };
    }

    if (box === null) {
        return null;
    }

    const [x, y, width, height] = lengths.map(fraction);
    return { x: box.x + (x * box.width), y: box.y + (y * box.height), width: width * box.width, height: height * box.height };
}

function fraction(length) {
    return length.unitType === SVGLength.SVG_LENGTHTYPE_PERCENTAGE ? length.valueInSpecifiedUnits / 100 : length.valueInSpecifiedUnits;
}

function serverOf(state, server, matrix, box) {
    if (server instanceof SVGLinearGradientElement) {
        return linearDefinition(state, server, matrix, box);
    }

    if (server instanceof SVGRadialGradientElement) {
        return radialDefinition(state, server, matrix, box);
    }

    if (server instanceof SVGPatternElement) {
        return patternDefinition(state, server, matrix, box);
    }

    return null;
}

function linearDefinition(state, gradient, matrix, box) {
    const bounding = gradient.gradientUnits.baseVal === OBJECT_BOUNDING_BOX;
    if (bounding && !validBox(box)) {
        return null;
    }

    const inner = listMatrix(gradient.gradientTransform.baseVal);
    const full = multiply(matrix, bounding ? multiply(boxMatrix(box), inner) : inner);
    const coordinate = length => bounding ? fraction(length) : length.value;
    const [x1, y1, x2, y2] = [gradient.x1.baseVal, gradient.y1.baseVal, gradient.x2.baseVal, gradient.y2.baseVal].map(coordinate);
    return define(state, `linear|${gradient.id}|${matrixKey(full)}|${bounding}`, id => {
        let geometry;
        if (bounding && isIdentity(inner) && (axisAligned(matrix) || swapped(matrix))) {
            const out = transformedRect(box, matrix);
            const local = (px, py) => {
                const [tx, ty] = apply(full, px, py);
                return [(tx - out.left) / (out.right - out.left), (ty - out.top) / (out.bottom - out.top)];
            };
            const [a1, b1] = local(x1, y1);
            const [a2, b2] = local(x2, y2);
            geometry = ` x1="${fine(a1)}" y1="${fine(b1)}" x2="${fine(a2)}" y2="${fine(b2)}"`;
        } else if (perpendicular(full, x2 - x1, y2 - y1)) {
            const [a1, b1] = apply(full, x1, y1);
            const [a2, b2] = apply(full, x2, y2);
            geometry = ` gradientUnits="userSpaceOnUse" x1="${num(a1)}" y1="${num(b1)}" x2="${num(a2)}" y2="${num(b2)}"`;
        } else {
            geometry = ` gradientUnits="userSpaceOnUse" x1="${fine(x1)}" y1="${fine(y1)}" x2="${fine(x2)}" y2="${fine(y2)}" gradientTransform="matrix(${matrixText(full)})"`;
        }

        return { markup: `<linearGradient id="${id}"${geometry}${spreadOf(gradient)}>${stopsOf(gradient, state)}</linearGradient>` };
    })?.id ?? null;
}

function radialDefinition(state, gradient, matrix, box) {
    const bounding = gradient.gradientUnits.baseVal === OBJECT_BOUNDING_BOX;
    if (bounding && !validBox(box)) {
        return null;
    }

    const inner = listMatrix(gradient.gradientTransform.baseVal);
    const full = multiply(matrix, bounding ? multiply(boxMatrix(box), inner) : inner);
    const value = length => bounding ? fraction(length) : length.value;
    const cx = value(gradient.cx.baseVal);
    const cy = value(gradient.cy.baseVal);
    const r = value(gradient.r.baseVal);
    const fx = gradient.hasAttribute('fx') ? value(gradient.fx.baseVal) : cx;
    const fy = gradient.hasAttribute('fy') ? value(gradient.fy.baseVal) : cy;
    return define(state, `radial|${gradient.id}|${matrixKey(full)}`, id => ({
        markup: `<radialGradient id="${id}" gradientUnits="userSpaceOnUse" cx="${fine(cx)}" cy="${fine(cy)}" r="${fine(r)}" fx="${fine(fx)}" fy="${fine(fy)}" gradientTransform="matrix(${matrixText(full)})"${spreadOf(gradient)}>${stopsOf(gradient, state)}</radialGradient>`,
    }))?.id ?? null;
}

function patternDefinition(state, pattern, matrix, box) {
    const tile = regionOf(pattern, pattern.patternUnits.baseVal, box);
    if ((tile === null) || (tile.width <= 0) || (tile.height <= 0)) {
        return null;
    }

    const full = multiply(matrix, listMatrix(pattern.patternTransform.baseVal));
    let content = translation(tile.x, tile.y);
    const view = pattern.viewBox.baseVal;
    if (pattern.hasAttribute('viewBox') && (view !== null) && (view.width > 0) && (view.height > 0)) {
        content = multiply(content, { a: tile.width / view.width, b: 0, c: 0, d: tile.height / view.height, e: -view.x * tile.width / view.width, f: -view.y * tile.height / view.height });
    } else if (pattern.patternContentUnits.baseVal === OBJECT_BOUNDING_BOX) {
        if (!validBox(box)) {
            return null;
        }

        content = multiply(content, { a: box.width, b: 0, c: 0, d: box.height, e: 0, f: 0 });
    }

    return define(state, `pattern|${pattern.id}|${matrixKey(full)}|${boxKey(box)}`, id => {
        if (axisAligned(full) || swapped(full)) {
            const out = transformedRect(tile, full);
            const inside = staticContent(pattern, multiply(translation(-out.left, -out.top), multiply(full, content)), state, false);
            return { markup: `<pattern id="${id}" patternUnits="userSpaceOnUse"${rectAttributes(out)}>${inside.markup}</pattern>` };
        }

        const inside = staticContent(pattern, multiply(translation(-tile.x, -tile.y), content), state, false);
        return { markup: `<pattern id="${id}" patternUnits="userSpaceOnUse" x="${num(tile.x)}" y="${num(tile.y)}" width="${num(tile.width)}" height="${num(tile.height)}" patternTransform="matrix(${matrixText(full)})">${inside.markup}</pattern>` };
    })?.id ?? null;
}

function spreadOf(gradient) {
    const method = gradient.spreadMethod.baseVal;
    return method === 2 ? ' spreadMethod="reflect"' : method === 3 ? ' spreadMethod="repeat"' : '';
}

function stopsOf(gradient, state) {
    let text = '';
    let last = 0;
    for (const stop of gradient.children) {
        if (!(stop instanceof SVGStopElement)) {
            continue;
        }

        const style = getComputedStyle(stop);
        const value = color(state, style.stopColor) ?? { r: 0, g: 0, b: 0, a: 1 };
        const opacity = value.a * Number(style.stopOpacity || 1);
        last = Math.max(last, clamp(stop.offset.baseVal, 0, 1));
        text += `<stop offset="${fine(last)}" stop-color="${hex(value)}"${opacity < 1 ? ` stop-opacity="${alpha(opacity)}"` : ''}/>`;
    }

    return text;
}

function define(state, key, build) {
    if (!state.keys.has(key)) {
        state.count++;
        const id = `${state.prefix}${state.count}`;
        state.keys.set(key, null);
        const result = build(id);
        if (result !== null) {
            state.defs.push(result.markup);
            state.keys.set(key, { ...result, id });
        }
    }

    return state.keys.get(key);
}

function rectClip(state, rect) {
    const attributes = rectAttributes(rect);
    return define(state, `rect${attributes}`, id => ({ markup: `<clipPath id="${id}"><rect${attributes}/></clipPath>` })).id;
}

function staticContent(container, matrix, state, clip) {
    let markup = '';
    let bounds = null;
    for (const child of container.children) {
        const name = child.localName;
        if ((name !== 'g') && !SHAPES.has(name)) {
            continue;
        }

        const style = getComputedStyle(child);
        if (style.display === 'none') {
            continue;
        }

        const space = multiply(matrix, ownMatrix(child));
        let result = null;
        if (name === 'g') {
            result = staticContent(child, space, state, clip);
        } else if (clip || (style.visibility === 'visible')) {
            result = shapeMarkup(state, child, style, staticGeometry(child), space, clip);
        }

        if ((result === null) || (result.markup === '')) {
            continue;
        }

        const opacity = clip ? 1 : Number(style.opacity);
        markup += opacity < 1 ? `<g opacity="${alpha(opacity)}">${result.markup}</g>` : result.markup;
        bounds = unite(bounds, result.bounds);
    }

    return { markup, bounds };
}

function shapeMarkup(state, element, style, geometry, matrix, clip) {
    const shape = geometry === null ? null : transformGeometry(geometry, matrix);
    if (shape === null) {
        return null;
    }

    if (clip) {
        return shape.attributes === '' ? null : { markup: `<${shape.tag}${shape.attributes}${style.clipRule === 'evenodd' ? ' clip-rule="evenodd"' : ''}/>`, bounds: shape.bounds };
    }

    const box = geometryBox(geometry, element);
    const fill = shape.tag === 'line' ? null : paint(state, style, 'fill', matrix, box);
    const strokePaint = paint(state, style, 'stroke', matrix, box);
    const stroke = strokePaint === null ? null : strokeAttributes(style, matrix);
    const stroked = (stroke !== null) && (stroke.width > 0);
    let markup = '';
    let bounds = null;
    if ((shape.attributes !== '') && ((fill !== null) || stroked)) {
        markup = `<${shape.tag}${shape.attributes}${fill === null ? ' fill="none"' : paintText('fill', fill)}`;
        if ((fill !== null) && (style.fillRule === 'evenodd')) {
            markup += ' fill-rule="evenodd"';
        }

        if (stroked) {
            markup += paintText('stroke', strokePaint) + stroke.attributes;
        }

        if ((style.shapeRendering ?? '').toLowerCase() === 'crispedges') {
            markup += ' shape-rendering="crispEdges"';
        }

        markup += '/>';
        bounds = inflate(shape.bounds, stroked ? stroke.width / 2 : 0);
    }

    if (stroked && (shape.dots.length > 0) && (style.strokeLinecap !== 'butt')) {
        const radius = stroke.width / 2;
        let d = '';
        for (const [x, y] of shape.dots) {
            d += style.strokeLinecap === 'round' ? circlePath(x, y, radius) : squarePath(x, y, radius);
            bounds = unite(bounds, { left: x - radius, top: y - radius, right: x + radius, bottom: y + radius });
        }

        markup += `<path d="${d}"${paintText('fill', strokePaint)}/>`;
    }

    return markup === '' ? null : { markup, bounds };
}

function circlePath(x, y, radius) {
    const r = num(radius);
    return `M${num(x - radius)} ${num(y)}A${r} ${r} 0 1 0 ${num(x + radius)} ${num(y)}A${r} ${r} 0 1 0 ${num(x - radius)} ${num(y)}Z`;
}

function squarePath(x, y, radius) {
    return `M${num(x - radius)} ${num(y - radius)}H${num(x + radius)}V${num(y + radius)}H${num(x - radius)}Z`;
}

function renderedGeometry(element) {
    if ((element.localName !== 'rect') && (element.localName !== 'circle') && (element.localName !== 'ellipse')) {
        return staticGeometry(element);
    }

    const box = boxOf(element);
    if (box === null) {
        return null;
    }

    return element.localName === 'rect'
        ? { type: 'rect', x: box.x, y: box.y, width: box.width, height: box.height }
        : { type: 'ellipse', cx: box.x + (box.width / 2), cy: box.y + (box.height / 2), rx: box.width / 2, ry: box.height / 2 };
}

function staticGeometry(element) {
    switch (element.localName) {
        case 'rect':
            return { type: 'rect', x: element.x.baseVal.value, y: element.y.baseVal.value, width: element.width.baseVal.value, height: element.height.baseVal.value };
        case 'circle':
            return { type: 'ellipse', cx: element.cx.baseVal.value, cy: element.cy.baseVal.value, rx: element.r.baseVal.value, ry: element.r.baseVal.value };
        case 'ellipse':
            return { type: 'ellipse', cx: element.cx.baseVal.value, cy: element.cy.baseVal.value, rx: element.rx.baseVal.value, ry: element.ry.baseVal.value };
        case 'line':
            return { type: 'line', x1: element.x1.baseVal.value, y1: element.y1.baseVal.value, x2: element.x2.baseVal.value, y2: element.y2.baseVal.value };
        case 'polyline':
        case 'polygon': {
            const points = [];
            const list = element.points;
            for (let i = 0; i < list.numberOfItems; i++) {
                const point = list.getItem(i);
                points.push([point.x, point.y]);
            }

            return { type: 'poly', points, closed: element.localName === 'polygon' };
        }
        case 'path':
            return { type: 'path', d: element.getAttribute('d') ?? '' };
        default:
            return null;
    }
}

function geometryBox(geometry, element) {
    switch (geometry.type) {
        case 'rect':
            return { x: geometry.x, y: geometry.y, width: geometry.width, height: geometry.height };
        case 'ellipse':
            return { x: geometry.cx - geometry.rx, y: geometry.cy - geometry.ry, width: geometry.rx * 2, height: geometry.ry * 2 };
        default:
            return boxOf(element);
    }
}

function transformGeometry(geometry, m) {
    switch (geometry.type) {
        case 'rect': {
            if ((geometry.width <= 0) || (geometry.height <= 0)) {
                return null;
            }

            if (axisAligned(m) || swapped(m)) {
                const rect = transformedRect(geometry, m);
                return { tag: 'rect', attributes: rectAttributes(rect), bounds: rect, dots: [] };
            }

            const { x, y, width, height } = geometry;
            return polyShape('polygon', [[x, y], [x + width, y], [x + width, y + height], [x, y + height]], m);
        }
        case 'ellipse': {
            const { cx, cy, rx, ry } = geometry;
            if ((rx <= 0) || (ry <= 0)) {
                return null;
            }

            const [ox, oy] = apply(m, cx, cy);
            let radii = null;
            if (similarity(m) && (Math.abs(rx - ry) < 1e-9)) {
                const r = rx * Math.hypot(m.a, m.b);
                return { tag: 'circle', attributes: ` cx="${num(ox)}" cy="${num(oy)}" r="${num(r)}"`, bounds: { left: ox - r, top: oy - r, right: ox + r, bottom: oy + r }, dots: [] };
            }

            if (axisAligned(m)) {
                radii = [rx * Math.abs(m.a), ry * Math.abs(m.d)];
            } else if (swapped(m)) {
                radii = [ry * Math.abs(m.c), rx * Math.abs(m.b)];
            }

            if (radii !== null) {
                return { tag: 'ellipse', attributes: ` cx="${num(ox)}" cy="${num(oy)}" rx="${num(radii[0])}" ry="${num(radii[1])}"`, bounds: { left: ox - radii[0], top: oy - radii[1], right: ox + radii[0], bottom: oy + radii[1] }, dots: [] };
            }

            const path = transformPath(`M${cx - rx} ${cy}A${rx} ${ry} 0 1 0 ${cx + rx} ${cy}A${rx} ${ry} 0 1 0 ${cx - rx} ${cy}Z`, m);
            return { tag: 'path', attributes: ` d="${path.d}"`, bounds: path.bounds, dots: [] };
        }
        case 'line': {
            const [x1, y1] = apply(m, geometry.x1, geometry.y1);
            const [x2, y2] = apply(m, geometry.x2, geometry.y2);
            return { tag: 'line', attributes: ` x1="${num(x1)}" y1="${num(y1)}" x2="${num(x2)}" y2="${num(y2)}"`, bounds: include(include(null, x1, y1), x2, y2), dots: [] };
        }
        case 'poly':
            return geometry.points.length === 0 ? null : polyShape(geometry.closed ? 'polygon' : 'polyline', geometry.points, m);
        default: {
            const path = transformPath(geometry.d, m);
            return { tag: 'path', attributes: path.d === '' ? '' : ` d="${path.d}"`, bounds: path.bounds, dots: path.dots };
        }
    }
}

function polyShape(tag, points, m) {
    let bounds = null;
    const text = points.map(([x, y]) => {
        const [px, py] = apply(m, x, y);
        bounds = include(bounds, px, py);
        return `${num(px)},${num(py)}`;
    }).join(' ');
    return { tag, attributes: ` points="${text}"`, bounds, dots: [] };
}

function paint(state, style, kind, matrix, box) {
    const value = style.getPropertyValue(kind).trim();
    const opacity = Number(style.getPropertyValue(`${kind}-opacity`) || 1);
    if ((value === '') || (value === 'none') || !(opacity > 0)) {
        return null;
    }

    if (value.startsWith('url(')) {
        const server = referenced(value);
        const id = server === null ? null : serverOf(state, server, matrix, box);
        if (id !== null) {
            return { value: `url(#${id})`, opacity };
        }

        const fallback = value.slice(value.indexOf(')') + 1).trim();
        return (fallback === '') || (fallback === 'none') ? null : colorPaint(state, fallback, style, opacity);
    }

    return colorPaint(state, value, style, opacity);
}

function colorPaint(state, value, style, opacity) {
    const parsed = color(state, value.toLowerCase() === 'currentcolor' ? style.color : value);
    return (parsed === null) || !((parsed.a * opacity) > 0) ? null : { value: hex(parsed), opacity: parsed.a * opacity };
}

function paintText(kind, value) {
    return ` ${kind}="${value.value}"${value.opacity < 1 ? ` ${kind}-opacity="${alpha(value.opacity)}"` : ''}`;
}

function strokeAttributes(style, matrix) {
    const factor = style.vectorEffect === 'non-scaling-stroke' ? 1 : Math.sqrt(Math.abs((matrix.a * matrix.d) - (matrix.b * matrix.c)));
    const width = parseFloat(style.strokeWidth) * factor;
    let text = ` stroke-width="${num(width)}"`;
    if (style.strokeLinecap !== 'butt') {
        text += ` stroke-linecap="${style.strokeLinecap}"`;
    }

    if (style.strokeLinejoin !== 'miter') {
        text += ` stroke-linejoin="${style.strokeLinejoin}"`;
    }

    if (style.strokeMiterlimit !== '4') {
        text += ` stroke-miterlimit="${style.strokeMiterlimit}"`;
    }

    const dashes = style.strokeDasharray === 'none' ? [] : style.strokeDasharray.split(/[\s,]+/).map(parseFloat).filter(Number.isFinite);
    if (dashes.some(dash => dash > 0)) {
        text += ` stroke-dasharray="${dashes.map(dash => num(dash * factor)).join(' ')}"`;
        const offset = parseFloat(style.strokeDashoffset);
        if (Number.isFinite(offset) && (offset !== 0)) {
            text += ` stroke-dashoffset="${num(offset * factor)}"`;
        }
    }

    return { attributes: text, width: Number.isFinite(width) ? width : 0 };
}

function color(state, value) {
    if (!value) {
        return null;
    }

    if (!state.colors.has(value)) {
        state.colors.set(value, parseColor(value) ?? probeColor(state, value));
    }

    return state.colors.get(value);
}

function probeColor(state, value) {
    if (!CSS.supports('color', value)) {
        return null;
    }

    const context = canvasContext(state);
    context.clearRect(0, 0, 1, 1);
    context.fillStyle = value;
    context.fillRect(0, 0, 1, 1);
    const data = context.getImageData(0, 0, 1, 1).data;
    return { r: data[0], g: data[1], b: data[2], a: data[3] / 255 };
}

function canvasContext(state) {
    if (state.context === null) {
        const canvas = document.createElement('canvas');
        canvas.width = 1;
        canvas.height = 1;
        state.context = canvas.getContext('2d', { willReadFrequently: true });
    }

    return state.context;
}

function hex(value) {
    return `#${[value.r, value.g, value.b].map(channel => Math.round(clamp(channel, 0, 255)).toString(16).padStart(2, '0')).join('').toUpperCase()}`;
}

function mix(from, to, t) {
    const opacity = from.a + ((to.a - from.a) * t);
    if (opacity <= 0) {
        return { r: 0, g: 0, b: 0, a: 0 };
    }

    const channel = (p, q) => ((p * from.a * (1 - t)) + (q * to.a * t)) / opacity;
    return { r: channel(from.r, to.r), g: channel(from.g, to.g), b: channel(from.b, to.b), a: opacity };
}

function sameColor(first, second) {
    return (hex(first) === hex(second)) && (Math.abs(first.a - second.a) < 0.001);
}

function collapse(text) {
    let result = '';
    let space = false;
    for (const ch of text) {
        if (isSpace(ch.charCodeAt(0))) {
            space = true;
            continue;
        }

        if (space && (result !== '')) {
            result += ' ';
        }

        space = false;
        result += ch;
    }

    return result;
}

function isSpace(code) {
    return (code === 32) || (code === 9) || (code === 10) || (code === 12) || (code === 13);
}

function clamp(value, low, high) {
    return Math.min(high, Math.max(low, value));
}

function open(state) {
    state.parts.push('');
    state.stack.push({ bounds: null });
    return state.parts.length - 1;
}

function close(state, index, attributes, clip, filter) {
    const frame = state.stack.pop();
    if (state.parts.length === index + 1) {
        state.parts.pop();
        return;
    }

    let bounds = filter === null ? frame.bounds : intersection(inflate(frame.bounds, filter.spread), filter.area);
    let text = attributes;
    if (clip !== null) {
        if (clip.always) {
            text += clip.id === null ? '' : ` clip-path="url(#${clip.id})"`;
            bounds = intersection(bounds, clip.rect);
            if (clip.id === null) {
                state.parts.length = index;
                return;
            }
        } else if ((bounds !== null) && !inside(bounds, clip.rect)) {
            text += ` clip-path="url(#${rectClip(state, clip.rect)})"`;
            bounds = intersection(bounds, clip.rect);
        }
    }

    if (text !== '') {
        state.parts[index] = `<g${text}>`;
        state.parts.push('</g>');
    }

    add(state, bounds);
}

function emit(state, markup, bounds) {
    state.parts.push(markup);
    add(state, bounds);
}

function add(state, bounds) {
    if (bounds !== null) {
        const frame = state.stack[state.stack.length - 1];
        frame.bounds = unite(frame.bounds, bounds);
    }
}

function rectOf(rect) {
    return { left: rect.left, top: rect.top, right: rect.right, bottom: rect.bottom };
}

function outputRect(rect, state) {
    return {
        left: (rect.left - state.x) * state.scaleX,
        top: (rect.top - state.y) * state.scaleY,
        right: (rect.right - state.x) * state.scaleX,
        bottom: (rect.bottom - state.y) * state.scaleY,
    };
}

function rectAttributes(rect) {
    return ` x="${num(rect.left)}" y="${num(rect.top)}" width="${num(rect.right - rect.left)}" height="${num(rect.bottom - rect.top)}"`;
}

function insetBox(rect, style, padding) {
    const edge = side => parseFloat(style[`border${side}Width`]) + (padding ? parseFloat(style[`padding${side}`]) : 0);
    return { left: rect.left + edge('Left'), top: rect.top + edge('Top'), right: rect.right - edge('Right'), bottom: rect.bottom - edge('Bottom') };
}

function unite(first, second) {
    if (first === null) {
        return second;
    }

    if (second === null) {
        return first;
    }

    return { left: Math.min(first.left, second.left), top: Math.min(first.top, second.top), right: Math.max(first.right, second.right), bottom: Math.max(first.bottom, second.bottom) };
}

function intersection(first, second) {
    if ((first === null) || (second === null)) {
        return null;
    }

    const result = { left: Math.max(first.left, second.left), top: Math.max(first.top, second.top), right: Math.min(first.right, second.right), bottom: Math.min(first.bottom, second.bottom) };
    return (result.right > result.left) && (result.bottom > result.top) ? result : null;
}

function inside(inner, outer) {
    return (inner.left >= outer.left - 0.5) && (inner.top >= outer.top - 0.5) && (inner.right <= outer.right + 0.5) && (inner.bottom <= outer.bottom + 0.5);
}

function inflate(rect, amount) {
    return (rect === null) || (amount === 0) ? rect : { left: rect.left - amount, top: rect.top - amount, right: rect.right + amount, bottom: rect.bottom + amount };
}

function include(rect, x, y) {
    return rect === null
        ? { left: x, top: y, right: x, bottom: y }
        : { left: Math.min(rect.left, x), top: Math.min(rect.top, y), right: Math.max(rect.right, x), bottom: Math.max(rect.bottom, y) };
}

function transformedRect(box, m) {
    let rect = null;
    for (const [x, y] of [[box.x, box.y], [box.x + box.width, box.y], [box.x, box.y + box.height], [box.x + box.width, box.y + box.height]]) {
        const [px, py] = apply(m, x, y);
        rect = include(rect, px, py);
    }

    return rect;
}

function boxOf(element) {
    try {
        const box = element.getBBox();
        return { x: box.x, y: box.y, width: box.width, height: box.height };
    } catch {
        return null;
    }
}

function validBox(box) {
    return (box !== null) && (box.width > 0) && (box.height > 0);
}

function boxKey(box) {
    return box === null ? '' : `${num(box.x)},${num(box.y)},${num(box.width)},${num(box.height)}`;
}

function boxMatrix(box) {
    return { a: box.width, b: 0, c: 0, d: box.height, e: box.x, f: box.y };
}

function translation(x, y) {
    return { a: 1, b: 0, c: 0, d: 1, e: x, f: y };
}

function screenMatrix(element, state) {
    const ctm = element?.getScreenCTM?.() ?? null;
    if (ctm === null) {
        return null;
    }

    const { scaleX, scaleY } = state;
    return { a: ctm.a * scaleX, b: ctm.b * scaleY, c: ctm.c * scaleX, d: ctm.d * scaleY, e: (ctm.e - state.x) * scaleX, f: (ctm.f - state.y) * scaleY };
}

function ownMatrix(element) {
    return element.transform ? listMatrix(element.transform.baseVal) : IDENTITY;
}

function listMatrix(list) {
    let result = IDENTITY;
    for (let i = 0; i < list.numberOfItems; i++) {
        const m = list.getItem(i).matrix;
        result = multiply(result, { a: m.a, b: m.b, c: m.c, d: m.d, e: m.e, f: m.f });
    }

    return result;
}

function multiply(m, n) {
    return {
        a: (m.a * n.a) + (m.c * n.b),
        b: (m.b * n.a) + (m.d * n.b),
        c: (m.a * n.c) + (m.c * n.d),
        d: (m.b * n.c) + (m.d * n.d),
        e: (m.a * n.e) + (m.c * n.f) + m.e,
        f: (m.b * n.e) + (m.d * n.f) + m.f,
    };
}

function apply(m, x, y) {
    return [(m.a * x) + (m.c * y) + m.e, (m.b * x) + (m.d * y) + m.f];
}

function near(first, second, m) {
    return Math.abs(first - second) <= 1e-9 + (1e-6 * (Math.abs(m.a) + Math.abs(m.b) + Math.abs(m.c) + Math.abs(m.d)));
}

function axisAligned(m) {
    return near(m.b, 0, m) && near(m.c, 0, m);
}

function swapped(m) {
    return near(m.a, 0, m) && near(m.d, 0, m);
}

function similarity(m) {
    return (near(m.a, m.d, m) && near(m.b, -m.c, m)) || (near(m.a, -m.d, m) && near(m.b, m.c, m));
}

function isIdentity(m) {
    return (m.a === 1) && (m.b === 0) && (m.c === 0) && (m.d === 1) && (m.e === 0) && (m.f === 0);
}

function perpendicular(m, x, y) {
    const vx = (m.a * x) + (m.c * y);
    const vy = (m.b * x) + (m.d * y);
    const ux = (m.a * -y) + (m.c * x);
    const uy = (m.b * -y) + (m.d * x);
    return Math.abs((vx * ux) + (vy * uy)) <= 1e-9 * Math.max(1, Math.hypot(vx, vy) * Math.hypot(ux, uy));
}

function matrixKey(m) {
    return [m.a, m.b, m.c, m.d, m.e, m.f].map(value => Math.round(value * 10000)).join(',');
}

function matrixText(m) {
    return `${fine(m.a)} ${fine(m.b)} ${fine(m.c)} ${fine(m.d)} ${num(m.e)} ${num(m.f)}`;
}

function arcCenter(x1, y1, rx, ry, rotation, large, sweep, x2, y2) {
    let radiusX = Math.abs(rx);
    let radiusY = Math.abs(ry);
    if (((x1 === x2) && (y1 === y2)) || (radiusX === 0) || (radiusY === 0)) {
        return null;
    }

    const phi = rotation * Math.PI / 180;
    const cos = Math.cos(phi);
    const sin = Math.sin(phi);
    const dx = (x1 - x2) / 2;
    const dy = (y1 - y2) / 2;
    const px = (cos * dx) + (sin * dy);
    const py = (-sin * dx) + (cos * dy);
    const lambda = ((px * px) / (radiusX * radiusX)) + ((py * py) / (radiusY * radiusY));
    if (lambda > 1) {
        radiusX *= Math.sqrt(lambda);
        radiusY *= Math.sqrt(lambda);
    }

    const numerator = (radiusX * radiusX * radiusY * radiusY) - (radiusX * radiusX * py * py) - (radiusY * radiusY * px * px);
    const denominator = (radiusX * radiusX * py * py) + (radiusY * radiusY * px * px);
    const factor = Math.sqrt(Math.max(0, numerator / denominator)) * (large === sweep ? -1 : 1);
    const centerX = factor * radiusX * py / radiusY;
    const centerY = -factor * radiusY * px / radiusX;
    const angle = (ux, uy, vx, vy) => {
        const value = Math.acos(clamp(((ux * vx) + (uy * vy)) / (Math.hypot(ux, uy) * Math.hypot(vx, vy)), -1, 1));
        return (ux * vy) - (uy * vx) < 0 ? -value : value;
    };
    const theta = angle(1, 0, (px - centerX) / radiusX, (py - centerY) / radiusY);
    let delta = angle((px - centerX) / radiusX, (py - centerY) / radiusY, (-px - centerX) / radiusX, (-py - centerY) / radiusY);
    if (!sweep && (delta > 0)) {
        delta -= 2 * Math.PI;
    } else if (sweep && (delta < 0)) {
        delta += 2 * Math.PI;
    }

    return {
        cx: (cos * centerX) - (sin * centerY) + ((x1 + x2) / 2),
        cy: (sin * centerX) + (cos * centerY) + ((y1 + y2) / 2),
        rx: radiusX,
        ry: radiusY,
        phi,
        theta,
        delta,
    };
}

function arcBounds(bounds, arc, m) {
    const cos = Math.cos(arc.phi);
    const sin = Math.sin(arc.phi);
    const ax = arc.rx * ((m.a * cos) + (m.c * sin));
    const ay = arc.rx * ((m.b * cos) + (m.d * sin));
    const bx = arc.ry * ((m.c * cos) - (m.a * sin));
    const by = arc.ry * ((m.d * cos) - (m.b * sin));
    const [cx, cy] = apply(m, arc.cx, arc.cy);
    const turn = 2 * Math.PI;
    const angles = [arc.theta, arc.theta + arc.delta];
    for (const base of [Math.atan2(bx, ax), Math.atan2(by, ay)]) {
        for (const t of [base, base + Math.PI]) {
            const offset = (((t - arc.theta) % turn) + turn) % turn;
            if (arc.delta >= 0 ? offset <= arc.delta : (offset === 0) || ((offset - turn) >= arc.delta)) {
                angles.push(t);
            }
        }
    }

    let result = bounds;
    for (const t of angles) {
        result = include(result, cx + (ax * Math.cos(t)) + (bx * Math.sin(t)), cy + (ay * Math.cos(t)) + (by * Math.sin(t)));
    }

    return result;
}

function normalizeFamily(name) {
    return name.trim().replace(/^['"]|['"]$/g, '').toLowerCase();
}

async function readDataUrl(url, base, cache) {
    const key = new URL(url, base).href;
    if (!cache.has(key)) {
        cache.set(key, (async () => {
            try {
                const response = await fetch(key, { mode: 'cors', credentials: 'same-origin' });
                if (!response.ok) {
                    return null;
                }

                const blob = await response.blob();
                return await new Promise(resolve => {
                    const reader = new FileReader();
                    reader.onload = () => resolve(reader.result);
                    reader.onerror = () => resolve(null);
                    reader.readAsDataURL(blob);
                });
            } catch {
                return null;
            }
        })());
    }

    return cache.get(key);
}

async function fontFaceRules() {
    const result = [];
    const visit = (rules, base) => {
        for (const rule of rules) {
            if (rule instanceof CSSFontFaceRule) {
                result.push({ rule, base });
            } else if (rule instanceof CSSImportRule) {
                try {
                    if (rule.styleSheet) {
                        visit(rule.styleSheet.cssRules, rule.styleSheet.href ?? base);
                    }
                } catch {
                }
            } else if (rule.cssRules) {
                visit(rule.cssRules, base);
            }
        }
    };
    for (const sheet of document.styleSheets) {
        const base = sheet.href ?? document.baseURI;
        let rules = null;
        try {
            rules = sheet.cssRules;
        } catch {
            rules = null;
        }

        if (rules) {
            visit(rules, base);
            continue;
        }

        if (!sheet.href) {
            continue;
        }

        try {
            const response = await fetch(sheet.href, { mode: 'cors' });
            if (response.ok) {
                const parsed = new CSSStyleSheet();
                parsed.replaceSync((await response.text()).replace(/@import[^;]*;/g, ''));
                visit(parsed.cssRules, sheet.href);
            }
        } catch {
        }
    }

    return result;
}

async function embedFonts(families, cache) {
    if (families.size === 0) {
        return '';
    }

    const ranges = value => (value || 'U+0-10FFFF').replace(/\s+/g, '').toLowerCase();
    const loaded = new Set();
    for (const face of document.fonts ?? []) {
        if (face.status === 'loaded') {
            loaded.add(`${normalizeFamily(face.family)}|${ranges(face.unicodeRange)}`);
        }
    }

    const faces = [];
    for (const { rule, base } of await fontFaceRules()) {
        const family = rule.style.getPropertyValue('font-family');
        const range = rule.style.getPropertyValue('unicode-range');
        if (!families.has(normalizeFamily(family)) || !loaded.has(`${normalizeFamily(family)}|${ranges(range)}`)) {
            continue;
        }

        const sources = [...rule.style.getPropertyValue('src').matchAll(/url\(\s*(['"]?)(.*?)\1\s*\)\s*(?:format\(\s*(['"]?)(.*?)\3\s*\))?/g)]
            .map(match => ({ url: match[2], format: match[4] ?? '' }));
        const source = sources.find(x => x.format === 'woff2') ?? sources[0];
        const data = source ? await readDataUrl(source.url, base, cache) : null;
        if (!data) {
            continue;
        }

        const descriptors = ['font-weight', 'font-style', 'font-stretch', 'unicode-range']
            .map(name => [name, rule.style.getPropertyValue(name)])
            .filter(([, value]) => value)
            .map(([name, value]) => `${name}:${value};`)
            .join('');
        faces.push(`@font-face{font-family:${family};src:url(${data})${source.format ? ` format("${source.format}")` : ''};${descriptors}}`);
    }

    return faces.join('');
}

async function rasterize(text, width, height, options) {
    const scale = options.scale > 0 ? options.scale : 1;
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(width * scale));
    canvas.height = Math.max(1, Math.round(height * scale));
    const context = canvas.getContext('2d');
    if (!context || (canvas.width !== Math.max(1, Math.round(width * scale))) || (canvas.height !== Math.max(1, Math.round(height * scale)))) {
        return { tooLarge: true };
    }

    if (!canDrawAt(context, canvas.width - 1, canvas.height - 1)) {
        return { tooLarge: true };
    }

    const url = URL.createObjectURL(new Blob([text], { type: 'image/svg+xml' }));
    try {
        const image = new Image();
        image.src = url;
        await image.decode();
        context.drawImage(image, 0, 0, canvas.width, canvas.height);
    } finally {
        URL.revokeObjectURL(url);
    }

    const blob = await new Promise(resolve => canvas.toBlob(resolve, `image/${options.format}`, options.quality));
    return blob ? { blob } : { tooLarge: true };
}
