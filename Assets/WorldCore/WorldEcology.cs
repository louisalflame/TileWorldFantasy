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
        Tundra = 10, AlpineMeadow = 11, BareRock = 12, Snow = 13, Wetland = 14, Oasis = 15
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
                    double demand = water.PotentialEvaporationMm[i] + 160;
                    double local = 1 - Math.Exp(-1.38 * retention * rain / demand);
                    double bonus = (1 - local) * (1 - Math.Exp(-1.6 * retention * access[i]));
                    double wetness = (local + bonus) * 100;
                    SoilMoisture[i] = (float)wetness;
                    WaterBonus[i] = (byte)Math.Round(bonus * 100);
                    Biomes[i] = Classify(wetness, bed[i], climate.TemperatureC[i], rain, slope, local, access[i]);
                }
            }
        }

        // Propagate only the strongest nearby source along connected land.
        // Distance and climbing out of the valley consume its influence.
        // Channel drawing width and headwater pruning never enter this pass.
        private static float[] FreshWater(WorldHydrology water, double dx, double dy, int strength, CancellationToken token)
        {
            int height = water.Height, count = water.BedM.Length;
            var access = new float[count];
            if (strength == 0) return access;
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
                double source = water.LakeDepthM[i] > 0 ? (flow > 0 ? 1 : 0.65)
                    : upstream > 3 ? Math.Min(1, Math.Sqrt((upstream - 3) / 140)) : 0;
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
                    if (water.CatchmentKm2[j] == 0 || water.LakeDepthM[j] > 0 || access[j] >= access[i]) continue;
                    double km = a == x ? dy : b == y ? dx : diagonal;
                    double rise = water.BedM[j] - surface;
                    float next = (float)(access[i] - km / 19 - Math.Abs(rise) / (rise > 0 ? 95 : 260));
                    if (next <= access[j]) continue;
                    access[j] = next;
                    if (queued[j]) continue;
                    queue.Enqueue(j);
                    queued[j] = true;
                }
            }
            return access;
        }

        private static Biome Classify(double moisture, double elevation, double temp,
            double rain, double slope, double local, double access)
        {
            if (temp < -6 && rain >= 140) return Biome.Snow;
            if (temp < -8 || slope > 230 || (temp < 2 && moisture < 14)
                || (elevation > 2800 && moisture < 18)) return Biome.BareRock;
            if (temp < 2) return elevation > 2200 ? Biome.AlpineMeadow : Biome.Tundra;
            if (moisture < 14) return Biome.Desert;
            if (moisture < 29) return Biome.Shrubland;
            if (temp >= 9 && local < 0.24 && moisture >= 42 && access > 0) return Biome.Oasis;
            if (slope < 12 && moisture >= 81 && access >= 0.28) return Biome.Wetland;
            if (temp < 7 && elevation > 2500) return Biome.AlpineMeadow;
            if (moisture < 52) return temp >= 19 ? Biome.Savanna : Biome.Grassland;
            if (temp < 7) return Biome.Taiga;
            if (temp < 19) return Biome.TemperateForest;
            return moisture >= 76 && rain >= 1700 ? Biome.Rainforest : Biome.TropicalForest;
        }
    }
}
