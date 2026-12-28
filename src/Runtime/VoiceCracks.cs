// Finds the places where a voice breaks: in the middle of a vowel the pitch is lost or jumps, while it stays loud.
// Piper says a line a bit differently every time, so a line with a break can simply be said again. Pure C#, for the offline tests.
// The pitch comes from the pYIN method (Mauch and Dixon, 2014): every step gives a few possible pitches, and the most likely path
// through all of them is the voice.
using System;

namespace Lonapse
{
    public static class VoiceCracks
    {
        const double Hop = 0.005, Window = 0.032;            // s
        const double Lowest = 80, Highest = 700;             // Hz, the pitch of the voices before the mod raises them
        const double Loud = 0.3;                             // of the loud parts of the line
        const int Shortest = 2, Longest = 10, Around = 3;    // steps of Hop
        const int PerOctave = 120, Reach = 10;               // pitches, and how many of them the voice can move in one step
        const double Switch = 0.01;                          // the chance that a tone starts or stops from one step to the next
        const int Limits = 100;

        static readonly int Pitches = (int)Math.Floor(PerOctave * Math.Log(Highest / Lowest, 2)) + 1;

        /// <summary>The number of breaks in a line as Piper made it.</summary>
        public static int Count(float[] x, int rate)
        {
            if (x == null || rate < 8000) return 0;
            // half the samples are enough for the pitch
            int half = rate >= 16000 ? 2 : 1, len = x.Length / half;
            double r = (double)rate / half;
            int w = (int)(Window * r), low = (int)(r / Highest), high = (int)Math.Ceiling(r / Lowest), n = (int)(len / (Hop * r));
            if (n < 10) return 0;
            var y = new float[w + len + w + high + 2];   // quiet at both ends, so every step has a full window
            for (int i = 0; i < len; i++) y[w + i] = half == 2 ? (x[2 * i] + x[2 * i + 1]) * 0.5f : x[i];

            var level = new double[n];
            var seen = new double[n][];
            var d = new double[high + 2];
            for (int k = 0; k < n; k++)
            {
                int at = w + (int)(k * Hop * r);
                for (int i = at - w; i < at; i++) level[k] += y[i] * y[i];   // the same piece as the pitch, or a stop counts as loud
                level[k] = Math.Sqrt(level[k] / w);
                seen[k] = Candidates(y, at - w, w, low, high, r, d);
            }
            var sorted = (double[])level.Clone();
            Array.Sort(sorted);
            double loud = Loud * sorted[(int)(0.95 * (n - 1))];
            bool[] voiced = Path(seen);

            int breaks = 0;
            for (int i = 0; i < n; )
            {
                if (voiced[i]) { i++; continue; }
                int j = i;
                bool all = true;
                while (j < n && !voiced[j]) { all &= level[j] > loud; j++; }
                if (all && i > Around && j + Around < n && j - i >= Shortest && j - i <= Longest)
                {
                    bool vowel = true;
                    for (int q = 1; q <= Around; q++) vowel &= voiced[i - q] && voiced[j + q - 1];
                    if (vowel) breaks++;
                }
                i = j;
            }
            return breaks;
        }

