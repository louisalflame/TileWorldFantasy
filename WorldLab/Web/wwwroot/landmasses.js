'use strict';

let selectedLand = null;

// Lakes share a peak with their shores. Count only terrestrial biomes,
// using the same sample area and denominator as the ecology report.
function landReport({width, height, settings, landPeak, biome, elevation, landRegions}) {
    const byPeak = new Map();
    const cellArea = settings.widthKm * settings.heightKm / ((width - 1) * (height - 1));
    let total = 0;
    for (let i = 0; i < landPeak.length; i++) {
        if (biome[i] < 2) continue;
        const peak = landPeak[i];
        let item = byPeak.get(peak);
        if (!item) {
            item = {peak, count:0, cover:new Uint32Array(biomes.length)};
            byPeak.set(peak, item);
        }
        item.count++;
        item.cover[biome[i]]++;
        total++;
    }
    const rank = (a,b) => b.count - a.count || a.peak - b.peak;
    const ranked = ids => ids.map(id => byPeak.get(id)).sort(rank);
    const continents = ranked(landRegions.continents);
    const independent = ranked(landRegions.independentIslands);
    const groups = landRegions.islandGroups.map(ids => {
        const members = ranked(ids);
        const group = {members, peak:members[0].peak, count:0, cover:new Uint32Array(biomes.length)};
        for (const island of members) {
            island.group = group;
            group.count += island.count;
            island.cover.forEach((count, id) => group.cover[id] += count);
            const diff = elevation[island.peak] - elevation[group.peak];
            if (diff > 0 || (diff === 0 && island.peak < group.peak)) group.peak = island.peak;
        }
        return group;
    }).sort(rank);
    const categories = [['大陸', continents], ['島群', groups], ['零散島嶼', independent]];
    for (const [label, items] of categories) {
        items.forEach((item, i) => {
            item.name = label + ' ' + (i + 1);
            item.members?.forEach((island, j) => island.name = '島嶼 ' + (j + 1));
        });
    }
    return {byPeak, cellArea, total, categories};
}

function landArea(count) {
    const area = count * world.landReport.cellArea;
    return area < 1 ? area.toFixed(2) : format(area);
}

const landButtons = new Map();
const islandLists = new Map();
function landRow(item) {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'landColumns';
    const label = item.members ? item.name + ' · ' + item.members.length + ' 座' : item.name;
    for (const text of [label, landArea(item.count), habitatPercent(item.count, world.landReport.total)]) {
        const span = document.createElement('span');
        span.textContent = text;
        button.append(span);
    }
    button.onclick = () => {
        const next = selectedLand === item ? null : item;
        selectLand(next);
        if (next) fit();
        if (basinMobile.matches) window.scrollTo(0, 0);
    };
    landButtons.set(item, button);
    return button;
}

function appendIslandGroup(list, group) {
    const row = document.createElement('div'), toggle = document.createElement('button');
    row.className = 'islandGroup';
    const members = document.createElement('div');
    members.className = 'islandMembers';
    members.setAttribute('role', 'group');
    members.setAttribute('aria-label', group.name + ' 的島嶼');
    toggle.type = 'button';
    toggle.className = 'islandToggle';
    toggle.setAttribute('aria-label', group.name + ' 的島嶼清單');
    function expand(open) {
        members.hidden = !open;
        toggle.setAttribute('aria-expanded', open);
        toggle.textContent = open ? '▾' : '▸';
        if (open && !members.childElementCount) appendRanked(members, group.members, '島嶼');
    }
    expand(false);
    toggle.onclick = () => expand(members.hidden);
    islandLists.set(group, expand);
    row.append(toggle, landRow(group));
    list.append(row, members);
}

function appendRanked(list, items, label) {
    const limit = 6;
    let target = list;
    items.forEach((item, i) => {
        if (i === limit) {
            target = document.createElement('details');
            const more = document.createElement('summary');
            const unit = label === '島群' ? ' 個' : label === '大陸' ? ' 塊' : ' 座';
            more.textContent = '其餘 ' + (items.length - limit) + unit + label;
            target.append(more);
            list.append(target);
        }
        if (item.members) appendIslandGroup(target, item);
        else target.append(landRow(item));
    });
}

