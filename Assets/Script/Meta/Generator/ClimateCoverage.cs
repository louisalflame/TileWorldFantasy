using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Rank the existing signals within elevation bands. Quotas guarantee the Cartesian
// product without retrying seeds or scattering isolated replacement climate tiles.
public static class ClimateCoverage
{
    public static void ValidateCapacity(int width, int height, BiomeDistribution table, TerrainParameter terrain = null)
    {
        int count = GenerationValidation.CellCount(width, height);
        if (terrain != null) GenerationValidation.Terrain(terrain);
        new BasicBiomeIdentifier(table);
        Centers(table.HeightRange, table.HeightVariety);
        Centers(table.TemperatureRange, table.TemperatureVariety);
        Centers(table.HumidityRange, table.HumidityVariety);
        long combinations = (long)table.HeightVariety * table.TemperatureVariety * table.HumidityVariety;
        // Boundary cells stay ocean; the interior alone must accommodate every combination.
        if (count < combinations || (long)EditableAxisCount(width, terrain) * EditableAxisCount(height, terrain) < combinations)
            throw new ArgumentException("地圖內部格數不足以容納全部氣候組合（需要至少 " + combinations + " 格）；請增加長寬。");
    }

    public static IEnumerator Apply(int width, int height, float[] elevation, float[] humidity,
        float[] temperature, BiomeDistribution table, TerrainParameter terrain = null)
    {
        ValidateCapacity(width, height, table, terrain);
        int count = GenerationValidation.CellCount(width, height);
        foreach (var map in new[] { elevation, humidity, temperature })
        {
            GenerationValidation.Map(map, count, "climate map");
            foreach (float value in map) GenerationValidation.UnitValue(value, "climate map");
        }
        var classifier = new BasicBiomeIdentifier(table);
        Centers(table.HeightRange, table.HeightVariety);
        double heightTotal = 0;
        for (int h = 0; h < table.HeightVariety; h++) heightTotal += table.HeightRange[h];
        double heightCumulative = 0;
        float[] temperatures = Centers(table.TemperatureRange, table.TemperatureVariety);
        float[] humidities = Centers(table.HumidityRange, table.HumidityVariety);
        var interior = new List<int>();
        for (int x = 1; x < width - 1; x++)
        for (int y = 1; y < height - 1; y++)
            if (Editable(x, width, terrain) && Editable(y, height, terrain)) interior.Add(MathUtility.MapIndex(x, y, height));
        Sort(interior, elevation);
        // Keep the natural height histogram wherever quotas already fit. Moving
        // cumulative cuts preserves elevation ordering; only displaced values change.
        int quota = checked(table.HumidityVariety * table.TemperatureVariety);
        int cursor = 0;
        for (int h = 0; h < table.HeightVariety; h++)
        {
            int naturalEnd = cursor;
            while (naturalEnd < interior.Count && classifier.GetHeightVarietyIndex(elevation[interior[naturalEnd]]) <= h) naturalEnd++;
            int end = Mathf.Clamp(naturalEnd, cursor + quota, interior.Count - (table.HeightVariety - h - 1) * quota);
            float low = h == 0 ? 0f : NextFloat((float)(heightCumulative / heightTotal));
            heightCumulative += table.HeightRange[h];
            float high = (float)(heightCumulative / heightTotal);
            for (; cursor < end; cursor++)
            {
                int i = interior[cursor];
                if (classifier.GetHeightVarietyIndex(elevation[i]) != h) elevation[i] = Mathf.Clamp(elevation[i], low, high);
            }
        }
        yield return null;
        var bands = new List<int>[table.HeightVariety];
        for (int h = 0; h < bands.Length; h++) bands[h] = new List<int>();
        for (int i = 0; i < count; i++) bands[classifier.GetHeightVarietyIndex(elevation[i])].Add(i);
        foreach (var band in bands)
        {
            Sort(band, temperature);
            int[] temperatureCounts = Quotas(band.Count, table.TemperatureRange, table.TemperatureVariety, table.HumidityVariety);
            cursor = 0;
            for (int t = 0; t < table.TemperatureVariety; t++)
            {
                var group = band.GetRange(cursor, temperatureCounts[t]);
                cursor += group.Count;
                Sort(group, humidity);
                int[] humidityCounts = Quotas(group.Count, table.HumidityRange, table.HumidityVariety, 1);
                int offset = 0;
                for (int h = 0; h < table.HumidityVariety; h++)
                for (int j = 0; j < humidityCounts[h]; j++)
                {
                    int i = group[offset++];
                    temperature[i] = temperatures[t];
                    humidity[i] = humidities[h];
                }
            }
            yield return null;
        }
    }

    private static bool Editable(int coordinate, int length, TerrainParameter terrain)
    {
        if (coordinate == 0 || coordinate == length - 1) return false;
        if (terrain == null) return true;
        float position = (float)coordinate / (length - 1) * terrain.WORLD_SCALE;
        return Mathf.Min(position, terrain.WORLD_SCALE - position) > terrain.OCEAN_BORDER_WIDTH;
    }

    private static int EditableAxisCount(int length, TerrainParameter terrain)
    {
        int count = 0;
        for (int i = 1; i < length - 1; i++) if (Editable(i, length, terrain)) count++;
        return count;
    }

    private static float NextFloat(float value)
    {
        int bits = BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
        return BitConverter.ToSingle(BitConverter.GetBytes(bits + 1), 0);
    }

    private static void Sort(List<int> cells, float[] signal)
    {
        cells.Sort((a, b) => { int c = signal[a].CompareTo(signal[b]); return c != 0 ? c : a.CompareTo(b); });
    }

    private static int[] Quotas(int count, int[] weights, int varieties, int minimum)
    {
        var result = new int[varieties];
        long total = 0;
        for (int i = 0; i < varieties; i++) total += weights[i];
        int remaining = count - minimum * varieties;
        long cumulative = 0;
        int assigned = 0;
        for (int i = 0; i < varieties; i++)
        {
            cumulative += weights[i];
            int end = (int)(remaining * cumulative / total);
            result[i] = minimum + end - assigned;
            assigned = end;
        }
        return result;
    }

    private static float[] Centers(int[] weights, int count)
    {
        long total = 0;
        for (int i = 0; i < count; i++)
        {
            if (weights[i] <= 0) throw new ArgumentException("保證全部氣候組合時，每個分類權重都必須大於零。");
            total += weights[i];
        }
        var result = new float[count];
        long cumulative = 0;
        for (int i = 0; i < count; i++)
        {
            result[i] = (float)((cumulative + weights[i] * 0.5) / total);
            cumulative += weights[i];
            // Extremely uneven integer weights can collapse a float interval.
            if (i > 0 && result[i] <= (float)((double)(cumulative - weights[i]) / total))
                throw new ArgumentException("分類權重差距過大，無法用浮點數表示完整氣候分類。");
        }
        return result;
    }
}
