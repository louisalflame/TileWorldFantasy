using System;
using System.Collections.Generic;
using System.Threading;

namespace TileWorld.Core
{
    // Stable ordering shared by the settings mask and the map legend.
    public enum ResourceKind : byte { Iron, Copper, Tin, Gold, Silver, Coal, Oil, RockSalt, Sulfur, Gems }
    public enum DepositSize : byte { Small, Medium, Large }
    public enum DepositRichness : byte { Poor, Normal, Rich }
    public enum DepositDepth : byte { Exposed, Shallow, Deep }

    public sealed class ResourceDeposit
    {
        public ResourceKind Kind { get; internal set; }
        public DepositSize Size { get; internal set; }
        public DepositRichness Richness { get; internal set; }
        public DepositDepth Depth { get; internal set; }
        public int Index { get; internal set; }
        public int[] Cells { get; internal set; }
    }

    // The final terrain supplies placement weights, never a new surface elevation.
    public sealed class WorldResources
    {
        public readonly List<ResourceDeposit> Deposits = new List<ResourceDeposit>();
        private static readonly int[] Frequency = { 40, 29, 20, 9, 14, 28, 18, 19, 16, 10 };
        // Additional sites on oceanic crust. Shelf oil remains in the original oil budget.
        private static readonly int[] OceanFrequency = { 5, 9, 0, 2, 3, 0, 0, 0, 7, 0 };

