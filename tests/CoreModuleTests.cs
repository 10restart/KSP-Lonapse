// Offline tests for the small core modules, the cabin sound, the key locks and the event watchers. Part of Tests.cs, run with tests/run.sh.
using System;
using System.Collections.Generic;
using Lonapse;

public static partial class Tests
{
    static KeyValuePair<string, ulong> Lock(string id, ulong mask) { return new KeyValuePair<string, ulong>(id, mask); }

    // the masks are the values of ControlTypes in KSP 1.12
    static void InputLockTests()
    {
        const ulong Pause = 0x40, Staging = 0x80, Throttle = 0x10, Camera = 0x100, All = ulong.MaxValue, Keyboard = 0x47073E0FFFFEFFD;
        const ulong ShipControls = ~(0x30000000000000UL | Pause | Camera | 0x400 | 0x800 | 0x4000 | 0x8000 | 0x10000 | 0x8000000000000UL | 0x380000000000000UL);
        string free = InputLocks.TypingLock(new[] { Lock("manualStageLock", Staging), Lock("vessel_noControl", ShipControls), Lock("ProbeControlRoom", Camera), Lock("pause", Pause) });
        Check(free == null && InputLocks.TypingLock(new KeyValuePair<string, ulong>[0]) == null, "hotkeys: a stage lock, a probe without control or a camera lock does not stop them", free);
        Check(InputLocks.TypingLock(new[] { Lock("stage", Staging), Lock("text", All) }) == "text" && InputLocks.TypingLock(new[] { Lock("name", Keyboard) }) == "name",
              "hotkeys: typing in a text field does stop them", null);
    }

    static void CabinTests()
    {
        // full batteries, 100 EC capacity, the power events need 5
        CabinAmbience c = new CabinAmbience();
        c.Step(false, true, 1.0, 100, 5);
        Check(!c.LoopWanted && !c.PowerDownNow, "cabin: outside IVA no sound", null);
        c.Step(true, true, 1.0, 100, 5);
        Check(c.LoopWanted && c.FadeIn == CabinAmbience.FadeInIva, "cabin: into IVA with power the loop fades in", null);
        c.Step(true, true, 0.005, 100, 5);
        Check(c.LoopWanted && c.Powered, "cabin: low batteries but not flat keep the fans going", null);
        c.Step(true, true, 0.0, 100, 5);
        Check(!c.LoopWanted && c.PowerDownNow && !c.Powered, "cabin: flat batteries give the power down once", null);
        c.Step(true, true, 0.0, 100, 5);
        Check(!c.LoopWanted && !c.PowerDownNow, "cabin: the power down plays only once", null);
        c.Step(true, true, 0.005, 100, 5);
        Check(!c.LoopWanted, "cabin: a trickle of charge does not bring the fans back (hysteresis)", null);
        c.Step(true, true, 0.05, 100, 5);
        Check(c.LoopWanted && c.FadeIn == CabinAmbience.FadeInPowerBack, "cabin: power back, the fans spin up slowly", null);

        CabinAmbience q = new CabinAmbience();
        q.Step(true, true, 0.0, 100, 5);
        Check(!q.LoopWanted && !q.PowerDownNow, "cabin: into IVA without power stays quiet, nothing to spin down", null);
        q.Step(false, true, 0.0, 100, 5);
        q.Step(false, true, 1.0, 100, 5);
        q.Step(true, true, 1.0, 100, 5);
        Check(q.LoopWanted && q.FadeIn == CabinAmbience.FadeInIva, "cabin: charged outside IVA, back in IVA the normal fade", null);

        CabinAmbience small = new CabinAmbience();
        small.Step(true, true, 0.0, 2, 5);
        Check(small.LoopWanted && small.Powered, "cabin: less capacity than the power events need counts as powered", null);
        small.Step(true, false, 0.0, 100, 5);
        Check(small.LoopWanted, "cabin: an invalid sample keeps the last power state", null);
        small.Step(false, true, 1.0, 100, 5);
        Check(!small.LoopWanted && !small.PowerDownNow, "cabin: leaving IVA never plays the power down", null);
    }

