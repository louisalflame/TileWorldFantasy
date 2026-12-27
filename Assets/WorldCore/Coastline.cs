using System;
using System.Collections.Generic;

namespace TileWorld.Core
{
    // Geometry uses the same distance unit as the continental margin. The
    // buckets only accelerate continuous queries, independent of raster size.
    internal sealed class Coastline
    {
        private const double Bucket = 0.24;
        private readonly WorldSettings settings;
        private readonly double unit;
        private readonly int rows;
        private readonly List<Headland>[] nearby;

        private readonly struct Headland
        {
            internal readonly double X, Y, Extent;
            private readonly double dx, dy, length, width, bend, taper;

            internal Headland(double x, double y, double angle, double length, double width, double bend, double taper)
            {
                X = x;
                Y = y;
                dx = Math.Cos(angle);
                dy = Math.Sin(angle);
                this.length = length;
                this.width = width;
                this.bend = bend;
                this.taper = taper;
                Extent = 2 * length + 3 * width + Math.Abs(bend) + WarpLimit;
            }

            internal double Raise(double x, double y, double margin)
            {
                double u = x - X, v = y - Y;
                double s = (dx * u + dy * v) / length;
                if (Math.Abs(s) >= 2) return margin;
                double cross = dx * v - dy * u - bend * Math.Min(1, s * s);
                double t = cross / (width * (1 - taper * Math.Max(-1, Math.Min(1, s))));
                double r2 = s * s + t * t;
                if (r2 >= 4) return margin;
                // A shallow submerged apron blends each tip into the shelf.
                double top = Math.Min(0.095, 3.6 * width) * (1 - r2);
                return margin + Math.Max(0, top - margin) * Smooth((4 - r2) / 3);
            }
        }

        internal Coastline(WorldSettings p, double unit, Func<double, double, double> margin)
        {
            settings = p;
            this.unit = unit;
            double w = p.WidthKm / unit, h = p.HeightKm / unit;
            int columns = 1 + (int)(w / Bucket);
            rows = 1 + (int)(h / Bucket);
            nearby = new List<Headland>[columns * rows];
            if (p.PeninsulaReach == 0 && p.IslandDensity == 0) return;

            void Add(Headland item)
            {
                int minX = Math.Max(0, (int)((item.X - item.Extent) / Bucket));
                int minY = Math.Max(0, (int)((item.Y - item.Extent) / Bucket));
                int maxX = Math.Min(columns - 1, (int)((item.X + item.Extent) / Bucket));
                int maxY = Math.Min(rows - 1, (int)((item.Y + item.Extent) / Bucket));
                for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                    (nearby[MathUtility.MapIndex(x, y, rows)] ??= new List<Headland>()).Add(item);
            }

            double At(double x, double y) => x <= 0 || y <= 0 || x >= w || y >= h
                ? -0.4 : Math.Max(-0.4, margin(x * unit, y * unit));
            uint state = unchecked((uint)p.Seed ^ 0x5d36ca79u);
            double Next()
            {
                state = unchecked(1664525u * state + 1013904223u);
                return state / 4294967296.0;
            }

            // Locate actual land/water crossings along the outward gradient.
            // Prefer open water and space the roots apart before deciding
            // which sites get peninsulas and which get offshore chains.
            var roots = new List<(double x, double y)>();
            const double step = 0.11, probe = 0.04;
            for (double i = 0; i < w; i += step)
            for (double j = 0; j < h; j += step)
            {
                double x = i + Next() * step, y = j + Next() * step;
                if (Math.Abs(At(x, y)) > 0.085) continue;
                double angle = Math.Atan2(At(x, y - probe) - At(x, y + probe),
                    At(x - probe, y) - At(x + probe, y));
                double dx = Math.Cos(angle), dy = Math.Sin(angle);
                double lo = -0.08, hi = 0.08;
                if (At(x + lo * dx, y + lo * dy) <= 0 || At(x + hi * dx, y + hi * dy) >= 0) continue;
                for (int k = 0; k < 6; ++k)
                {
                    double mid = (lo + hi) / 2;
                    if (At(x + mid * dx, y + mid * dy) > 0) lo = mid;
                    else hi = mid;
                }
                x += lo * dx;
                y += lo * dy;
                if (At(x + 0.13 * dx, y + 0.13 * dy) >= -0.035 ||
                    Edge(x + 0.12 * dx, y + 0.12 * dy) < 0.06) continue;
                if (roots.Exists(r => (r.x - x) * (r.x - x) + (r.y - y) * (r.y - y) < 0.23 * 0.23)) continue;
                roots.Add((x, y));

                // Consume the same random sequence at every setting, so adding
                // islands cannot move existing headlands or other chains.
                if (Next() < 0.52)
                {
                    double a = angle + (Next() - 0.5) * 1.7;
                    double reach = (0.13 + 0.14 * Next()) * p.PeninsulaReach / 100.0;
                    double radius = (0.024 + 0.029 * Next()) * Math.Sqrt(p.PeninsulaReach / 100.0);
                    double curve = (Next() - 0.5) * reach * 0.60;
                    if (reach > 0)
                        Add(new Headland(x + 0.30 * reach * Math.Cos(a), y + 0.30 * reach * Math.Sin(a),
                            a, 0.70 * reach, radius, curve, 0.32));
                }
                else
                {
                    bool include = Next() < p.IslandDensity / 100.0;
                    double offset = 0.085 + 0.10 * Next();
                    double a = angle + (Next() < 0.5 ? -1 : 1) * (0.85 + 0.85 * Next());
                    double turn = (Next() - 0.5) * 0.85;
                    int count = 3 + (int)(5 * Next());
                    for (int k = 0; k < count; k++)
                    {
                        double s = k - 0.5 * (count - 1);
                        double along = s * 0.056 + (Next() - 0.5) * 0.044;
                        double across = (Next() - 0.5) * 0.070 + 0.01 * turn * s * s;
                        double px = x + offset * dx + along * Math.Cos(a) - across * Math.Sin(a);
                        double py = y + offset * dy + along * Math.Sin(a) + across * Math.Cos(a);
                        double size = Next();
                        double radius = (0.006 + 0.018 * size * size) / (1 + 0.13 * Math.Abs(s));
                        double axis = a + (Next() - 0.5) * 1.1 + turn * s * 0.3;
                        double length = radius * (1.35 + 1.2 * Next());
                        if (include && Edge(px, py) > 0.05 && At(px, py) < -0.025)
                            Add(new Headland(px, py, axis, length, radius, 0.35 * radius, 0.22));
                    }
                }
            }
        }

