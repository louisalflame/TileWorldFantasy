'use strict';

// Stable IDs in TileWorld.Core.SeafloorForm. Depth is always measured
// from the local water surface, including lakes above or below sea level.
const floorNames = ['陸地','大陸棚','大陸坡','深海平原','海底丘陵','海山','海底峽谷','洋脊','海溝'];
const depthStops = [[0,'b5f6e0'],[200,'60dfd1'],[1000,'1aa5c6'],[2000,'1c72a9'],
    [3000,'20528f'],[4000,'23336b'],[5000,'281e50'],[6000,'1b1036'],[9000,'0a051a']];
const depthColors = ramp(depthStops);
let selectedForm = 0;

function summarizeDepth() {
    selectedForm = 0;
    $('depthInfo').hidden = false;
    const {width, height, elevation, lake, catchment, forms} = world;
    const counts = new Float64Array(floorNames.length);
    let sea = 0, lakes = 0, seaSum = 0, lakeSum = 0, seaMax = 0, lakeMax = 0;
    for (let x = 0; x < width; x++)
    for (let y = 0; y < height; y++) {
        const i = x * height + y;
        if (catchment[i]) {
            if (lake[i] > 0) {
                lakes++;
                lakeSum += lake[i];
                lakeMax = Math.max(lakeMax, lake[i]);
            }
            continue;
        }
        // Edge samples cover half a cell along each boundary axis.
        const weight = (x === 0 || x === width - 1 ? 0.5 : 1) * (y === 0 || y === height - 1 ? 0.5 : 1);
        sea += weight;
        seaSum -= weight * elevation[i];
        seaMax = Math.max(seaMax, -elevation[i]);
        counts[forms[i]] += weight;
    }
    $('seaMean').textContent = sea ? format(seaSum / sea) + ' m' : '—';
    $('seaMax').textContent = sea ? format(seaMax) + ' m' : '—';
    $('lakeMean').textContent = lakes ? (lakeSum / lakes).toFixed(1) + ' m' : '—';
    $('lakeMax').textContent = lakes ? lakeMax.toFixed(1) + ' m' : '—';
    const list = $('formList');
    list.replaceChildren();
    for (let id = 1; id < counts.length; id++) {
        if (!counts[id]) continue;
        const b = document.createElement('button'), share = document.createElement('span');
        b.type = 'button';
        b.dataset.id = id;
        const percent = 100 * counts[id] / sea;
        share.textContent = percent < 0.1 ? '<0.1%' : percent.toFixed(1) + '%';
        b.append(floorNames[id], share);
        list.append(b);
    }
}

function paintElevation(ctx, image) {
    const {width, height, elevation, lake, catchment, forms, river} = world;
    const pixels = image.data;
    for (let x = 0; x < width; x++)
    for (let y = 0; y < height; y++) {
        const i = x * height + y, dest = 4 * ((height - 1 - y) * width + x);
        const dry = catchment[i] && !lake[i];
        const value = dry ? elevation[i] : lake[i] || -elevation[i];
        const colors = dry ? ramps.elevation : depthColors;
        const idx = 3 * (12000 + clamp(Math.round(value), 0, 12000));
        let shade = 1;
        if (x && y && x < width - 1 && y < height - 1) {
            const slope = elevation[i + height] - elevation[i - height] + elevation[i - 1] - elevation[i + 1];
            shade += (dry ? 0.65 : 0.52) * slope / ((dry ? 230 : 150) + Math.abs(slope));
        }
        const stream = dry && river[i] > 0 ? 0.64 + 0.36 * river[i] : 0;
        for (let c = 0; c < 3; c++) {
            let color = colors[idx + c] * shade;
            if (stream) color += ([69,177,224][c] - color) * stream;
            if (selectedForm) color = forms[i] === selectedForm ? [255,196,83][c] : color * 0.36;
            pixels[dest+c] = color;
        }
        pixels[dest+3] = 255;
    }
    ctx.putImageData(image, 0, 0);
    if (selectedForm) return $('legend').replaceChildren('金色 · ' + floorNames[selectedForm]);

    // Separate scales keep above-sea-level lakes on the water-depth scale.
    function scale(label, stops, ticks) {
        const key = document.createElement('section'), bar = document.createElement('div');
        const labels = document.createElement('span');
        const position = v => {
            const j = ticks.findIndex(t => t >= v);
            return j === 0 ? 0 : 100 * (j - 1 + (v - ticks[j-1]) / (ticks[j] - ticks[j-1])) / (ticks.length - 1);
        };
        bar.style.background = 'linear-gradient(to right,' + stops.map(([v,c]) =>
            '#' + c + ' ' + position(v) + '%').join(',') + ')';
        for (const v of ticks) {
            const tick = document.createElement('span');
            tick.textContent = v < 1000 ? v : v / 1000 + 'k';
            labels.append(tick);
        }
        key.append(label, bar, labels);
        return key;
    }
    $('legend').replaceChildren(scale('海拔 · m', palettes.elevation, [0,600,2000,4000,6000]),
        scale('水深 · m', depthStops, [0,200,1000,3000,5000,9000]));
}

function inspectDepth(i) {
    const {catchment, forms, lake, elevation, original} = world;
    const z = elevation[i];
    $('inspect').textContent = !catchment[i]
        ? floorNames[forms[i]] + '　水深 ' + (-z).toFixed(1) + ' m　海床高程 ' +
            format(z) + ' m　原始高程 ' + format(original[i]) + ' m'
        : lake[i] ? '湖泊　水深 ' + lake[i].toFixed(1) + ' m　湖面 ' + format(z + lake[i]) + ' m　湖床 ' +
            format(z) + ' m' : '陸地　海拔 ' + format(z) + ' m　年均氣溫 ' + world.temperature[i].toFixed(1) + ' °C';
}

function syncDepthSelection() {
    const active = layer === 'elevation';
    if (!active) selectedForm = 0;
    $('viewDepth').hidden = active;
    $('allForms').hidden = !selectedForm;
    for (const b of $('formList').children)
        b.setAttribute('aria-pressed', Number(b.dataset.id) === selectedForm);
}

function viewDepth(id) {
    selectedForm = selectedForm === id ? 0 : id;
    selectLayer('elevation');
    if (window.matchMedia('(max-width:800px)').matches) window.scrollTo(0, 0);
}
$('formList').onclick = event => {
    const b = event.target.closest('button');
    if (b) viewDepth(Number(b.dataset.id));
};
$('viewDepth').onclick = $('allForms').onclick = () => viewDepth(0);
