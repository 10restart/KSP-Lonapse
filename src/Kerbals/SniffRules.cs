// When a kerbal sniffs with a sad line, and how the sniff is put in the sound of that line. Pure C#, so the offline tests can drive it.
// The recordings are in Sounds/screams/sniff_<m|f>, made by audio/build_screams.py.
using System;

namespace Lonapse
{
    public sealed class SniffRules
    {
        public enum Sniff { None, Before, After }

        // A talk about a loss is asked in one go or line by line, so a time covers both.
        public const double Chance = 1.0 / 3, TalkTime = 60;   // s
        public const int MostPerTalk = 2;
        public const double GapBefore = 0.25, GapAfter = 0.35;   // s of silence between the sniff and the words
        public const double Quieter = 8;                         // dB under the words

        double first = -1e9;
        int count;
        bool justDid;

        /// <summary>Only the sad crew sniffs. Mission Control and the tower keep themselves together.</summary>
        public static bool Fits(string kind) { return kind == "m.sad" || kind == "f.sad"; }

        public static string Folder(string kind) { return "screams/sniff_" + (kind == "f.sad" ? "f" : "m"); }

        /// <summary>What the next sad line gets. Never two lines after each other, and only a few in one talk.</summary>
        public Sniff Next(double now, Random rng)
        {
            if (now < first || now - first > TalkTime) count = 0;
            if (justDid || count >= MostPerTalk || rng.NextDouble() >= Chance) { justDid = false; return Sniff.None; }
            if (count++ == 0) first = now;
            justDid = true;
            return rng.Next(2) == 0 ? Sniff.Before : Sniff.After;
        }

        /// <summary>A new line with the sniff in it, the line itself stays as it is.</summary>
        public static float[] Join(float[] line, float[] sniff, int rate, Sniff where)
        {
            double words = Level(line, rate), nose = Level(sniff, rate);
            if (where == Sniff.None || !(words > 0) || !(nose > 0)) return line;
            double peak = 0;
            foreach (float v in sniff) peak = Math.Max(peak, Math.Abs(v));
            float gain = (float)Math.Min(words / nose * Math.Pow(10, -Quieter / 20), 0.95 / peak);
            int gap = (int)(rate * (where == Sniff.Before ? GapBefore : GapAfter));
            var all = new float[line.Length + gap + sniff.Length];
            int at = where == Sniff.Before ? 0 : line.Length + gap;
            for (int i = 0; i < sniff.Length; i++) all[at + i] = sniff[i] * gain;
            Array.Copy(line, 0, all, where == Sniff.Before ? sniff.Length + gap : 0, line.Length);
            return all;
        }

        /// <summary>The loudness of the parts that are not silent, in pieces of 40 ms.</summary>
        static double Level(float[] x, int rate)
        {
            if (x == null) return 0;
            int n = Math.Max(1, rate / 25);
            var e = new double[(x.Length + n - 1) / n];
            double most = 0, sum = 0;
            for (int k = 0; k < e.Length; k++)
            {
                int end = Math.Min(x.Length, (k + 1) * n);
                for (int i = k * n; i < end; i++) e[k] += (double)x[i] * x[i];
                e[k] /= end - k * n;
                most = Math.Max(most, e[k]);
            }
            int loud = 0;
            foreach (double v in e) if (v > most * 0.0225) { sum += v; loud++; }
            return loud == 0 ? 0 : Math.Sqrt(sum / loud);
        }
    }
}