        private double Edge(double x, double y) => Math.Min(Math.Min(x, settings.WidthKm / unit - x),
            Math.Min(y, settings.HeightKm / unit - y)) - settings.OceanBandKm / unit;

        private static double Smooth(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
        private const double WarpLimit = 0.04;

        // A shared distortion bends neighbouring islands in related directions.
        // Bound its reach explicitly so bucket edges never truncate a feature.
        private static double Warp(int seed, double x, double y)
        {
            double shift = 0.039 * Noise.Octaves(seed, x * 11, y * 11, 4);
            return Math.Max(-WarpLimit, Math.Min(WarpLimit, shift));
        }

        internal double Margin(double xKm, double yKm, double margin)
        {
            if (margin >= 0.18 || margin <= -0.48) return margin;
            double x = xKm / unit, y = yKm / unit;
            var items = nearby[MathUtility.MapIndex((int)(x / Bucket), (int)(y / Bucket), rows)];
            double shaped = margin;
            if (items != null)
            {
                double u = x + Warp(settings.Seed ^ 17343, x, y);
                double v = y + Warp(settings.Seed ^ 31651, x, y);
                foreach (var item in items) shaped = item.Raise(u, v, shaped);
            }
            if (settings.CoastDetail > 0 && Math.Abs(shaped) < 0.16)
            {
                double exposure = 0.85 + Noise.Octaves(settings.Seed ^ 6741, x * 3, y * 3, 2);
                double bays = Noise.Octaves(settings.Seed ^ 32841, x * 14, y * 14, 4);
                shaped += settings.CoastDetail * 0.0014 * exposure * bays * Smooth((0.16 - Math.Abs(shaped)) / 0.12);
            }
            double weight = Smooth((margin + 0.48) / 0.14) * Smooth(Edge(x, y) / 0.055);
            return margin + (shaped - margin) * weight;
        }
    }
}