        /// <summary>The chance of every pitch in this piece of sound, all of them together at most 1.</summary>
        static double[] Candidates(float[] y, int a, int w, int low, int high, double r, double[] d)
        {
            var p = new double[Pitches];
            double all = 0;
            for (int lag = 1; lag <= high + 1; lag++)
            {
                float sum = 0;
                for (int i = a, end = a + w; i < end; i++) { float v = y[i] - y[i + lag]; sum += v * v; }
                all += sum;
                d[lag] = all > 1e-9 ? sum * lag / all : 1;
            }
            // the dips are the distances where the sound looks like itself again
            var dips = new int[high];
            int count = 0, deepest = -1;
            for (int lag = low; lag <= high; lag++)
                if ((lag == low || d[lag] < d[lag - 1]) && d[lag] <= d[lag + 1])
                {
                    if (deepest < 0 || d[lag] < d[deepest]) deepest = lag;
                    dips[count++] = lag;
                }
            if (count == 0) return p;
            var chance = new double[count];
            for (int t = 1; t <= Limits; t++)
            {
                double limit = t / (double)Limits, weight = Beta(limit) - Beta(limit - 1.0 / Limits);
                int under = 0;
                for (int i = 0; i < count; i++) if (d[dips[i]] < limit) under++;
                if (under == 0) { for (int i = 0; i < count; i++) if (dips[i] == deepest) chance[i] += 0.01 * weight; continue; }
                // the shortest distances are the most likely ones, the others are often two waves
                double first = (1 - Math.Exp(-2)) / (1 - Math.Exp(-2.0 * under));
                for (int i = 0, place = 0; i < count; i++) if (d[dips[i]] < limit) chance[i] += weight * first * Math.Exp(-2.0 * place++);
            }
            for (int i = 0; i < count; i++)
            {
                int lag = dips[i];
                double bend = d[lag - 1] + d[lag + 1] - 2 * d[lag], slope = (d[lag + 1] - d[lag - 1]) / 2;
                double shift = lag > low && Math.Abs(slope) < Math.Abs(bend) ? -slope / bend : 0;
                int bin = (int)Math.Round(PerOctave * Math.Log(r / (lag + shift) / Lowest, 2));
                p[Math.Max(0, Math.Min(Pitches - 1, bin))] = chance[i];
            }
            return p;
        }

        /// <summary>The share of a beta distribution with 2 and 18 under x.</summary>
        static double Beta(double x) { return x <= 0 ? 0 : x >= 1 ? 1 : 1 - Math.Pow(1 - x, 18) * (1 + 18 * x); }

        /// <summary>Voiced or not for every step, from the most likely path of the pitch.</summary>
        static bool[] Path(double[][] seen)
        {
            int n = seen.Length, m = Pitches;
            var now = new float[2 * m];
            var next = new float[2 * m];
            var from = new short[n, 2 * m];
            float stay = (float)Math.Log(1 - Switch), go = (float)Math.Log(Switch);
            // a small step of the pitch is more likely than a big one
            var step = new float[m, 2 * Reach + 1];
            for (int b = 0; b < m; b++)
            {
                double sum = 0;
                for (int q = -Reach; q <= Reach; q++) if (b + q >= 0 && b + q < m) sum += Reach + 1 - Math.Abs(q);
                for (int q = -Reach; q <= Reach; q++) step[b, q + Reach] = (float)Math.Log((Reach + 1 - Math.Abs(q)) / sum);
            }
            var best = new float[2];
            var who = new int[2];
            for (int k = 0; k < n; k++)
            {
                double tone = 0;
                foreach (double v in seen[k]) tone += v;
                float none = (float)Math.Log(Math.Max(1e-30, 1 - Math.Min(1, tone)) / m);
                for (int b = 0; b < m; b++)
                {
                    if (k == 0) { next[b] = (float)Math.Log(Math.Max(1e-30, seen[k][b])); next[m + b] = none; continue; }
                    best[0] = best[1] = float.NegativeInfinity;
                    for (int c = Math.Max(0, b - Reach), end = Math.Min(m - 1, b + Reach); c <= end; c++)
                    {
                        float s = step[c, b - c + Reach], on = now[c] + s, off = now[m + c] + s;
                        if (on > best[0]) { best[0] = on; who[0] = c; }
                        if (off > best[1]) { best[1] = off; who[1] = m + c; }
                    }
                    bool a = best[0] + stay >= best[1] + go, z = best[0] + go > best[1] + stay;
                    next[b] = (a ? best[0] + stay : best[1] + go) + (float)Math.Log(Math.Max(1e-30, seen[k][b]));
                    from[k, b] = (short)who[a ? 0 : 1];
                    next[m + b] = (z ? best[0] + go : best[1] + stay) + none;
                    from[k, m + b] = (short)who[z ? 0 : 1];
                }
                var swap = now; now = next; next = swap;
            }
            int at = 0;
            for (int b = 1; b < 2 * m; b++) if (now[b] > now[at]) at = b;
            var voiced = new bool[n];
            for (int k = n - 1; k >= 0; k--) { voiced[k] = at < m; at = from[k, at]; }
            return voiced;
        }
    }
}
