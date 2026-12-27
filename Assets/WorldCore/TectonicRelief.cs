using System;
using System.Collections.Generic;

namespace TileWorld.Core
{
    public enum TectonicFeature : byte
    {
        None, Collision, CoastalRange, Trench, IslandArc, Rift, OceanRidge
    }

    // Static cross sections along actual shared plate edges. Distance and width
    // are measured in the same distorted km space as the power diagram.
    internal sealed class TectonicRelief
    {
        private sealed class Edge
        {
            public double X, Y, Nx, Ny, Length, Strength;
            public bool UpperA;
            public (double a, double b)[] Samples;
            public NaturalBelt Belt;
        }

        private readonly WorldSettings settings;
        private readonly double width;
        private readonly List<Edge> edges = new List<Edge>();

        internal TectonicRelief(WorldSettings p, PlateField plates, Func<double, double, double> crustAt)
        {
            settings = p;
            double spacing = Math.Min(Math.Sqrt((double)p.WidthKm * p.HeightKm / p.PlateCount),
                Math.Min(p.WidthKm, p.HeightKm));
            width = Math.Min(220, spacing * 0.19);
            foreach (var e in plates.ActiveEdges())
            {
                int steps = Math.Max(1, (int)Math.Ceiling(e.length / (0.2 * width)));
                var edge = new Edge
                {
                    X = e.x, Y = e.y, Nx = e.nx, Ny = e.ny, Length = e.length,
                    Strength = Math.Tanh(e.speed * 1.35), UpperA = e.upperA,
                    Samples = new (double, double)[steps + 1]
                };
                for (int i = 0; i <= steps; i++)
                {
                    double t = e.length * i / steps;
                    double x = e.x - t * e.ny, y = e.y + t * e.nx;
                    double dx = e.nx * width * 0.57, dy = e.ny * width * 0.57;
                    edge.Samples[i] = (Probe(x - dx, y - dy), Probe(x + dx, y + dy));
                }
                if (p.TerrainMode >= 5)
                    edge.Belt = new NaturalBelt(p, e.x, e.y, e.nx, e.ny, e.length, width, edges.Count);
                edges.Add(edge);
            }

            // Invert the small warp approximately only for the two crust probes.
            // Do this once per cross section, never per rendered pixel.
            double Probe(double u, double v)
            {
                double x = u, y = v;
                for (int i = 0; i < 5; i++)
                {
                    var point = plates.Warp(x, y);
                    x += 0.72 * (u - point.x);
                    y += 0.72 * (v - point.y);
                }
                if (x < 0 || y < 0 || x > p.WidthKm || y > p.HeightKm) return 0;
                return crustAt(x, y);
            }
        }

        // Smooth bell with compact support. It reaches zero with zero slope.
        private static double Band(double d, double radius)
        {
            double t = Math.Max(0, 1 - d * d / (radius * radius));
            return t * t;
        }

