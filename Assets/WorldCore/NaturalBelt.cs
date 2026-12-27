using System;

namespace TileWorld.Core
{
    // Static, overlapping centres of deformation. Local coordinates run along
    // the plate edge and across it, in units of the regional belt width.
    internal sealed class NaturalBelt
    {
        private const double Step = 0.82;
        private readonly WorldSettings settings;
        private readonly Segment[] segments;

        private struct Segment
        {
            internal double Position, Offset, Tilt, Fork, Width, Length, Strength;
            internal double Age, ArcOffset, TrenchOffset, TrenchWidth, Depth;
        }

        internal NaturalBelt(WorldSettings p, double x, double y, double nx, double ny,
            double length, double width, int index)
        {
            settings = p;
            uint state = unchecked((uint)p.Seed * 0x9e3779b9u ^ (uint)index * 0xb5297a4du ^ 0x947a61c3u);
            double Next()
            {
                state = unchecked(1664525u * state + 1013904223u);
                return state / 4294967296.0;
            }

            double continuity = p.BeltContinuity / 100.0;
            segments = new Segment[1 + (int)Math.Ceiling(length / (Step * width))];
            for (int i = 0; i < segments.Length; i++)
            {
                double pos = (i + (Next() - 0.5) * 0.46) * Step;
                double u = x / width - pos * ny, v = y / width + pos * nx;
                double age = Clamp(p.ReliefAge / 100.0 + 0.60 * Noise.Octaves(p.Seed ^ 36881, u * 0.26, v * 0.26, 3));
                double bend = Noise.Octaves(p.Seed ^ 73533, u * 0.48, v * 0.48, 3);
                double activity = Clamp(Next() * 1.35 + 0.75 * continuity - 0.38);
                segments[i] = new Segment
                {
                    Position = pos,
                    Offset = 0.65 * bend + 0.36 * (Next() - 0.5),
                    Tilt = 0.76 * (Next() - 0.5),
                    Fork = (Next() < 0.5 ? -1 : 1) * (0.42 + 0.70 * Next()),
                    Length = 0.42 + 0.59 * continuity + 0.50 * Next(),
                    Width = 0.65 + 0.65 * Next(),
                    Strength = 0.15 + 0.95 * activity,
                    Age = age,
                    ArcOffset = 0.36 + 0.48 * Next(),
                    TrenchOffset = 0.10 + 0.23 * Next(),
                    TrenchWidth = 0.17 + 0.22 * Next(),
                    Depth = 0.83 + 0.38 * Next()
                };
            }
        }

        private static double Clamp(double value) => Math.Max(0, Math.Min(1, value));

        // Squared compact kernels vanish smoothly at the ends of each lobe.
        private static double Lobe(double along, double across)
        {
            double t = Math.Max(0, 1 - along * along - across * across);
            return t * t;
        }

        private static double Massif(double s, double d, in Segment part, double detail)
        {
            // The flank splits from the principal crest. Valleys remain between
            // the two crests except where they meet. Older cores favour foothills.
            double age = part.Age;
            double foothills = Lobe(s * 0.72, d / 1.12);
            double crest = Lobe(s, d / (0.38 + 0.24 * age));
            double spur = Lobe((s - 0.27) / 0.87, (d - (s + 0.2) * part.Fork) / (0.28 + 0.18 * age));
            double peaks = Math.Max(crest, 0.74 * spur);
            return part.Strength * (0.36 * foothills * (1 - 0.32 * age)
                + peaks * (1 - 0.80 * age) * (0.52 + 0.83 * detail));
        }

