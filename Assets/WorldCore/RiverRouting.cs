using System;
using System.Collections;
using System.Collections.Generic;
using MathUtility = TileWorld.Core.MathUtility;

public sealed class RiverDrainage
{
    public int[] Receiver;
    public double[] Discharge;
    public float[] FilledHeight;
    public float[] ChannelWidth;
    public bool[] VisibleChannel;
    internal List<int> FloodOrder;
}

public sealed class RiverRouting
{
    public struct Settings
    {
        public float MIN_CATCHMENT, MIN_HEADWATER_LENGTH, FLOW_CONVERGENCE;
        public float WIDTH_SCALE, MAX_WIDTH, SLOPE_NARROWING;
    }

    public RiverDrainage Drainage { get; private set; }
    public float[] Surface { get; private set; }

    // Hosts validate dimensions, normalized heights and settings before starting the job.
    public IEnumerator Run(int width, int height, float[] heightMap, Settings para, float seaLevel)
        => RunCore(width, height, heightMap, para, seaLevel, false, false);

    // The metre-based pass floods from the map boundary only. Low inland
    // basins must spill over their rim, even when their floor is below zero.
    internal IEnumerator RunMetres(int width, int height, float[] bed, Settings para, bool flowOnly)
        => RunCore(width, height, bed, para, 0, true, flowOnly);

    private IEnumerator RunCore(int width, int height, float[] heightMap, Settings para,
        float seaLevel, bool metres, bool flowOnly)
    {
        int count = checked(width * height);
        var filled = new float[count];
        var receiver = new int[count];
        var visited = new bool[count];
        var order = new List<int>(count);
        var rank = new int[count];
        var heap = new FloodQueue(filled);
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
        {
            int i = MathUtility.MapIndex(x, y, height);
            receiver[i] = -1;
            if (x == 0 || y == 0 || x == width - 1 || y == height - 1 || (!metres && heightMap[i] <= seaLevel))
            {
                visited[i] = true;
                filled[i] = heightMap[i];
                heap.Push(i);
            }
        }
        // Priority flood fills only a routing surface. Original terrain stays intact;
        // depressions drain via their lowest spillway rather than terminating a river.
        while (heap.Count > 0)
        {
            int i = heap.Pop();
            rank[i] = order.Count;
            order.Add(i);
            int x = i / height, y = i % height;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                int nx = x + dx, ny = y + dy;
                if ((dx == 0 && dy == 0) || nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                int n = MathUtility.MapIndex(nx, ny, height);
                if (visited[n]) continue;
                visited[n] = true;
                filled[n] = Math.Max(heightMap[n], filled[i]);
                receiver[n] = i;
                heap.Push(n);
            }
            if (order.Count % 2048 == 0) yield return null;
        }
        var discharge = new double[count];
        for (int i = 0; i < count; i++)
        {
            if (metres && filled[i] < 0) filled[i] = 0;
            discharge[i] = filled[i] > seaLevel ? 1.0 : 0.0;
        }
        // Upstream first: downstream cells already include neighbouring tributaries.
        // Prefer existing streams among comparable slopes instead of parallel D8 stripes.
        for (int k = count - 1; k >= 0; k--)
        {
            int i = order[k];
            if (filled[i] <= seaLevel) { receiver[i] = -1; continue; }
            int x = i / height, y = i % height;
            float steepest = 0f;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                int nx = x + dx, ny = y + dy;
                if ((dx == 0 && dy == 0) || nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                int n = MathUtility.MapIndex(nx, ny, height);
                if (rank[n] >= rank[i]) continue;
                float slope = (filled[i] - filled[n]) / (dx != 0 && dy != 0 ? 1.41421356f : 1f);
                steepest = Math.Max(steepest, slope);
            }
            if (steepest > 0f)
            {
                double best = double.NegativeInfinity;
                uint tie = 0;
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = x + dx, ny = y + dy;
                    if ((dx == 0 && dy == 0) || nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                    int n = MathUtility.MapIndex(nx, ny, height);
                    if (rank[n] >= rank[i]) continue;
                    float slope = (filled[i] - filled[n]) / (dx != 0 && dy != 0 ? 1.41421356f : 1f);
                    // Attraction resolves comparable slopes, never uphill shortcuts.
                    if (slope <= 0f || slope < steepest * (1f - 0.5f * para.FLOW_CONVERGENCE)) continue;
                    double score = slope / steepest + para.FLOW_CONVERGENCE * Math.Log(1.0 + discharge[n]);
                    uint candidateTie = TieBreak(n);
                    if (score > best || (score == best && candidateTie > tie))
                    {
                        best = score; tie = candidateTie; receiver[i] = n;
                    }
                }
            }
            // On flats retain the flood parent, always an earlier rank: no cycles.
            if (receiver[i] >= 0) discharge[receiver[i]] += discharge[i];
            if (k % 2048 == 0) yield return null;
        }
        Drainage = new RiverDrainage { Receiver = receiver, Discharge = discharge,
            FilledHeight = filled, FloodOrder = order };
        if (flowOnly) yield break;
        var draw = DrawChannels(width, height, heightMap, para, seaLevel, metres);
        while (draw.MoveNext()) yield return null;
    }

