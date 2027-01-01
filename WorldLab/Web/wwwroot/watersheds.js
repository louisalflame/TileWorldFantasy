'use strict';

let basinSelection = null;

// Keep the selected river immediately below the map on small screens.
const basinMobile = window.matchMedia('(max-width:800px)');
function placeBasinInfo() {
    if (basinMobile.matches) document.querySelector('aside').before($('basinInfo'));
    else $('riverLayers').after($('basinInfo'));
}
basinMobile.addEventListener('change', placeBasinInfo);
placeBasinInfo();

function outletName(end) {
    if (world.receiver[end] >= 0) return '入海';
    return world.lake[end] > 0 ? '內流湖' : '內流窪地';
}

function riverKind(i) {
    return world.source[i] === world.source[world.outlet[i]] ? '主河' : '支流';
}

// The outlet inherits a source if any visible channel drains to it,
// even when the outlet itself is under a lake.
function hasRiver(end) {
    return end >= 0 && world.source[end] >= 0;
}

// Snap thin channels in screen pixels, but never jump across a divide.
function basinHit(event) {
    const {width, height, streamOrder, outlet} = world;
    const rect = canvas.getBoundingClientRect();
    const sx = rect.width / width, sy = rect.height / height;
    const x = (event.clientX - rect.left) / sx, y = (rect.bottom - event.clientY) / sy;
    if (x < 0 || x >= width || y < 0 || y >= height) return -1;
    let hit = Math.floor(x) * height + Math.floor(y);
    if (!hasRiver(outlet[hit]) || streamOrder[hit] || world.lake[hit]) return hit;
    // At high zoom a wide painted bank can be several samples from its centre.
    const bank = layer === 'water' ? world.river[hit] * 3 + 0.75 : 0;
    const radius = Math.max(event.pointerType === 'touch' ? 9 : 5, bank * Math.max(sx, sy));
    let best = radius * radius;
    for (let a = Math.max(0, Math.floor(x - radius / sx)); a < Math.min(width, x + radius / sx); a++)
    for (let b = Math.max(0, Math.floor(y - radius / sy)); b < Math.min(height, y + radius / sy); b++) {
        const j = a * height + b;
        if (!streamOrder[j] || outlet[j] !== outlet[hit]) continue;
        const distance = ((a + 0.5 - x) * sx) ** 2 + ((b + 0.5 - y) * sy) ** 2;
        if (distance < best) {
            best = distance;
            hit = j;
        }
    }
    return hit;
}

function upstreamMask(point) {
    const {width, height, receiver} = world;
    const mask = new Uint8Array(receiver.length);
    const queue = [point];
    mask[point] = 1;
    for (const i of queue) {
        const x = Math.floor(i / height), y = i % height;
        for (let a = Math.max(0, x - 1); a <= Math.min(width - 1, x + 1); a++)
        for (let b = Math.max(0, y - 1); b <= Math.min(height - 1, y + 1); b++) {
            const j = a * height + b;
            if (receiver[j] === i && !mask[j]) {
                mask[j] = 1;
                queue.push(j);
            }
        }
    }
    return mask;
}

function pickWatershed(event) {
    const i = basinHit(event);
    if (i < 0) return;
    const end = world.outlet[i];
    const channel = world.streamOrder[i] > 0;
    if (layer === 'water' && !channel) return;
    if (!hasRiver(end) || basinSelection?.point === i) {
        if (basinSelection) clearWatershed();
        return;
    }
    basinSelection = {point:i, end, upstream:channel ? upstreamMask(i) : null};
    selectLayer('watersheds');
}

function clearWatershed() {
    basinSelection = null;
    paint();
    hint();
}
$('clearBasin').onclick = clearWatershed;

function inspectWatershed(event) {
    const i = basinHit(event);
    if (i < 0 || !hasRiver(world.outlet[i])) return hint();
    const end = world.outlet[i];
    const detail = world.streamOrder[i] ? riverKind(i) + ' · ' + world.streamOrder[i] + ' 級　' +
        flowLabel(world.flow[i]) : '流域面積 ' + format(world.catchment[end]) + ' km²';
    $('inspect').textContent = detail + '　' + outletName(end);
}

function showBasinDetails(basinCount) {
    const list = $('basinDetails');
    list.replaceChildren();
    $('clearBasin').hidden = !basinSelection;
    if (!basinSelection) {
        $('basinTitle').textContent = '主要流域 · ' + format(basinCount) + ' 個';
        list.textContent = basinCount
            ? '點彩色區域查看完整流域，點河道追蹤上游集水區與下游路徑。'
            : '目前沒有可見河道，沒有可標示的流域。';
        return;
    }
    const {point, end, upstream} = basinSelection;
    const {catchment, source, lengthKm, streamOrder, flow, elevation} = world;
    function row(label, value) {
        const term = document.createElement('dt'), detail = document.createElement('dd');
        term.textContent = label;
        detail.textContent = value;
        list.append(term, detail);
    }
    $('basinTitle').textContent = upstream ? riverKind(point) + ' · ' + streamOrder[point] + ' 級' : '流域資料';
    row('流域終點', outletName(end));
    row('全流域面積', format(catchment[end]) + ' km²');
    const head = source[upstream ? point : end];
    row(upstream ? riverKind(point) + '長度' : '主河長度', lengthKm[head].toFixed(1) + ' km');
    row('源頭海拔', format(elevation[head]) + ' m');
    if (upstream) {
        row('上游集水面積', format(catchment[point]) + ' km²');
        row('此處年均流量', flowLabel(flow[point]));
    }
    if (world.receiver[end] >= 0) row('年均入海流量', flowLabel(flow[end]));
}