function summarizeLandmasses() {
    selectedLand = null;
    world.landReport = landReport(world);
    const {total, categories} = world.landReport;
    $('landTotal').textContent = total ? '陸地 ' + landArea(total) + ' km²' : '全圖為水域';
    $('landHint').textContent = !total ? '' : world.landRegions.islandGroups.length
        ? '島群至少有 5 座密集分布的島嶼。點島群凸顯全群，點箭頭逐島查看。面積已扣除湖面。'
        : '此地圖沒有密集的島群。可直接點選陸地查看，面積已扣除湖面。';
    const list = $('landList');
    list.replaceChildren();
    landButtons.clear();
    islandLists.clear();
    for (const [label, items] of categories) {
        const section = document.createElement('details'), heading = document.createElement('summary');
        const share = document.createElement('span');
        share.textContent = habitatPercent(items.reduce((sum, item) => sum + item.count, 0), total);
        heading.append(label + '（' + items.length + '）', share);
        section.append(heading);
        section.open = items.length > 0 && (label !== '零散島嶼' || !list.querySelector('details[open]'));
        if (!items.length) section.append('此地圖沒有' + label);
        appendRanked(section, items, label);
        list.append(section);
    }
    showLandDetails();
}

function placeLandSummary() {
    if (basinMobile.matches && selectedLand) document.querySelector('aside').before($('landSummary'));
    else $('landmasses').prepend($('landSummary'));
}
basinMobile.addEventListener('change', placeLandSummary);

function showLandDetails() {
    const item = selectedLand;
    placeLandSummary();
    placePeakMarker();
    $('clearLand').hidden = !item;
    const details = $('landDetails');
    details.replaceChildren();
    if (item?.group) islandLists.get(item.group)(true);
    for (const [entry, button] of landButtons) {
        button.setAttribute('aria-pressed', entry === item);
        if (entry === item)
            for (let section = button.closest('details'); section; section = section.parentElement.closest('details'))
                section.open = true;
    }
    if (!item) return;
    const title = document.createElement('strong');
    title.textContent = item.name + (item.members ? ' · ' + item.members.length + ' 座' : '') +
        ' · ' + landArea(item.count) + ' km²';
    details.append(title);
    if (item.members || item.group) {
        const related = document.createElement('button');
        const target = item.group ?? item.members[0];
        related.type = 'button';
        related.className = 'relatedLand';
        related.textContent = item.group ? '查看所屬' + target.name + ' · ' + target.members.length + ' 座'
            : '最大島嶼 · ' + target.name + ' · ' + landArea(target.count) + ' km²';
        related.onclick = () => {
            selectLand(target);
            fit();
            if (basinMobile.matches) window.scrollTo(0, 0);
        };
        details.append(related);
    }
    const peak = document.createElement('button');
    peak.type = 'button';
    peak.textContent = '定位最高點 · ' + format(world.elevation[item.peak]) + ' m';
    peak.onclick = () => locateSample(item.peak);
    details.append(peak);
    const top = Array.from(item.cover.keys()).filter(id => item.cover[id])
        .sort((a,b) => item.cover[b] - item.cover[a] || a - b).slice(0, 3);
    for (const id of top) {
        const row = document.createElement('div'), dot = document.createElement('i'), share = document.createElement('span');
        dot.style.background = biomes[id].hex;
        share.textContent = habitatPercent(item.cover[id], item.count);
        row.append(dot, biomes[id].name, share);
        details.append(row);
    }
}

function selectLand(item) {
    selectedLand = item;
    showLandDetails();
    if (item) $('panels').scrollTop = 0;
    hint();
    paint();
}
$('clearLand').onclick = () => selectLand(null);

function placePeakMarker() {
    const marker = $('peakMarker');
    marker.hidden = selectedLand?.peak == null;
    if (marker.hidden) return;
    const {x, y} = samplePosition(selectedLand.peak);
    marker.style.left = left + x + 'px';
    marker.style.top = topPx + y + 'px';
}

function pickLand(event) {
    const i = mapCell(event);
    if (i < 0) return;
    const item = world.landReport.byPeak.get(world.landPeak[i]) ?? null;
    if (item) showGroup('landmasses');
    if (item || selectedLand) selectLand(item === selectedLand ? null : item);
}

// Dim the finished map, including lava, without growing any feature.
function paintLandSelection(ctx) {
    const {width, height, landPeak, landReport:report} = world;
    const {peak, members} = selectedLand;
    const image = ctx.getImageData(0, 0, width, height);
    const pixels = image.data;
    for (let y = height - 1, dst = 0; y >= 0; y--) {
        for (let x = 0; x < width; x++, dst += 4) {
            const id = landPeak[x * height + y];
            if (members ? report.byPeak.get(id)?.group === selectedLand : id === peak) continue;
            pixels[dst] = pixels[dst] * 0.24 + 5;
            pixels[dst+1] = pixels[dst+1] * 0.24 + 14;
            pixels[dst+2] = pixels[dst+2] * 0.24 + 23;
        }
    }
    ctx.putImageData(image, 0, 0);
}
