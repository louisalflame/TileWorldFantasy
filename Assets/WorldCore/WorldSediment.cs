using System;
using System.Collections.Generic;
using System.Threading;

namespace TileWorld.Core
{
    [Flags]
    public enum RiverLandform : byte
    {
        None = 0, AlluvialPlain = 1, Delta = 2, SeaMouth = 4, LakeInlet = 8
    }

    // One redistribution of material removed by incision. Volumes refer to
    // the whole terrain-building step, not a yearly yield or a sediment rate.
    public sealed class WorldSediment
    {
        public readonly float[] ThicknessM, LoadKm3;
        public readonly RiverLandform[] Landforms;
        public double SupplyKm3 { get; private set; }
        public double DepositedKm3 { get; private set; }
        public double TrappedKm3 { get; private set; }
        public double ExportedKm3 { get; private set; }

        internal WorldSediment(int count)
        {
            ThicknessM = new float[count];
            LoadKm3 = new float[count];
            Landforms = new RiverLandform[count];
        }

        internal void Transport(WorldHydrology water, WorldSettings p, float[] original,
            List<int> downstreamFirst, CancellationToken token)
        {
            int width = water.Width, height = water.Height;
            double dx = (double)p.WidthKm / (width - 1), dy = (double)p.HeightKm / (height - 1);
            double area = dx * dy;
            var bed = water.BedM;
            var outlet = WorldWatersheds.FindOutlets(water, downstreamFirst, token);
            // All samples have the same area. Carry loads as equivalent metres
            // over one sample and convert to cubic kilometres at the boundary.
            var arriving = new double[bed.Length];
            var visited = new int[bed.Length];
            var floor = new List<(int index, double depth)>();
            var fan = new Queue<int>();
            for (int k = downstreamFirst.Count - 1; k >= 0; k--)
            {
                if ((k & 4095) == 0) token.ThrowIfCancellationRequested();
                int i = downstreamFirst[k], next = water.Receiver[i];
                if (outlet[i] < 0) continue;
                double runoff = water.RunoffMm[i];
                double mobilized = Math.Max(0, original[i] - bed[i]) * (p.SedimentSupply * 0.01)
                    * runoff / (runoff + 150);
                SupplyKm3 += mobilized * area / 1000;
                double load = arriving[i] + mobilized;
                if (load <= 0) continue;
                if (next < 0 || water.LakeDepthM[i] > 0 || water.IsLava(i))
                {
                    // Standing water and dry sinks retain the incoming load.
                    TrappedKm3 += load * area / 1000;
                    continue;
                }

                double flow = water.FlowM3S[i];
                double distance = water.Distance(i, next);
                double level = outlet[next] < 0 ? 0 : bed[next] + water.LakeDepthM[next];
                double slope = Math.Max(0, bed[i] - level) / distance;
                // A steep reach or large discharge carries more material. Only
                // settle a fraction of the excess over this reach's length.
                double capacity = flow * (2 + 6 * Math.Sqrt(slope)) / area;
                if (flow >= 3 && slope < 12 && load > capacity)
                {
                    double excess = (load - capacity) * (1 - Math.Exp(-distance / 14)) / (1 + slope / 4);
                    load -= SpreadAlluvium(i, flow, excess);
                }
                LoadKm3[i] = (float)(load * area / 1000);
                if (outlet[next] >= 0) arriving[next] += load;
                else
                {
                    if (flow >= 20 && bed[i] < 35 && bed[next] >= -40)
                        load -= BuildDelta(i, next, flow, load);
                    ExportedKm3 += load * area / 1000;
                }
            }
            for (int i = 0; i < bed.Length; i++)
            {
                if (ThicknessM[i] <= 0) continue;
                DepositedKm3 += ThicknessM[i] * area / 1000;
                bed[i] += ThicknessM[i];
                if (outlet[i] < 0 && bed[i] > 0) Landforms[i] = RiverLandform.Delta;
            }

            double SpreadAlluvium(int start, double flow, double available)
            {
                // Flood only low, connected banks in this catchment. Fill low
                // ground preferentially; keep a shallow open channel through it.
                double radius = Math.Min(8 * Math.Min(dx, dy), Math.Min(22, 4 + 0.7 * Math.Sqrt(flow)));
                double bank = Math.Min(18, 4 + Math.Sqrt(flow) * 0.5);
                int x = start / height, y = start % height;
                floor.Clear();
                floor.Add((start, 0));
                visited[start] = start + 1;
                double storage = 0;
                for (int k = 0; k < floor.Count; k++)
                {
                    int i = floor[k].index, a = i / height, b = i % height;
                    for (int u = Math.Max(0, a - 1); u <= Math.Min(width - 1, a + 1); u++)
                    for (int v = Math.Max(0, b - 1); v <= Math.Min(height - 1, b + 1); v++)
                    {
                        int j = MathUtility.MapIndex(u, v, height);
                        if (visited[j] == start + 1 || outlet[j] != outlet[start] || water.LakeDepthM[j] > 0 || water.IsLava(j)) continue;
                        visited[j] = start + 1;
                        double east = (u - x) * dx, north = (v - y) * dy;
                        double r = Math.Sqrt(east * east + north * north) / radius;
                        double rise = bed[j] - bed[start];
                        if (r >= 1 || Math.Abs(rise) > bank) continue;
                        double target = Math.Min(bank, bank - rise) * (1 - r * r);
                        if (water.FlowM3S[j] >= 3) target = Math.Min(target, 0.5);
                        double depth = Math.Max(0, target - ThicknessM[j]);
                        floor.Add((j, depth));
                        storage += depth;
                    }
                }
                if (storage <= 0) return 0;
                double fraction = Math.Min(1, available / storage);
                foreach (var cell in floor) ThicknessM[cell.index] += (float)(cell.depth * fraction);
                return Math.Min(available, storage);
            }

            double BuildDelta(int mouth, int first, double flow, double load)
            {
                // Advance a connected fan from the river mouth over the shelf.
                // Deep water, land barriers and the fixed offshore band stop growth.
                double radius = Math.Min(40, 3 + Math.Sqrt(flow));
                double step = water.Distance(mouth, first);
                int x = mouth / height, y = mouth % height;
                double east = (first / height - x) * dx / step, north = (first % height - y) * dy / step;
                double budget = load * 0.55, remaining = budget;
                fan.Clear();
                fan.Enqueue(first);
                visited[first] = mouth + 1;
                while (fan.Count > 0 && remaining > 0)
                {
                    int i = fan.Dequeue(), a = i / height, b = i % height;
                    if (Math.Min(a, width - 1 - a) * dx <= p.OceanBandKm ||
                        Math.Min(b, height - 1 - b) * dy <= p.OceanBandKm || bed[i] < -40) continue;
                    double u = (a - x) * dx, v = (b - y) * dy;
                    double along = u * east + v * north, across = Math.Abs(v * east - u * north);
                    double r = Math.Sqrt(u * u + v * v) / radius;
                    if (r >= 1 || along <= 0 || across > step + 0.75 * along) continue;
                    double target = 0.2 + 2.5 * (1 - r);
                    double depth = Math.Min(remaining, Math.Max(0, target - bed[i] - ThicknessM[i]));
                    ThicknessM[i] += (float)depth;
                    remaining -= depth;
                    if (bed[i] + ThicknessM[i] <= 0) continue;
                    for (int m = a - 1; m <= a + 1; m++)
                    for (int n = b - 1; n <= b + 1; n++)
                    {
                        int j = MathUtility.MapIndex(m, n, height);
                        if (outlet[j] >= 0 || visited[j] == mouth + 1) continue;
                        visited[j] = mouth + 1;
                        fan.Enqueue(j);
                    }
                }
                return budget - remaining;
            }
        }

