'use strict';

const $ = id => document.getElementById(id);
const format = n => Math.round(n).toLocaleString('en-US');
const clamp = (v, a, b) => Math.max(a, Math.min(v, b));
const canvas = $('map'), stage = $('stage');
let world, layer = 'natural';
let zoom = 1, left = 0, topPx = 0, displayWidth, displayHeight, drag;
let viewWidth, viewHeight;

function readWorld(buffer, settings) {
    const [width, height] = new Int32Array(buffer, 0, 2);
    const n = width * height;
    const end = 8 + n * 55;
    if (width < 2 || height < 2 || buffer.byteLength <= end) throw Error('地圖資料不完整');
    const original = new Float32Array(buffer, 8, n);
    const temperature = new Float32Array(buffer, 8 + n * 4, n);
    const river = new Float32Array(buffer, 8 + n * 8, n);
    const elevation = new Float32Array(buffer, 8 + n * 12, n);
    const lake = new Float32Array(buffer, 8 + n * 16, n);
    const catchment = new Float32Array(buffer, 8 + n * 20, n);
    const rainfall = new Float32Array(buffer, 8 + n * 24, n);
    const humidity = new Float32Array(buffer, 8 + n * 28, n);
    const evaporation = new Float32Array(buffer, 8 + n * 32, n);
    const runoff = new Float32Array(buffer, 8 + n * 36, n);
    const flow = new Float32Array(buffer, 8 + n * 40, n);
    const soil = new Float32Array(buffer, 8 + n * 44, n);
    const biome = new Uint8Array(buffer, 8 + n * 48, n);
    const bonus = new Uint8Array(buffer, 8 + n * 49, n);
    const ids = new Uint8Array(buffer, 8 + n * 50, n);
    const crust = new Uint8Array(buffer, 8 + n * 51, n);
    const relief = new Int16Array(buffer, 8 + n * 52, n);
    const features = new Uint8Array(buffer, 8 + n * 54, n);
    const metadata = JSON.parse(new TextDecoder().decode(new Uint8Array(buffer, end)));
    let land = 0, peak = 0, low = 0;
    for (const h of elevation) {
        if (h > 0) land++;
        peak = Math.max(peak, h);
        low = Math.min(low, h);
    }
    return { width, height, original, elevation, temperature, rainfall, humidity, evaporation, runoff, flow, river, lake, catchment,
        soil, biome, bonus, land, peak, low, settings, ids, crust, relief, features, ...metadata };
}

// Matches TileWorld.Core.Biome. The two water categories have no soil.
const biomes = [
    ['海洋','14354d'], ['湖泊','489fc5'], ['沙漠','f2cb87'], ['灌叢','c89762'],
    ['草原','b4c765'], ['莽原','dfb848'], ['溫帶林','508844'], ['熱帶林','80b445'],
    ['熱帶雨林','136448'], ['針葉林','286361'], ['苔原','a9b6ac'], ['高山草甸','9dc4a0'],
    ['裸岩','938680'], ['冰雪','f0f7ff'], ['濕地','42c6ab'], ['綠洲','b5ee57']
].map(([name, hex]) => ({name, hex:'#' + hex, rgb:hex.match(/../g).map(c => parseInt(c,16))}));
let focusBiome = 0;
function updateBiomes() {
    const counts = new Uint32Array(biomes.length);
    for (const id of world.biome) counts[id]++;
    const total = world.biome.length - counts[0] - counts[1];
    if (!counts[focusBiome]) focusBiome = 0;
    const list = $('biomeList');
    list.replaceChildren();
    for (let id = 2; id < counts.length; id++) {
        if (!counts[id]) continue;
        const {name,hex} = biomes[id], percent = 100 * counts[id] / total;
        const button = document.createElement('button');
        button.type = 'button';
        button.dataset.id = id;
        button.title = '凸顯' + name + ' · ' + format(counts[id] * world.settings.widthKm * world.settings.heightKm /
            ((world.width - 1) * (world.height - 1))) + ' km²';
        const dot = document.createElement('i'), share = document.createElement('span');
        dot.style.background = hex;
        share.textContent = percent < 0.1 ? '<0.1%' : percent.toFixed(1) + '%';
        button.append(dot,name,share);
        list.append(button);
    }
    if (!total) list.textContent = '全圖為水域';
    $('biomeStats').hidden = false;
}
function highlight(id) {
    focusBiome = id;
    if ($('exploreLayers').hidden) $('exploreButton').click();
    selectLayer('biome');
    if (window.matchMedia('(max-width:800px)').matches) window.scrollTo(0,0);
}
$('biomeList').onclick = event => {
    const button = event.target.closest('button');
    if (!button) return;
    const id = Number(button.dataset.id);
    highlight(layer === 'biome' && focusBiome === id ? 0 : id);
};
$('allBiomes').onclick = () => highlight(0);

