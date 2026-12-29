// When the lines of a scene start. A line waits for the key of the player, or it starts from the lines before it. The lines from
// one key to the next are a block. Pure rules, so a timeline can use the same times later.
using System;
using System.Collections.Generic;

namespace Lonapse
{
    /// <summary>Key waits for the player. After comes when everybody is silent, With counts from the start of the line before it.</summary>
    public enum CueStart { Key, After, With }

    /// <summary>What the times depend on.</summary>
    public struct CueTime
    {
        public CueStart start;
        public float delay, length;
        public string mouth;       // who says it
        public bool cut;           // everybody else stops when it starts
    }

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
        /// Seconds from the first cue to the start of each one, never lower than the one before it. After never talks through
        /// anybody. With does, but nobody talks through their own line.
        /// </summary>
        public static float[] Times(IList<CueTime> cues)
        {
            var t = new float[cues.Count];
            var end = new float[cues.Count];
            for (int i = 0; i < t.Length; i++)
            {
                CueTime c = cues[i];
                bool with = c.start == CueStart.With;
                if (i > 0)
                {
                    t[i] = t[i - 1];
                    if (!with) for (int j = 0; j < i; j++) t[i] = Math.Max(t[i], end[j]);
                    t[i] += Math.Max(0f, c.delay);
                    for (int j = 0; j < i; j++) if (cues[j].mouth == c.mouth) t[i] = Math.Max(t[i], end[j]);
                    if (with && c.cut) for (int j = 0; j < i; j++) end[j] = Math.Min(end[j], t[i]);
                }
                end[i] = t[i] + Math.Max(0f, c.length);
            }
            return t;
        }
    }
}
