using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Utility;
using Random = UnityEngine.Random;
using Object = UnityEngine.Object;

public class WorldGenerationRegressionTests
{
    private readonly List<Object> _objects = new List<Object>();
    private Random.State _randomState;
    private string _directory;

    [SetUp]
    public void SetUp()
    {
        _randomState = Random.state;
        Random.InitState(12345);
        _directory = Path.Combine(Path.GetTempPath(), "TileWorldFantasy-Tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var item in _objects) if (item != null) Object.DestroyImmediate(item);
        _objects.Clear();
        Random.state = _randomState;
        Directory.Delete(_directory, true);
    }

    private T Create<T>() where T : ScriptableObject
    {
        var item = ScriptableObject.CreateInstance<T>();
        _objects.Add(item);
        return item;
    }

    private static void Drain(IEnumerator iterator)
    {
        using (var coroutine = new Utility.Coroutine(iterator))
        {
            for (var i = 0; !coroutine.Finished; i++)
            {
                if (i > 10000) Assert.Fail("Generation did not finish.");
                coroutine.Resume(1f / 60f);
            }
        }
    }

    private static object Invoke(object target, string name, params object[] args)
    {
        return target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    }

    private static void Set(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }

    private TerrainParameter Terrain()
    {
        var parameter = Create<TerrainParameter>();
        parameter.WORLD_SCALE = 24f;
        parameter.CONTINENTS.ENABLED = false;
        parameter.RIDGES.ENABLED = false;
        parameter.DETAILS.ENABLED = false;
        parameter.OCEAN_BORDER_WIDTH = 2;
        parameter.COAST_TRANSITION_WIDTH = 3f;
        parameter.COAST_NOISE_AMPLITUDE = 2f;
        parameter.COAST_NOISE_SCALE = 8f;
        return parameter;
    }

    private static float[] GenerateTerrain(TerrainParameter parameter, int width, int height, float offset = 12.3f)
    {
        Random.InitState(12345);
        var result = new BlockMonad<float[]>(r => new TerrainGenerator().GenerateHeightMap(
            width, height, offset, 45.6f, parameter, r));
        Drain(result.Do());
        Assert.That(result.Error, Is.Null);
        return result.Result;
    }

    [TestCase(29, 19)]
    [TestCase(19, 29)]
    public void Terrain_GuaranteesOceanBandAndPreservesInterior(int width, int height)
    {
        var parameter = Terrain();
        var map = GenerateTerrain(parameter, width, height);
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
        {
            float d = parameter.WORLD_SCALE * Mathf.Min(Mathf.Min((float)x / (width - 1), 1f - (float)x / (width - 1)),
                Mathf.Min((float)y / (height - 1), 1f - (float)y / (height - 1)));
            float value = map[MathUtility.MapIndex(x, y, height)];
            Assert.That(value, Is.InRange(0f, 1f));
            if (d < parameter.OCEAN_BORDER_WIDTH - 0.00001f)
            {
                Assert.That(value, Is.EqualTo(parameter.OCEAN_FLOOR_HEIGHT));
                Assert.That(value, Is.LessThan(parameter.SEA_LEVEL));
            }
            if (d > parameter.OCEAN_BORDER_WIDTH + parameter.COAST_TRANSITION_WIDTH + parameter.COAST_NOISE_AMPLITUDE)
            {
                float raw = parameter.BASE_LAND_HEIGHT;
                Assert.That(value, Is.EqualTo(raw).Within(0.000001f));
            }
        }
        CollectionAssert.AreEqual(map, GenerateTerrain(parameter, width, height));
    }

    [TestCase(1, 1)]
    [TestCase(1, 9)]
    [TestCase(9, 1)]
    [TestCase(2, 5)]
    public void Terrain_TinyMapsRemainFiniteOcean(int width, int height)
    {
        var parameter = Terrain();
        Assert.That(GenerateTerrain(parameter, width, height),
            Is.All.EqualTo(parameter.OCEAN_FLOOR_HEIGHT));
    }

    [Test]
    public void Terrain_CoastNoiseChangesTransitionWithoutAffectingOceanOrInterior()
    {
        var parameter = Terrain();
        parameter.COAST_NOISE_AMPLITUDE = 0f;
        var plain = GenerateTerrain(parameter, 25, 19);
        parameter.COAST_NOISE_AMPLITUDE = 2f;
        var noisy = GenerateTerrain(parameter, 25, 19);
        Assert.That(noisy.Where((v, i) => Mathf.Abs(v - plain[i]) > 0.00001f).Any(), Is.True);
        Assert.That(noisy[0], Is.EqualTo(plain[0]));
        int center = MathUtility.MapIndex(12, 9, 19);
        Assert.That(noisy[center], Is.EqualTo(plain[center]));
        parameter.COAST_NOISE_SCALE = 3f;
        var rescaled = GenerateTerrain(parameter, 25, 19);
        Assert.That(rescaled.SequenceEqual(noisy), Is.False);
        parameter.OCEAN_FLOOR_HEIGHT = 0.1f;
        parameter.OCEAN_BORDER_WIDTH = 4;
        Assert.That(GenerateTerrain(parameter, 25, 19)[MathUtility.MapIndex(3, 8, 19)], Is.EqualTo(0.1f));
    }

    [Test]
    public void Terrain_NoiseFreeTransitionHasSmoothBlendAndConfigurableWidth()
    {
        var parameter = Terrain();
        parameter.COAST_NOISE_AMPLITUDE = 0f;
        parameter.COAST_TRANSITION_WIDTH = 4f;
        var map = GenerateTerrain(parameter, 25, 19);
        int x = 4, y = 9; // World distance 4: halfway after the fixed ocean width of 2.
        float raw = parameter.BASE_LAND_HEIGHT;
        Assert.That(map[MathUtility.MapIndex(x, y, 19)],
            Is.EqualTo(Mathf.Lerp(parameter.OCEAN_FLOOR_HEIGHT, raw, 0.5f)).Within(0.000001f));
        parameter.COAST_TRANSITION_WIDTH = 2f;
        Assert.That(GenerateTerrain(parameter, 25, 19)[MathUtility.MapIndex(x, y, 19)],
            Is.EqualTo(raw).Within(0.000001f));
    }

    [TestCase("SEA_LEVEL", 0f)]
    [TestCase("WORLD_SCALE", 0f)]
    [TestCase("WORLD_SCALE", float.NaN)]
    [TestCase("OCEAN_FLOOR_HEIGHT", 0.23f)]
    [TestCase("COAST_TRANSITION_WIDTH", 0f)]
    [TestCase("COAST_TRANSITION_WIDTH", float.NaN)]
    [TestCase("COAST_NOISE_AMPLITUDE", -1f)]
    [TestCase("COAST_NOISE_SCALE", float.PositiveInfinity)]
    public void Terrain_RejectsInvalidSettings(string field, float value)
    {
        var parameter = Terrain();
        typeof(TerrainParameter).GetField(field).SetValue(parameter, value);
        Assert.Throws<ArgumentException>(() => GenerationValidation.Terrain(parameter));
        Assert.Throws<ArgumentException>(() => Drain(new TerrainGenerator().GenerateHeightMap(
            9, 7, 0f, 0f, parameter, new BlockMonad<float[]>(r => null))));
    }

    [Test]
    public void Terrain_RejectsMissingOceanBandAndSupportsSerializedEditorSettings()
    {
        var parameter = Terrain();
        parameter.OCEAN_BORDER_WIDTH = 0;
        Assert.Throws<ArgumentException>(() => GenerationValidation.Terrain(parameter));
        using (var serialized = new SerializedObject(parameter))
        {
            serialized.FindProperty("OCEAN_BORDER_WIDTH").intValue = 3;
            serialized.FindProperty("COAST_TRANSITION_WIDTH").floatValue = 5f;
            serialized.ApplyModifiedProperties();
        }
        Assert.That(parameter.OCEAN_BORDER_WIDTH, Is.EqualTo(3));
        Assert.That(parameter.COAST_TRANSITION_WIDTH, Is.EqualTo(5f));
        Assert.That(GenerateTerrain(parameter, 25, 19)[MathUtility.MapIndex(2, 9, 19)],
            Is.EqualTo(parameter.OCEAN_FLOOR_HEIGHT));
    }

    [TestCase(96, 64)]
    [TestCase(64, 96)]
    [TestCase(1, 1)]
    [TestCase(2, 9)]
    public void LayeredTerrain_IsDeterministicFiniteAndSurroundedByOcean(int width, int height)
    {
        var parameter = Terrain();
        parameter.CONTINENTS.ENABLED = true;
        parameter.RIDGES.ENABLED = true;
        parameter.DETAILS.ENABLED = true;
        parameter.CONTINENTS.WAVELENGTH = 30f;
        parameter.MOUNTAIN_REGIONS.WAVELENGTH = 20f;
        parameter.RIDGES.WAVELENGTH = 12f;
        var first = GenerateTerrain(parameter, width, height);
        Assert.That(first.All(v => !float.IsNaN(v) && v >= 0f && v <= 1f));
        CollectionAssert.AreEqual(first, GenerateTerrain(parameter, width, height));
        if (width > 2 * parameter.OCEAN_BORDER_WIDTH && height > 2 * parameter.OCEAN_BORDER_WIDTH)
            Assert.That(first.SequenceEqual(GenerateTerrain(parameter, width, height, 78.9f)), Is.False);
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            if (x == 0 || y == 0 || x == width - 1 || y == height - 1)
                Assert.That(first[MathUtility.MapIndex(x, y, height)], Is.EqualTo(parameter.OCEAN_FLOOR_HEIGHT));
    }

    [Test]
    public void LayeredTerrain_DisabledLayersYieldFlatInteriorAndIndependentControls()
    {
        var parameter = Terrain();
        parameter.CONTINENTS.ENABLED = true;
        parameter.RIDGES.ENABLED = true;
        parameter.DETAILS.ENABLED = true;
        parameter.CONTINENTS.ENABLED = parameter.MOUNTAIN_REGIONS.ENABLED =
            parameter.RIDGES.ENABLED = parameter.DETAILS.ENABLED = false;
        int center = MathUtility.MapIndex(24, 24, 49);
        Assert.That(GenerateTerrain(parameter, 49, 49)[center], Is.EqualTo(parameter.BASE_LAND_HEIGHT));
        parameter.BASE_LAND_HEIGHT = 0.6f;
        var flat = GenerateTerrain(parameter, 49, 49);
        Assert.That(flat[center], Is.EqualTo(0.6f));
        parameter.RIDGES.ENABLED = true;
        var mountains = GenerateTerrain(parameter, 49, 49);
        Assert.That(mountains[center], Is.GreaterThan(flat[center]));
        parameter.MOUNTAIN_HEIGHT = 0f;
        CollectionAssert.AreEqual(flat, GenerateTerrain(parameter, 49, 49));
        parameter.DETAILS.ENABLED = true;
        Assert.That(flat.SequenceEqual(GenerateTerrain(parameter, 49, 49)), Is.False);
        parameter.PLAIN_DETAIL_HEIGHT = parameter.MOUNTAIN_DETAIL_HEIGHT = 0f;
        CollectionAssert.AreEqual(flat, GenerateTerrain(parameter, 49, 49));
    }

    [Test]
    public void LayeredTerrain_LandThresholdChangesLandAreaAndMountainMaskLimitsRidges()
    {
        var parameter = Terrain();
        parameter.CONTINENTS.ENABLED = true;
        parameter.RIDGES.ENABLED = true;
        parameter.DETAILS.ENABLED = true;
        parameter.CONTINENTS.WAVELENGTH = 25f;
        parameter.RIDGES.ENABLED = parameter.DETAILS.ENABLED = false;
        parameter.LAND_THRESHOLD = 0.3f;
        var moreLand = GenerateTerrain(parameter, 79, 61);
        parameter.LAND_THRESHOLD = 0.7f;
        var lessLand = GenerateTerrain(parameter, 79, 61);
        Assert.That(moreLand.Count(v => v > parameter.SEA_LEVEL), Is.GreaterThan(lessLand.Count(v => v > parameter.SEA_LEVEL)));
        parameter.CONTINENTS.ENABLED = false;
        parameter.RIDGES.ENABLED = true;
        parameter.MOUNTAIN_THRESHOLD = 1f;
        var noMountains = GenerateTerrain(parameter, 79, 61);
        parameter.MOUNTAIN_THRESHOLD = 0f;
        var allMountains = GenerateTerrain(parameter, 79, 61);
        int center = MathUtility.MapIndex(39, 30, 61);
        Assert.That(noMountains[center], Is.EqualTo(parameter.BASE_LAND_HEIGHT));
        Assert.That(allMountains[center], Is.GreaterThan(noMountains[center]));
    }

    [TestCase(33, 33)]
    [TestCase(33, 25)]
    [TestCase(25, 33)]
    public void LayeredTerrain_ResolutionChangesPreserveWorldAndCoast(int width, int height)
    {
        var parameter = Terrain();
        parameter.CONTINENTS.ENABLED = true;
        parameter.RIDGES.ENABLED = true;
        parameter.DETAILS.ENABLED = true;
        parameter.WORLD_SCALE = 256f;
        parameter.OCEAN_BORDER_WIDTH = 3;
        parameter.COAST_TRANSITION_WIDTH = 20f;
        parameter.COAST_NOISE_AMPLITUDE = 8f;
        parameter.COAST_NOISE_SCALE = 40f;
        int largeWidth = (width - 1) * 4 + 1, largeHeight = (height - 1) * 4 + 1;
        var a = GenerateTerrain(parameter, width, height);
        var b = GenerateTerrain(parameter, largeWidth, largeHeight);
        // Includes the fixed sea band, noisy coast, continental interior and all detail layers.
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            Assert.That(a[MathUtility.MapIndex(x, y, height)],
                Is.EqualTo(b[MathUtility.MapIndex(x * 4, y * 4, largeHeight)]).Within(0.000001f),
                "World sample changed at " + x + ", " + y);
    }

    [Test]
    public void LayeredTerrain_RectangularAspectChangesKeepNormalizedWorldPositions()
    {
        var parameter = Terrain();
        parameter.CONTINENTS.ENABLED = true;
        parameter.RIDGES.ENABLED = true;
        parameter.DETAILS.ENABLED = true;
        var square = GenerateTerrain(parameter, 33, 33);
        var rectangle = GenerateTerrain(parameter, 65, 33);
        for (int x = 0; x < 33; x++)
        for (int y = 0; y < 33; y++)
            Assert.That(square[MathUtility.MapIndex(x, y, 33)],
                Is.EqualTo(rectangle[MathUtility.MapIndex(x * 2, y, 33)]).Within(0.000001f));
    }

    [TestCase("WAVELENGTH", 0f)]
    [TestCase("WAVELENGTH", float.NaN)]
    [TestCase("LACUNARITY", 0.5f)]
    [TestCase("PERSISTENCE", 1.1f)]
    public void LayeredTerrain_RejectsInvalidNoiseSettings(string name, float value)
    {
        var parameter = Terrain();
        parameter.CONTINENTS.ENABLED = true;
        parameter.RIDGES.ENABLED = true;
        parameter.DETAILS.ENABLED = true;
        typeof(TerrainNoiseLayer).GetField(name).SetValue(parameter.CONTINENTS, value);
        Assert.Catch<ArgumentException>(() => GenerationValidation.Terrain(parameter));
    }

    [TestCase(0)]
    [TestCase(13)]
    public void LayeredTerrain_RejectsInvalidOctaveCounts(int count)
    {
        var parameter = Terrain();
        parameter.CONTINENTS.ENABLED = true;
        parameter.RIDGES.ENABLED = true;
        parameter.DETAILS.ENABLED = true;
        parameter.RIDGES.OCTAVES = count;
        Assert.Throws<ArgumentException>(() => GenerationValidation.Terrain(parameter));
    }

    [Test]
    public void LayeredTerrain_SerializedNestedSettingsAndChineseTooltipsAreAvailable()
    {
        var parameter = Terrain();
        using (var settings = new SerializedObject(parameter))
        {
            var continents = settings.FindProperty("CONTINENTS");
            continents.FindPropertyRelative("WAVELENGTH").floatValue = 75f;
            continents.FindPropertyRelative("OCTAVES").intValue = 3;
            Assert.That(settings.FindProperty("COAST_NOISE_SCALE").tooltip, Does.Contain("海岸"));
            Assert.That(continents.FindPropertyRelative("WAVELENGTH").tooltip, Does.Contain("波長"));
            settings.ApplyModifiedProperties();
        }
        Assert.That(parameter.CONTINENTS.WAVELENGTH, Is.EqualTo(75f));
        Assert.That(parameter.CONTINENTS.OCTAVES, Is.EqualTo(3));
        var copy = Create<TerrainParameter>();
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(parameter), copy);
        Assert.That(copy.CONTINENTS.WAVELENGTH, Is.EqualTo(75f));
        CollectionAssert.AreEqual(GenerateTerrain(parameter, 49, 49), GenerateTerrain(copy, 49, 49));
    }

