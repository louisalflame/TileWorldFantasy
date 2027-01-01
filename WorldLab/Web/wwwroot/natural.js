'use strict';

// TileWorld.Core.Biome order. The index ranges control colour interpolation
// within a biome only. The generator owns all classification decisions.
const landCover = [
    null, null,                         // ocean and lake
    ['f2d49c','dfb779', 0,18],          // desert
    ['dcb47b','b5a260',14,32],          // scrub
    ['c0b765','86a04d',26,56],          // grassland
    ['d5af5f','a8a750',26,56],          // savanna
    ['74984c','315f3b',46,95],          // temperate forest
    ['679849','236440',46,90],          // tropical forest
    ['286944','124c39',70,100],         // rainforest
    ['50735a','264d46',46,90],          // taiga
    ['b4a280','8e9977',15,85],          // tundra
    ['b6aa75','799572',15,85],          // alpine meadow
    ['a58b74','807e7c', 0,80],          // exposed rock
    ['d7e2e7','fafbf9', 0,85],          // snow
    ['6aab79','378a73',75,100],         // wetland
    ['93b34b','4a9e53',40,85],          // oasis
    ['8cbb55','5db660',47,92],         // moist meadow
    ['d4b46e','c3b860',29,36],         // dry steppe
    ['9ca54c','548946',36,85],         // wooded grassland
    ['a1c762','63be7b',45,88],         // flood meadow
    ['518d43','226947',45,90],         // riparian forest
    ['e2bc83','c5a261',12,20],         // semi-desert
    ['608a54','315e4b',44,92],         // mixed forest
    ['317455','15513e',76,100],        // temperate rainforest
    ['427d63','215b53',81,100],        // swamp forest
    ['74453c','453735', 0,100]         // volcanic barrens
].map(entry => {
    if (!entry) return null;
    const [dry, wet, low, high] = entry;
    const rgb = hex => hex.match(/../g).map(channel => parseInt(channel, 16));
    return {dry:rgb(dry), wet:rgb(wet), low, high};
});

// Cache unlit ground colours per map. Hillshade and river/lake overlays
// remain independent so toggling them never changes the ground texture.
function naturalLandColors(map) {
    if (map.ground) return map.ground;
    const {height, elevation, biome, soil, settings} = map;
    const base = new Uint8ClampedArray(3 * biome.length);
    const ground = new Uint8ClampedArray(base.length);
    const spacing = settings.widthKm / (map.width - 1);
    const rock = [149,134,117];
    // CoastalHabitat order. Keep the underlying vegetation visible.
    const shoreColors = [null, null, [235,214,164], [166,165,106], [173,154,136], [143,130,87], [24,101,87]];
    const offsets = [-height-1,-height,-height+1,-1,1,height-1,height,height+1];
    for (let i = 0; i < biome.length; i++) {
        const cover = landCover[biome[i]];
        if (!cover) continue;
        const wet = Math.max(0, Math.min(1, (soil[i] - cover.low) / (cover.high - cover.low)));
        for (let c = 0; c < 3; c++)
            base[3*i+c] = cover.dry[c] + (cover.wet[c] - cover.dry[c]) * wet;
    }
    // The map's outermost samples are always ocean. Feather transitions on
    // land, with less mixing across cliffs and in narrow riparian habitats.
    for (let i = 0; i < biome.length; i++) {
        const id = biome[i];
        if (!landCover[id]) continue;
        const h = elevation[i], k = 3*i;
        const localized = (id >= 12 && id <= 15) || id === 19 || id === 20 || id >= 24;
        let weight = localized ? 16 : 4;
        let r = base[k] * weight, g = base[k+1] * weight, b = base[k+2] * weight;
        let relief = 0;
        for (const offset of offsets) {
            const j = i + offset;
            if (biome[j] < 2) continue;
            const step = Math.abs(h - elevation[j]);
            relief = Math.max(relief, step);
            const w = 1 / (1 + step / 140);
            r += base[j*3] * w;
            g += base[j*3+1] * w;
            b += base[j*3+2] * w;
            weight += w;
        }
        // Steep uplands show rock through the vegetation. Only actual
        // coastal lowlands get sand, never inland basins at sea level.
        const cliff = id === 13 ? 0 : Math.max(map.coasts[i] === 1 ? 0.62 : 0,
            Math.min(0.68, Math.max(0, relief / spacing - 35) / 240));
        const coast = map.coasts[i], shoreColor = shoreColors[coast];
        const shore = coast === 6 ? 0.75 : localized ? 0 : coast === 3 ? 0.35
            : coast === 2 ? 0.72 * Math.max(0, 1 - Math.max(0, h) / 65) : 0.52;
        const grain = Math.imul(i ^ settings.seed, 0x45d9f3b);
        const tint = 1 + (((grain ^ (grain >>> 16)) & 255) / 255 - 0.5) * (id === 13 ? 0.035 : 0.11);
        for (let c = 0; c < 3; c++) {
            const mixed = (c === 0 ? r : c === 1 ? g : b) / weight;
            const surface = mixed + (rock[c] - mixed) * cliff;
            ground[k+c] = (shoreColor ? surface + (shoreColor[c] - surface) * shore : surface) * tint;
        }
    }
    return map.ground = ground;
}

function naturalLegend() {
    const examples = [['旱地',2],['草原',4],['森林',6],['岩地',12],['冰雪',13]];
    const row = document.createElement('span');
    row.className = 'coverKey';
    for (const [name, id] of examples) {
        const item = document.createElement('span'), swatch = document.createElement('i');
        const {dry,wet} = landCover[id];
        swatch.style.background = 'linear-gradient(to right,rgb(' + dry + '),rgb(' + wet + '))';
        item.append(swatch, name);
        row.append(item);
    }
    return row;
}
