using System;

namespace TileWorld.Core
{
    public static class MathUtility
    {
        public static int MapIndex(int x, int y, int height) => x * height + y;
    }

    public struct WorldSettings
    {
        public int Seed { get; set; }
        public int WidthKm { get; set; }
        public int HeightKm { get; set; }
        public int ContinentKm { get; set; }
        public int SeaRiseM { get; set; }
        public int MountainM { get; set; }
        public int VolcanoDensity { get; set; }
        public int VolcanoScale { get; set; }
        public int ResourceDensity { get; set; }
        public int ResourceConcentration { get; set; }
        public int ResourceScale { get; set; }
        public int RareResourceRate { get; set; }
        public int ResourceMask { get; set; }
        public int MagicStrength { get; set; }
        public int LeyLineDensity { get; set; }
        public int MagicSourceDensity { get; set; }
        public int MagicSpread { get; set; }
        public int OceanBandKm { get; set; }
        public int EquatorC { get; set; }
        public int EdgeCoolingC { get; set; }
        public int WindFrom { get; set; } // Clockwise from north in 45-degree steps.
        public int PrevailingWindPercent { get; set; }
        public int MoistureSupply { get; set; }
        public int EvaporationStrength { get; set; }
        public int SoilRetention { get; set; }
        public int RiparianSupply { get; set; }
        public int ForestTendency { get; set; }
        public int VegetationScaleKm { get; set; }
        public int RainShadow { get; set; }
        public int CatchmentKm2 { get; set; }
        public int ErosionStrength { get; set; }
        public int SedimentSupply { get; set; }
        public int MinLakeKm2 { get; set; }
        public int HeadwaterKm { get; set; }
        public int RiverWidth { get; set; }
        public int PlateCount { get; set; }
        public int PlateVariation { get; set; }
        public int PlateActivity { get; set; }
        public int TerrainMode { get; set; } // 0 noise, 1 crust, 2 simple motion, 3 circular cores, 4 fixed profiles, 5 natural belts, 6 detailed shores
        public int CoastDetail { get; set; }
        public int PeninsulaReach { get; set; }
        public int IslandDensity { get; set; }
        public int BeltWidth { get; set; }
        public int BeltContinuity { get; set; }
        public int ReliefAge { get; set; }
        public int OrogenyM { get; set; }
        public int TrenchM { get; set; }
        public int CoreCount { get; set; }
        public int Clustering { get; set; }
        public int Elongation { get; set; }
        public int TargetLandPercent { get; set; }

        public static WorldSettings Default => new WorldSettings
        {
            Seed = 2124, WidthKm = 3600, HeightKm = 2400, ContinentKm = 900,
            MountainM = 4800, OceanBandKm = 65, EquatorC = 28, CatchmentKm2 = 1200,
            VolcanoDensity = 100, VolcanoScale = 100,
            ResourceDensity = 100, ResourceConcentration = 40, ResourceScale = 100, RareResourceRate = 100, ResourceMask = 1023,
            MagicStrength = 100, LeyLineDensity = 100, MagicSourceDensity = 100, MagicSpread = 100,
            EdgeCoolingC = 40, WindFrom = 6, PrevailingWindPercent = 60,
            MoistureSupply = 100, RainShadow = 100, EvaporationStrength = 100,
            SoilRetention = 100, RiparianSupply = 100, ForestTendency = 100, VegetationScaleKm = 180,
            ErosionStrength = 55, SedimentSupply = 60, MinLakeKm2 = 180, HeadwaterKm = 44, RiverWidth = 100,
            PlateCount = 12, PlateVariation = 55, PlateActivity = 100,
            TerrainMode = 6, CoreCount = 5, Clustering = 30, Elongation = 65, TargetLandPercent = 35,
            CoastDetail = 55, PeninsulaReach = 60, IslandDensity = 50,
            BeltWidth = 100, BeltContinuity = 50, ReliefAge = 35,
            OrogenyM = 4600, TrenchM = 4600
        };