        internal WorldResources(WorldRaster map, WorldSettings p, CancellationToken token)
        {
            if (p.ResourceDensity == 0 || p.ResourceMask == 0) return;
            int w = map.Width, h = map.Height;
            double dx = (double)p.WidthKm / (w - 1), dy = (double)p.HeightKm / (h - 1);
            var zones = map.TerrainZones.Types;
            var land = new List<int>();
            var shelf = new List<int>();
            var ocean = new List<int>();
            bool Oceanic(int i)
            {
                int x = i / h, y = i % h;
                var form = map.Seafloor.Forms[i];
                return form != SeafloorForm.None && form != SeafloorForm.Shelf && map.Crust[i] < 128 &&
                    Math.Min(x, w - 1 - x) * dx > p.OceanBandKm && Math.Min(y, h - 1 - y) * dy > p.OceanBandKm;
            }
            for (int i = 0; i < zones.Length; i++)
            {
                if ((i & 8191) == 0) token.ThrowIfCancellationRequested();
                if (zones[i] != TerrainZone.Water && !map.Hydrology.IsLava(i)) land.Add(i);
                else if (map.Seafloor.Forms[i] == SeafloorForm.Shelf) shelf.Add(i);
                else if (Oceanic(i)) ocean.Add(i);
            }
            // More sites on larger maps, with a cap on the work per preview.
            double density = Math.Min(3, Math.Sqrt(land.Count * dx * dy / 3100000)) * p.ResourceDensity / 100;
            double seaDensity = Math.Min(3, Math.Sqrt(ocean.Count * dx * dy / 5000000)) * p.ResourceDensity / 100;
            double regionKm = 0.45 * Math.Sqrt((double)p.WidthKm * p.HeightKm);
            double concentration = p.ResourceConcentration / 100.0;
            double contrast = 18 * concentration * (0.3 + 0.7 * concentration);
            double scale = Math.Pow(p.WidthKm * (double)p.HeightKm / 8640000, 0.25);
            var occupied = new byte[zones.Length]; // One bit per depth.
            var visited = new int[zones.Length];
            var cells = new List<int>();
            int stamp = 0;
            for (int k = 0; k < Frequency.Length; k++)
            {
                if ((p.ResourceMask & (1 << k)) == 0) continue;
                var kind = (ResourceKind)k;
                bool rare = kind == ResourceKind.Gold || kind == ResourceKind.Silver || kind == ResourceKind.Gems;
                double rate = rare ? p.RareResourceRate / 100.0 : 1;
                int target = (int)Math.Round(Frequency[k] * density * rate);
                int marineTarget = (int)Math.Round(OceanFrequency[k] * seaDensity * rate);
                int fieldSeed = unchecked(p.Seed ^ (k + 1) * 73471);
                var random = new Random(unchecked(p.Seed * 397 + k * 100003 + 12433));
                for (int n = 0; n < target + marineTarget; n++)
                {
                    token.ThrowIfCancellationRequested();
                    bool marine = n >= target;
                    bool shelfOil = kind == ResourceKind.Oil && shelf.Count > 0 && random.NextDouble() < 0.35;
                    var candidates = marine ? ocean : shelfOil ? shelf : land;
                    if (candidates.Count == 0) continue;
                    int centre = -1;
                    double best = 0;
                    // Prefer suitable terrain without forcing every site onto the highest peaks.
                    for (int t = 0; t < 48; t++)
                    {
                        int i = candidates[random.Next(candidates.Count)];
                        // Keep the random sequence independent of shifts in placement.
                        double draw = random.NextDouble();
                        if (occupied[i] != 0) continue;
                        double weight = marine ? MarineSuitability(map, i, dx, dy) : Suitability(map, kind, i, dx, dy);
                        if (contrast > 0)
                        {
                            // A continuous field per resource crosses coastlines and straits.
                            double region = Noise.Octaves(fieldSeed, i / h * dx / regionKm, i % h * dy / regionKm, 2);
                            weight *= Math.Exp(contrast * region);
                        }
                        double score = weight * Math.Pow(draw, 5);
                        if (score > best) { best = score; centre = i; }
                    }
                    if (centre < 0) continue;
                    int depthRoll = random.Next(100);
                    bool rocky = zones[centre] == TerrainZone.Mountains || zones[centre] == TerrainZone.Hills;
                    var depth = marine ? (depthRoll < 55 ? DepositDepth.Shallow : DepositDepth.Deep)
                        : kind == ResourceKind.Oil ? (depthRoll < 30 ? DepositDepth.Shallow : DepositDepth.Deep)
                        : depthRoll < (rocky ? 35 : 20) ? DepositDepth.Exposed
                        : depthRoll < 72 ? DepositDepth.Shallow : DepositDepth.Deep;
                    int richness = random.Next(100);
                    double radius = (15 + 47 * Math.Pow(random.NextDouble(), 2)) * p.ResourceScale / 100;
                    double length = radius * scale;
                    var deposit = new ResourceDeposit {
                        Kind = kind, Index = centre, Depth = depth,
                        Richness = richness < 25 ? DepositRichness.Poor :
                            richness < 80 ? DepositRichness.Normal : DepositRichness.Rich
                    };

                    // Trace one connected footprint. A vein can fork, a seam spreads
                    // sideways and oil collects in a more rounded reservoir.
                    double angle = random.NextDouble() * Math.PI * 2;
                    double cos = Math.Cos(angle), sin = Math.Sin(angle);
                    bool vein = kind <= ResourceKind.Silver;
                    bool seam = kind == ResourceKind.Coal || kind == ResourceKind.RockSalt;
                    double width = length * (vein ? 0.17 : seam ? 0.52 : kind == ResourceKind.Oil ? 0.78 : 0.86);
                    int noise = random.Next(), bit = 1 << (int)depth;
                    int cx = centre / h, cy = centre % h;
                    stamp++;
                    cells.Clear();
                    void Visit(int x, int y)
                    {
                        int i = MathUtility.MapIndex(x, y, h);
                        if (visited[i] == stamp || (occupied[i] & bit) != 0) return;
                        visited[i] = stamp;
                        if (marine ? !Oceanic(i) : shelfOil ? map.Seafloor.Forms[i] != SeafloorForm.Shelf
                            : zones[i] == TerrainZone.Water || map.Hydrology.IsLava(i)) return;
                        double a = (x - cx) * dx, b = (y - cy) * dy;
                        double u = (a * cos + b * sin) / length;
                        double v = (b * cos - a * sin) / length;
                        double bend = vein ? 0.13 * Math.Sin(5 * u) : 0.08 * Math.Sin(3 * u);
                        double across = Math.Abs(v - bend);
                        if (vein && u > 0 && u < 0.72)
                            across = Math.Min(across, 1.35 * Math.Abs(v + u * 0.52));
                        double f = across * length / Math.Max(width, Math.Max(dx, dy));
                        double edge = 1 + 0.68 * Noise.Octaves(noise, 3 * u, 3 * v, 3);
                        if (u * u + f * f > edge) return;
                        occupied[i] |= (byte)bit;
                        cells.Add(i);
                    }
                    Visit(cx, cy);
                    for (int j = 0; j < cells.Count; j++)
                    {
                        int x = cells[j] / h, y = cells[j] % h;
                        if (x > 0) Visit(x - 1, y);
                        if (x + 1 < w) Visit(x + 1, y);
                        if (y > 0) Visit(x, y - 1);
                        if (y + 1 < h) Visit(x, y + 1);
                    }
                    deposit.Cells = cells.ToArray();
                    double area = cells.Count * dx * dy;
                    deposit.Size = area < 500 ? DepositSize.Small : area < 1900 ? DepositSize.Medium : DepositSize.Large;
                    Deposits.Add(deposit);
                }
            }
        }

