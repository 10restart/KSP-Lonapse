// The screams, gasps and whimpers. ScreamRules and GaspRules decide when, this file picks who and plays the recording with the voice profile of that
// kerbal. A probe shrieks with its own beeps.
using System;
using UnityEngine;

namespace Lonapse
{
    public partial class ChatterDirector
    {
        const string ScreamKey = "scream";          // phraseKey of a channel that plays one
        const string GaspKey = "gasp";              // and of one that plays a gasp or a whimper, static does not cut those
        const float GaspGain = 0.7f;                // next to a scream
        const float JetpackAccel = 3f, JetpackSpeed = 600f;   // about what a full jetpack can do, not measured

        readonly ScreamRules screams = new ScreamRules();
        readonly GaspRules gasps = new GaspRules();
        Vessel screamVessel;
        bool screamPartLost, gaspHardDock;
        struct ScreamTurn { public KerbalVoice who; public Scream kind; public float at, gain; }
        readonly System.Collections.Generic.List<ScreamTurn> screamTurns = new System.Collections.Generic.List<ScreamTurn>();   // in a crash everybody screams, not all in the same instant
        bool wasCertain;

        /// <summary>They are about to crash and nothing helps anymore. No normal line starts now.</summary>
        bool CrashCertain { get { return screams.Certain; } }

        /// <summary>From the addon: a part of the active ship was destroyed.</summary>
        public void ScreamPartLost() { screamPartLost = true; }

        /// <summary>From the addon: the ship docked much too fast.</summary>
        public void GaspHardDock() { gaspHardDock = true; }

        /// <summary>A scream sounds now. When the ship is gone, static cuts it off.</summary>
        public bool ScreamOnAir
        {
            get
            {
                foreach (VoiceChannel c in host.crew) if (c.Busy && c.phraseKey == ScreamKey) return true;
                return host.beep[1].Busy && host.beep[1].phraseKey == ScreamKey;
            }
        }

        /// <summary>A badass kerbal never screams, with the personality on.</summary>
        bool CanScream(KerbalVoice k)
        {
            return k != null && !k.away && !k.outDueToG && !(Effects && k.persona.badass);
        }

        void ScreamTick(float dt)
        {
            Vessel v = ActiveVessel;
            if (!ReferenceEquals(v, screamVessel)) { screamVessel = v; screams.Reset(); gasps.Reset(); screamPartLost = gaspHardDock = false; screamTurns.Clear(); wasCertain = false; }
            FlightSample s = host.sample;
            bool lost = screamPartLost;
            bool dock = gaspHardDock;
            screamPartLost = gaspHardDock = false;
            if (v == null) return;
            var i = new ScreamInput
            {
                ready = host.settings.screams && s.valid && !s.packed && !host.railsWarp && host.CanStartAudio && v.vesselType != VesselType.Debris,
                down = s.landed || v.LandedOrSplashed, partLost = lost && !s.eva, plane = s.plane, air = s.atmDensity > 0,
                chuteOpen = s.chuteOpen || s.mainArmed, chutePacked = s.chuteStowed && s.atmDepth > 0,
                height = s.h, vs = s.vs, gravity = s.gravity,
                stopAccel = s.eva ? (s.evaPropFrac > 0.02 ? JetpackAccel : 0) : host.stress.stopAccel,
                stopSpeed = s.eva ? JetpackSpeed * s.evaPropFrac : host.stress.stopSpeed,
                spinTime = s.eva ? 0 : host.stress.lossOfControlTime,
            };
            Scream kind = screams.Update(i, dt);
            if (CrashCertain && !wasCertain)
            {
                Log.Info("Scream: the crash is certain, the talk stops");
                // also a mayday (AlarmOnAir), nobody calls that in with seconds to go
                PreemptChatter(false);
            }
            if (!CrashCertain && wasCertain && !i.down) screamTurns.Clear();   // saved
            wasCertain = CrashCertain;
            if (kind != Scream.None)
            {
                Log.Info("Scream: " + kind + " at " + s.h.ToString("0") + " m, vs " + s.vs.ToString("0.0") + ", "
                         + ScreamRules.TimeLeft(i).ToString("0.0") + " s to the ground");
                if (host.probeMode) ProbeScream(kind);
                else CrewScream(kind);
            }
            GaspTick(v, s, i, dock, dt);
            for (int n = screamTurns.Count - 1; n >= 0; n--)
            {
                ScreamTurn turn = screamTurns[n];
                if (clock < turn.at) continue;
                screamTurns.RemoveAt(n);
                if (host.CanStartAudio && !turn.who.outDueToG) PlayScream(turn.kind, turn.who, turn.gain);
            }
        }

