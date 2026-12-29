// A key with an optional modifier, saved as text like "LeftAlt+O". The keys of Director Mode use it.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lonapse
{
    public sealed class HotKey
    {
        public const string None = "None";
        static readonly Dictionary<string, HotKey> known = new Dictionary<string, HotKey>();

        readonly KeyCode key, modifier;
        /// <summary>How the window shows it, like "Alt+O" or "no key".</summary>
        public readonly string Text;

        HotKey(KeyCode key, KeyCode modifier)
        {
            this.key = key;
            this.modifier = modifier;
            string k = key.ToString();
            if (k.StartsWith("Alpha", StringComparison.Ordinal)) k = k.Substring(5);
            string m = modifier.ToString();
            if (m.StartsWith("Left", StringComparison.Ordinal)) m = m.Substring(4);
            Text = key == KeyCode.None ? "no key" : (modifier == KeyCode.None ? "" : m + "+") + k;
        }

        /// <summary>The key that a saved text means. A text that makes no sense gives no key.</summary>
        public static HotKey Of(string saved)
        {
            saved = saved ?? "";
            HotKey h;
            if (known.TryGetValue(saved, out h)) return h;
            int plus = saved.IndexOf('+');
            KeyCode k = Parse(plus < 0 ? saved : saved.Substring(plus + 1)), m = plus < 0 ? KeyCode.None : Parse(saved.Substring(0, plus));
            return known[saved] = new HotKey(k, m);
        }

        public static string Save(KeyCode key, KeyCode modifier)
        {
            return key == KeyCode.None ? None : (modifier == KeyCode.None ? "" : modifier + "+") + key;
        }

        static KeyCode Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return KeyCode.None;
            try { return (KeyCode)Enum.Parse(typeof(KeyCode), s.Trim(), true); }
            catch (Exception) { Log.Warn("Unknown key \"" + s + "\""); return KeyCode.None; }
        }

        /// <summary>Pressed this frame. A key without a modifier does nothing while Alt is down, so 1 and Alt+1 can be two lines.
        /// Shift and Ctrl don't matter for it, because those are the throttle.</summary>
        public bool Down()
        {
            if (key == KeyCode.None || !Input.GetKeyDown(key)) return false;
            return modifier == KeyCode.None ? !LonapseAddon.ModifierHeld(KeyCode.LeftAlt) : LonapseAddon.ModifierHeld(modifier);
        }
    }
}