const basinColors = [
    [88,153,131], [180,144,96], [96,133,170], [156,122,149],
    [121,154,91], [181,111,96], [71,146,157], [155,149,94],
    [113,115,165], [116,159,146], [175,129,128], [138,157,185]
];

function paintWatersheds(ctx, image) {
    const {width, height, outlet, streamOrder, receiver, source, elevation, lake} = world;
    const selected = basinSelection;
    let basinCount = 0;
    const pixels = image.data;
    const trunks = new Path2D(), branches = new Path2D(), otherRivers = new Path2D();
    const branchWidth = 1.4, trunkWidth = 2.3;
    const east = i => Math.floor(i / height) + 0.5;
    const north = i => height - i % height - 0.5;
    for (let x = 0; x < width; x++)
    for (let y = 0; y < height; y++) {
        const i = x * height + y, end = outlet[i];
        const dst = ((height - y - 1) * width + x) * 4;
        const dim = selected && selected.end !== end;
        let color = [13,39,59], shade = 1;
        if (end >= 0) {
            const slope = elevation[i + height] - elevation[i - height] + elevation[i - 1] - elevation[i + 1];
            shade += 0.23 * slope / (250 + Math.abs(slope));
            if (hasRiver(end)) {
                if (i === end) basinCount++;
                const hash = Math.imul(end + 1, 0x9e3779b1) >>> 0;
                color = basinColors[hash % basinColors.length];
                if (selected?.upstream?.[i]) color = [104,217,174];
                if (lake[i]) color = world.flow[i] ? [52,207,224] : [218,157,255];
                if (end !== outlet[i + 1] || end !== outlet[i + height]) shade *= 0.68;
            } else {
                color = lake[i] ? [48,85,106] : [73,88,94];
            }
            if (dim) shade *= 0.32;
            if (streamOrder[i]) {
                const line = dim ? otherRivers : source[i] === source[end] ? trunks : branches;
                line.moveTo(x + 0.5, height - y - 0.5);
                line.lineTo(east(receiver[i]), north(receiver[i]));
            }
        }
        for (let c = 0; c < 3; c++) pixels[dst + c] = color[c] * shade;
        pixels[dst + 3] = 255;
    }
    ctx.putImageData(image, 0, 0);
    ctx.lineJoin = ctx.lineCap = 'round';
    function stroke(path, color, size) {
        ctx.lineWidth = size + 1.6;
        ctx.strokeStyle = '#13324b';
        ctx.stroke(path);
        ctx.lineWidth = size;
        ctx.strokeStyle = color;
        ctx.stroke(path);
    }
    if (selected) {
        ctx.strokeStyle = '#6995aa99';
        ctx.lineWidth = branchWidth;
        ctx.stroke(otherRivers);
    }
    stroke(branches, '#5aceff', branchWidth);
    stroke(trunks, '#edffff', trunkWidth);
    if (selected?.upstream) {
        // Keep the branch and main channel widths through the confluence.
        const branch = new Path2D(), trunk = new Path2D();
        for (let i = selected.point; i !== selected.end;) {
            const path = source[i] === source[selected.end] ? trunk : branch;
            path.moveTo(east(i), north(i));
            i = receiver[i];
            path.lineTo(east(i), north(i));
        }
        stroke(branch, '#ffbe56', branchWidth);
        stroke(trunk, '#ffbe56', trunkWidth);
        function marker(i, color, radius) {
            ctx.beginPath();
            ctx.arc(east(i), north(i), radius, 0, Math.PI * 2);
            ctx.fillStyle = color;
            ctx.fill();
            ctx.lineWidth = 2;
            ctx.strokeStyle = '#123046';
            ctx.stroke();
        }
        marker(source[selected.point], '#68d9ae', 4);
        marker(selected.end, '#ffbe56', 4);
        marker(selected.point, '#ffffff', 5);
    }
    showBasinDetails(basinCount);
    if (!basinCount) {
        $('legend').replaceChildren();
        return;
    }
    const keys = selected?.upstream
        ? [['上游集水區','#68d9ae'],['下游路徑','#ffbe56']]
        : [['主河','#edffff'],['支流','#5aceff'],['內流湖','#da9dff']];
    showMapKey(keys);
}
