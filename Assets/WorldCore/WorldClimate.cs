using System;
using System.Threading;

namespace TileWorld.Core
{
    // Static annual estimates on a finite plane. Water vapour transported
    // through the atmosphere is separate from precipitation and streamflow.
    public sealed class WorldClimate
    {
        public readonly float[] TemperatureC, RainfallMm, RelativeHumidity;
        // Regional air drives basin-scale evaporation. RelativeHumidity also
        // includes near-surface marine air for vegetation and the climate map.
        public readonly float[] RegionalHumidity;
        private readonly int width, height;
        private readonly double dx, dy;

        public WorldClimate(WorldSettings p, WorldHydrology water, CancellationToken cancellation = default)
        {
            p.Validate();
            if (water == null) throw new ArgumentNullException(nameof(water));
            width = water.Width;
            height = water.Height;
            dx = (double)p.WidthKm / (width - 1);
            dy = (double)p.HeightKm / (height - 1);
            int count = water.BedM.Length;
            TemperatureC = new float[count];
            RainfallMm = new float[count];
            RelativeHumidity = new float[count];
            var surface = new float[count];
            var maritime = new float[count];
            var scratch = new float[count];
            for (int i = 0; i < count; i++)
            {
                surface[i] = Math.Max(0, water.BedM[i] + water.LakeDepthM[i]);
                maritime[i] = water.CatchmentKm2[i] == 0 ? 1 : water.LakeDepthM[i] > 0 ? 0.65f : 0;
            }
            // Marine influence extends inland. Retain the local summit or
            // lake elevation when computing surface air temperature.
            Smooth(maritime, scratch, 115, cancellation);
            Smooth(maritime, scratch, 95, cancellation);
            var capacity = new float[count];
            for (int x = 0; x < width; x++)
            {
                cancellation.ThrowIfCancellationRequested();
                for (int y = 0; y < height; y++)
                {
                    int i = MathUtility.MapIndex(x, y, height);
                    double latitude = 2.0 * y / (height - 1) - 1;
                    double cooling = p.EdgeCoolingC * latitude * latitude;
                    double regional = Noise.Octaves(p.Seed ^ 8933, x * dx / 720, y * dy / 720, 3);
                    double seaC = p.EquatorC - cooling + (cooling - 11) * 0.20 * maritime[i]
                        + (4.5 - 2.5 * maritime[i]) * regional;
                    TemperatureC[i] = (float)(seaC - 0.0065 * surface[i]);
                    capacity[i] = (float)seaC;
                }
            }
            if (p.MoistureSupply == 0)
            {
                RegionalHumidity = RelativeHumidity;
                return;
            }

            // Smoothed relief approximates the terrain encountered by a
            // moving air mass. Short, steep raster steps should not empty it.
            Smooth(surface, scratch, 18, cancellation);
            Smooth(surface, scratch, 12, cancellation);
            for (int i = 0; i < count; i++)
            {
                double airC = capacity[i] - 0.004 * surface[i];
                capacity[i] = (float)Math.Exp(0.042 * (Math.Max(-50, Math.Min(40, airC)) - 20));
            }

            // WindFrom is the source bearing. Sum seasonal contributions
            // to both rainfall and humidity. The last argument tracks the
            // annual rain budget on the same terrain and lake surface.
            var budget = maritime;
            Array.Clear(budget, 0, count);
            double bearing = p.WindFrom * 45;
            // Split the remaining year 2:1:1 between reverse and crosswinds.
            // Keep the default 34/13/13 fan, narrowing it above 60% so that
            // 100% transports air from exactly one bearing.
            double prevailing = p.PrevailingWindPercent / 100.0;
            double reverse = (100 - p.PrevailingWindPercent) / 200.0;
            double flank = 0.13 * Math.Min(prevailing / 0.60, reverse / 0.20);
            Transport(bearing, prevailing - 2 * flank, 0.46);
            Transport(bearing - 32, flank, 0.20);
            Transport(bearing + 32, flank, 0.20);
            Transport(bearing + 180, reverse * 0.6, 0);
            Transport(bearing + 180 - 32, reverse * 0.2, 0);
            Transport(bearing + 180 + 32, reverse * 0.2, 0);
            Transport(bearing - 90, reverse / 2, 0);
            Transport(bearing + 90, reverse / 2, 0);
            // Only the reference budget uses the two oblique directions.
            Transport(bearing - 115, 0, 0.07);
            Transport(bearing + 115, 0, 0.07);
            Smooth(RainfallMm, scratch, 9, cancellation);
            Smooth(budget, scratch, 9, cancellation);
            // Smoothing at finite edges can change the integral. Normalize
            // after smoothing, before runoff, without flattening rain shadows.
            double total = AreaSum(RainfallMm);
            double scale = total > 0 ? AreaSum(budget) / total : 1;
            Smooth(RelativeHumidity, scratch, 8, cancellation);
            // Reuse the transport buffers. Only open sea contributes to local
            // mixing, regardless of the prevailing wind or displayed lakes.
            RegionalHumidity = capacity;
            for (int i = 0; i < count; i++)
            {
                RainfallMm[i] = (float)(RainfallMm[i] * scale);
                maritime[i] = water.CatchmentKm2[i] == 0 ? 1 : 0;
            }
            Smooth(maritime, scratch, 32, cancellation);
            Smooth(maritime, scratch, 20, cancellation);
            double supplyFactor = Math.Min(1, p.MoistureSupply * 0.01);
            for (int i = 0; i < count; i++)
            {
                // Cooler air near a summit reaches saturation more readily.
                double difference = 0.0065 * (water.BedM[i] + water.LakeDepthM[i] - surface[i]);
                double local = water.CatchmentKm2[i] == 0 ? 0 : Math.Max(-6, Math.Min(6, difference));
                float regional = (float)Math.Min(100, RelativeHumidity[i] * Math.Exp(0.035 * local));
                RegionalHumidity[i] = RelativeHumidity[i] = regional;
                if (water.CatchmentKm2[i] == 0 || maritime[i] <= 0) continue;
                // Low coasts mix most strongly. Fade inland, above the marine
                // layer and near saturation, without adding precipitation.
                double altitude = Math.Max(0, water.BedM[i] + water.LakeDepthM[i]);
                double mixing = 0.85 * maritime[i] * supplyFactor * Math.Exp(-altitude / 400);
                RelativeHumidity[i] = (float)(regional + (100 - regional) * mixing);
            }

            // The samples include both endpoints. Edges cover half a cell,
            // corners a quarter. The common dx * dy cancels in the ratio.
            double AreaSum(float[] field)
            {
                double sum = 0;
                for (int x = 0; x < width; x++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    int start = MathUtility.MapIndex(x, 0, height);
                    double column = 0.5 * (field[start] + field[start + height - 1]);
                    for (int y = 1; y < height - 1; y++) column += field[start + y];
                    sum += x == 0 || x == width - 1 ? 0.5 * column : column;
                }
                return sum;
            }

            void Transport(double degrees, double weight, double budgetWeight)
            {
                if (weight == 0 && budgetWeight == 0) return;
                double theta = degrees * Math.PI / 180;
                double vx = -Math.Sin(theta) / dx, vy = -Math.Cos(theta) / dy;
                bool alongX = Math.Abs(vx) >= Math.Abs(vy);
                double major = alongX ? vx : vy, minor = alongX ? vy : vx;
                int sign = major > 0 ? 1 : -1;
                int lines = alongX ? width : height, length = alongX ? height : width;
                double km = 1 / Math.Abs(major);
                double drift = Math.Abs(minor / major);
                int side = minor > 0 ? -1 : 1;
                double supply = p.MoistureSupply * 0.01, orography = p.RainShadow * 0.01;
                double oceanGain = 1 - Math.Exp(-km / 85), lakeGain = 1 - Math.Exp(-km / 190);
                double background = 1 - Math.Exp(-km / 850);
                int Index(int line, int j) => alongX ? MathUtility.MapIndex(line, j, height)
                    : MathUtility.MapIndex(j, line, height);

                // Each pass only reads the preceding upwind line. Interpolate
                // across that line in world space, with no edge wrap.
                for (int k = 0; k < lines; k++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    int line = sign > 0 ? k : lines - 1 - k;
                    for (int j = 0; j < length; j++)
                    {
                        int i = Index(line, j);
                        double cap = capacity[i];
                        double incoming = 0.83 * cap * supply, rise = 0;
                        if (k > 0)
                        {
                            int a = Index(line - sign, j);
                            int b = Index(line - sign, Math.Max(0, Math.Min(length - 1, j + side)));
                            incoming = scratch[a] + drift * (scratch[b] - scratch[a]);
                            rise = (surface[i] - surface[a] - drift * (surface[b] - surface[a])) / km;
                        }
                        bool sea = water.CatchmentKm2[i] == 0, lake = water.LakeDepthM[i] > 0;
                        double gain = sea ? oceanGain : lake ? lakeGain : background;
                        double target = (sea ? 0.95 : lake ? 0.82 : 0.24) * cap * supply;
                        double vapour = incoming + gain * Math.Max(0, target - incoming);
                        // Background release plus ascent-driven condensation.
                        // Downwind descent suppresses rainfall even before the
                        // parcel has picked up more water over the next sea.
                        double slope = Math.Max(-1, Math.Min(1, rise / 14)) * orography;
                        double rate = 0.0016 / (1 + 3 * Math.Max(0, -slope))
                            + 0.0055 * Math.Max(0, slope);
                        double loss = vapour * (1 - Math.Exp(-rate * km));
                        double excess = Math.Max(0, vapour - loss - cap * supply);
                        loss += excess * (1 - Math.Exp(-km / 40));
                        scratch[i] = (float)(vapour - loss);
                        double rain = 760000 * loss / km;
                        if (weight > 0)
                        {
                            RainfallMm[i] += (float)(weight * rain);
                            RelativeHumidity[i] += (float)(weight * 100 * Math.Min(1, vapour / cap));
                        }
                        if (budgetWeight > 0) budget[i] += (float)(budgetWeight * rain);
                    }
                }
            }
        }

        internal double EvaporationDemand(WorldSettings p, int i, float humidity)
        {
            return 900 * (p.EvaporationStrength / 100.0)
                * Math.Exp(0.05 * (TemperatureC[i] - 15))
                * (1.4 - 0.008 * humidity);
        }

        // Separable moving average, truncated at the border. Radius is in km.
        private void Smooth(float[] field, float[] scratch, double radiusKm, CancellationToken token)
        {
            Pass(field, scratch, width, height, 1, height, (int)Math.Round(radiusKm / dy));
            Pass(scratch, field, height, width, height, 1, (int)Math.Round(radiusKm / dx));

            void Pass(float[] source, float[] target, int lines, int length, int stride, int startStep, int radius)
            {
                for (int line = 0; line < lines; line++)
                {
                    token.ThrowIfCancellationRequested();
                    int start = line * startStep;
                    double sum = 0;
                    int lo = 0, hi = 0;
                    for (int j = 0; j < length; j++)
                    {
                        while (hi < length && hi <= j + radius) sum += source[start + hi++ * stride];
                        while (lo < j - radius) sum -= source[start + lo++ * stride];
                        target[start + j * stride] = (float)(sum / (hi - lo));
                    }
                }
            }
        }
    }
}
