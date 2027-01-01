using System;
using System.Collections.Generic;
using System.Threading;

namespace TileWorld.Core
{
    public enum AquaticHabitat : byte
    {
        None, Rapids, LowlandRiver, Estuary, Lakeshore, DeepLake, SaltLake,
        CoralReef, ShallowSea, Seagrass, KelpForest,
        DeepPlain, DeepSlope, Seamount, SubmarineCanyon, Trench, SubmarineVolcano, HydrothermalVent
    }

    public enum CoastalHabitat : byte { None, Rocky, Beach, Estuary, GravelBeach, Mudflat, Mangrove }

    // An independent overlay on the final drainage and bed. A channel sample
    // retains its terrestrial biome, and drawn river width never changes habitat.
    public sealed class WorldAquatic
    {
        public readonly AquaticHabitat[] Habitats;
        // Coastal influence on dry land, independent of river centre lines.
        public readonly CoastalHabitat[] Coasts;

        internal WorldAquatic(WorldRaster map, WorldSettings settings, WorldEcology ecology, CancellationToken token)
        {
            var water = map.Hydrology;
            var bed = water.BedM;
            var lakes = water.LakeDepthM;
            var network = water.Watersheds;
            int w = map.Width, h = map.Height;
            double dx = (double)settings.WidthKm / (w - 1), dy = (double)settings.HeightKm / (h - 1);
            Habitats = new AquaticHabitat[bed.Length];
            Coasts = new CoastalHabitat[bed.Length];
            var plume = new bool[bed.Length];
            var balances = new Dictionary<int, (double rain, double demand, int count)>();
            for (int i = 0; i < bed.Length; i++)
            {
                if ((i & 8191) == 0) token.ThrowIfCancellationRequested();
                if (lakes[i] > 0 && water.FlowM3S[i] == 0)
                {
                    // Closed lakes share a single terminal sink. Estimate salt
                    // concentration potential once across the whole lake.
                    int sink = network.Outlet[i];
                    balances.TryGetValue(sink, out var sum);
                    balances[sink] = (sum.rain + map.Climate.RainfallMm[i],
                        sum.demand + water.PotentialEvaporationMm[i], sum.count + 1);
                }
                if (network.StreamOrder[i] == 0) continue;
                int next = water.Receiver[i];
                if (water.CatchmentKm2[next] > 0)
                {
                    // Average downstream fall over a short reach, stopping at
                    // lake surfaces and before seawater or the end of a channel.
                    int j = i;
                    double length = 0;
                    while (length < 10 && network.StreamOrder[j] > 0)
                    {
                        int k = water.Receiver[j];
                        if (water.CatchmentKm2[k] == 0) break;
                        length += water.Distance(j, k);
                        j = k;
                    }
                    Habitats[i] = bed[i] - (bed[j] + lakes[j]) >= 8 * length
                        ? AquaticHabitat.Rapids : AquaticHabitat.LowlandRiver;
                    continue;
                }
                Habitats[i] = AquaticHabitat.Estuary;
                // Exclude fresh, sediment-rich river plumes from reef candidates.
                double radius = Math.Min(35, 6 + Math.Sqrt(water.FlowM3S[i]));
                int x = next / h, y = next % h;
                int rx = (int)(radius / dx), ry = (int)(radius / dy);
                for (int a = Math.Max(0, x - rx); a <= Math.Min(w - 1, x + rx); a++)
                for (int b = Math.Max(0, y - ry); b <= Math.Min(h - 1, y + ry); b++)
                {
                    double u = (a - x) * dx, v = (b - y) * dy;
                    if (u * u + v * v <= radius * radius)
                        plume[MathUtility.MapIndex(a, b, h)] = true;
                }
            }

            for (int x = 0; x < w; x++)
            {
                token.ThrowIfCancellationRequested();
                for (int y = 0; y < h; y++)
                {
                    int i = MathUtility.MapIndex(x, y, h);
                    if (lakes[i] > 0)
                    {
                        bool salt = water.FlowM3S[i] == 0 && balances.TryGetValue(network.Outlet[i], out var sum)
                            && sum.demand > 1.25 * sum.rain && sum.demand - sum.rain >= 200 * sum.count;
                        Habitats[i] = salt ? AquaticHabitat.SaltLake
                            : lakes[i] <= 10 || TouchesLand(x, y) ? AquaticHabitat.Lakeshore
                            : AquaticHabitat.DeepLake;
                    }
                    else if (water.CatchmentKm2[i] == 0)
                    {
                        Habitats[i] = MarineHabitat(i, x, y);
                    }
                }
            }
            GrowCoasts(water, ecology, plume, dx, dy, token);

            AquaticHabitat MarineHabitat(int i, int x, int y)
            {
                double depth = -bed[i];
                if (depth > 200)
                {
                    if (map.Volcanism.Marine != null && map.Volcanism.Marine[i] != AquaticHabitat.None)
                        return map.Volcanism.Marine[i];
                    // Keep the depth boundary even where a canyon cuts the shelf.
                    switch (map.Seafloor?.Forms[i])
                    {
                        case SeafloorForm.Trench: return AquaticHabitat.Trench;
                        case SeafloorForm.Canyon: return AquaticHabitat.SubmarineCanyon;
                        case SeafloorForm.Seamount: return AquaticHabitat.Seamount;
                        case SeafloorForm.Slope: return AquaticHabitat.DeepSlope;
                        default: return depth < 3000 ? AquaticHabitat.DeepSlope : AquaticHabitat.DeepPlain;
                    }
                }
                if (depth < 1 || depth > 35 || plume[i] || x == 0 || y == 0 || x == w-1 || y == h-1)
                    return AquaticHabitat.ShallowSea;

                // Local relief (m/km) approximates exposed rock versus soft
                // substrate. Use sea level on the land side of a coast.
                double Rise(int j) => Math.Abs(Math.Min(0, bed[j]) - bed[i]);
                double relief = Math.Max((Rise(i-h) + Rise(i+h)) / (2 * dx),
                    (Rise(i-1) + Rise(i+1)) / (2 * dy));
                float air = map.TemperatureC[i];
                if (depth <= 25 && air >= 12 && air <= 32 && relief < 3)
                    return AquaticHabitat.Seagrass;
                if (depth <= 30 && air >= 20 && air <= 32)
                    return AquaticHabitat.CoralReef;
                if (air >= 2 && air < 20 && relief >= 3)
                    return AquaticHabitat.KelpForest;
                return AquaticHabitat.ShallowSea;
            }

            bool TouchesLand(int x, int y)
            {
                for (int a = Math.Max(0, x - 1); a <= Math.Min(w - 1, x + 1); a++)
                for (int b = Math.Max(0, y - 1); b <= Math.Min(h - 1, y + 1); b++)
                {
                    int j = MathUtility.MapIndex(a, b, h);
                    if (water.CatchmentKm2[j] > 0 && lakes[j] == 0) return true;
                }
                return false;
            }
        }

