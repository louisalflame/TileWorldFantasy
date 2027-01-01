using System;
using System.Collections.Generic;
using System.Threading;

namespace TileWorld.Core
{
    // Stable byte IDs shared with WorldLab. Water has no terrestrial soil.
    public enum Biome : byte
    {
        Ocean = 0, Lake = 1, Desert = 2, Shrubland = 3, Grassland = 4, Savanna = 5,
        TemperateForest = 6, TropicalForest = 7, Rainforest = 8, Taiga = 9,
        Tundra = 10, AlpineMeadow = 11, BareRock = 12, Snow = 13, Wetland = 14, Oasis = 15,
        MoistMeadow = 16, DrySteppe = 17, WoodedGrassland = 18, FloodMeadow = 19,
        RiparianForest = 20, SemiDesert = 21, MixedForest = 22, TemperateRainforest = 23,
        SwampForest = 24, VolcanicBarrens = 25
    }

    public sealed class WorldEcology
    {
        // Relative plant-available moisture (0..100) and the part added by
        // nearby water (rounded percentage points). Neither is air humidity.
        public readonly float[] SoilMoisture;
        public readonly byte[] WaterBonus;
        public readonly Biome[] Biomes;

        internal WorldEcology(WorldSettings p, WorldHydrology water, CancellationToken token)
        {
            var climate = water.Forcing;
            int width = water.Width, height = water.Height, count = water.BedM.Length;
            double dx = (double)p.WidthKm / (width - 1), dy = (double)p.HeightKm / (height - 1);
            var bed = water.BedM;
            SoilMoisture = new float[count];
            WaterBonus = new byte[count];
            Biomes = new Biome[count];
            var access = FreshWater(water, dx, dy, p.RiparianSupply, token);
            for (int x = 0; x < width; x++)
            {
                token.ThrowIfCancellationRequested();
                for (int y = 0; y < height; y++)
                {
                    int i = MathUtility.MapIndex(x, y, height);
                    if (water.CatchmentKm2[i] == 0) continue;
                    if (water.LakeDepthM[i] > 0) { Biomes[i] = Biome.Lake; continue; }
                    if (water.IsLava(i)) { Biomes[i] = Biome.VolcanicBarrens; continue; }

                    // Local relief in m/km. Measure both sides so a ridge
                    // with symmetric slopes does not look like flat ground.
                    double Difference(int j) => water.CatchmentKm2[j] == 0 ? bed[i]
                        : Math.Abs(bed[i] - bed[j] - water.LakeDepthM[j]);
                    double east = (Difference(i - height) + Difference(i + height)) / (2 * dx);
                    double north = (Difference(i - 1) + Difference(i + 1)) / (2 * dy);
                    double slope = Math.Sqrt(east * east + north * north);
                    double texture = Noise.Octaves(p.Seed ^ 4711, x * dx / 165, y * dy / 165, 3);
                    double retention = p.SoilRetention * 0.01 * (1 + 0.24 * texture)
                        * (1 - 0.46 * slope / (slope + 35));
                    double rain = climate.RainfallMm[i];
                    // Marine air reduces plant water loss without feeding the drainage network.
                    float pet = climate.RelativeHumidity[i] == climate.RegionalHumidity[i]
                        ? water.PotentialEvaporationMm[i]
                        : (float)climate.EvaporationDemand(p, i, climate.RelativeHumidity[i]);
                    double demand = pet + 160;
                    double local = 1 - Math.Exp(-1.38 * retention * rain / demand);
                    // A wider green belt should not saturate the entire shore.
                    double bonus = (1 - local) * (1 - Math.Exp(-1.05 * retention * access[i]));
                    double wetness = (local + bonus) * 100;
                    SoilMoisture[i] = (float)wetness;
                    WaterBonus[i] = (byte)Math.Round(bonus * 100);
                    double temp = climate.TemperatureC[i];
                    // Trees depend more on local rainfall than grasses and wetlands.
                    double treeMoisture = (local + 0.3 * bonus) * 100;
                    Biomes[i] = Classify(p, water, i, x * dx, y * dy, wetness, treeMoisture,
                        temp, rain, slope, local, access[i]);
                }
            }
        }

        // Measure each connected lake on the final surface. Two basins at
        // different levels can touch diagonally. Never pool their area.
        private static void LakeSources(WorldHydrology water, double cellKm2, float[] access, CancellationToken token)
        {
            var cells = new List<int>();
            int h = water.Height;
            double Surface(int i) => (double)water.BedM[i] + water.LakeDepthM[i];
            for (int i = 0; i < access.Length; i++)
            {
                if ((i & 8191) == 0) token.ThrowIfCancellationRequested();
                if (water.LakeDepthM[i] <= 0 || access[i] != 0) continue;
                double level = Surface(i), rain = 0, demand = 0;
                cells.Clear();
                cells.Add(i);
                access[i] = -1;
                for (int k = 0; k < cells.Count; k++)
                {
                    if ((k & 4095) == 0) token.ThrowIfCancellationRequested();
                    int j = cells[k], x = j / h, y = j % h;
                    rain += water.Forcing.RainfallMm[j];
                    demand += water.PotentialEvaporationMm[j];
                    // A fixed ocean border surrounds every inland water body.
                    for (int a = x - 1; a <= x + 1; a++)
                    for (int b = y - 1; b <= y + 1; b++)
                    {
                        int next = MathUtility.MapIndex(a, b, h);
                        if (water.LakeDepthM[next] <= 0 || access[next] != 0 ||
                            Math.Abs(Surface(next) - level) > 0.01) continue;
                        access[next] = -1;
                        cells.Add(next);
                    }
                }
                double sizeKm = Math.Sqrt(cells.Count * cellKm2);
                double source = 0.8 + 0.8 * sizeKm / (sizeKm + 35);
                if (water.FlowM3S[i] <= 0 && demand > 0)
                    source *= 0.52 + 0.48 * Math.Min(1, rain / demand);
                foreach (int j in cells) access[j] = (float)source;
            }
        }

