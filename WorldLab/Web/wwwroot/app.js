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
    ['mountains', 'beltWidth', '構造帶寬度', 50, 150, 5, '%'],
    ['mountains', 'beltContinuity', '山系連續度', 0, 100, 5, '%'],
    ['mountains', 'reliefAge', '山系老化程度', 0, 100, 5, '%'],
    ['volcanicControls', 'volcanoDensity', '火山密度', 0, 200, 5, '%'],
    ['volcanicControls', 'volcanoScale', '火山規模', 0, 200, 5, '%'],
    ['resourceControls', 'resourceDensity', '礦藏密度', 0, 200, 5, '%'],
    ['resourceControls', 'resourceScale', '礦藏規模', 50, 150, 5, '%'],
    ['resourceControls', 'rareResourceRate', '稀有資源比例', 0, 200, 5, '%'],
    ['resourceControls', 'resourceConcentration', '資源集中度', 0, 100, 5, '%'],
    ['magicControls', 'magicStrength', '世界魔力濃度', 0, 200, 5, '%'],
    ['magicControls', 'leyLineDensity', '地脈密度', 0, 200, 5, '%'],
    ['magicControls', 'magicSourceDensity', '魔力源泉密度', 0, 200, 5, '%'],
    ['magicControls', 'magicSpread', '魔力擴散範圍', 0, 200, 5, '%'],
    ['continents', 'continentKm', '陸塊尺度', 150, 6000, 50, 'km'],
    ['sea', 'seaRiseM', '海平面升降', -800, 800, 25, 'm'],
    ['mountains', 'mountainM', '山稜起伏', 0, 8000, 100, 'm'],
    ['sea', 'oceanBandKm', '外海寬度', 5, 150, 5, 'km'],
    ['temperatures', 'equatorC', '中央海平面氣溫', -10, 45, 1, '°C'],
    ['temperatures', 'edgeCoolingC', '南北邊緣降溫', 0, 60, 1, '°C'],
    ['wind', 'windFrom', '盛行風', 0, 7, 1, ''],
    ['wind', 'prevailingWindPercent', '盛行風占比', 40, 100, 5, '%'],
    ['moisture', 'moistureSupply', '水氣供應量', 0, 200, 5, '%'],
    ['moisture', 'rainShadow', '地形雨強度', 0, 200, 5, '%'],
    ['moisture', 'evaporationStrength', '蒸發強度', 0, 200, 5, '%'],
    ['soilControls', 'soilRetention', '土壤保水力', 0, 200, 5, '%'],
    ['soilControls', 'riparianSupply', '河湖補水強度', 0, 200, 5, '%'],
    ['vegetationControls', 'forestTendency', '森林形成傾向', 0, 200, 5, '%'],
    ['vegetationControls', 'vegetationScaleKm', '植被分布尺度', 20, 600, 10, 'km'],
    ['erosionControls', 'erosionStrength', '河谷侵蝕強度', 0, 100, 5, '%'],
    ['erosionControls', 'sedimentSupply', '泥沙供應比例', 0, 100, 5, '%'],
    ['hydrology', 'catchmentKm2', '等效集水門檻', 100, 8000, 100, 'km²'],
    ['hydrology', 'headwaterKm', '最短源頭支流', 0, 200, 4, 'km'],
    ['hydrology', 'riverWidth', '河道寬度', 25, 250, 5, '%'],
    ['hydrology', 'minLakeKm2', '最小湖泊面積', 0, 5000, 20, 'km²']
];
for (const [group, name, title, min, max, step] of controls) {
    const label = document.createElement('label');
    label.htmlFor = name;
    label.textContent = title;
    const output = document.createElement('output');
    output.htmlFor.add(name);
    output.id = name + 'Value';
    const input = document.createElement('input');
    Object.assign(input, {id: name, name, type: 'range', min, max, step});
    const fieldset = $(group);
    const row = document.createElement('div');
    row.className = 'slider';
    row.append(label, output, input);
    fieldset.append(row);
    if (name === 'prevailingWindPercent') {
        const shares = document.createElement('small');
        shares.id = 'windShares';
        input.setAttribute('aria-describedby', shares.id);
        fieldset.append(shares);
    }
}

// Each mode remembers its topic. Pending edits survive a visit to the reports.
const topics = {groups: 'general', reports: 'ocean'};
const relatedReports = {land:'landmasses', sea:'ocean', belts:'volcanism', climate:'rivers', water:'rivers', vegetation:'ecology',
    resourceSettings:'resourceReport', magicSettings:'magicReport'};
