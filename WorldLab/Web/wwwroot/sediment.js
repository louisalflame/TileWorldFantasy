'use strict';

// TileWorld.Core.RiverLandform flags. A mouth can also lie on a delta.
const plainFlag = 1, deltaFlag = 2, seaMouth = 4, lakeInlet = 8;

function landformLabel(flags) {
    const ground = flags & deltaFlag ? '三角洲' : flags & plainFlag ? '沖積平原' : '';
    const mouth = flags & seaMouth ? '入海口' : flags & lakeInlet ? '入湖口' : '';
    return [ground, mouth].filter(Boolean).join(' · ');
}

function paintSediment(ctx, image) {
    const {width, height, settings, landform, thickness, catchment, elevation, lake, streamOrder} = world;
    const outlets = [], inlets = [];
    let plains = 0, deltas = 0;
    for (let x = 0; x < width; x++)
    for (let y = 0; y < height; y++) {
        const i = x * height + y, flags = landform[i];
        const dst = 4 * ((height - 1 - y) * width + x);
        let color = [12,39,60], shade = 1;
        if (catchment[i]) {
            const slope = elevation[i + height] - elevation[i - height] + elevation[i - 1] - elevation[i + 1];
            color = [69,87,87];
            shade += 0.42 * slope / (230 + Math.abs(slope));
            if (lake[i]) color = [36,112,156];
            if (flags & plainFlag) {
                plains++;
                color = [255,203,100];
                shade = 0.7 + 0.3 * Math.min(1, Math.sqrt(thickness[i] / 6));
            }
            if (flags & deltaFlag) {
                deltas++;
                color = [255,117,73];
                shade = 1;
            }
            if (streamOrder[i]) {
                color = [95,218,255];
                shade = 1;
            }
            if (flags & seaMouth) outlets.push(i);
            if (flags & lakeInlet) inlets.push(i);
        } else if (thickness[i] > 0) color = [124,89,71];
        for (let c = 0; c < 3; c++) image.data[dst + c] = color[c] * shade;
        image.data[dst + 3] = 255;
    }
    ctx.putImageData(image, 0, 0);
    if ($('showMouths').checked) {
        ctx.lineWidth = 1.5;
        ctx.strokeStyle = '#112739';
        ctx.fillStyle = '#a7e9ff';
        for (const i of inlets) {
            const x = Math.floor(i / height) - 1.5, y = height - i % height - 2.5;
            ctx.fillRect(x, y, 4, 4);
            ctx.strokeRect(x, y, 4, 4);
        }
        ctx.fillStyle = '#fff7df';
        for (const i of outlets) {
            ctx.beginPath();
            ctx.arc(Math.floor(i / height) + 0.5, height - i % height - 0.5, 3.5, 0, Math.PI * 2);
            ctx.fill();
            ctx.stroke();
        }
    }
    const area = settings.widthKm * settings.heightKm / ((width - 1) * (height - 1));
    $('plainArea').textContent = format(plains * area) + ' km²';
    $('deltaArea').textContent = format(deltas * area) + ' km²';
    $('mouthCount').textContent = format(outlets.length) + '／' + format(inlets.length);
    $('supplyVolume').textContent = world.supplyKm3.toFixed(2);
    $('depositVolume').textContent = world.depositedKm3.toFixed(2);
    $('trappedVolume').textContent = world.trappedKm3.toFixed(2);
    $('exportVolume').textContent = world.exportedKm3.toFixed(2);
    showMapKey([['沖積平原','#ffcb64'],['三角洲','#ff7549']]);
}

function inspectSediment(u, v) {
    const {width, height, landform, thickness, load, elevation, catchment, lake} = world;
    const x = Math.min(width - 1, Math.floor(u * width)), y = Math.min(height - 1, Math.floor(v * height));
    let i = x * height + y;
    // Snap only to the footprint of a mouth symbol. Hide markers for exact sampling.
    if ($('showMouths').checked) {
        let best = 16;
        for (let a = Math.max(0, x - 4); a <= Math.min(width - 1, x + 4); a++)
        for (let b = Math.max(0, y - 4); b <= Math.min(height - 1, y + 4); b++) {
            const j = a * height + b;
            if (!(landform[j] & (seaMouth | lakeInlet))) continue;
            const d = (a + 0.5 - u * width) ** 2 + (b + 0.5 - v * height) ** 2;
            if (d < best) {
                best = d;
                i = j;
            }
        }
    }
    const name = landformLabel(landform[i]) || (!catchment[i] ? '海洋' : lake[i] ? '湖床' :
        thickness[i] > 0 ? '河岸堆積' : '陸地');
    const flow = landform[i] & (seaMouth | lakeInlet) ? '　年均流量 ' + flowLabel(world.flow[i]) : '';
    const origin = landform[i] & deltaFlag ? '　原水深 ' + (thickness[i] - elevation[i]).toFixed(1) + ' m'
        : load[i] > 0 ? '　輸砂 ' + (load[i] < 0.001 ? '<0.001' : load[i].toFixed(3)) + ' km³' : '';
    $('inspect').textContent = name + '　堆積 ' + thickness[i].toFixed(2) + ' m　地面 ' +
        format(elevation[i]) + ' m' + origin + flow;
}
