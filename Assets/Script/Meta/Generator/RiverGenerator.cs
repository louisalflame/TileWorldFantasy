using System.Collections;
using Utility;

public interface IRiverGenerator
{
    IEnumerator GenerateRiverMap(int width, int height, float[] heightMap,
        RainParameter rainParameter, IReturn<float[]> ret, float seaLevel = 0.23f);
}

public class RiverGenerator : IRiverGenerator
{
    public RiverDrainage Drainage { get; private set; }

    public IEnumerator GenerateRiverMap(int width, int height, float[] heightMap,
        RainParameter para, IReturn<float[]> ret, float seaLevel = 0.23f)
    {
        int count = GenerationValidation.CellCount(width, height);
        GenerationValidation.Map(heightMap, count, "heightMap");
        GenerationValidation.Rain(para);
        GenerationValidation.UnitValue(seaLevel, "sea level");
        foreach (float value in heightMap) GenerationValidation.UnitValue(value, "heightMap");
        var routing = new RiverRouting();
        var steps = routing.Run(width, height, heightMap, new RiverRouting.Settings
        {
            MIN_CATCHMENT = para.MIN_CATCHMENT,
            MIN_HEADWATER_LENGTH = para.MIN_HEADWATER_LENGTH,
            FLOW_CONVERGENCE = para.FLOW_CONVERGENCE,
            WIDTH_SCALE = para.WIDTH_SCALE,
            MAX_WIDTH = para.MAX_WIDTH,
            SLOPE_NARROWING = para.SLOPE_NARROWING
        }, seaLevel);
        while (steps.MoveNext()) yield return steps.Current;
        Drainage = routing.Drainage;
        ret.Accept(routing.Surface);
    }
}
