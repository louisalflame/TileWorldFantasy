'use strict';

const volcanicGroups = [
    ['活火山','#ff624f','火山口較完整，山坡可見沿谷地延伸的熔岩覆蓋。'],
    ['休眠火山','#ffa645','山坡逐漸受到侵蝕，植被依當地水分與溫度形成。'],
    ['死火山','#bdc5cb','較老的山體，山谷切割較深，部分火山口有崩塌缺口。'],
    ['海底火山','#c596ff','山頂仍在海面下的火山，含各種活動狀態。'],
    ['火山島','#65e7cf','從海底隆起、與大陸分離的火山。青綠外圈標示島嶼。'],
    ['深海熱泉','#ffe35b','洋脊及活火山附近的熱泉群，菱形標示中心。'],
    ['岩漿湖','#ff8136','活火山口內的封閉熔岩池，不計入湖泊與淡水補給。'],
    ['岩漿海','#ff4023','大型破火山口內面積至少 120 km² 的熔岩池。']
];
let volcanicFocus = -1, lavaCursor = 0;
const lavaGroup = pool => pool.isSea ? 7 : 6;
function matchesVolcano(site, group) {
    if (group < 0) return true;
    if (group >= 6) return site.pool && lavaGroup(site.pool) === group;
    if (site.vent) return group === 5;
    return group === 3 ? site.submarine : group === 4 ? site.island : site.state === group;
}

function summarizeVolcanoes() {
    const {volcanoes, vents, lavaPools} = world;
    const centers = new Map(lavaPools.map(pool => [pool.index, pool]));
    world.lavaCells = new Map();
    for (const pool of lavaPools)
        for (const i of pool.cells) world.lavaCells.set(i, pool);
    for (const site of volcanoes) {
        site.pool = centers.get(site.index);
        if (site.pool) site.pool.island = site.island;
    }
    lavaCursor = 0;
    world.volcanicMarkers = [...volcanoes, ...vents.map(index => ({index, vent:true}))];
    const list = $('volcanoList');
    list.replaceChildren();
    $('volcanoTotal').textContent = '火山 ' + format(volcanoes.length) + ' 座';
    volcanicGroups.forEach(([name, color, note], group) => {
        const n = world.volcanicMarkers.filter(s => matchesVolcano(s, group)).length;
        const button = document.createElement('button');
        button.type = 'button';
        button.title = note;
        button.disabled = !n;
        if (!n && group === volcanicFocus) volcanicFocus = -1;
        const swatch = document.createElement('i'), count = document.createElement('span');
        swatch.style.background = color;
        count.textContent = format(n) + (group >= 5 ? ' 處' : ' 座');
        button.append(swatch, name, count);
        button.onclick = () => showVolcanoes(layer === 'volcanoes' && volcanicFocus === group ? -1 : group);
        list.append(button);
    });
    $('volcanoStats').hidden = false;
}

function showVolcanoes(group) {
    volcanicFocus = group;
    lavaCursor = 0;
    selectLayer('volcanoes');
    if (window.matchMedia('(max-width:800px)').matches) window.scrollTo(0, 0);
}
$('allVolcanoes').onclick = () => showVolcanoes(-1);

function focusedPools() {
    return world.lavaPools.filter(pool => lavaGroup(pool) === volcanicFocus);
}
$('locateLava').onclick = () => {
    const pools = focusedPools();
    if (!pools.length) return;
    const pool = pools[lavaCursor++ % pools.length];
    locateSample(pool.index);
    inspectLava(pool);
    $('locateLava').textContent = pools.length > 1 ? '定位下一處（' + ((lavaCursor - 1) % pools.length + 1) + ' / ' + pools.length + '）' : '重新定位';
};

function syncVolcanoSelection() {
    if (!world) return;
    const focus = layer === 'volcanoes' ? volcanicFocus : -1;
    $('locateLava').hidden = focus < 6;
    if (focus >= 6) $('locateLava').textContent = '定位' + volcanicGroups[focus][0] + ' · ' +
        format(focusedPools().reduce((sum, pool) => sum + pool.areaKm2, 0)) + ' km²';
    Array.from($('volcanoList').children).forEach((b, i) => b.setAttribute('aria-pressed', i === focus));
    const peak = world.volcanoes.reduce((z, s) => Math.max(z, s.summitM), 0);
    $('volcanoNote').textContent = focus >= 0 ? volcanicGroups[focus][2] :
        !world.volcanoes.length ? '本圖沒有火山。' :
        (peak ? '最高火山 ' + format(peak) + ' m。' : '') + '活動狀態包含海底火山與火山島，兩者另列統計。';
}

