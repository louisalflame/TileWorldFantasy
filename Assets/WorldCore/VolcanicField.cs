using System;
using System.Collections.Generic;

namespace TileWorld.Core
{
    public enum VolcanoShape { Cone, Shield, Caldera }
    public enum VolcanoState { Active, Dormant, Extinct }

    // Kilometre-space catalogue. Candidates are evaluated on the unmodified
    // crust during WorldField construction, before this field is attached.
    internal sealed class VolcanicField
    {
        internal sealed class Cone
        {
            internal double X, Y, Radius, Rise, Rim, Phase, Wear;
            internal VolcanoShape Shape;
            internal VolcanoState State;
            internal TectonicFeature Origin;
            internal bool MarineBase;
            internal int Seed, Channels;
            internal double Reach, Stretch, Breach, SpurX, SpurY, SpurWidth, SpurHeight;

            // Distances are in units of this mountain's nominal radius. Keep
            // the vent anchored while progressively distorting the foothills.
            internal Surface Sample(double xKm, double yKm)
            {
                double x = (xKm - X) / Radius, y = (yKm - Y) / Radius;
                double r = Math.Sqrt(x*x + y*y);
                if (r >= Reach) return new Surface(2, Rim, 0, 0);
                double warp = Math.Min(1, r * (1.15 + r * 1.6));
                double u = x + warp * 0.23 * Noise.Octaves(Seed, x * 1.7, y * 1.7, 3);
                double v = y + warp * 0.23 * Noise.Octaves(Seed ^ 315, x * 1.7, y * 1.7, 3);
                double a = Math.Atan2(v, u) + Phase;
                double rock = Noise.Octaves(Seed ^ 791, x * 5, y * 5, 3);
                double asymmetry = 0.5 + 0.5 * Math.Min(1, r * 2);
                double d = Math.Sqrt(u*u + v*v) * (1 + asymmetry * (Stretch * Math.Cos(2*a)
                    + 0.16 * Math.Sin(a + Phase) + 0.13 * rock));
                double rim = Rim * (1 + 0.13 * Math.Sin(3*a + Phase) + 0.15 * rock);
                double t = Math.Max(0, (d - rim) / (1 - rim));
                double wall = Math.Min(1, d / rim);
                double profile;
                if (d < rim)
                {
                    double depth = Shape == VolcanoShape.Caldera ? 0.64 : 0.26;
                    double floor = Shape == VolcanoShape.Caldera ? wall * wall * wall : wall * wall;
                    profile = 1 - depth * (1 - 0.68 * Wear) * (1 - floor);
                }
                else if (Shape == VolcanoShape.Shield)
                    profile = Math.Pow(Math.Max(0, 1 - Math.Pow(t, 1.36)), 1.65);
                else if (Shape == VolcanoShape.Caldera)
                    profile = Math.Pow(Math.Max(0, 1 - Math.Pow(t, 1.45)), 2.2);
                else profile = Math.Pow(Math.Max(0, 1 - t), 1.45 + Wear * 0.65);

                // Valleys bend and split on the lower flanks. Fade angular
                // terms at the vent so the centre remains continuous.
                double fan = a * Channels + 2.6 * rock + 1.3 * d;
                double valley = Math.Pow(0.5 + 0.5 * Math.Cos(fan), 3);
                double incision = (0.14 + 0.48 * Wear) * valley * Math.Min(1, t * 5);
                double notch = Breach * Math.Pow(0.5 + 0.5 * Math.Cos(a), 10) * wall;
                profile *= (1 - incision) * (1 - notch) *
                    (1 + wall * (0.55 + 0.45 * Wear) * (0.14 * rock + 0.06 * Math.Sin(4*a + Phase)));

                // A flank vent sits on the apron of its parent. Keep it out
                // of the main crater and out of the independent site count.
                double spur = 0;
                if (SpurHeight > 0)
                {
                    double sx = u - SpurX, sy = v - SpurY;
                    double distance = Math.Sqrt(sx*sx + sy*sy) / SpurWidth;
                    spur = Math.Pow(Math.Max(0, 1 - distance), 1.5) * Math.Min(1, t * 6);
                    profile += SpurHeight * spur;
                }
                double edge = Math.Min(1, (Reach - r) / 0.28);
                profile *= edge * edge * (3 - 2 * edge);
                return new Surface(d, rim, profile, spur);
            }
        }

        internal readonly struct Surface
        {
            internal readonly double Distance, Rim, Profile, Spur;
            internal Surface(double distance, double rim, double profile, double spur)
            {
                Distance = distance;
                Rim = rim;
                Profile = profile;
                Spur = spur;
            }
        }

        internal readonly List<Cone> Centers = new List<Cone>();
        private const int Bin = 128;
        private readonly int rows;
        private readonly List<Cone>[] bins;

