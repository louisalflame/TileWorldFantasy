using System;
using System.Collections.Generic;
using System.Threading;

namespace TileWorld.Core
{
    public sealed class VolcanoSite
    {
        public int Index { get; internal set; }
        public float SummitM { get; internal set; }
        public double RadiusKm { get; internal set; }
        public VolcanoShape Shape { get; internal set; }
        public VolcanoState State { get; internal set; }
        public TectonicFeature Origin { get; internal set; }
        public bool Island { get; internal set; }
        public bool Submarine { get; internal set; }
    }

    // Classify the sampled summit after incision, deposition and ocean relief.
    // A vent index represents a field of outlets, not an individual chimney.
    public sealed class WorldVolcanism
    {
        public readonly List<VolcanoSite> Sites = new List<VolcanoSite>();
        public readonly List<int> Vents = new List<int>();
        internal readonly AquaticHabitat[] Marine;

        internal WorldVolcanism(WorldRaster map, WorldField field, WorldEcology vegetation, CancellationToken token)
        {
            if (field.Volcanoes == null) return;
            var p = field.Settings;
            var water = map.Hydrology;
            var bed = water.BedM;
            int w = map.Width, h = map.Height;
            double dx = (double)p.WidthKm / (w - 1), dy = (double)p.HeightKm / (h - 1);
            Marine = new AquaticHabitat[bed.Length];
            var visited = new HashSet<int>();
            var queue = new Queue<int>();
            var offsets = new[] { -1, 1, -h, h };
            foreach (var c in field.Volcanoes.Centers)
            {
                token.ThrowIfCancellationRequested();
                double radius = c.Radius;
                int center = MathUtility.MapIndex((int)Math.Round(c.X / dx), (int)Math.Round(c.Y / dy), h);
                int peak = center, vent = -1;
                double closest = double.MaxValue;
                double Distance(int i)
                {
                    double x = i / h * dx - c.X, y = i % h * dy - c.Y;
                    return Math.Sqrt(x * x + y * y) / radius;
                }
                if (Distance(center) >= 1) continue;
                double reach = radius * c.Reach;
                int x0 = Math.Max(1, (int)((c.X - reach) / dx)), x1 = Math.Min(w - 2, (int)((c.X + reach) / dx));
                int y0 = Math.Max(1, (int)((c.Y - reach) / dy)), y1 = Math.Min(h - 2, (int)((c.Y + reach) / dy));
                int source = -1;
                double best = double.NegativeInfinity;
                for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    int i = MathUtility.MapIndex(x, y, h);
                    var surface = c.Sample(x * dx, y * dy);
                    if (surface.Profile <= 0) continue;
                    double d = surface.Distance;
                    if (d <= surface.Rim + 0.10 && bed[i] > bed[peak]) peak = i;
                    if (water.CatchmentKm2[i] == 0 && bed[i] < -200)
                    {
                        if (d > 0.7 && surface.Spur < 0.2) continue;
                        if (c.State != VolcanoState.Extinct)
                            Marine[i] = AquaticHabitat.SubmarineVolcano;
                        if (d < closest && c.State == VolcanoState.Active)
                        {
                            closest = d;
                            vent = i;
                        }
                    }
                    else if (c.State == VolcanoState.Active &&
                        water.CatchmentKm2[i] > 0 && water.LakeDepthM[i] == 0 && vegetation != null)
                    {
                        double exposure = Noise.Octaves(c.Seed ^ 987, x * dx / radius * 4, y * dy / radius * 4, 2);
                        if (d > surface.Rim + 0.075 + 0.18 * exposure && surface.Spur < 0.55) continue;
                        vegetation.Biomes[i] = Biome.VolcanicBarrens;
                        double score = bed[i] - c.Rise * Math.Abs(d - surface.Rim);
                        if (score > best) { best = score; source = i; }
                    }
                }
                if (source >= 0) TraceLava(source, c, Distance);
                bool submerged = water.CatchmentKm2[peak] == 0;
                Sites.Add(new VolcanoSite {
                    Index = center, SummitM = bed[peak], RadiusKm = radius, Shape = c.Shape,
                    State = c.State, Origin = c.Origin, Submarine = submerged,
                    Island = !submerged && c.MarineBase && IsIsland(peak, Distance, c.Reach)
                });
                if (vent >= 0) Vents.Add(vent);
            }
            // Also sample spreading ridges away from distinct volcanic cones.
            var r = new Random(p.Seed ^ 0x35d115);
            for (int a = 0; a < p.WidthKm; a += 75)
            for (int b = 0; b < p.HeightKm; b += 75)
            {
                int x = (int)Math.Round((a + 75 * r.NextDouble()) / dx);
                int y = (int)Math.Round((b + 75 * r.NextDouble()) / dy);
                if (x <= 0 || x >= w - 1 || y <= 0 || y >= h - 1) continue;
                int i = MathUtility.MapIndex(x, y, h);
                if (map.Features[i] == (byte)TectonicFeature.OceanRidge && map.TectonicM[i] > 100 &&
                    bed[i] < -200 && water.CatchmentKm2[i] == 0 && r.NextDouble() < p.VolcanoDensity * 0.003)
                    Vents.Add(i);
            }
            int reachX = (int)(5 / dx), reachY = (int)(5 / dy);
            for (int k = Vents.Count - 1; k >= 0; k--)
            {
                token.ThrowIfCancellationRequested();
                int i = Vents[k];
                if (Marine[i] == AquaticHabitat.HydrothermalVent) { Vents.RemoveAt(k); continue; }
                for (int x = -reachX; x <= reachX; x++)
                for (int y = -reachY; y <= reachY; y++)
                {
                    if (x * x * dx * dx + y * y * dy * dy > 25) continue;
                    int a = i / h + x, b = i % h + y;
                    if (a <= 0 || a >= w - 1 || b <= 0 || b >= h - 1) continue;
                    int j = MathUtility.MapIndex(a, b, h);
                    if (bed[j] < -200 && water.CatchmentKm2[j] == 0) Marine[j] = AquaticHabitat.HydrothermalVent;
                }
            }

