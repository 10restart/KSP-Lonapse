// Director Mode, the part that proves it works in the game: one fixed scene with two kerbals, Mission Control and a probe.
// The stage lives outside the flight addon. A quickload, a revert and a switch to a ship far away load the flight scene again,
// and that destroys the addon with all its channels. The scene, its voices and its place in the script have to survive that.
// Not tested in game yet.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lonapse
{
    public sealed class SceneStage : MonoBehaviour
    {
        sealed class Cue
        {
            public string role, spanish, english;
            public CueStart start;
            public float offset, stress;
            public string voice = "calm", face = "none", cut, mood;
            public bool intercom;
            public float[] samples;       // kept, so every take sounds the same and a lost clip can be made again
            public AudioClip clip;
            public bool shared, asked;    // shared: the clip belongs to the clip library or the probe voices
            public string error;
            public float pitch = 1f;
        }

        const string RoleA = "a", RoleB = "b", RoleMc = "mc", RoleProbe = "probe";
        const float SkipFade = 0.12f, CutFade = 0.08f;
        const float RewindSeconds = 1f;      // game time that goes back this much is a quickload or a revert
        const KeyCode NextKey = KeyCode.O;

        static SceneStage instance;

        /// <summary>A scene is loaded: the automatic talk stays quiet.</summary>
        public static bool Active { get { return instance != null && instance.loaded; } }
        public static SceneStage Current { get { return instance; } }
        static readonly VoiceChannel[] None = new VoiceChannel[0];
        /// <summary>The channels with kerbals, for the mouths and the faces.</summary>
        public static VoiceChannel[] Speakers { get { return Active ? instance.crew : None; } }

        /// <summary>Mission Control of the scene, so the crew hears it. Null without a scene.</summary>
        public static VoiceChannel Control { get { return Active ? instance.control : null; } }

        public bool SubtitlesWithoutUi;
        public bool Paused { get; private set; }

        bool loaded, ready, playing, takeOpen, uiHidden, gamePaused;
        List<Cue> cues = new List<Cue>();
        readonly List<CueStart> starts = new List<CueStart>();
        readonly List<float> offsets = new List<float>(), lengths = new List<float>();
        readonly Dictionary<string, KerbalVoice> cast = new Dictionary<string, KerbalVoice>();
        VoiceChannel[] crew = None;
        VoiceChannel control, beep;
        VoiceChannel[] all = None;
        readonly Dictionary<VoiceChannel, string> roleOn = new Dictionary<VoiceChannel, string>();
        readonly Subtitles subtitles = new Subtitles();
        Settings settings;
        LonapseAddon lastHost;
        double lastUt;
        int generation;                      // a render for a scene that is closed is thrown away

        int block, next, takeStart;          // cue numbers: the block that played last, what Next plays, where this take began
        int started;                         // how many cues of the block have started
        float clock;
        float[] times = new float[0];

        public static SceneStage Ensure()
        {
            if (instance == null)
            {
                var go = new GameObject("Lonapse_SceneStage");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<SceneStage>();
                instance.useGUILayout = false;
            }
            return instance;
        }

        private void Awake()
        {
            GameEvents.onHideUI.Add(HideUi);
            GameEvents.onShowUI.Add(ShowUi);
        }

        private void OnDestroy()
        {
            GameEvents.onHideUI.Remove(HideUi);
            GameEvents.onShowUI.Remove(ShowUi);
        }

        void HideUi() { uiHidden = true; }
        void ShowUi() { uiHidden = false; }

        // ---------------- the scene ----------------

        /// <summary>Two voices through each other, an interruption and a long line to switch or quickload in.</summary>
        static List<Cue> TestScene()
        {
            return new List<Cue>
            {
                new Cue { role = RoleA, voice = "tense", face = "focused", stress = 0.4f,
                          english = "We are coming in too fast, I need more thrust from the engines right now.",
                          spanish = "Vamos demasiado rápido, necesito más empuje de los motores ahora mismo." },
                new Cue { role = RoleB, start = CueStart.With, offset = 1.2f, face = "happy",
                          english = "No, no, we are fine. Keep it steady, there is plenty of fuel left.",
                          spanish = "No, no, vamos bien. Mantén el rumbo, todavía queda mucho combustible." },
                new Cue { role = RoleMc, start = CueStart.After, offset = -0.8f, voice = "tense",
                          english = "Quiet, both of you. Read me your altitude.",
                          spanish = "Silencio los dos. Díganme la altitud." },

                new Cue { role = RoleA, intercom = true, face = "happy",
                          english = "Look at that view. I could sit here all day and just watch the mountains go by.",
                          spanish = "Mira qué vista. Podría quedarme aquí todo el día mirando pasar las montañas." },
                new Cue { role = RoleB, start = CueStart.After, offset = -1.6f, cut = RoleA, voice = "tense", face = "scared", stress = 0.9f, intercom = true,
                          english = "Never mind the mountains, watch the ground!",
                          spanish = "¡Olvida las montañas, cuidado con el suelo!" },
                new Cue { role = RoleProbe, start = CueStart.With, offset = 0.4f, mood = "scared", english = "[beeps nervously]" },

                new Cue { role = RoleMc,
                          english = "Listen carefully. We have looked at the numbers three times, and everybody here agrees. You can land, but only if you start the burn when I tell you.",
                          spanish = "Escuchen con atención. Hemos revisado los números tres veces y aquí todos están de acuerdo. Pueden aterrizar, pero solo si encienden los motores cuando yo lo diga." },
                new Cue { role = RoleA, start = CueStart.After, offset = 0.4f, face = "relieved",
                          english = "Understood. We are ready when you are.",
                          spanish = "Entendido. Estamos listos cuando ustedes digan." },
                new Cue { role = RoleProbe, start = CueStart.After, offset = 0.1f, mood = "happy", english = "[beeps happily]" },
            };
        }

        /// <summary>Loads the test scene and makes its voices. Gives null, or why it can't.</summary>
        public string Load(LonapseAddon host)
        {
            if (host == null || !host.Started) return "only in a flight";
            string why = RuntimeVoice.Missing("mc") ?? RuntimeVoice.Missing("m") ?? RuntimeVoice.Missing("f");
            if (why != null) return why;
            Close();
            settings = host.settings;
            subtitles.settings = settings;
            if (crew.Length == 0) MakeChannels();
            Cast();
            if (!cast.ContainsKey(RoleA) || !cast.ContainsKey(RoleB)) return "this save needs two kerbals";
            cues = TestScene();
            starts.Clear(); offsets.Clear(); lengths.Clear();
            foreach (Cue c in cues) { starts.Add(c.start); offsets.Add(c.offset); lengths.Add(0f); }
            block = next = takeStart = 0;
            lastHost = host;
            lastUt = Planetarium.GetUniversalTime();
            loaded = true;
            generation++;
            foreach (Cue c in cues) Prepare(c, host);
            Log.Info("Director Mode: scene loaded, " + cast[RoleA].displayName + " and " + cast[RoleB].displayName + ", " + cues.Count + " cues");
            return null;
        }

        public void Close()
        {
            if (loaded) Log.Info("Director Mode: scene closed");
            Silence(0f);
            loaded = ready = takeOpen = Paused = false;
            generation++;
            foreach (Cue c in cues) if (!c.shared && c.clip != null) Destroy(c.clip);
            cues.Clear();
            cast.Clear();
        }

        /// <summary>Two kerbals: from the active ship first, then from ships nearby, then anybody in the save. The last one is a
        /// voice without a face, which is normal in a film. The cast and its pitches stay the same after a switch.</summary>
        void Cast()
        {
            cast.Clear();
            var names = new List<string>();
            Vessel v = FlightGlobals.ActiveVessel;
            if (v != null) foreach (ProtoCrewMember p in v.RealCrew()) AddName(names, p);
            foreach (Vessel o in FlightGlobals.VesselsLoaded) if (o != null) foreach (ProtoCrewMember p in o.RealCrew()) AddName(names, p);
            Game g = HighLogic.CurrentGame;
            if (g != null && g.CrewRoster != null) foreach (ProtoCrewMember p in g.CrewRoster.Crew) AddName(names, p);
            foreach (string n in names)
            {
                KerbalVoice k = SpaceCenterTalk.VoiceOf(n, settings.personalityEffects);
                if (k == null) continue;
                cast[cast.Count == 0 ? RoleA : RoleB] = k;
                if (cast.Count == 2) break;
            }
            foreach (bool female in new[] { false, true })
            {
                var group = new List<KerbalVoice>();
                foreach (KerbalVoice k in cast.Values) if (k.isFemale == female) group.Add(k);
                float[] mul = DcMath.SpreadPitches(group.ConvertAll(k => k.basePitch).ToArray(), CrewRoster.CrewPitchGap,
                                                   DcMath.CrewFloor(female), DcMath.CrewSpreadMax);
                for (int i = 0; i < group.Count; i++) group[i].pitchSpread = mul[i];
            }
        }

        static void AddName(List<string> names, ProtoCrewMember p)
        {
            if (p != null && !names.Contains(p.name)) names.Add(p.name);
        }

        // ---------------- voices ----------------

        void Prepare(Cue c, LonapseAddon host)
        {
            if (c.role == RoleProbe) { c.clip = Beep(host, c.mood); c.shared = true; if (c.clip == null) c.error = "no beep"; return; }
            KerbalVoice k;
            cast.TryGetValue(c.role, out k);
            string who = k == null ? "mc" : k.isFemale ? "f" : "m";
            // KindFor gives the tower for Mission Control near a runway, and a scene says itself who talks
            string kind = c.voice == "calm" ? who : who + "." + c.voice;
            if (k != null) c.pitch = ChatterDirector.CrewPlaybackPitch(settings.tuning, k, k.Pitch, c.stress, 0f, false);
            int asked = generation;
            c.asked = true;
            RuntimeVoice.Shared.RequestKept(kind, c.spanish, c.english, r =>
            {
                if (asked != generation) { if (r.clip != null) Destroy(r.clip); return; }
                c.asked = false;
                c.clip = r.clip;
                c.samples = r.samples;
                if (r.clip == null) c.error = r.error ?? "Piper gave no clip";
            });
        }

        AudioClip Beep(LonapseAddon host, string mood)
        {
            var rng = new System.Random(1);
            ProbeVoiceRegistry voices = ProbeVoiceRegistry.Build(LonapseAddon.ReadConfigVoices(), settings.probeVoices);
            ProbeVoiceSpec v = host.probeVoice ?? voices.Get(ProbeCores.Keys[0]);
            if (v == null) return null;
            if (voices.UsesStockClips(v)) return ClipLibrary.Next(ProbeCores.Folder(v.Name, mood), rng);
            return ProbeVoiceBank.Next(v, mood, rng) ?? ClipLibrary.Next(ProbeCores.Folder(v.Lines, mood), rng);
        }

        void MakeChannels()
        {
            Tuning tu = settings.tuning;
            crew = new VoiceChannel[4];
            for (int i = 0; i < crew.Length; i++)
                crew[i] = new VoiceChannel(transform, "stageCrew" + i, ChannelKind.Crew, 32, tu.crewHp, tu.crewLpCalm, 0f, true);
            control = new VoiceChannel(transform, "stageControl", ChannelKind.Control, 32, tu.controlHp, tu.controlLp, tu.controlDistortion, false);
            beep = new VoiceChannel(transform, "stageBeep", ChannelKind.Beep, 40, 250f, 6000f, 0.08f, false);
            var list = new List<VoiceChannel>(crew) { control, beep };
            all = list.ToArray();
        }

        // ---------------- the controls ----------------

        /// <summary>Plays the next block. While a block plays, it skips the rest of it.</summary>
        public void Next()
        {
            if (!loaded || !ready) return;
            if (next >= cues.Count) { if (playing) Silence(SkipFade); return; }
            if (!takeOpen) { takeOpen = true; takeStart = next; }
            Begin(next);
        }

        public void Repeat()
        {
            if (loaded && ready) Begin(block);
        }

        /// <summary>Stops and goes back to where this take began.</summary>
        public void StopTake()
        {
            if (!loaded) return;
            Silence(SkipFade);
            Rewind();
        }

        public void TogglePause()
        {
            if (!loaded) return;
            Paused = !Paused;
            HoldChannels();
        }

        void Rewind()
        {
            block = next = takeStart;
            takeOpen = false;
        }

        void Begin(int cue)
        {
            Silence(SkipFade);
            Paused = false;
            HoldChannels();
            block = cue;
            next = SceneTiming.BlockEnd(starts, cue);
            for (int i = cue; i < next; i++) lengths[i] = LengthOf(cues[i]);
            times = SceneTiming.Times(starts, offsets, lengths, cue);
            started = 0;
            clock = 0f;
            playing = true;
            Log.Info("Director Mode: cues " + (cue + 1) + " to " + next + " play");
        }

        /// <summary>Stops every line. A short fade, because a hard stop clicks.</summary>
        void Silence(float fade)
        {
            playing = false;
            foreach (VoiceChannel c in all) if (fade > 0f && !c.paused) c.FadeOutOnce(fade); else c.Stop();
            subtitles.Clear();
        }

        void HoldChannels()
        {
            foreach (VoiceChannel c in all) if (Paused || gamePaused) c.Pause(); else c.UnPause();
        }

        // ---------------- every frame ----------------

        private void Update()
        {
            if (!loaded) return;
            try { Tick(Mathf.Max(0f, Time.unscaledDeltaTime)); }
            catch (Exception e) { Log.Exception("SceneStage.Update", e); Close(); }
        }

        void Tick(float dt)
        {
            if (HighLogic.LoadedScene == GameScenes.MAINMENU) { Close(); return; }
            LonapseAddon host = LonapseAddon.Instance;
            if (host == null || !host.Started || !FlightGlobals.ready)
            {
                if (playing || Busy()) { Log.Info("Director Mode: the flight scene goes away while cues " + (block + 1) + " to " + next + " play"); Silence(0f); next = block; }
                return;
            }
            if (!ReferenceEquals(host, lastHost)) CameBack(host);
            // never lower: a quickload may set the clock back just before the old flight scene goes
            lastUt = Math.Max(lastUt, Planetarium.GetUniversalTime());

            if (!ready && cues.TrueForAll(c => !c.asked))
            {
                ready = true;
                int bad = 0;
                foreach (Cue c in cues) if (c.error != null) { bad++; Log.Warn("Director Mode: a cue has no sound, " + c.error); }
                Log.Info("Director Mode: voices ready" + (bad > 0 ? ", " + bad + " missing" : ""));
            }

            if (host.paused != gamePaused) { gamePaused = host.paused; HoldChannels(); }
            bool alt = LonapseAddon.ModifierHeld(KeyCode.LeftAlt);
            if (alt && Input.GetKeyDown(NextKey) && !InputLocks.Block("next cue")) Next();

            if (playing && !Paused && !gamePaused)
            {
                // the real time of the frame and no limit on it, because the sound goes on during a hitch too
                clock += dt;
                while (started < times.Length && StartNow()) { }
                if (started == times.Length && !Busy())
                {
                    playing = false;
                    Log.Info("Director Mode: " + (next < cues.Count ? "waits for the key" : "end of the scene"));
                }
            }
            UpdateChannels(host, dt);
        }

        /// <summary>The flight scene is new. Time that went back means the player does the shot again.</summary>
        void CameBack(LonapseAddon host)
        {
            double ut = Planetarium.GetUniversalTime();
            bool again = ut < lastUt - RewindSeconds;
            lastHost = host;
            settings = host.settings;
            subtitles.settings = settings;
            uiHidden = Paused = gamePaused = false;
            if (again) Rewind();
            int lost = 0;
            foreach (Cue c in cues) if (!c.shared && c.samples != null && c.clip == null) lost++;
            Log.Info("Director Mode: back in flight, game time " + lastUt.ToString("0.0") + " to " + ut.ToString("0.0") + " s, "
                     + (again ? "back to the start of the take" : "same place") + ", next is cue " + (next + 1) + ", " + lost + " clip(s) lost");
            lastUt = ut;
        }

        /// <summary>Starts every cue that is due. False when the first one that waits is not. A later cue can be due before it,
        /// because of a negative offset, so this picks the earliest.</summary>
        bool StartNow()
        {
            int at = -1;
            for (int i = 0; i < times.Length; i++)
                if (times[i] >= 0f && (at < 0 || times[i] < times[at])) at = i;
            if (at < 0 || times[at] > clock) return false;
            float late = clock - times[at];
            times[at] = -1f;
            started++;
            Play(cues[block + at], late);
            return true;
        }

        bool Busy()
        {
            foreach (VoiceChannel c in all) if (c.Busy && !c.FadingOut) return true;
            return false;
        }

        static float LengthOf(Cue c)
        {
            if (c.clip != null) return c.clip.length / c.pitch;
            return c.samples != null ? c.samples.Length / (float)RuntimeSpeech.OutRate / c.pitch : 0f;
        }

        void Play(Cue c, float late)
        {
            if (c.clip == null && c.samples != null)
            {
                Log.Info("Director Mode: a clip was gone, made again from its samples");
                c.clip = AudioClip.Create("scene", c.samples.Length, 1, RuntimeSpeech.OutRate, false);
                c.clip.SetData(c.samples, 0);
            }
            if (c.clip == null) return;
            // one role has one mouth, so its new line ends the old one
            foreach (VoiceChannel o in all)
            {
                string role;
                if (o.Busy && roleOn.TryGetValue(o, out role) && (role == c.cut || role == c.role)) o.FadeOutOnce(CutFade);
            }
            VoiceChannel ch = c.role == RoleProbe ? beep : c.role == RoleMc ? control : Free();
            if (ch == null) { Log.Warn("Director Mode: no free channel for " + c.english); return; }
            Tuning tu = settings.tuning;
            KerbalVoice k;
            cast.TryGetValue(c.role, out k);
            var entry = new PhraseEntry { ClipKey = "scene", Event = "scene", Severity = "chatter", Band = c.voice, Role = k != null ? "crew" : c.role,
                                          Emotion = c.face, English = c.english, Spanish = c.spanish };
            if (k != null)
            {
                k.sk = c.stress;
                ch.SetPreset(c.intercom, tu, false, k.isFemale);
                ch.Play(c.clip, DcMath.CrewVolume(c.stress), c.pitch, false, 0f);
                ch.speaker = k;
                ch.tremRate = k.tremRate;
                if (c.intercom) ch.SetIntercomFilters(k.timbre, 0f, tu);
                else
                {
                    ch.SetCrewFilters(c.stress, k.timbre, 0f, tu);
                    ch.SetRadioVoice(OnEva(k.name) ? RadioVoice.Helmet : RadioVoice.Headset);
                }
            }
            else if (c.role == RoleMc)
            {
                ch.Play(c.clip, DcMath.McVolume, c.pitch, false, 0f);
                ch.SetRadioVoice(RadioVoice.Control);
                ch.baseDistortion = tu.controlDistortion;
            }
            else
            {
                ch.Play(c.clip, 0.7f, 1f, false, 0f);
                ch.probeBeep = true;
                ch.baseDistortion = 0f;
            }
            if (c.role != RoleProbe) { ch.boost = MixMath.DbToLin(settings.voiceBoostDb); ch.compressor = settings.voiceCompressor; }
            ch.SetLine(entry, entry);
            roleOn[ch] = c.role;
            string who = k != null ? k.displayName : c.role == RoleMc ? "MC" : "Probe";
            subtitles.Show(who, c.english, ch.duration);
            int talking = 0;
            foreach (VoiceChannel o in all) if (o.Busy && !o.FadingOut) talking++;
            Log.Info("Director Mode: " + who + " at " + clock.ToString("0.00") + " s, " + (late * 1000f).ToString("0") + " ms late, "
                     + ch.duration.ToString("0.0") + " s long, " + talking + " at once");
        }

        VoiceChannel Free()
        {
            foreach (VoiceChannel c in crew) if (!c.Busy) return c;
            return null;
        }

        static bool OnEva(string name)
        {
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
                if (v != null && v.isEVA) foreach (ProtoCrewMember p in v.RealCrew()) if (p != null && p.name == name) return true;
            return false;
        }

        void UpdateChannels(LonapseAddon host, float dt)
        {
            Settings s = settings;
            float level = s.enabled && !s.muted ? s.masterVolume * host.gameGain : 0f;
            foreach (VoiceChannel c in all)
            {
                c.SetDsp(s.useDsp);
                float volume = c.kind == ChannelKind.Crew ? c.intercom ? s.intercomVolume : s.crewVolume
                             : c.kind == ChannelKind.Control ? s.controlVolume : Math.Min(s.beepVolume, 1f);
                if (c.kind == ChannelKind.Beep) c.userGain = Math.Max(1f, s.beepVolume);
                c.Update(Mathf.Min(dt, 0.1f), volume, level);
            }
        }

        private void OnGUI()
        {
            if (!loaded || settings == null || !settings.subtitles || uiHidden && !SubtitlesWithoutUi) return;
            if (LonapseAddon.Instance == null) return;
            try { subtitles.Draw(); }
            catch (Exception e) { Log.WarnOnce("stage-subtitles", "Director Mode subtitles: " + e.Message); }
        }

        public string Status
        {
            get
            {
                if (!loaded) return "No scene loaded.";
                if (!ready) return "The voices are being made.";
                string what = Paused ? "Paused" : playing ? "Cues " + (block + 1) + " to " + next + " play" : next < cues.Count ? "Waits for Next" : "End of the scene";
                return what + ". Next is " + (next < cues.Count ? "cue " + (next + 1) + " of " + cues.Count : "nothing") + ". "
                       + cast[RoleA].displayName + " and " + cast[RoleB].displayName + ".";
            }
        }
    }
}
