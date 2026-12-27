'use strict';

// Order matches BoundaryKind in the C# core.
const boundaryStyles = [
    ['靜止', '#c0cfda'], ['聚合', '#ff886e'], ['分離', '#58ffdb'], ['錯動', '#ffdb63']
];

function paintPlates(ctx, image) {
    const {width, height, elevation, ids, boundaries, plates, settings} = world;
    const colors = plates.map((_, i) => [0, 1, 2].map(c =>
        123 + 50 * Math.cos(i * 2.39996 + 2.9 - c * Math.PI * 2 / 3)));
    const lines = boundaryStyles.map(() => new Path2D());
    const showEdges = $('boundaries').checked;
    for (let x = 0; x < width; x++) {
        for (let y = 0; y < height; y++) {
            const i = x * height + y, row = height - 1 - y, id = ids[i];
            const dst = 4 * (row * width + x);
            const shade = elevation[i] > 0 ? 1.15 + Math.min(0.35, elevation[i] / 8000) : 0.72;
            for (let c = 0; c < 3; c++) image.data[dst + c] = colors[id][c] * shade;
            image.data[dst + 3] = 255;
            if (!showEdges) continue;
            // Visit each shared pixel edge once, without joining across the map perimeter.
            if (x + 1 < width && id !== ids[i + height]) {
                const path = lines[boundaries[id][ids[i + height]]];
                path.moveTo(x + 1, row);
                path.lineTo(x + 1, row + 1);
            }
            if (y + 1 < height && id !== ids[i + 1]) {
                const path = lines[boundaries[id][ids[i + 1]]];
                path.moveTo(x, row);
                path.lineTo(x + 1, row);
            }
        }
    }
    ctx.putImageData(image, 0, 0);
    ctx.lineCap = ctx.lineJoin = 'round';
    const legend = $('legend');
    legend.replaceChildren();
    if (showEdges) {
        ctx.lineWidth = 6;
        ctx.strokeStyle = '#10202f';
        for (const line of lines) ctx.stroke(line);
        ctx.lineWidth = 3;
        boundaryStyles.forEach(([name, color], i) => {
            ctx.strokeStyle = color;
            ctx.stroke(lines[i]);
            const label = document.createElement('span'), swatch = document.createElement('i');
            swatch.style.background = color;
            label.append(swatch, name);
            legend.append(label);
        });
    }

    // Use the same length scale for every arrow, including near map edges.
    const size = Math.min(1, Math.min(width, height) / 160,
        Math.sqrt(width * height / plates.length) / 145);
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.font = 'bold 17px sans-serif';
    ctx.strokeStyle = '#0c1c2a';
    ctx.fillStyle = '#fff';
    plates.forEach(({xKm, yKm, vx, vy}, i) => {
        ctx.save();
        const x = xKm / settings.widthKm * (width - 1);
        const y = (1 - yKm / settings.heightKm) * (height - 1);
        ctx.translate(x, y);
        ctx.scale(size, size);
        const speed = Math.hypot(vx, vy);
        if ($('arrows').checked && speed > 0) {
            ctx.save();
            // Keep the arrowhead legible even at the smallest nonzero strength.
            const end = Math.max(6, 27 * speed);
            const padX = (end * Math.abs(vx) / speed + 10) * size;
            const padY = (end * Math.abs(vy) / speed + 10) * size;
            ctx.translate((clamp(x, padX, width - padX) - x) / size,
                          (clamp(y, padY, height - padY) - y) / size);
            ctx.rotate(Math.atan2(-vy, vx));
            ctx.beginPath();
            ctx.moveTo(-end, 0);
            ctx.lineTo(end, 0);
            ctx.moveTo(end - 8, -7);
            ctx.lineTo(end, 0);
            ctx.lineTo(end - 8, 7);
            ctx.lineWidth = 8;
            ctx.stroke();
            ctx.lineWidth = 4;
            ctx.strokeStyle = '#fff';
            ctx.stroke();
            ctx.restore();
            // Offset the number perpendicular to the arrow.
            const side = vx < 0 ? -1 : 1;
            ctx.translate(side * 19 * vy / speed, side * 19 * vx / speed);
        }
        ctx.lineWidth = 5;
        ctx.strokeText(i + 1, 0, 0);
        ctx.fillText(i + 1, 0, 0);
        ctx.restore();
    });
}