        // Distances describe habitat influence in km, not literal beach widths.
        // Grow estuaries first so coastal areas never double-count a cell.
        private void GrowCoasts(WorldHydrology water, WorldEcology ecology, bool[] plume,
            double dx, double dy, CancellationToken token)
        {
            int h = water.Height;
            var bed = water.BedM;
            var remaining = new float[bed.Length];
            var queue = new Queue<int>();
            bool Land(int i) => water.CatchmentKm2[i] > 0 && water.LakeDepthM[i] == 0 && !water.IsLava(i);
            double Deposit(int i) => Math.Min(1, (water.Sediment?.ThicknessM[i] ?? 0) / 5.0);
            double ShoreSlope(int i)
            {
                bool ew = water.CatchmentKm2[i-h] == 0 || water.CatchmentKm2[i+h] == 0;
                bool ns = water.CatchmentKm2[i-1] == 0 || water.CatchmentKm2[i+1] == 0;
                if (!ew && !ns) return double.PositiveInfinity;
                return bed[i] / (ew && ns ? Math.Min(dx, dy) : ew ? dx : dy);
            }
            bool MangroveSite(int i)
            {
                if (bed[i] > 18 || water.Forcing.TemperatureC[i] < 19 || ecology.SoilMoisture[i] < 55)
                    return false;
                var trees = ecology.Biomes[i];
                return trees == Biome.TropicalForest || trees == Biome.Rainforest ||
                    trees == Biome.RiparianForest || trees == Biome.SwampForest;
            }
            void Set(int i, CoastalHabitat kind, double reach)
            {
                Coasts[i] = kind;
                remaining[i] = (float)reach;
                queue.Enqueue(i);
            }

            for (int i = 0; i < bed.Length; i++)
            {
                if ((i & 8191) == 0) token.ThrowIfCancellationRequested();
                if (Habitats[i] != AquaticHabitat.Estuary) continue;
                double flow = Math.Sqrt(water.FlowM3S[i]);
                double load = Math.Sqrt(water.Sediment?.LoadKm3[i] ?? 0);
                Set(i, CoastalHabitat.Estuary, 6 + Math.Min(22, 0.85 * flow + 2 * load) + 4 * Deposit(i));
            }
            Spread();

            // The outer frame is ocean. Only a shared edge seeds a shore.
            for (int i = 0; i < bed.Length; i++)
            {
                if ((i & 8191) == 0) token.ThrowIfCancellationRequested();
                if (!Land(i) || Coasts[i] != CoastalHabitat.None) continue;
                double slope = ShoreSlope(i);
                if (double.IsInfinity(slope)) continue;
                bool muddy = slope <= 3 && (Deposit(i) >= 0.1 || plume[i]);
                bool delta = water.Sediment != null && (water.Sediment.Landforms[i] & RiverLandform.Delta) != 0;
                if (slope < 9 && MangroveSite(i))
                {
                    double supply = Math.Min(1, ecology.WaterBonus[i] / 25.0);
                    Set(i, CoastalHabitat.Mangrove, 9 + 9 * supply + 5 * Deposit(i) + (muddy || delta ? 6 : 0));
                }
                else if (slope >= 18)
                    Set(i, CoastalHabitat.Rocky, 5 + 9 * 18 / slope);
                else if (slope >= 9 && Deposit(i) < 0.1)
                    Set(i, CoastalHabitat.GravelBeach, 15 - 0.4 * slope);
                else if (muddy)
                    Set(i, CoastalHabitat.Mudflat, 18 + 5 * Deposit(i));
                else
                    Set(i, CoastalHabitat.Beach, 18 - 0.5 * slope + 5 * Deposit(i));
            }
            Spread();

            void Spread()
            {
                while (queue.Count > 0)
                {
                    token.ThrowIfCancellationRequested();
                    int i = queue.Dequeue();
                    Visit(i, i-h, dx);
                    Visit(i, i+h, dx);
                    Visit(i, i-1, dy);
                    Visit(i, i+1, dy);
                }
            }

            void Visit(int i, int j, double km)
            {
                if (remaining[i] <= km || !Land(j)) return;
                var kind = Coasts[i];
                if (Coasts[j] != CoastalHabitat.None && Coasts[j] != kind) return;
                // Keep mouths and their immediate banks. Beyond that core,
                // leave suitable shoreline for mangroves to seed on delta edges.
                if (kind == CoastalHabitat.Estuary && Habitats[i] != AquaticHabitat.Estuary &&
                    MangroveSite(j) && ShoreSlope(j) < 9) return;
                // Flat platforms carry influence inland. Escarpments exhaust
                // it quickly. Deposition reduces the cost across delta flats.
                double relief = Math.Abs(bed[i] - bed[j]);
                double penalty = kind == CoastalHabitat.Rocky ? relief / 30 : relief / (12 + 8 * Deposit(j));
                if (kind == CoastalHabitat.Mangrove)
                {
                    if (relief >= 9 * km || !MangroveSite(j)) return;
                    penalty = relief / (2 + 3 * Deposit(j));
                }
                float next = (float)(remaining[i] - km - penalty);
                if (next > remaining[j]) Set(j, kind, next);
            }
        }
    }
}