    [Test]
    public void PreparedNoise_MatchesLegacyOctavesAndSupportsRidges()
    {
        var noise = new NoiseUtility.PreparedFractal(5f, 5, 2f, 0.5f);
        for (int i = 0; i < 50; i++)
        {
            float x = i / 50f, y = 1f - x;
            Assert.That(noise.Sample(x, y, 12.3f, 45.6f), Is.EqualTo(
                NoiseUtility.CountRecursivePerlinNoise(x, y, 12.3f, 45.6f, 5f, 5, 2)).Within(0.00001f));
            Assert.That(noise.Sample(x, y, 12.3f, 45.6f, true), Is.InRange(0f, 1f));
        }
    }

    [Test]
    public void LocalUplift_SharedNoisePreservesOverlappingPointContributions()
    {
        var parameter = Create<RandomPointParameter>();
        parameter.NUM = 3;
        parameter.LOCAL_SCALE = 5f;
        parameter.LOCAL_FREQ_COUNT_TIMES = 3;
        parameter.LOCAL_FREQ_GROW_FACTOR = 2;
        parameter.LOCAL_AREA_RADIUS = 2f;
        parameter.LOCAL_AREA_SCALE = 0.4f;
        var generator = new RandomPointGenerator();
        var result = new BlockMonad<float[]>(r => generator.GenerateRandomLocalAreaMap(7, 5, parameter, r));
        Drain(result.Do());
        Assert.That(result.Error, Is.Null);
        for (int x = 0; x < 7; x++)
        for (int y = 0; y < 5; y++)
        {
            var coord = new Vector2((float)x / 7, (float)y / 5);
            float expected = 0f;
            foreach (var point in generator.Points)
            {
                float distance = Vector2.Distance(point, coord);
                if (distance >= parameter.LOCAL_AREA_RADIUS) continue;
                float noise = NoiseUtility.CountRecursivePerlinNoise(coord.x, coord.y, 0f, 0f,
                    parameter.LOCAL_SCALE, parameter.LOCAL_FREQ_COUNT_TIMES, parameter.LOCAL_FREQ_GROW_FACTOR);
                expected += noise * (parameter.LOCAL_AREA_SCALE * (parameter.LOCAL_AREA_RADIUS - distance));
            }
            Assert.That(result.Result[MathUtility.MapIndex(x, y, 5)], Is.EqualTo(expected).Within(0.00001f));
        }
    }

    private RainParameter Rain(float threshold = 1f)
    {
        var parameter = Create<RainParameter>();
        parameter.MIN_CATCHMENT = threshold;
        return parameter;
    }

    [TestCase(31, 19)]
    [TestCase(19, 31)]
    public void River_DrainageConservesWaterAndHasNoCycles(int width, int height)
    {
        var terrain = Terrain();
        terrain.CONTINENTS.ENABLED = false;
        terrain.BASE_LAND_HEIGHT = 0.6f;
        terrain.RIDGES.ENABLED = true;
        var heights = GenerateTerrain(terrain, width, height);
        var original = (float[])heights.Clone();
        var generator = new RiverGenerator();
        var result = new BlockMonad<float[]>(r => generator.GenerateRiverMap(width, height, heights, Rain(), r));
        Drain(result.Do());
        Assert.That(result.Error, Is.Null);
        var network = generator.Drainage;
        double outlets = 0;
        var inputs = new int[heights.Length];
        var expected = heights.Select(v => v > 0.23f ? 1.0 : 0.0).ToArray();
        for (int i = 0; i < heights.Length; i++)
        {
            int next = network.Receiver[i];
            if (next >= 0)
            {
                expected[next] += network.Discharge[i];
                inputs[next]++;
                Assert.That(Math.Abs(i / height - next / height), Is.LessThanOrEqualTo(1));
                Assert.That(Math.Abs(i % height - next % height), Is.LessThanOrEqualTo(1));
                Assert.That(network.FilledHeight[next], Is.LessThanOrEqualTo(network.FilledHeight[i]));
            }
            else outlets += network.Discharge[i];
            int current = i, steps = 0;
            while (current >= 0 && steps <= heights.Length) { current = network.Receiver[current]; steps++; }
            Assert.That(steps, Is.LessThanOrEqualTo(heights.Length));
        }
        CollectionAssert.AreEqual(expected, network.Discharge);
        Assert.That(outlets, Is.EqualTo(heights.Count(v => v > 0.23f)));
        Assert.That(inputs.Any(v => v >= 2), Is.True);
        Assert.That(result.Result.All(v => !float.IsNaN(v) && v >= 0f && v <= 1f));
        CollectionAssert.AreEqual(original, heights);
        var repeat = new BlockMonad<float[]>(r => new RiverGenerator().GenerateRiverMap(width, height, heights, Rain(), r));
        Drain(repeat.Do());
        CollectionAssert.AreEqual(result.Result, repeat.Result);
    }

    [Test]
    public void River_DepressionDrainsAcrossSpillwayAndOceanStaysClear()
    {
        const int width = 9, height = 9;
        var heights = Enumerable.Repeat(0.8f, width * height).ToArray();
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            if (x == 0 || y == 0 || x == width - 1 || y == height - 1) heights[MathUtility.MapIndex(x, y, height)] = 0.1f;
        heights[MathUtility.MapIndex(4, 4, height)] = 0.3f;
        heights[MathUtility.MapIndex(4, 3, height)] = 0.5f;
        heights[MathUtility.MapIndex(4, 2, height)] = 0.6f;
        heights[MathUtility.MapIndex(4, 1, height)] = 0.4f;
        var generator = new RiverGenerator();
        var result = new BlockMonad<float[]>(r => generator.GenerateRiverMap(width, height, heights, Rain(), r));
        Drain(result.Do());
        int center = MathUtility.MapIndex(4, 4, height);
        Assert.That(generator.Drainage.FilledHeight[center], Is.EqualTo(0.6f));
        Assert.That(generator.Drainage.Receiver[center], Is.GreaterThanOrEqualTo(0));
        for (int i = 0; i < heights.Length; i++)
            if (heights[i] <= 0.23f) Assert.That(result.Result[i], Is.Zero);
    }

    [Test]
    public void River_MountainSlopeNarrowsChannelsAndTributariesWidenPlains()
    {
        const int width = 21, height = 21;
        var heights = new float[width * height];
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            heights[MathUtility.MapIndex(x, y, height)] = 0.25f + y * 0.015f + Mathf.Abs(x - 10) * 0.01f;
        var parameter = Rain(); parameter.MAX_WIDTH = 16f;
        var generator = new RiverGenerator();
        var result = new BlockMonad<float[]>(r => generator.GenerateRiverMap(width, height, heights, parameter, r));
        Drain(result.Do());
        var narrow = (float[])generator.Drainage.ChannelWidth.Clone();
        parameter.SLOPE_NARROWING = 0f;
        result = new BlockMonad<float[]>(r => generator.GenerateRiverMap(width, height, heights, parameter, r));
        Drain(result.Do());
        Assert.That(narrow.Where((v, i) => v < generator.Drainage.ChannelWidth[i]).Any(), Is.True);
        int upper = MathUtility.MapIndex(10, 17, height), lower = MathUtility.MapIndex(10, 3, height);
        Assert.That(generator.Drainage.Discharge[lower], Is.GreaterThan(generator.Drainage.Discharge[upper]));
        Assert.That(generator.Drainage.ChannelWidth[lower], Is.GreaterThan(generator.Drainage.ChannelWidth[upper]));
        Assert.That(result.Result.Count(v => v > 0f), Is.GreaterThan(generator.Drainage.ChannelWidth.Count(v => v > 0f)));
    }

    [Test]
    public void River_SeaOnlyAndBelowThresholdProduceNoChannels()
    {
        var result = new BlockMonad<float[]>(r => new RiverGenerator().GenerateRiverMap(3, 2,
            Enumerable.Repeat(0.1f, 6).ToArray(), Rain(), r));
        Drain(result.Do());
        CollectionAssert.AreEqual(new float[6], result.Result);
        result = new BlockMonad<float[]>(r => new RiverGenerator().GenerateRiverMap(3, 2,
            Enumerable.Repeat(0.5f, 6).ToArray(), Rain(100f), r));
        Drain(result.Do());
        CollectionAssert.AreEqual(new float[6], result.Result);
    }