const winds = ['北風 ↓','東北風 ↙','東風 ←','東南風 ↖','南風 ↑','西南風 ↗','西風 →','西北風 ↘'];
const climateLayers = {temperature:'年均氣溫', rainfall:'年降雨量', humidity:'年均相對濕度'};
const features = ['無明顯升降','碰撞山系','沿岸造山','海溝','島弧','裂谷','洋脊'];
const palettes = {
    soil: [[0,'8e422c'],[20,'d98d4c'],[40,'efce84'],[60,'b5d88b'],[80,'40b599'],[100,'175578']],
    balance: [[-1500,'a44b31'],[-650,'df9350'],[-180,'f4cf90'],[0,'f4f0ca'],[300,'7acdb8'],[900,'2796a4'],[1500,'205889']],
    rainfall: [[0,'ad512e'],[200,'eeae59'],[450,'f5e7ae'],[800,'a8ded0'],[1250,'41b5bd'],
        [1800,'2378b7'],[2400,'384699'],[3000,'411d67']],
    humidity: [[0,'823b34'],[20,'cf7242'],[35,'efc96e'],[50,'d4e799'],[65,'74c186'],[80,'209684'],[100,'08546b']],
    water: [[-4500,'071725'],[-100,'103349'],[0,'17465a'],[1,'38564e'],[700,'42554e'],[2800,'676e67'],[6500,'9c9b92']],
    erosion: [[0,'283e48'],[8,'3d6669'],[25,'759a81'],[60,'dac776'],[120,'f09e50'],[260,'ce5037'],[500,'fae2d0']],
    relief: [[-5000,'b3faff'],[-2400,'18c7e3'],[-600,'2474ad'],[0,'192838'],
        [600,'a44835'],[2400,'ff983e'],[5000,'fff3a5']],
    crust: [[0,'102949'],[75,'206983'],[130,'66c6bb'],[190,'d5ba78'],[255,'ba6639']],
    natural: [[-9500,'02040e'],[-6000,'07112a'],[-4500,'0b2438'],[-2100,'123853'],[-850,'155075'],[-270,'1f7895'],[-60,'4fadb3'],[0,'93d7c8'],
        [1,'e4d49b'],[80,'a5bf79'],[270,'5c9963'],[580,'39745a'],[900,'618054'],[1300,'979358'],
        [1800,'b5976d'],[2500,'917361'],[3200,'9b9084'],[4100,'e0e0d4'],[5100,'fafcfc']],
    elevation: [[-9000,'170a29'],[-6000,'251f58'],[-4500,'123451'],[-900,'1d527b'],[0,'7abec7'],[1,'3e7663'],[600,'9bbd71'],
        [1300,'efcf81'],[2200,'c78452'],[3200,'98514a'],[4400,'b19a9e'],[5800,'fff6ed']],
    temperature: [[-40,'493373'],[-20,'515baf'],[-10,'418ccb'],[0,'6ac6de'],[10,'a2dca5'],
        [20,'f2d877'],[30,'eb8743'],[40,'bc3634']]
};
const legends = {
    soil: ['乾 0','25','50','75','100 濕'],
    rainfall: ['0','1,500','3,000+'],
    humidity: ['0','25','50','75','100 %'],
    balance: ['−1,500','0','+1,500'],
    water: ['支流','幹流','外流湖','內流湖'],
    erosion: ['0','60','500 m+'],
    relief: ['下沉 5 km','0','抬升 5 km'],
    crust: ['海洋地殼','過渡帶','大陸地殼'],
    natural: ['深海','淺海','低地','山地','高峰'],
    elevation: ['−9,000','−4,000','0','5,800 m'],
    temperature: ['−40','−20','0','20','40 °C']
};