        void GaspTick(Vessel v, FlightSample s, ScreamInput ship, bool dock, float dt)
        {
            ship.ready &= !s.eva;   // there is no cabin to hear it in
            bool silent = Idle && !IntercomAudible && !AlarmOnAir && !MaydayWaits;
            Scream kind = gasps.Update(new GaspInput
            {
                ship = ship, screamed = ScreamOnAir, hardDock = dock, silent = silent, stress = host.stress.stress,
                engineOut = s.engineOut || (s.plane && s.planeEngineOut),
                wreck = AftermathOn && !OnlyDamaged && aftermath.Kind != AftermathKind.Loss && ship.down && InWreck(v),
            }, dt);
            if (kind == Scream.None) return;
            Log.Info("Scream: " + kind + " at " + s.h.ToString("0") + " m, vs " + s.vs.ToString("0.0") + ", stress " + host.stress.stress.ToString("0.00"));
            if (AlarmOnAir) return;
            if (host.probeMode) { ProbeGasp(kind); return; }
            KerbalVoice k = PickGasper(kind);
            if (k == null) { Log.Info("Scream: nobody has a " + kind); return; }
            PlayScream(kind, k);
        }

        /// <summary>A badass gasps like everybody else, but never whimpers.</summary>
        KerbalVoice PickGasper(Scream kind)
        {
            Predicate<KerbalVoice> ok = k => (kind == Scream.Gasp ? k != null && !k.away && !k.outDueToG : CanScream(k)) && !Talks(k)
                                             && cool.Ready("gasp:" + k.CooldownKey, clock, Tu.screamCooldown);
            KerbalVoice nervous = rng.NextDouble() < (kind == Scream.Whimper ? 0.8 : 0.5)
                ? KerbalVoice.PickWithTrait(host.roster.voices, null, null, rng, k => ok(k) && k.persona.nervous) : null;
            return nervous ?? KerbalVoice.PickWithTrait(host.roster.voices, null, null, rng, ok);
        }

        bool Talks(KerbalVoice k)
        {
            foreach (VoiceChannel c in host.crew) if (c.Busy && ReferenceEquals(c.speaker, k)) return true;
            return false;
        }

        KerbalVoice PickScreamer()
        {
            // whoever calls the mayday finishes it
            Predicate<KerbalVoice> ok = k => CanScream(k) && (!AlarmOnAir || !Talks(k)) && (cool.Ready("scream:" + k.CooldownKey, clock, Tu.screamCooldown));
            KerbalVoice nervous = rng.NextDouble() < 0.6 ? KerbalVoice.PickWithTrait(host.roster.voices, null, null, rng, k => ok(k) && k.persona.nervous) : null;
            return nervous ?? KerbalVoice.PickWithTrait(host.roster.voices, null, null, rng, ok);
        }

        void CrewScream(Scream kind)
        {
            if (kind != Scream.Fall && kind != Scream.Impact)
            {
                KerbalVoice k = PickScreamer();
                if (k == null) Log.Info("Scream: nobody screams");
                else PlayScream(kind, k);
                return;
            }
            // Everybody aboard. A badass stays cool until the last second, then that one screams too.
            screamTurns.Clear();
            var all = new System.Collections.Generic.List<KerbalVoice>();
            foreach (KerbalVoice k in host.roster.voices)
                if (k != null && !k.away && !k.outDueToG && (kind == Scream.Impact || CanScream(k))) all.Insert(rng.Next(all.Count + 1), k);
            if (all.Count == 0) { Log.Info("Scream: nobody screams"); return; }
            int most = Math.Min(all.Count, host.crew.Length);
            // together they are not much louder than one
            float gain = 1f / (float)Math.Pow(most, 0.35);
            for (int n = 0; n < most; n++)
                screamTurns.Add(new ScreamTurn { who = all[n], kind = kind, gain = gain, at = clock + (n == 0 ? 0f : U(0.03f, kind == Scream.Impact ? 0.3f : 0.7f)) });
        }

