using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using TileWorld.Core;

const string address = "http://127.0.0.1:5274";
var builder = WebApplication.CreateBuilder();
builder.WebHost.UseUrls(address);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 4096);
var app = builder.Build();
app.UseDefaultFiles();
// Revalidate the local UI when reopening it after a core/API update.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache"
});
app.MapGet("/api/defaults", () => WorldSettings.Default);

// This is a single-user local tool. Bound concurrent allocations during repeated requests.
var slot = new SemaphoreSlim(1);
app.MapPost("/api/world", async (WorldSettings settings, bool? plates, bool? crust, bool? relief, bool? water,
    bool? climate, bool? balance, bool? ecology, bool? watersheds, bool? sediment,
    bool? seafloor, bool? aquatic, bool? landmasses, bool? terrainZones, bool? resources, bool? magic, CancellationToken token) =>
{
    if (plates != true && settings.PlateCount == 0)
        settings.PlateCount = WorldSettings.Default.PlateCount;
    await slot.WaitAsync(token);
    try
    {
        WorldField field;
        try { field = new WorldField(settings); }
        catch (ArgumentOutOfRangeException e) { return Results.BadRequest(e.ParamName); }
        // Keep square sample spacing even when the physical aspect ratio changes.
        double scale = 1152.0 / Math.Max(settings.WidthKm, settings.HeightKm);
        var raster = new WorldRaster(field, 1 + (int)Math.Round(settings.WidthKm * scale),
            1 + (int)Math.Round(settings.HeightKm * scale), token, water == true, climate == true, balance == true,
            ecology == true, watersheds == true, sediment == true || magic == true, seafloor == true, aquatic == true, landmasses == true,
            terrainZones == true, resources == true, magic == true);
        return Results.Bytes(Pack(raster, plates == true || resources == true || magic == true ? field : null, crust == true, relief == true), "application/octet-stream");
    }
    finally { slot.Release(); }
});

if (args.Contains("--open"))
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
        catch (Exception) { Console.WriteLine($"Open {address} in your browser."); }
    });
app.Run();

