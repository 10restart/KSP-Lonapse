// The rules of a Director Mode scene: when its lines start, who may talk through whom, and what a line may hold.
using System;
using Lonapse;

static class SceneTimingTests
{
    static bool Same(float[] a, params float[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (Math.Abs(a[i] - b[i]) > 1e-4f) return false;
        return true;
    }

    static CueTime Cue(string mouth, CueStart start, float delay, float length, bool cut = false)
    {
        return new CueTime { mouth = mouth, start = start, delay = delay, length = length, cut = cut };
    }

    public static void Run(Action<bool, string, string> ok)
    {
        CueStart key = CueStart.Key, after = CueStart.After, with = CueStart.With;
        Action<string, float[], float[]> times = (name, got, want) =>
            ok(Same(got, want), "scene: " + name, string.Join(" ", Array.ConvertAll(got, x => x.ToString())));

        var starts = new[] { key, with, after, key, after, key };
        ok(SceneTiming.BlockEnd(starts, 0) == 3 && SceneTiming.BlockEnd(starts, 3) == 5 && SceneTiming.BlockEnd(starts, 5) == 6,
           "scene: a block ends at the next key line or at the end", "");
        ok(SceneTiming.BlockStart(starts, 2) == 0 && SceneTiming.BlockStart(starts, 3) == 3 && SceneTiming.BlockStart(new[] { after, with }, 1) == 0,
           "scene: a line finds the start of its block", "");

        times("one after another, with the silence between them", SceneTiming.Times(new[] { Cue("a", key, 9f, 4f), Cue("b", after, 0.5f, 2f), Cue("a", after, 0f, 1f) }), new[] { 0f, 4.5f, 6.5f });
        times("after waits for the longest line and not only for the last one",
              SceneTiming.Times(new[] { Cue("a", key, 0f, 5f), Cue("b", with, 1f, 1f), Cue("mc", after, 0f, 1f) }), new[] { 0f, 1f, 5f });
        times("after an interruption the wait is for the one who interrupts",
              SceneTiming.Times(new[] { Cue("a", key, 0f, 5f), Cue("b", with, 1f, 2f, true), Cue("mc", after, 0f, 1f) }), new[] { 0f, 1f, 3f });
        times("nobody talks through their own line", SceneTiming.Times(new[] { Cue("a", key, 0f, 5f), Cue("a", with, 1f, 2f) }), new[] { 0f, 5f });
        times("a negative wait never overlaps", SceneTiming.Times(new[] { Cue("a", key, 0f, 5f), Cue("b", after, -3f, 2f) }), new[] { 0f, 5f });
        times("a line without a sound doesn't stop the rest", SceneTiming.Times(new[] { Cue("a", key, 0f, 0f), Cue("b", after, 0.3f, 2f) }), new[] { 0f, 0.3f });

        ok(new SceneLine { emotion = "scared" }.Sounds == "scared" && new SceneLine { emotion = "worried" }.Sounds == "tense" && new SceneLine { emotion = "happy" }.Sounds == "calm"
           && new SceneLine { emotion = "happy", voice = "sad" }.Sounds == "sad", "scene: the voice goes along with the emotion until the writer picks one", "");
        ok(SceneLine.Filter("a // b {c}\n|d") == "a / b c d" && SceneLine.Filter(new string('x', 999)).Length == SceneLine.MaxText, "scene: a text can't break the scene file", SceneLine.Filter("a // b {c}\n|d"));
        var odd = new SceneLine { speaker = "dog", emotion = "purple", voice = "x", mood = "y", key = "", delay = float.NaN, shake = 7f, text = null, kerbal = null };
        odd.Normalise();
        ok(odd.speaker == SceneLine.Control && odd.emotion == "" && odd.voice == "auto" && odd.mood == "happy" && odd.key == "None" && odd.delay == 0f && odd.shake == 1f && odd.text == "",
           "scene: values that make no sense become normal ones", "");

        var s = new SceneScript();
        SceneLine a = new SceneLine(), b = new SceneLine();
        s.lines.Add(a); s.lines.Add(b);
        ok(s.Move(b, -1) && s.lines[0] == b && s.version == 1 && !s.Move(b, -1) && !s.Move(a, 1) && s.version == 1, "scene: a line moves, but not out of the scene", "");
        ok(SceneScript.FolderFor("../Mun: landing!", f => f == "Scene Mun landing") == "Scene Mun landing 2" && SceneScript.FolderFor("***", f => false) == "Scene",
           "scene: a title gives a safe folder name that is free", SceneScript.FolderFor("../Mun: landing!", f => false));
    }
}
