using System;
using System.Threading;

namespace TileWorld.Core
{
    public enum TerrainZone : byte { Water, Plain, Hills, Mountains, Plateau, Basin }

    // Descriptive regions of the finished map. No heights or drainage are changed.
    public sealed class WorldTerrainZones
    {
        public readonly TerrainZone[] Types;

        public WorldTerrainZones(int width, int height, int widthKm, int heightKm, float[] bedM,
            Biome[] biomes, WorldLandmasses land, CancellationToken token = default)
        {
            if (width < 2 || height < 2 || widthKm <= 0 || heightKm <= 0 ||
                bedM == null || (long)width * height != bedM.Length ||
                biomes?.Length != bedM.Length || land?.PeakIndex.Length != bedM.Length)
                throw new ArgumentException("Invalid terrain dimensions.");

            double dx = (double)widthKm / (width - 1), dy = (double)heightKm / (height - 1);
            int sx = Math.Max(1, (int)Math.Round(7.5 / dx)), sy = Math.Max(1, (int)Math.Round(7.5 / dy));
            int[] peaks = land.PeakIndex;
            var mean = new float[bedM.Length];
            var raw = new TerrainZone[bedM.Length];
            Types = new TerrainZone[bedM.Length];

            // Estimate relief over about 30 km. Never measure against a lake bed,
            // the seafloor or a different island across a narrow strait.
            for (int x = 0; x < width; x++)
            {
                token.ThrowIfCancellationRequested();
                for (int y = 0; y < height; y++)
                {
                    int i = MathUtility.MapIndex(x, y, height);
                    if (peaks[i] < 0 || biomes[i] == Biome.Lake) continue;
                    double sum = 0, squares = 0;
                    int n = 0;
                    for (int a = x - 2 * sx; a <= x + 2 * sx; a += sx)
                    for (int b = y - 2 * sy; b <= y + 2 * sy; b += sy)
                    {
                        if (a < 0 || b < 0 || a >= width || b >= height) continue;
                        int j = MathUtility.MapIndex(a, b, height);
                        if (peaks[j] != peaks[i] || biomes[j] == Biome.Lake) continue;
                        double z = bedM[j];
                        sum += z;
                        squares += z * z;
                        n++;
                    }
                    double average = sum / n;
                    mean[i] = (float)average;
                    double relief = Math.Sqrt(Math.Max(0, squares / n - average * average));
                    raw[i] = relief >= 250 || bedM[i] - average > 450 ? TerrainZone.Mountains
                        : average >= 950 && relief < 150 ? TerrainZone.Plateau
                        : relief < 80 ? TerrainZone.Plain : TerrainZone.Hills;
                }
            }

            // Sample the surrounding heights in eight directions. A straight valley
            // open at both ends should not qualify as an enclosed basin.
            var rays = new (int x, int y)[8, 3];
            for (int d = 0; d < 8; d++)
            for (int k = 0; k < 3; k++)
            {
                double angle = Math.PI * d / 4, distance = 30 * (k + 1);
                rays[d, k] = ((int)Math.Round(distance * Math.Cos(angle) / dx),
                    (int)Math.Round(distance * Math.Sin(angle) / dy));
            }
            for (int x = 0; x < width; x++)
            {
                token.ThrowIfCancellationRequested();
                for (int y = 0; y < height; y++)
                {
                    int i = MathUtility.MapIndex(x, y, height);
                    if (raw[i] == TerrainZone.Water || raw[i] == TerrainZone.Mountains) continue;
                    int open = 0, sides = 0;
                    for (int d = 0; d < 8; d++)
                    {
                        bool raised = false;
                        for (int k = 0; k < 3; k++)
                        {
                            int a = x + rays[d, k].x, b = y + rays[d, k].y;
                            if (a < 0 || b < 0 || a >= width || b >= height) break;
                            int j = MathUtility.MapIndex(a, b, height);
                            if (peaks[j] != peaks[i]) break;
                            if (raw[j] == TerrainZone.Water || mean[j] < mean[i] + 160) continue;
                            raised = true;
                            break;
                        }
                        if (raised) sides++;
                        else open |= 1 << d;
                    }
                    if (sides >= 6 && (open & (open >> 4)) == 0) raw[i] = TerrainZone.Basin;
                }
            }

            // Remove isolated speckles without expanding the coastline or filling lakes.
            var votes = new int[(int)TerrainZone.Basin + 1];
            for (int x = 0; x < width; x++)
            {
                token.ThrowIfCancellationRequested();
                for (int y = 0; y < height; y++)
                {
                    int i = MathUtility.MapIndex(x, y, height);
                    if (raw[i] == TerrainZone.Water) continue;
                    Array.Clear(votes, 0, votes.Length);
                    for (int a = Math.Max(0, x - 1); a <= Math.Min(width - 1, x + 1); a++)
                    for (int b = Math.Max(0, y - 1); b <= Math.Min(height - 1, y + 1); b++)
                    {
                        int j = MathUtility.MapIndex(a, b, height);
                        if (peaks[j] == peaks[i]) votes[(int)raw[j]]++;
                    }
                    int best = (int)raw[i];
                    for (int t = 1; t < votes.Length; t++)
                        if (votes[t] > votes[best]) best = t;
                    Types[i] = (TerrainZone)best;
                }
            }
        }
    }
}