        internal void Validate()
        {
            Check(WidthKm, 600, 12000, nameof(WidthKm));
            Check(HeightKm, 600, 12000, nameof(HeightKm));
            Check(ContinentKm, 150, 6000, nameof(ContinentKm));
            Check(SeaRiseM, -800, 800, nameof(SeaRiseM));
            Check(MountainM, 0, 8000, nameof(MountainM));
            Check(VolcanoDensity, 0, 200, nameof(VolcanoDensity));
            Check(VolcanoScale, 0, 200, nameof(VolcanoScale));
            Check(ResourceDensity, 0, 200, nameof(ResourceDensity));
            Check(ResourceConcentration, 0, 100, nameof(ResourceConcentration));
            Check(ResourceScale, 50, 150, nameof(ResourceScale));
            Check(RareResourceRate, 0, 200, nameof(RareResourceRate));
            Check(ResourceMask, 0, 1023, nameof(ResourceMask));
            Check(MagicStrength, 0, 200, nameof(MagicStrength));
            Check(LeyLineDensity, 0, 200, nameof(LeyLineDensity));
            Check(MagicSourceDensity, 0, 200, nameof(MagicSourceDensity));
            Check(MagicSpread, 0, 200, nameof(MagicSpread));
            Check(OceanBandKm, 1, Math.Min(WidthKm, HeightKm) / 4, nameof(OceanBandKm));
            Check(EquatorC, -10, 45, nameof(EquatorC));
            Check(EdgeCoolingC, 0, 60, nameof(EdgeCoolingC));
            Check(WindFrom, 0, 7, nameof(WindFrom));
            Check(PrevailingWindPercent, 40, 100, nameof(PrevailingWindPercent));
            Check(MoistureSupply, 0, 200, nameof(MoistureSupply));
            Check(EvaporationStrength, 0, 200, nameof(EvaporationStrength));
            Check(SoilRetention, 0, 200, nameof(SoilRetention));
            Check(RiparianSupply, 0, 200, nameof(RiparianSupply));
            Check(ForestTendency, 0, 200, nameof(ForestTendency));
            Check(VegetationScaleKm, 20, 600, nameof(VegetationScaleKm));
            Check(RainShadow, 0, 200, nameof(RainShadow));
            Check(CatchmentKm2, 1, 100000, nameof(CatchmentKm2));
            Check(ErosionStrength, 0, 100, nameof(ErosionStrength));
            Check(SedimentSupply, 0, 100, nameof(SedimentSupply));
            Check(MinLakeKm2, 0, 100000, nameof(MinLakeKm2));
            Check(HeadwaterKm, 0, 1000, nameof(HeadwaterKm));
            Check(RiverWidth, 0, 250, nameof(RiverWidth));
            Check(PlateCount, 2, 32, nameof(PlateCount));
            Check(PlateVariation, 0, 100, nameof(PlateVariation));
            Check(PlateActivity, 0, 200, nameof(PlateActivity));
            Check(TerrainMode, 0, 6, nameof(TerrainMode));
            Check(CoastDetail, 0, 100, nameof(CoastDetail));
            Check(PeninsulaReach, 0, 100, nameof(PeninsulaReach));
            Check(IslandDensity, 0, 100, nameof(IslandDensity));
            Check(BeltWidth, TerrainMode >= 5 ? 50 : 0, 150, nameof(BeltWidth));
            Check(BeltContinuity, 0, 100, nameof(BeltContinuity));
            Check(ReliefAge, 0, 100, nameof(ReliefAge));
            Check(OrogenyM, 0, 7000, nameof(OrogenyM));
            Check(TrenchM, 0, 7000, nameof(TrenchM));
            if (TerrainMode != 0) Check(CoreCount, 1, 16, nameof(CoreCount));
            Check(Clustering, 0, 100, nameof(Clustering));
            Check(Elongation, 0, 100, nameof(Elongation));
            Check(TargetLandPercent, TerrainMode >= 4 ? 1 : 0, 75, nameof(TargetLandPercent));
        }

