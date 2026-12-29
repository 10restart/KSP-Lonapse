// When the cues of a Director Mode scene start: blocks, overlap and starting in the middle of a block.
using System;
using Lonapse;

class SceneTimingTests
{
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        Console.WriteLine("PASS  " + message);
    }

    static bool Same(float[] a, params float[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (Math.Abs(a[i] - b[i]) > 1e-4f) return false;
        return true;
    }

    static void Main()
    {
        CueStart key = CueStart.Key, after = CueStart.After, with = CueStart.With;
        var starts = new[] { key, with, after, key, after, key };
        var offsets = new[] { 0f, 1f, -0.5f, 0f, -9f, 0f };
        var lengths = new[] { 4f, 2f, 3f, 5f, 1f, 2f };

        Check(SceneTiming.BlockEnd(starts, 0) == 3 && SceneTiming.BlockEnd(starts, 3) == 5 && SceneTiming.BlockEnd(starts, 5) == 6,
              "a block ends at the next key cue or at the end of the scene");
        Check(SceneTiming.BlockStart(starts, 2) == 0 && SceneTiming.BlockStart(starts, 3) == 3 && SceneTiming.BlockStart(starts, 4) == 3,
              "a cue finds the start of its block");
        Check(Same(SceneTiming.Times(starts, offsets, lengths, 0), 0f, 1f, 2.5f), "with counts from the start and after from the end, and a negative offset overlaps");
        Check(Same(SceneTiming.Times(starts, offsets, lengths, 1), 0f, 1.5f), "playing from the middle of a block starts at once and keeps the rest in step");
        Check(Same(SceneTiming.Times(starts, offsets, lengths, 3), 0f, 0f), "a big negative offset doesn't start before the block");
        Check(Same(SceneTiming.Times(starts, offsets, lengths, 5), 0f), "the last block has one cue");
        var odd = new[] { after, with };
        Check(SceneTiming.BlockStart(odd, 1) == 0 && Same(SceneTiming.Times(odd, new[] { 3f, 0f }, new[] { 1f, 1f }, 0), 0f, 0f),
              "the first cue of a scene starts a block, whatever it says");
    }
}
