'use strict';

// TileWorld.Core.AquaticHabitat order. River segments coexist with land biomes.
const aquaticTypes = [
    ['陸地','35434a','河流按河長，其餘各組按面積計算。淺海與深海分開統計。'],
    ['急流','f4faff','沿河往下游約 10 km，平均每公里下降至少 8 m 的河段。'],
    ['平原河流','64deff','坡降較緩的可見河段，也可能出現在高原或山谷。'],
    ['河口','ff9454','河流入海處及相連的沿岸低地。流量越大、泥沙越多，河口帶通常越寬。'],
    ['湖岸','82efb5','淡水湖靠岸的一圈水面，以及水深不超過 10 m 的淺水區。'],
    ['深水湖','498bff','離岸且水深超過 10 m 的淡水湖區。'],
    ['鹽湖','dea2ff','無出流、蒸發需求明顯高於降雨的湖泊。依全湖水分收支推估，未模擬鹽度。'],
    ['珊瑚礁','ff897a','年均氣溫 20～32 °C、水深 1～30 m，避開河口及海草床。以氣溫推估，未模擬水溫。'],
    ['淺海','259fa5','水深不超過 200 m，未歸入其他淺海棲地的海域。'],
    ['海草床','9ad969','水深 1～25 m、年均氣溫 12～32 °C，遠離河口的平緩海床。以氣溫和坡度推估。'],
    ['海藻森林','148252','水深 1～35 m、年均氣溫 2 至未滿 20 °C，遠離河口。以海床起伏推估岩質棲地。'],
    ['深海平原','204870','水深至少 3,000 m 的一般深海區，包含未單獨分類的海底丘陵和洋脊。'],
    ['深海斜坡','397bb6','大陸坡及水深超過 200 m、未滿 3,000 m 的一般深海區。'],
    ['海山','77c4df','從周圍深海床隆起的獨立山體或成串海山。'],
    ['海底峽谷','9a8de7','從河口外海沿海床向下延伸、水深超過 200 m 的峽谷。'],
    ['海溝','281955','板塊作用下陷形成的狹長深海棲地。'],
    ['海底火山','b27af4','活躍或休眠火山的水下山體，水深超過 200 m。包含火山島的深水坡面。'],
    ['深海熱泉','ffe464','水深超過 200 m 的洋脊或活火山附近。面積代表推估的熱泉影響區。'],
    ['岩礁','c9bad9','岸坡每公里抬升至少 18 m，推估為岩礁。沿岩石平台延伸，遇陡坡收窄。'],
    ['沙灘','ffdf8b','由平緩海岸向內陸延伸，沉積較多處更寬。面積代表沙岸影響範圍。'],
    ['礫石灘','c08968','岸坡每公里抬升 9 至未滿 18 m，沉積厚度不足 0.5 m，推估為礫石灘。'],
    ['泥灘','acaa6b','岸坡每公里抬升不超過 3 m，且有明顯沉積或靠近入海口，推估為泥灘。'],
    ['紅樹林','16d590','沿海緩坡林地，年均溫 ≥ 19 °C、土壤濕度 ≥ 55、海拔 ≤ 18 m。補水越多，林帶通常越寬。']
].map(([name,hex,note]) => ({name, hex:'#' + hex, note, rgb:hex.match(/../g).map(c => parseInt(c,16))}));
// CoastalHabitat and AquaticHabitat share the estuary legend entry.
const coastalIds = [0, 18, 19, 3, 20, 21, 22];
const coastType = i => aquaticTypes[coastalIds[world.coasts[i]]];
let aquaticMode = false, focusAquatic = 0;

function summarizeAquatic() {
    const {habitats, coasts, width, height, receiver, settings} = world;
    $('waterMode').disabled = false;
    const dx = settings.widthKm / (width - 1), dy = settings.heightKm / (height - 1);
    const measures = new Float64Array(aquaticTypes.length);
    for (let x = 0; x < width; x++)
    for (let y = 0; y < height; y++) {
        const i = x * height + y, id = habitats[i];
        if (coasts[i]) measures[coastalIds[coasts[i]]] += dx * dy;
        // The mouth cell belongs to the estuary area, not the river length.
        if (!id || id === 3) continue;
        if (id <= 2) {
            const j = receiver[i];
            measures[id] += Math.hypot((Math.floor(j / height) - x) * dx, (j % height - y) * dy);
        } else {
            measures[id] += dx * dy * (x && x < width - 1 ? 1 : 0.5) * (y && y < height - 1 ? 1 : 0.5);
        }
    }
    if (!measures[focusAquatic]) focusAquatic = 0;
    const list = $('aquaticList');
    list.replaceChildren();
    for (const [label, ids, unit] of [
        ['河流',[1,2],'km'], ['湖泊',[4,5,6],'km²'],
        ['海岸與河口',[18,19,20,21,22,3],'km²'],
        ['淺海',[8,7,9,10],'km²'], ['深海',[11,12,13,14,15,16,17],'km²']
    ]) {
        const total = ids.reduce((n, id) => n + measures[id], 0);
        const group = habitatGroup(list, label, format(total) + ' ' + unit);
        for (const id of ids) {
            const type = aquaticTypes[id];
            habitatButton(group, id, type, measures[id], total,
                type.name + ' · ' + format(measures[id]) + ' ' + unit + '\n' + type.note);
        }
    }
}

