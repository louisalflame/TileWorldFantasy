'use strict';

// Matches ResourceKind in WorldResources.cs. Colour denotes kind at every depth.
const resourceTypes = [
    ['鐵礦','#ff786e'], ['銅礦','#ffa35a'], ['錫礦','#69d7ff'], ['金礦','#ffdc50'],
    ['銀礦','#e1ecff'], ['煤礦','#a99aff'], ['石油','#4891ff'], ['岩鹽','#f49adc'],
    ['硫磺','#cef164'], ['寶石','#42efbb']
].map(([name, color]) => ({name, color, rgb: color.slice(1).match(/../g).map(c => parseInt(c,16))}));
const depositSizes = ['小','中','大'], grades = ['貧瘠','普通','豐富'], depths = ['露天','淺層','深層'];
let resourceKind = -1, resourceDepth = -1, resourceDomain = -1, selectedDeposit = null;

function resourceDot(type) {
    const dot = document.createElement('i');
    dot.style.background = type.color;
    return dot;
}
function resourceButton(text, click) {
    const button = document.createElement('button');
    button.type = 'button';
    button.textContent = text;
    button.onclick = click;
    return button;
}

const resourceChecks = resourceTypes.map((type, k) => {
    const label = document.createElement('label'), box = document.createElement('input');
    box.type = 'checkbox';
    box.oninput = () => {
        const mask = $('resourceMask').valueAsNumber;
        $('resourceMask').value = box.checked ? mask | (1 << k) : mask & ~(1 << k);
        syncResourceChecks();
    };
    label.append(box, resourceDot(type), type.name);
    $('resourceChecks').append(label);
    return box;
});
function syncResourceChecks() {
    resourceChecks.forEach((box, k) => box.checked = !!($('resourceMask').valueAsNumber & (1 << k)));
    $('resourceCount').textContent = resourceChecks.filter(box => box.checked).length + ' / 10';
}

for (const [i, name] of ['全部', '陸地', '海床'].entries()) {
    $('resourceDomain').append(resourceButton(name, () => {
        resourceDomain = i - 1;
        if (resourceDomain === 1 && resourceDepth === 0) resourceDepth = -1;
        if (resourceKind >= 0 && !world.deposits.some(matchesResource)) resourceKind = -1;
        chooseDeposit(null);
    }));
}
for (const [i, name] of ['全層', ...depths].entries()) {
    $('depthFilter').append(resourceButton(name, () => {
        resourceDepth = i - 1;
        chooseDeposit(null);
    }));
}
const resourceRows = resourceTypes.map((type, k) => {
    const button = resourceButton(type.name, () => {
        resourceKind = resourceKind === k ? -1 : k;
        chooseDeposit(null);
    });
    button.prepend(resourceDot(type));
    button.append(document.createElement('span'));
    $('resourceList').append(button);
    return button;
});
$('clearResources').onclick = () => {
    resourceKind = resourceDepth = resourceDomain = -1;
    chooseDeposit(null);
};

function summarizeResources() {
    resourceDepth = resourceKind = resourceDomain = -1;
    selectedDeposit = null;
    // Stable numbering by type, independent of the depth filter.
    const counts = resourceTypes.map(() => 0);
    world.deposits.forEach(d => d.name = resourceTypes[d.kind].name + ' ' + (++counts[d.kind]));
    world.deposits.sort((a,b) => b.depth - a.depth);
    world.resourceHits = new Int32Array(world.width * world.height);
    $('depositPicker').open = false;
    showResourceReport();
}

function resetResourceSelection() {
    if (resourceDepth === -1 && resourceKind === -1 && resourceDomain === -1 && !selectedDeposit) return;
    resourceDepth = resourceKind = resourceDomain = -1;
    selectedDeposit = null;
    showResourceReport();
}

