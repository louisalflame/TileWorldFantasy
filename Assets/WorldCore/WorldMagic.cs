using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace TileWorld.Core
{
    public sealed class LeyLine
    {
        public bool Geological { get; internal set; }
        public int[] Points { get; internal set; }
    }

    public sealed class MagicSource
    {
        public bool Geological { get; internal set; }
        public int Index { get; internal set; }
    }

    // Untyped magic is sampled independently of erosion, climate and deposits.
    public sealed class WorldMagic
    {
        public readonly byte[] Concentration;
        public readonly List<LeyLine> Lines = new List<LeyLine>();
        public readonly List<MagicSource> Sources = new List<MagicSource>();

        internal WorldMagic(WorldRaster map, WorldField world, CancellationToken token)
        {
            var p = world.Settings;
            int w = map.Width, h = map.Height;
            Concentration = new byte[w * h];
            if (p.MagicStrength == 0) return;
            double dx = (double)p.WidthKm / (w - 1), dy = (double)p.HeightKm / (h - 1);
            double area = (double)p.WidthKm * p.HeightKm;
            double span = Math.Min(Math.Min(p.WidthKm, p.HeightKm), Math.Sqrt(area / 1.5));
            double density = Math.Min(4, Math.Sqrt(area / 8640000) * 2400 / span);
            double scale = Math.Min(span, Math.Sqrt(span * 2400));
            int lineCount = (int)Math.Round(8 * density * p.LeyLineDensity / 100);
            int sourceCount = (int)Math.Round(12 * density * p.MagicSourceDensity / 100);
            int Index(double x, double y) => MathUtility.MapIndex((int)Math.Round(x / dx), (int)Math.Round(y / dy), h);
            bool Inside(double x, double y) => x >= 0 && y >= 0 && x <= p.WidthKm && y <= p.HeightKm;

            // Keep only contiguous, in-bounds pieces of the warped plate edges.
            // Closing edges favour lines, opening edges favour springs.
            var edges = new List<(double priority, int[] path)>();
            var vents = new List<int>();
            foreach (var edge in world.Tectonics.ActiveEdges())
            {
                token.ThrowIfCancellationRequested();
                int steps = (int)Math.Ceiling(edge.length / (scale / 240));
                var path = new List<int>();
                void Finish()
                {
                    if (path.Count >= 3)
                        edges.Add((path.Count * (edge.speed > 0 ? 1.0 : 0.32) * (0.3 + Math.Abs(edge.speed)), path.ToArray()));
                    path.Clear();
                }
                for (int j = 0; j <= steps; j++)
                {
                    double t = edge.length * j / steps;
                    double u = edge.x - edge.ny * t, v = edge.y + edge.nx * t;
                    double x = u, y = v;
                    for (int k = 0; k < 5; k++)
                    {
                        var warped = world.Tectonics.Warp(x, y);
                        x += 0.72 * (u - warped.x);
                        y += 0.72 * (v - warped.y);
                    }
                    if (!Inside(x, y)) { Finish(); continue; }
                    int index = Index(x, y);
                    if (path.Count != 0 && path[path.Count - 1] == index) continue;
                    path.Add(index);
                    if (edge.speed < 0) vents.Add(index);
                }
                Finish();
            }
            foreach (var edge in edges.OrderByDescending(e => e.priority).Take(lineCount))
                Lines.Add(new LeyLine { Geological = true, Points = edge.path });

            // A separate stream keeps free paths stable across changes in geology.
            var paths = new Random(p.Seed ^ 0x346a5b71);
            void Trace(double x, double y, double angle, double length, bool branch)
            {
                var path = new List<int>();
                double phase = 2 * Math.PI * paths.NextDouble();
                int seed = paths.Next();
                for (int j = 0; j <= 128 && Inside(x, y); j++)
                {
                    int index = Index(x, y);
                    if (path.Count == 0 || path[path.Count - 1] != index) path.Add(index);
                    double t = j / 128.0;
                    double heading = angle + 0.63 * Math.Sin(phase + 8 * t) + 1.5 * Noise.Octaves(seed, t * 5, phase, 3);
                    x += length / 128 * Math.Cos(heading);
                    y += length / 128 * Math.Sin(heading);
                }
                if (path.Count < 3) return;
                Lines.Add(new LeyLine { Points = path.ToArray() });
                if (branch)
                {
                    int pivot = path[path.Count / 2];
                    Trace(pivot / h * dx, pivot % h * dy, angle + 1.24, length * 0.42, false);
                }
            }
            for (int j = 0; j < lineCount; j++)
            {
                double angle = paths.NextDouble() * 2 * Math.PI;
                double length = scale * (0.42 + 0.34 * paths.NextDouble());
                double x = p.WidthKm * (0.12 + 0.76 * paths.NextDouble()) - 0.26 * length * Math.Cos(angle);
                double y = p.HeightKm * (0.12 + 0.76 * paths.NextDouble()) - 0.26 * length * Math.Sin(angle);
                Trace(Math.Min(p.WidthKm, Math.Max(0, x)), Math.Min(p.HeightKm, Math.Max(0, y)), angle, length, j % 3 == 0);
            }

            // Separate candidate streams. Spread and strength never reroll sites.
            var springs = new Random(p.Seed ^ 0x192d3a47);
            var rifts = new Random(p.Seed ^ 0x56e74ab1);
            var occupied = new HashSet<int>();
            for (int j = 0; j < sourceCount; j++)
            {
                Place(false);
                if (vents.Count > 0) Place(true);
            }
            void Place(bool geological)
            {
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    int index = geological ? vents[rifts.Next(vents.Count)] : springs.Next(w * h);
                    if (occupied.Contains(index)) continue;
                    bool close = false;
                    foreach (var other in Sources)
                    {
                        if (!geological && other.Geological) continue;
                        double x = (index / h - other.Index / h) * dx;
                        double y = (index % h - other.Index % h) * dy;
                        if (x * x + y * y < 0.0025 * scale * scale) { close = true; break; }
                    }
                    if (close) continue;
                    occupied.Add(index);
                    Sources.Add(new MagicSource { Index = index, Geological = geological });
                    break;
                }
            }

            var power = new float[w * h];
            for (int x = 0; x < w; x++)
            {
                token.ThrowIfCancellationRequested();
                for (int y = 0; y < h; y++)
                {
                    int i = MathUtility.MapIndex(x, y, h);
                    double regional = Noise.Octaves(p.Seed ^ 0x5a63e2, x * dx * 4 / scale, y * dy * 4 / scale, 5);
                    power[i] = (float)(37 + 57 * regional + Math.Min(7, Math.Abs(map.TectonicM[i]) / 420));
                }
            }

            // Max within each path, add across paths: a junction is stronger, a
            // densely sampled curve is not. Distances are in physical km.
            var peak = new float[w * h];
            var touched = new List<int>();
            void Stamp(int x, int y, double radius)
            {
                int rx = (int)(radius / dx), ry = (int)(radius / dy);
                for (int a = Math.Max(0, x - rx); a <= Math.Min(w - 1, x + rx); a++)
                for (int b = Math.Max(0, y - ry); b <= Math.Min(h - 1, y + ry); b++)
                {
                    double u = (a - x) * dx, v = (b - y) * dy;
                    double f = radius == 0 ? 1 : 1 - (u * u + v * v) / (radius * radius);
                    if (f <= 0) continue;
                    int i = MathUtility.MapIndex(a, b, h);
                    if (peak[i] == 0) touched.Add(i);
                    peak[i] = Math.Max(peak[i], (float)(f * f));
                }
            }
            void Add(float amount)
            {
                foreach (int i in touched)
                {
                    power[i] += amount * peak[i];
                    peak[i] = 0;
                }
                touched.Clear();
            }
            double spread = scale * p.MagicSpread / 100;
            foreach (var line in Lines)
            {
                token.ThrowIfCancellationRequested();
                int last = line.Points[0];
                double radius = spread * 0.048;
                Stamp(last / h, last % h, radius);
                foreach (int next in line.Points)
                {
                    int ax = next / h - last / h, ay = next % h - last % h;
                    int steps = Math.Max(Math.Abs(ax), Math.Abs(ay));
                    if (radius > 0)
                        steps = Math.Min(steps, (int)Math.Ceiling(6 * (Math.Abs(ax) * dx + Math.Abs(ay) * dy) / radius));
                    for (int k = 1; k <= steps; k++)
                        Stamp(last / h + (int)Math.Round((double)ax * k / steps),
                            last % h + (int)Math.Round((double)ay * k / steps), radius);
                    last = next;
                }
                Add(31);
            }
            foreach (var source in Sources)
            {
                token.ThrowIfCancellationRequested();
                Stamp(source.Index / h, source.Index % h, spread * 0.072);
                Add(53);
            }
            for (int i = 0; i < power.Length; i++)
                Concentration[i] = (byte)Math.Min(100, Math.Max(0, Math.Round(power[i] * p.MagicStrength / 100)));
        }
    }
}