// Binary v1: width, height (Int32), then three column-major float32 fields, all little endian.
// water=true adds three float32 fields. climate=true includes water and two more
// float32 fields (mm/year, % RH). balance=true includes climate, potential
// evaporation, runoff and flow. ecology=true includes balance, soil moisture
// (float32), biome and water bonus (bytes) before optional plate IDs, crust, signed
// displacement in whole metres and feature IDs. Optional watershed arrays
// follow all raster fields. Sediment adds thickness, load and landform flags
// after the optional watershed arrays. Seafloor forms, aquatic and coastal habitats
// follow before UTF-8 metadata. Aquatic habitats imply watershed arrays.
// Landmasses imply ecology and append one Int32 peak index per sample before metadata.
// Terrain zones imply landmasses and append one byte per sample.
// Magic includes sediment and plates, with concentration bytes just before metadata.
static byte[] Pack(WorldRaster raster, WorldField? field, bool crust, bool relief)
{
    if (!BitConverter.IsLittleEndian) throw new PlatformNotSupportedException();
    var plates = field?.Tectonics.Plates;
    var water = raster.Hydrology;
    var sediment = water?.Sediment;
    var climate = raster.Climate;
    var ecology = raster.Ecology;
    bool balanced = water?.FlowM3S != null;
    int floatStride = ecology != null ? 48 : balanced ? 44 : climate != null ? 32 : water != null ? 24 : 12;
    int stride = floatStride + (ecology != null ? 2 : 0);
    int n = raster.Width * raster.Height;
    byte[] metadata = Array.Empty<byte>();
    if (plates != null)
    {
        var boundaries = plates.Select(a => plates.Select(b => PlateField.Classify(a, b)));
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };
        var landRegions = raster.Landmasses?.Regions;
        metadata = sediment != null
            ? JsonSerializer.SerializeToUtf8Bytes(new { plates, boundaries, field!.BaselineLandPercent,
                water!.LakeCount, water.LakeAreaKm2, water.ChannelKm, water.ClosedLakeCount, water.OceanInflowM3S,
                sediment.SupplyKm3, sediment.DepositedKm3, sediment.TrappedKm3, sediment.ExportedKm3,
                volcanoes = raster.Volcanism.Sites, vents = raster.Volcanism.Vents, water.LavaPools, landRegions,
                deposits = raster.Resources?.Deposits, leyLines = raster.Magic?.Lines, magicSources = raster.Magic?.Sources }, options)
            : balanced
            ? JsonSerializer.SerializeToUtf8Bytes(new { plates, boundaries, field!.BaselineLandPercent,
                water!.LakeCount, water.LakeAreaKm2, water.ChannelKm, water.ClosedLakeCount, water.OceanInflowM3S, landRegions }, options)
            : water == null
            ? JsonSerializer.SerializeToUtf8Bytes(new { plates, boundaries, field!.BaselineLandPercent }, options)
            : JsonSerializer.SerializeToUtf8Bytes(new { plates, boundaries, field!.BaselineLandPercent,
                water.LakeCount, water.LakeAreaKm2, water.ChannelKm }, options);
    }
    var watersheds = water?.Watersheds;
    int end = 8 + n * (stride + (plates == null ? 0 : !crust ? 1 : relief ? 5 : 2));
    var bytes = new byte[end + (watersheds == null ? 0 : 17 * n) + (sediment == null ? 0 : 9 * n)
        + (raster.Seafloor == null ? 0 : n) + (raster.Aquatic == null ? 0 : 2 * n)
        + (raster.Landmasses == null ? 0 : 4 * n) + (raster.TerrainZones == null ? 0 : n)
        + (raster.Magic == null ? 0 : n) + metadata.Length];
    BitConverter.TryWriteBytes(bytes.AsSpan(), raster.Width);
    BitConverter.TryWriteBytes(bytes.AsSpan(4), raster.Height);
    var fields = MemoryMarshal.Cast<byte, float>(bytes.AsSpan(8, n * floatStride));
    raster.ElevationM.CopyTo(fields);
    raster.TemperatureC.CopyTo(fields[n..]);
    raster.Rivers.CopyTo(fields[(2 * n)..]);
    if (water != null)
    {
        water.BedM.CopyTo(fields[(3 * n)..]);
        water.LakeDepthM.CopyTo(fields[(4 * n)..]);
        water.CatchmentKm2.CopyTo(fields[(5 * n)..]);
    }
    if (climate != null)
    {
        climate.RainfallMm.CopyTo(fields[(6 * n)..]);
        climate.RelativeHumidity.CopyTo(fields[(7 * n)..]);
    }
    if (balanced)
    {
        water!.PotentialEvaporationMm.CopyTo(fields[(8 * n)..]);
        water.RunoffMm.CopyTo(fields[(9 * n)..]);
        water.FlowM3S.CopyTo(fields[(10 * n)..]);
    }
    if (ecology != null)
    {
        ecology.SoilMoisture.CopyTo(fields[(11 * n)..]);
        MemoryMarshal.AsBytes(ecology.Biomes.AsSpan()).CopyTo(bytes.AsSpan(8 + n * floatStride));
        ecology.WaterBonus.CopyTo(bytes, 8 + n * (floatStride + 1));
    }
    if (plates != null)
    {
        int offset = 8 + n * stride;
        raster.PlateIds.CopyTo(bytes, offset);
        if (crust) raster.Crust.CopyTo(bytes, offset + n);
        if (crust && relief)
        {
            var delta = MemoryMarshal.Cast<byte, short>(bytes.AsSpan(offset + n * 2, n * 2));
            for (int i = 0; i < n; i++) delta[i] = checked((short)Math.Round(raster.TectonicM[i]));
            raster.Features.CopyTo(bytes, offset + n * 4);
        }
    }
    if (watersheds != null)
    {
        watersheds.StreamOrder.CopyTo(bytes, end);
        var indices = MemoryMarshal.Cast<byte, int>(bytes.AsSpan(end + n, 3 * n * sizeof(int)));
        water!.Receiver.CopyTo(indices);
        watersheds.Outlet.CopyTo(indices[n..]);
        watersheds.Source.CopyTo(indices[(2 * n)..]);
        MemoryMarshal.AsBytes(watersheds.LengthKm.AsSpan()).CopyTo(bytes.AsSpan(end + 13 * n));
        end += 17 * n;
    }
    if (sediment != null)
    {
        MemoryMarshal.AsBytes(sediment.ThicknessM.AsSpan()).CopyTo(bytes.AsSpan(end));
        MemoryMarshal.AsBytes(sediment.LoadKm3.AsSpan()).CopyTo(bytes.AsSpan(end + 4 * n));
        MemoryMarshal.AsBytes(sediment.Landforms.AsSpan()).CopyTo(bytes.AsSpan(end + 8 * n));
        end += 9 * n;
    }
    if (raster.Seafloor != null)
    {
        MemoryMarshal.AsBytes(raster.Seafloor.Forms.AsSpan()).CopyTo(bytes.AsSpan(end));
        end += n;
    }
    if (raster.Aquatic != null)
    {
        MemoryMarshal.AsBytes(raster.Aquatic.Habitats.AsSpan()).CopyTo(bytes.AsSpan(end));
        MemoryMarshal.AsBytes(raster.Aquatic.Coasts.AsSpan()).CopyTo(bytes.AsSpan(end + n));
        end += 2 * n;
    }
    if (raster.Landmasses != null)
    {
        MemoryMarshal.AsBytes(raster.Landmasses.PeakIndex.AsSpan()).CopyTo(bytes.AsSpan(end));
        end += 4 * n;
    }
    if (raster.TerrainZones != null)
    {
        MemoryMarshal.AsBytes(raster.TerrainZones.Types.AsSpan()).CopyTo(bytes.AsSpan(end));
        end += n;
    }
    if (raster.Magic != null) raster.Magic.Concentration.CopyTo(bytes, end);
    metadata.CopyTo(bytes, bytes.Length - metadata.Length);
    return bytes;
}