function showGroup(id) {
    const topic = form.querySelector(`.topics [aria-controls="${id}"]`);
    const mode = topic.parentElement.id;
    if (mode === 'reports' && !world) return;
    if (mode === 'groups' && topics.groups !== id && relatedReports[id]) topics.reports = relatedReports[id];
    topics[mode] = id;
    const changed = $(id).hidden;
    for (const button of $('sidebarMode').children) {
        const menu = button.getAttribute('aria-controls');
        button.setAttribute('aria-pressed', menu === mode);
        $(menu).hidden = menu !== mode;
        for (const item of $(menu).children) {
            const panel = item.getAttribute('aria-controls');
            item.setAttribute('aria-pressed', panel === topics[menu]);
            $(panel).hidden = panel !== id;
        }
    }
    if (changed) $('panels').scrollTop = 0;
    if (id !== 'landmasses' && selectedLand) selectLand(null);
}
for (const menu of form.querySelectorAll('#sidebarMode, .topics')) {
    menu.onclick = event => {
        const target = event.target.closest('button')?.getAttribute('aria-controls');
        if (!target) return;
        const id = topics[target] ?? target;
        showGroup(id);
        if (id === 'landmasses') selectLayer('natural');
        if (id === 'terrainReport') selectLayer('zones');
        if (id === 'resourceReport') selectLayer('resources');
        if (id === 'magicReport') selectLayer('magic');
    };
}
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
    const share = $('prevailingWindPercent').valueAsNumber;
    const reverse = (100 - share) / 2;
    $('prevailingWindPercent').setAttribute('aria-valuetext', share + '%');
    $('windShares').textContent = '反向風 ' + reverse + '% · 左右側風各 ' + reverse / 2 + '%';
    return updateWorldSetup();
}
function statusMessage(message, error = false) {
    $('status').textContent = message;
    $('status').classList.toggle('error', error);
}
function values() {
    return Object.fromEntries(Object.keys(defaults).map(k => [k, k === 'terrainMode' ? defaults.terrainMode : form.elements[k].valueAsNumber]));
}
function dirty(message = '設定已修改，按重新生成套用') {
    const pending = updateLabels();
    statusMessage(pending ? message : '設定與目前地圖相同');
}
function fillSettings(settings) {
    for (const [key, value] of Object.entries(settings))
        if (key !== 'terrainMode') form.elements[key].value = value;
    syncResourceChecks();
}
function reset() {
    fillSettings(defaults);
    dirty();
}

const presets = {
    standard: {},
    islands: {targetLandPercent: 16, coreCount: 16, clustering: 0, continentKm: 350,
        coastDetail: 100, islandDensity: 100, peninsulaReach: 85},
    dry: {equatorC: 35, edgeCoolingC: 25, moistureSupply: 25, evaporationStrength: 160, soilRetention: 50},
    frozen: {equatorC: -10, edgeCoolingC: 45, evaporationStrength: 30}
};
const presetBar = $('presets');

function updateWorldSetup() {
    if (!defaults) return;
    const settings = values();
    let name = '自訂';
    for (const button of presetBar.querySelectorAll('button')) {
        const preset = presets[button.dataset.preset];
        const selected = Object.keys(defaults).every(key =>
            key === 'seed' || settings[key] === (preset[key] ?? defaults[key]));
        button.setAttribute('aria-pressed', selected);
        if (selected) name = button.textContent;
    }
    const seedLabel = $('seed').validity.valid ? '種子 ' + settings.seed : '請檢查種子';
    $('setupSummary').textContent = name + ' · ' + seedLabel;
    let pending = false;
    for (const button of $('groups').children) {
        const panel = $(button.getAttribute('aria-controls'));
        const changed = world && Array.from(panel.querySelectorAll('input')).some(input =>
            settings[input.name] !== world.settings[input.name]);
        if (changed) pending = true;
        button.classList.toggle('pending', !!changed);
        if (changed) button.setAttribute('aria-description', '有未套用的修改');
        else button.removeAttribute('aria-description');
    }
    $('setupSummary').classList.toggle('pending', !!pending);
    if (pending) $('setupSummary').textContent += ' · 未套用';
    return pending;
}
presetBar.onclick = event => {
    const button = event.target.closest('button');
    if (!button) return;
    fillSettings({...defaults, ...presets[button.dataset.preset], seed: $('seed').value});
    dirty('已選「' + button.textContent + '」，按重新生成套用');
};

// Bump when the generation pipeline or sampling rules change.
const schemaVersion = 1;
const generatorVersion = 'worldlab-magic-v1';
const settingsDialog = $('settingsDialog');
$('files').onclick = () => {
    $('fileError').textContent = '';
    $('saveSettings').disabled = !world;
    $('savedWorld').textContent = world
        ? '種子 ' + world.settings.seed + ' · ' + world.width + ' × ' + world.height + ' 樣點'
        : '尚未生成地圖';
    settingsDialog.showModal();
};
$('saveSettings').onclick = () => {
    const {settings, width, height} = world;
    const json = JSON.stringify({schemaVersion, generatorVersion, width, height, settings}, null, 2);
    const link = document.createElement('a');
    link.download = 'world-' + settings.seed + '-' + settings.terrainMode + '.json';
    link.href = URL.createObjectURL(new Blob([json], {type: 'application/json'}));
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
    settingsDialog.close();
};

