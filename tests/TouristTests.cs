// When tourists react to their flight, and whether there is a scene for everybody who can be aboard.
using System;
using System.Collections.Generic;
using System.IO;
using Lonapse;

static class TouristTests
{
    public static void Run(Action<bool, string, string> ok)
    {
        const double dt = 0.1;
        var w = new TouristWatch(); string said = "";
        var i = new TouristInput { world = "Kerbin", inAir = true, onPad = true, down = true };
        Action<double, bool> run = (time, warp) =>
        { for (double t = 0; t < time; t += dt) { w.Update(i, dt, warp); if (w.Due && !warp) { said += w.Moment + " "; w.Said(); } } };
        run(30, false);
        i.onPad = false; i.down = false; run(2, false); i.down = true; run(20, false);
        ok(said == "", "tourists: nothing to say on the pad or after a hop", said);
        i.down = false; run(60, false);
        ok(said == "Liftoff ", "tourists: one scene for a liftoff", said);
        i.inAir = false; run(60, false); i.orbit = true; run(60, false);
        ok(said == "Liftoff Space Orbit ", "tourists: then space and the orbit", said);
        i.orbit = false; run(5, false); i.orbit = true; run(200, false); i.inAir = true; i.orbit = false; run(60, false); i.inAir = false; run(200, false);
        ok(said == "Liftoff Space Orbit ", "tourists: the same orbit and space again are no news", said);
        i.world = "Mun"; i.away = true; run(600, true);
        ok(said == "Liftoff Space Orbit " && w.Moment == TouristMoment.Arrive, "tourists: the arrival waits for the end of the time warp", said + w.Moment);
        run(30, false); i.orbit = true; run(30, false);
        ok(said == "Liftoff Space Orbit Arrive Orbit " , "tourists: another world and an orbit there", said);
        i.orbit = false; i.down = true; w.Happened(TouristMoment.Landed); run(2, false); i.down = false; run(1, false);
        ok(w.Moment == TouristMoment.None, "tourists: a landing is no news when it is in the air again", "");
        i.down = true; w.Happened(TouristMoment.Landed); run(20, false); w.Happened(TouristMoment.Landed); run(20, false);
        ok(said.EndsWith("Orbit Landed ", StringComparison.Ordinal), "tourists: a second landing right after it gets no scene", said);
        run(200, false); for (int n = 0; n < 40; n++) { w.Happened(TouristMoment.PartLost); run(1, false); }
        ok(said.EndsWith("Landed PartLost ", StringComparison.Ordinal), "tourists: a ship that falls apart gets one scene, not one per part", said);
        w.Happened(TouristMoment.Docked); w.Switch();
        ok(w.Moment == TouristMoment.Docked, "tourists: a docking counts when the ships become one", "");
        w = new TouristWatch(); said = ""; i = new TouristInput { world = "Duna", away = true, orbit = true }; run(60, false);
        ok(said == "", "tourists: a ship that is loaded in orbit has no news", said);
        w.Happened(TouristMoment.PartLost); for (double t = 0; t < 40; t += dt) w.Update(i, dt, false);
        ok(w.Late, "tourists: a moment that waited too long is dropped", "");

        // who is aboard: a crew and one tourist, a crew and more, two tourists alone, and tourists with a probe
        var scenes = new Dictionary<string, HashSet<string>>(); string bad = "";
        foreach (string file in new[] { "Crew/intercom_chatter.tsv", "Probe/crew.tsv" })
            foreach (string row in File.ReadAllLines("GameData/Lonapse/Phrases/" + file))
            {
                string[] c = row.Split('\t');
                if (!c[0].StartsWith("tu_ev_", StringComparison.Ordinal) && !c[0].StartsWith("tu_pev_", StringComparison.Ordinal)) continue;
                bool probe = file[0] == 'P';
                string ev = probe ? c[20] : c[5].Substring(7), k = ev + (probe ? " probe" : " " + c[18]) + (c[3] == "1" && c[9] != "" ? " " + c[9] : "");
                if (TouristWatch.FromEvent(ev) == TouristMoment.None || c[6] != "intercom") bad += c[0] + " ";
                if (c[3] != "1") continue;
                if (!scenes.ContainsKey(k)) scenes[k] = new HashSet<string>();
                scenes[k].Add(c[2]);
            }
        ok(bad == "", "tourists: every scene belongs to a moment", bad);
        for (int n = 1; n < TouristWatch.Events.Length; n++)
        {
            string ev = TouristWatch.Events[n];
            foreach (string who in new[] { "tourist", "to_tourist", "tourist_pair", "probe" })
            {
                HashSet<string> any; int count = scenes.TryGetValue(ev + " " + who, out any) ? any.Count : 0;
                if (count < (who == "tourist" ? 2 : who == "probe" ? 3 : 1)) bad += ev + " " + who + "=" + count + " ";
            }
            if (Array.IndexOf(PhraseTable.Events, ev) < 0 || Array.IndexOf(PhraseTable.ProbeCrewTopics, ev) < 0) bad += ev + "? ";
        }
        ok(bad == "", "tourists: a scene for everybody who can be aboard, at every moment", bad);
    }
}
