'use strict';

const form = $('parameters');
const controls = [
    ['continents', 'targetLandPercent', '基準陸地比例', 5, 75, 1, '%'],
    ['continents', 'coreCount', '大陸核心', 1, 16, 1, '個'],
    ['continents', 'elongation', '大陸延伸程度', 0, 100, 5, '%'],
    ['continents', 'clustering', '核心聚集度', 0, 100, 5, '%'],
    ['shores', 'coastDetail', '海岸曲折度', 0, 100, 5, '%'],
    ['shores', 'peninsulaReach', '半島延伸程度', 0, 100, 5, '%'],
    ['shores', 'islandDensity', '群島密度', 0, 100, 5, '%'],
    ['tectonics', 'plateCount', '板塊數量', 2, 32, 1, '塊'],
    ['tectonics', 'plateVariation', '大小差異', 0, 100, 5, '%'],
    ['tectonics', 'plateActivity', '活動強度', 0, 200, 5, '%'],
    ['tectonics', 'orogenyM', '造山幅度', 0, 7000, 100, 'm'],
    ['tectonics', 'trenchM', '海溝下切幅度', 0, 7000, 100, 'm'],
    ['belts', 'beltWidth', '構造帶寬度', 50, 150, 5, '%'],
    ['belts', 'beltContinuity', '山系連續度', 0, 100, 5, '%'],
    ['belts', 'reliefAge', '山系老化程度', 0, 100, 5, '%'],
    ['continents', 'continentKm', '陸塊尺度', 150, 6000, 50, 'km'],
    ['general', 'seaRiseM', '海平面升降', -800, 800, 25, 'm'],
    ['belts', 'mountainM', '山稜起伏', 0, 8000, 100, 'm'],
    ['general', 'oceanBandKm', '外海寬度', 5, 150, 5, 'km'],
    ['climate', 'equatorC', '中央海平面氣溫', -10, 45, 1, '°C'],
    ['climate', 'edgeCoolingC', '南北邊緣降溫', 0, 60, 1, '°C'],
    ['climate', 'windFrom', '盛行風', 0, 7, 1, ''],
    ['climate', 'moistureSupply', '水氣供應量', 0, 200, 5, '%'],
    ['climate', 'rainShadow', '地形雨強度', 0, 200, 5, '%'],
    ['climate', 'evaporationStrength', '蒸發強度', 0, 200, 5, '%'],
    ['soilControls', 'soilRetention', '土壤保水力', 0, 200, 5, '%'],
    ['soilControls', 'riparianSupply', '河湖補水強度', 0, 200, 5, '%'],
    ['hydrology', 'erosionStrength', '河谷侵蝕強度', 0, 100, 5, '%'],
    ['hydrology', 'catchmentKm2', '等效集水門檻', 100, 8000, 100, 'km²'],
    ['hydrology', 'headwaterKm', '最短源頭支流', 0, 200, 4, 'km'],
    ['hydrology', 'riverWidth', '河道寬度', 25, 250, 5, '%'],
    ['hydrology', 'minLakeKm2', '最小湖泊面積', 0, 5000, 20, 'km²']
];
for (const [group, name, title, min, max, step] of controls) {
    const label = document.createElement('label');
    label.className = 'slider';
    label.htmlFor = name;
    label.textContent = title;
    const output = document.createElement('output');
    output.htmlFor.add(name);
    output.id = name + 'Value';
    label.append(output);
    const input = document.createElement('input');
    Object.assign(input, {id: name, name, type: 'range', min, max, step});
    $(group).append(label, input);
}

function showGroup(id) {
    $(id === 'climate' ? 'climate' : 'water').append($('waterStats'));
    for (const button of $('groups').children) {
        const panel = button.getAttribute('aria-controls');
        button.setAttribute('aria-pressed', panel === id);
        $(panel).hidden = panel !== id;
    }
    $('panels').scrollTop = 0;
}
$('groups').onclick = event => {
    const button = event.target.closest('button');
    if (button) showGroup(button.getAttribute('aria-controls'));
};
form.addEventListener('invalid', event => {
    if ($('general').contains(event.target)) showGroup('general');
}, true);

let defaults;
function updateLabels() {
    for (const [,name,,,,,unit] of controls)
        $(name + 'Value').value = format($(name).valueAsNumber) + ' ' + unit;
    const wind = winds[$('windFrom').valueAsNumber];
    $('windFromValue').value = wind;
    $('windFrom').setAttribute('aria-valuetext', wind);
    $('shores').disabled = Number($('terrainMode').value) === 5;
    $('shoreNote').textContent = $('shores').disabled
        ? '切到「細化後」即可調整海岸與群島。'
        : '曲折度影響岬角與海灣。群島密度控制近海島鏈的多寡。';
}
function statusMessage(message, error = false) {
    $('status').textContent = message;
    $('status').classList.toggle('error', error);
}
function values() {
    return Object.fromEntries(Object.keys(defaults).map(k => [k, k === 'terrainMode' ? Number($(k).value) : form.elements[k].valueAsNumber]));
}
function dirty() {
    updateLabels();
    statusMessage('設定已修改，按重新生成套用');
}
function reset() {
    for (const [key, value] of Object.entries(defaults)) form.elements[key].value = value;
    dirty();
}