function parseSettingsFile(text) {
    const data = JSON.parse(text);
    if (data?.schemaVersion !== schemaVersion) throw Error('無法辨識設定檔格式或格式版本。');
    if (data.generatorVersion !== generatorVersion)
        throw Error('生成器版本不符，請使用 ' + generatorVersion + ' 的設定檔。');
    const {width, height, settings} = data;
    if (![width, height].every(n => Number.isInteger(n) && n > 1))
        throw Error('取樣尺寸無效。');
    const keys = Object.keys(defaults);
    if (!settings || typeof settings !== 'object' || Array.isArray(settings) ||
        Object.keys(settings).length !== keys.length || !keys.every(key => Object.hasOwn(settings, key)))
        throw Error('設定欄位缺漏或多出未知欄位。');
    if (settings.terrainMode !== defaults.terrainMode) throw Error('地形模式不符，請使用目前版本的設定檔。');
    // Validate against the same limits and steps used by the editable controls.
    const checked = {};
    for (const key of keys) {
        const value = settings[key];
        const input = form.elements[key];
        if (key !== 'terrainMode' && (!Number.isInteger(value) || value < Number(input.min) ||
            value > Number(input.max) || (value - Number(input.min)) % Number(input.step || 1) !== 0))
            throw Error('設定值無效（' + key + '）。');
        checked[key] = value;
    }
    return {width, height, settings: checked};
}
$('loadSettings').onclick = () => $('settingsFile').click();
$('settingsFile').onchange = async event => {
    const [file] = event.target.files;
    if (!file) return;
    event.target.value = '';
    try {
        if (file.size > 65536) throw Error('設定檔超過 64 KB。');
        const imported = parseSettingsFile(await file.text());
        if (!settingsDialog.open) return;
        settingsDialog.close();
        await generate(imported);
    } catch (error) {
        $('fileError').textContent = error instanceof SyntaxError ? '無法解析 JSON 設定檔。' : error.message;
    }
};

async function generate(imported) {
    if (!defaults || (!imported && !form.reportValidity()) || !$('loading').hidden) return;
    const settings = imported?.settings ?? values();
    const start = performance.now();
    $('loading').hidden = false;
    if (window.matchMedia('(max-width:800px)').matches) window.scrollTo(0, 0);
    $('generate').disabled = $('shuffle').disabled = $('files').disabled = true;
    presetBar.disabled = true;
    form.inert = !!imported;
    statusMessage('計算地形、氣候、河湖與生態…');
    try {
        const url = '/api/world?plates=true&crust=true&relief=true&ecology=true&watersheds=true&sediment=true&seafloor=true&aquatic=true&landmasses=true&terrainZones=true&resources=true&magic=true';
        const response = await fetch(url, {
            method: 'POST', headers: {'Content-Type':'application/json'},
            body: JSON.stringify(settings)
        });
        if (!response.ok) throw Error('生成失敗，請檢查參數範圍');
        const next = readWorld(await response.arrayBuffer(), settings);
        if (imported) {
            if (next.width !== imported.width || next.height !== imported.height)
                throw Error('取樣尺寸不符，已保留目前世界。');
            fillSettings(settings);
        }
        world = next;
        $('sidebarMode').querySelector('[aria-controls="reports"]').disabled = false;
        summarizeDepth();
        summarizeLandmasses();
        summarizeTerrain();
        summarizeResources();
        summarizeMagic();
        summarizeAquatic();
        basinSelection = null;
        const pending = updateLabels();
        // The raster includes both endpoints. Edge samples have half area and
        // are always water, so every land sample represents one full cell.
        const area = (world.width - 1) * (world.height - 1);
        updateBiomes();
        summarizeVolcanoes();
        selectLayer(layer, {keepPanel: true});
        fit();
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
        if (pending) statusMessage('設定已修改，按重新生成套用');
        else statusMessage('生成完成 · ' + ((performance.now() - start) / 1000).toFixed(2) + ' 秒');
    } catch (error) {
        statusMessage(error instanceof TypeError ? '無法連線，請確認本機服務已啟動' : error.message, true);
    } finally {
        $('loading').hidden = true;
        form.inert = false;
        $('generate').disabled = $('shuffle').disabled = $('files').disabled = false;
        presetBar.disabled = false;
    }
}
form.onsubmit = event => { event.preventDefault(); generate(); };
form.oninput = () => dirty();
$('shuffle').onclick = () => {
    $('seed').value = Math.floor(Math.random() * 1000000000);
    updateWorldSetup();
    generate();
};
$('reset').onclick = reset;
async function init() {
    $('reset').disabled = $('shuffle').disabled = true;
    try {
        const response = await fetch('/api/defaults');
        if (!response.ok) throw Error();
        defaults = await response.json();
        if (!Object.hasOwn(defaults,'magicStrength')) return statusMessage('請重啟繪境服務，再重新整理頁面', true);
        showGroup('general');
        reset();
        $('reset').disabled = false;
        await generate();
    } catch {
        statusMessage('無法載入設定，請重新整理頁面', true);
    }
}
init();