        // Propagate only the strongest nearby source along connected land.
        // Distance and climbing out of the valley consume its influence.
        // Channel drawing width and headwater pruning never enter this pass.
        private static float[] FreshWater(WorldHydrology water, double dx, double dy, int strength,
            CancellationToken token)
        {
            int height = water.Height, count = water.BedM.Length;
            var access = new float[count];
            if (strength == 0) return access;
            LakeSources(water, dx * dy, access, token);
            var queued = new bool[count];
            var queue = new Queue<int>();
            double diagonal = Math.Sqrt(dx * dx + dy * dy);
            for (int i = 0; i < count; i++)
            {
                if (water.CatchmentKm2[i] == 0) continue;
                double flow = water.FlowM3S[i];
                // Exclude the sample's own runoff so broad, rainy slopes
                // at low resolutions are not themselves treated as rivers.
                double upstream = flow - water.RunoffMm[i] * dx * dy / 31557.6;
                double source;
                if (water.LakeDepthM[i] > 0)
                    source = access[i];
                else
                {
                    if (upstream <= 3) continue;
                    double discharge = upstream - 3;
                    source = 1.25 * Math.Sqrt(discharge / (discharge + 95));
                }
                if (source <= 0) continue;
                access[i] = (float)(source * strength / 100);
                queue.Enqueue(i);
                queued[i] = true;
            }
            int steps = 0;
            while (queue.Count > 0)
            {
                if ((steps++ & 4095) == 0) token.ThrowIfCancellationRequested();
                int i = queue.Dequeue(), x = i / height, y = i % height;
                queued[i] = false;
                double surface = water.BedM[i] + water.LakeDepthM[i];
                for (int a = x - 1; a <= x + 1; a++)
                for (int b = y - 1; b <= y + 1; b++)
                {
                    int j = MathUtility.MapIndex(a, b, height);
                    if (water.CatchmentKm2[j] == 0 || water.LakeDepthM[j] > 0 || water.IsLava(j) || access[j] >= access[i]) continue;
                    double km = a == x ? dy : b == y ? dx : diagonal;
                    double rise = water.BedM[j] - surface;
                    // The same budget controls local moisture and reach. Crossing
                    // a flat floodplain costs less than climbing out of a valley.
                    float next = (float)(access[i] - km / 33 - Math.Abs(rise) / (rise > 0 ? 235 : 450));
                    if (next <= access[j]) continue;
                    access[j] = next;
                    if (queued[j]) continue;
                    queue.Enqueue(j);
                    queued[j] = true;
                }
            }
            return access;
        }

        private static Biome Classify(WorldSettings p, WorldHydrology water, int i, double xKm, double yKm,
            double moisture, double treeMoisture, double temp, double rain, double slope, double local, double access)
        {
            double elevation = water.BedM[i];
            if (temp < -6 && rain >= 140) return Biome.Snow;
            if (temp < -8 || slope > 230 || (temp < 2 && moisture < 14)
                || (elevation > 2800 && moisture < 18)) return Biome.BareRock;
            if (temp < 2) return elevation > 2200 ? Biome.AlpineMeadow : Biome.Tundra;
            if (moisture < 12) return Biome.Desert;
            if (moisture < 20) return Biome.SemiDesert;
            if (moisture < 29) return Biome.Shrubland;
            if (temp >= 9 && local < 0.24 && moisture >= 42 && access > 0) return Biome.Oasis;
            bool wetland = slope < 12 && moisture >= 81 && access >= 0.28;
            if (!wetland && temp < 7 && elevation > 2500) return Biome.AlpineMeadow;
            if (moisture < 36) return Biome.DrySteppe;

            // Spatially coherent woodland potential, independent of soil texture.
            // Scale sets the wavelength in world coordinates, never the raster size.
            double patch = Noise.Octaves(p.Seed ^ 0x4B91, xKm / p.VegetationScaleKm, yKm / p.VegetationScaleKm, 3);
            double potential = 0.5 + (treeMoisture - 52) * 0.011 + 0.95 * patch;
            // Shift the threshold gradually so especially wet patches retain
            // forest at low settings. Fade out the last trees approaching zero.
            double trees = (potential + (p.ForestTendency - 100) * 0.005) * Math.Min(1, p.ForestTendency / 20.0);
            bool forest = trees >= 0.56 && moisture >= 44;

            if (wetland) return forest ? Biome.SwampForest : Biome.Wetland;

            bool alluvial = water.Sediment != null &&
                (water.Sediment.Landforms[i] & RiverLandform.AlluvialPlain) != 0;
            if (access > 0 && moisture >= 45 && slope < 20)
            {
                if (forest && (alluvial || water.FlowM3S[i] >= 10)) return Biome.RiparianForest;
                if (alluvial) return Biome.FloodMeadow;
            }
            if (!forest)
            {
                if (temp >= 19 && moisture < 52) return Biome.Savanna;
                if (trees >= 0.32) return Biome.WoodedGrassland;
                return moisture >= 47 ? Biome.MoistMeadow : Biome.Grassland;
            }
            if (temp < 5) return Biome.Taiga;
            if (temp < 9) return Biome.MixedForest;
            if (temp < 19) return moisture >= 76 && rain >= 1400 ? Biome.TemperateRainforest : Biome.TemperateForest;
            return moisture >= 76 && rain >= 1700 ? Biome.Rainforest : Biome.TropicalForest;
        }
    }
}
