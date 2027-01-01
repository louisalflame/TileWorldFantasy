'use strict';

const magicLevels = ['枯竭','稀薄','正常','充沛','濃郁'];
const magicColors = ['#26355d','#376fa4','#6f5fc2','#c066b8','#ffd98a'];
const magicRamp = ramp([[0,'131d34'],[10,'26355d'],[30,'376fa4'],[50,'6f5fc2'],
    [70,'c066b8'],[80,'f49294'],[90,'ffd98a'],[100,'fff7cc']]);
const magicBand = value => Math.min(4, Math.floor(value / 20));
let magicFocus = -1, magicIndex = -1;
const magicVisible = id => $(id).getAttribute('aria-pressed') === 'true';
const magicOrigin = site => site.geological ? '地質型' : '獨立型';

function summarizeMagic() {
    const {width, height, magic, leyLines, magicSources} = world;
    const counts = [0,0,0,0,0], area = (width-1) * (height-1);
    let total = 0;
    for (let i = 0; i < magic.length; i++) {
        const weight = (i < height || i >= magic.length-height ? 0.5 : 1) *
            (i%height === 0 || i%height === height-1 ? 0.5 : 1);
        counts[magicBand(magic[i])] += weight;
        total += magic[i] * weight;
    }
    $('magicTitle').textContent = world.settings.magicStrength ? '平均魔力 ' + (total/area).toFixed(1) + ' / 100' : '無魔力世界';
    $('magicBands').replaceChildren();
    magicLevels.forEach((level, j) => {
        const button = document.createElement('button'), dot = document.createElement('i');
        const range = document.createElement('small'), percent = document.createElement('span');
        button.type = 'button';
        dot.style.background = magicColors[j];
        range.textContent = (j*20) + '–' + (j === 4 ? 100 : j*20+19);
        percent.textContent = counts[j] && counts[j]/area < 0.0005 ? '<0.1%' : (counts[j]/area*100).toFixed(1) + '%';
        button.append(dot, level, range, percent);
        button.onclick = () => {
            magicFocus = magicFocus === j ? -1 : j;
            magicIndex = -1;
            updateMagicSelection();
            paint();
            if (basinMobile.matches) window.scrollTo(0,0);
        };
        $('magicBands').append(button);
    });
    for (const [id, label, items] of [['showLeyLines','地脈',leyLines],['showMagicSources','源泉',magicSources]]) {
        const button = $(id);
        button.textContent = label + ' ' + items.length;
        button.disabled = !items.length;
        button.title = '切換' + label + '標記 · 地質型 ' + items.filter(s => s.geological).length +
            ' · 獨立型 ' + items.filter(s => !s.geological).length;
    }
    $('magicNote').textContent = world.settings.magicStrength
        ? '點等級凸顯分布。地脈與源泉可分別隱藏。金色代表地質型，青色代表獨立型。'
        : '在「生成設定 → 魔力」提高世界魔力濃度後重新生成。';
    $('springPicker').hidden = !magicSources.length;
    $('springPicker').open = false;
    $('springList').replaceChildren();
    for (const site of [...magicSources].sort((a,b) => magic[b.index]-magic[a.index])) {
        const button = document.createElement('button');
        button.type = 'button';
        button.textContent = magicOrigin(site) + ' ' + (magicSources.indexOf(site)+1) + ' · ' +
            magicSurface(site.index) + '　' + magic[site.index];
        button.onclick = () => {
            $('showMagicSources').setAttribute('aria-pressed',true);
            magicFocus = -1;
            chooseMagic(site.index);
            locateSample(site.index, 3);
        };
        $('springList').append(button);
    }
    resetMagicSelection();
}

function magicSurface(i) {
    return world.biome[i] === 0 ? '海洋' : world.biome[i] === 1 ? '湖泊' : '陸地';
}
function magicDescription(i) {
    const value = world.magic[i], site = world.magicSources.findIndex(s => s.index === i);
    const name = site < 0 ? magicSurface(i) : magicOrigin(world.magicSources[site]) + '源泉 ' + (site+1) + ' · ' + magicSurface(i);
    return name + '　魔力 ' + value + ' · ' + magicLevels[magicBand(value)];
}
function placeMagicSummary() {
    if (basinMobile.matches && magicIndex >= 0) document.querySelector('aside').before($('magicSummary'));
    else $('magicReport').prepend($('magicSummary'));
}
basinMobile.addEventListener('change', placeMagicSummary);
function updateMagicSelection() {
    $('clearMagic').hidden = magicIndex < 0 && magicFocus < 0;
    Array.from($('magicBands').children).forEach((b,j) => b.setAttribute('aria-pressed', j === magicFocus));
    const details = $('magicDetails');
    details.replaceChildren();
    if (magicIndex >= 0) {
        const {settings, width, height} = world;
        const coords = document.createElement('small');
        coords.textContent = 'X ' + format(Math.floor(magicIndex/height)*settings.widthKm/(width-1)) +
            '　Y ' + format(magicIndex%height*settings.heightKm/(height-1)) + ' km';
        details.append(magicDescription(magicIndex),coords);
    }
    placeMagicSummary();
}
function resetMagicSelection() {
    magicIndex = magicFocus = -1;
    updateMagicSelection();
}
$('clearMagic').onclick = () => { resetMagicSelection(); paint(); };
for (const id of ['showLeyLines','showMagicSources']) {
    $(id).onclick = () => {
        $(id).setAttribute('aria-pressed', !magicVisible(id));
        hint();
        paint();
    };
}

