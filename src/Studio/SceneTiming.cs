// When the cues of a scene start. A cue waits for the key of the player, or it starts from the cue before it. The cues from one
// key to the next are a block. Pure rules, so a timeline can use the same times later.
using System.Collections.Generic;

namespace Lonapse
{
    /// <summary>Key waits for the player. After counts from the end of the cue before it, With from its start.</summary>
    public enum CueStart { Key, After, With }

    public static class SceneTiming
    {
        /// <summary>The first cue of the block that holds this cue. The first cue of a scene always starts a block.</summary>
        public static int BlockStart(IList<CueStart> starts, int cue)
        {
            int i = cue;
            while (i > 0 && starts[i] != CueStart.Key) i--;
            return i;
        }

        /// <summary>The first cue of the next block, or the number of cues when this is the last one.</summary>
        public static int BlockEnd(IList<CueStart> starts, int cue)
        {
            int i = cue + 1;
            while (i < starts.Count && starts[i] != CueStart.Key) i++;
            return i;
        }

        /// <summary>
        /// Seconds from the start of the playback to the start of each cue, from first to the end of its block. The first one
        /// starts at once, also when it is in the middle of a block. A negative offset overlaps, but no cue starts before 0.
        /// </summary>
        public static float[] Times(IList<CueStart> starts, IList<float> offsets, IList<float> lengths, int first)
        {
            var t = new float[BlockEnd(starts, first) - first];
            for (int i = 1; i < t.Length; i++)
            {
                int cue = first + i;
                float from = t[i - 1] + (starts[cue] == CueStart.After ? lengths[cue - 1] : 0f);
                t[i] = System.Math.Max(0f, from + offsets[cue]);
            }
            return t;
        }
    }
}
