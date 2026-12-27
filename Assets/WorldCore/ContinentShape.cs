using System;
using System.Collections.Generic;

namespace TileWorld.Core
{
    // Distance to a branching network of tapered arms, measured in km.
    // This field does not depend on plate layout, motion or output resolution.
    internal sealed class ContinentShape
    {
        private readonly struct Arm
        {
            private readonly double x, y, ex, ey, length, radius, slope, shift;

            internal Arm(double x, double y, double angle, double length, double start, double end)
            {
                this.x = x;
                this.y = y;
                this.length = length;
                ex = Math.Cos(angle);
                ey = Math.Sin(angle);
                radius = start;
                slope = (end - start) / length;
                shift = slope / Math.Sqrt(1 - slope * slope);
            }

            internal double Distance(double px, double py)
            {
                double dx = px - x, dy = py - y;
                double along = dx * ex + dy * ey;
                double across = Math.Abs(dx * ey - dy * ex);
                // Minimize distance to the centre line minus its changing radius.
                double t = Math.Max(0, Math.Min(length, along + across * shift));
                return Math.Sqrt((along - t) * (along - t) + across * across) - (radius + slope * t);
            }
        }

        private readonly Arm[] arms;
        private readonly double unit;
        internal double Unit => unit;
        private readonly double warp;

        internal ContinentShape(WorldSettings p)
        {
            uint state = unchecked((uint)p.Seed ^ 0xFC56A123u);
            double Next()
            {
                state = unchecked(1664525u * state + 1013904223u);
                return state / 4294967296.0;
            }

            double span = Math.Min(p.WidthKm, p.HeightKm);
            double width = p.WidthKm - 2 * p.OceanBandKm, height = p.HeightKm - 2 * p.OceanBandKm;
            double scale = Math.Sqrt(width * height / p.CoreCount);
            unit = Math.Min(scale, span);
            warp = Math.Min(p.ContinentKm, unit * 0.77);
            var centres = new (double x, double y)[p.CoreCount];
            // Choose separated centres first. Keep several regional anchors when
            // clustering, so two groups can occupy opposite ends of the world.
            int anchors = Math.Max(1, (int)Math.Sqrt(p.CoreCount));
            for (int i = 0; i < centres.Length; ++i)
            {
                double best = -1;
                for (int k = 0; k < 32; ++k)
                {
                    double x = p.WidthKm * 0.5 + (Next() - 0.5) * (width - 0.42 * unit);
                    double y = p.HeightKm * 0.5 + (Next() - 0.5) * (height - 0.42 * unit);
                    double nearest = double.PositiveInfinity;
                    for (int j = 0; j < i; ++j)
                    {
                        double dx = x - centres[j].x, dy = y - centres[j].y;
                        nearest = Math.Min(nearest, dx * dx + dy * dy);
                    }
                    if (nearest <= best) continue;
                    best = nearest;
                    centres[i] = (x, y);
                }
            }

            var paths = new List<Arm>();
            double stretch = p.Elongation / 100.0;
            for (int i = 0; i < centres.Length; ++i)
            {
                var (x, y) = centres[i];
                if (i >= anchors)
                {
                    double best = double.PositiveInfinity;
                    var target = centres[0];
                    for (int j = 0; j < anchors; ++j)
                    {
                        double dx = centres[j].x - x, dy = centres[j].y - y;
                        double d = dx * dx + dy * dy;
                        if (d >= best) continue;
                        best = d;
                        target = centres[j];
                    }
                    x += (target.x - x) * p.Clustering * 0.0075;
                    y += (target.y - y) * p.Clustering * 0.0075;
                }
                double angle = Next() * 2 * Math.PI;
                // Bias the main axis along the long side on very narrow worlds.
                angle = Math.Atan2(Math.Sin(angle) * height, Math.Cos(angle) * width);
                double size = unit * (0.80 + 0.42 * Next());
                double radius = size * (0.36 - 0.15 * stretch);
                double reach = size * (0.09 + 0.57 * stretch) * Math.Max(1, scale / unit);
                double bend = (Next() - 0.5) * 1.9;
                for (int side = 0; side < 2; ++side)
                {
                    double direction = angle + side * Math.PI + (side == 0 ? bend : -bend) * 0.35;
                    double length = reach * (0.36 + Next() * 0.28);
                    double mid = radius - Math.Min(radius * 0.35, length * 0.44);
                    paths.Add(new Arm(x, y, direction, length, radius, mid));
                    double bx = x + length * Math.Cos(direction), by = y + length * Math.Sin(direction);
                    double tip = mid - Math.Min(mid * 0.65, length * 0.55);
                    paths.Add(new Arm(bx, by, direction + bend * (side == 0 ? 1 : -1), length, mid, tip));
                    if (side == 0 || Next() < 0.50)
                    {
                        double fork = direction + (Next() < 0.5 ? -1 : 1) * (0.83 + Next() * 1.1);
                        double branch = reach * (0.42 + Next() * 0.43);
                        paths.Add(new Arm(bx, by, fork, branch, mid * 0.72,
                            mid * 0.72 - Math.Min(mid * 0.46, branch * 0.5)));
                    }
                }
            }
            arms = paths.ToArray();
        }

        internal double Score(double x, double y, double warpX, double warpY,
            double land, double coast, double edge, double transition)
        {
            if (edge <= 0) return double.NegativeInfinity;
            double px = x + warpX * warp, py = y + warpY * warp;
            double distance = double.PositiveInfinity;
            foreach (var arm in arms)
                distance = Math.Min(distance, arm.Distance(px, py));
            // Gradually discourage land near the ocean band without cutting off a peninsula.
            double falloff = Math.Max(0, transition / edge - 1);
            return -distance / unit + 0.26 * land + 0.11 * coast - 0.045 * falloff * falloff;
        }
    }
}
