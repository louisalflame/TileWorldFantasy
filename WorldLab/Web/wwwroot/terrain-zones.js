'use strict';

// TileWorld.Core.TerrainZone order. The map draws water with its usual palette.
const terrainTypes = [
    ['水域','163c54',''],
    ['平原','91cf83','地勢較低、起伏平緩，平坦的河谷也可能連成一片平原。'],
    ['丘陵','e4bc65','坡地和低矮山丘交錯，起伏介於平原和山地之間。'],
    ['山地','d77a56','附近高低差大，或有明顯高出周圍的山峰。'],
    ['高原','bc9fe6','平均海拔較高，地面比附近的山地平緩。'],
    ['盆地','54d5c5','多個方向有較高地勢環繞的低地，可能有河流流出。']
].map(([name, hex, note]) => ({name, note, hex:'#' + hex, rgb:hex.match(/../g).map(v => parseInt(v, 16))}));

let zoneFocus = 0, zoneSelection = null;

// Trace only the clicked region. Four shared sides match the landmass rule.
function traceTerrain(map, start) {
    const {zones, width, height, elevation, temperature, rainfall, biome} = map;
    const type = zones[start];
    if (!type) return null;
    const mask = new Uint8Array(zones.length), queue = [start];
    const cover = new Uint32Array(biomes.length);
    mask[start] = 1;
    let altitude = 0, heat = 0, rain = 0;
    function visit(j) {
        if (!mask[j] && zones[j] === type) {
            mask[j] = 1;
            queue.push(j);
        }
    }
    for (const i of queue) {
        altitude += elevation[i];
        heat += temperature[i];
        rain += rainfall[i];
        cover[biome[i]]++;
        const x = Math.floor(i / height), y = i % height;
        if (x > 0) visit(i - height);
        if (x + 1 < width) visit(i + height);
        if (y > 0) visit(i - 1);
        if (y + 1 < height) visit(i + 1);
    }
    const count = queue.length;
    return {mask, count, cover, altitude:altitude / count, heat:heat / count, rain:rain / count};
}

function summarizeTerrain() {
    const counts = new Uint32Array(terrainTypes.length);
    for (const type of world.zones) counts[type]++;
    const total = world.zones.length - counts[0];
    const list = $('zoneList');
    list.replaceChildren();
    for (let id = 1; id < terrainTypes.length; id++) {
        const type = terrainTypes[id], button = document.createElement('button');
        button.type = 'button';
        button.className = 'landColumns';
        button.title = type.note;
        button.disabled = !counts[id];
        const name = document.createElement('span'), dot = document.createElement('i');
        dot.style.background = type.hex;
        name.append(dot, type.name);
        const area = document.createElement('span'), share = document.createElement('span');
        area.textContent = landArea(counts[id]);
        share.textContent = habitatPercent(counts[id], total);
        button.append(name, area, share);
        button.onclick = () => {
            selectTerrain(!zoneSelection && zoneFocus === id ? 0 : id);
            if (basinMobile.matches) window.scrollTo(0, 0);
        };
        list.append(button);
    }
    resetTerrainSelection();
}

function placeZoneSummary() {
    if (basinMobile.matches && zoneFocus) document.querySelector('aside').before($('zoneSummary'));
    else $('terrainReport').prepend($('zoneSummary'));
}
basinMobile.addEventListener('change', placeZoneSummary);

function showTerrainDetails() {
    placeZoneSummary();
    const details = $('zoneDetails');
    details.replaceChildren();
    $('clearZone').hidden = !zoneFocus;
    Array.from($('zoneList').children).forEach((button, i) =>
        button.setAttribute('aria-pressed', !zoneSelection && i + 1 === zoneFocus));
    const type = terrainTypes[zoneFocus];
    $('zoneTitle').textContent = !zoneFocus ? '地形分區' :
        (zoneSelection ? type.name + ' · ' + landArea(zoneSelection.count) + ' km²' : '所有' + type.name);
    if (!zoneFocus) return;
    if (!zoneSelection) {
        details.textContent = type.note;
        return;
    }
    const {altitude, heat, rain, cover, count} = zoneSelection;
    const row = (label, value, color) => {
        const line = document.createElement('div'), stat = document.createElement('span');
        if (color) {
            const dot = document.createElement('i');
            dot.style.background = color;
            line.append(dot);
        }
        stat.textContent = value;
        line.append(label, stat);
        details.append(line);
    };
    row('平均海拔', format(altitude) + ' m');
    row('年均氣溫', heat.toFixed(1) + ' °C');
    row('年降雨量', format(rain) + ' mm');
    const top = Array.from(cover.keys()).filter(id => cover[id])
        .sort((a,b) => cover[b] - cover[a] || a - b).slice(0, 3);
    for (const id of top) row(biomes[id].name, habitatPercent(cover[id], count), biomes[id].hex);
}

function resetTerrainSelection() {
    zoneSelection = null;
    zoneFocus = 0;
    showTerrainDetails();
}

function selectTerrain(id, selection = null) {
    zoneFocus = id;
    zoneSelection = selection;
    selectLayer('zones');
    showTerrainDetails();
    $('panels').scrollTop = 0;
}
$('clearZone').onclick = () => selectTerrain(0);

function pickTerrain(event) {
    const i = mapCell(event);
    if (i < 0) return;
    if (!world.zones[i] || zoneSelection?.mask[i]) {
        if (zoneFocus) selectTerrain(0);
        return;
    }
    selectTerrain(world.zones[i], traceTerrain(world, i));
}
