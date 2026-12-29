using System;
using System.Reflection;
using Lonapse;

namespace UnityEngine { public class MonoBehaviour { } }

public static class CabinPanTests
{
    static readonly MethodInfo Filter = typeof(PanDsp).GetMethod("OnAudioFilterRead", BindingFlags.NonPublic | BindingFlags.Instance);
    static void Require(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS  " + name);
    }
    static CabinPan At(float x, float y, float z) { return CabinPan.At(x, y, z, 0.65f, 0.4f, 20f, 6f); }
    static bool Near(float a, float b) { return Math.Abs(a - b) < 0.002f; }
    static float[] Tone(int frames, int channels, double hz)
    {
        float[] d = new float[frames * channels];
        for (int i = 0; i < frames; i++)
            for (int ch = 0; ch < channels; ch++) d[i * channels + ch] = 0.5f * (float)Math.Cos(2 * Math.PI * hz * i / 48000.0);
        return d;
    }
    // loudness of one channel in the second half
    static double Rms(float[] d, int channels, int ch)
    {
        double sum = 0; int n = 0;
        for (int i = d.Length / channels / 2; i < d.Length / channels; i++) { double v = d[i * channels + ch]; sum += v * v; n++; }
        return Math.Sqrt(sum / n);
    }
    static float[] Run(PanDsp dsp, float[] d, int channels) { Filter.Invoke(dsp, new object[] { d, channels }); return d; }

    public static int Main()
    {
        CabinPan r = At(1f, 0f, 0f), l = At(-1f, 0f, 0f);
        Require(Near(r.right, 1f) && Near(r.left, 0.35f) && r.far == 0f, "somebody at your right is softer in the left ear");
        Require(Near(l.left, r.right) && Near(l.right, r.left), "left and right are mirrored");
        CabinPan f = At(0f, 0f, 1f), b = At(0f, 0f, -1f);
        Require(Near(f.left, 1f) && Near(f.right, 1f) && Near(b.left, 1f) && Near(b.right, 1f), "straight in front and behind is the middle");

        CabinPan far = At(20f, 0f, 0f), further = At(500f, 0f, 0f);
        Require(Near(far.right, MixMath.DbToLin(-6f)) && Near(far.left / far.right, 0.6f), "far away is softer and less to one side");
        Require(Near(far.left, further.left) && Near(far.right, further.right) && further.far == 1f, "a voice never drops below the far level");
        float last = 2f;
        for (float d = 0.5f; d < 40f; d += 0.25f)
        {
            float g = At(0f, 0f, d).left;
            if (g > last + 1e-6f) throw new Exception("louder further away at " + d);
            last = g;
        }
        Require(true, "a voice never gets louder further away");
        CabinPan head = At(0.05f, 0f, 0f), bad = At(float.NaN, 0f, 0f);
        Require(head.left == 1f && head.right == 1f && bad.left == 1f && bad.right == 1f, "inside your own head and without a position is the middle");
        Require(Math.Abs(At(0.399f, 0f, 0f).left - At(0.401f, 0f, 0f).left) < 0.01f && Math.Abs(At(0.099f, 0f, 0f).left - At(0.101f, 0f, 0f).left) < 0.01f,
                "no jump where a voice moves to the middle");

        Require(CabinPan.CutCoefficient(0f, 1500f, 48000f) == 1f && CabinPan.CutCoefficient(1f, 1500f, 48000f) < 0.2f, "the high cut is only there with distance");

        var dsp = new PanDsp();
        float[] plain = Tone(256, 2, 440), copy = (float[])plain.Clone();
        Run(dsp, plain, 2);
        bool same = true;
        for (int i = 0; i < plain.Length; i++) same &= plain[i] == copy[i];
        Require(same, "a voice in the middle passes unchanged");

        dsp.Set(0.35f, 1f, 1f, true);
        float[] first = Run(dsp, Tone(256, 2, 440), 2);
        Require(Near(first[0], 0.5f * 0.35f) && Near(first[1], 0.5f), "a new line starts at its place at once");

        dsp.Set(1f, 0.35f, 1f, false);
        float[] glide = Run(dsp, Tone(24000, 2, 0), 2);
        float step = 0f;
        for (int i = 2; i < glide.Length; i++) step = Math.Max(step, Math.Abs(glide[i] - glide[i - 2]));
        Require(step < 0.001f && Near(glide[glide.Length - 2], 0.5f) && Near(glide[glide.Length - 1], 0.175f), "turning your head glides without a click");

        float a = CabinPan.CutCoefficient(1f, 1500f, 48000f);
        var dull = new PanDsp(); dull.Set(1f, 1f, a, true);
        double low = Rms(Run(dull, Tone(48000, 2, 300), 2), 2, 0);
        dull = new PanDsp(); dull.Set(1f, 1f, a, true);
        double high = Rms(Run(dull, Tone(48000, 2, 5000), 2), 2, 0);
        Require(low > 0.33 && high < 0.13, "far away the highs go and the lows stay");

        var six = new PanDsp(); six.Set(0f, 1f, 1f, true);
        float[] s = Run(six, Tone(64, 6, 0), 6);
        Require(s[0] == 0f && Near(s[1], 0.5f) && Near(s[2], 0.25f) && s[4] == 0f && Near(s[5], 0.5f), "surround keeps left on the left");
        var mono = new PanDsp(); mono.Set(0.35f, 1f, 1f, true);
        Require(Near(Run(mono, Tone(64, 1, 0), 1)[0], 0.5f * 0.675f), "mono output gets the average of both ears");
        return 0;
    }
}
