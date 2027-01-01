using System;
using System.Collections.Generic;
using System.Threading;

namespace TileWorld.Core
{
    public sealed class WorldWatersheds
    {
        // Last land/lake sample before the sea, or the terminal sink. Ocean = -1.
        public readonly int[] Outlet;
        // Dominant headwater reaching each sample, including hidden links. No river = -1.
        public readonly int[] Source;
        // Only visible channel centres have a nonzero order and length.
        public readonly byte[] StreamOrder;
        public readonly float[] LengthKm;

        internal WorldWatersheds(WorldHydrology water, List<int> downstreamFirst, bool[] visible,
            CancellationToken token)
        {
            int count = water.Receiver.Length;
            Outlet = FindOutlets(water, downstreamFirst, token);
            Source = new int[count];
            Array.Fill(Source, -1);
            StreamOrder = new byte[count];
            LengthKm = new float[count];
            var tied = new bool[count];

            // Accumulate by source. Once two branches meet, only the longer one
            // grows further. Lake routing connects reaches without adding length.
            for (int k = count - 1; k >= 0; k--)
            {
                if ((k & 8191) == 0) token.ThrowIfCancellationRequested();
                int i = downstreamFirst[k], next = water.Receiver[i];
                bool channel = visible[i] && water.LakeDepthM[i] == 0;
                if (tied[i]) StreamOrder[i]++;
                if (channel)
                {
                    if (Source[i] < 0)
                    {
                        Source[i] = i;
                        StreamOrder[i] = 1;
                    }
                    LengthKm[Source[i]] += (float)water.Distance(i, next);
                }

                if (Source[i] >= 0 && next >= 0 && water.CatchmentKm2[next] > 0)
                {
                    int candidate = Source[i], best = Source[next];
                    if (best < 0 || LengthKm[candidate] > LengthKm[best] ||
                        (LengthKm[candidate] == LengthKm[best] && candidate < best))
                        Source[next] = candidate;

                    // Strahler increments once if at least two arrivals share
                    // the highest order, independent of their processing order.
                    if (StreamOrder[i] > StreamOrder[next])
                    {
                        StreamOrder[next] = StreamOrder[i];
                        tied[next] = false;
                    }
                    else if (StreamOrder[i] == StreamOrder[next]) tied[next] = true;
                }
                if (!channel) StreamOrder[i] = 0;
            }

            for (int i = 0; i < count; i++)
                if (StreamOrder[i] > 0) LengthKm[i] = LengthKm[Source[i]];
        }

        internal static int[] FindOutlets(WorldHydrology water, List<int> downstreamFirst, CancellationToken token)
        {
            var outlets = new int[downstreamFirst.Count];
            for (int k = 0; k < downstreamFirst.Count; k++)
            {
                if ((k & 8191) == 0) token.ThrowIfCancellationRequested();
                int i = downstreamFirst[k], next = water.Receiver[i];
                if (water.CatchmentKm2[i] == 0) outlets[i] = -1;
                else if (next < 0 || water.CatchmentKm2[next] == 0) outlets[i] = i;
                else outlets[i] = outlets[next];
            }
            return outlets;
        }
    }
}
