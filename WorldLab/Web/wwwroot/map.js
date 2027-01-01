'use strict';

const $ = id => document.getElementById(id);
const format = n => Math.round(n).toLocaleString('en-US');
const clamp = (v, a, b) => Math.max(a, Math.min(v, b));
const canvas = $('map'), stage = $('stage');
let world, layer = 'natural';
let zoom = 1, left = 0, topPx = 0, displayWidth, displayHeight, drag;
let viewWidth, viewHeight;

function readWorld(buffer, settings) {
    if (buffer.byteLength < 8) throw Error('地圖資料不完整');
    const [width, height] = new Int32Array(buffer, 0, 2);
    const n = width * height;
    // The web preview requests all fields, followed by the UTF-8 metadata.
    const end = 8 + n * 90;
    if (width < 2 || height < 2 || buffer.byteLength <= end) throw Error('地圖資料不完整，請重啟繪境服務並重新整理');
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
    const network = {
        streamOrder: new Uint8Array(buffer, 8 + n * 55, n),
        receiver: new Int32Array(buffer, 8 + n * 56, n),
        outlet: new Int32Array(buffer, 8 + n * 60, n),
        source: new Int32Array(buffer, 8 + n * 64, n),
        lengthKm: new Float32Array(buffer, 8 + n * 68, n)
    };
    const deposits = {
        thickness: new Float32Array(buffer, 8 + n * 72, n),
        load: new Float32Array(buffer, 8 + n * 76, n),
        landform: new Uint8Array(buffer, 8 + n * 80, n)
    };
    const forms = new Uint8Array(buffer, 8 + n * 81, n);
    const habitats = new Uint8Array(buffer, 8 + n * 82, n);
    const coasts = new Uint8Array(buffer, 8 + n * 83, n);
    const landPeak = new Int32Array(buffer, 8 + n * 84, n);
    const zones = new Uint8Array(buffer, 8 + n * 88, n);
    const magic = new Uint8Array(buffer, 8 + n * 89, n);
    const metadata = JSON.parse(new TextDecoder().decode(new Uint8Array(buffer, end)));
    if (!metadata.landRegions) throw Error('缺少島群資料，請重啟繪境服務並重新整理');
    if (!Array.isArray(metadata.deposits)) throw Error('缺少地底資源，請重啟繪境服務並重新整理');
    if (!Array.isArray(metadata.leyLines) || !Array.isArray(metadata.magicSources))
        throw Error('缺少魔力資料，請重啟繪境服務並重新整理');
    let land = 0, peak = 0, low = 0;
    for (const h of elevation) {
        if (h > 0) land++;
        peak = Math.max(peak, h);
        low = Math.min(low, h);
    }
    return { width, height, original, elevation, temperature, rainfall, humidity, evaporation, runoff, flow, river, lake, catchment,
        soil, biome, bonus, land, peak, low, settings, ids, crust, relief, features, forms, habitats, coasts, landPeak, zones, magic, ...network, ...deposits, ...metadata };
}