function placeResourceSummary() {
    if (basinMobile.matches && selectedDeposit) document.querySelector('aside').before($('resourceSummary'));
    else $('resourceReport').prepend($('resourceSummary'));
}
basinMobile.addEventListener('change', placeResourceSummary);

function chooseDeposit(deposit, locate = false) {
    selectedDeposit = deposit;
    selectLayer('resources');
    showResourceReport();
    $('panels').scrollTop = 0;
    if (locate) locateSample(deposit.index);
    else if (basinMobile.matches) window.scrollTo(0, 0);
}

function matchesLocation(d) {
    return (resourceDomain < 0 || resourceDomain === Number(world.forms[d.index] !== 0)) &&
        (resourceDepth < 0 || resourceDepth === d.depth);
}
function matchesResource(d) {
    return (resourceKind < 0 || d.kind === resourceKind) && matchesLocation(d);
}

function depositInfo(d) {
    return depositSizes[d.size] + '型 · ' + grades[d.richness] + ' · ' + depths[d.depth];
}

function showResourceReport() {
    placeResourceSummary();
    const counts = resourceTypes.map(() => 0);
    for (const d of world.deposits)
        if (matchesLocation(d)) counts[d.kind]++;
    const matches = world.deposits.filter(matchesResource);
    const focus = selectedDeposit;
    $('clearResources').hidden = !focus && resourceKind < 0 && resourceDepth < 0 && resourceDomain < 0;
    $('resourceTitle').textContent = focus ? focus.name :
        (resourceTypes[resourceKind]?.name ?? '地底資源') + ' · ' + matches.length + ' 處';
    const details = $('resourceDetails');
    details.replaceChildren();
    if (focus) {
        const title = document.createElement('strong');
        title.append(resourceDot(resourceTypes[focus.kind]), depositInfo(focus));
        const floor = world.forms[focus.index];
        const location = floor ? floorNames[floor] : terrainTypes[world.zones[focus.index]].name;
        const locate = resourceButton('定位', () => locateSample(focus.index));
        details.append(title, locate, location + ' · ' + landArea(focus.cells.length) + ' km²');
        if (floor) {
            const sea = document.createElement('small');
            sea.textContent = '板塊 ' + (world.ids[focus.index] + 1) + ' · 水深 ' + format(-world.elevation[focus.index]) + ' m';
            details.append(sea);
        }
    }
    Array.from($('resourceDomain').children).forEach((b,i) => b.setAttribute('aria-pressed', i-1 === resourceDomain));
    $('depthFilter').children[1].disabled = resourceDomain === 1;
    Array.from($('depthFilter').children).forEach((b,i) => b.setAttribute('aria-pressed', i-1 === resourceDepth));
    resourceRows.forEach((b,k) => {
        b.lastChild.textContent = counts[k];
        b.disabled = !counts[k] && k !== resourceKind;
        b.setAttribute('aria-pressed', k === resourceKind);
    });
    $('resourceHint').textContent = !world.deposits.length ? '沒有礦藏，請檢查生成設定的密度與種類。'
        : !matches.length ? '此深度沒有符合的礦藏。'
        : resourceDomain === 1 ? '海床礦藏的淺層與深層從海床算起。點礦藏可查看當地水深。'
        : resourceKind < 0 ? '點種類篩選，或直接點地圖上的礦藏。各層重疊時優先顯示較淺一層。'
        : '點地圖或展開清單查看每處礦藏。';
    $('depositPicker').hidden = resourceKind < 0 || !matches.length;
    const list = $('depositList');
    list.replaceChildren();
    if (resourceKind < 0) return;
    for (const d of matches.sort((a,b) => b.cells.length - a.cells.length)) {
        const button = resourceButton(d.name, () => chooseDeposit(d, true));
        const info = document.createElement('span');
        info.textContent = depositInfo(d);
        button.append(info);
        button.setAttribute('aria-pressed', d === focus);
        list.append(button);
    }
}