    static void ReviewFixTests()
    {
        // event max age: science 600 s, soi 120 s at most, crew_lost keeps eventMaxAge
        Check(EventWatchers.MaxAgeFor(EventWatchers.Science, 600f, 600f) == 600f && EventWatchers.MaxAgeFor(EventWatchers.Science, 0f, 900f) == 600f,
              "events: science max age capped at 600 s", null);
        Check(EventWatchers.MaxAgeFor(EventWatchers.SoiEnter, 600f, 600f) == 120f && EventWatchers.MaxAgeFor(EventWatchers.SoiEnter, -1f, 600f) == 120f,
              "events: soi_enter max age capped at 120 s", null);
        Check(EventWatchers.MaxAgeFor(EventWatchers.Science, 30f, 600f) == 30f && EventWatchers.MaxAgeFor(EventWatchers.SoiEnter, 60f, 30f) == 60f,
              "events: a shorter requested max age stays", null);
        Check(EventWatchers.MaxAgeFor(EventWatchers.CrewLost, 600f, 600f) == 600f && EventWatchers.MaxAgeFor(EventWatchers.CrewLost, 0f, 900f) == 900f,
              "events: crew_lost keeps eventMaxAge", null);
        Check(EventWatchers.MaxAgeFor(EventWatchers.PartLost, EventWatchers.PartLostMaxAge, 600f) == EventWatchers.PartLostMaxAge
              && EventWatchers.MaxAgeFor(EventWatchers.SignalBack, EventWatchers.SignalMaxAge, 600f) == EventWatchers.SignalMaxAge,
              "events: part_lost and signal keep their own max age", null);
        SoiWatcherCheck();
        ScienceWatcherCheck();

        // debug topic cycle: "" first, every science topic and home once, never "any"
        string[] tc = PhraseTable.TopicCycle();
        bool allIn = true;
        foreach (string t in PhraseTable.ScienceTopics) if (t != "any" && Array.IndexOf(tc, t) < 0) allIn = false;
        var seen = new HashSet<string>(tc);
        Check(tc.Length > 0 && tc[0] == "" && allIn && Array.IndexOf(tc, "home") >= 0 && Array.IndexOf(tc, "any") < 0 && seen.Count == tc.Length,
              "debug: topic cycle has any, the science topics and home, each once", tc.Length + " entries");

        // expression override read-back
        Check(FaceMath.OverrideHeld(0.25f, 0.25f) && FaceMath.OverrideHeld(0.25f + 0.5f * FaceMath.OverrideEps, 0.25f),
              "face: override held when the read-back equals the write", null);
        Check(!FaceMath.OverrideHeld(0.1f, 0.25f) && !FaceMath.OverrideHeld(float.NaN, 0.25f) && !FaceMath.OverrideHeld(0.25f, float.NaN),
              "face: override lost on another value or NaN", null);

        // badass mood only with personalityEffects (the persona flag, not the raw isBadass)
        KerbalVoice b = KerbalVoice.Create("Badass Kerman", 0.5f, 0.5f, false);
        b.isBadass = true;
        b.ApplyPersona(new Persona(0.5f, 0.5f, true, false, "Pilot"), true);
        bool on = b.BadassEffective;
        b.ApplyPersona(new Persona(0.5f, 0.5f, true, false, "Pilot"), false);
        bool off = b.BadassEffective;
        KerbalVoice n = KerbalVoice.Create("Plain Kerman", 0.5f, 0.5f, false);
        n.isBadass = true; // raw flag set, but no badass persona applied
        n.ApplyPersona(new Persona(0.5f, 0.5f, false, false, "Pilot"), true);
        Check(on && !off && !n.BadassEffective, "face: badass mood needs the persona flag and personalityEffects", on + " " + off + " " + n.BadassEffective);
    }

    static void SoiWatcherCheck()
    {
        SoiWatcher w = new SoiWatcher();
        EventRequest r;
        bool ok = w.OnSoiChange(0.0, "Mun", "mun", false, 60.0, EventWatchers.MaxAgeFor(EventWatchers.SoiEnter, 600f, 600f), out r);
        Check(ok && r.maxAge == 120f, "events: soi_enter request carries the 120 s max age", ok ? r.maxAge.ToString() : "no request");
    }