// Precompute colour ramps so changing layers never requires another generation.
function ramp(stops) {
    const values = stops.map(([v, hex]) => [v, hex.match(/../g).map(s => parseInt(s, 16))]);
    const colors = new Uint8ClampedArray(24001 * 3);
    let k = 0;
    for (let v = -12000; v <= 12000; ++v) {
        while (k < values.length - 2 && v > values[k + 1][0]) ++k;
        const [lo, a] = values[k], [hi, b] = values[k + 1];
        const t = clamp((v - lo) / (hi - lo), 0, 1);
        for (let c = 0; c < 3; ++c) colors[3 * (v + 12000) + c] = a[c] + t * (b[c] - a[c]);
    }
    return colors;
}
const ramps = {
    soil: ramp(palettes.soil.map(([v,hex]) => [v * 100, hex])),
    balance: ramp(palettes.balance),
    rainfall: ramp(palettes.rainfall),
    humidity: ramp(palettes.humidity.map(([v, hex]) => [v * 100, hex])),
    water: ramp(palettes.water),
    erosion: ramp(palettes.erosion),
    relief: ramp(palettes.relief),
    crust: ramp(palettes.crust),
    natural: ramp(palettes.natural),
    elevation: ramp(palettes.elevation),
    temperature: ramp(palettes.temperature.map(([t, hex]) => [t * 100, hex]))
};

function beforeErosion() {
    return (layer === 'natural' || layer === 'elevation') && $('before').checked;
}

