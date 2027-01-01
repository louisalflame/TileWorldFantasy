using System;
using System.Collections.Generic;
using System.Threading;

namespace TileWorld.Core
{
    public sealed partial class WorldHydrology
    {
        // Present only when the annual balance is requested. Flow on a lake
        // reports the whole lake's outflow, not a channel across its surface.
        public float[] PotentialEvaporationMm { get; private set; }
        public float[] RunoffMm { get; private set; }
        public float[] FlowM3S { get; private set; }
        public int ClosedLakeCount { get; private set; }
        public double OceanInflowM3S { get; private set; }
        internal WorldClimate Forcing { get; private set; }

        private sealed class Basin
        {
            public readonly List<int> Cells;
            public readonly int SpillCell;
            public float Level;
            public double Overflow;
            public bool Molten;

            public Basin(List<int> cells)
            {
                Cells = cells;
                SpillCell = cells[0];
            }
        }

        private void BalanceWater(RiverDrainage flow, WorldSettings p, CancellationToken token)
        {
            int count = BedM.Length;
            PotentialEvaporationMm = new float[count];
            RunoffMm = new float[count];
            FlowM3S = new float[count];
            var basins = new Dictionary<int, Basin>();
            foreach (var cells in Basins(flow.FilledHeight, flow.FloodOrder, token))
            {
                // First flooded cell has an earlier parent outside this basin.
                // Sort the beds once to get the area at each possible level.
                var basin = new Basin(cells);
                basin.Molten = TryLava(cells, flow.FilledHeight[basin.SpillCell]);
                cells.Sort((a, b) => BedM[a] != BedM[b] ? BedM[a].CompareTo(BedM[b]) : a.CompareTo(b));
                basins.Add(basin.SpillCell, basin);
            }
            for (int i = 0; i < count; i++)
                if (flow.FilledHeight[i] > 0) CatchmentKm2[i] = (float)area;

            // Start with dry basins. Feed the resulting lake footprint back
            // into climate once, avoiding an unbounded climate / lake loop.
            if (basins.Count > 0 && p.MoistureSupply > 0)
            {
                Solve(p, flow, basins, token);
                foreach (var basin in basins.Values)
                    foreach (int i in basin.Cells) LakeDepthM[i] = Math.Max(0, basin.Level - BedM[i]);
            }
            Solve(p, flow, basins, token);
            Array.Clear(LakeDepthM, 0, count);
            foreach (var basin in basins.Values)
            {
                token.ThrowIfCancellationRequested();
                if (!basin.Molten) FillLake(basin.Cells, basin.Level, p.MinLakeKm2);
                bool closed = basin.Overflow <= 0;
                if (closed && LakeDepthM[basin.Cells[0]] > 0) ClosedLakeCount++;
                RouteBasin(basin, closed);
            }
            Accumulate(flow, basins, token);
        }

        private void Solve(WorldSettings p, RiverDrainage flow, Dictionary<int, Basin> basins, CancellationToken token)
        {
            Forcing = new WorldClimate(p, this, token);
            // Accumulate mm over equal-area samples. PET is an annual open
            // water demand proxy. On land the loss cannot exceed local rain.
            var supply = flow.Discharge;
            for (int i = 0; i < supply.Length; i++)
            {
                if ((i & 8191) == 0) token.ThrowIfCancellationRequested();
                supply[i] = 0;
                if (flow.FilledHeight[i] <= 0 || IsLava(i)) continue;
                double pet = Forcing.EvaporationDemand(p, i, Forcing.RegionalHumidity[i]);
                PotentialEvaporationMm[i] = (float)pet;
                double rain = Forcing.RainfallMm[i];
                RunoffMm[i] = rain > 0 ? (float)(rain * Math.Exp(-pet / rain)) : 0;
                supply[i] = RunoffMm[i];
            }
            // Contract each depression to its earliest flood rank. All its
            // tributaries have already arrived when that rank is reached.
            for (int k = supply.Length - 1; k >= 0; k--)
            {
                if ((k & 8191) == 0) token.ThrowIfCancellationRequested();
                int i = flow.FloodOrder[k], next = Receiver[i];
                if (next < 0) continue;
                float spill = flow.FilledHeight[i];
                if (BedM[i] < spill)
                {
                    if (!basins.TryGetValue(i, out var basin)) continue;
                    if (basin.Molten) continue;
                    Settle(basin, spill, supply);
                    supply[next] += basin.Overflow;
                }
                else supply[next] += supply[i];
            }
        }

