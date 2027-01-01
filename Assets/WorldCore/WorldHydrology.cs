using System;
using System.Collections.Generic;
using System.Threading;

namespace TileWorld.Core
{
    // A sampled drainage solution. The input and the continuous WorldField
    // remain intact, so other applications can choose their own sample spacing.
    public sealed partial class WorldHydrology
    {
        public readonly float[] BedM, LakeDepthM, CatchmentKm2, Rivers;
        public readonly int[] Receiver;
        public readonly WorldWatersheds Watersheds;
        public readonly WorldSediment Sediment;
        public int LakeCount { get; private set; }
        public double LakeAreaKm2 { get; private set; }
        public double ChannelKm { get; private set; }
        private readonly int width, height;
        internal int Width => width;
        internal int Height => height;
        private readonly double dx, dy, area;

        public WorldHydrology(WorldSettings settings, int width, int height, float[] elevationM,
            CancellationToken cancellation = default, bool waterBalance = false, bool watersheds = false,
            bool sediment = false)
            : this(settings, width, height, elevationM, cancellation, waterBalance, watersheds, sediment, null) { }

        // A bare external heightmap has no volcanic sources. When rerouting
        // a generated surface, retain its field so hot vents remain sinks.
        public WorldHydrology(WorldField field, int width, int height, float[] elevationM,
            CancellationToken cancellation = default, bool waterBalance = false, bool watersheds = false,
            bool sediment = false)
            : this(field.Settings, width, height, elevationM, cancellation, waterBalance, watersheds, sediment, field.Volcanoes) { }

        private WorldHydrology(WorldSettings settings, int width, int height, float[] elevationM,
            CancellationToken cancellation, bool waterBalance, bool watersheds, bool sediment, VolcanicField volcanoes)
        {
            settings.Validate();
            if (width < 2 || height < 2 || elevationM == null || (long)width * height != elevationM.Length)
                throw new ArgumentException("Invalid drainage dimensions.");
            this.width = width;
            this.height = height;
            dx = (double)settings.WidthKm / (width - 1);
            dy = (double)settings.HeightKm / (height - 1);
            area = dx * dy;
            BedM = (float[])elevationM.Clone();
            if (volcanoes != null)
            {
                foreach (var c in volcanoes.Centers)
                {
                    if (c.State != VolcanoState.Active) continue;
                    // A stable per-vent magma supply independent of rainfall and sample density.
                    double heat = (0.5 + 0.5 * Math.Sin(c.X * 17.3 + c.Y * 29.1 + c.Phase));
                    if (heat < (c.Shape == VolcanoShape.Caldera ? 0.31 : 0.62)) continue;
                    int center = MathUtility.MapIndex((int)Math.Round(c.X / dx), (int)Math.Round(c.Y / dy), height);
                    hotCraters[center] = c;
                }
            }
            var parameters = new RiverRouting.Settings
            {
                MIN_CATCHMENT = Math.Max(1f, (float)(settings.CatchmentKm2 / area)),
                MIN_HEADWATER_LENGTH = (float)(settings.HeadwaterKm / Math.Sqrt(area)),
                FLOW_CONVERGENCE = 0.65f,
                WIDTH_SCALE = 0.006f * settings.RiverWidth, MAX_WIDTH = 6,
                SLOPE_NARROWING = 40f / 24000
            };
            RiverRouting Route(bool flowOnly)
            {
                cancellation.ThrowIfCancellationRequested();
                var routing = new RiverRouting();
                var steps = routing.RunMetres(width, height, BedM, parameters, flowOnly);
                while (steps.MoveNext()) cancellation.ThrowIfCancellationRequested();
                return routing;
            }

            if (settings.ErosionStrength > 0)
                Incise(Route(true).Drainage, elevationM, settings.ErosionStrength / 100.0, cancellation);

            waterBalance |= watersheds || sediment;
            LakeDepthM = new float[BedM.Length];
            CatchmentKm2 = new float[BedM.Length];
            if (sediment)
            {
                Sediment = new WorldSediment(BedM.Length);
                if (settings.SedimentSupply > 0 && settings.ErosionStrength > 0 && settings.MoistureSupply > 0)
                {
                    // Include small lakes as sediment traps regardless of the display filter.
                    var probe = settings;
                    probe.MinLakeKm2 = 0;
                    var initial = Route(true).Drainage;
                    Receiver = initial.Receiver;
                    BalanceWater(initial, probe, cancellation);
                    Sediment.Transport(this, settings, elevationM, initial.FloodOrder, cancellation);
                    LavaPools.Clear();
                    lava = null;
                    Array.Clear(LakeDepthM, 0, LakeDepthM.Length);
                    Array.Clear(CatchmentKm2, 0, CatchmentKm2.Length);
                    LakeCount = ClosedLakeCount = 0;
                    LakeAreaKm2 = OceanInflowM3S = 0;
                }
            }
            var final = Route(waterBalance);
            var drainage = final.Drainage;
            Receiver = drainage.Receiver;
            if (waterBalance)
            {
                BalanceWater(drainage, settings, cancellation);
                // Drawing releases the flood order. Keep the final lake-adjusted order for analysis.
                var downstreamFirst = drainage.FloodOrder;
                var draw = final.DrawChannels(width, height, BedM, parameters);
                while (draw.MoveNext()) cancellation.ThrowIfCancellationRequested();
                if (watersheds)
                    Watersheds = new WorldWatersheds(this, downstreamFirst, drainage.VisibleChannel, cancellation);
                Sediment?.Classify(this, drainage.VisibleChannel, cancellation);
            }
            else
            {
                foreach (var basin in Basins(drainage.FilledHeight, null, cancellation))
                    if (!TryLava(basin, drainage.FilledHeight[basin[0]]))
                        FillLake(basin, drainage.FilledHeight[basin[0]], settings.MinLakeKm2);
            }
            Rivers = final.Surface;
            for (int i = 0; i < BedM.Length; i++)
            {
                if (drainage.FilledHeight[i] <= 0) continue;
                if (!waterBalance) CatchmentKm2[i] = (float)(drainage.Discharge[i] * area);
                if (LakeDepthM[i] > 0 || IsLava(i)) Rivers[i] = 0;
                else if (drainage.VisibleChannel[i]) ChannelKm += Distance(i, Receiver[i]);
            }
        }