function paint() {
    if (!world) return;
    const {width, height, river, lake, catchment, original} = world;
    const before = beforeErosion();
    const z = before ? original : world.elevation;
    canvas.width = width;
    canvas.height = height;
    const ctx = canvas.getContext('2d'), image = ctx.createImageData(width, height);
    $('legend').classList.toggle('plates', layer === 'plates');
    $('legend').classList.toggle('biome', layer === 'biome');
    if (layer === 'plates') return paintPlates(ctx, image);
    const colors = ramps[layer], pixels = image.data;
    const climate = climateLayers[layer] && world[layer], natural = layer === 'natural';
    const ground = natural && !before ? naturalLandColors(world) : null;
    const multiplier = layer === 'rainfall' ? 1 : 100;
    const crust = layer === 'crust';
    const relief = layer === 'relief', edges = $('reliefEdges').checked;
    const hydro = layer === 'water', erosion = layer === 'erosion';
    const balance = layer === 'balance';
    const biome = layer === 'biome', soil = layer === 'soil';
    const overlays = !before && !crust && !relief && !erosion;
    const rivers = overlays && $('rivers').checked;
    const lakes = overlays && $('lakes').checked;
    for (let x = 0; x < width; x++) {
        for (let y = 0; y < height; y++) {
            // C# stores x * height + y, north up. Canvas stores rows, south down.
            const i = x * height + y, h = z[i], dst = ((height - y - 1) * width + x) * 4;
            const border = x === 0 || y === 0 || x === width - 1 || y === height - 1;
            const slope = border ? 0 : z[i + height] - z[i - height] + z[i - 1] - z[i + 1];
            let shade = 1 + slope / (230 + Math.abs(slope)) * (climate ? 0.14 : h > 0 ? 0.65 : 0.13);
            if (climate && !catchment[i]) shade = 0.52;
            if (!natural && !climate && !balance && !soil && !biome && !border && h > 0 &&
                Math.floor(h / 500) !== Math.floor(z[i - 1] / 500)) shade *= 0.85;
            if (crust) shade = 1;
            if (relief) {
                const coast = !border && ((h > 0) !== (z[i + 1] > 0) || (h > 0) !== (z[i + height] > 0));
                const edge = edges && !border && (world.ids[i] !== world.ids[i + 1] || world.ids[i] !== world.ids[i + height]);
                shade = edge ? 0.26 : coast ? 2.05 : h > 0 ? 1.37 : 1;
                shade += (1 - shade) * (edge || coast ? 0 : Math.min(1, Math.abs(world.relief[i]) / 900));
            }
            const isLake = (lakes || soil || biome) && lake[i] > 0;
            if (hydro) shade = 1 + (shade - 1) * 0.44;
            if (balance) shade = 1 + (shade - 1) * 0.15;
            if (soil || biome) shade = 1 + (shade - 1) * (soil ? 0.18 : 0.52);
            if (erosion) shade = catchment[i] ? 1 : 0.42;
            const value = soil ? world.soil[i] * 100 : balance ? world.rainfall[i] - world.evaporation[i]
                : erosion ? original[i] - h : relief ? world.relief[i] : crust ? world.crust[i]
                : climate ? climate[i] * multiplier : catchment[i] && !before ? Math.max(1, h) : h;
            const idx = 3 * (12000 + clamp(Math.round(value), -12000, 12000));
            const water = rivers && river[i] > 0 ? (hydro ? 1 : 0.64 + 0.36 * river[i]) : 0;
            const depth = isLake ? Math.min(1, Math.sqrt(lake[i] / 300)) : 0;
            const covered = ground && world.biome[i] >= 2;
            if (covered && shade > 1) {
                // Compress highlights as the brightest channel approaches
                // white, preserving the colour of sunlit sand and snow.
                const k = 3 * i;
                const peak = Math.max(ground[k], ground[k+1], ground[k+2]);
                const light = shade - 1;
                shade = 1 + light * (255 - peak) / (255 - peak + light * peak);
            }
            for (let c = 0; c < 3; c++) {
                let color = covered ? ground[3*i+c] * shade
                    : biome ? biomes[world.biome[i]].rgb[c] * shade
                    : (balance || soil) && !catchment[i] ? [17,44,62][c] : colors[idx + c] * shade;
                if (water) {
                    const stream = hydro ? [62,187,238][c] + [150,65,17][c] * river[i] : [69,177,224][c];
                    color += (stream - color) * water * (climate || soil || biome ? 0.35 : 1);
                }
                if (isLake) color = hydro && !world.flow[i] ? [224,165,249][c] - depth * [62,55,9][c]
                    : climate ? color * 0.58 + [21,62,86][c]
                    : hydro ? [55,220,198][c] - depth * [30,60,20][c]
                    : [67,180,213][c] - depth * [43,84,55][c];
                if (biome && focusBiome && focusBiome !== world.biome[i]) color = 0.23 * color + [7,18,26][c];
                pixels[dst + c] = color;
            }
            pixels[dst + 3] = 255;
        }
    }
    ctx.putImageData(image, 0, 0);
    if (ground) {
        $('legend').replaceChildren(naturalLegend());
        return;
    }
    if (biome) {
        $('legend').textContent = focusBiome ? '凸顯 · ' + biomes[focusBiome].name : '';
        return;
    }
    const bar = document.createElement('div'), labels = document.createElement('span');
    const palette = palettes[layer];
    const stops = palette.map(([v,hex]) => {
        if (natural || erosion) return '#' + hex;
        const position = 100 * (v - palette[0][0]) / (palette.at(-1)[0] - palette[0][0]);
        return '#' + hex + ' ' + position + '%';
    });
    bar.style.background = hydro ? 'linear-gradient(to right,#46bdf1,#d4fcff 48%,#37dcc6 48% 76%,#ce8df6 76%)'
        : 'linear-gradient(to right,' + stops.join(',') + ')';
    for (const label of legends[layer]) {
        const item = document.createElement('span');
        item.textContent = label;
        labels.append(item);
    }
    if (soil) $('legend').replaceChildren('土壤濕度指數', bar, labels);
    else if (balance) $('legend').replaceChildren('降雨 − 潛在蒸發 · mm/年', bar, labels);
    else if (layer === 'rainfall') $('legend').replaceChildren('年降雨量 · mm/年', bar, labels);
    else $('legend').replaceChildren(bar, labels);
}