function syncAquaticSelection() {
    const active = aquaticMode;
    if (active !== $('landEcology').hidden && !$('ecology').hidden) $('panels').scrollTop = 0;
    $('landMode').setAttribute('aria-pressed', !active);
    $('waterMode').setAttribute('aria-pressed', active);
    $('landEcology').hidden = active;
    $('aquaticStats').hidden = !active;
    const focus = layer === 'biome' && aquaticMode ? focusAquatic : 0;
    for (const button of $('aquaticList').querySelectorAll('button'))
        button.setAttribute('aria-pressed', Number(button.dataset.id) === focus);
    $('aquaticNote').textContent = aquaticTypes[focus].note;
}

function showHabitats(water, id = 0) {
    if (!world) return;
    aquaticMode = water;
    focusAquatic = water ? id : 0;
    focusBiome = water ? 0 : id;
    selectLayer('biome');
    if (window.matchMedia('(max-width:800px)').matches) window.scrollTo(0, 0);
}
$('landMode').onclick = () => showHabitats(false);
$('waterMode').onclick = $('allAquatic').onclick = () => showHabitats(true);
$('aquaticList').onclick = event => {
    const button = event.target.closest('button');
    if (!button) return;
    const id = Number(button.dataset.id);
    showHabitats(true, layer === 'biome' && focusAquatic === id ? 0 : id);
};

function paintAquatic(ctx, image) {
    const {width, height, habitats, coasts, elevation, receiver} = world;
    const pixels = image.data, focus = focusAquatic;
    // Give dark offshore colors enough contrast without widening their masks.
    const focusGain = focus ? Math.max(1.4, 220 / Math.max(...aquaticTypes[focus].rgb)) : 1;
    const rivers = [[],[],[]];
    for (let x = 0; x < width; x++)
    for (let y = 0; y < height; y++) {
        const i = x * height + y, dst = ((height - 1 - y) * width + x) * 4;
        const id = habitats[i];
        const stream = id > 0 && id <= 2;
        if (stream) rivers[id].push(i);
        const surface = coasts[i] ? coastalIds[coasts[i]] : stream ? 0 : id;
        const rgb = aquaticTypes[surface].rgb;
        let light = 1;
        if (x && y && x < width - 1 && y < height - 1) {
            const slope = elevation[i+height] - elevation[i-height] + elevation[i-1] - elevation[i+1];
            light += (id >= 4 ? 0.22 : 0.52) * slope / (200 + Math.abs(slope));
        }
        const dim = focus && surface !== focus;
        for (let c = 0; c < 3; c++) {
            const color = rgb[c] * light;
            pixels[dst+c] = dim ? color * 0.22 + [6,13,19][c] : color * focusGain;
        }
        pixels[dst+3] = 255;
    }
    ctx.putImageData(image,0,0);
    ctx.lineCap = 'round';
    for (const id of [2,1]) {
        if (focus && focus !== id) continue;
        ctx.strokeStyle = aquaticTypes[id].hex;
        ctx.lineWidth = 1.45;
        ctx.beginPath();
        for (const i of rivers[id]) {
            const j = receiver[i], x = Math.floor(i / height) + 0.5, y = height - 0.5 - i % height;
            ctx.moveTo(x,y);
            ctx.lineTo(Math.floor(j / height) + 0.5, height - 0.5 - j % height);
        }
        ctx.stroke();
    }
    $('legend').textContent = focus ? '凸顯 · ' + aquaticTypes[focus].name
        : '水域生態 · 橘色為河口帶';
}

function inspectAquatic(u, v, x, y) {
    const {width, height, habitats} = world;
    let index = x * height + y, best = Infinity;
    // Inspect the actual belt cell before snapping to nearby river lines.
    if (world.coasts[index] || (focusAquatic && focusAquatic > 2)) return describeHabitat(index);
    const radius = Math.ceil(Math.max(1, 2 * width / displayWidth));
    for (let a = Math.max(0,x-radius); a <= Math.min(width-1,x+radius); a++)
    for (let b = Math.max(0,y-radius); b <= Math.min(height-1,y+radius); b++) {
        const i = a * height + b, id = habitats[i];
        if (!id || id > 2 || (focusAquatic && focusAquatic !== id)) continue;
        const distance = Math.hypot(a + 0.5 - u * width, b + 0.5 - v * height);
        if (distance <= radius && distance < best) { best = distance; index = i; }
    }
    describeHabitat(index);
}

function describeHabitat(i) {
    const {habitats, lake, elevation, flow, temperature} = world;
    const id = habitats[i];
    const coast = world.coasts[i] ? coastType(i).name + '（推估）' : '';
    const habitat = aquaticTypes[id].name + ([6,7,9,10].includes(id) ? '（推估）' : '');
    const name = coast && id !== 3 ? (id ? habitat + ' · ' + coast : coast) : habitat;
    const detail = !id ? '海拔 ' + format(elevation[i]) + ' m'
        : id <= 3 ? '年均流量 ' + flowLabel(flow[i]) + '　海拔 ' + format(elevation[i]) + ' m'
        : id <= 6 ? (flow[i] ? '外流湖' : '內流湖') + '　水深 ' + lake[i].toFixed(1) +
            ' m　湖面 ' + format(elevation[i] + lake[i]) + ' m　湖床 ' + format(elevation[i]) + ' m'
        : '水深 ' + (-elevation[i]).toFixed(1) + ' m';
    $('inspect').textContent = name + '　' + detail + '　年均氣溫 ' + temperature[i].toFixed(1) + ' °C';
}
