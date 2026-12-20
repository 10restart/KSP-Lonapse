// Flies falls, spins and broken parts through ScreamRules and looks at what is screamed, and when.
using System;
using System.Collections.Generic;
using Lonapse;

static class ScreamTests
{
    /// <summary>Falls to the ground in steps of 0.02 s. brake: full thrust starts as late as it can.</summary>
    static List<KeyValuePair<double, Scream>> Fall(ScreamInput i, double accel, bool brake)
    {
        var r = new ScreamRules();
        var said = new List<KeyValuePair<double, Scream>>();
        i.ready = true;
        i.stopAccel = accel;
        bool burns = false;
        for (double t = 0; t < 300 && i.height > 0 && i.vs < -0.5; t += 0.02)
        {
            burns |= brake && i.vs * i.vs / (2 * (accel - i.gravity)) >= i.height * 0.97;
            Scream s = r.Update(i, 0.02);
            if (s != Scream.None) said.Add(new KeyValuePair<double, Scream>(ScreamRules.TimeLeft(i), s));
            i.height += i.vs * 0.02;
            if (burns) i.vs += (accel - i.gravity) * 0.02;
            else if (!i.air) i.vs -= i.gravity * 0.02;
        }
        return said;
    }

    static string Text(List<KeyValuePair<double, Scream>> l)
    {
        return l.Count == 0 ? "silence" : string.Join(", ", l.ConvertAll(x => x.Value + " at " + x.Key.ToString("0.0") + " s").ToArray());
    }

    /// <summary>Runs GaspRules for some seconds and gives what came out, with the time.</summary>
    static string Play(GaspRules r, double seconds, Func<double, GaspInput> at)
    {
        string all = "";
        for (double t = 0; t < seconds; t += 0.02)
        {
            Scream s = r.Update(at(t), 0.02);
            if (s != Scream.None) all += s + (r.Survivors && s == Scream.Whimper ? " (radio)" : "") + " " + t.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ";
        }
        return all.Trim();
    }

    static void Gasps(Action<bool, string, string> check)
    {
        var fly = new GaspInput { silent = true, ship = new ScreamInput { ready = true, height = 5000, vs = 5, gravity = 9.81, air = true, stopAccel = double.NaN, stopSpeed = double.NaN } };
        string p = Play(new GaspRules(), 200, t => fly);
        check(p == "", "gasp: a normal flight is quiet", p);
        p = Play(new GaspRules(), 60, t => { var g = fly; g.engineOut = t > 10 && t < 30; return g; });
        check(p == "Gasp 10", "gasp: a dead engine, once", p);

        Func<double, double, GaspInput> touch = (t, sink) => { var g = fly; g.ship.down = t > 10; g.ship.vs = t > 10 ? 0 : -sink; g.ship.height = t > 10 ? 0 : (10 - t) * sink; return g; };
        p = Play(new GaspRules(), 30, t => touch(t, 10));
        check(p == "Gasp 10", "gasp: a hard landing", p);
        p = Play(new GaspRules(), 30, t => touch(t, 6.5));
        check(p == "", "gasp: a landing under parachutes is fine", p);
        p = Play(new GaspRules(), 30, t => { var g = touch(t, 10); g.ship.partLost = Math.Abs(t - 10.1) < 0.011; return g; });
        check(p.StartsWith("Whimper 14", StringComparison.Ordinal), "gasp: something broke, so a whimper later and no gasp", p);

        // dives, and pulls out at 40 or at 1000 m
        Func<double, double, GaspInput> pull = (t, low) => { var g = fly; g.ship.plane = true; g.ship.vs = t < 10 ? -60 : Math.Min(5, -60 + (t - 10) * 60); g.ship.height = low + Math.Max(0, (10 - t) * 60) + 30; return g; };
        p = Play(new GaspRules(), 30, t => pull(t, 40));
        check(p == "Gasp 11", "gasp: a plane that pulls up late", p);
        p = Play(new GaspRules(), 30, t => pull(t, 1000));
        check(p == "", "gasp: a plane that pulls up in time", p);

        // a landing burn on the Mun, with all the thrust or with room to spare
        foreach (bool late in new[] { true, false })
        {
            var i = new ScreamInput { ready = true, height = 3000, vs = -50, gravity = 1.63, stopAccel = 8, stopSpeed = 2000 };
            var r = new GaspRules();
            bool burns = false; int n = 0;
            for (double t = 0; t < 200 && i.height > 0 && i.vs < -1; t += 0.02)
            {
                if (r.Update(new GaspInput { ship = i, silent = true }, 0.02) == Scream.Gasp) n++;
                burns |= i.vs * i.vs / (2 * (8 - 1.63)) >= i.height * (late ? 0.97 : 0.5);
                i.height += i.vs * 0.02;
                i.vs += (burns ? i.vs * i.vs / (2 * Math.Max(0.1, i.height)) : -1.63) * 0.02;
            }
            check(n == (late ? 1 : 0), late ? "gasp: a burn that only just stops in time" : "gasp: a burn with room to spare is quiet", n + " gasps");
        }

        p = Play(new GaspRules(), 40, t => { var g = fly; g.ship.spinTime = t > 5 && t < 12 ? t - 5 : 0; return g; });
        check(p.StartsWith("Whimper 1", StringComparison.Ordinal) && p.IndexOf(' ', 8) < 0, "gasp: a whimper when the spin is over", p);
        p = Play(new GaspRules(), 40, t => { var g = fly; g.ship.down = g.wreck = t > 5; return g; });
        check(p == "Whimper (radio) 7", "gasp: the survivors of a crash are heard on the radio", p);
        p = Play(new GaspRules(), 60, t => { var g = fly; g.ship.partLost = Math.Abs(t - 5) < 0.011; g.silent = false; return g; });
        check(p == "", "gasp: no whimper while they talk, and not much later either", p);
        p = Play(new GaspRules(), 100, t => { var g = fly; g.stress = 0.9; return g; });
        check(p == "Whimper 8 Whimper 68", "gasp: long stress without talk, at most once a minute", p);
        p = Play(new GaspRules(), 5, t => { var g = fly; g.hardDock = Math.Abs(t - 2) < 0.011; return g; });
        check(p == "Gasp 2", "gasp: a hard dock", p);
        p = Play(new GaspRules(), 5, t => { var g = fly; g.hardDock = Math.Abs(t - 2) < 0.011; g.screamed = t < 2.5; return g; });
        check(p == "", "gasp: never over a scream", p);
    }

