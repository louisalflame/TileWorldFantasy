using System;
using System.Collections.Generic;

namespace TileWorld.Core
{
    public sealed class LavaPool
    {
        public int Index { get; internal set; }
        public int[] Cells { get; internal set; }
        public float LevelM { get; internal set; }
        public double AreaKm2 { get; internal set; }
        public bool IsSea { get; internal set; }
    }

    public sealed partial class WorldHydrology
    {
        public readonly List<LavaPool> LavaPools = new List<LavaPool>();
        private readonly Dictionary<int, VolcanicField.Cone> hotCraters = new Dictionary<int, VolcanicField.Cone>();
        private bool[] lava;
        public bool IsLava(int index) => lava != null && lava[index];

        // Use the connected depression below the lowest spill, never a painted
        // circle. Reject breached rims draining to a larger valley or the sea.
        private bool TryLava(List<int> basin, float spill)
        {
            if (hotCraters.Count == 0) return false;
            foreach (int center in basin)
            {
                if (!hotCraters.TryGetValue(center, out var c) || BedM[center] <= 0 || spill - BedM[center] < 25)
                    continue;
                double rim = c.Radius * c.Rim;
                bool enclosed = true;
                foreach (int i in basin)
                {
                    var surface = c.Sample(i / height * dx, i % height * dy);
                    if (BedM[i] <= 0 || surface.Distance > 1.25 * surface.Rim)
                    {
                        enclosed = false;
                        break;
                    }
                }
                if (!enclosed) continue;
                double extent = basin.Count * area;
                LavaPools.Add(new LavaPool {
                    Index = center, Cells = basin.ToArray(), LevelM = spill, AreaKm2 = extent,
                    IsSea = c.Shape == VolcanoShape.Caldera && rim >= 10 && extent >= 120 && basin.Count >= 4
                });
                lava ??= new bool[BedM.Length];
                foreach (int i in basin) lava[i] = true;
                return true;
            }
            return false;
        }
    }
}