    static void ScienceWatcherCheck()
    {
        ScienceWatcher w = new ScienceWatcher();
        EventRequest r;
        bool ok = w.OnExperiment(0.0, "crewReport@KerbinSrfLanded", "kerbin", 30.0, 300.0, EventWatchers.MaxAgeFor(EventWatchers.Science, 600f, 600f), out r);
        Check(ok && r.maxAge == 600f, "events: science request carries the 600 s max age", ok ? r.maxAge.ToString() : "no request");
    }

    // ==== pure core modules (Pacing, MixMath, SignalMath, RadioProfile, DescentSequence, ThrottleWatch, Audit) ====
    static class CoreModuleTests
    {
        static double MagDb(double[] c, double f, double sr)
        {
            double w = 2.0 * Math.PI * f / sr;
            double re1 = Math.Cos(w), im1 = -Math.Sin(w);
            double re2 = Math.Cos(2 * w), im2 = -Math.Sin(2 * w);
            double nr = c[0] + c[1] * re1 + c[2] * re2, ni = c[1] * im1 + c[2] * im2;
            double dr = 1 + c[3] * re1 + c[4] * re2, di = c[3] * im1 + c[4] * im2;
            return 20.0 * Math.Log10(Math.Sqrt(nr * nr + ni * ni) / Math.Sqrt(dr * dr + di * di));
        }

        static List<string> Feed(ThrottleWatch tw, float dt, int frames, float throttle)
        {
            List<string> events = new List<string>();
            for (int i = 0; i < frames; i++)
            {
                string e = tw.Update(dt, throttle, true);
                if (e != null) events.Add(e);
            }
            return events;
        }

        static bool Same(List<string> got, params string[] want)
        {
            if (got.Count != want.Length) return false;
            for (int i = 0; i < want.Length; i++) if (got[i] != want[i]) return false;
            return true;
        }