        internal double Sample(double along, double d, double a, double b, double crust,
            bool upperA, double strength, double wave, double roughness, double submerged, out TectonicFeature kind)
        {
            double spread = settings.BeltWidth / 100.0;
            double collision = 0, coast = 0, arc = 0, trench = 0, rift = 0, ridge = 0;
            double landA = a * (1 - b), landB = b * (1 - a);
            double ocean = (1 - a) * (1 - b);
            double upperLeft = landA + (upperA ? ocean : 0);
            double upperRight = landB + (upperA ? 0 : ocean);
            double grain = roughness - 0.62;
            // The largest lobe reaches just over two intervals including jitter.
            int centre = (int)Math.Floor(along / Step);
            int end = Math.Min(segments.Length - 1, centre + 3);
            for (int i = Math.Max(0, centre - 3); i <= end; ++i)
            {
                ref readonly var part = ref segments[i];
                double t = along - part.Position + 0.13 * wave;
                double s = t / part.Length;
                if (Math.Abs(s) > 1.4) continue;
                double axis = part.Offset + part.Tilt * t + 0.32 * wave + 0.13 * grain;
                double w = part.Width * spread;
                if (strength < 0)
                {
                    double q = (d - axis * 0.72) / w;
                    double strain = part.Strength * (1 - 0.45 * part.Age);
                    ridge = Math.Max(ridge, strain * Lobe(0.85 * s, q / 0.78));
                    rift = Math.Max(rift, strain * Lobe(s, q / 0.42));
                    continue;
                }

                // A distributed hinge, offset from the plate geometry. Broad
                // shoulders link neighbouring groups even where summits break.
                double detail = roughness * roughness;
                double qLand = (d - axis) / w;
                double group = Massif(s, qLand, part, detail)
                    + 0.24 * Lobe(0.76 * s, qLand / 1.48) * (1 - part.Age);
                collision = Math.Max(collision, group);
                double coastAxis = 0.55 * axis;
                double left = (d - coastAxis + part.ArcOffset) / (0.84 * w);
                double right = (d - coastAxis - part.ArcOffset) / (0.84 * w);
                coast = Math.Max(coast, landA * Massif(s, left, part, detail)
                    + landB * Massif(s, right, part, detail));

                // Isolated summits on a mostly submerged arc, separated from
                // a longer, asymmetric trough on the descending side.
                double qArc = upperA ? left : right;
                double cones = Lobe(s / 0.52, qArc / 0.40);
                double bank = Lobe(s, qArc / 0.70);
                arc = Math.Max(arc, (0.32 * bank + 1.24 * cones) * part.Strength
                    * (1 - 0.54 * part.Age) * (0.67 + 0.74 * detail));
                double trough = d - 0.42 * axis;
                double radius = part.TrenchWidth * Math.Sqrt(spread);
                double cut = upperLeft * Lobe(0.81 * s, (trough - part.TrenchOffset) / radius)
                    + upperRight * Lobe(0.81 * s, (trough + part.TrenchOffset) / radius);
                trench = Math.Max(trench, cut * part.Depth * (0.66 + 0.38 * part.Strength));
            }

            if (strength < 0)
            {
                // A spreading ridge fades on the continental shelf, where a
                // uniform uplift would otherwise create a straight causeway.
                double sea = Clamp(1 - 2.4 * crust);
                ridge *= 2150 * sea * (0.35 + 0.65 * ocean);
                rift *= 1550 * (1 - sea) * (1 - ocean);
                kind = ridge > rift ? TectonicFeature.OceanRidge : TectonicFeature.Rift;
                return -strength * (ridge - rift);
            }

            double continental = Clamp(1.65 * crust);
            collision *= a * b * settings.OrogenyM * (0.32 + 0.68 * continental);
            coast *= settings.OrogenyM * (0.16 + 0.84 * continental);
            arc *= ocean * settings.OrogenyM;
            double offshore = Clamp((0.51 - crust) / 0.32);
            trench *= settings.TrenchM * offshore * offshore * (3 - 2 * offshore) * submerged;
            double uplift = collision + coast + arc;
            kind = trench > uplift ? TectonicFeature.Trench :
                collision >= Math.Max(coast, arc) ? TectonicFeature.Collision :
                coast >= arc ? TectonicFeature.CoastalRange : TectonicFeature.IslandArc;
            return strength * (uplift - trench);
        }
    }
}
