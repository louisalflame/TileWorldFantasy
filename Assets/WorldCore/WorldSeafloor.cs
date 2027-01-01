using System;
using System.Threading;

namespace TileWorld.Core
{
    public enum SeafloorForm : byte
    {
        None, Shelf, Slope, Plain, Hills, Seamount, Canyon, Ridge, Trench
    }

    // Refine only connected sea on the final bed. The drainage solution, lake
    // floors, climate, dry land and the shallow delta-building zone are fixed.
    public sealed class WorldSeafloor
    {
        public readonly SeafloorForm[] Forms;
        private static double Smooth(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);

        internal WorldSeafloor(WorldRaster map, WorldSettings p, CancellationToken token)
        {
            var water = map.Hydrology;
            var bed = water.BedM;
            int w = map.Width, h = map.Height;
            double dx = (double)p.WidthKm / (w - 1), dy = (double)p.HeightKm / (h - 1);
            Forms = new SeafloorForm[bed.Length];
            var relief = new float[bed.Length];
            // Use the strongest overlapping cone or canyon cut, so a finer
            // sampling interval cannot multiply the height of an entire chain.
            void Stamp(double x, double y, double radius, double metres)
            {
                int x1 = Math.Min(w - 1, (int)((x + radius) / dx));
                int y1 = Math.Min(h - 1, (int)((y + radius) / dy));
                for (int a = Math.Max(0, (int)((x - radius) / dx)); a <= x1; a++)
                for (int b = Math.Max(0, (int)((y - radius) / dy)); b <= y1; b++)
                {
                    int i = MathUtility.MapIndex(a, b, h);
                    double u = (a * dx - x) / radius, v = (b * dy - y) / radius;
                    double weight = Smooth(1 - Math.Sqrt(u * u + v * v));
                    relief[i] = Math.Max(relief[i], (float)(weight * metres));
                }
            }

            // Seeded curved chains. Their foothills overlap, while summit
            // spacing and elevation vary along the track.
            uint state = unchecked((uint)p.Seed ^ 0x91A7D45Bu);
            double RandomUnit()
            {
                state = unchecked(1664525u * state + 1013904223u);
                return state / 4294967296.0;
            }
            int chains = (int)Math.Ceiling((double)p.WidthKm * p.HeightKm / 260000);
            for (int k = 0; k < chains; k++)
            {
                token.ThrowIfCancellationRequested();
                double x = RandomUnit() * p.WidthKm, y = RandomUnit() * p.HeightKm;
                double angle = 2 * Math.PI * RandomUnit(), curve = (RandomUnit() - 0.5) * 0.32;
                int peaks = 4 + (int)(RandomUnit() * 5);
                for (int j = 0; j < peaks; j++)
                {
                    double radius = 19 + 24 * RandomUnit();
                    Stamp(x, y, radius, 700 + 1900 * RandomUnit());
                    angle += curve + (RandomUnit() - 0.5) * 0.32;
                    x += radius * 1.25 * Math.Cos(angle);
                    y += radius * 1.25 * Math.Sin(angle);
                }
            }

            double Edge(double x, double y) =>
                Smooth((Math.Min(x, p.WidthKm - x) - p.OceanBandKm) / 95) *
                Smooth((Math.Min(y, p.HeightKm - y) - p.OceanBandKm) / 95);
            for (int a = 0; a < w; a++)
            {
                token.ThrowIfCancellationRequested();
                for (int b = 0; b < h; b++)
                {
                    int i = MathUtility.MapIndex(a, b, h);
                    if (water.CatchmentKm2[i] > 0) continue;
                    double x = a * dx, y = b * dy, depth = -bed[i], edge = Edge(x, y);
                    Forms[i] = depth <= 200 ? SeafloorForm.Shelf : SeafloorForm.Plain;
                    if (depth <= 40 || edge == 0) continue;
                    double motion = map.TectonicM[i];
                    bool ridge = map.Features[i] == (byte)TectonicFeature.OceanRidge && motion > 80;
                    bool trench = map.Features[i] == (byte)TectonicFeature.Trench && motion < -80;
                    // Vary the shelf break along the coast. Fade all changes
                    // before reaching either the mouths or the fixed ocean.
                    double shelf = Noise.Octaves(p.Seed ^ 5711, x / 270, y / 270, 3);
                    double margin = depth * (0.14 + shelf * 0.65) * Smooth((depth - 40) / 190)
                        * (1 - Smooth((depth - 250) / 2800));
                    double deep = Smooth((depth - 750) / 2450);
                    double basin = Noise.Octaves(p.Seed ^ 11311, x / 850, y / 850, 2);
                    double rough = Smooth((Noise.Octaves(p.Seed ^ 1357, x / 245, y / 245, 2) + 0.1) / 0.44);
                    double hills = rough * 450 * Noise.Octaves(p.Seed ^ 7159, x / 58, y / 58, 4);
                    double flanks = ridge ? Math.Min(1, motion / 500) * 410 *
                        Noise.Octaves(p.Seed ^ 1379, x / 46, y / 46, 3, true) : 0;
                    double peak = trench || ridge ? 0 : Math.Min(relief[i], depth * 0.67);
                    double rise = margin + deep * (1300 * basin - 270 + hills + peak) + flanks;
                    if (trench) rise = Math.Min(0, rise);
                    if (ridge) rise = Math.Max(0, rise);
                    depth = Math.Max(40, depth - edge * rise);
                    bed[i] = (float)-depth;
                    Forms[i] = trench ? SeafloorForm.Trench : ridge ? SeafloorForm.Ridge
                        : peak * deep * edge > 180 ? SeafloorForm.Seamount
                        : depth <= 200 ? SeafloorForm.Shelf : depth < 3000 ? SeafloorForm.Slope
                        : rough * edge > 0.38 ? SeafloorForm.Hills : SeafloorForm.Plain;
                }
            }

            // Follow the steepest descent from actual river mouths. Trace on
            // the uncut floor so one river cannot capture a later canyon.
            Array.Clear(relief, 0, relief.Length);
            for (int i = 0; i < bed.Length; i++)
            {
                if ((i & 4095) == 0) token.ThrowIfCancellationRequested();
                int j = water.Receiver[i];
                if (water.FlowM3S[i] < 30 || water.LakeDepthM[i] > 0 || j < 0 || water.CatchmentKm2[j] > 0) continue;
                double length = 0, power = Math.Min(1, Math.Sqrt(water.FlowM3S[i] / 450));
                while (length < 230 && bed[j] > -4300)
                {
                    int x = j / h, y = j % h;
                    if (x == 0 || y == 0 || x == w - 1 || y == h - 1) break;
                    double cut = (160 + 490 * power) * Smooth((-bed[j] - 40) / 500) * Smooth((4300 + bed[j]) / 1400);
                    Stamp(x * dx, y * dy, 6 + 9 * power, cut);
                    int next = -1;
                    double steepest = 0;
                    for (int a = x - 1; a <= x + 1; a++)
                    for (int b = y - 1; b <= y + 1; b++)
                    {
                        int k = MathUtility.MapIndex(a, b, h);
                        if (water.CatchmentKm2[k] > 0 || bed[k] >= bed[j]) continue;
                        double slope = (bed[j] - bed[k]) / water.Distance(j, k);
                        if (slope > steepest) { steepest = slope; next = k; }
                    }
                    if (next < 0) break;
                    length += water.Distance(j, next);
                    j = next;
                }
            }
            for (int i = 0; i < bed.Length; i++)
            {
                if (relief[i] <= 0 || bed[i] >= -40 || Forms[i] == SeafloorForm.None ||
                    Forms[i] == SeafloorForm.Trench || Forms[i] == SeafloorForm.Ridge) continue;
                double cut = relief[i] * Edge(i / h * dx, i % h * dy) * Smooth((-bed[i] - 40) / 260);
                bed[i] -= (float)cut;
                if (cut > 45) Forms[i] = SeafloorForm.Canyon;
            }
        }
    }
}