const variants = new Map();
$('comparison').onclick = event => {
    if (world && event.target.dataset.mode !== undefined) generate(Number(event.target.dataset.mode));
};
async function generate(mode) {
    const comparing = mode !== undefined;
    if (!defaults || (!comparing && !form.reportValidity()) || !$('loading').hidden) return;
    const settings = comparing ? {...world.settings, terrainMode:mode} : values();
    const start = performance.now();
    $('loading').hidden = false;
    if (window.matchMedia('(max-width:800px)').matches) window.scrollTo(0, 0);
    $('generate').disabled = $('shuffle').disabled = true;
    statusMessage('計算地形、氣候、河湖與生態…');
    try {
        let next = comparing && variants.get(mode);
        if (!next) {
            const response = await fetch('/api/world?plates=true&crust=true&relief=true&ecology=true', {
                method: 'POST', headers: {'Content-Type':'application/json'},
                body: JSON.stringify(settings)
            });
            if (!response.ok) throw Error('生成失敗，請檢查參數範圍');
            next = readWorld(await response.arrayBuffer(), settings);
        }
        const previous = world;
        if (!comparing) variants.clear();
        variants.set(settings.terrainMode, next);
        world = next;
        $('terrainMode').value = settings.terrainMode;
        updateLabels();
        for (const b of $('comparison').querySelectorAll('button'))
            b.setAttribute('aria-pressed', Number(b.dataset.mode) === settings.terrainMode);
        $('delta').textContent = '';
        // The raster includes both endpoints. Edge samples have half area and
        // are always water, so every land sample represents one full cell.
        const area = (world.width - 1) * (world.height - 1);
        if (comparing && previous !== world) {
            let changed = 0;
            for (let i = 0; i < world.elevation.length; ++i)
                if ((previous.elevation[i] > 0) !== (world.elevation[i] > 0)) changed++;
            $('delta').textContent = '海陸互換 ' + (100 * changed / area).toFixed(1) + '%';
        }
        updateBiomes();
        selectLayer(layer);
        if (!comparing) fit();
        hint();
        const baseline = world.baselineLandPercent;
        $('lakeCount').textContent = format(world.lakeCount) + ' 座';
        $('closedLakes').textContent = format(world.closedLakeCount) + ' 座';
        $('oceanFlow').textContent = format(world.oceanInflowM3S) + ' m³/s';
        $('lakeArea').textContent = format(world.lakeAreaKm2) + ' km²';
        $('riverLength').textContent = format(world.channelKm) + ' km';
        $('waterStats').hidden = false;
        const landLabel = (baseline < settings.targetLandPercent ? '外海限制基準 ' : '基準 ')
            + Number(baseline.toFixed(1)) + '%　海平面以上 ';
        $('overview').textContent = format(settings.widthKm) + ' × ' + format(settings.heightKm) +
            ' km　' + landLabel + (100 * world.land / area).toFixed(1) +
            '%　' + (world.land ? '最高 ' + format(world.peak) + ' m' : '全海域') +
            (world.relief ? '　最低 ' + format(world.low) + ' m' : '');
        $('mapSeed').textContent = '種子 ' + settings.seed;
        $('download').disabled = false;
        if (JSON.stringify(settings) !== JSON.stringify(values())) dirty();
        else statusMessage('生成完成 · ' + ((performance.now() - start) / 1000).toFixed(2) + ' 秒');
    } catch (error) {
        statusMessage(error instanceof TypeError ? '無法連線，請確認本機服務已啟動' : error.message, true);
    } finally {
        $('loading').hidden = true;
        $('generate').disabled = $('shuffle').disabled = false;
    }
}
form.onsubmit = event => { event.preventDefault(); generate(); };
form.oninput = dirty;
$('shuffle').onclick = () => {
    $('seed').value = Math.floor(Math.random() * 1000000000);
    generate();
};
$('reset').onclick = reset;
async function init() {
    $('reset').disabled = $('shuffle').disabled = true;
    try {
        const response = await fetch('/api/defaults');
        if (!response.ok) throw Error();
        defaults = await response.json();
        showGroup('ecology');
        reset();
        $('reset').disabled = false;
        await generate();
    } catch {
        statusMessage('無法載入設定，請重新整理頁面', true);
    }
}
init();
