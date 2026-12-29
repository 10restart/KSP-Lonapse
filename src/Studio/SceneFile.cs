// The scenes on the disk, one folder per scene in <KSP>/LonapseDirector. Outside GameData, so an update of Lonapse that starts
// with deleting its folder never takes a scene along.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Lonapse
{
    public static class SceneLibrary
    {
        const string FileName = "scene.cfg", NodeName = "LONAPSE_SCENE";
        const float SaveAfter = 1f;

        static List<SceneScript> scenes;
        static int seen = -1;
        static SceneScript seenScene;
        static float saveAt;

        /// <summary>What went wrong with the files, null when all is well.</summary>
        public static string Problem { get; private set; }

        static string Root { get { return Path.Combine(KSPUtil.ApplicationRootPath, "LonapseDirector"); } }

        /// <summary>All scenes. They are read once per game session.</summary>
        public static List<SceneScript> Scenes
        {
            get
            {
                if (scenes == null) { scenes = new List<SceneScript>(); Read(); }
                return scenes;
            }
        }

        static void Read()
        {
            try
            {
                if (!Directory.Exists(Root)) return;
                string[] folders = Directory.GetDirectories(Root);
                Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
                foreach (string f in folders)
                {
                    string path = Path.Combine(f, FileName);
                    if (!File.Exists(path)) continue;
                    string why;
                    SceneScript s = ReadOne(path, out why);
                    if (s != null) { s.folder = Path.GetFileName(f); scenes.Add(s); continue; }
                    Problem = "The scene in " + Path.GetFileName(f) + " can't be read, " + why + ".";
                    Log.Warn("Director Mode: " + Problem);
                }
                Log.Info("Director Mode: " + scenes.Count + " scene(s) read");
            }
            catch (Exception e) { Problem = "The scenes can't be read, " + e.Message; Log.Exception("SceneLibrary.Read", e); }
        }

        static SceneScript ReadOne(string path, out string why)
        {
            why = "it is not a scene file";
            try
            {
                ConfigNode root = ConfigNode.Load(path), n = root != null ? root.GetNode(NodeName) : null;
                if (n == null) return null;
                int format = 0;
                n.TryGetValue("format", ref format);
                // a save would throw away what this version doesn't know
                if (format > SceneScript.Format) { why = "it was made with a newer Lonapse"; return null; }
                var s = new SceneScript { title = n.GetValue("title") ?? "" };
                foreach (ConfigNode c in n.GetNodes("LINE"))
                {
                    var l = new SceneLine();
                    c.TryGetValue("speaker", ref l.speaker);
                    c.TryGetValue("kerbal", ref l.kerbal);
                    c.TryGetValue("text", ref l.text);
                    c.TryGetValue("emotion", ref l.emotion);
                    c.TryGetValue("voice", ref l.voice);
                    c.TryGetValue("mood", ref l.mood);
                    c.TryGetValue("key", ref l.key);
                    c.TryGetValue("intercom", ref l.intercom);
                    c.TryGetValue("cut", ref l.cut);
                    string start = c.GetValue("start");
                    l.start = start == "after" ? CueStart.After : start == "with" ? CueStart.With : CueStart.Key;
                    l.delay = Number(c.GetValue("delay"), l.delay);
                    l.shake = Number(c.GetValue("shake"), 0f);
                    l.Normalise();
                    s.lines.Add(l);
                }
                return s;
            }
            catch (Exception e) { why = e.Message; return null; }
        }

        static float Number(string s, float normal)
        {
            float f;
            return s != null && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? f : normal;
        }

        public static SceneScript Add(string title, IEnumerable<SceneLine> lines)
        {
            var s = new SceneScript { title = title };
            s.folder = SceneScript.FolderFor(title, f => Directory.Exists(Path.Combine(Root, f)) || Scenes.Exists(o => string.Equals(o.folder, f, StringComparison.OrdinalIgnoreCase)));
            if (lines != null) s.lines.AddRange(lines);
            s.Touch();
            Scenes.Add(s);
            Save(s);
            return s;
        }

        /// <summary>Deletes the scene file. The folder only goes when nothing else is in it.</summary>
        public static bool Delete(SceneScript s)
        {
            try
            {
                string dir = Path.Combine(Root, s.folder), path = Path.Combine(dir, FileName);
                if (File.Exists(path)) File.Delete(path);
                if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir);
                Scenes.Remove(s);
                Log.Info("Director Mode: scene \"" + s.title + "\" deleted");
                return true;
            }
            catch (Exception e) { Problem = "The scene can't be deleted, " + e.Message; Log.Exception("SceneLibrary.Delete", e); return false; }
        }

        /// <summary>Saves a changed scene a moment after the last change, so not every letter writes a file.</summary>
        public static void Tick(SceneScript s)
        {
            if (s == null || s.version == s.saved) return;
            if (s != seenScene || s.version != seen) { seenScene = s; seen = s.version; saveAt = Time.unscaledTime + SaveAfter; }
            else if (Time.unscaledTime >= saveAt) { Save(s); saveAt = Time.unscaledTime + 10f; }
        }

        /// <summary>Saves everything that is not saved yet.</summary>
        public static void Flush()
        {
            if (scenes != null) foreach (SceneScript s in scenes) if (s.version != s.saved) Save(s);
        }

        /// <summary>Writes the subtitles of a take next to the scene file, under the first free number or over the file it got before.
        /// Gives the file name, or null with the reason.</summary>
        public static string SaveSubtitles(SceneScript s, string srt, string file, out string why)
        {
            why = null;
            try
            {
                string dir = Path.Combine(Root, s.folder);
                Directory.CreateDirectory(dir);
                for (int n = 1; file == null; n++) if (!File.Exists(Path.Combine(dir, "take " + n + ".srt"))) file = "take " + n + ".srt";
                File.WriteAllText(Path.Combine(dir, file), srt);
                Log.Info("Director Mode: subtitles saved in " + s.folder + "/" + file);
                return file;
            }
            catch (Exception e) { why = e.Message; Log.Exception("SceneLibrary.SaveSubtitles", e); return null; }
        }

        static void Save(SceneScript s)
        {
            try
            {
                var root = new ConfigNode();
                ConfigNode n = root.AddNode(NodeName);
                n.AddValue("format", SceneScript.Format);
                n.AddValue("title", SceneLine.Filter(s.title));
                foreach (SceneLine l in s.lines)
                {
                    ConfigNode c = n.AddNode("LINE");
                    c.AddValue("speaker", l.speaker);
                    if (l.IsKerbal) c.AddValue("kerbal", l.kerbal);
                    c.AddValue("text", SceneLine.Filter(l.text));
                    c.AddValue("emotion", l.emotion.Length == 0 ? "none" : l.emotion);
                    c.AddValue("voice", l.voice);
                    if (l.IsProbe) c.AddValue("mood", l.mood);
                    c.AddValue("key", l.key);
                    c.AddValue("start", l.start.ToString().ToLowerInvariant());
                    c.AddValue("delay", l.delay.ToString("0.###", CultureInfo.InvariantCulture));
                    c.AddValue("shake", l.shake.ToString("0.###", CultureInfo.InvariantCulture));
                    c.AddValue("intercom", l.intercom);
                    c.AddValue("cut", l.cut);
                }
                string dir = Path.Combine(Root, s.folder), path = Path.Combine(dir, FileName), fresh = path + ".new";
                Directory.CreateDirectory(dir);
                // a crash halfway leaves the old file alone
                root.Save(fresh);
                if (!File.Exists(fresh)) throw new IOException("the file was not written");
                if (File.Exists(path)) File.Delete(path);
                File.Move(fresh, path);
                s.saved = s.version;
                Problem = null;
            }
            catch (Exception e) { Problem = "The scene is not saved, " + e.Message; Log.WarnOnce("scene-save", "Director Mode: " + Problem); }
        }
    }
}
