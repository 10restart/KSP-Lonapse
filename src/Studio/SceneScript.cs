// A scene of Director Mode: the lines, who says them and how. Pure data and rules, SceneFile reads and writes it.
using System;
using System.Collections.Generic;
using System.Text;

namespace Lonapse
{
    public sealed class SceneLine
    {
        public const string Control = "control", Probe = "probe", Kerbal = "kerbal";
        public const int MaxText = 300;
        public const float MaxDelay = 10f;
        /// <summary>How the voice sounds. "auto" goes along with the emotion.</summary>
        public static readonly string[] Voices = { "auto", "calm", "tense", "scared", "sad" };

        public string speaker = Control;
        public string kerbal = "";           // the raw name, only for a kerbal
        public string text = "";
        public string emotion = "";          // a name of Emotions, empty follows the flight
        public string voice = "auto";
        public string mood = "happy";        // of the beep, only for a probe
        public string key = "None";          // HotKey text
        public CueStart start = CueStart.Key;
        public float delay = 0.3f;           // seconds, for After and With
        public float shake;                  // 0..1
        public bool intercom, cut;

        public bool IsKerbal { get { return speaker == Kerbal; } }
        public bool IsProbe { get { return speaker == Probe; } }
        /// <summary>Two lines with the same one can't sound at the same time.</summary>
        public string Mouth { get { return IsKerbal ? "k:" + kerbal : speaker; } }

        public SceneLine Clone() { return (SceneLine)MemberwiseClone(); }

        /// <summary>The voice after "auto" is worked out: calm, tense, scared or sad.</summary>
        public string Sounds
        {
            get
            {
                if (voice != "auto") return voice;
                switch (emotion)
                {
                    case "scared": return "scared";
                    case "sad": return "sad";
                    case "worried": case "angry": return "tense";
                }
                return "calm";
            }
        }

        /// <summary>While somebody types: no characters that break the file or the voice, and not too long.</summary>
        public static string Filter(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (sb.Length >= MaxText) break;
                if (c == '\n' || c == '\t') { sb.Append(' '); continue; }
                // two slashes start a comment in a cfg file, and the voice uses the arrows as marks
                if (char.IsControl(c) || c == '{' || c == '}' || c == '|' || c == '‹' || c == '›' || c == '⟪' || c == '⟫' || c == '/' && sb.Length > 0 && sb[sb.Length - 1] == '/') continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Puts every value that is not allowed back to a normal one, for a file that somebody changed by hand.</summary>
        public void Normalise()
        {
            if (speaker != Kerbal && speaker != Probe) speaker = Control;
            kerbal = (kerbal ?? "").Trim();
            text = Filter(text).Trim();
            if (string.IsNullOrEmpty(emotion) || emotion == "none" || !Emotions.Known(emotion)) emotion = "";
            if (Array.IndexOf(Voices, voice) < 0) voice = "auto";
            if (Array.IndexOf(ProbeCores.Moods, mood) < 0) mood = "happy";
            if (string.IsNullOrEmpty(key)) key = "None";
            delay = float.IsNaN(delay) ? 0f : Math.Max(0f, Math.Min(MaxDelay, delay));
            shake = float.IsNaN(shake) ? 0f : Math.Max(0f, Math.Min(1f, shake));
        }
    }

    public sealed class SceneScript
    {
        public const int Format = 1;
        public string title = "";
        public string folder = "";           // the name of its folder in LonapseDirector
        public readonly List<SceneLine> lines = new List<SceneLine>();
        /// <summary>Goes up with every change, so the player and the file know that they are behind.</summary>
        public int version, saved;

        public void Touch() { version++; }

        public bool Move(SceneLine l, int by)
        {
            int i = lines.IndexOf(l), to = i + by;
            if (i < 0 || to < 0 || to >= lines.Count) return false;
            lines.RemoveAt(i);
            lines.Insert(to, l);
            Touch();
            return true;
        }

        public List<CueStart> Starts() { return lines.ConvertAll(l => l.start); }

        /// <summary>A name for a folder out of a title, that is not in use yet.</summary>
        public static string FolderFor(string title, Predicate<string> taken)
        {
            var sb = new StringBuilder();
            foreach (char c in title ?? "")
            {
                if (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_') sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
                if (sb.Length >= 40) break;
            }
            // Windows refuses a few names like CON, so a scene never uses its bare title
            string name = "Scene " + sb.ToString().Trim();
            name = name.Trim();
            string free = name;
            for (int n = 2; taken(free); n++) free = name + " " + n;
            return free;
        }
    }
}
