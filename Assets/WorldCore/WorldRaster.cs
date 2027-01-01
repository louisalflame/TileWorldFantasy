using System;
using System.Threading;

namespace TileWorld.Core
{
    // One sampled view of a continuous world. Rivers depend on sampling density.
    public sealed class WorldRaster
    {
        public readonly int Width, Height;
        public readonly float[] ElevationM, TemperatureC, Rivers;
        public readonly byte[] PlateIds;
        public readonly byte[] Crust;
        public readonly float[] TectonicM;
        public readonly byte[] Features;
        public readonly WorldHydrology Hydrology;
        public readonly WorldClimate Climate;
        public readonly WorldEcology Ecology;
        public readonly WorldSeafloor Seafloor;
        public readonly WorldAquatic Aquatic;
        public readonly WorldVolcanism Volcanism;
        public readonly WorldLandmasses Landmasses;
        public readonly WorldTerrainZones TerrainZones;
        public readonly WorldResources Resources;
        public readonly WorldMagic Magic;

        public WorldRaster(WorldField world, int width, int height, CancellationToken cancellation = default,
            bool hydrology = false, bool climate = false, bool waterBalance = false, bool ecology = false,
            bool watersheds = false, bool sediment = false, bool seafloor = false,
            bool aquatic = false, bool landmasses = false, bool terrainZones = false, bool resources = false,
            bool magic = false)
        {
            if (width < 2 || height < 2 || (long)width * height > 4096 * 4096)
                throw new ArgumentOutOfRangeException(nameof(width));
            Width = width;
            Height = height;
            var p = world.Settings;
            watersheds |= aquatic;
            terrainZones |= resources;
            seafloor |= resources;
            sediment |= resources;
            landmasses |= terrainZones;
            ecology |= landmasses;
            waterBalance |= ecology || watersheds || sediment || seafloor;
            climate |= waterBalance;
            int count = width * height;
            ElevationM = new float[count];
            if (!climate) TemperatureC = new float[count];
            PlateIds = new byte[count];
            Crust = new byte[count];
            TectonicM = new float[count];
            Features = new byte[count];
            for (int x = 0; x < width; x++)
            {
                cancellation.ThrowIfCancellationRequested();
                for (int y = 0; y < height; y++)
                {
                    double xKm = (double)x * p.WidthKm / (width - 1);
                    double yKm = (double)y * p.HeightKm / (height - 1);
                    var sample = world.Sample(xKm, yKm, out int plate, out double crust);
                    int i = MathUtility.MapIndex(x, y, height);
                    PlateIds[i] = (byte)plate;
                    Crust[i] = (byte)Math.Round(255 * crust);
                    ElevationM[i] = sample.ElevationM;
                    if (!climate) TemperatureC[i] = sample.TemperatureC;
                    TectonicM[i] = sample.TectonicM;
                    Features[i] = (byte)sample.Feature;
                }
            }

            if (magic) Magic = new WorldMagic(this, world, cancellation);
            if (hydrology || climate)
            {
                Hydrology = new WorldHydrology(world, width, height, ElevationM, cancellation, waterBalance, watersheds, sediment);
                Rivers = Hydrology.Rivers;
                if (climate)
                {
                    Climate = Hydrology.Forcing ?? new WorldClimate(p, Hydrology, cancellation);
                    TemperatureC = Climate.TemperatureC;
                    var vegetation = ecology || aquatic ? new WorldEcology(p, Hydrology, cancellation) : null;
                    if (ecology) Ecology = vegetation;
                    if (seafloor) Seafloor = new WorldSeafloor(this, p, cancellation);
                    Volcanism = new WorldVolcanism(this, world, vegetation, cancellation);
                    if (aquatic) Aquatic = new WorldAquatic(this, p, vegetation, cancellation);
                    if (landmasses) Landmasses = new WorldLandmasses(width, height, p.WidthKm, p.HeightKm,
                        Ecology.Biomes, Hydrology.BedM, cancellation);
                    if (terrainZones) TerrainZones = new WorldTerrainZones(width, height, p.WidthKm, p.HeightKm,
                        Hydrology.BedM, Ecology.Biomes, Landmasses, cancellation);
                    if (resources) Resources = new WorldResources(this, p, cancellation);
                    return;
                }
                for (int i = 0; i < count; i++)
                {
                    float surface = Math.Max(0, Hydrology.BedM[i] + Hydrology.LakeDepthM[i]);
                    TemperatureC[i] += 0.0065f * (Math.Max(0, ElevationM[i]) - surface);
                }
                return;
            }

            var normalized = new float[count];
            for (int i = 0; i < count; i++) normalized[i] = Math.Max(0, (ElevationM[i] + 6000f) / 24000f);
            double kmPerSample = Math.Sqrt((double)p.WidthKm * p.HeightKm / ((width - 1) * (height - 1)));
            var routing = new RiverRouting();
            var steps = routing.Run(width, height, normalized, new RiverRouting.Settings
            {
                MIN_CATCHMENT = Math.Max(1f, (float)(p.CatchmentKm2 / (kmPerSample * kmPerSample))),
                MIN_HEADWATER_LENGTH = (float)(44 / kmPerSample),
                FLOW_CONVERGENCE = 0.65f,
                WIDTH_SCALE = 0.6f, MAX_WIDTH = 6, SLOPE_NARROWING = 40
            }, 0.25f);
            while (steps.MoveNext()) cancellation.ThrowIfCancellationRequested();
            Rivers = routing.Surface;
        }
    }
}