    public static void Run(Action<bool, string, string> check)
    {
        var mun = new ScreamInput { height = 5000, vs = -50, gravity = 1.63, stopSpeed = 2000 };
        var l = Fall(mun, 0, false);
        check(l.Count == 4 && l[0].Value == Scream.Fall && l[2].Value == Scream.Fall && l[3].Value == Scream.Impact
              && l[0].Key <= ScreamRules.FallLead && l[3].Key > 1 && l[3].Key <= ScreamRules.ImpactLead,
              "scream: a fall without an engine screams on the way down and right before the crash", Text(l));
        l = Fall(mun, 8, true);
        check(l.Count == 0, "scream: a late burn that works stays quiet", Text(l));
        l = Fall(mun, 8, false);
        check(l.Count > 0 && l[l.Count - 1].Value == Scream.Impact, "scream: an engine that nobody lights ends in a scream", Text(l));
        var dry = mun; dry.stopSpeed = 10;
        l = Fall(dry, 8, false);
        check(l.Count == 4, "scream: an engine without the fuel for it is no help", Text(l));

        var kerbin = new ScreamInput { height = 3000, vs = -120, gravity = 9.81, air = true, stopSpeed = double.NaN };
        l = Fall(kerbin, double.NaN, false);
        check(l.Count == 4 && l[3].Value == Scream.Impact, "scream: a capsule without a parachute falls through the air", Text(l));
        var packed = kerbin; packed.chutePacked = true;
        l = Fall(packed, double.NaN, false);
        check(l.Count == 2 && l[0].Key <= ScreamRules.PackedLead, "scream: they wait longer while a parachute can still open", Text(l));
        var open = kerbin; open.chuteOpen = true;
        check(Fall(open, double.NaN, false).Count == 0, "scream: an open parachute keeps everybody quiet", null);
        var sure = new ScreamRules();
        var near = kerbin; near.ready = true; near.height = 600;
        for (int n = 0; n < 50; n++) sure.Update(near, 0.02);
        bool certain = sure.Certain;
        near.chuteOpen = true;
        sure.Update(near, 0.02);
        check(certain && !sure.Certain, "scream: the talk stops when the crash is certain, and comes back when they are saved", null);
        var slow = kerbin; slow.vs = -12; slow.height = 200;
        check(Fall(slow, double.NaN, false).Count == 0, "scream: a soft drop is no reason to scream", null);
        var glide = kerbin; glide.plane = true; glide.vs = -8; glide.height = 300;
        check(Fall(glide, double.NaN, false).Count == 0, "scream: the approach of a plane is quiet", null);
        var dive = kerbin; dive.plane = true; dive.vs = -150; dive.height = 2000;
        l = Fall(dive, double.NaN, false);
        check(l.Count >= 1 && l[l.Count - 1].Value == Scream.Impact, "scream: a dive nobody can pull out of", Text(l));

        int spoken = 0;
        foreach (string row in System.IO.File.ReadAllLines("GameData/Lonapse/Phrases/Crew/stress.tsv")) if (row.StartsWith("scream", StringComparison.Ordinal)) spoken++;
        check(spoken == 0, "scream: the voice never speaks one, they are recordings", spoken + " rows");
        foreach (Scream k in Enum.GetValues(typeof(Scream)))
            foreach (bool f in new[] { false, true })
                if (k != Scream.None)
                {
                    string dir = "GameData/Lonapse/Sounds/" + ScreamRules.Folder(k, f);
                    check(System.IO.Directory.Exists(dir) && System.IO.Directory.GetFiles(dir, "*.ogg").Length > 0, "scream: recordings in " + ScreamRules.Folder(k, f), null);
                }

        // out of control, high up
        var r = new ScreamRules();
        var spin = new ScreamInput { ready = true, height = 50000, vs = 10, gravity = 9 };
        int spins = 0, early = 0;
        for (double t = 0; t < 40; t += 0.02) { spin.spinTime = t; if (r.Update(spin, 0.02) == Scream.Spin) { spins++; if (t < 2) early++; } }
        check(spins == 2 && early == 0, "scream: a ship out of control gets one scream in 25 s, and not at once", spins + " spins");

        Gasps(check);

        r = new ScreamRules();
        var calm = new ScreamInput { ready = true, height = 50000, vs = 10, gravity = 9 };
        var part = calm; part.partLost = true;
        check(r.Update(part, 0.02) == Scream.Yelp && r.Update(part, 0.02) == Scream.None, "scream: a ship that falls apart gives one yelp", null);
        part.ready = false;
        check(new ScreamRules().Update(part, 0.02) == Scream.None, "scream: silent when it may not play", null);
        check(ScreamRules.Folder(Scream.Fall, true) == "screams/fall_f" && Array.IndexOf(new[] { ScreamRules.Subtitle(Scream.Yelp), ScreamRules.Subtitle(Scream.Spin),
              ScreamRules.Subtitle(Scream.Fall), ScreamRules.Subtitle(Scream.Impact) }, null) < 0, "scream: every kind has a folder and a subtitle", null);
    }
}