function paintMagic(ctx, image) {
    const {width, height, magic, elevation:z, biome, leyLines, magicSources} = world;
    const pixels = image.data;
    for (let x = 0; x < width; x++)
    for (let y = 0; y < height; y++) {
        const i = x * height + y, dst = ((height-1-y)*width+x)*4;
        const inside = x && y && x < width-1 && y < height-1;
        const slope = inside ? z[i+height]-z[i-height]+z[i-1]-z[i+1] : 0;
        const land = biome[i] >= 2;
        const coast = land && inside && (biome[i-1]<2 || biome[i+1]<2 || biome[i-height]<2 || biome[i+height]<2);
        const dim = magicFocus >= 0 && magicBand(magic[i]) !== magicFocus;
        const light = (dim ? 0.22 : 1) * ((land ? 1.1 : 0.77) + (land ? 0.28 : 0.11)*slope/(350+Math.abs(slope)));
        const color = (12000 + magic[i])*3;
        for (let c = 0; c < 3; c++) pixels[dst+c] = (magicRamp[color+c] + (coast ? 53 : 0))*light;
        pixels[dst+3] = 255;
    }
    ctx.putImageData(image,0,0);
    const px = i => Math.floor(i/height)+0.5, py = i => height-0.5-i%height;
    const tint = site => site.geological ? '#ffe192' : '#7bf8eb';
    ctx.save();
    ctx.lineJoin = ctx.lineCap = 'round';
    if (magicVisible('showLeyLines')) for (const line of leyLines) {
        ctx.beginPath();
        for (const i of line.points) ctx.lineTo(px(i),py(i));
        ctx.globalAlpha = magicFocus < 0 ? 0.96 : 0.22;
        ctx.strokeStyle = '#201734bb';
        ctx.lineWidth = 3.2;
        ctx.stroke();
        ctx.strokeStyle = tint(line);
        ctx.lineWidth = 1.7;
        ctx.stroke();
    }
    if (magicVisible('showMagicSources')) for (const site of magicSources) {
        const i = site.index, x = px(i), y = py(i);
        ctx.globalAlpha = magicFocus < 0 || magicBand(magic[i]) === magicFocus ? 1 : 0.18;
        ctx.beginPath();
        for (let j = 0; j < 8; j++) {
            const a = j*Math.PI/4, r = j%2 ? 3 : 8;
            ctx.lineTo(x+r*Math.cos(a),y+r*Math.sin(a));
        }
        ctx.closePath();
        ctx.fillStyle = tint(site);
        ctx.strokeStyle = '#201734';
        ctx.lineWidth = 2;
        ctx.stroke();
        ctx.fill();
    }
    if (magicIndex >= 0) {
        ctx.globalAlpha = 1;
        ctx.beginPath();
        ctx.arc(px(magicIndex),py(magicIndex),10,0,2*Math.PI);
        ctx.strokeStyle = '#15172d';
        ctx.lineWidth = 3.5;
        ctx.stroke();
        ctx.strokeStyle = 'white';
        ctx.lineWidth = 1.7;
        ctx.stroke();
    }
    ctx.restore();
    showMapKey(magicLevels.map((label,k) => [label,magicColors[k]]));
}

function magicHint() {
    if (!world?.settings.magicStrength) return '無魔力世界 · 全圖濃度為 0';
    return '點地圖查看魔力' + (magicVisible('showMagicSources') && world.magicSources.length ? ' · 星形標示源泉' : '') +
        (magicVisible('showLeyLines') && world.leyLines.length ? ' · 細線標示地脈' : '');
}
function magicAt(event) {
    let index = mapCell(event);
    if (index < 0 || !magicVisible('showMagicSources')) return index;
    const rect = canvas.getBoundingClientRect();
    let best = Math.max(4*rect.width/world.width,event.pointerType === 'touch' ? 10 : 5);
    for (const site of world.magicSources) {
        const {x,y} = samplePosition(site.index);
        const distance = Math.hypot(event.clientX-rect.left-x,event.clientY-rect.top-y);
        if (distance < best) { index = site.index; best = distance; }
    }
    return index;
}
function inspectMagic(event) {
    const i = magicAt(event);
    $('inspect').textContent = i < 0 ? magicHint() : magicDescription(i);
}
function chooseMagic(i) {
    magicIndex = i;
    showGroup('magicReport');
    $('panels').scrollTop = 0;
    updateMagicSelection();
    paint();
}
function pickMagic(event) {
    const i = magicAt(event);
    chooseMagic(i === magicIndex ? -1 : i);
}
