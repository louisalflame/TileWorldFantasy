using System;
using System.Collections.Generic;

namespace TileWorld.Core
{
    public enum BoundaryKind : byte { Stationary, Convergent, Divergent, Transform }

    public readonly struct Plate
    {
        public double XKm { get; }
        public double YKm { get; }
        // Relative speed units, east and north positive.
        public double Vx { get; }
        public double Vy { get; }

        public Plate(double xKm, double yKm, double vx, double vy)
        {
            XKm = xKm;
            YKm = yKm;
            Vx = vx;
            Vy = vy;
        }
    }

    // Static power diagram in a distorted coordinate space. No raster or time step.
    public sealed class PlateField
    {
        private readonly WorldSettings settings;
        private readonly double scale;
        private readonly double[,] closingSpeed;
        private readonly (double x, double y, double weight)[] sites;
        public IReadOnlyList<Plate> Plates { get; }

        internal PlateField(WorldSettings p)
        {
            settings = p;
            scale = Math.Min(Math.Sqrt((double)p.WidthKm * p.HeightKm / p.PlateCount),
                Math.Min(p.WidthKm, p.HeightKm));
            var plates = new Plate[p.PlateCount];
            Plates = Array.AsReadOnly(plates);
            closingSpeed = new double[p.PlateCount, p.PlateCount];
            sites = new (double, double, double)[plates.Length];
            uint state = unchecked((uint)p.Seed ^ 0xB39831CDu);
            double Next()
            {
                state = unchecked(1664525u * state + 1013904223u);
                return state / 4294967296.0;
            }

            // Best of several candidates avoids crowding, including on narrow maps.
            double margin = 0.16 * scale;
            for (int i = 0; i < plates.Length; i++)
            {
                double best = -1, cx = 0, cy = 0;
                for (int k = 0; k < 24; k++)
                {
                    double x = margin + Next() * (p.WidthKm - 2 * margin);
                    double y = margin + Next() * (p.HeightKm - 2 * margin);
                    double nearest = double.PositiveInfinity;
                    for (int j = 0; j < i; j++)
                        nearest = Math.Min(nearest, Squared(x - plates[j].XKm, y - plates[j].YKm));
                    if (nearest <= best) continue;
                    best = nearest;
                    cx = x;
                    cy = y;
                }
                double angle = Next() * Math.PI * 2;
                double speed = (0.25 + 0.75 * Next()) * p.PlateActivity / 100;
                plates[i] = new Plate(cx, cy, speed * Math.Cos(angle), speed * Math.Sin(angle));
                var point = Warp(cx, cy);
                sites[i] = (point.x, point.y, 0);
            }

            // Cap each influence below its nearest squared separation. Every plate
            // then owns its centre even at maximum size variation.
            for (int i = 0; i < sites.Length; i++)
            {
                double nearest = double.PositiveInfinity;
                for (int j = 0; j < sites.Length; j++)
                    if (i != j) nearest = Math.Min(nearest,
                        Squared(sites[i].x - sites[j].x, sites[i].y - sites[j].y));
                sites[i].weight = nearest * Next() * 0.72 * p.PlateVariation / 100;
                for (int j = 0; j < i; j++)
                {
                    var a = plates[i];
                    var b = plates[j];
                    var kind = Classify(a, b);
                    if (kind == BoundaryKind.Transform || kind == BoundaryKind.Stationary) continue;
                    double dx = b.XKm - a.XKm, dy = b.YKm - a.YKm;
                    closingSpeed[i, j] = closingSpeed[j, i] =
                        ((a.Vx - b.Vx) * dx + (a.Vy - b.Vy) * dy) / Math.Sqrt(Squared(dx, dy));
                }
            }
        }

        private static double Squared(double x, double y) => x * x + y * y;

        internal (double x, double y) Warp(double x, double y)
        {
            double u = x * 1.45 / scale, v = y * 1.45 / scale;
            return (x + scale * 0.19 * Noise.Octaves(settings.Seed ^ 32531, u, v, 4),
                    y + scale * 0.19 * Noise.Octaves(settings.Seed ^ 11783, u, v, 4));
        }

        public int At(double xKm, double yKm) => Evaluate(xKm, yKm, false, out _);