// Matches TileWorld.Core.Biome. The two water categories have no soil.
const biomes = [
    ['海洋','14354d'],
    ['湖泊','489fc5'],
    ['沙漠','f2cb87','土壤濕度低於 12，水分極少，地表以裸地為主。'],
    ['灌叢','c89762','土壤濕度 20 至未滿 29。比半荒漠濕潤，仍以耐旱灌木為主。'],
    ['草原','b4c765','土壤濕度 36 至未滿 47，年均氣溫低於 19 °C，樹木稀少的開闊草地。'],
    ['莽原','dfb848','年均氣溫至少 19 °C、土壤濕度 36 至未滿 52。未成林的炎熱草地，優先歸為莽原。'],
    ['溫帶林','508844','年均氣溫 9 至未滿 19 °C 的森林。土壤濕度低於 76 或年雨量不足 1,400 mm，未達溫帶雨林條件。'],
    ['熱帶林','80b445','年均氣溫至少 19 °C 的森林。土壤濕度低於 76 或年雨量不足 1,700 mm，未達熱帶雨林條件。'],
    ['熱帶雨林','136448','年均氣溫至少 19 °C、土壤濕度至少 76、年雨量至少 1,700 mm 的暖濕森林。'],
    ['針葉林','286361','年均氣溫 2 至未滿 5 °C，水分足以成林的寒冷地帶。'],
    ['苔原','a9b6ac','年均氣溫低於 2 °C、海拔不超過 2,200 m。排除冰雪與裸岩後，以低矮植被為主。'],
    ['高山草甸','9dc4a0','年均氣溫低於 2 °C、海拔超過 2,200 m 的寒冷草地。氣溫 2 至未滿 7 °C 時，限海拔超過 2,500 m 的非濕地。'],
    ['裸岩','938680','排除冰雪後，坡度超過 230 m/km 或年均氣溫低於 −8 °C。低於 2 °C 且土壤濕度低於 14，或海拔超過 2,800 m 且濕度低於 18，也會形成裸岩。'],
    ['冰雪','f0f7ff','年均氣溫低於 −6 °C、年雨量至少 140 mm。水分足以形成冰雪覆蓋。'],
    ['濕地','42c6ab','坡度低於 12 m/km、土壤濕度至少 81，河湖補水充足但未成林的平緩地帶。'],
    ['綠洲','b5ee57','年均氣溫至少 9 °C。原本土壤濕度低於 24，靠河湖補水升至 42 以上的綠地。'],
    ['濕潤草甸','82da73','土壤濕度至少 47、樹木稀少的濕潤草地。年均氣溫達 19 °C 時，濕度需至少 52 才會脫離莽原。'],
    ['乾燥草原','cea760','土壤濕度 29 至未滿 36。介於灌叢和一般草原之間，草本植物耐旱。'],
    ['疏林草原','88a54e','土壤濕度至少 36，樹木零散分布，尚未成林。炎熱且較乾的地區優先歸為莽原。'],
    ['河漫草甸','a3edaf','有河湖補水的沖積平原，坡度低於 20 m/km、土壤濕度至少 45，植被以草本為主。'],
    ['河岸林','18865b','有河湖補水、坡度低於 20 m/km、土壤濕度至少 45 的森林。位於沖積平原或河流流量達 10 m³/s 的地方。'],
    ['半荒漠','e1b78d','土壤濕度 12 至未滿 20。比沙漠稍濕，只有零星耐旱植被。'],
    ['針闊混合林','598774','年均氣溫 5 至未滿 9 °C 的森林，介於寒冷的針葉林與較暖的溫帶林之間。'],
    ['溫帶雨林','126456','年均氣溫 9 至未滿 19 °C、土壤濕度至少 76、年雨量至少 1,400 mm 的濕潤森林。'],
    ['森林沼澤','2d777d','坡度低於 12 m/km、土壤濕度至少 81，河湖補水充足且能成林的濕地。'],
    ['火山荒地','c26a54','活火山口與部分寄生火山的裸地。熔岩覆蓋沿下坡延伸，遇到湖泊或海洋停止。']
].map(([name, hex, note]) => ({name, note, hex:'#' + hex, rgb:hex.match(/../g).map(c => parseInt(c,16))}));
const biomeGroups = [
    ['草原與莽原', [4,16,17,18,5]],
    ['森林', [6,22,9,23,7,8]],
    ['河岸與濕地', [19,20,14,24]],
    ['乾旱地帶', [2,21,3,15]],
    ['寒地與高山', [10,11,12,13,25]]
];

function habitatPercent(value, total) {
    const percent = total ? 100 * value / total : 0;
    return !percent ? '—' : percent < 0.1 ? '<0.1%' : percent.toFixed(1) + '%';
}

function habitatGroup(list, label, amount) {
    const heading = document.createElement('h3'), stat = document.createElement('span');
    stat.textContent = amount;
    heading.append(label, stat);
    const group = document.createElement('div');
    group.className = 'habitats';
    group.setAttribute('role','group');
    group.setAttribute('aria-label',label);
    list.append(heading, group);
    return group;
}

function habitatButton(group, id, type, value, total, title) {
    const button = document.createElement('button');
    button.type = 'button';
    button.dataset.id = id;
    button.disabled = !value;
    button.title = title;
    const dot = document.createElement('i'), share = document.createElement('span');
    dot.style.background = type.hex;
    share.textContent = habitatPercent(value, total);
    button.append(dot,type.name,share);
    group.append(button);
}

