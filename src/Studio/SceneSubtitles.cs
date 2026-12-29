// The subtitles of a take as an .srt file, with the times at which the lines really played. A video editor can style those.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Lonapse
{
    /// <summary>A line that was heard, in seconds from the first line of the take.</summary>
    public sealed class HeardLine
    {
        public string who, text;
        public double start, end;
    }

    public static class SceneSubtitles
    {
        const double Shortest = 0.1;   // skipped right away, nobody can read that

        public static string Srt(IEnumerable<HeardLine> lines)
        {
            var sb = new StringBuilder();
            int n = 0;
            foreach (HeardLine l in lines)
            {
                if (l.end - l.start < Shortest || string.IsNullOrEmpty(l.text)) continue;
                sb.Append(++n).Append("\r\n").Append(Time(l.start)).Append(" --> ").Append(Time(l.end)).Append("\r\n");
                if (!string.IsNullOrEmpty(l.who)) sb.Append(l.who).Append(": ");
                sb.Append(l.text).Append("\r\n\r\n");
            }
            return sb.ToString();
        }

        /// <summary>01:02:03,456, with a comma in every language.</summary>
        public static string Time(double seconds)
        {
            long ms = (long)Math.Round(Math.Max(0.0, seconds) * 1000.0);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00},{3:000}", ms / 3600000, ms / 60000 % 60, ms / 1000 % 60, ms % 1000);
        }
    }
}