function place() {
    if (!world) return;
    const {widthKm, heightKm} = world.settings;
    const w = stage.clientWidth, h = stage.clientHeight;
    const scale = Math.min(w / widthKm, h / heightKm) * zoom;
    // Toolbars and layer hints can wrap on small screens. Keep the same
    // geographic point at the centre when the view changes height.
    if (zoom > 1 && displayWidth && displayHeight && (w !== viewWidth || h !== viewHeight)) {
        left = w / 2 - (viewWidth / 2 - left) * (widthKm * scale / displayWidth);
        topPx = h / 2 - (viewHeight / 2 - topPx) * (heightKm * scale / displayHeight);
    }
    viewWidth = w;
    viewHeight = h;
    displayWidth = widthKm * scale;
    displayHeight = heightKm * scale;
    left = displayWidth <= w ? (w - displayWidth) / 2 : clamp(left, w - displayWidth, 0);
    topPx = displayHeight <= h ? (h - displayHeight) / 2 : clamp(topPx, h - displayHeight, 0);
    canvas.style.width = displayWidth + 'px';
    canvas.style.height = displayHeight + 'px';
    canvas.style.transform = 'translate(' + left + 'px,' + topPx + 'px)';
    const maxKm = Math.min(110, w / 5) / scale;
    const power = 10 ** Math.floor(Math.log10(maxKm));
    const km = [5, 2, 1].find(v => v * power <= maxKm) * power;
    $('scale').textContent = km + ' km';
    $('scale').style.width = km * scale + 'px';
}