    [TestCase(0, 2)]
    [TestCase(-1, 3)]
    [TestCase(int.MaxValue, 2)]
    public void Generation_RejectsInvalidDimensions(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Drain(new RiverGenerator().GenerateRiverMap(
            width, height, new float[0], Rain(), new BlockMonad<float[]>(r => null))));
    }

    [Test]
    public void River_RejectsMismatchedInputAndInvalidParameters()
    {
        Assert.Throws<ArgumentException>(() => Drain(new RiverGenerator().GenerateRiverMap(
            3, 2, new float[5], Rain(), new BlockMonad<float[]>(r => null))));
        var parameter = Rain();
        parameter.WIDTH_SCALE = 0f;
        Assert.Throws<ArgumentException>(() => Drain(new RiverGenerator().GenerateRiverMap(
            1, 1, new[] { 0.5f }, parameter, new BlockMonad<float[]>(r => null))));
    }

    [Test]
    public void Noise_RejectsZeroOctaves()
    {
        Assert.Throws<ArgumentException>(() => NoiseUtility.CountRecursivePerlinNoise(0, 0, 0, 0, 1, 0, 2));
    }

    [Test]
    public void Noise_NormalizesKnownPerlinUndershoot()
    {
        // Actual humidity sample from a 128x128 layered world with seed 32.
        float sample = NoiseUtility.CountRecursivePerlinNoise(3606f + 108f / 128f,
            8693f + 107f / 128f, 0f, 0f, 4f, 2, 2);
        Assert.That(sample, Is.EqualTo(0f));
    }

    [Test]
    public void Weather_KnownUndershootProducesValidBiomeSamples()
    {
        var parameter = AssetDatabase.LoadAssetAtPath<WeatherParameter>("Assets/Data/GeneratorParameter/BasicParamWeather.asset");
        var result = new BlockMonad<float[]>(r => new WeatherGenerator().GenerateWeatherMap(
            128, 128, 3606f, 8693f, parameter, r));
        Drain(result.Do());
        Assert.That(result.Error, Is.Null);
        Assert.That(result.Result.All(v => !float.IsNaN(v) && v >= 0f && v <= 1f));
        Assert.That(result.Result[MathUtility.MapIndex(108, 107, 128)], Is.EqualTo(0f));
    }

    [TestCase(0f)]
    [TestCase(1f)]
    public void Population_HandlesBothNormalizedEndpoints(float value)
    {
        var parameter = Create<PopulationParameter>();
        parameter.HeightVariety = parameter.HumidityVariety = parameter.TemperatureVariety = 2;
        parameter.HeightProbability = parameter.HumidityProbability = parameter.TemperatureProbability = new[] { 1f, 1f };
        parameter.BasicProbability = 1f;
        var tile = new TileUnit(value, value, value, 0.5f, 0f, Biome.TUNDRA);
        var result = new BlockMonad<int[]>(r => new PopulationGenerator().GeneratePopulationMap(
            1, 1, new ITileUnit[] { tile }, null, parameter, r));
        Drain(result.Do());
        CollectionAssert.AreEqual(new[] { 1 }, result.Result);
        parameter.HeightProbability = new[] { 0f, 0f };
        Drain(result.Do());
        CollectionAssert.AreEqual(new[] { 0 }, result.Result);
    }

    [Test]
    public void Population_RejectsNonfiniteValuesAndMalformedProbabilities()
    {
        var parameter = Create<PopulationParameter>();
        parameter.HeightProbability = new[] { float.NaN };
        Assert.Throws<ArgumentException>(() => GenerationValidation.Population(parameter));
        parameter.HeightProbability = new float[0];
        Assert.Throws<ArgumentException>(() => GenerationValidation.Population(parameter));
        parameter.HeightProbability = new[] { 1f };
        var tile = new TileUnit(0f, 0f, float.NaN, 0f, 0f, Biome.TUNDRA);
        Assert.Throws<ArgumentException>(() => Drain(new PopulationGenerator().GeneratePopulationMap(
            1, 1, new ITileUnit[] { tile }, null, parameter, new BlockMonad<int[]>(r => null))));
    }

    private BiomeDistribution Distribution(int humidity, int height, int temperature)
    {
        var distribution = Create<BiomeDistribution>();
        distribution.HumidityVariety = humidity;
        distribution.HeightVariety = height;
        distribution.TemperatureVariety = temperature;
        distribution.HumidityRange = Enumerable.Repeat(1, humidity).ToArray();
        distribution.HeightRange = Enumerable.Repeat(1, height).ToArray();
        distribution.TemperatureRange = Enumerable.Repeat(1, temperature).ToArray();
        var biome = Create<BiomeData>();
        distribution.BiomeHumiditys = Enumerable.Range(0, humidity).Select(h => new BiomeDistribution.BiomeHeight
        {
            BiomeHeights = Enumerable.Range(0, height).Select(y => new BiomeDistribution.BiomeTemperature
            {
                BiomeTemperatures = Enumerable.Repeat(biome, temperature).ToArray()
            }).ToArray()
        }).ToArray();
        return distribution;
    }

    private void ResizeDistribution(BiomeDistribution distribution, int humidity, int height, int temperature)
    {
        var editor = UnityEditor.Editor.CreateEditor(distribution, typeof(BiomeDistributionEditor));
        _objects.Add(editor);
        distribution.HumidityVariety = humidity;
        distribution.HeightVariety = height;
        distribution.TemperatureVariety = temperature;
        editor.serializedObject.Update();
        Invoke(editor, "_UpdateRange", humidity, height, temperature);
        Invoke(editor, "_UpdateBiomeVariety", humidity, height, temperature);
        editor.serializedObject.ApplyModifiedProperties();
    }

    [Test]
    public void BiomeEditor_ResizesUnequalDimensionsWithoutLosingExistingCells()
    {
        var distribution = Distribution(1, 2, 3);
        distribution.HeightRange[1] = 7;
        var existing = distribution.BiomeHumiditys[0].BiomeHeights[1].BiomeTemperatures[2];
        ResizeDistribution(distribution, 2, 3, 4);
        Assert.That(distribution.HeightRange, Is.EqualTo(new[] { 1, 7, 1 }));
        Assert.That(distribution.BiomeHumiditys.Length, Is.EqualTo(2));
        foreach (var humidity in distribution.BiomeHumiditys)
        {
            Assert.That(humidity.BiomeHeights.Length, Is.EqualTo(3));
            foreach (var height in humidity.BiomeHeights) Assert.That(height.BiomeTemperatures.Length, Is.EqualTo(4));
        }
        Assert.That(distribution.BiomeHumiditys[0].BiomeHeights[1].BiomeTemperatures[2], Is.SameAs(existing));
        Assert.That(distribution.BiomeHumiditys[1].BiomeHeights[0].BiomeTemperatures[0], Is.Null);
        Assert.That(distribution.BiomeHumiditys[0].BiomeHeights[0].BiomeTemperatures[3], Is.Null);
        ResizeDistribution(distribution, 1, 2, 3);
        Assert.That(distribution.BiomeHumiditys[0].BiomeHeights[1].BiomeTemperatures[2], Is.SameAs(existing));
    }

    [Test]
    public void BiomeEditor_TrimsLegacySurplusWithoutChangingActiveAssignments()
    {
        var original = AssetDatabase.LoadAssetAtPath<BiomeDistribution>("Assets/Data/BiomeDistribute/NormalBiomeDistribution.asset");
        var distribution = Object.Instantiate(original);
        _objects.Add(distribution);
        var before = Enumerable.Range(0, original.HumidityVariety).SelectMany(h =>
            Enumerable.Range(0, original.HeightVariety).SelectMany(y =>
                original.BiomeHumiditys[h].BiomeHeights[y].BiomeTemperatures.Take(original.TemperatureVariety))).ToArray();
        ResizeDistribution(distribution, original.HumidityVariety, original.HeightVariety, original.TemperatureVariety);
        var after = distribution.BiomeHumiditys.SelectMany(h => h.BiomeHeights.SelectMany(y => y.BiomeTemperatures)).ToArray();
        CollectionAssert.AreEqual(before, after);
        Assert.That(after.Length, Is.EqualTo(100));
    }

    [Test]
    public void BiomeIdentifier_UsesHumidityHeightTemperatureOrderAtEndpoints()
    {
        var distribution = Distribution(2, 3, 4);
        var expected = Create<BiomeData>();
        distribution.BiomeHumiditys[1].BiomeHeights[2].BiomeTemperatures[3] = expected;
        IBiomeIdentifier identifier = new BasicBiomeIdentifier(distribution);
        Assert.That(identifier.IdentifyBiome(1f, 1f, 1f), Is.SameAs(expected));
        Assert.That(identifier.GetHeightVarietyIndex(0f), Is.EqualTo(0));
        distribution.HeightRange = new[] { 0, 0, 0 };
        Assert.Throws<ArgumentException>(() => new BasicBiomeIdentifier(distribution));
    }

    [Test]
    public void PopulationEditor_KeepsExistingProbabilitiesWhenGrowing()
    {
        var parameter = Create<PopulationParameter>();
        parameter.HeightProbability = new[] { 0.75f };
        var editor = UnityEditor.Editor.CreateEditor(parameter, typeof(PopulationParameterEditor));
        _objects.Add(editor);
        editor.serializedObject.Update();
        Invoke(editor, "_UpdateRange", 2, 3, 4);
        editor.serializedObject.ApplyModifiedProperties();
        Assert.That(parameter.HeightProbability, Is.EqualTo(new[] { 0.75f, 0f, 0f }));
    }

    private class CoincidentPoints : IRandomPointGenerator
    {
        public List<Vector2> Points { get; private set; }
        public IEnumerator GenerateRandomPoints(int width, int height, int pointNum, RandomPointParameter parameter)
        {
            Points = Enumerable.Repeat(Vector2.zero, pointNum).ToList();
            yield break;
        }
        public IEnumerator GenerateRandomLocalAreaMap(int width, int height, RandomPointParameter parameter, IReturn<float[]> result)
        {
            throw new NotSupportedException();
        }
    }

    [Test]
    public void Mana_UsesAllConfiguredMidStrengthPoints()
    {
        var parameter = Create<ManaParameter>();
        parameter.RANDOM_POINT_GEN_PARA = Create<RandomPointParameter>();
        parameter.RANDOM_POINT_GEN_PARA.LOCAL_FREQ_COUNT_TIMES = 1;
        parameter.RANDOM_POINT_GEN_PARA.LOCAL_FREQ_GROW_FACTOR = 1;
        parameter.POSITIVE_HIGH_POINTS_NUM = 2;
        parameter.POSITIVE_MID_POINTS_NUM = 1;
        parameter.POSITIVE_MID_RADIUS = parameter.POSITIVE_MID_FACTOR = 1f;
        var generator = new ManaGenerator();
        Set(generator, "_randPointGen", new CoincidentPoints());
        var result = new BlockMonad<float[]>(r => generator.GenerateManaMap(1, 1, parameter, r));
        Drain(result.Do());
        var singlePointContribution = result.Result[0] - 0.5f;
        Assert.That(singlePointContribution, Is.GreaterThan(0f));
        parameter.POSITIVE_MID_POINTS_NUM = 5;
        Drain(result.Do());
        Assert.That(result.Result[0] - 0.5f, Is.EqualTo(5f * singlePointContribution).Within(0.0001f));
    }

    private static TileDataUnit SavedMap(int population = 1)
    {
        return new TileDataUnit
        {
            Width = 1, Height = 1, Populations = new[] { population },
            Map = new[] { new TileUnit(0.1f, 0.2f, 0.3f, 0.4f, 0.5f, Biome.TUNDRA) }
        };
    }

    private WorldGenerationSnapshot SaveSettings(int width = 1, int height = 1, int seed = 123)
    {
        var window = Create<WorldMapEditor>(); window.Init();
        Set(window, "_width", width); Set(window, "_height", height); Set(window, "_seed", seed);
        return (WorldGenerationSnapshot)Invoke(window, "_CaptureSettings");
    }

    private static T Get<T>(object target, string name)
    {
        return (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }

    [Test]
    public void SettingsSnapshot_RoundTripsNestedSharedReferencesWithoutAssets()
    {
        WorldGenerationSnapshot snapshot;
        using (var editable = WorldSettingsSnapshot.Restore(SaveSettings(12, 7, 456)))
        {
            var terrain = (TerrainParameter)editable.Roots[0];
            terrain.WORLD_SCALE = 333f; terrain.CONTINENTS.WAVELENGTH = 77f;
            ((ManaParameter)editable.Roots[3]).RANDOM_POINT_GEN_PARA.LOCAL_AREA_SCALE = 1.23f;
            ((TemperatureParameter)editable.Roots[2]).WEATHER_GEN_PARA = (WeatherParameter)editable.Roots[1];
            ((PopulationParameter)editable.Roots[5]).BasicProbability = 0.75f;
            snapshot = WorldSettingsSnapshot.Capture(456, 12, 7, editable.Roots);
        }
        snapshot = JsonUtility.FromJson<WorldGenerationSnapshot>(JsonUtility.ToJson(snapshot));
        using (var restored = WorldSettingsSnapshot.Restore(snapshot))
        {
            var terrain = (TerrainParameter)restored.Roots[0];
            Assert.That(terrain.WORLD_SCALE, Is.EqualTo(333f));
            Assert.That(terrain.CONTINENTS.WAVELENGTH, Is.EqualTo(77f));
            Assert.That(((ManaParameter)restored.Roots[3]).RANDOM_POINT_GEN_PARA.LOCAL_AREA_SCALE, Is.EqualTo(1.23f));
            Assert.That(((TemperatureParameter)restored.Roots[2]).WEATHER_GEN_PARA, Is.SameAs(restored.Roots[1]));
            Assert.That(((PopulationParameter)restored.Roots[5]).BasicProbability, Is.EqualTo(0.75f));
            Assert.That(restored.Roots.All(root => !AssetDatabase.Contains(root) && (root.hideFlags & HideFlags.NotEditable) == 0));
            Assert.That(((BiomeDistribution)restored.Roots[6]).BiomeHumiditys[0].BiomeHeights[0].BiomeTemperatures[0], Is.Not.Null);
        }
    }

    [Test]
    public void MapLibrary_SameNameCreatesIndependentSingleFilesAndMetadata()
    {
        var library = new WorldMapLibrary(_directory);
        string first, second, error;
        var settings = SaveSettings();
        Assert.That(library.SaveNew("測試地圖", SavedMap(), settings, WorldSettingsSnapshot.Validate, out first, out error), Is.True, error);
        Assert.That(library.SaveNew("測試地圖", SavedMap(2), settings, WorldSettingsSnapshot.Validate, out second, out error), Is.True, error);
        Assert.That(second, Is.Not.EqualTo(first));
        Assert.That(Directory.GetFiles(_directory).Length, Is.EqualTo(2));
        string json = File.ReadAllText(Path.Combine(_directory, first + ".json"));
        Assert.That(json, Does.Contain("\"Version\":2").And.Contain("\"Settings\":").And.Contain("\"Data\":"));
        var list = library.List(out error);
        Assert.That(error, Is.Null);
        Assert.That(list.Count, Is.EqualTo(2));
        Assert.That(list.All(entry => entry.Metadata.Name == "測試地圖" && entry.Metadata.Seed == 123));
        Assert.That(library.Load(first, WorldSettingsSnapshot.Validate, out error).Data.Populations[0], Is.EqualTo(1));
        Assert.That(library.Load(second, WorldSettingsSnapshot.Validate, out error).Data.Populations[0], Is.EqualTo(2));
    }

    [Test]
    public void MapLibrary_OverwriteKeepsIndependentBackupAndRecoversCorruptMain()
    {
        var library = new WorldMapLibrary(_directory);
        string id, other, error;
        var settings = SaveSettings();
        Assert.That(library.SaveNew("一", SavedMap(), settings, WorldSettingsSnapshot.Validate, out id, out error), Is.True, error);
        Assert.That(library.SaveNew("二", SavedMap(3), settings, WorldSettingsSnapshot.Validate, out other, out error), Is.True, error);
        Assert.That(library.Overwrite(id, "一更新", SavedMap(2), settings, WorldSettingsSnapshot.Validate, out error), Is.True, error);
        Assert.That(library.Load(id, WorldSettingsSnapshot.Validate, out error).Data.Populations[0], Is.EqualTo(2));
        File.WriteAllText(Path.Combine(_directory, id + ".json"), "broken");
        Assert.That(library.Load(id, WorldSettingsSnapshot.Validate, out error).Data.Populations[0], Is.EqualTo(1));
        Assert.That(error, Does.Contain("備份"));
        Assert.That(library.Load(other, WorldSettingsSnapshot.Validate, out error).Data.Populations[0], Is.EqualTo(3));
    }

    [Test]
    public void MapLibrary_InvalidMapOrSettingsCannotReplaceExistingFile()
    {
        var library = new WorldMapLibrary(_directory);
        string id, error;
        var settings = SaveSettings();
        Assert.That(library.SaveNew("原始", SavedMap(), settings, WorldSettingsSnapshot.Validate, out id, out error), Is.True, error);
        string path = Path.Combine(_directory, id + ".json"), before = File.ReadAllText(Path.Combine(_directory, id + ".json"));
        var invalid = SavedMap(); invalid.Populations = new int[0];
        Assert.That(library.Overwrite(id, "壞地圖", invalid, settings, WorldSettingsSnapshot.Validate, out error), Is.False);
        Assert.That(library.Overwrite(id, "無設定", SavedMap(), null, WorldSettingsSnapshot.Validate, out error), Is.False);
        settings.Width = 2;
        Assert.That(library.Overwrite(id, "錯誤尺寸", SavedMap(), settings, WorldSettingsSnapshot.Validate, out error), Is.False);
        settings.Width = 1; settings.Nodes[0].Type = "UnknownSetting";
        Assert.That(library.Overwrite(id, "壞設定", SavedMap(), settings, WorldSettingsSnapshot.Validate, out error), Is.False);
        Assert.That(File.ReadAllText(path), Is.EqualTo(before));
        Assert.That(File.Exists(path + ".tmp"), Is.False);
        Assert.That(File.Exists(path + ".bak"), Is.False);
    }

    [Test]
    public void MapLibrary_BadSettingsUseBackupAndBackupOnlyFilesRemainListed()
    {
        var library = new WorldMapLibrary(_directory);
        string id, error;
        var settings = SaveSettings();
        Assert.That(library.SaveNew("地圖", SavedMap(), settings, WorldSettingsSnapshot.Validate, out id, out error), Is.True, error);
        Assert.That(library.Overwrite(id, "更新", SavedMap(2), settings, WorldSettingsSnapshot.Validate, out error), Is.True, error);
        var bad = library.Load(id, WorldSettingsSnapshot.Validate, out error);
        bad.Settings.Nodes[0].Type = "UnknownSetting";
        string path = Path.Combine(_directory, id + ".json");
        File.WriteAllText(path, JsonUtility.ToJson(bad));
        Assert.That(library.Load(id, WorldSettingsSnapshot.Validate, out error).Data.Populations[0], Is.EqualTo(1));
        File.Delete(path);
        Assert.That(library.List(out error).Single().Id, Is.EqualTo(id));
        Assert.That(library.Load(id, WorldSettingsSnapshot.Validate, out error), Is.Not.Null);
    }

    [TestCase("../escape")]
    [TestCase("other.json")]
    public void MapLibrary_RejectsUnsafeIds(string id)
    {
        var library = new WorldMapLibrary(_directory);
        string error;
        Assert.That(library.Overwrite(id, "地圖", SavedMap(), SaveSettings(), WorldSettingsSnapshot.Validate, out error), Is.False);
        Assert.That(library.Load(id, WorldSettingsSnapshot.Validate, out error), Is.Null);
        Assert.That(Directory.GetFiles(_directory), Is.Empty);
    }

    [Test]
    public void MapLibrary_ReportsFilesystemFailureAndIgnoresOldSingleSave()
    {
        string blocked = Path.Combine(_directory, "blocked"); File.WriteAllText(blocked, "file");
        string id, error;
        Assert.That(new WorldMapLibrary(blocked).SaveNew("地圖", SavedMap(), SaveSettings(), WorldSettingsSnapshot.Validate, out id, out error), Is.False);
        Assert.That(error, Is.Not.Empty);
        File.WriteAllText(Path.Combine(_directory, "world-map.json"), "{\"Version\":1}");
        Assert.That(new WorldMapLibrary(_directory).List(out error), Is.Empty);
    }

    [TestCase("{\"Version\":1,\"Data\":{}}")]
    [TestCase("{\"Version\":999}")]
    [TestCase("not json")]
    public void MapLibrary_RejectsOldUnsupportedAndCorruptFormats(string json)
    {
        string id = Guid.NewGuid().ToString("N"), error;
        File.WriteAllText(Path.Combine(_directory, id + ".json"), json);
        Assert.That(new WorldMapLibrary(_directory).Load(id, WorldSettingsSnapshot.Validate, out error), Is.Null);
        Assert.That(error, Is.Not.Empty);
    }

    [Test]
    public void WorldEditor_SaveLoadRestoresOriginalGenerationSettingsAndCanRegenerate()
    {
        var window = Create<WorldMapEditor>(); window.Init();
        Set(window, "_width", 19); Set(window, "_height", 13); Set(window, "_seed", 77);
        var library = new WorldMapLibrary(_directory); Set(window, "_mapLibrary", library);
        string originalAsset = File.ReadAllText("Assets/Data/GeneratorParameter/BasicParamTerrain.asset");
        Drain((IEnumerator)Invoke(window, "_CreateNewWorldMonad"));
        string originalMap = JsonUtility.ToJson(Get<TileDataUnit>(window, "_tileData"));
        var originalTerrain = Get<TerrainParameter>(window, "_paramTerrain");
        var modified = Object.Instantiate(originalTerrain); _objects.Add(modified);
        modified.WORLD_SCALE += 30f; Set(window, "_paramTerrain", modified);
        // Edited controls must not replace the snapshot that generated the map.
        Invoke(window, "_SaveCurrentMap", false);
        string id = Get<string>(window, "_currentSaveId");
        Assert.That(id, Is.Not.Null, Get<string>(window, "_noticeTxt"));
        Set(window, "_seed", 999); Set(window, "_width", 2);
        Assert.That((bool)Invoke(window, "_LoadSavedMap", id), Is.True, Get<string>(window, "_noticeTxt"));
        Assert.That(Get<int>(window, "_seed"), Is.EqualTo(77));
        Assert.That(Get<int>(window, "_width"), Is.EqualTo(19));
        Assert.That(Get<TerrainParameter>(window, "_paramTerrain").WORLD_SCALE, Is.EqualTo(originalTerrain.WORLD_SCALE));
        Assert.That(Get<TerrainParameter>(window, "_paramTerrain"), Is.Not.SameAs(originalTerrain));
        Drain((IEnumerator)Invoke(window, "_CreateNewWorldMonad"));
        Assert.That(JsonUtility.ToJson(Get<TileDataUnit>(window, "_tileData")), Is.EqualTo(originalMap));
        Assert.That(Get<string>(window, "_currentSaveId"), Is.EqualTo(id));
        Invoke(window, "_SaveCurrentMap", true);
        Assert.That(File.Exists(Path.Combine(_directory, id + ".json.bak")), Is.True);
        string error; Assert.That(library.List(out error).Count, Is.EqualTo(1));
        Assert.That(File.ReadAllText("Assets/Data/GeneratorParameter/BasicParamTerrain.asset"), Is.EqualTo(originalAsset));
    }

    [Test]
    public void WorldEditor_FailedLoadKeepsCurrentMapAndParameters()
    {
        var window = Create<WorldMapEditor>(); window.Init();
        var library = new WorldMapLibrary(_directory); Set(window, "_mapLibrary", library);
        var current = SavedMap(); Set(window, "_tileData", current);
        var terrain = Get<TerrainParameter>(window, "_paramTerrain");
        string id, error;
        Assert.That(library.SaveNew("壞設定測試", SavedMap(2), SaveSettings(), WorldSettingsSnapshot.Validate, out id, out error), Is.True, error);
        var bad = library.Load(id, WorldSettingsSnapshot.Validate, out error); bad.Settings.Nodes[0].Type = "UnknownSetting";
        File.WriteAllText(Path.Combine(_directory, id + ".json"), JsonUtility.ToJson(bad));
        Assert.That((bool)Invoke(window, "_LoadSavedMap", id), Is.False);
        Assert.That(Get<TileDataUnit>(window, "_tileData"), Is.SameAs(current));
        Assert.That(Get<TerrainParameter>(window, "_paramTerrain"), Is.SameAs(terrain));
    }

    [Test]
    public void WorldEditor_CancelGenerationDisposesTemporarySettingsCopies()
    {
        var window = Create<WorldMapEditor>(); window.Init();
        Set(window, "_width", 512); Set(window, "_height", 512);
        int before = Resources.FindObjectsOfTypeAll<TerrainParameter>().Count(p => !AssetDatabase.Contains(p));
        Invoke(window, "_CreateNewWorld");
        Get<Utility.Coroutine>(window, "_generationCoroutine").Resume(1f / 60f);
        Assert.That(Resources.FindObjectsOfTypeAll<TerrainParameter>().Count(p => !AssetDatabase.Contains(p)), Is.GreaterThan(before));
        Invoke(window, "_StopGeneration");
        Assert.That(Resources.FindObjectsOfTypeAll<TerrainParameter>().Count(p => !AssetDatabase.Contains(p)), Is.EqualTo(before));
    }

    [TestCase(20, 14, 9876)]
    [TestCase(14, 20, 9876)]
    [TestCase(96, 64, 9876)]
    [TestCase(128, 128, 32)]
    [TestCase(256, 128, 32)]
    public void WorldEditor_GeneratesValidReproducibleRectangularWorld(int width, int height, int seed)
    {
        var window = Create<WorldMapEditor>();
        window.Init();
        Set(window, "_width", width);
        Set(window, "_height", height);
        Set(window, "_seed", seed);
        Drain((IEnumerator)Invoke(window, "_CreateNewWorldMonad"));
        var field = typeof(WorldMapEditor).GetField("_tileData", BindingFlags.Instance | BindingFlags.NonPublic);
        var data = (TileDataUnit)field.GetValue(window);
        MapSaveValidation.Validate(data);
        Assert.That(data.Map.Length, Is.EqualTo(width * height));
        AssertClimateCoverage(data, Get<BiomeDistribution>(window, "_biomeDistribution"));
        var first = JsonUtility.ToJson(data);
        Drain((IEnumerator)Invoke(window, "_CreateNewWorldMonad"));
        Assert.That(JsonUtility.ToJson(field.GetValue(window)), Is.EqualTo(first));
    }
    private static void AssertClimateCoverage(TileDataUnit data, BiomeDistribution table)
    {
        var identifier = new BasicBiomeIdentifier(table);
        var seen = new HashSet<int>();
        foreach (var tile in data.Map)
            seen.Add((identifier.GetHumidityVarietyIndex(tile.Humidity) * table.HeightVariety +
                identifier.GetHeightVarietyIndex(tile.Height)) * table.TemperatureVariety +
                identifier.GetTemperatureVarietyIndex(tile.Temperature));
        Assert.That(seen.Count, Is.EqualTo(table.HumidityVariety * table.HeightVariety * table.TemperatureVariety));
    }

    [TestCase(29, 17, 0.1f)]
    [TestCase(17, 29, 0.9f)]
    public void ClimateCoverage_RepairsMissingElevationAndConstantWeather(int width, int height, float value)
    {
        var table = Distribution(3, 4, 5);
        int count = width * height;
        var elevation = Enumerable.Repeat(value, count).ToArray();
        var humidity = Enumerable.Repeat(0.5f, count).ToArray();
        var temperature = Enumerable.Repeat(0.5f, count).ToArray();
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            if (x == 0 || y == 0 || x == width - 1 || y == height - 1) elevation[MathUtility.MapIndex(x, y, height)] = 0.05f;
        var original = (float[])elevation.Clone();
        Drain(ClimateCoverage.Apply(width, height, elevation, humidity, temperature, table));
        var map = new TileDataUnit { Width = width, Height = height, Map = new TileUnit[count], Populations = new int[count] };
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
        {
            int i = MathUtility.MapIndex(x, y, height);
            map.Map[i] = new TileUnit(elevation[i], humidity[i], temperature[i], 0, 0, default(Biome));
            if (x == 0 || y == 0 || x == width - 1 || y == height - 1) Assert.That(elevation[i], Is.EqualTo(original[i]));
        }
        AssertClimateCoverage(map, table);
    }

    [Test]
    public void ClimateCoverage_PreservesElevationOrderingAndAlreadySufficientHeightBands()
    {
        var table = Distribution(2, 3, 2);
        const int width = 19, height = 13;
        var elevation = Enumerable.Range(0, width * height).Select(i => (float)i / (width * height - 1)).ToArray();
        var original = (float[])elevation.Clone();
        var humidity = (float[])elevation.Clone(); var temperature = (float[])elevation.Clone();
        Drain(ClimateCoverage.Apply(width, height, elevation, humidity, temperature, table));
        CollectionAssert.AreEqual(original, elevation);
        // Force a missing height band and check that the repair keeps the rank order.
        for (int i = 0; i < elevation.Length; i++) elevation[i] = original[i] * 0.2f;
        Drain(ClimateCoverage.Apply(width, height, elevation, humidity, temperature, table));
        float previous = -1f;
        for (int x = 1; x < width - 1; x++)
        for (int y = 1; y < height - 1; y++)
        {
            float current = elevation[MathUtility.MapIndex(x, y, height)];
            Assert.That(current, Is.GreaterThanOrEqualTo(previous)); previous = current;
        }
    }

    [Test]
    public void ClimateCoverage_RejectsImpossibleMapAndZeroWidthClassificationBeforeMutation()
    {
        var table = Distribution(3, 4, 5);
        Assert.Throws<ArgumentException>(() => ClimateCoverage.ValidateCapacity(7, 12, table));
        table.HumidityRange[1] = 0;
        Assert.Throws<ArgumentException>(() => ClimateCoverage.ValidateCapacity(29, 17, table));
    }

    [Test]
    public void TerrainAndRain_ObsoleteSerializedFieldsAreGone()
    {
        using (var terrain = new SerializedObject(Terrain()))
        foreach (string name in new[] { "USE_LAYERED_TERRAIN", "SCALE", "LOW_GROUND_FACTOR", "HIGH_MOUNTAIN_FACTOR",
            "FREQ_COUNT_TIMES", "FREQ_GROW_FACTOR", "SURROUND_DOWN_OFFSET", "SURROUND_DOWN_SPEED", "RANDOM_POINT_GEN_PARA" })
            Assert.That(terrain.FindProperty(name), Is.Null);
        using (var rain = new SerializedObject(Rain()))
        foreach (string name in new[] { "HEIGHT_LOCATIONS", "RAIN_COUNT_TIMES", "RIVER_LENGTH", "RIVER_END_HEIGHT", "RIVER_AVERAGE_FACTOR" })
            Assert.That(rain.FindProperty(name), Is.Null);
    }

    [TestCase(129, 65)]
    [TestCase(65, 129)]
    public void ClimateCoverage_ProtectsEntireFixedOceanBand(int width, int height)
    {
        var table = Distribution(2, 3, 2);
        var terrain = Terrain(); terrain.WORLD_SCALE = 32f; terrain.OCEAN_BORDER_WIDTH = 4;
        var elevation = GenerateTerrain(terrain, width, height);
        var humidity = new float[elevation.Length]; var temperature = new float[elevation.Length];
        Drain(ClimateCoverage.Apply(width, height, elevation, humidity, temperature, table, terrain));
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
        {
            float wx = (float)x / (width - 1) * terrain.WORLD_SCALE;
            float wy = (float)y / (height - 1) * terrain.WORLD_SCALE;
            float distance = Mathf.Min(Mathf.Min(wx, terrain.WORLD_SCALE - wx), Mathf.Min(wy, terrain.WORLD_SCALE - wy));
            if (distance <= terrain.OCEAN_BORDER_WIDTH)
                Assert.That(elevation[MathUtility.MapIndex(x, y, height)], Is.EqualTo(terrain.OCEAN_FLOOR_HEIGHT));
        }
        terrain.OCEAN_BORDER_WIDTH = 16;
        Assert.Throws<ArgumentException>(() => ClimateCoverage.ValidateCapacity(width, height, table, terrain));
    }

    [Test]
    public void SettingsSnapshot_PreviousSchemaIsRejectedWithoutMigration()
    {
        var snapshot = SaveSettings(); snapshot.Version = 1;
        Assert.Throws<InvalidDataException>(() => WorldSettingsSnapshot.Restore(snapshot));
    }

    [Test]
    public void WorldEditor_LoadedRiverEditsAffectNextGenerationAndSnapshotWithoutChangingAsset()
    {
        var window = Create<WorldMapEditor>(); window.Init();
        var asset = Get<RainParameter>(window, "_paramRain");
        string originalAsset = File.ReadAllText("Assets/Data/GeneratorParameter/BasicParamRain.asset");
        string originalAssetValues = JsonUtility.ToJson(asset);
        Set(window, "_mapLibrary", new WorldMapLibrary(_directory));
        Set(window, "_width", 96); Set(window, "_height", 64); Set(window, "_seed", 226);
        Set(window, "_paramRain", Rain(8f));
        Drain((IEnumerator)Invoke(window, "_CreateNewWorldMonad"));
        Invoke(window, "_SaveCurrentMap", false);
        string id = Get<string>(window, "_currentSaveId");
        Assert.That((bool)Invoke(window, "_LoadSavedMap", id), Is.True);
        var active = Get<RainParameter>(window, "_paramRain");
        Assert.That(active, Is.Not.SameAs(asset));
        Assert.That(AssetDatabase.Contains(active), Is.False);
        Assert.That(active.MIN_CATCHMENT, Is.EqualTo(8f));
        var baseline = Get<TileDataUnit>(window, "_tileData").Map.Select(t => t.River).ToArray();
        Assert.That(baseline.Count(v => v > 0f), Is.GreaterThan(0));
        // The inline editor edits this loaded instance, which is the next capture's source.
        using (var serialized = new SerializedObject(active))
        {
            serialized.FindProperty("MIN_CATCHMENT").floatValue = 32f;
            serialized.ApplyModifiedProperties();
        }
        // Existing world/settings stay frozen until Create is pressed.
        using (var frozen = WorldSettingsSnapshot.Restore(Get<WorldGenerationSnapshot>(window, "_generatedSettings")))
            Assert.That(((RainParameter)frozen.Roots[4]).MIN_CATCHMENT, Is.EqualTo(8f));
        Drain((IEnumerator)Invoke(window, "_CreateNewWorldMonad"));
        var updated = Get<TileDataUnit>(window, "_tileData").Map.Select(t => t.River).ToArray();
        Assert.That(updated.Count(v => v > 0f), Is.LessThan(baseline.Count(v => v > 0f)));
        Assert.That(Get<string>(window, "_noticeTxt"), Does.Contain("MIN_CATCHMENT = 32"));
        using (var generated = WorldSettingsSnapshot.Restore(Get<WorldGenerationSnapshot>(window, "_generatedSettings")))
            Assert.That(((RainParameter)generated.Roots[4]).MIN_CATCHMENT, Is.EqualTo(32f));
        Invoke(window, "_SaveCurrentMap", true);
        Assert.That((bool)Invoke(window, "_LoadSavedMap", id), Is.True);
        Assert.That(Get<RainParameter>(window, "_paramRain").MIN_CATCHMENT, Is.EqualTo(32f));
        Assert.That(JsonUtility.ToJson(asset), Is.EqualTo(originalAssetValues));
        Assert.That(File.ReadAllText("Assets/Data/GeneratorParameter/BasicParamRain.asset"), Is.EqualTo(originalAsset));
    }

    private static float[] SlopingHillside(int width, int height)
    {
        var map = new float[width * height];
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            map[MathUtility.MapIndex(x, y, height)] = y == 0 ? 0.1f : 0.3f + y * 0.01f;
        return map;
    }

    private static RiverGenerator DrainRiver(int width, int height, float[] map, RainParameter parameter)
    {
        var generator = new RiverGenerator();
        var result = new BlockMonad<float[]>(r => generator.GenerateRiverMap(width, height, map, parameter, r));
        Drain(result.Do()); Assert.That(result.Error, Is.Null);
        return generator;
    }

    [TestCase(41, 29)]
    [TestCase(29, 41)]
    public void River_ConvergenceReducesParallelHillsideChannels(int width, int height)
    {
        var heights = SlopingHillside(width, height);
        var parameter = Rain(8f); parameter.MIN_HEADWATER_LENGTH = 0f;
        parameter.FLOW_CONVERGENCE = 0f;
        var independent = DrainRiver(width, height, heights, parameter).Drainage;
        parameter.FLOW_CONVERGENCE = 0.6f;
        var converging = DrainRiver(width, height, heights, parameter).Drainage;
        int oldChannels = 0, newChannels = 0;
        double oldPeak = 0, newPeak = 0;
        for (int x = 1; x < width - 1; x++)
        {
            int i = MathUtility.MapIndex(x, 2, height);
            if (independent.VisibleChannel[i]) oldChannels++;
            if (converging.VisibleChannel[i]) newChannels++;
            oldPeak = Math.Max(oldPeak, independent.Discharge[i]);
            newPeak = Math.Max(newPeak, converging.Discharge[i]);
        }
        Assert.That(newChannels, Is.LessThan(oldChannels));
        Assert.That(newPeak, Is.GreaterThan(oldPeak));
        // Repeatability and no uphill crossing of the actual hillside.
        var repeat = DrainRiver(width, height, heights, parameter).Drainage;
        CollectionAssert.AreEqual(converging.Receiver, repeat.Receiver);
        for (int i = 0; i < heights.Length; i++)
            if (converging.Receiver[i] >= 0)
                Assert.That(heights[converging.Receiver[i]], Is.LessThanOrEqualTo(heights[i]));
    }

    [Test]
    public void River_ShortHeadwatersArePrunedWithoutCuttingTrunksOrRemovingRainfall()
    {
        const int width = 41, height = 37;
        var heights = SlopingHillside(width, height);
        var parameter = Rain(8f); parameter.MIN_HEADWATER_LENGTH = 0f;
        var original = DrainRiver(width, height, heights, parameter).Drainage;
        parameter.MIN_HEADWATER_LENGTH = 8f;
        var pruned = DrainRiver(width, height, heights, parameter).Drainage;
        Assert.That(pruned.VisibleChannel.Count(v => v), Is.LessThan(original.VisibleChannel.Count(v => v)));
        Assert.That(pruned.VisibleChannel.Any(v => v), Is.True);
        CollectionAssert.AreEqual(original.Receiver, pruned.Receiver);
        CollectionAssert.AreEqual(original.Discharge, pruned.Discharge);
        CollectionAssert.AreEqual(original.FilledHeight, pruned.FilledHeight);
        for (int i = 0; i < heights.Length; i++)
        {
            if (!pruned.VisibleChannel[i]) { Assert.That(pruned.ChannelWidth[i], Is.Zero); continue; }
            Assert.That(original.VisibleChannel[i], Is.True);
            int next = pruned.Receiver[i];
            if (next >= 0 && original.VisibleChannel[next]) Assert.That(pruned.VisibleChannel[next], Is.True);
        }
    }

    [Test]
    public void River_SourceLengthCanRemoveAnEntireTinyRiver()
    {
        var parameter = Rain(1f); parameter.MIN_HEADWATER_LENGTH = 1000f;
        var drainage = DrainRiver(3, 4, SlopingHillside(3, 4), parameter).Drainage;
        Assert.That(drainage.VisibleChannel.Any(v => v), Is.False);
        Assert.That(drainage.Discharge.Sum(), Is.GreaterThan(0));
    }

    [TestCase("MIN_HEADWATER_LENGTH", -1f)]
    [TestCase("MIN_HEADWATER_LENGTH", float.NaN)]
    [TestCase("FLOW_CONVERGENCE", -0.1f)]
    [TestCase("FLOW_CONVERGENCE", 1.1f)]
    public void River_RejectsInvalidHeadwaterSettings(string field, float value)
    {
        var parameter = Rain(); typeof(RainParameter).GetField(field).SetValue(parameter, value);
        Assert.Catch<ArgumentException>(() => GenerationValidation.Rain(parameter));
    }

    [Test]
    public void SettingsSnapshot_RoundTripsHeadwaterAndConvergenceControls()
    {
        WorldGenerationSnapshot captured;
        using (var settings = WorldSettingsSnapshot.Restore(SaveSettings(96, 64)))
        {
            var rain = (RainParameter)settings.Roots[4];
            using (var serialized = new SerializedObject(rain))
            {
                serialized.FindProperty("MIN_HEADWATER_LENGTH").floatValue = 14f;
                serialized.FindProperty("FLOW_CONVERGENCE").floatValue = 0.75f;
                serialized.ApplyModifiedProperties();
            }
            captured = WorldSettingsSnapshot.Capture(123, 96, 64, settings.Roots);
        }
        using (var restored = WorldSettingsSnapshot.Restore(JsonUtility.FromJson<WorldGenerationSnapshot>(JsonUtility.ToJson(captured))))
        {
            Assert.That(((RainParameter)restored.Roots[4]).MIN_HEADWATER_LENGTH, Is.EqualTo(14f));
            Assert.That(((RainParameter)restored.Roots[4]).FLOW_CONVERGENCE, Is.EqualTo(0.75f));
        }
    }

    [TestCase(1, 0, -1, 0, TileWorld.Core.BoundaryKind.Convergent)]
    [TestCase(-1, 0, 1, 0, TileWorld.Core.BoundaryKind.Divergent)]
    [TestCase(0, -1, 0, 1, TileWorld.Core.BoundaryKind.Transform)]
    [TestCase(1, 1, 1, 1, TileWorld.Core.BoundaryKind.Stationary)]
    [TestCase(1, 1, 1, 1.000001, TileWorld.Core.BoundaryKind.Stationary)]
    public void PlateBoundaries_Symmetric(double ax, double ay, double bx, double by, TileWorld.Core.BoundaryKind kind)
    {
        var a = new TileWorld.Core.Plate(0, 0, ax, ay);
        var b = new TileWorld.Core.Plate(300, 0, bx, by);
        Assert.That(TileWorld.Core.PlateField.Classify(a, b), Is.EqualTo(kind));
        Assert.That(TileWorld.Core.PlateField.Classify(b, a), Is.EqualTo(kind));
    }

    [TestCase(600, 12000)]
    [TestCase(12000, 600)]
    public void PlateField_OwnsCentresAndCoversCorners(int width, int height)
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.WidthKm = width;
        p.HeightKm = height;
        p.PlateCount = 32;
        p.PlateVariation = 100;
        var field = new TileWorld.Core.WorldField(p).Tectonics;
        CollectionAssert.AreEqual(field.Plates, new TileWorld.Core.WorldField(p).Tectonics.Plates);
        for (int i = 0; i < p.PlateCount; i++)
            Assert.That(field.At(field.Plates[i].XKm, field.Plates[i].YKm), Is.EqualTo(i));
        foreach (int x in new[] { 0, width })
        foreach (int y in new[] { 0, height })
            Assert.That(field.At(x, y), Is.InRange(0, p.PlateCount - 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.At(double.NaN, 0));
        p.PlateCount = 33;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
    }

    [Test]
    public void PlateActivity_ChangesOnlyMotionInOriginalMode()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.TerrainMode = 0;
        var moving = new TileWorld.Core.WorldField(p);
        p.PlateActivity = 0;
        var still = new TileWorld.Core.WorldField(p);
        for (int i = 0; i < p.PlateCount; i++)
        {
            var a = moving.Tectonics.Plates[i];
            var b = still.Tectonics.Plates[i];
            Assert.That(a.XKm, Is.EqualTo(b.XKm));
            Assert.That(a.YKm, Is.EqualTo(b.YKm));
            Assert.That(a.Vx * a.Vx + a.Vy * a.Vy, Is.GreaterThan(0));
            Assert.That(b.Vx * b.Vx + b.Vy * b.Vy, Is.Zero);
        }
        var first = new TileWorld.Core.WorldRaster(moving, 73, 49);
        var second = new TileWorld.Core.WorldRaster(still, 73, 49);
        CollectionAssert.AreEqual(first.PlateIds, second.PlateIds);
        CollectionAssert.AreEqual(first.ElevationM, second.ElevationM);
        CollectionAssert.AreEqual(first.TemperatureC, second.TemperatureC);
        CollectionAssert.AreEqual(first.Rivers, second.Rivers);
    }

    [TestCase(2124, 3600, 2400, 35, 65)]
    [TestCase(-7, 1800, 4200, 20, 0)]
    [TestCase(77, 5400, 900, 55, 100)]
    [TestCase(1, 600, 12000, 75, 100)]
    [TestCase(42, 600, 600, 75, 50)]
    public void Continents_CalibrateBaselineBeforeMotionAndRespectWater(int seed, int width, int height, int target, int stretch)
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.Seed = seed;
        p.WidthKm = width;
        p.HeightKm = height;
        p.TerrainMode = 1;
        p.OceanBandKm = 150;
        if (height == 12000) p.CoreCount = 1;
        p.TargetLandPercent = target;
        p.Elongation = stretch;
        var field = new TileWorld.Core.WorldField(p);
        double limit = 90 * (1 - 300.0 / width) * (1 - 300.0 / height);
        Assert.That(field.BaselineLandPercent, Is.EqualTo(Math.Min(target, limit)).Within(0.001));
        int count = 0;
        const int n = 128;
        for (int x = 0; x < n; x++)
        for (int y = 0; y < n; y++)
        {
            double px = width * (x + 0.5) / n, py = height * (y + 0.5) / n;
            float h = field.Sample(px, py).ElevationM;
            if (h > 0) count++;
            if (px <= 150 || px >= width - 150 || py <= 150 || py >= height - 150)
                Assert.That(h, Is.LessThan(0));
        }
        Assert.That(100.0 * count / (n * n), Is.EqualTo(field.BaselineLandPercent).Within(1.0));
    }

    [Test]
    public void Continents_ChangingShapePreservesPlatesAndSeaRiseStillFloods()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.TerrainMode = 1;
        p.Elongation = 0;
        var round = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 97, 65);
        p.Elongation = 100;
        var longArms = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 97, 65);
        CollectionAssert.AreEqual(round.PlateIds, longArms.PlateIds);
        Assert.That(round.ElevationM.Zip(longArms.ElevationM, (a, b) => (a > 0) != (b > 0)).Count(v => v),
            Is.GreaterThan(round.ElevationM.Length / 20));
        p.SeaRiseM = 250;
        var flooded = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 97, 65);
        CollectionAssert.AreEqual(longArms.Crust, flooded.Crust);
        Assert.That(flooded.ElevationM.Count(h => h > 0), Is.LessThan(longArms.ElevationM.Count(h => h > 0)));
        p.Elongation = 101;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
        p.Elongation = 50;
        p.TargetLandPercent = 76;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
    }

    [Test]
    public void Continents_PreviousCircularModeMatchesUnspecifiedShapeParameters()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.TerrainMode = 3;
        var previous = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 73, 49);
        p.TerrainMode = 2;
        p.TargetLandPercent = 0;
        var legacy = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 73, 49);
        CollectionAssert.AreEqual(previous.ElevationM, legacy.ElevationM);
        CollectionAssert.AreEqual(previous.Rivers, legacy.Rivers);
    }

    [TestCase(2)]
    [TestCase(4)]
    [TestCase(5)]
    public void Crust_MotionChangesReliefWithoutMovingContinents(int mode)
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.TerrainMode = mode;
        var active = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 97, 65);
        p.TerrainMode = 1;
        var quiet = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 97, 65);
        CollectionAssert.AreEqual(active.Crust, quiet.Crust);
        CollectionAssert.AreEqual(active.PlateIds, quiet.PlateIds);
        Assert.That(active.ElevationM.Zip(quiet.ElevationM, (a, b) => a - b).Any(d => d > 100));
        Assert.That(active.ElevationM.Zip(quiet.ElevationM, (a, b) => a - b).Any(d => d < -100));
        Assert.That(active.PlateIds.Where((id,i) => active.ElevationM[i] > 0).Distinct().Count(), Is.GreaterThan(1));
        Assert.That(active.PlateIds.Where((id,i) => active.ElevationM[i] > 0)
            .Intersect(active.PlateIds.Where((id,i) => active.ElevationM[i] < 0)).Any());
        p.TerrainMode = mode;
        p.PlateActivity = 0;
        var stopped = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 97, 65);
        CollectionAssert.AreEqual(quiet.ElevationM, stopped.ElevationM);
        CollectionAssert.AreEqual(quiet.Rivers, stopped.Rivers);
        Assert.That(stopped.TectonicM.All(m => m == 0));
        Assert.That(stopped.Features.All(f => f == 0));
        p.PlateCount = 4;
        CollectionAssert.AreEqual(active.Crust, new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 97, 65).Crust);
        p.CoreCount = 0;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
    }

    [TestCase(2124, 4)]
    [TestCase(9876, 4)]
    [TestCase(2124, 5)]
    [TestCase(9876, 5)]
    [TestCase(2124, 6)]
    [TestCase(9876, 6)]
    public void Tectonics_FeaturesExplainDifferenceFromCrust(int seed, int mode)
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.Seed = seed;
        p.TerrainMode = mode;
        var active = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 193, 129);
        p.PlateActivity = 0;
        if (mode != 6) p.TerrainMode = 1;
        var quiet = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 193, 129);
        Assert.That(active.ElevationM.Min(), Is.LessThan(-5500));
        foreach (TileWorld.Core.TectonicFeature kind in Enum.GetValues(typeof(TileWorld.Core.TectonicFeature)))
            Assert.That(active.Features.Contains((byte)kind), Is.True, kind.ToString());
        for (int i = 0; i < active.Features.Length; i++)
        {
            float delta = active.ElevationM[i] - quiet.ElevationM[i];
            var kind = (TileWorld.Core.TectonicFeature)active.Features[i];
            Assert.That(active.TectonicM[i], Is.EqualTo(delta));
            if (kind == TileWorld.Core.TectonicFeature.None) Assert.That(delta, Is.Zero);
            else if (kind == TileWorld.Core.TectonicFeature.Trench || kind == TileWorld.Core.TectonicFeature.Rift)
                Assert.That(delta, Is.LessThan(0));
            else Assert.That(delta, Is.GreaterThan(0));
            if (kind == TileWorld.Core.TectonicFeature.Trench)
            {
                Assert.That(active.ElevationM[i], Is.LessThan(0));
                Assert.That(active.Rivers[i], Is.Zero);
            }
        }
    }

    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    public void Tectonics_ConvergentRangesAndTrenchesCanBeAdjustedSeparately(int mode)
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.TerrainMode = mode;
        p.MountainM = 0;
        var active = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 193, 129);
        p.TrenchM = 0;
        var noTrench = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 193, 129);
        p.TrenchM = 4600;
        p.OrogenyM = 0;
        var noRange = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 193, 129);
        Assert.That(noTrench.Features.Contains((byte)TileWorld.Core.TectonicFeature.Trench), Is.False);
        Assert.That(noRange.Features.Contains((byte)TileWorld.Core.TectonicFeature.Collision), Is.False);
        Assert.That(noRange.Features.Contains((byte)TileWorld.Core.TectonicFeature.CoastalRange), Is.False);
        Assert.That(noRange.Features.Contains((byte)TileWorld.Core.TectonicFeature.IslandArc), Is.False);
        Assert.That(noRange.ElevationM.Min(), Is.LessThan(-5500));
        Assert.That(active.TectonicM.Max(), Is.GreaterThan(2000));
        CollectionAssert.AreEqual(noRange.PlateIds, noTrench.PlateIds);
        CollectionAssert.AreEqual(noRange.Crust, noTrench.Crust);
        Assert.That(active.ElevationM.Zip(noTrench.ElevationM, (a, b) => a <= b).All(same => same));
        Assert.That(active.ElevationM.Zip(noRange.ElevationM, (a, b) => a >= b).All(same => same));
        p.TrenchM = -1;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
        p.TrenchM = 0;
        p.OrogenyM = 7001;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
    }

    [Test]
    public void NaturalBelts_ControlsAreIndependentOfLandAndPlateLayout()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.TerrainMode = 5;
        p.TargetLandPercent = 28;
        p.Elongation = 75;
        TileWorld.Core.WorldRaster Generate() =>
            new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 121, 81);
        var natural = Generate();
        var repeat = Generate();
        CollectionAssert.AreEqual(natural.TectonicM, repeat.TectonicM);
        CollectionAssert.AreEqual(natural.Features, repeat.Features);
        p.TerrainMode = 4;
        var previous = Generate();
        p.TerrainMode = 5;
        p.BeltContinuity = 0;
        var broken = Generate();
        p.BeltContinuity = 100;
        var connected = Generate();
        Assert.That(broken.TectonicM.Count(v => Math.Abs(v) > 300),
            Is.LessThan(connected.TectonicM.Count(v => Math.Abs(v) > 300)));
        p.BeltWidth = 50;
        var narrow = Generate();
        p.BeltWidth = 150;
        var broad = Generate();
        Assert.That(narrow.TectonicM.Count(v => Math.Abs(v) > 300),
            Is.LessThan(broad.TectonicM.Count(v => Math.Abs(v) > 300)));
        p.ReliefAge = 100;
        var old = Generate();
        p.ReliefAge = 0;
        var young = Generate();
        Assert.That(old.TectonicM.Count(v => v > 1800), Is.LessThan(young.TectonicM.Count(v => v > 1800)));
        foreach (var variant in new[] { previous, broken, connected, narrow, broad, old, young })
        {
            CollectionAssert.AreEqual(natural.Crust, variant.Crust);
            CollectionAssert.AreEqual(natural.PlateIds, variant.PlateIds);
            Assert.That(natural.TectonicM.SequenceEqual(variant.TectonicM), Is.False);
        }
        p.TerrainMode = 4;
        CollectionAssert.AreEqual(previous.ElevationM, Generate().ElevationM);
    }

    [Test]
    public void Coastline_ZeroControlsReproduceThePreviousWorld()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        Assert.That(p.TerrainMode, Is.EqualTo(6));
        p.CoastDetail = p.PeninsulaReach = p.IslandDensity = 0;
        var off = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 121, 81);
        p.TerrainMode = 5;
        var previous = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 121, 81);
        CollectionAssert.AreEqual(previous.ElevationM, off.ElevationM);
        CollectionAssert.AreEqual(previous.TectonicM, off.TectonicM);
        CollectionAssert.AreEqual(previous.Rivers, off.Rivers);
        p.TerrainMode = 6;
        p.CoastDetail = -1;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
        p.CoastDetail = 0;
        p.PeninsulaReach = 101;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
        p.PeninsulaReach = 0;
        p.IslandDensity = 101;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
    }

    [TestCase(100, 0, 0)]
    [TestCase(0, 100, 0)]
    [TestCase(0, 0, 100)]
    [TestCase(100, 100, 100)]
    public void Coastline_ControlsReshapeShoresWithoutMovingPlatesOrChangingLandTarget(
        int detail, int reach, int density)
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.PlateActivity = 0;
        p.TargetLandPercent = 28;
        p.Elongation = 75;
        p.CoastDetail = detail;
        p.PeninsulaReach = reach;
        p.IslandDensity = density;
        var coast = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 241, 161);
        p.TerrainMode = 5;
        var original = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 241, 161);
        CollectionAssert.AreEqual(original.Crust, coast.Crust);
        CollectionAssert.AreEqual(original.PlateIds, coast.PlateIds);
        Assert.That(coast.TectonicM.All(d => d == 0));
        Assert.That(100.0 * coast.ElevationM.Count(z => z > 0) / (240 * 160), Is.EqualTo(28).Within(0.6));
        int added = 0, removed = 0;
        for (int x = 0; x < coast.Width; x++)
        for (int y = 0; y < coast.Height; y++)
        {
            int i = TileWorld.Core.MathUtility.MapIndex(x, y, coast.Height);
            float z = coast.ElevationM[i], old = original.ElevationM[i];
            if (z > 0 && old <= 0) added++;
            if (z <= 0 && old > 0) removed++;
            if (x * 15 <= p.OceanBandKm || y * 15 <= p.OceanBandKm ||
                p.WidthKm - x * 15 <= p.OceanBandKm || p.HeightKm - y * 15 <= p.OceanBandKm)
                Assert.That(z, Is.EqualTo(-4500));
            if (coast.Crust[i] == 255) Assert.That(z, Is.EqualTo(old));
        }
        Assert.That(added, Is.GreaterThan(20));
        Assert.That(removed, Is.GreaterThan(20));
    }

    [Test]
    public void Hydrology_EnclosedBasinFillsToItsSpillAndFlowsOut()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.WidthKm = p.HeightKm = 600;
        p.ErosionStrength = p.HeadwaterKm = 0;
        int At(int x, int y) => TileWorld.Core.MathUtility.MapIndex(x, y, 7);
        var bed = Enumerable.Repeat(-5f, 49).ToArray();
        for (int x = 1; x < 6; x++)
        for (int y = 1; y < 6; y++)
            bed[At(x,y)] = x == 1 || x == 5 || y == 1 || y == 5 ? 50 : 8;
        bed[At(3,3)] = -12;
        int spill = At(5,3);
        bed[spill] = 20;
        var water = new TileWorld.Core.WorldHydrology(p, 7, 7, bed);
        CollectionAssert.AreEqual(bed, water.BedM);
        Assert.That(water.LakeCount, Is.EqualTo(1));
        Assert.That(water.LakeAreaKm2, Is.EqualTo(90000));
        for (int x = 2; x <= 4; x++)
        for (int y = 2; y <= 4; y++)
        {
            int i = At(x,y);
            Assert.That(water.LakeDepthM[i] + bed[i], Is.EqualTo(20));
            Assert.That(water.Rivers[i], Is.Zero);
            int steps = 0;
            while (i >= 0 && i != spill && ++steps < 50) i = water.Receiver[i];
            Assert.That(i, Is.EqualTo(spill));
        }
        Assert.That(water.CatchmentKm2[spill], Is.GreaterThanOrEqualTo(100000));
        Assert.That(water.Rivers[spill], Is.Positive);
        Assert.That(water.CatchmentKm2[water.Receiver[spill]], Is.Zero);
        p.MinLakeKm2 = 90001;
        var filtered = new TileWorld.Core.WorldHydrology(p, 7, 7, bed);
        Assert.That(filtered.LakeCount, Is.Zero);
        CollectionAssert.AreEqual(water.CatchmentKm2, filtered.CatchmentKm2);
        bed[spill] = -1;
        bed[At(4,3)] = -1;
        var open = new TileWorld.Core.WorldHydrology(p, 7, 7, bed);
        Assert.That(open.CatchmentKm2[At(3,3)], Is.Zero);
        Assert.That(open.LakeCount, Is.Zero);
    }

    [TestCase(2124, 145, 97)]
    [TestCase(9876, 97, 145)]
    public void Hydrology_IncisionAndDrainageAreDeterministicAndReachSea(int seed, int width, int height)
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.Seed = seed;
        p.WidthKm = (width - 1) * 20;
        p.HeightKm = (height - 1) * 20;
        var field = new TileWorld.Core.WorldField(p);
        var map = new TileWorld.Core.WorldRaster(field, width, height, hydrology: true);
        var water = map.Hydrology;
        var repeat = new TileWorld.Core.WorldHydrology(p, width, height, map.ElevationM);
        CollectionAssert.AreEqual(water.LakeDepthM, repeat.LakeDepthM);
        CollectionAssert.AreEqual(water.BedM, repeat.BedM);
        CollectionAssert.AreEqual(water.Rivers, repeat.Rivers);
        Assert.That(water.LakeCount, Is.Positive);
        Assert.That(water.ChannelKm, Is.Positive);
        Assert.That(water.BedM.Where((z,i) => map.ElevationM[i] - z > 10).Any());
        for (int i = 0; i < water.BedM.Length; i++)
        {
            int j = water.Receiver[i];
            if (water.CatchmentKm2[i] == 0)
            {
                Assert.That(j, Is.EqualTo(-1));
                Assert.That(water.BedM[i], Is.EqualTo(map.ElevationM[i]));
                Assert.That(map.Rivers[i] + water.LakeDepthM[i], Is.Zero);
                continue;
            }
            Assert.That(water.BedM[i], Is.LessThanOrEqualTo(map.ElevationM[i]));
            Assert.That(j, Is.InRange(0, water.BedM.Length - 1));
            if (water.CatchmentKm2[j] > 0)
                Assert.That(water.CatchmentKm2[j], Is.GreaterThan(water.CatchmentKm2[i]));
            if (water.LakeDepthM[i] > 0) Assert.That(map.Rivers[i], Is.Zero);
            float surface = water.BedM[i] + water.LakeDepthM[i];
            double latitude = 2.0 * (i % height) / (height - 1) - 1;
            Assert.That(map.TemperatureC[i], Is.EqualTo(p.EquatorC - 40 * latitude * latitude
                - 0.0065 * Math.Max(0, surface)).Within(0.0001));
        }
        p.CatchmentKm2 = 100000;
        p.HeadwaterKm = 400;
        p.RiverWidth = 25;
        var sparse = new TileWorld.Core.WorldHydrology(p, width, height, map.ElevationM);
        Assert.That(sparse.ChannelKm, Is.LessThan(water.ChannelKm));
        CollectionAssert.AreEqual(water.BedM, sparse.BedM);
        CollectionAssert.AreEqual(water.LakeDepthM, sparse.LakeDepthM);
        CollectionAssert.AreEqual(water.CatchmentKm2, sparse.CatchmentKm2);
    }

    [Test]
    public void Hydrology_AllOceanAndInvalidParameters()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        var sea = Enumerable.Repeat(-4500f, 54).ToArray();
        var water = new TileWorld.Core.WorldHydrology(p, 6, 9, sea);
        CollectionAssert.AreEqual(sea, water.BedM);
        Assert.That(water.LakeCount, Is.Zero);
        Assert.That(water.ChannelKm, Is.Zero);
        Assert.That(water.Rivers.All(v => v == 0));
        Assert.Throws<ArgumentException>(() => new TileWorld.Core.WorldHydrology(p, 9, 9, sea));
        p.ErosionStrength = 101;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
        p.ErosionStrength = 0;
        p.MinLakeKm2 = -1;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
    }

    [Test]
    public void Ecology_MasksWaterAndKeepsSoilIndependentOfChannelDrawing()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        TileWorld.Core.WorldRaster Generate() =>
            new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 241, 161, ecology: true);
        var map = Generate();
        var eco = map.Ecology;
        Assert.That(eco.Biomes.Contains(TileWorld.Core.Biome.Lake));
        Assert.That(eco.Biomes.Contains(TileWorld.Core.Biome.Ocean));
        Assert.That(eco.Biomes.Distinct().Count(), Is.GreaterThan(6));
        Assert.That(eco.SoilMoisture.All(v => v >= 0 && v <= 100));
        for (int i = 0; i < eco.Biomes.Length; i++)
        {
            bool sea = map.Hydrology.CatchmentKm2[i] == 0;
            bool lake = map.Hydrology.LakeDepthM[i] > 0;
            if ((eco.Biomes[i] == TileWorld.Core.Biome.Ocean) != sea ||
                (eco.Biomes[i] == TileWorld.Core.Biome.Lake) != lake ||
                ((sea || lake) && eco.SoilMoisture[i] != 0))
                Assert.Fail("Invalid biome or soil on sample " + i);
        }
        p.HeadwaterKm = 400;
        p.CatchmentKm2 = 100000;
        p.RiverWidth = 25;
        var sparse = Generate();
        CollectionAssert.AreEqual(eco.Biomes, sparse.Ecology.Biomes);
        CollectionAssert.AreEqual(eco.SoilMoisture, sparse.Ecology.SoilMoisture);
        p.RiparianSupply = 0;
        var local = Generate();
        CollectionAssert.AreEqual(sparse.Hydrology.FlowM3S, local.Hydrology.FlowM3S);
        Assert.That(eco.WaterBonus.Any(v => v > 5));
        Assert.That(local.Ecology.WaterBonus.All(v => v == 0));
        Assert.That(eco.SoilMoisture.Select((v, i) =>
            Math.Abs(v - local.Ecology.SoilMoisture[i] - eco.WaterBonus[i]) <= 0.501).All(v => v));
    }

    [Test]
    public void Ecology_RetentionAndDroughtRespectActualWaterSupply()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.SoilRetention = 50;
        TileWorld.Core.WorldRaster Generate() =>
            new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 97, 145, ecology: true);
        var low = Generate();
        p.SoilRetention = 150;
        var high = Generate();
        Assert.That(high.Ecology.SoilMoisture.Average(), Is.GreaterThan(low.Ecology.SoilMoisture.Average()));
        CollectionAssert.AreEqual(low.Climate.RainfallMm, high.Climate.RainfallMm);
        CollectionAssert.AreEqual(low.Hydrology.BedM, high.Hydrology.BedM);
        p.MoistureSupply = 0;
        var dry = Generate();
        Assert.That(dry.Ecology.SoilMoisture.All(v => v == 0));
        Assert.That(dry.Ecology.Biomes.All(v => v == TileWorld.Core.Biome.Desert ||
            v == TileWorld.Core.Biome.BareRock || v == TileWorld.Core.Biome.Ocean));
        p.SoilRetention = 201;
        Assert.Throws<ArgumentOutOfRangeException>(() => Generate());
        p.SoilRetention = 100;
        p.RiparianSupply = -1;
        Assert.Throws<ArgumentOutOfRangeException>(() => Generate());
    }

    [Test]
    public void WaterBalance_LakeLosesItsOutletBeforeDryingOut()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.WidthKm = p.HeightKm = 600;
        p.ErosionStrength = p.HeadwaterKm = p.EdgeCoolingC = p.MinLakeKm2 = 0;
        int At(int x, int y) => TileWorld.Core.MathUtility.MapIndex(x, y, 7);
        var bed = Enumerable.Repeat(-5f, 49).ToArray();
        for (int x = 1; x < 6; x++)
        for (int y = 1; y < 6; y++)
            bed[At(x, y)] = x == 1 || x == 5 || y == 1 || y == 5 ? 50 : At(x, y) - 16;
        int pit = At(2, 2), spill = At(5, 3);
        bed[spill] = 20;
        TileWorld.Core.WorldHydrology Generate() =>
            new TileWorld.Core.WorldHydrology(p, 7, 7, bed, waterBalance: true);
        p.EvaporationStrength = 0;
        var wet = Generate();
        Assert.AreEqual(20, wet.LakeDepthM[pit]);
        Assert.AreEqual(0, wet.ClosedLakeCount);
        Assert.Greater(wet.FlowM3S[pit], 0);
        Assert.Greater(wet.FlowM3S[spill], wet.FlowM3S[pit]);
        p.EvaporationStrength = 100;
        var closed = Generate();
        Assert.AreEqual(1, closed.ClosedLakeCount);
        Assert.That(closed.LakeDepthM[pit], Is.GreaterThan(0).And.LessThan(20));
        Assert.Less(closed.LakeAreaKm2, wet.LakeAreaKm2);
        Assert.AreEqual(-1, closed.Receiver[pit]);
        Assert.AreEqual(0, closed.FlowM3S[pit]);
        Assert.Less(closed.CatchmentKm2[spill], wet.CatchmentKm2[spill]);
        p.MinLakeKm2 = 100000;
        var hidden = Generate();
        Assert.AreEqual(0, hidden.LakeCount);
        Assert.AreEqual(closed.OceanInflowM3S, hidden.OceanInflowM3S);
        CollectionAssert.AreEqual(closed.Receiver, hidden.Receiver);
        p.MinLakeKm2 = p.MoistureSupply = 0;
        var dry = Generate();
        Assert.AreEqual(0, dry.LakeCount);
        Assert.AreEqual(0, dry.ChannelKm);
        Assert.That(dry.FlowM3S.All(v => v == 0));
        Assert.That(dry.Rivers.All(v => v == 0));
    }

    [Test]
    public void WaterBalance_ConservesRainWithoutEvaporationAndRespondsToClimate()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.EvaporationStrength = 0;
        TileWorld.Core.WorldRaster Generate() =>
            new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 145, 97, waterBalance: true);
        var wet = Generate();
        double rain = 0;
        for (int i = 0; i < wet.ElevationM.Length; i++)
            if (wet.Hydrology.CatchmentKm2[i] > 0) rain += wet.Climate.RainfallMm[i];
        double annualFlow = rain * (p.WidthKm / 144.0) * (p.HeightKm / 96.0) * 1000 / 31557600;
        Assert.That(wet.Hydrology.OceanInflowM3S, Is.EqualTo(annualFlow).Within(0.0001));
        Assert.AreEqual(0, wet.Hydrology.ClosedLakeCount);
        p.EvaporationStrength = 150;
        var dry = Generate();
        CollectionAssert.AreEqual(wet.Hydrology.BedM, dry.Hydrology.BedM);
        Assert.That(dry.Hydrology.RunoffMm.Select((r, i) => r >= 0 && r <= dry.Climate.RainfallMm[i]).All(v => v));
        Assert.Less(dry.Hydrology.ChannelKm, wet.Hydrology.ChannelKm);
        Assert.Less(dry.Hydrology.OceanInflowM3S, wet.Hydrology.OceanInflowM3S);
        Assert.Less(dry.Hydrology.LakeAreaKm2, wet.Hydrology.LakeAreaKm2);
        var repeat = Generate();
        CollectionAssert.AreEqual(dry.Hydrology.FlowM3S, repeat.Hydrology.FlowM3S);
        CollectionAssert.AreEqual(dry.Hydrology.LakeDepthM, repeat.Hydrology.LakeDepthM);
        p.EvaporationStrength = 201;
        Assert.Throws<ArgumentOutOfRangeException>(() => Generate());
    }

    [Test]
    public void Climate_ReversingWindSwapsTheRainShadowAcrossARidge()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.WidthKm = 2400;
        p.HeightKm = 1200;
        p.EdgeCoolingC = 0;
        p.ErosionStrength = 0;
        const int width = 241, height = 121;
        int Index(int x, int y) => TileWorld.Core.MathUtility.MapIndex(x, y, height);
        var bed = new float[width * height];
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            bed[Index(x, y)] = x < 70 || x > 170 || y == 0 || y == height - 1
                ? -100 : 100 + Math.Max(0, 3000 - 200 * Math.Abs(x - 120));
        var water = new TileWorld.Core.WorldHydrology(p, width, height, bed);
        p.WindFrom = 6;
        var west = new TileWorld.Core.WorldClimate(p, water);
        p.WindFrom = 2;
        var east = new TileWorld.Core.WorldClimate(p, water);
        p.RainShadow = 0;
        var flat = new TileWorld.Core.WorldClimate(p, water);
        double Mean(float[] field, int x) => Enumerable.Range(30, 61).Average(y => field[Index(x, y)]);
        Assert.Greater(Mean(west.RainfallMm, 112), 2 * Mean(west.RainfallMm, 128));
        Assert.Greater(Mean(east.RainfallMm, 128), 2 * Mean(east.RainfallMm, 112));
        Assert.Greater(Mean(east.RainfallMm, 128), Mean(flat.RainfallMm, 128));
        Assert.Greater(Mean(west.RelativeHumidity, 95), Mean(west.RelativeHumidity, 145));
        Assert.Less(Mean(west.TemperatureC, 120), Mean(west.TemperatureC, 95) - 15);
        CollectionAssert.AreEqual(west.TemperatureC, east.TemperatureC);
    }

    [Test]
    public void Climate_RepeatableAnnualFieldsDoNotChangeDrainage()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        p.WindFrom = 3;
        var field = new TileWorld.Core.WorldField(p);
        var map = new TileWorld.Core.WorldRaster(field, 97, 65, climate: true);
        var legacy = new TileWorld.Core.WorldRaster(field, 97, 65, hydrology: true);
        Assert.IsNull(legacy.Climate);
        Assert.AreSame(map.TemperatureC, map.Climate.TemperatureC);
        CollectionAssert.AreEqual(legacy.ElevationM, map.ElevationM);
        CollectionAssert.AreEqual(legacy.Hydrology.BedM, map.Hydrology.BedM);
        CollectionAssert.AreEqual(legacy.Rivers, map.Rivers);
        var repeat = new TileWorld.Core.WorldClimate(p, map.Hydrology);
        CollectionAssert.AreEqual(map.Climate.RainfallMm, repeat.RainfallMm);
        CollectionAssert.AreEqual(map.Climate.RelativeHumidity, repeat.RelativeHumidity);
        Assert.That(repeat.RainfallMm.All(v => v >= 0 && !float.IsInfinity(v)));
        Assert.That(repeat.RainfallMm.Max() > 0);
        Assert.That(repeat.RelativeHumidity.All(v => v >= 0 && v <= 100));
        p.MoistureSupply = 0;
        var dry = new TileWorld.Core.WorldClimate(p, map.Hydrology);
        Assert.That(dry.RainfallMm.All(v => v == 0));
        Assert.That(dry.RelativeHumidity.All(v => v == 0));
        CollectionAssert.AreEqual(map.TemperatureC, dry.TemperatureC);
        p.WindFrom = 8;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldClimate(p, map.Hydrology));
    }

    [Test]
    public void IndependentWorld_ContinuousCoordinatesAndWaterBorder()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        var field = new TileWorld.Core.WorldField(p);
        var preview = new TileWorld.Core.WorldRaster(field, 97, 65);
        var fine = new TileWorld.Core.WorldRaster(field, 193, 129);
        Assert.That(preview.ElevationM.Any(v => v > 0));
        Assert.That(preview.Rivers.Any(v => v > 0));
        for (int x = 0; x < preview.Width; x++)
        for (int y = 0; y < preview.Height; y++)
        {
            int i = MathUtility.MapIndex(x, y, preview.Height);
            int j = MathUtility.MapIndex(2 * x, 2 * y, fine.Height);
            Assert.That(preview.ElevationM[i], Is.EqualTo(fine.ElevationM[j]));
            Assert.That(preview.TemperatureC[i], Is.EqualTo(fine.TemperatureC[j]));
            Assert.That(preview.PlateIds[i], Is.EqualTo(fine.PlateIds[j]));
            Assert.That(preview.Crust[i], Is.EqualTo(fine.Crust[j]));
            Assert.That(preview.Features[i], Is.EqualTo(fine.Features[j]));
            Assert.That(preview.TectonicM[i], Is.EqualTo(fine.TectonicM[j]));
            if (x == 0 || y == 0 || x == preview.Width - 1 || y == preview.Height - 1)
            {
                Assert.That(preview.ElevationM[i], Is.LessThan(0));
                Assert.That(preview.TectonicM[i], Is.Zero);
            }
            if (preview.ElevationM[i] <= 0) Assert.That(preview.Rivers[i], Is.Zero);
        }
        Assert.That(field.Sample(p.OceanBandKm, 250.25).ElevationM, Is.LessThan(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.Sample(-1, 0));
    }

    [Test]
    public void IndependentWorld_SeparateTemperatureAndDeterministicDrainage()
    {
        var p = TileWorld.Core.WorldSettings.Default;
        var a = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 73, 49);
        p.EquatorC += 3;
        var b = new TileWorld.Core.WorldRaster(new TileWorld.Core.WorldField(p), 73, 49);
        CollectionAssert.AreEqual(a.ElevationM, b.ElevationM);
        CollectionAssert.AreEqual(a.Rivers, b.Rivers);
        for (int i = 0; i < a.TemperatureC.Length; i++)
            Assert.That(b.TemperatureC[i] - a.TemperatureC[i], Is.EqualTo(3f).Within(0.00001f));
        p.WidthKm = 0;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileWorld.Core.WorldField(p));
    }

    [Test]
    public void SettingsSnapshot_ExistingSchemaTwoDefaultsNewRiverControls()
    {
        var snapshot = SaveSettings();
        var rain = snapshot.Nodes[snapshot.Roots[4]];
        rain.Json = System.Text.RegularExpressions.Regex.Replace(rain.Json,
            ",\\\"(MIN_HEADWATER_LENGTH|FLOW_CONVERGENCE)\\\":[^,}]+", "");
        Assert.That(rain.Json, Does.Not.Contain("MIN_HEADWATER_LENGTH"));
        using (var restored = WorldSettingsSnapshot.Restore(snapshot))
        {
            Assert.That(((RainParameter)restored.Roots[4]).MIN_HEADWATER_LENGTH, Is.EqualTo(8f));
            Assert.That(((RainParameter)restored.Roots[4]).FLOW_CONVERGENCE, Is.EqualTo(0.6f));
        }
    }

}