        private static double MarineSuitability(WorldRaster map, int i, double dx, double dy)
        {
            int h = map.Height;
            foreach (int vent in map.Volcanism.Vents)
            {
                double x = (i / h - vent / h) * dx, y = (i % h - vent % h) * dy;
                if (x * x + y * y <= 60 * 60) return 18;
            }
            switch (map.Seafloor.Forms[i])
            {
                case SeafloorForm.Ridge: return 10;
                case SeafloorForm.Seamount: return 8;
                case SeafloorForm.Hills: return 2;
                default: return 1;
            }
        }

        private static double Suitability(WorldRaster map, ResourceKind kind, int i, double dx, double dy)
        {
            var zone = map.TerrainZones.Types[i];
            var biome = map.Ecology.Biomes[i];
            bool mountains = zone == TerrainZone.Mountains, basin = zone == TerrainZone.Basin;
            bool plain = zone == TerrainZone.Plain, upland = zone == TerrainZone.Plateau;
            bool deposits = map.Hydrology.Sediment.ThicknessM[i] > 0;
            bool volcanic = biome == Biome.VolcanicBarrens;
            if (kind == ResourceKind.Sulfur || kind == ResourceKind.Copper)
            {
                int h = map.Height;
                foreach (var site in map.Volcanism.Sites)
                {
                    if (site.Submarine) continue;
                    double x = (i / h - site.Index / h) * dx, y = (i % h - site.Index % h) * dy;
                    double reach = 30 + site.RadiusKm * 1.5;
                    if (x * x + y * y <= reach * reach) { volcanic = true; break; }
                }
            }
            switch (kind)
            {
                case ResourceKind.Oil: return zone == TerrainZone.Water || basin ? 8 : deposits ? 5 : plain ? 3 : 0;
                case ResourceKind.Coal: return basin || deposits ? 7 : plain ? 4 : mountains ? 0 : 1;
                case ResourceKind.RockSalt: return basin || biome == Biome.Desert ? 8 : plain ? 3 : 0.5;
                case ResourceKind.Sulfur: return volcanic ? 20 : mountains ? 2 : 0.4;
                case ResourceKind.Gold:
                case ResourceKind.Gems:
                    if (deposits || map.Rivers[i] > 0) return 9;
                    return mountains || upland ? 5 : 1;
                case ResourceKind.Copper: if (volcanic) return 10; break;
                case ResourceKind.Iron: if (upland) return 6; break;
            }
            return mountains ? 6 : zone == TerrainZone.Hills || upland ? 3 : 1;
        }
    }
}