        internal int Evaluate(double xKm, double yKm, bool motion, out double compression)
        {
            if (!(xKm >= 0 && xKm <= settings.WidthKm && yKm >= 0 && yKm <= settings.HeightKm))
                throw new ArgumentOutOfRangeException("Coordinates outside the world.");
            return EvaluateWarped(Warp(xKm, yKm), motion, out compression);
        }

        internal int EvaluateWarped((double x, double y) point, bool motion, out double compression)
        {
            compression = 0;
            Span<double> scores = stackalloc double[32];
            double best = double.PositiveInfinity;
            int id = 0;
            for (int i = 0; i < sites.Length; i++)
            {
                var site = sites[i];
                double score = Squared(point.x - site.x, point.y - site.y) - site.weight;
                scores[i] = score;
                if (score >= best) continue;
                best = score;
                id = i;
            }
            if (!motion) return id;
            // Blend all nearby pairs so a triple junction has no abrupt change of sign.
            double sum = 0;
            for (int i = 0; i < sites.Length; i++)
            {
                double t = Math.Max(0, 1 - (scores[i] - best) / (0.46 * scale * scale));
                scores[i] = t * t;
                sum += scores[i];
                if (t == 0) continue;
                for (int j = 0; j < i; j++)
                    compression += closingSpeed[i, j] * scores[i] * scores[j];
            }
            compression = Math.Tanh(4 * compression / (sum * sum));
            return id;
        }

        // Straight edges of the power diagram before the coordinate warp. Clip
        // each bisector to the part where no third site has a lower score.
        internal IEnumerable<(double x, double y, double nx, double ny, double length,
            double speed, bool upperA)> ActiveEdges()
        {
            for (int i = 0; i < sites.Length; i++)
            for (int j = i + 1; j < sites.Length; j++)
            {
                if (closingSpeed[i, j] == 0) continue;
                var a = sites[i];
                var b = sites[j];
                double dx = b.x - a.x, dy = b.y - a.y;
                double d = Math.Sqrt(Squared(dx, dy));
                double nx = dx / d, ny = dy / d;
                double offset = (d * d + a.weight - b.weight) / (2 * d);
                double x = a.x + nx * offset, y = a.y + ny * offset;
                double lo = double.NegativeInfinity, hi = double.PositiveInfinity;
                // A point along the line is (x,y) + t * (-ny,nx).
                void Clip(double slope, double limit)
                {
                    if (slope > 0) hi = Math.Min(hi, limit / slope);
                    else if (slope < 0) lo = Math.Max(lo, limit / slope);
                    else if (limit < 0) hi = double.NegativeInfinity;
                }
                double pad = 0.3 * scale;
                Clip(-ny, settings.WidthKm + pad - x);
                Clip(ny, x + pad);
                Clip(nx, settings.HeightKm + pad - y);
                Clip(-nx, y + pad);
                for (int k = 0; k < sites.Length && hi > lo; k++)
                {
                    if (k == i || k == j) continue;
                    var c = sites[k];
                    double ux = c.x - a.x, uy = c.y - a.y;
                    Clip(2 * (nx * uy - ny * ux), Squared(x - c.x, y - c.y) - c.weight
                        - Squared(x - a.x, y - a.y) + a.weight);
                }
                if (hi <= lo) continue;
                // Stable polarity when both sides are oceanic.
                bool upperA = ((settings.Seed ^ (i * 31 + j)) & 1) == 0;
                yield return (x - ny * lo, y + nx * lo, nx, ny, hi - lo, closingSpeed[i, j], upperA);
            }
        }

        // One classification per pair. Approximate the regional normal by the
        // centre axis, ignoring small bends introduced by the coordinate warp.
        public static BoundaryKind Classify(Plate a, Plate b)
        {
            double vx = a.Vx - b.Vx, vy = a.Vy - b.Vy;
            if (Squared(vx, vy) < 1e-8) return BoundaryKind.Stationary;
            double dx = b.XKm - a.XKm, dy = b.YKm - a.YKm;
            if (dx == 0 && dy == 0) throw new ArgumentException("Plate centres must be distinct.");
            double closing = vx * dx + vy * dy;
            double sliding = vy * dx - vx * dy;
            if (Math.Abs(sliding) > 2 * Math.Abs(closing)) return BoundaryKind.Transform;
            return closing > 0 ? BoundaryKind.Convergent : BoundaryKind.Divergent;
        }
    }
}