        internal VolcanicField(WorldField field)
        {
            var p = field.Settings;
            rows = 1 + p.HeightKm / Bin;
            bins = new List<Cone>[(1 + p.WidthKm / Bin) * rows];
            double rate = p.VolcanoDensity * 0.01 * Math.Sqrt(p.PlateActivity * 0.01);
            double size = p.VolcanoScale * 0.01;
            // Independent random streams keep size and state stable when
            // adjusting the density or changing another candidate's fate.
            for (int a = 0; a * 52 < p.WidthKm; a++)
            for (int b = 0; b * 52 < p.HeightKm; b++)
            {
                var r = new Random(unchecked(p.Seed ^ a * 73856093 ^ b * 19349663 ^ 0x42ef701));
                double x = (a + 0.15 + 0.7 * r.NextDouble()) * 52;
                double y = (b + 0.15 + 0.7 * r.NextDouble()) * 52;
                if (!Inside(x, y)) continue;
                var sample = field.Sample(x, y);
                var f = sample.Feature;
                double weight = f == TectonicFeature.IslandArc ? 0.39 :
                    f == TectonicFeature.CoastalRange ? 0.26 :
                    f == TectonicFeature.OceanRidge ? 0.21 :
                    f == TectonicFeature.Rift ? 0.12 : 0;
                bool hotspot = f == TectonicFeature.None;
                if (hotspot) weight = 0.0025;
                else weight *= Math.Min(1, Math.Abs(sample.TectonicM) / 420);
                if (r.NextDouble() >= weight * rate) continue;
                double angle = r.NextDouble() * 2 * Math.PI;
                int length = hotspot && sample.ElevationM < 0 ? 3 : 1;
                for (int k = 0; k < length; k++)
                {
                    double cx = x + k * 58 * Math.Cos(angle), cy = y + k * 58 * Math.Sin(angle);
                    if (!Inside(cx, cy)) break;
                    var baseSample = k == 0 ? sample : field.Sample(cx, cy);
                    if (baseSample.Feature == TectonicFeature.Trench || baseSample.ElevationM > 4900) continue;
                    double roll = r.NextDouble();
                    var shape = hotspot ? VolcanoShape.Shield : roll < 0.17 ? VolcanoShape.Caldera :
                        roll < (f == TectonicFeature.OceanRidge || f == TectonicFeature.Rift ? 0.78 : 0.36)
                        ? VolcanoShape.Shield : VolcanoShape.Cone;
                    double age = r.NextDouble() * 0.82 + p.ReliefAge * 0.003 + k * 0.26;
                    var state = age < 0.44 ? VolcanoState.Active : age < 0.76 ? VolcanoState.Dormant : VolcanoState.Extinct;
                    double wear = Math.Min(1, age);
                    double radius = (shape == VolcanoShape.Shield ? 42 : shape == VolcanoShape.Caldera ? 33 : 24)
                        * (0.8 + r.NextDouble() * 0.6) * Math.Sqrt(size);
                    double height = (baseSample.ElevationM < 0 ? 2100 : 1300) + 2600 * r.NextDouble();
                    if (f == TectonicFeature.OceanRidge) height *= 0.62;
                    if (hotspot && baseSample.ElevationM < 0) height += 1350;
                    var cone = new Cone {
                        X = cx, Y = cy, Shape = shape, State = state, Origin = f,
                        Radius = radius, MarineBase = baseSample.ElevationM < 0,
                        Rise = height * size * (1 - 0.44 * wear),
                        Rim = shape == VolcanoShape.Caldera ? 0.40 : shape == VolcanoShape.Shield ? 0.14 : 0.18,
                        Wear = wear, Phase = angle
                    };
                    // Do not advance the catalogue stream when adding local detail.
                    int seed = unchecked(p.Seed ^ a * 17389 ^ b * 8999 ^ k * 557);
                    var detail = new Random(seed);
                    cone.Seed = seed;
                    cone.Stretch = 0.10 + 0.16 * detail.NextDouble();
                    cone.Channels = detail.Next(5, 11);
                    if (detail.NextDouble() < 0.08 + wear * 0.55)
                        cone.Breach = 0.44 + 0.36 * wear;
                    if (detail.NextDouble() < 0.53)
                    {
                        double direction = angle + 2 * Math.PI * detail.NextDouble();
                        double offset = 0.58 + 0.29 * detail.NextDouble();
                        cone.SpurX = offset * Math.Cos(direction);
                        cone.SpurY = offset * Math.Sin(direction);
                        cone.SpurWidth = 0.23 + 0.16 * detail.NextDouble();
                        cone.SpurHeight = (0.28 + 0.32 * detail.NextDouble()) * (1 - wear * 0.5);
                    }
                    Centers.Add(cone);
                    double margin = Math.Min(Math.Min(cx, p.WidthKm - cx), Math.Min(cy, p.HeightKm - cy)) - p.OceanBandKm;
                    double reach = Math.Min(radius * 1.52, margin);
                    cone.Reach = reach / radius;
                    for (int i = Math.Max(0, (int)((cx - reach) / Bin)); i <= Math.Min(p.WidthKm / Bin, (int)((cx + reach) / Bin)); i++)
                    for (int j = Math.Max(0, (int)((cy - reach) / Bin)); j <= Math.Min(p.HeightKm / Bin, (int)((cy + reach) / Bin)); j++)
                        (bins[MathUtility.MapIndex(i, j, rows)] ??= new List<Cone>()).Add(cone);
                }
            }

            // Keep centres fixed when scaling. Long toes taper before the frame.
            bool Inside(double x, double y) => Math.Min(x, p.WidthKm - x) > p.OceanBandKm + 105 &&
                Math.Min(y, p.HeightKm - y) > p.OceanBandKm + 105;
        }

        internal double Rise(double x, double y)
        {
            var nearby = bins[MathUtility.MapIndex((int)(x / Bin), (int)(y / Bin), rows)];
            if (nearby == null) return 0;
            double highest = 0;
            foreach (var c in nearby)
                highest = Math.Max(highest, c.Sample(x, y).Profile * c.Rise);
            return highest;
        }
    }
}