function inspectLava(pool) {
    $('inspect').textContent = volcanicGroups[lavaGroup(pool)][0] + ' · 活火山　熔岩面海拔 ' +
        format(pool.levelM) + ' m　面積 ' + pool.areaKm2.toLocaleString('zh-TW',{maximumFractionDigits:2}) + ' km²';
}

function showLavaPool(pool, focus) {
    return focus < 1 || (focus === 4 && pool.island) || focus === lavaGroup(pool);
}

function paintLava(ctx, focus = -1) {
    const {height, lavaCells, elevation} = world;
    ctx.save();
    // Cool crust follows the real boundary. Draw it only on the land side.
    for (const [i, pool] of lavaCells) {
        if (!showLavaPool(pool, focus)) continue;
        for (const j of [i-1,i+1,i-height,i+height]) {
            if (lavaCells.has(j) || !world.catchment[j] || world.lake[j]) continue;
            ctx.fillStyle = '#301f24';
            ctx.fillRect(Math.floor(j / height), height - 1 - j % height, 1, 1);
        }
        const depth = pool.levelM - elevation[i];
        const heat = Math.min(1,depth / 320);
        const x = Math.floor(i / height), y = height - 1 - i % height;
        ctx.fillStyle = 'rgb(255,' + Math.round(53 + 143 * heat) + ',20)';
        ctx.fillRect(x,y,1,1);
    }
    ctx.restore();
}

function paintVolcanoes(ctx) {
    const {width, height, volcanicMarkers} = world;
    ctx.save();
    ctx.fillStyle = 'rgba(5,14,24,.62)';
    ctx.fillRect(0,0,width,height);
    paintLava(ctx, volcanicFocus);
    ctx.lineJoin = 'round';
    for (const site of volcanicMarkers) {
        if (!matchesVolcano(site, volcanicFocus)) continue;
        const x = Math.floor(site.index / height) + 0.5, y = height - 0.5 - site.index % height;
        if (site.pool && volcanicFocus >= 6) {
            ctx.strokeStyle = volcanicGroups[lavaGroup(site.pool)][1];
            ctx.lineWidth = 1;
            ctx.beginPath();
            ctx.arc(x,y,8,0,2*Math.PI);
            ctx.stroke();
            continue;
        }
        const id = site.vent ? 5 : site.submarine && (volcanicFocus < 0 || volcanicFocus === 3) ? 3 : site.state;
        ctx.fillStyle = volcanicGroups[id][1];
        if (site.island) {
            ctx.strokeStyle = volcanicGroups[4][1];
            ctx.lineWidth = 1.6;
            ctx.beginPath();
            ctx.arc(x,y,9,0,Math.PI*2);
            ctx.stroke();
        }
        ctx.beginPath();
        if (site.vent) {
            ctx.moveTo(x,y-5);
            ctx.lineTo(x+4,y);
            ctx.lineTo(x,y+5);
            ctx.lineTo(x-4,y);
        } else {
            ctx.moveTo(x,y-7);
            ctx.lineTo(x+7,y+5);
            ctx.lineTo(x-7,y+5);
        }
        ctx.closePath();
        ctx.strokeStyle = '#06101f';
        ctx.lineWidth = 2;
        ctx.stroke();
        ctx.fill();
    }
    ctx.restore();
    $('legend').textContent = volcanicFocus < 0 ? '▲ 火山　◎ 火山島　◆ 深海熱泉' : '凸顯 · ' + volcanicGroups[volcanicFocus][0];
}

function inspectVolcano(x,y) {
    const {height, volcanicMarkers, elevation} = world;
    let nearest, radius = 10;
    for (const site of volcanicMarkers) {
        if (!matchesVolcano(site, volcanicFocus)) continue;
        const d = Math.hypot(Math.floor(site.index / height) - x, site.index % height - y);
        if (d < radius) { nearest = site; radius = d; }
    }
    if (!nearest) return hint();
    const s = nearest;
    if (s.pool && volcanicFocus >= 6) return inspectLava(s.pool);
    if (s.vent) {
        $('inspect').textContent = '深海熱泉群　水深 ' + format(-elevation[s.index]) + ' m';
        return;
    }
    const shape = ['錐狀火山','盾狀火山','破火山口'][s.shape];
    const origin = ['板塊內熱點','碰撞山系','沿岸造山','海溝','島弧','裂谷','洋脊'][s.origin];
    const location = s.island ? '火山島' : s.submarine ? '海底火山' : '陸地火山';
    $('inspect').textContent = [location, shape, volcanicGroups[s.state][0], origin,
        (s.submarine ? '峰頂水深 ' : '峰頂海拔 ') + format(Math.abs(s.summitM)) + ' m',
        '半徑約 ' + format(s.radiusKm) + ' km'].join(' · ') +
        (world.vents.includes(s.index) ? ' · 深海熱泉群' : '');
}