        private static void Check(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentOutOfRangeException(name);
        }
    }

    public readonly struct ClimateSample
    {
        public readonly float ElevationM;
        public readonly float TemperatureC;
        public readonly float TectonicM;
        public readonly TectonicFeature Feature;

        public ClimateSample(float elevationM, float temperatureC)
            : this(elevationM, temperatureC, 0, TectonicFeature.None) { }

        internal ClimateSample(float elevationM, float temperatureC, float tectonicM, TectonicFeature feature)
        {
            ElevationM = elevationM;
            TemperatureC = temperatureC;
            TectonicM = tectonicM;
            Feature = feature;
        }
    }

    // All distances are in km. The origin is the southwest corner. No wrapping.
    public sealed class WorldField
    {
        public WorldSettings Settings { get; }
        public PlateField Tectonics { get; }
        private readonly (double x, double y, double radius)[] cores;
        private readonly ContinentShape shape;
        private readonly Coastline shoreline;
        private readonly double shoreThreshold;
        private readonly TectonicRelief tectonicRelief;
        internal readonly VolcanicField Volcanoes;
        private readonly double threshold;
        public double BaselineLandPercent { get; }

        public WorldField(WorldSettings settings)
        {
            settings.Validate();
            Settings = settings;
            Tectonics = new PlateField(settings);
            // Zero keeps existing requests without the new parameters reproducible.
            if (settings.TerrainMode != 0 && settings.TerrainMode != 3 && settings.TargetLandPercent > 0)
            {
                shape = new ContinentShape(settings);
                double available = (1 - 2.0 * settings.OceanBandKm / settings.WidthKm)
                    * (1 - 2.0 * settings.OceanBandKm / settings.HeightKm);
                BaselineLandPercent = Math.Min(settings.TargetLandPercent, 90 * available);
                threshold = Calibrate();
                if (settings.TerrainMode == 6 && (settings.CoastDetail + settings.PeninsulaReach + settings.IslandDensity > 0))
                {
                    shoreline = new Coastline(settings, shape.Unit, (x, y) => Region(x, y).score - threshold);
                    shoreThreshold = Calibrate(shoreline);
                }
                if (settings.TerrainMode >= 4 && settings.PlateActivity > 0)
                    tectonicRelief = new TectonicRelief(settings, Tectonics, (x, y) =>
                    {
                        var region = Region(x, y);
                        return CrustAt(region.score - threshold, region.inland);
                    });
            }
            else cores = CreateCores(settings);
            if (tectonicRelief != null && settings.TerrainMode >= 5 &&
                settings.VolcanoDensity > 0 && settings.VolcanoScale > 0)
                Volcanoes = new VolcanicField(this);
        }

        // Fixed stratified sample, independent of the preview resolution. Calibrate
        // before sea-level changes and plate displacement to preserve their effects.
        private double Calibrate(Coastline detail = null)
        {
            var p = Settings;
            double ratio = Math.Sqrt((double)p.WidthKm / p.HeightKm);
            int nx = Math.Max(96, (int)Math.Round(176 * ratio));
            int ny = Math.Max(96, (int)Math.Round(176 / ratio));
            var scores = new double[nx * ny];
            for (int x = 0; x < nx; x++)
            for (int y = 0; y < ny; y++)
            {
                // Stagger rows and columns so narrow strips near the ocean band
                // are not counted or missed across their entire length at once.
                double px = (x + (0.5 + y * 0.754878) % 1) * p.WidthKm / nx;
                double py = (y + (0.5 + x * 0.569840) % 1) * p.HeightKm / ny;
                double score = Region(px, py).score;
                scores[MathUtility.MapIndex(x, y, ny)] = detail == null
                    ? score : detail.Margin(px, py, score - threshold);
            }
            Array.Sort(scores);
            int k = (int)Math.Round(scores.Length * (1 - BaselineLandPercent / 100));
            return (scores[k - 1] + scores[k]) * 0.5;
        }