        bool PlayScream(Scream kind, KerbalVoice k, float gain = 1f)
        {
            Settings cfg = host.settings;
            // in a blackout only the cabin hears it
            bool small = kind == Scream.Gasp || kind == Scream.Whimper;   // only for the cabin, except after a crash
            bool radio = cfg.radioEnabled && !radioSilent && !InBlackoutPhase && (!small || (kind == Scream.Whimper && gasps.Survivors));
            if (!radio && (!cfg.intercomEnabled || host.evaMode)) return false;
            AudioClip clip = ClipLibrary.Next(ScreamRules.Folder(kind, k.isFemale), rng);
            if (clip == null) return false;
            // the own line or the scream before this one ends here
            VoiceChannel c = null;
            foreach (VoiceChannel own in host.crew) if (own.Busy && ReferenceEquals(own.speaker, k)) c = own;
            c = c ?? FreeCrewChannel();
            if (c == null && kind == Scream.Impact)
                foreach (VoiceChannel x in host.crew) if (x.phraseKey != ScreamKey) { c = x; break; }
            if (c == null) { Log.Info("Scream: no free channel"); return false; }
            Tuning tu = Tu;
            float gs = host.stress.gStrain;
            // the profile of the kerbal, and a little different every time because there are only a few recordings
            float pitch = CrewPlaybackPitch(k, k.Pitch, k.sk, gs, true) * U(0.96f, 1.04f);
            c.SetPreset(!radio, tu, cfg.intercomRadioFx, k.isFemale);
            c.Play(clip, DcMath.CrewVolume(1f) * DcMath.PanicClipGain * (small ? GaspGain : gain), pitch, false, 0f);
            c.recordedPanic = true;
            c.speaker = k;
            c.boost = VoiceBoost * cfg.screamVolume;
            c.compressor = cfg.voiceCompressor;
            c.phraseKey = small ? GaspKey : ScreamKey;
            c.tremRate = k.tremRate;
            if (radio) { c.SetCrewFilters(1f, k.timbre, gs, tu); ApplyProfile(c); StartCrewBed(); }
            else if (c.radioFx) { RadioFxFilters(c, k, gs, tu); StartCrewBed(); }
            else c.SetIntercomFilters(k.timbre, gs, tu);
            cool.Stamp((small ? "gasp:" : "scream:") + k.CooldownKey, clock);
            StampLine(k, radio);
            holdUntil = Math.Max(holdUntil, clock + c.duration + 0.5f);
            if (cfg.subtitles && host.subtitles != null) host.subtitles.Show(k.displayName, ScreamRules.Subtitle(kind), c.duration);
            lastLine = k.displayName + ": " + ScreamKey + " " + kind;
            Audit.Add("crew " + lastLine);
            Log.Info("Scream from " + k.displayName + ": " + c.clipName + ", pitch " + pitch.ToString("0.00"));
            return true;
        }

        /// <summary>A short startled chirp, or a slow and low one that sounds sad.</summary>
        void ProbeGasp(Scream kind)
        {
            VoiceChannel b = host.beep[1];
            if (!ProbeLink || ProbeAsleep || !host.settings.radioEnabled || radioSilent || b.Busy) return;
            bool gasp = kind == Scream.Gasp;
            AudioClip clip = host.settings.beepsEnabled ? VoiceClip(host.probeVoice, gasp ? "curious" : "sleepy") : null;
            string text = gasp ? "[beeps, startled]" : "[beeps sadly]";
            if (clip == null) { ShowProbeSubtitle(host.ProbeDisplayName, text, 2.5f); return; }
            RadioProfile p = Profile;
            b.SetBand(p.HighPassHz, p.LowPassHz);
            b.Play(clip, 0.6f, gasp ? 1.4f : 0.85f, false, 0f);
            b.probeBeep = true;
            b.phraseKey = GaspKey;
            b.dropout = host.Dropout;
            StartProbeCarrier();
            holdUntil = Math.Max(holdUntil, clock + b.duration + 0.5f);
            ShowProbeSubtitle(host.ProbeDisplayName, text, b.duration + 1f);
            Log.Info("Scream from the probe: " + kind + ", " + b.clipName);
        }

        /// <summary>The scared trill of the probe, higher and broken up. The closer to the ground the worse.</summary>
        void ProbeScream(Scream kind)
        {
            if (!ProbeLink || ProbeAsleep || !host.settings.radioEnabled || radioSilent) return;
            VoiceChannel b = host.beep[1];
            if (b.Busy && kind != Scream.Impact) return;
            string who = host.ProbeDisplayName;
            AudioClip clip = host.settings.beepsEnabled ? VoiceClip(host.probeVoice, ProbeRules.ScaredMood) : null;
            if (clip == null) { ShowProbeSubtitle(who, "[beeps in panic]", 2.5f); return; }
            if (kind == Scream.Impact && !AlarmOnAir) PreemptChatter(false);
            RadioProfile p = Profile;
            b.SetBand(p.HighPassHz, p.LowPassHz);
            b.Play(clip, 0.8f, kind == Scream.Impact ? 1.5f : kind == Scream.Fall ? 1.35f : 1.25f, false, 0f);
            b.probeBeep = true;
            b.phraseKey = ScreamKey;
            b.baseDistortion = 0.3f;
            b.dropout = Math.Max(host.Dropout, kind == Scream.Impact ? 0.6f : 0.25f);
            StartProbeCarrier();
            holdUntil = Math.Max(holdUntil, clock + b.duration + 0.5f);
            ShowProbeSubtitle(who, "[beeps in panic]", b.duration + 1f);
            Log.Info("Scream from the probe: " + b.clipName);
        }
    }
}