        public static void Run()
        {
            // ---- MixMath: dB conversion ----
            foreach (float db in new float[] { -60f, -20f, -6f, 0f, 3f, 12f })
            {
                float back = MixMath.LinToDb(MixMath.DbToLin(db));
                Check(Math.Abs(back - db) < 1e-3f, "core: dB round trip " + db, back.ToString("0.#####"));
            }
            Check(MixMath.LinToDb(0f) == MixMath.MinDb && MixMath.DbToLin(0f) == 1f, "core: 0 lin is floor, 0 dB is 1.0", null);

            // ---- MixMath: DuckStep attack and release are monotonic and do not overshoot ----
            {
                float cur = 1f; bool mono = true, noOvershoot = true;
                for (int i = 0; i < 200; i++)
                {
                    float next = MixMath.DuckStep(cur, 0.2f, 0.02f, 0.05f, 0.5f);
                    if (next > cur || next < 0.2f) mono = false;
                    cur = next;
                }
                if (cur < 0.2f) noOvershoot = false;
                Check(mono && noOvershoot, "core: duck attack monotonic down, no overshoot", cur.ToString("0.####"));

                cur = 0.2f; mono = true; noOvershoot = true;
                for (int i = 0; i < 400; i++)
                {
                    float next = MixMath.DuckStep(cur, 1f, 0.02f, 0.05f, 0.5f);
                    if (next < cur || next > 1f) mono = false;
                    cur = next;
                }
                if (cur > 1f) noOvershoot = false;
                Check(mono && noOvershoot, "core: duck release monotonic up, no overshoot", cur.ToString("0.####"));

                // One attack time constant covers about 63 percent of the step.
                float oneTau = MixMath.DuckStep(1f, 0.2f, 0.05f, 0.05f, 0.5f);
                Near(oneTau, 1.0 - 0.8 * (1 - Math.Exp(-1)), 1e-4, "core: duck attack after one tau");
            }

            // ---- MixMath: compressor ----
            Check(MixMath.CompressorGainDb(-30f, -20f, 4f) == 0f, "core: compressor below threshold no gain change", null);
            Near(MixMath.CompressorGainDb(-10f, -20f, 4f), -7.5, 1e-4, "core: compressor 10 dB over, ratio 4 gives -7.5 dB");
            Check(MixMath.CompressorGainDb(-10f, -20f, 4f) < 0f, "core: compressor above threshold reduces gain", null);

            // ---- MixMath: RBJ peaking EQ ----
            {
                double[] c = MixMath.PeakingBiquad(2500, 3.0, 1.0, 48000);
                Near(MagDb(c, 2500, 48000), 3.0, 0.05, "core: peaking EQ +3 dB at 2.5 kHz");
                Near(MagDb(c, 10, 48000), 0.0, 0.1, "core: peaking EQ flat far below the peak");
                double[] flat = MixMath.PeakingBiquad(2500, 0.0, 1.0, 48000);
                Near(MagDb(flat, 2500, 48000), 0.0, 1e-6, "core: peaking EQ at 0 dB is flat");
            }

            // ---- Pacing: TokenBucket ----
            {
                TokenBucket tb = new TokenBucket(4f, 8f);
                bool first4 = true;
                for (int i = 0; i < 4; i++) if (!tb.TryTake(0f)) first4 = false;
                Check(first4 && !tb.TryTake(0f), "core: token bucket burst of 4, then empty", null);
                Check(tb.TryTake(7.5f) && !tb.TryTake(7.5f), "core: token bucket 8 per minute refills 1 token in 7.5 s", null);
                bool capped = true;
                for (int i = 0; i < 4; i++) if (!tb.TryTake(1000f)) capped = false;
                Check(capped && !tb.TryTake(1000f), "core: token bucket caps at capacity", null);
                tb.GiveBack();
                Check(tb.TryTake(1000f) && !tb.TryTake(1000f), "core: a token given back can be taken again", null);
                TokenBucket full = new TokenBucket(1f, 8f);
                full.GiveBack();
                Check(full.TryTake(0f) && !full.TryTake(0f), "core: a token given back never goes over the capacity", null);
            }

            // ---- Pacing: Cooldowns ----
            {
                Cooldowns cd = new Cooldowns();
                Check(cd.Ready("sk:a", 0f, 10f), "core: cooldown unknown key is ready", null);
                cd.Stamp("sk:a", 0f);
                Check(!cd.Ready("sk:a", 5f, 10f) && cd.Ready("sk:a", 10f, 10f), "core: cooldown holds until cd seconds passed", null);
                Check(cd.Ready("sk:b", 0f, 10f), "core: cooldown keys are independent", null);
                cd.Clear();
                Check(cd.Ready("sk:a", 1f, 10f), "core: cooldown clear resets", null);
            }

            // ---- Pacing: Escalation ----
            {
                Escalation es = new Escalation();
                es.Bump(2f); es.Bump(2f); es.Bump(2f);
                Check(es.Level == 2f, "core: escalation bump capped", es.Level.ToString());
                es.Decay(10f, 10f);
                Near(es.Level, 2.0 * Math.Exp(-1), 1e-4, "core: escalation decays with tau");
                Near(es.Offset(0.5f, 1.5f), 2.0 * Math.Exp(-1) * 0.5, 1e-4, "core: escalation offset after decay");
                es.Decay(1f, 0f);
                Check(es.Level == 0f, "core: escalation decay with tau 0 resets", null);
            }

            // ---- Pacing: RollingStat ----
            {
                RollingStat rs = new RollingStat(10f);
                rs.Add(1f, 5f); rs.Add(3f, 5f);
                Near(rs.StdDev, 1.0, 1e-4, "core: rolling stddev of 1 and 3 with equal weight");
                rs.Add(3f, 10f);
                Near(rs.StdDev, 0.0, 1e-4, "core: rolling stat forgets samples outside the window");
            }

            // ---- Pacing: Priority ordering ----
            Check(Priority.Callout > Priority.Warning && Priority.Warning > Priority.Chatter, "core: priority callout > warning > chatter", null);

            // ---- SignalMath: FromDistance ----
            Near(SignalMath.FromDistance(0, 100, 1000), 1.0, 1e-9, "core: FromDistance closer than full is 1");
            Near(SignalMath.FromDistance(100, 100, 1000), 1.0, 1e-9, "core: FromDistance at full is 1");
            Near(SignalMath.FromDistance(550, 100, 1000), 0.5, 1e-9, "core: FromDistance halfway is 0.5");
            Near(SignalMath.FromDistance(1000, 100, 1000), 0.0, 1e-9, "core: FromDistance at zero is 0");
            Near(SignalMath.FromDistance(5000, 100, 1000), 0.0, 1e-9, "core: FromDistance beyond zero clamps to 0");
            Near(SignalMath.FromDistance(-5, 100, 1000), 1.0, 1e-9, "core: FromDistance negative clamps to 1");
            Near(SignalMath.FromDistance(double.NaN, 100, 1000), 0.0, 1e-9, "core: FromDistance NaN gives 0");

            // ---- SignalMath: EVA relay ----
            Near(SignalMath.RelaySignal(0, 0.8, 0.5, 1.0, 2.3), 0.8, 1e-9, "core: EVA relay near the ship carries the ship signal");
            Near(SignalMath.RelaySignal(0, 0.8, 1.65, 1.0, 2.3), 0.4, 1e-9, "core: EVA relay halfway the suit range halves it");
            Near(SignalMath.RelaySignal(0, 0.8, 3.0, 1.0, 2.3), 0.0, 1e-9, "core: EVA relay out of suit range is 0");
            Near(SignalMath.RelaySignal(0, 0.0, 0.1, 1.0, 2.3), 0.0, 1e-9, "core: EVA relay without ship signal is 0");
            Near(SignalMath.RelaySignal(0.9, 0.2, 0.1, 1.0, 2.3), 0.9, 1e-9, "core: EVA own link wins when better");
            Near(SignalMath.RelaySignal(double.NaN, double.NaN, 0.1, 1.0, 2.3), 0.0, 1e-9, "core: EVA relay NaN gives 0");
            Near(SignalMath.RelaySignal(0, 1.5, 0.1, 1.0, 2.3), 1.0, 1e-9, "core: EVA relay caps at 1");
            Check(SignalMath.RelayConnected(false, true, 0.5, 1.0, 2.3) && !SignalMath.RelayConnected(false, false, 0.5, 1.0, 2.3)
                  && !SignalMath.RelayConnected(false, true, 2.3, 1.0, 2.3) && SignalMath.RelayConnected(true, false, 9.0, 1.0, 2.3),
                  "core: EVA link follows the ship link within suit range, own link always counts", null);
            {
                Tuning et = new Tuning();
                Check(et.evaRelayFullKm == 1.0f && et.evaRelayZeroKm == 2.3f && new Settings().evaRelay, "settings v6: EVA relay defaults", null);
                et.evaRelayFullKm = 5f; et.evaRelayZeroKm = 1f; et.Sanitize();
                Check(et.evaRelayZeroKm > et.evaRelayFullKm, "settings v6: Sanitize keeps the suit range ordered", null);
            }

            // ---- SignalMath: Occluded ----
            {
                double R = 600000;
                Check(SignalMath.Occluded(new double[] { 1e6, 0, 0 }, new double[] { -1e6, 0, 0 }, R), "core: occluded when segment crosses body", null);
                Check(!SignalMath.Occluded(new double[] { 1e6, 7e5, 0 }, new double[] { -1e6, 7e5, 0 }, R), "core: not occluded when segment passes beside body", null);
                Check(!SignalMath.Occluded(new double[] { 1e6, 0, 0 }, new double[] { 0, 1e6, 0 }, R), "core: not occluded at 707 km closest approach", null);
                Check(SignalMath.Occluded(new double[] { 1e6, 0, 0 }, new double[] { 0, 1e6, 0 }, 800000), "core: occluded with larger radius", null);
                Check(!SignalMath.Occluded(new double[] { 1e6, 0, 0 }, new double[] { 1e6, 0, 0 }, R), "core: zero-length segment outside body is not occluded", null);
            }

            // ---- SignalMath: Choose ordering ----
            Check(SignalMath.Choose(true, true, true, true, true) == SignalSource.Override, "core: choose override first", null);
            Check(SignalMath.Choose(false, true, true, true, true) == SignalSource.CommNet, "core: choose CommNet before RemoteTech", null);
            Check(SignalMath.Choose(false, true, false, true, true) == SignalSource.RemoteTech, "core: CommNet not ok falls to RemoteTech", null);
            Check(SignalMath.Choose(false, true, false, false, true) == SignalSource.Distance, "core: CommNet on but unreadable falls to distance", null);
            Check(SignalMath.Choose(false, false, false, false, true) == SignalSource.None, "core: CommNet off means full signal everywhere, no distance fallback", null);
            Check(SignalMath.Choose(false, false, false, true, true) == SignalSource.RemoteTech, "core: CommNet off with RemoteTech uses RemoteTech", null);
            Check(SignalMath.Choose(false, true, false, false, false) == SignalSource.None, "core: choose none when nothing valid", null);

            // ---- SignalMath: StaticLevel ----
            Near(SignalMath.StaticLevel(1, 0.5), 0.0, 1e-9, "core: static 0 at full signal");
            Near(SignalMath.StaticLevel(0, 0.5), 0.5, 1e-9, "core: static max at no signal");
            Near(SignalMath.StaticLevel(0.5, 0.5), 0.25, 1e-9, "core: static halfway");
            Near(SignalMath.StaticLevel(2, 0.5), 0.0, 1e-9, "core: static clamps signal above 1");
            Near(SignalMath.StaticLevel(-1, 0.5), 0.5, 1e-9, "core: static clamps signal below 0");

            // ---- RadioProfiles ----
            {
                RadioProfile st = RadioProfiles.Get(RadioContext.Station);
                RadioProfile ev = RadioProfiles.Get(RadioContext.Eva);
                RadioProfile sh = RadioProfiles.Get(RadioContext.Ship);
                Check(st.HighPassHz == 350f && st.LowPassHz == 2800f && st.Distortion == 0.30f && st.BedClip == null, "core: station profile values", null);
                Check(sh.HighPassHz == 300f && sh.LowPassHz == 3600f && sh.Distortion == 0.20f && sh.BedClip == null, "core: ship profile values", null);
                Check(ev.HighPassHz == 400f && ev.LowPassHz == 2600f && ev.Distortion == 0.25f && ev.BedClip == "sfx/breath_loop" && ev.BedGain == 0.6f, "core: EVA profile values", null);
                Check(RadioProfiles.Select(false, false, "auto") == sh, "core: select ship by default", null);
                Check(RadioProfiles.Select(true, false, "auto") == st, "core: select station", null);
                Check(RadioProfiles.Select(false, true, "auto") == ev, "core: select EVA", null);
                Check(RadioProfiles.Select(true, true, "auto") == st, "core: station beats EVA", null);
                Check(RadioProfiles.Select(true, false, "eva") == ev, "core: forced profile beats station", null);
                Check(RadioProfiles.Select(false, false, "Station") == st, "core: forced profile is case-insensitive", null);
                Check(RadioProfiles.Select(false, false, "bogus") == sh && RadioProfiles.Select(false, true, null) == ev, "core: unknown or null forced value is auto", null);
            }

            // ---- DescentSequence: ordering ----
            {
                DescentSequence ds = new DescentSequence(6f);
                Check(ds.Update(0.5f, false, 0, 0, false) == DescentPhase.Idle, "core: descent starts idle", null);
                Check(!ds.Touchdown(0f), "core: touchdown ignored while idle", null);
                Check(ds.Update(0.5f, true, 3000, -50, false) == DescentPhase.Descent && ds.BlipsActive, "core: idle to descent when descending", null);
                Check(ds.Update(0.5f, true, 0, -2, true) == DescentPhase.Touchdown && !ds.BlipsActive, "core: landing gives touchdown and stops blips", null);
                DescentPhase p = DescentPhase.Touchdown;
                for (int i = 0; i < 11; i++) p = ds.Update(0.5f, false, 0, 0, false);
                Check(p == DescentPhase.Touchdown, "core: touchdown still open just before 6 s", p.ToString());
                p = ds.Update(0.5f, false, 0, 0, false);
                Check(p == DescentPhase.Done, "core: touchdown to done after 6 s", p.ToString());
            }

            // ---- DescentSequence: debounce ----
            {
                DescentSequence ds = new DescentSequence(6f);
                ds.Update(0.5f, true, 3000, -50, false);
                Check(ds.Update(0.5f, true, 0, -2, true) == DescentPhase.Touchdown, "core: debounce first touchdown accepted", null);
                ds.Update(0.5f, true, 500, -5, false);
                Check(ds.Phase == DescentPhase.Descent, "core: bounce back to descent", ds.Phase.ToString());
                Check(ds.Update(0.5f, true, 0, -1, true) == DescentPhase.Touchdown && !ds.JustAccepted, "core: second touchdown within 6 s ends the descent quietly", null);
                Check(!ds.Touchdown(1f), "core: explicit touchdown within 6 s is debounced", null);
                // Standing still after the bounce: no second touchdown, also after the debounce window
                bool again = false;
                for (int i = 0; i < 20; i++) { ds.Update(0.5f, false, 0, 0, true); if (ds.JustAccepted) again = true; }
                Check(!again && ds.Phase == DescentPhase.Done, "core: no second touchdown while standing still after a bounce", ds.Phase.ToString());
                // a new descent later is accepted again
                ds.Update(0.5f, true, 500, -5, false);
                ds.Update(0.5f, true, 0, -1, true);
                Check(ds.JustAccepted, "core: a new descent after the debounce gives a new touchdown", null);
            }

            // ---- ThrottleWatch: full, cut and minimum gap ----
            {
                ThrottleWatch tw = new ThrottleWatch();
                Check(Feed(tw, 0.1f, 10, 0f).Count == 0, "core: throttle low at start gives no event", null);
                List<string> full1 = Feed(tw, 0.1f, 10, 1f);
                Check(Same(full1, "full"), "core: full throttle fires once after hold", full1.Count.ToString());
                List<string> cut1 = Feed(tw, 0.1f, 10, 0f);
                Check(Same(cut1, "cut"), "core: throttle cutoff fires once after hold", cut1.Count.ToString());
                List<string> blocked = Feed(tw, 0.1f, 10, 1f);
                Check(blocked.Count == 0, "core: full within min gap is dropped", blocked.Count.ToString());
                Feed(tw, 0.1f, 250, 0f);
                List<string> later = Feed(tw, 0.1f, 10, 1f);
                Check(Same(later, "full"), "core: full accepted again after min gap", later.Count.ToString());
                List<string> notAirborne = new List<string>();
                for (int i = 0; i < 20; i++) { string e = tw.Update(0.1f, 0f, false); if (e != null) notAirborne.Add(e); }
                Check(notAirborne.Count == 0, "core: no events when not airborne", null);
            }
            {
                // KSP puts a vessel on the pad at exactly 50 % throttle. 50 % to 100 % must give "full".
                ThrottleWatch tw = new ThrottleWatch();
                Feed(tw, 0.1f, 10, 0.5f);
                List<string> pad = Feed(tw, 0.1f, 10, 1f);
                Check(Same(pad, "full"), "core: full throttle from the 50 % pad default", pad.Count.ToString());
            }

            // ---- Audit: ring buffer ----
            {
                Check(Audit.Last == null && Audit.Recent.Length == 0, "core: audit empty at start", null);
                for (int i = 1; i <= 20; i++) Audit.Add("e" + i);
                Check(Audit.Last == "e20", "core: audit last is newest", Audit.Last);
                string[] rec = Audit.Recent;
                Check(rec.Length == 16 && rec[0] == "e20" && rec[15] == "e5", "core: audit keeps 16 newest, newest first", rec.Length.ToString());
            }
        }
    }
}