        internal double Sample(double x, double y, double crust, double submerged, out TectonicFeature feature)
        {
            double up = 0, down = 0, maxUp = 0, maxDown = 0;
            var rising = TectonicFeature.None;
            var sinking = TectonicFeature.None;
            double roughness = 0, wave = 0;
            bool textured = false;
            foreach (var edge in edges)
            {
                double dx = x - edge.X, dy = y - edge.Y;
                // Negative distances are on plate A, positive on B.
                double d = (dx * edge.Nx + dy * edge.Ny) / width;
                if (Math.Abs(d) >= (edge.Belt == null ? 1.5 : 3.2)) continue;
                double along = dy * edge.Nx - dx * edge.Ny;
                double t = Math.Max(0, Math.Min(edge.Length, along));
                double fade = Band((along - t) / width, edge.Belt == null ? 0.55 : 0.88)
                    * Math.Min(1, edge.Length / (0.5 * width));
                if (edge.Belt != null && Math.Abs(d) > 2)
                    fade *= Band(Math.Abs(d) - 2, 1.2);
                if (fade <= 0) continue;
                double sample = t / edge.Length * (edge.Samples.Length - 1);
                int k = Math.Min((int)sample, edge.Samples.Length - 2);
                var l = edge.Samples[k];
                var r = edge.Samples[k + 1];
                double a = l.a + (r.a - l.a) * (sample - k);
                double b = l.b + (r.b - l.b) * (sample - k);
                if (!textured)
                {
                    wave = Noise.Octaves(settings.Seed ^ 15337, x / width, y / width, 3);
                    roughness = Noise.Octaves(settings.Seed ^ 7331, x * 2.6 / width, y * 2.6 / width, 5, true);
                    textured = true;
                }
                TectonicFeature kind;
                double delta = edge.Belt == null
                    ? Profile(d, a, b, crust, edge.UpperA, edge.Strength, wave, roughness, out kind)
                    : edge.Belt.Sample(along / width, d, a, b, crust, edge.UpperA, edge.Strength,
                        wave, roughness, submerged, out kind);
                delta *= fade;
                // Smooth maximum for each sign. Keep the dominant cause on
                // the winning side even if several small belts oppose one.
                double fourth = delta * delta * delta * delta;
                if (delta > 0) up += fourth;
                else down += fourth;
                if (delta > maxUp) { maxUp = delta; rising = kind; }
                if (delta < maxDown) { maxDown = delta; sinking = kind; }
            }
            feature = up > down ? rising : sinking;
            return Math.Sqrt(Math.Sqrt(up)) - Math.Sqrt(Math.Sqrt(down));
        }

        private double Profile(double d, double a, double b, double crust, bool upperA,
            double strength, double wave, double roughness, out TectonicFeature kind)
        {
            if (strength < 0)
            {
                double ocean = 0.5 * ((1 - a) * (1 - b) + 1 - crust);
                double ridge = ocean * 2100 * Band(d, 0.66);
                double rift = (1 - ocean) * 1600 * Band(d, 0.34);
                kind = ridge > rift ? TectonicFeature.OceanRidge : TectonicFeature.Rift;
                return -strength * (ridge - rift) * (0.85 + 0.32 * roughness);
            }

            // Blend four end members continuously along one boundary. A mixed
            // margin always puts the trench offshore and the range inland.
            double bothLand = a * b, bothSea = (1 - a) * (1 - b);
            double landA = a * (1 - b), landB = b * (1 - a);
            double oceanA = upperA ? bothSea : 0, oceanB = upperA ? 0 : bothSea;
            double relief = settings.OrogenyM * (0.48 + 0.76 * roughness * roughness);
            double summit = 0.52 + 0.18 * wave;
            double collision = bothLand * (0.46 * Band(d, 1.44)
                + 0.68 * Band(d + 0.18 * wave, 0.55)) * relief;
            double coast = (landA * Band(d + summit, 0.58) + landB * Band(d - summit, 0.58)) * relief;
            double arc = (oceanA * Band(d + summit, 0.32) + oceanB * Band(d - summit, 0.32))
                * relief * Math.Max(0, 1.12 + 1.15 * wave);
            double offshore = Math.Max(0, Math.Min(1, (0.51 - crust) / 0.32));
            double trench = ((landA + oceanA) * Band(d - 0.17, 0.26)
                + (landB + oceanB) * Band(d + 0.17, 0.26)) * settings.TrenchM
                * offshore * offshore * (3 - 2 * offshore) * (0.92 + 0.22 * wave);
            double uplift = collision + coast + arc;
            kind = trench > uplift ? TectonicFeature.Trench :
                collision >= Math.Max(coast, arc) ? TectonicFeature.Collision :
                coast >= arc ? TectonicFeature.CoastalRange : TectonicFeature.IslandArc;
            return strength * (uplift - trench);
        }
    }
}
