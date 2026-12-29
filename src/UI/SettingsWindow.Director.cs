// The Director tab: the scenes of Director Mode, the buttons and keys that play them, and the editor for the lines.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lonapse
{
    public partial class SettingsWindow
    {
        private const string DirectorField = "lonapse_director_";
        private static readonly string[] StartNames = { "On your key", "By itself", "During" };
        private static readonly string[] SoundNames = { "Radio", "Intercom" };

        private SceneScript scene;            // the one in the window
        private SceneLine editing;            // the line that is open
        private bool deleteArmed;             // the first click on Delete scene, the second one does it
        private string directorNote = "", takeNote = "";
        /// <summary>A click that changes which controls there are. It runs on the next Layout event.</summary>
        private Action directorDo;
        private readonly List<string> actors = new List<string>();      // raw names of the kerbals to pick from
        private float actorsAt = -100f;

        // the key that is being picked: what it is for, where it goes, and what it was
        private string pickingKey;
        private Action<string> pickedKey;

        private static bool SceneIsOn(SceneScript s) { return SceneStage.Active && SceneStage.Current.Script == s; }

        private void DrawDirector(Settings s)
        {
            if (Event.current.type == EventType.Layout)
            {
                if (directorDo != null) { Action a = directorDo; directorDo = null; GUIUtility.keyboardControl = 0; a(); }
                List<SceneScript> all = SceneLibrary.Scenes;
                if (scene == null || !all.Contains(scene))
                {
                    scene = SceneStage.Active ? SceneStage.Current.Script : all.Find(x => x.folder == s.directorScene) ?? (all.Count > 0 ? all[0] : null);
                    editing = null;
                    takeNote = "";
                }
                if (editing != null && !scene.lines.Contains(editing)) editing = null;
                if (Time.unscaledTime > actorsAt + 2f) { actorsAt = Time.unscaledTime; FindActors(); }
            }
            DrawScenes(s);
            if (scene == null) return;
            DrawPlayer(s);
            DrawLines(s);
            DrawDirectorKeys(s);
        }

        // ------------------------------------------------ scenes

        private void DrawScenes(Settings s)
        {
            Card("Scene");
            Hint("Write a custom dialogue scene and play it line by line.");
            bool on = SceneStage.Active;
            GUI.enabled = scene != null && !on;
            int step = Pick("Open", scene == null ? "no scenes yet" : SceneTitle(scene), on ? "Turn the scene off first to open another one." : "The scene that you play and change here.");
            GUI.enabled = true;
            if (step != 0) directorDo = () => OpenScene(s, step);
            if (scene != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Name", GUILayout.Width(NameWidth));
                GUI.SetNextControlName(DirectorField + "title");
                string t = GUILayout.TextField(scene.title, 60);
                GUILayout.EndHorizontal();
                Tip("What this scene is called in the list. Its folder keeps the name it got at the start.");
                if (t != scene.title) { scene.title = SceneLine.Filter(t); scene.Touch(); }
            }
            GUILayout.BeginHorizontal();
            GUI.enabled = !on;
            if (GUILayout.Button("New")) directorDo = () => NewScene(s, "New scene", null);
            Tip("Starts an empty scene.");
            if (GUILayout.Button("Example")) directorDo = () => NewScene(s, "Example", ExampleLines());
            Tip("Makes a short scene with your own kerbals, to see how it works. You can change everything in it.");
            GUI.enabled = scene != null && !on;
            if (GUILayout.Button(deleteArmed ? "Click again" : "Delete scene"))
                directorDo = () =>
                {
                    if (deleteArmed && SceneLibrary.Delete(scene)) { scene = null; directorNote = ""; }
                    deleteArmed = !deleteArmed && scene != null;
                };
            Tip("Deletes this scene for good, after a second click.");
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            string bad = SceneLibrary.Problem ?? directorNote;
            GUILayout.Label(string.IsNullOrEmpty(bad) ? " " : bad, Look.Problem);
            EndCard();
        }

        private static string SceneTitle(SceneScript s) { return s.title.Trim().Length > 0 ? s.title : s.folder; }

        private void OpenScene(Settings s, int step)
        {
            List<SceneScript> all = SceneLibrary.Scenes;
            if (all.Count == 0 || SceneStage.Active) return;
            SceneLibrary.Flush();
            Show(s, all[((all.IndexOf(scene) + step) % all.Count + all.Count) % all.Count]);
        }

        private void Show(Settings s, SceneScript to)
        {
            scene = to;
            editing = null;
            deleteArmed = false;
            directorNote = "";
            GUIUtility.keyboardControl = 0;
            s.directorScene = to.folder;
            host.settingsDirty = true;
            pendingSave = true;
        }

        private void NewScene(Settings s, string title, List<SceneLine> lines)
        {
            if (SceneStage.Active) return;
            Show(s, SceneLibrary.Add(title, lines));
        }

        private void ToggleScene()
        {
            deleteArmed = false;
            if (SceneStage.Active) { SceneStage.Current.Close(); directorNote = ""; return; }
            string why = SceneStage.Ensure().Load(flight, scene);
            directorNote = why != null ? "The scene can't start, " + why + "." : "";
            if (why != null) return;
            try { ScreenMessages.PostScreenMessage("Lonapse: the scene is on, press Next or " + HotKey.Of(host.settings.directorNext).Text, 4f); } catch (Exception) { }
        }

        /// <summary>A small scene where everybody waits for their turn, with one line that is meant to interrupt.</summary>
        private List<SceneLine> ExampleLines()
        {
            FindActors();
            var l = new List<SceneLine> { new SceneLine { text = "You are looking good from here. How is the view?", emotion = "happy" } };
            string a = actors.Count > 0 ? actors[0] : null, b = actors.Count > 1 ? actors[1] : a;
            if (a != null)
            {
                l.Add(new SceneLine { speaker = SceneLine.Kerbal, kerbal = a, start = CueStart.After, delay = 0.5f, emotion = "excited", text = "It is beautiful! I can see the mountains from here." });
                l.Add(new SceneLine { speaker = SceneLine.Kerbal, kerbal = b, intercom = true, emotion = "worried", text = "That is nice, but the ground is coming up very fast." });
                if (a != b) l.Add(new SceneLine { speaker = SceneLine.Kerbal, kerbal = a, intercom = true, start = CueStart.After, delay = 0.4f, text = "I am on it. Hold on to something." });
            }
            if (HasProbe) l.Add(new SceneLine { speaker = SceneLine.Probe, mood = "scared" });
            return l;
        }

        // ------------------------------------------------ playing

        private void DrawPlayer(Settings s)
        {
            Card("Play");
            SceneStage stage = SceneStage.Active ? SceneStage.Current : null;
            GUILayout.Label(stage != null ? "The scene is on. Only your lines play, the normal chatter is quiet."
                            : flight != null ? "The scene is off. The normal chatter goes on, and your lines and keys do nothing until you turn it on."
                            : "A scene only plays in a flight. Here you can already write it.", stage != null ? Look.Header : Look.Problem);
            GUI.enabled = stage != null || flight != null;
            if (GUILayout.Button(stage != null ? "Turn scene off" : "Turn scene on", Look.Big)) directorDo = ToggleScene;
            Tip(stage != null ? "Your lines stop, and the crew and Mission Control talk by themselves again."
                : "Makes the voices of this scene and silences the normal chatter. Engines, cabin sounds and cockpit warnings stay. Nothing plays until you press Next or the key of a line.");
            GUI.enabled = stage != null;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Previous")) directorDo = () => OnStage(x => x.Previous());
            Tip("Goes back one step and plays it right away.");
            if (GUILayout.Button("Next")) directorDo = () => OnStage(x => x.Next());
            Tip("Plays the next line, with the lines that follow it by themselves. Whoever still talks is cut off.");
            if (GUILayout.Button("Repeat")) directorDo = () => OnStage(x => x.Repeat());
            Tip("Plays the last step again from its start, right away.");
            if (GUILayout.Button(stage != null && stage.Paused ? "Go on" : "Pause")) directorDo = () => OnStage(x => x.TogglePause());
            Tip("Holds the voices in the middle of a word. The game itself goes on. Press again to go on.");
            if (GUILayout.Button("Stop")) directorDo = () => OnStage(x => x.StopTake());
            Tip("Stops and goes back to the line where you started. A quickload or a revert does that too.");
            GUILayout.EndHorizontal();
            if (GUILayout.Button(stage != null && stage.Auto ? "Stop autoplay" : "Autoplay the whole scene")) directorDo = () => OnStage(x => x.ToggleAuto());
            Tip("Plays every line from the first to the last, so you don't have to press anything. Stop autoplay lets the line that plays finish and then waits for you.");
            GUI.enabled = true;
            GUILayout.Label(stage != null ? stage.Status : " ", Look.Hint);
            GUI.enabled = SceneStage.HasTake(scene);
            if (GUILayout.Button("Save subtitles (.srt)")) directorDo = () => takeNote = SceneStage.Current.SaveTake();
            Tip(GUI.enabled ? "Saves what was said since you started, with the real times, for your video editor. The first line is at 0:00, so put the file where that line starts in your video."
                            : "Play the scene first. Then this saves the subtitles with the real times, for your video editor.");
            GUI.enabled = true;
            if (takeNote.Length > 0) Hint(takeNote);
            s.directorGap = Mathf.Round(Row("Silence in autoplay", s.directorGap, 0f, 10f, s.directorGap, "0.0' s'", "Seconds between two lines that would wait for your key. Lines that start by themselves keep their own time.") * 10f) / 10f;
            Switch(ref s.directorSubtitles, "Keep subtitles with F2", "F2 hides the interface of the game. With this on, the subtitles of your scene stay on the screen. The keys work with F2 either way.");
            if (!s.faceExpressions) Hint("The faces don't move, because Face expressions is off in the Kerbals tab.");
            EndCard();
        }

        private static void OnStage(Action<SceneStage> what) { if (SceneStage.Active) what(SceneStage.Current); }

        // ------------------------------------------------ keys

        private void DrawDirectorKeys(Settings s)
        {
            Card("Keys");
            Hint("These work while a scene is on, also with F2. Every line can have its own key too, you set that with Edit.");
            KeyRow("Next", s.directorNext, k => s.directorNext = k, "The same as the Next button. It skips to the next line right away.");
            KeyRow("Previous", s.directorPrevious, k => s.directorPrevious = k, "The same as the Previous button. It goes back one step.");
            KeyRow("Repeat", s.directorRepeat, k => s.directorRepeat = k, "The same as the Repeat button. It plays the last step again.");
            KeyRow("Autoplay", s.directorAuto, k => s.directorAuto = k, "The same as the Autoplay button. It plays the whole scene from the first line, and stops autoplay when you press it again.");
            KeyRow("Pause", s.directorPause, k => s.directorPause = k, "The same as the Pause button. Press it again to go on.");
            KeyRow("Stop", s.directorStop, k => s.directorStop = k, "The same as the Stop button. It goes back to the line where you started.");
            EndCard();
        }

        private void KeyRow(string name, string value, Action<string> set, string tip)
        {
            string id = "Key of " + name;
            bool picking = pickingKey == id;
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, GUILayout.Width(NameWidth));
            GUILayout.Label(picking ? "Press a key" : HotKey.Of(value).Text, Look.Picked);
            if (GUILayout.Button(picking ? "Cancel" : "Change", GUILayout.Width(64f)))
            {
                capturing = false;
                pickingKey = picking ? null : id;
                pickedKey = k => { set(k); directorNote = ""; };
            }
            GUI.enabled = !picking && value != HotKey.None;
            if (GUILayout.Button("Clear", GUILayout.Width(52f))) { set(HotKey.None); host.settingsDirty = true; pendingSave = true; }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            string twin = value == HotKey.None ? null : KeyTwin(value, name);
            Tip(tip + (twin != null ? " " + twin : "") + " KSP doesn't know about this key, so pick one the game doesn't use, or one with Alt or Ctrl. Escape keeps the old key.");
            if (If("twin " + id, twin != null)) GUILayout.Label(twin ?? " ", Look.Problem);
        }

        /// <summary>Says who else has this key, null for nobody. The first one in this list wins.</summary>
        private string KeyTwin(string value, string mine)
        {
            Settings s = host.settings;
            string text = HotKey.Of(value).Text;
            string[] names = { "Next", "Previous", "Repeat", "Autoplay", "Pause", "Stop", "Mute", "Countdown" };
            string[] keys = { s.directorNext, s.directorPrevious, s.directorRepeat, s.directorAuto, s.directorPause, s.directorStop,
                              HotKey.Save(s.MuteKeyCode, s.MuteModifierCode), HotKey.Save(s.CountdownKeyCode, s.CountdownModifierCode) };
            for (int i = 0; i < names.Length; i++)
                if (names[i] != mine && keys[i] != HotKey.None && HotKey.Of(keys[i]).Text == text) return names[i] + " has the same key.";
            for (int i = 0; i < scene.lines.Count; i++)
                if (LineKeyName(i) != mine && scene.lines[i].key != HotKey.None && HotKey.Of(scene.lines[i].key).Text == text) return "Line " + (i + 1) + " has the same key.";
            return null;
        }

        private static string LineKeyName(int i) { return "line " + (i + 1); }

        /// <summary>The key for Director Mode that was just pressed, from CaptureKey.</summary>
        private void PickKey(KeyCode key, KeyCode modifier)
        {
            if (pickedKey != null) pickedKey(HotKey.Save(key, modifier));
            Log.Info("Director Mode: " + pickingKey + " is " + HotKey.Of(HotKey.Save(key, modifier)).Text);
            pickingKey = null;
            pickedKey = null;
            host.settingsDirty = true;
            host.SaveSettings();
        }

        // ------------------------------------------------ the lines

        private void DrawLines(Settings s)
        {
            Card("Lines");
            if (scene.lines.Count == 0) Hint("No lines yet. Add the first one here.");
            for (int i = 0; i < scene.lines.Count; i++)
            {
                SceneLine l = scene.lines[i];
                GUILayout.BeginVertical(Look.Line);
                DrawLineRow(l, i);
                if (l == editing) DrawLineEditor(l, i);
                GUILayout.EndVertical();
            }
            if (GUILayout.Button("+ Add line")) directorDo = () => AddLine(scene.lines.Count);
            Tip("Adds a line at the end, with the same speaker as the last one.");
            EndCard();
        }

        private void AddLine(int at)
        {
            SceneLine last = at > 0 ? scene.lines[at - 1] : null;
            var l = new SceneLine();
            if (last != null && CanSpeak(last)) { l.speaker = last.speaker; l.kerbal = last.kerbal; l.intercom = last.intercom; }
            scene.lines.Insert(at, l);
            scene.Touch();
            editing = l;
        }

        private void DrawLineRow(SceneLine l, int i)
        {
            bool on = SceneIsOn(scene);
            GUILayout.BeginHorizontal();
            GUILayout.Label((i + 1).ToString(), Look.Header, GUILayout.Width(24f));
            GUILayout.BeginVertical();
            GUILayout.Label(SpeakerName(l), Look.Header);
            string text = l.text.Trim();
            if (text.Length == 0) text = l.IsProbe ? ProbeRules.BeepSubtitle(l.mood) : "(no text yet)";
            GUILayout.Label(text, on && SceneStage.Current.Speaks(l) ? Look.Header : GUI.skin.label);
            string state = on ? SceneStage.Current.StateOf(l) : "";
            GUILayout.Label(StartText(l, i) + (l.key != HotKey.None ? ", key " + HotKey.Of(l.key).Text : "") + (l.emotion.Length > 0 && l.IsKerbal ? ", " + l.emotion : "")
                            + (state.Length > 0 ? ", " + state : ""), Look.Hint);
            GUILayout.EndVertical();
            GUI.enabled = on;
            if (GUILayout.Button("Play", GUILayout.Width(44f))) directorDo = () => OnStage(x => x.PlayFrom(l));
            Tip(on ? "Plays the scene from this line, right away. Next goes on after it." : "Turn the scene on first, with the big button at the top.");
            GUI.enabled = i > 0;
            if (GUILayout.Button("Up", GUILayout.Width(34f))) directorDo = () => scene.Move(l, -1);
            Tip("Moves this line one place up.");
            GUI.enabled = i < scene.lines.Count - 1;
            if (GUILayout.Button("Down", GUILayout.Width(48f))) directorDo = () => scene.Move(l, 1);
            Tip("Moves this line one place down.");
            GUI.enabled = true;
            if (GUILayout.Button(l == editing ? "Done" : "Edit", GUILayout.Width(46f)))
                directorDo = () => { editing = l == editing ? null : l; GUIUtility.keyboardControl = 0; };
            Tip("Opens or closes the options of this line.");
            GUILayout.EndHorizontal();
        }

        private static string StartText(SceneLine l, int i)
        {
            if (i == 0 || l.start == CueStart.Key) return "On your key";
            string wait = l.delay.ToString("0.0") + " s";
            return l.start == CueStart.After ? "By itself, " + wait + " after the others" : (l.cut ? "Interrupts " : "Talks along ") + wait + " into the line before it";
        }

        /// <summary>The ship you fly has a probe core. Without a flight nobody knows, so a scene can be written for one.</summary>
        private bool HasProbe { get { return flight == null || flight.probeVoice != null; } }

        private bool CanSpeak(SceneLine l) { return l.IsProbe ? HasProbe : !l.IsKerbal || actors.Contains(l.kerbal); }

        private string SpeakerName(SceneLine l)
        {
            return l.IsProbe ? (flight != null && flight.probeVoice != null ? flight.ProbeDisplayName : "Probe") : !l.IsKerbal ? "Mission Control" : l.kerbal.Length > 0 ? Names.Localize(l.kerbal) : "Nobody";
        }

        private void DrawLineEditor(SceneLine l, int i)
        {
            bool probe = l.IsProbe, kerbal = l.IsKerbal, on = SceneIsOn(scene);
            GUILayout.Space(6f);

            int step = Pick("Who says it", SpeakerName(l) + (CanSpeak(l) || kerbal && l.kerbal.Length == 0 ? "" : " (not here)"),
                            flight != null ? "Mission Control, the probe core of your ship, or a kerbal on your ship or on one within radio range, " + (LonapseAddon.RadioGroupRange / 1000.0).ToString("0.0") + " km."
                                           : "Mission Control, a probe or a kerbal from this save. In a flight you only pick from who is there.");
            int by = step;   // step is used again below, before this runs
            if (by != 0) directorDo = () => { StepSpeaker(l, by); scene.Touch(); };

            GUILayout.Label(probe ? "Subtitle" : "Text", GUILayout.Width(NameWidth));
            GUI.SetNextControlName(DirectorField + "text");
            string t = GUILayout.TextArea(l.text, SceneLine.MaxText, Look.Area, GUILayout.MinHeight(40f));
            Tip(probe ? "A probe only beeps. This is what the subtitle shows, and without a text it shows the mood of the beep."
                      : "What they say, in English. The subtitle shows it like this, and Lonapse makes the loñapsE itself. Up to " + SceneLine.MaxText + " characters.");
            if (t != l.text) { t = SceneLine.Filter(t); if (t != l.text) { l.text = t; scene.Touch(); } }

            if (probe)
            {
                step = Pick("Mood of the beep", l.mood, "How the probe sounds.");
                if (step != 0) { l.mood = Step(ProbeCores.Moods, l.mood, step); scene.Touch(); }
            }
            else
            {
                step = Pick("Emotion", l.emotion.Length == 0 ? "follow the flight" : l.emotion,
                            kerbal ? "What the face shows. This goes before everything that happens in the flight, and stays a few seconds after the line. With \"follow the flight\" the face does what it always does."
                                   : "Mission Control has no face, but the crew reacts to this, and the voice can go along with it.");
                if (step != 0) { l.emotion = Step(Emotions.Names, l.emotion.Length == 0 ? "none" : l.emotion, step); if (l.emotion == "none") l.emotion = ""; scene.Touch(); }

                step = Pick("Voice", l.voice == "auto" ? "like the emotion (" + l.Sounds + ")" : l.voice,
                            "How the voice sounds. Like the emotion picks it for you. Choose one yourself when the voice has to say something else than the face. English voices have no sad.");
                if (step != 0) { l.voice = Step(SceneLine.Voices, l.voice, step); scene.Touch(); }
            }
            if (kerbal)
            {
                float shake = Mathf.Round(Row("Voice stress", l.shake, 0f, 1f, Mathf.Round(l.shake * 100f), "0'%'", "Makes the voice higher, louder and rougher, like under high G. 0% is a normal voice.") * 20f) / 20f;
                if (shake != l.shake) { l.shake = shake; scene.Touch(); }
                int sound = Choice("Sound", l.intercom ? 1 : 0, SoundNames, "Radio crackles like a call to Mission Control. Intercom is the clear sound between kerbals in the cabin.");
                if (sound == 1 != l.intercom) { l.intercom = sound == 1; scene.Touch(); }
            }

            if (i == 0) Hint("The first line always waits for your key.");
            else
            {
                int start = Choice("Starts", (int)l.start, StartNames,
                                   "On your key: it waits for Next or its own key. By itself: it comes when everybody is silent. During: it talks through the line before it on purpose.");
                if (start != (int)l.start) directorDo = () => { l.start = (CueStart)start; scene.Touch(); };
                if (l.start != CueStart.Key)
                {
                    float d = Mathf.Round(Row(l.start == CueStart.After ? "Silence before it" : "Starts after", l.delay, 0f, SceneLine.MaxDelay, l.delay, "0.0' s'",
                                              l.start == CueStart.After ? "Seconds of silence between the line before it and this one." : "Seconds from the start of the line before it.") * 10f) / 10f;
                    if (d != l.delay) { l.delay = d; scene.Touch(); }
                }
                if (l.start == CueStart.With)
                {
                    bool cut = Look.Toggle(l.cut, "Interrupt the others");
                    Tip("On: whoever talks stops when this line starts. Off: both keep talking.");
                    if (cut != l.cut) { l.cut = cut; scene.Touch(); }
                }
            }

            string name = LineKeyName(i);
            KeyRow(name, l.key, k => { l.key = k; scene.Touch(); }, "A key that plays this line at any moment, whatever is next. The lines that follow it by themselves come along.");

            GUILayout.BeginHorizontal();
            GUI.enabled = on;
            if (GUILayout.Button("Preview")) directorDo = () => OnStage(x => x.Preview(l));
            Tip(on ? "Plays only this line. Your place in the scene doesn't change." : "Turn the scene on first, with the big button at the top.");
            GUI.enabled = true;
            if (GUILayout.Button("Add below")) directorDo = () => AddLine(scene.lines.IndexOf(l) + 1);
            Tip("Adds a new line right under this one.");
            if (GUILayout.Button("Copy"))
                directorDo = () =>
                {
                    SceneLine c = l.Clone();
                    c.key = HotKey.None;
                    scene.lines.Insert(scene.lines.IndexOf(l) + 1, c);
                    scene.Touch();
                    editing = c;
                };
            Tip("Makes the same line again under this one, without its key.");
            if (GUILayout.Button("Delete")) directorDo = () => { scene.lines.Remove(l); editing = null; scene.Touch(); };
            Tip("Deletes this line right away.");
            GUILayout.EndHorizontal();
        }

        private void StepSpeaker(SceneLine l, int step)
        {
            var who = new List<string> { SceneLine.Control };
            if (HasProbe) who.Add(SceneLine.Probe);
            foreach (string n in actors) who.Add("k:" + n);
            string to = Step(who.ToArray(), l.Mouth, step);
            bool k = to.StartsWith("k:", StringComparison.Ordinal);
            l.speaker = k ? SceneLine.Kerbal : to;
            l.kerbal = k ? to.Substring(2) : "";
        }

        /// <summary>Who can be picked. In a flight that is the ship first and then the ships within radio range, else everybody in the save.</summary>
        private void FindActors()
        {
            actors.Clear();
            try
            {
                if (flight != null)
                {
                    Vessel v = FlightGlobals.ready ? FlightGlobals.ActiveVessel : null;
                    if (v == null) return;
                    foreach (ProtoCrewMember p in v.RealCrew()) AddActor(p);
                    foreach (Vessel o in FlightGlobals.VesselsLoaded)
                        if (o != null && Vector3d.Distance(o.GetWorldPos3D(), v.GetWorldPos3D()) <= LonapseAddon.RadioGroupRange)
                            foreach (ProtoCrewMember p in o.RealCrew()) AddActor(p);
                    return;
                }
                Game g = HighLogic.CurrentGame;
                if (g != null && g.CrewRoster != null) foreach (ProtoCrewMember p in g.CrewRoster.Crew) AddActor(p);
            }
            catch (Exception e) { Log.WarnOnce("director-actors", "Director Mode: the kerbals can't be read, " + e.Message); }
        }

        private void AddActor(ProtoCrewMember p)
        {
            if (p != null && !actors.Contains(p.name)) actors.Add(p.name);
        }
    }
}
