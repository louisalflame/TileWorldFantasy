using System;

namespace TileWorld.Core
{
    // Stateless gradient noise. Each octave has a separate seed and rotated axes.
    internal static class Noise
    {
        private static readonly double[] X = { 1, 0.7071, 0, -0.7071, -1, -0.7071, 0, 0.7071 };
        private static readonly double[] Y = { 0, 0.7071, 1, 0.7071, 0, -0.7071, -1, -0.7071 };

        private static double Dot(int seed, int x, int y, double dx, double dy)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9e3779b9u ^ (uint)x * 0x85ebca6bu ^ (uint)y * 0xc2b2ae35u;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                int i = (int)(h >> 29);
                return X[i] * dx + Y[i] * dy;
            }
        }

        private static double Fade(double t) => t * t * t * (t * (6 * t - 15) + 10);

        private static double Gradient(int seed, double x, double y)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
            double a = x - i, b = y - j, u = Fade(a), v = Fade(b);
            double south = (1 - u) * Dot(seed, i, j, a, b) + u * Dot(seed, i + 1, j, a - 1, b);
            double north = (1 - u) * Dot(seed, i, j + 1, a, b - 1) + u * Dot(seed, i + 1, j + 1, a - 1, b - 1);
            return ((1 - v) * south + v * north) * 1.7;
        }

        internal static double Octaves(int seed, double x, double y, int count, bool ridged = false)
        {
            double sum = 0, amplitude = 0.5;
            for (int i = 0; i < count; i++)
            {
                double n = Gradient(unchecked(seed + i * 103), x, y);
                sum += amplitude * (ridged ? Math.Max(0, 1 - Math.Abs(n)) : n);
                double nextX = 1.6 * x - 1.2 * y + 5.4;
                y = 1.2 * x + 1.6 * y - 3.8;
                x = nextX;
                amplitude *= 0.53;
            }
            return sum;
        }
    }
}