            // Static lava cover follows steepest outward descent on the final
            // terrain. It cannot jump divides, cross water or create new streams.
            void TraceLava(int i, VolcanicField.Cone cone, Func<int, double> distance)
            {
                double remaining = cone.Radius * (cone.Shape == VolcanoShape.Shield ? 0.85 : 0.58);
                while (remaining > 0)
                {
                    double steepest = 0, from = distance(i);
                    int next = -1;
                    for (int a = -1; a <= 1; a++)
                    for (int b = -1; b <= 1; b++)
                    {
                        int j = i + a*h + b;
                        if (bed[j] >= bed[i] || distance(j) <= from || water.Distance(i,j) > remaining) continue;
                        double slope = (bed[i] - bed[j]) / water.Distance(i,j);
                        if (slope > steepest) { steepest = slope; next = j; }
                    }
                    if (next < 0 || water.CatchmentKm2[next] == 0 || water.LakeDepthM[next] > 0 ||
                        cone.Sample(next / h * dx, next % h * dy).Profile < 0.04) break;
                    vegetation.Biomes[next] = Biome.VolcanicBarrens;
                    remaining -= water.Distance(i, next);
                    i = next;
                }
            }

            // A new headland attached to the mainland is not an island.
            bool IsIsland(int start, Func<int, double> distance, double limit)
            {
                visited.Clear();
                queue.Clear();
                visited.Add(start);
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    if (distance(i) > limit) return false;
                    foreach (int offset in offsets)
                    {
                        int j = i + offset;
                        if (water.CatchmentKm2[j] > 0 && visited.Add(j)) queue.Enqueue(j);
                    }
                }
                return true;
            }
        }
    }
}