        private void Settle(Basin basin, float spill, double[] supply)
        {
            var cells = basin.Cells;
            double available = 0;
            foreach (int i in cells) available += supply[i];
            basin.Overflow = 0;
            basin.Level = BedM[cells[0]];
            if (available <= 0) return;
            for (int k = 0; k < cells.Count;)
            {
                float bed = BedM[cells[k]];
                double demand = 0;
                do
                {
                    int i = cells[k++];
                    // Replace terrestrial runoff with rain minus open-water
                    // evaporation. Direct rainfall must only be counted once.
                    demand += Math.Max(0, (double)PotentialEvaporationMm[i] - Forcing.RainfallMm[i] + RunoffMm[i]);
                } while (k < cells.Count && BedM[cells[k]] == bed);
                float upper = k == cells.Count ? spill : BedM[cells[k]];
                if (available < demand)
                {
                    // Approximate a partially covered elevation band. A pool
                    // smaller than half a sample is treated as a dry sink.
                    double fraction = available / demand;
                    if (k * fraction >= 0.5 || bed > BedM[cells[0]])
                        basin.Level = (float)(bed + fraction * (upper - bed));
                    return;
                }
                available -= demand;
                basin.Level = upper;
            }
            basin.Overflow = available;
        }

        // Direct the basin to one spillway or to its deepest point. No path
        // out of a closed basin survives, even when its lake is too small to draw.
        private void RouteBasin(Basin basin, bool closed)
        {
            int root = closed ? basin.Cells[0] : basin.SpillCell;
            int outlet = closed ? -1 : Receiver[root];
            foreach (int i in basin.Cells) Receiver[i] = -2;
            Receiver[root] = outlet;
            // Expand via the lowest exposed terrain first. This avoids
            // cutting straight across ridges on the dry part of a basin.
            var queue = new RiverRouting.FloodQueue(BedM);
            queue.Push(root);
            while (queue.Count > 0)
            {
                int i = queue.Pop(), x = i / height, y = i % height;
                for (int a = Math.Max(0, x - 1); a <= Math.Min(width - 1, x + 1); a++)
                for (int b = Math.Max(0, y - 1); b <= Math.Min(height - 1, y + 1); b++)
                {
                    int j = MathUtility.MapIndex(a, b, height);
                    if (Receiver[j] != -2) continue;
                    Receiver[j] = i;
                    queue.Push(j);
                }
            }
        }

        private void Accumulate(RiverDrainage flow, Dictionary<int, Basin> basins, CancellationToken token)
        {
            // Rebuild upstream order after rerouting the lakes. Count true
            // drainage area separately from the water passing through it.
            var order = flow.FloodOrder;
            order.Clear();
            int count = Receiver.Length;
            var pending = new int[count];
            var supply = flow.Discharge;
            for (int i = 0; i < count; i++)
            {
                if (Receiver[i] >= 0) pending[Receiver[i]]++;
                supply[i] = RunoffMm[i];
            }
            for (int i = 0; i < count; i++) if (pending[i] == 0) order.Add(i);
            double toM3S = area * 1000 / (365.25 * 86400);
            for (int k = 0; k < order.Count; k++)
            {
                if ((k & 8191) == 0) token.ThrowIfCancellationRequested();
                int i = order[k], next = Receiver[i];
                if (flow.FilledHeight[i] == 0)
                {
                    OceanInflowM3S += supply[i] * toM3S;
                    supply[i] = 0;
                    continue;
                }
                // Any incoming water is lost as steam at the crater edge.
                if (IsLava(i)) supply[i] = 0;
                if (next < 0) supply[i] = 0;
                else
                {
                    if (basins.TryGetValue(i, out var basin) && basin.Overflow > 0)
                        supply[i] = basin.Overflow;
                    supply[next] += supply[i];
                    if (flow.FilledHeight[next] > 0) CatchmentKm2[next] += CatchmentKm2[i];
                    if (--pending[next] == 0) order.Add(next);
                }
                FlowM3S[i] = (float)(supply[i] * toM3S);
                // Reference yield for the channel visibility and width scale.
                supply[i] /= 350;
            }
            if (order.Count != count) throw new InvalidOperationException("Cycle in lake drainage.");
            order.Reverse();
            foreach (var basin in basins.Values)
                foreach (int i in basin.Cells)
                    if (LakeDepthM[i] > 0) FlowM3S[i] = (float)(basin.Overflow * toM3S);
        }
    }
}