        private static (double, double, double)[] CreateCores(WorldSettings p)
        {
            if (p.TerrainMode == 0) return Array.Empty<(double, double, double)>();
            var result = new (double, double, double)[2 * p.CoreCount];
            uint state = unchecked((uint)p.Seed ^ 0xFC56A123u);
            double Next()
            {
                state = unchecked(1664525u * state + 1013904223u);
                return state / 4294967296.0;
            }
            double sx = Next(), sy = Next();
            double spread = (1 - 0.006 * p.Clustering) * (1 - 1.0 / (p.CoreCount + 1));
            double size = Math.Sqrt((double)p.WidthKm * p.HeightKm / p.CoreCount);
            for (int i = 0; i < p.CoreCount; i++)
            {
                double x = (0.5 + spread * ((sx + i * 0.754878) % 1 - 0.5)) * p.WidthKm;
                double y = (0.5 + spread * ((sy + i * 0.569840) % 1 - 0.5)) * p.HeightKm;
                double radius = size * (0.38 + 0.12 * Next());
                double a = Next() * Math.PI * 2;
                result[2*i] = (x, y, radius);
                result[2*i+1] = (x + Math.Cos(a) * radius * 1.26, y + Math.Sin(a) * radius * 1.26, radius * 0.46);
            }
            return result;
        }

        private (double u, double v, double land, double coast, double inland, double score) Region(double xKm, double yKm)
        {
            var p = Settings;
            double edgeX = Math.Min(xKm, p.WidthKm - xKm) - p.OceanBandKm;
            double edgeY = Math.Min(yKm, p.HeightKm - yKm) - p.OceanBandKm;
            double span = Math.Min(p.WidthKm, p.HeightKm);
            double x = xKm / p.ContinentKm, y = yKm / p.ContinentKm;
            // Distort the sampling domain, keeping regional structure at a fixed world scale.
            double u = x + 0.26 * Noise.Octaves(p.Seed, x * 1.7, y * 1.7, 4);
            double v = y + 0.26 * Noise.Octaves(p.Seed + 1, x * 1.7, y * 1.7, 4);
            double land = Noise.Octaves(p.Seed + 2, u, v, 8);
            // Independent edge transitions avoid a hard diagonal seam at the corners.
            double coast = Noise.Octaves(p.Seed + 3, 2 * u, 2 * v, 5);
            double transition = span * Math.Max(0.07, 0.20 + 0.23 * coast);
            if (shape != null)
            {
                double edge = Math.Min(edgeX, edgeY);
                double score = shape.Score(xKm, yKm, u - x, v - y, land, coast, edge, transition);
                return (u, v, land, coast, Smooth(edge / (span * 0.01)), score);
            }
            double inland = Smooth(edgeX / transition) * Smooth(edgeY / transition);
            return (u, v, land, coast, inland, 0);
        }

        public ClimateSample Sample(double xKm, double yKm) => Sample(xKm, yKm, out _, out _);