function fit() { zoom = 1; place(); }
function changeZoom(factor, x = stage.clientWidth / 2, y = stage.clientHeight / 2) {
    const old = zoom;
    zoom = clamp(zoom * factor, 1, 12);
    left = x - (x - left) * zoom / old;
    topPx = y - (y - topPx) * zoom / old;
    place();
}
$('plus').onclick = () => changeZoom(1.5);
$('minus').onclick = () => changeZoom(1 / 1.5);
$('fit').onclick = fit;
new ResizeObserver(place).observe(stage);
stage.onwheel = event => {
    event.preventDefault();
    const rect = stage.getBoundingClientRect();
    changeZoom(Math.exp(-event.deltaY * 0.0015), event.clientX - rect.left, event.clientY - rect.top);
};
stage.onpointerdown = event => {
    if (event.target.closest('button')) return;
    stage.setPointerCapture(event.pointerId);
    drag = [event.clientX - left, event.clientY - topPx];
};
stage.onlostpointercapture = () => { drag = null; };
function hint() {
    let text = '滾輪縮放 · 拖曳移動 · 指向地圖查看數值';
    if (layer === 'natural') text = '陸地依生態著色 · 指向地圖查看生態與土壤濕度';
    if (layer === 'biome') text = '點選「生態」面板的色塊凸顯分布 · 再點一次顯示全部';
    if (layer === 'soil') text = '指向陸地查看土壤濕度與河湖補水貢獻';
    if (world && climateLayers[layer])
        text = climateLayers[layer] + ' · ' + winds[world.settings.windFrom] + ' · 海域以深色顯示';
    if (beforeErosion()) text = '原始地形依海拔著色 · 暫時隱藏河湖與生態';
    if (layer === 'water') text = '藍色河道 · 青綠外流湖 · 紫色內流湖 · 指向地圖查看年均流量';
    if (layer === 'balance') text = '橙色偏乾 · 藍綠色偏濕 · 上游來水仍可穿越乾區';
    if (layer === 'erosion') text = '顏色代表地面降低的高度 · 指向地圖查看侵蝕前後海拔';
    if (layer === 'relief') text = world?.settings.plateActivity === 0
        ? '活動強度為零 · 無構造升降' : '相對於板塊靜止時的地形 · 指向地圖查看成因與升降量';
    if (layer === 'plates') {
        text = '淺色為陸地 · 指向地圖查看板塊';
        if (world?.settings.plateActivity === 0) text = '活動強度為零 · 所有板塊靜止';
        else if ($('arrows').checked) text = '淺色為陸地 · 箭頭越長，相對速度越快';
    }
    $('inspect').textContent = text;
}
stage.onpointerleave = hint;
stage.onpointermove = event => {
    if (!world) return;
    if (drag) {
        left = event.clientX - drag[0];
        topPx = event.clientY - drag[1];
        place();
    }
    const rect = canvas.getBoundingClientRect();
    const u = (event.clientX - rect.left) / rect.width, v = (rect.bottom - event.clientY) / rect.height;
    if (u < 0 || u > 1 || v < 0 || v > 1) return hint();
    const {width, height, settings, original, elevation, temperature, lake, catchment} = world;
    const x = Math.round(u * (width - 1)), y = Math.round(v * (height - 1));
    const i = x * height + y;
    if (layer === 'biome' || layer === 'soil') {
        const id = world.biome[i];
        $('inspect').textContent = biomes[id].name + (id < 2 ? '　水域無土壤指數' :
            '　土壤 ' + format(world.soil[i]) + '/100（河湖 +' + world.bonus[i] + '）　' +
            temperature[i].toFixed(1) + ' °C　' + format(world.rainfall[i]) + ' mm/年　海拔 ' + format(elevation[i]) + ' m');
        return;
    }
    if (layer === 'balance') {
        $('inspect').textContent = catchment[i] ? '降雨 ' + format(world.rainfall[i]) +
            '　潛在蒸發 ' + format(world.evaporation[i]) + '　' +
            (lake[i] ? '湖面收支 ' + format(world.rainfall[i] - world.evaporation[i]) : '本地逕流 ' + format(world.runoff[i])) +
            ' mm/年' : '海洋 · 僅計算陸地與湖泊的水分收支';
        return;
    }
    if (climateLayers[layer]) {
        const location = !catchment[i] ? '海洋' : lake[i] > 0 ? '湖面' : '海拔 ' + format(elevation[i]) + ' m';
        $('inspect').textContent = location + '　' + temperature[i].toFixed(1) + ' °C　' +
            format(world.rainfall[i]) + ' mm/年　相對濕度 ' + format(world.humidity[i]) + '%';
        return;
    }
    if (layer === 'erosion' || beforeErosion()) {
        $('inspect').textContent = '原始 ' + format(original[i]) + ' m　侵蝕後 ' + format(elevation[i]) +
            ' m　下切 ' + format(original[i] - elevation[i]) + ' m';
        return;
    }
    if (layer === 'relief') {
        const delta = world.relief[i];
        $('inspect').textContent = (delta ? features[world.features[i]] : features[0]) + '　' +
            (delta > 0 ? '+' : '') + format(delta) + ' m　侵蝕前海拔 ' + format(original[i]) + ' m';
        return;
    }
    if (layer === 'plates') {
        const id = world.ids[i], {vx, vy} = world.plates[id];
        $('inspect').textContent = '板塊 ' + (id + 1) + '　相對速率 ' + Math.hypot(vx, vy).toFixed(2) +
            '　海拔 ' + format(elevation[i]) + ' m';
        return;
    }
    if (layer !== 'crust' && lake[i] > 0) {
        if (layer === 'water') {
            const outflow = world.flow[i] ? '外流湖　出流 ' + flowLabel(world.flow[i]) : '內流湖　無出流';
            $('inspect').textContent = outflow + '　湖面 ' + format(elevation[i] + lake[i]) + ' m　水深 ' + lake[i].toFixed(1) + ' m';
            return;
        }
        $('inspect').textContent = '湖面海拔 ' + format(elevation[i] + lake[i]) + ' m　水深 ' +
            lake[i].toFixed(1) + ' m　湖床 ' + format(elevation[i]) + ' m';
        return;
    }
    if (layer === 'water') {
        $('inspect').textContent = catchment[i] ? '年均流量 ' + flowLabel(world.flow[i]) + '　集水面積 ' + format(catchment[i]) +
            ' km²　海拔 ' + format(elevation[i]) + ' m' : '海洋　水深 ' + format(-elevation[i]) + ' m';
        return;
    }
    const cover = layer === 'natural' && world.biome[i] >= 2
        ? biomes[world.biome[i]].name + '　土壤 ' + format(world.soil[i]) + '/100　' : '';
    $('inspect').textContent = cover + 'X ' + format(x * settings.widthKm / (width - 1)) + '  Y ' +
        format(y * settings.heightKm / (height - 1)) + ' km　海拔 ' + format(elevation[i]) +
        ' m　' + temperature[i].toFixed(1) + ' °C';
};
function flowLabel(value) {
    return (value > 0 && value < 0.1 ? '<0.1' : value.toFixed(1)) + ' m³/s';
}
function selectLayer(name) {
    layer = name;
    for (const b of $('biomeList').children)
        b.setAttribute('aria-pressed', layer === 'biome' && Number(b.dataset.id) === focusBiome);
    // Only update the active group so each group remembers its last layer.
    for (const button of $('modes').querySelectorAll('.layerSet:not([hidden]) button'))
        button.setAttribute('aria-pressed', button.dataset.layer === layer);
    const hideWater = ['plates','crust','relief','erosion'].includes(layer);
    $('rivers').parentElement.hidden = hideWater;
    $('lakes').parentElement.hidden = hideWater || layer === 'biome' || layer === 'soil';
    $('before').parentElement.hidden = layer !== 'natural' && layer !== 'elevation';
    $('rivers').disabled = $('lakes').disabled = beforeErosion();
    $('reliefEdges').parentElement.hidden = layer !== 'relief';
    $('modes').querySelector('[data-layer="relief"]').disabled = world && !world.relief;
    $('boundaries').parentElement.hidden = $('arrows').parentElement.hidden = layer !== 'plates';
    hint();
    paint();
}
$('modes').onclick = event => {
    const button = event.target.closest('button');
    if (!button) return;
    if (button.dataset.layer) {
        if (button.dataset.layer === 'biome' || button.dataset.layer === 'soil') showGroup('ecology');
        return selectLayer(button.dataset.layer);
    }
    const panel = $(button.getAttribute('aria-controls'));
    for (const group of $('layerGroups').children) {
        group.setAttribute('aria-pressed', group === button);
        $(group.getAttribute('aria-controls')).hidden = group !== button;
    }
    selectLayer(panel.querySelector('[aria-pressed=true]').dataset.layer);
};
for (const id of ['rivers','lakes','before','boundaries','arrows','reliefEdges'])
    $(id).onchange = () => selectLayer(layer);
$('download').onclick = () => {
    $('save').download = 'world-' + world.settings.seed + '-' + layer + '-' + world.settings.terrainMode + '.png';
    $('dimensions').textContent = canvas.width + ' × ' + canvas.height + ' px';
    canvas.toBlob(blob => {
        if (!blob) return statusMessage('無法匯出圖片', true);
        $('preview').src = $('save').href = URL.createObjectURL(blob);
        $('export').showModal();
    });
};
$('export').onclose = () => URL.revokeObjectURL($('save').href);