    // The annual water budget can replace uniform discharge before drawing.
    internal IEnumerator DrawChannels(int width, int height, float[] heightMap, Settings para,
        float seaLevel = 0, bool metres = true)
    {
        var receiver = Drainage.Receiver;
        var order = Drainage.FloodOrder;
        var filled = Drainage.FilledHeight;
        var discharge = Drainage.Discharge;
        int count = receiver.Length;
        var visible = new bool[count];
        var upstreamChannels = new int[count];
        for (int i = 0; i < count; i++)
            visible[i] = filled[i] > seaLevel && receiver[i] >= 0 && discharge[i] >= para.MIN_CATCHMENT;
        for (int i = 0; i < count; i++)
            if (visible[i] && receiver[i] >= 0 && visible[receiver[i]]) upstreamChannels[receiver[i]]++;
        // Follow the longest incoming stem through junctions, so a main river is
        // measured continuously from source to outlet instead of being mistaken for
        // many short pieces. Secondary stems end where they meet the dominant one.
        var mainUpstream = new int[count];
        var sourceDistance = new float[count];
        for (int i = 0; i < count; i++) mainUpstream[i] = -1;
        for (int k = count - 1; k >= 0; k--)
        {
            int i = order[k], next = receiver[i];
            if (!visible[i] || next < 0 || !visible[next]) continue;
            float length = sourceDistance[i] + (i / height != next / height && i % height != next % height ? 1.41421356f : 1f);
            if (length > sourceDistance[next] || (length == sourceDistance[next] &&
                (mainUpstream[next] < 0 || discharge[i] > discharge[mainUpstream[next]])))
            {
                sourceDistance[next] = length;
                mainUpstream[next] = i;
            }
            if (k % 2048 == 0) yield return null;
        }
        // Pruning only hides tributaries; their rainfall still reaches the trunk.
        if (para.MIN_HEADWATER_LENGTH > 0f)
        {
            var branch = new List<int>();
            for (int i = 0; i < count; i++)
            {
                if (!visible[i] || upstreamChannels[i] != 0) continue;
                branch.Clear();
                float length = 0f;
                int current = i;
                while (current >= 0 && visible[current])
                {
                    branch.Add(current);
                    int next = receiver[current];
                    if (next < 0) break;
                    length += current / height != next / height && current % height != next % height ? 1.41421356f : 1f;
                    if (!visible[next] || mainUpstream[next] != current) break;
                    current = next;
                }
                if (length < para.MIN_HEADWATER_LENGTH)
                    foreach (int cell in branch) visible[cell] = false;
                if (i % 2048 == 0) yield return null;
            }
        }
        var result = new float[count];
        var widths = new float[count];
        for (int i = 0; i < count; i++)
        {
            int downstream = receiver[i];
            if (!visible[i]) continue;
            int x = i / height, y = i % height;
            float distance = x != downstream / height && y != downstream % height ? 1.41421356f : 1f;
            var terrain = metres ? filled : heightMap;
            float slope = Math.Max(0f, terrain[i] - terrain[downstream]) / distance;
            float channelWidth = Math.Min(para.MAX_WIDTH, para.WIDTH_SCALE * (float)Math.Sqrt((float)(discharge[i] / para.MIN_CATCHMENT))
                / (float)Math.Sqrt(1f + slope * para.SLOPE_NARROWING));
            widths[i] = channelWidth;
            float value = channelWidth / para.MAX_WIDTH;
            int radius = (int)Math.Ceiling(channelWidth * 0.5f);
            for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            {
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || nx >= width || ny < 0 || ny >= height ||
                    (dx * dx + dy * dy > channelWidth * channelWidth * 0.25f && (dx != 0 || dy != 0))) continue;
                int n = MathUtility.MapIndex(nx, ny, height);
                if (filled[n] <= seaLevel) continue;
                // Do not paint a broad channel up an adjacent steep hillside.
                if (n != i && heightMap[n] > filled[i] + (metres ? 80f : 0.01f)) continue;
                result[n] = Math.Max(result[n], value);
            }
            if (i % 2048 == 0) yield return null;
        }
        Drainage.ChannelWidth = widths;
        Drainage.VisibleChannel = visible;
        Drainage.FloodOrder = null;
        Surface = result;
    }

    // Mixed tie order avoids the repeated row/column preference of array indices.
    // It is deterministic and consumes no global random state.
    private static uint TieBreak(int cell)
    {
        unchecked
        {
            uint value = (uint)cell + 0x9e3779b9u;
            value = (value ^ (value >> 16)) * 0x85ebca6bu;
            value = (value ^ (value >> 13)) * 0xc2b2ae35u;
            return value ^ (value >> 16);
        }
    }

    // Binary heap, stable on a mixed cell key. No dependency on newer framework PriorityQueue.
    internal sealed class FloodQueue
    {
        private readonly List<int> cells = new List<int>();
        private readonly float[] heights;
        public int Count { get { return cells.Count; } }
        public FloodQueue(float[] heights) { this.heights = heights; }
        private bool Before(int a, int b) { return heights[a] < heights[b] || (heights[a] == heights[b] && (TieBreak(a) < TieBreak(b) || (TieBreak(a) == TieBreak(b) && a < b))); }
        public void Push(int cell)
        {
            int i = cells.Count;
            cells.Add(cell);
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Before(cell, cells[parent])) break;
                cells[i] = cells[parent]; i = parent;
            }
            cells[i] = cell;
        }
        public int Pop()
        {
            int result = cells[0], last = cells[cells.Count - 1];
            cells.RemoveAt(cells.Count - 1);
            if (cells.Count == 0) return result;
            int i = 0;
            while (i * 2 + 1 < cells.Count)
            {
                int child = i * 2 + 1;
                if (child + 1 < cells.Count && Before(cells[child + 1], cells[child])) child++;
                if (!Before(cells[child], last)) break;
                cells[i] = cells[child]; i = child;
            }
            cells[i] = last;
            return result;
        }
    }
}