        internal ClimateSample Sample(double xKm, double yKm, out int plate, out double crust)
        {
            var p = Settings;
            if (!(xKm >= 0 && xKm <= p.WidthKm && yKm >= 0 && yKm <= p.HeightKm))
                throw new ArgumentOutOfRangeException("Coordinates outside the world.");
            double x = xKm / p.ContinentKm, y = yKm / p.ContinentKm;
            var (u, v, land, coast, inland, score) = Region(xKm, yKm);
            double baseHeight = 3200 * land + 160 - p.SeaRiseM;
            var warped = Tectonics.Warp(xKm, yKm);
            plate = Tectonics.EvaluateWarped(warped, p.TerrainMode == 2 || p.TerrainMode == 3, out double compression);
            crust = 0;
            if (shape != null)
            {
                double margin = score - threshold;
                crust = CrustAt(margin, inland);
                // Preserve the underlying continental crust and plate geometry.
                if (shoreline != null)
                {
                    margin = shoreline.Margin(xKm, yKm, margin);
                    margin -= shoreThreshold * Smooth((0.16 - Math.Abs(margin)) / 0.08);
                }
                // Keep the calibrated coastline at zero and vary the relief inland.
                double relief = Math.Max(180, 970 + 1120 * land + 480 * coast);
                baseHeight = margin > 0
                    ? relief * (1 - Math.Exp(-margin * 4))
                    : -220 * Smooth(-margin / 0.085) - 3750 * Smooth((-margin - 0.05) / 0.32);
                baseHeight += 2000 * compression - p.SeaRiseM;
            }
            else if (p.TerrainMode != 0)
            {
                double span = Math.Min(p.WidthKm, p.HeightKm);
                double warp = Math.Min(p.ContinentKm, span * 0.55);
                double px = xKm + (u - x) * warp, py = yKm + (v - y) * warp;
                double nearest = double.PositiveInfinity;
                foreach (var core in cores)
                {
                    double dx = px - core.x, dy = py - core.y;
                    nearest = Math.Min(nearest, (dx * dx + dy * dy) / (core.radius * core.radius));
                }
                double margin = 1 - Math.Sqrt(nearest) + 0.62 * land + 0.23 * coast;
                crust = Smooth((margin + 0.46) / 0.88);
                // Broad shelf and a steeper slope into the abyss. Motion changes
                // the relief independently of the underlying crust distribution.
                baseHeight = -220 - 3750 * Smooth(-margin / 0.68)
                    + 1150 * Smooth((margin + 0.07) / 0.83)
                    + 1400 * land + 420 * coast + 2000 * compression - p.SeaRiseM;
                crust *= inland;
            }
            double blend = 1 - Math.Pow(1 - inland, 2);
            double baseline = -4500 + (baseHeight + 4500) * blend;
            var feature = TectonicFeature.None;
            double elevation = baseline;
            if (tectonicRelief != null && inland > 0)
            {
                // Let island arcs and trenches fade before the fixed ocean,
                // independently of the unmodified continental area calibration.
                double span = Math.Min(p.WidthKm, p.HeightKm);
                double taper = span * (0.088 + 0.04 * coast);
                double eastWest = Math.Min(xKm, p.WidthKm - xKm) - p.OceanBandKm;
                double northSouth = Math.Min(yKm, p.HeightKm - yKm) - p.OceanBandKm;
                // New islands may sit on oceanic crust. Fade the trench to
                // zero across their shelves instead of cutting through land.
                double submerged = shoreline == null ? 1 : Smooth(-baseline / 220);
                elevation += Smooth(eastWest / taper) * Smooth(northSouth / taper)
                    * tectonicRelief.Sample(warped.x, warped.y, crust, submerged, out feature);
            }
            if (elevation > 0 || baseline > 0)
            {
                double region = Noise.Octaves(p.Seed + 4, u * 1.8, v * 1.8, 4);
                double mask = Smooth((region + 0.12) / 0.55);
                double ridge = Noise.Octaves(p.Seed + 5, u * 4, v * 4, 6, true);
                double detail = Noise.Octaves(p.Seed + 6, x * 17, y * 17, 4);
                double texture = p.MountainM * mask * ridge * ridge * ridge + 190 * detail;
                elevation += Smooth(elevation / 420) * texture;
                baseline += Smooth(baseline / 420) * texture;
            }
            // The tectonic layer reports plate displacement alone. Volcanic
            // relief is already present when climate and drainage are solved.
            float delta = (float)elevation - (float)baseline;
            if (Volcanoes != null) elevation += Volcanoes.Rise(xKm, yKm);
            double latitude = Math.Abs(2 * yKm / p.HeightKm - 1);
            double temperature = p.EquatorC - 40 * latitude * latitude - 0.0065 * Math.Max(0, elevation);
            return new ClimateSample((float)elevation, (float)temperature, delta,
                delta == 0 ? TectonicFeature.None : feature);
        }

        private static double CrustAt(double margin, double inland) => Smooth((margin + 0.19) / 0.37) * inland;
        private static double Smooth(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
    }
}