let focusBiome = 0;
function updateBiomes() {
    const counts = new Uint32Array(biomes.length);
    for (const id of world.biome) counts[id]++;
    const total = world.biome.length - counts[0] - counts[1];
    if (!counts[focusBiome]) focusBiome = 0;
    const list = $('biomeList');
    list.replaceChildren();
    const cellArea = world.settings.widthKm * world.settings.heightKm / ((world.width - 1) * (world.height - 1));
    for (const [label, ids] of biomeGroups) {
        const count = ids.reduce((sum, id) => sum + counts[id], 0);
        if (!count) continue;
        const group = habitatGroup(list, label, habitatPercent(count, total));
        for (const id of ids) {
            if (!counts[id]) continue;
            habitatButton(group, id, biomes[id], counts[id], total,
                biomes[id].name + ' · ' + format(counts[id] * cellArea) + ' km²\n' + biomes[id].note);
        }
    }
    if (!total) list.textContent = '全圖為水域';
    $('biomeStats').hidden = false;
}
$('biomeList').onclick = event => {
    const button = event.target.closest('button');
    if (!button) return;
    const id = Number(button.dataset.id);
    showHabitats(false, layer === 'biome' && focusBiome === id ? 0 : id);
};
$('allBiomes').onclick = () => showHabitats(false);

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
    elevation: [[0,'3e7663'],[600,'9bbd71'],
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

function showMapKey(keys) {
    const legend = document.createElement('span');
    for (const [label, color] of keys) {
        const item = document.createElement('b'), swatch = document.createElement('i');
        swatch.style.background = color;
        item.append(swatch, label);
        legend.append(item);
    }
    $('legend').replaceChildren(legend);
}

function paint() {
    if (!world) return;
    const {width, height, river, lake, catchment, original} = world;
    const z = world.elevation;
    canvas.width = width;
    canvas.height = height;
    const ctx = canvas.getContext('2d'), image = ctx.createImageData(width, height);
    $('legend').classList.toggle('plates', layer === 'plates');
    $('legend').classList.toggle('biome', layer === 'biome');
    const zones = layer === 'zones';
    $('legend').classList.toggle('resources', layer === 'resources');
    $('legend').classList.toggle('watersheds', layer === 'watersheds' || layer === 'sediment' || zones || layer === 'magic');
    if (layer === 'magic') return paintMagic(ctx, image);
    if (layer === 'resources') return paintResources(ctx, image);
    if (layer === 'elevation') return paintElevation(ctx, image);
    if (layer === 'biome' && aquaticMode) return paintAquatic(ctx, image);
    if (layer === 'sediment') return paintSediment(ctx, image);
    if (layer === 'plates') return paintPlates(ctx, image);
    if (layer === 'watersheds') return paintWatersheds(ctx, image);
    const volcanic = layer === 'volcanoes';
    const colors = ramps[volcanic || zones ? 'natural' : layer], pixels = image.data;
    const climate = climateLayers[layer] && world[layer], natural = layer === 'natural' || volcanic;
    const ground = natural ? naturalLandColors(world) : null;
    const multiplier = layer === 'rainfall' ? 1 : 100;
    const crust = layer === 'crust';
    const relief = layer === 'relief', edges = $('reliefEdges').checked;
    const hydro = layer === 'water', erosion = layer === 'erosion';
    const balance = layer === 'balance';
    const biome = layer === 'biome', soil = layer === 'soil';
    const overlays = !crust && !relief && !erosion;
    for (let x = 0; x < width; x++) {
        for (let y = 0; y < height; y++) {
            // C# stores x * height + y, north up. Canvas stores rows, south down.
            const i = x * height + y, h = z[i], dst = ((height - y - 1) * width + x) * 4;
            const border = x === 0 || y === 0 || x === width - 1 || y === height - 1;
            const slope = border ? 0 : z[i + height] - z[i - height] + z[i - 1] - z[i + 1];
            let shade = 1 + slope / (230 + Math.abs(slope)) *
                (climate ? 0.14 : h > 0 ? 0.65 : 0.32);
            if (climate && !catchment[i]) shade = 0.52;
            if (!natural && !zones && !climate && !balance && !soil && !biome && !border && h > 0 &&
                Math.floor(h / 500) !== Math.floor(z[i - 1] / 500)) shade *= 0.85;
            if (crust) shade = 1;
            if (relief) {
                const coast = !border && ((h > 0) !== (z[i + 1] > 0) || (h > 0) !== (z[i + height] > 0));
                const edge = edges && !border && (world.ids[i] !== world.ids[i + 1] || world.ids[i] !== world.ids[i + height]);
                shade = edge ? 0.26 : coast ? 2.05 : h > 0 ? 1.37 : 1;
                shade += (1 - shade) * (edge || coast ? 0 : Math.min(1, Math.abs(world.relief[i]) / 900));
            }
            const isLake = overlays && lake[i] > 0;
            if (hydro) shade = 1 + (shade - 1) * 0.44;
            if (balance) shade = 1 + (shade - 1) * 0.15;
            if (soil || biome) shade = 1 + (shade - 1) * (soil ? 0.18 : 0.52);
            if (erosion) shade = catchment[i] ? 1 : 0.42;
            const value = soil ? world.soil[i] * 100 : balance ? world.rainfall[i] - world.evaporation[i]
                : erosion ? (catchment[i] ? original[i] - h + world.thickness[i] : 0)
                : relief ? world.relief[i] : crust ? world.crust[i]
                : climate ? climate[i] * multiplier : catchment[i] ? Math.max(1, h) : h;
            const idx = 3 * (12000 + clamp(Math.round(value), -12000, 12000));
            const water = overlays && river[i] > 0 ? (hydro ? 1 : 0.64 + 0.36 * river[i]) : 0;
            const depth = isLake ? Math.min(1, Math.sqrt(lake[i] / 300)) : 0;
            const covered = ground && world.biome[i] >= 2;
            const zone = zones && world.zones[i];
            const dim = zones && zoneFocus && (zoneSelection ? !zoneSelection.mask[i] : zone !== zoneFocus);
            if (zones) shade = 1 + (shade - 1) * 0.55;
            if (covered && shade > 1) {
                // Compress highlights as the brightest channel approaches
                // white, preserving the colour of sunlit sand and snow.
                const k = 3 * i;
                const peak = Math.max(ground[k], ground[k+1], ground[k+2]);
                const light = shade - 1;
                shade = 1 + light * (255 - peak) / (255 - peak + light * peak);
            }
            for (let c = 0; c < 3; c++) {
                let color = zone ? terrainTypes[zone].rgb[c] * shade
                    : covered ? ground[3*i+c] * shade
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
                if (dim || (biome && focusBiome && focusBiome !== world.biome[i])) color = 0.23 * color + [7,18,26][c];
                pixels[dst + c] = color;
            }
            pixels[dst + 3] = 255;
        }
    }
    ctx.putImageData(image, 0, 0);
    if (zones) return showMapKey(terrainTypes.slice(1).map(type => [type.name, type.hex]));
    if (volcanic) return paintVolcanoes(ctx);
    if (ground) {
        paintLava(ctx);
        if (selectedLand) paintLandSelection(ctx);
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
    if (!w || !h) return;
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
    placePeakMarker();
    const maxKm = Math.min(110, w / 5) / scale;
    const power = 10 ** Math.floor(Math.log10(maxKm));
    const km = [5, 2, 1].find(v => v * power <= maxKm) * power;
    $('scale').textContent = km + ' km';
    $('scale').style.width = km * scale + 'px';
}

function fit() { zoom = 1; place(); }
function mapCell(event) {
    const rect = canvas.getBoundingClientRect();
    const x = Math.floor((event.clientX - rect.left) / rect.width * world.width);
    const y = Math.floor((rect.bottom - event.clientY) / rect.height * world.height);
    if (x < 0 || x >= world.width || y < 0 || y >= world.height) return -1;
    return x * world.height + y;
}
function samplePosition(index) {
    return {
        x: (Math.floor(index / world.height) + 0.5) / world.width * displayWidth,
        y: (1 - (index % world.height + 0.5) / world.height) * displayHeight
    };
}
function locateSample(index, magnification = 12) {
    zoom = magnification;
    place();
    const {x, y} = samplePosition(index);
    left = viewWidth / 2 - x;
    topPx = viewHeight / 2 - y;
    place();
    if (basinMobile.matches) window.scrollTo(0, 0);
}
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
    if (!event.isPrimary || event.button !== 0 || event.target.closest('button')) return;
    stage.setPointerCapture(event.pointerId);
    drag = {x:event.clientX, y:event.clientY, left, topPx, moved:false};
};
stage.onpointerup = event => {
    if (!event.isPrimary || !drag || drag.moved || !world) return;
    if (layer === 'natural') pickLand(event);
    if (layer === 'zones') pickTerrain(event);
    if (layer === 'resources') pickResource(event);
    if (layer === 'magic') pickMagic(event);
    if (layer === 'watersheds' || layer === 'water') pickWatershed(event);
};
stage.onlostpointercapture = () => { drag = null; };
function hint() {
    let text = '滾輪縮放 · 拖曳移動 · 指向地圖查看數值';
    if (layer === 'zones') text = '點地圖查看單一地形區域 · 點水域顯示全部';
    if (layer === 'resources') text = resourceHint();
    if (layer === 'magic') text = magicHint();
    if (layer === 'natural') text = !selectedLand ? '點陸地查看大陸與島嶼 · 指向地圖查看生態'
        : selectedLand.members ? '金色圓環標示全群最高點 · 點島嶼查看詳情' : '金色圓環標示最高點 · 點海洋顯示全部';
    if (layer === 'volcanoes') text = '三角形為火山，外圈表示火山島，菱形為熱泉 · 指向標記查看細節';
    if (layer === 'volcanoes' && volcanicFocus >= 6) text = '圓環標示位置，橙紅色為實際熔岩範圍 · 指向圓環查看面積';
    if (layer === 'elevation') text = '指向地圖查看海拔與水深 · 在「地圖資料 → 海洋」凸顯地貌';
    if (layer === 'biome') text = '點選「地圖資料 → 生態」的色塊凸顯分布 · 再點一次顯示全部';
    if (layer === 'biome' && aquaticMode) text = '指向水域查看生態 · 在「地圖資料 → 生態」凸顯分布';
    if (layer === 'soil') text = '指向陸地查看土壤濕度與河湖補水貢獻';
    if (world && climateLayers[layer])
        text = climateLayers[layer] + ' · 盛行' + winds[world.settings.windFrom] + ' · 海域以深色顯示';
    if (layer === 'water') text = '青綠外流湖 · 紫色內流湖' +
        (world?.outlet ? ' · 點河道追蹤流域' : '');
    if (layer === 'watersheds') text = world?.channelKm
        ? '只標示有可見河道的流域 · 點背景清除選取' : '目前沒有可見河道';
    if (layer === 'balance') text = '橙色偏乾 · 藍綠色偏濕 · 上游來水仍可穿越乾區';
    if (layer === 'erosion') text = '顏色代表地面降低的高度 · 指向地圖查看侵蝕前後海拔';
    if (layer === 'sediment') text = $('showMouths').checked
        ? '圓點為入海口，方點為入湖口 · 指向地圖查看堆積厚度'
        : '指向地圖查看堆積厚度、原水深與輸砂量';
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
    if (!world || !event.isPrimary) return;
    if (drag) {
        const dx = event.clientX - drag.x, dy = event.clientY - drag.y;
        if (!drag.moved && Math.hypot(dx, dy) < 4) return;
        drag.moved = true;
        left = drag.left + dx;
        topPx = drag.topPx + dy;
        place();
    }
    if (layer === 'watersheds') return inspectWatershed(event);
    if (layer === 'resources') return inspectResource(event);
    if (layer === 'magic') return inspectMagic(event);
    const rect = canvas.getBoundingClientRect();
    const u = (event.clientX - rect.left) / rect.width, v = (rect.bottom - event.clientY) / rect.height;
    if (u < 0 || u > 1 || v < 0 || v > 1) return hint();
    const {width, height, settings, original, elevation, temperature, lake, catchment} = world;
    // Pick the same rendered raster cell on either side of a habitat boundary.
    const x = Math.min(width - 1, Math.floor(u * width)), y = Math.min(height - 1, Math.floor(v * height));
    const i = x * height + y;
    const pool = world.lavaCells.get(i);
    if (layer === 'zones' && world.zones[i]) {
        $('inspect').textContent = terrainTypes[world.zones[i]].name + '　海拔 ' + format(elevation[i]) +
            ' m　' + biomes[world.biome[i]].name + '　' + temperature[i].toFixed(1) + ' °C';
        return;
    }
    if (pool && (layer === 'natural' || (layer === 'volcanoes' && showLavaPool(pool, volcanicFocus))))
        return inspectLava(pool);
    if (layer === 'elevation') return inspectDepth(i);
    if (layer === 'volcanoes') return inspectVolcano(x, y);
    if (layer === 'sediment') return inspectSediment(u, v);
    if (layer === 'biome' && aquaticMode) return inspectAquatic(u, v, x, y);
    if (layer === 'natural' && world.habitats[i]) return describeHabitat(i);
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
    if (layer === 'erosion') {
        const bed = catchment[i] ? elevation[i] - world.thickness[i] : original[i];
        $('inspect').textContent = '原始 ' + format(original[i]) + ' m　侵蝕後 ' + format(bed) +
            ' m　下切 ' + format(Math.max(0, original[i] - bed)) + ' m';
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
    const coast = layer === 'natural' && world.coasts[i] ? coastType(i).name + '（推估）　' : '';
    const terrain = layer === 'crust' ? '' : landformLabel(world.landform[i]);
    $('inspect').textContent = coast + (terrain ? terrain + '　' : '') + cover + 'X ' + format(x * settings.widthKm / (width - 1)) + '  Y ' +
        format(y * settings.heightKm / (height - 1)) + ' km　海拔 ' + format(elevation[i]) +
        ' m　' + temperature[i].toFixed(1) + ' °C';
};
function flowLabel(value) {
    return (value > 0 && value < 0.1 ? '<0.1' : value.toFixed(1)) + ' m³/s';
}
const layerTopics = {
    resources:'resourceReport',
    magic:'magicReport',
    zones:'terrainReport', elevation:'ocean', water:'rivers', watersheds:'rivers', sediment:'rivers',
    volcanoes:'volcanism', biome:'ecology', soil:'vegetation',
    crust:'land', plates:'tectonics', relief:'tectonics', erosion:'water',
    temperature:'climate', rainfall:'climate', humidity:'climate', balance:'climate'
};

function selectLayer(name, {keepPanel = false} = {}) {
    if (!keepPanel && layerTopics[name]) showGroup(layerTopics[name]);
    if (!keepPanel && name === 'watersheds') $('panels').scrollTop = 0;
    layer = name;
    if (layer !== 'resources' && world) resetResourceSelection();
    if (layer !== 'magic' && world) resetMagicSelection();
    if (layer !== 'zones' && zoneFocus) resetTerrainSelection();
    syncVolcanoSelection();
    if (layer !== 'watersheds') basinSelection = null;
    $('basinInfo').hidden = layer !== 'watersheds';
    $('sedimentInfo').hidden = layer !== 'sediment';
    syncDepthSelection();
    $('showMouths').parentElement.hidden = layer !== 'sediment';
    const selectedBiome = layer === 'biome' && !aquaticMode ? focusBiome : 0;
    for (const b of $('biomeList').querySelectorAll('button'))
        b.setAttribute('aria-pressed', Number(b.dataset.id) === selectedBiome);
    const type = biomes[selectedBiome];
    $('biomeNote').textContent = selectedBiome ? type.name + ' · ' + type.note : '';
    syncAquaticSelection();
    // Panel shortcuts can switch layer groups too. Keep the other group's
    // selection without briefly painting its previous layer.
    const active = $('modes').querySelector(`[data-layer="${layer}"]`).parentElement;
    for (const group of $('layerGroups').children) {
        const layers = $(group.getAttribute('aria-controls'));
        group.setAttribute('aria-pressed', layers === active);
        layers.hidden = layers !== active;
    }
    for (const button of [...active.children, ...$('riverLayers').children])
        button.setAttribute('aria-pressed', button.dataset.layer === layer);
    $('reliefEdges').parentElement.hidden = layer !== 'relief';
    $('boundaries').parentElement.hidden = $('arrows').parentElement.hidden = layer !== 'plates';
    hint();
    paint();
}
$('modes').onclick = event => {
    const button = event.target.closest('button');
    if (!button) return;
    if (button.dataset.layer) return selectLayer(button.dataset.layer);
    const panel = $(button.getAttribute('aria-controls'));
    selectLayer(panel.querySelector('[aria-pressed=true]').dataset.layer);
};
$('riverLayers').onclick = event => {
    const target = event.target.closest('button');
    if (!target) return;
    selectLayer(target.dataset.layer);
    if (basinMobile.matches) window.scrollTo(0, 0);
};
for (const id of ['boundaries','arrows','reliefEdges','showMouths'])
    $(id).onchange = () => selectLayer(layer, {keepPanel: true});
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