        internal double Distance(int i, int j) => i / height == j / height ? dy
            : i % height == j % height ? dx : Math.Sqrt(dx * dx + dy * dy);

        private void Incise(RiverDrainage flow, float[] original, double strength, CancellationToken token)
        {
            // Implicit stream-power step. Downstream beds are solved first.
            // The fixed area scale is independent of the visible stream filter.
            var banks = new float[BedM.Length];
            foreach (int i in flow.FloodOrder)
            {
                if ((i & 8191) == 0) token.ThrowIfCancellationRequested();
                int next = flow.Receiver[i];
                if (next < 0 || original[i] < flow.FilledHeight[i]) continue;
                double floor = flow.FilledHeight[next] > original[next]
                    ? flow.FilledHeight[next] : Math.Max(0, BedM[next]);
                double drop = original[i] - floor;
                if (drop <= 0) continue;
                double catchment = area * flow.Discharge[i];
                double k = strength * 6 * Math.Sqrt(catchment / 600) / Distance(i, next);
                double cut = Math.Min(drop * k / (1 + k), strength * 950);
                BedM[i] = (float)(original[i] - cut);
                if (cut < 1) continue;
                // Spread part of the incision onto valley walls. Use the
                // strongest neighbour only, so junctions do not stack cuts.
                int x = i / height, y = i % height;
                for (int a = Math.Max(0, x - 1); a <= Math.Min(width - 1, x + 1); a++)
                for (int b = Math.Max(0, y - 1); b <= Math.Min(height - 1, y + 1); b++)
                {
                    int j = MathUtility.MapIndex(a, b, height);
                    if (j == i || original[j] <= original[i] || flow.FilledHeight[j] > original[j]) continue;
                    float side = (float)(cut * 0.52 / (1 + Distance(i, j) / 5));
                    banks[j] = Math.Max(banks[j], side);
                }
            }
            for (int i = 0; i < BedM.Length; i++)
                BedM[i] = Math.Min(BedM[i], original[i] - banks[i]);
        }

        private void FillLake(List<int> basin, float level, int minimumKm2)
        {
            int wet = 0;
            foreach (int i in basin) if (BedM[i] < level) wet++;
            if (wet == 0 || wet * area < minimumKm2) return;
            LakeCount++;
            LakeAreaKm2 += wet * area;
            foreach (int i in basin) LakeDepthM[i] = Math.Max(0, level - BedM[i]);
        }

        private IEnumerable<List<int>> Basins(float[] filled, List<int> order, CancellationToken token)
        {
            // A connected depression has one spill elevation. Filter the
            // entire basin, retaining even its shallow margins when accepted.
            var visited = new bool[BedM.Length];
            for (int n = 0; n < BedM.Length; n++)
            {
                if ((n & 8191) == 0) token.ThrowIfCancellationRequested();
                int i = order == null ? n : order[n];
                float level = filled[i];
                if (visited[i] || level <= 0 || level <= BedM[i]) continue;
                var basin = new List<int> { i };
                visited[i] = true;
                for (int k = 0; k < basin.Count; k++)
                {
                    int x = basin[k] / height, y = basin[k] % height;
                    for (int a = Math.Max(0, x - 1); a <= Math.Min(width - 1, x + 1); a++)
                    for (int b = Math.Max(0, y - 1); b <= Math.Min(height - 1, y + 1); b++)
                    {
                        int j = MathUtility.MapIndex(a, b, height);
                        if (visited[j] || filled[j] != level || BedM[j] >= level) continue;
                        visited[j] = true;
                        basin.Add(j);
                    }
                }
                yield return basin;
            }
        }
    }
}
