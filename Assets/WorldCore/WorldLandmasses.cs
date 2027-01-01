using System;
using System.Collections.Generic;
using System.Threading;

namespace TileWorld.Core
{
    // The peak index doubles as a stable identifier and a point to locate.
    // Ocean and isolated water with no land have no peak (-1).
    public sealed class WorldLandmasses
    {
        public readonly int[] PeakIndex;
        public readonly LandRegions Regions = new LandRegions();

        public WorldLandmasses(int width, int height, int widthKm, int heightKm, Biome[] biomes, float[] bedM,
            CancellationToken token = default)
        {
            if (width < 2 || height < 2 || widthKm <= 0 || heightKm <= 0 || biomes == null || bedM == null ||
                (long)width * height != biomes.Length || bedM.Length != biomes.Length)
                throw new ArgumentException("Invalid landmass dimensions.");

            PeakIndex = new int[biomes.Length];
            Array.Fill(PeakIndex, -1);
            double dx = (double)widthKm / (width - 1), dy = (double)heightKm / (height - 1);
            var islands = new List<Island>();
            var cells = new List<int>();
            void Visit(int x, int y)
            {
                int i = MathUtility.MapIndex(x, y, height);
                if (PeakIndex[i] != -1 || biomes[i] == Biome.Ocean) return;
                PeakIndex[i] = -2; // queued
                cells.Add(i);
            }

            // Use final ocean connectivity, including dry basins below sea level.
            // Start on dry land so every component has a valid summit.
            for (int start = 0; start < biomes.Length; start++)
            {
                if ((start & 8191) == 0) token.ThrowIfCancellationRequested();
                if (PeakIndex[start] != -1 || biomes[start] == Biome.Ocean || biomes[start] == Biome.Lake)
                    continue;
                cells.Clear();
                int peak = start, land = 0;
                long sumX = 0, sumY = 0;
                Visit(start / height, start % height);
                for (int k = 0; k < cells.Count; k++)
                {
                    if ((k & 8191) == 0) token.ThrowIfCancellationRequested();
                    int i = cells[k], x = i / height, y = i % height;
                    // Lakes connect their shores, but never compete for the peak.
                    if (biomes[i] != Biome.Lake)
                    {
                        land++;
                        sumX += x;
                        sumY += y;
                        if (bedM[i] > bedM[peak] || (bedM[i] == bedM[peak] && i < peak)) peak = i;
                    }
                    if (x > 0) Visit(x - 1, y);
                    if (x + 1 < width) Visit(x + 1, y);
                    if (y > 0) Visit(x, y - 1);
                    if (y + 1 < height) Visit(x, y + 1);
                }
                foreach (int i in cells) PeakIndex[i] = peak;
                // 5% of the entire map, so a sparse archipelago need not have a continent.
                if (20L * land >= (long)(width - 1) * (height - 1))
                {
                    Regions.Continents.Add(peak);
                    continue;
                }
                islands.Add(new Island(peak, sumX * dx / land, sumY * dy / land, land * dx * dy));
            }
            GroupIslands(islands, Math.Min(widthKm, heightKm), token);
        }

        private sealed class Island
        {
            public readonly int Peak;
            public readonly double X, Y, Area, Radius;
            public readonly List<Island> Nearby = new List<Island>();
            public int Group = -1;

            public Island(int peak, double x, double y, double area)
            {
                Peak = peak;
                X = x;
                Y = y;
                Area = area;
                Radius = Math.Sqrt(area / Math.PI);
            }

            public double Distance(Island other)
            {
                double dx = X - other.X, dy = Y - other.Y;
                return Math.Sqrt(dx * dx + dy * dy);
            }
        }

        private void GroupIslands(List<Island> islands, double shortSide, CancellationToken token)
        {
            // Judge density at the scale of the whole map. Small coastal fragments
            // can belong to a group, but cannot create one or bridge two groups.
            const int minCount = 5;
            double range = shortSide * 0.08;
            double minArea = shortSide * shortSide * 0.00001;
            var visible = islands.FindAll(i => i.Area >= minArea);
            double Gap(Island a, Island b) => a.Distance(b) - Math.Min(range / 2, a.Radius + b.Radius);
            foreach (var island in visible)
            {
                token.ThrowIfCancellationRequested();
                foreach (var other in visible)
                    if (Gap(island, other) <= range) island.Nearby.Add(other); // Includes self.
            }

            // Grow from dense neighbourhoods first. Only another dense centre
            // can extend the group, and a chain cannot span the entire world.
            var centres = visible.FindAll(i => i.Nearby.Count >= minCount);
            centres.Sort((a, b) => a.Nearby.Count != b.Nearby.Count
                ? b.Nearby.Count.CompareTo(a.Nearby.Count) : a.Peak.CompareTo(b.Peak));
            var groups = new List<List<Island>>();
            foreach (var seed in centres)
            {
                token.ThrowIfCancellationRequested();
                if (seed.Group >= 0) continue;
                int available = 0;
                foreach (var other in seed.Nearby)
                    if (other.Group < 0) available++;
                if (available < minCount) continue;

                int id = groups.Count;
                var members = new List<Island> { seed };
                groups.Add(members);
                seed.Group = id;
                for (int i = 0; i < members.Count; i++)
                {
                    var centre = members[i];
                    if (centre.Nearby.Count < minCount) continue;
                    foreach (var other in centre.Nearby)
                    {
                        if (other.Group >= 0 || seed.Distance(other) > 3 * range) continue;
                        other.Group = id;
                        members.Add(other);
                    }
                }
            }

            // Attach outlying islets to the closest qualifying centre, once.
            centres.RemoveAll(i => i.Group < 0);
            foreach (var island in islands)
            {
                if (island.Group >= 0) continue;
                token.ThrowIfCancellationRequested();
                double best = double.PositiveInfinity;
                foreach (var centre in centres)
                {
                    double gap = Gap(island, centre);
                    if (gap > range || gap >= best || island.Distance(groups[centre.Group][0]) > 3 * range)
                        continue;
                    best = gap;
                    island.Group = centre.Group;
                }
                if (island.Group < 0) Regions.IndependentIslands.Add(island.Peak);
                else groups[island.Group].Add(island);
            }
            foreach (var members in groups)
                Regions.IslandGroups.Add(members.ConvertAll(i => i.Peak).ToArray());
        }
    }

    // All lists reference the same peak indices as the per-sample lookup.
    public sealed class LandRegions
    {
        public List<int> Continents { get; } = new List<int>();
        public List<int[]> IslandGroups { get; } = new List<int[]>();
        public List<int> IndependentIslands { get; } = new List<int>();
    }
}