        internal void Classify(WorldHydrology water, bool[] visible, CancellationToken token)
        {
            // Retain the exact thickness of isolated deposits. A plain needs
            // a connected patch with gentle local relief on the final bed.
            int height = water.Height;
            var visited = new bool[Landforms.Length];
            var patch = new List<int>();
            bool Bank(int i) => ThicknessM[i] >= 0.1f && water.CatchmentKm2[i] > 0 &&
                water.LakeDepthM[i] == 0 && !water.IsLava(i) && (Landforms[i] & RiverLandform.Delta) == 0;
            for (int i = 0; i < Landforms.Length; i++)
            {
                if ((i & 8191) == 0) token.ThrowIfCancellationRequested();
                if (water.CatchmentKm2[i] == 0 || water.LakeDepthM[i] > 0)
                {
                    Landforms[i] = RiverLandform.None;
                    continue;
                }
                if (!visited[i] && Bank(i))
                {
                    patch.Clear();
                    patch.Add(i);
                    visited[i] = true;
                    for (int k = 0; k < patch.Count; k++)
                    {
                        int j = patch[k], x = j / height, y = j % height;
                        for (int a = Math.Max(0, x - 1); a <= Math.Min(water.Width - 1, x + 1); a++)
                        for (int b = Math.Max(0, y - 1); b <= Math.Min(height - 1, y + 1); b++)
                        {
                            int other = MathUtility.MapIndex(a, b, height);
                            if (visited[other] || !Bank(other)) continue;
                            if (Math.Abs(water.BedM[j] - water.BedM[other]) > 5 * water.Distance(j, other)) continue;
                            visited[other] = true;
                            patch.Add(other);
                        }
                    }
                    if (patch.Count >= 3)
                        foreach (int j in patch) Landforms[j] |= RiverLandform.AlluvialPlain;
                }
                if (!visible[i]) continue;
                int next = water.Receiver[i];
                if (water.CatchmentKm2[next] == 0) Landforms[i] |= RiverLandform.SeaMouth;
                else if (water.LakeDepthM[next] > 0) Landforms[i] |= RiverLandform.LakeInlet;
            }
        }
    }
}