function paintResources(ctx, image) {
    const {width, height, elevation:z, biome, deposits, resourceHits:hits} = world;
    const pixels = image.data;
    hits.fill(0);
    // Layer deep to shallow, then bring the selected deposit to the front.
    deposits.forEach((d,j) => {
        if (matchesResource(d)) for (const i of d.cells) hits[i] = j + 1;
    });
    if (selectedDeposit) {
        const id = deposits.indexOf(selectedDeposit) + 1;
        for (const i of selectedDeposit.cells) hits[i] = id;
    }
    for (let x = 0; x < width; x++) {
        for (let y = 0; y < height; y++) {
            const i = x * height + y, dst = ((height - y - 1) * width + x) * 4;
            const inside = x && y && x < width-1 && y < height-1;
            const slope = inside ? z[i+height] - z[i-height] + z[i-1] - z[i+1] : 0;
            const shade = slope / (300 + Math.abs(slope));
            const d = deposits[hits[i]-1];
            if (d) {
                const color = resourceTypes[d.kind].rgb;
                const edge = inside && (hits[i] !== hits[i-1] || hits[i] !== hits[i+1] ||
                    hits[i] !== hits[i-height] || hits[i] !== hits[i+height]);
                const light = (selectedDeposit && selectedDeposit !== d ? 0.25 : 1) * (1 + 0.15 * shade);
                for (let c = 0; c < 3; c++) pixels[dst+c] = (color[c] + (edge ? 22 : 0)) * light;
            } else if (biome[i] < 2) {
                const light = biome[i] === 1 ? 1.6 : 1 + 0.2 * shade + clamp(z[i]/12000,-0.48,0);
                pixels[dst] = 13 * light;
                pixels[dst+1] = 45 * light;
                pixels[dst+2] = 66 * light;
            } else {
                const light = 44 + 31 * shade + Math.min(25,z[i]/150) - 13 * Math.min(1,world.river[i]);
                pixels[dst] = light;
                pixels[dst+1] = light + 13;
                pixels[dst+2] = light + 18;
            }
            pixels[dst+3] = 255;
        }
    }
    ctx.putImageData(image,0,0);
    const legend = $('legend');
    legend.replaceChildren();
    const visible = new Set(deposits.filter(matchesResource).map(d => d.kind));
    resourceTypes.forEach((type,k) => {
        if (!visible.has(k)) return;
        const item = document.createElement('span');
        item.append(resourceDot(type), type.name);
        legend.append(item);
    });
}

function resourceAt(event) {
    const i = mapCell(event);
    if (i < 0) return null;
    const {resourceHits:hits, deposits, width, height} = world;
    if (hits[i]) return deposits[hits[i]-1];
    // A small hit tolerance for thin veins at overview scale. Never widen the drawing.
    const radius = Math.min(16,(event.pointerType === 'touch' ? 8 : 3) * width / displayWidth);
    const x = Math.floor(i/height), y = i%height, r = Math.ceil(radius);
    let best = radius * radius, nearest = null;
    for (let a = Math.max(0,x-r); a <= Math.min(width-1,x+r); a++)
    for (let b = Math.max(0,y-r); b <= Math.min(height-1,y+r); b++) {
        const hit = hits[a*height+b], dist = (a-x)**2 + (b-y)**2;
        if (hit && dist <= best) { best = dist; nearest = deposits[hit-1]; }
    }
    return nearest;
}
function resourceHint() {
    return world?.deposits.length ? '點礦藏查看規模、豐富度與深度 · 點空白取消選取' : '目前沒有礦藏';
}
function inspectResource(event) {
    const d = resourceAt(event);
    const floor = d && world.forms[d.index];
    $('inspect').textContent = d ? d.name + '　' + depositInfo(d) + (floor ? ' · ' + floorNames[floor] : '') : resourceHint();
}
function pickResource(event) {
    const d = resourceAt(event);
    if (d || selectedDeposit) chooseDeposit(d === selectedDeposit ? null : d);
}
