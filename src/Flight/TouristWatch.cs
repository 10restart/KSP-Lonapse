// What a tourist has something to say about: the liftoff, space, an orbit, another world, a docking, a lost part and the landing.
// Pure: no Unity or KSP dependencies, so the offline test harness can compile this file.
using System;
using System.Collections.Generic;

namespace Lonapse
{
    public enum TouristMoment { None, Liftoff, Space, Orbit, Arrive, Docked, PartLost, Landed, Splashed }

    public struct TouristInput
    {
        public bool onPad;      // it waits for its launch
        public bool down;       // on the ground or in the water
        public bool inAir;      // inside an atmosphere
        public bool orbit;      // a stable orbit
        public bool away;       // near another planet or moon, not home and not a star
        public string world;
    }

    /// <summary>One moment waits at a time, the newest one wins. Every moment gets one scene at most, and the same kind of moment
    /// rests for a while after that. The radio amount does not change this.</summary>
    public sealed class TouristWatch
    {
        public const double LiftoffTime = 4;   // s off the ground before it counts, a hop is no liftoff
        public const double OrbitTime = 5;     // s the orbit has to hold
        public const double Rest = 180;        // s before the same kind of moment gets a scene again

        /// <summary>The event in the tables, and the topic of the probe_crew scenes for a ship with only tourists.</summary>
        public static readonly string[] Events = {
            "", "tour_liftoff", "tour_space", "tour_orbit", "tour_arrive", "tour_docked", "tour_part_lost", "tour_landed", "tour_splashed" };

        readonly HashSet<string> orbits = new HashSet<string>();
        readonly Dictionary<TouristMoment, double> said = new Dictionary<TouristMoment, double>();
        bool seen, launched, lifted, wasInAir, spaceDone, orbitDone;
        string world, waitWorld;
        double now, upFor, orbitFor, waited;

        public TouristMoment Moment { get; private set; }
        public bool Due { get { return Moment != TouristMoment.None && waited >= Delay(Moment); } }
        /// <summary>It waited too long, by now it is old news.</summary>
        public bool Late { get { return Moment != TouristMoment.None && waited > MaxWait(Moment); } }

        public static string Event(TouristMoment m) { return Events[(int)m]; }

        public static TouristMoment FromEvent(string ev)
        {
            int i = string.IsNullOrEmpty(ev) ? 0 : Array.IndexOf(Events, ev);
            return i > 0 ? (TouristMoment)i : TouristMoment.None;
        }

        /// <summary>s, so the call of the crew itself comes first.</summary>
        public static double Delay(TouristMoment m) { return m == TouristMoment.PartLost ? 4 : m == TouristMoment.Landed || m == TouristMoment.Splashed ? 8 : 6; }

        /// <summary>s. A landing waits longer, Mission Control welcomes a crew that comes home first.</summary>
        public static double MaxWait(TouristMoment m)
        {
            return m == TouristMoment.Liftoff || m == TouristMoment.PartLost ? 35 : m == TouristMoment.Landed || m == TouristMoment.Splashed ? 80 : 60;
        }

        /// <summary>Another ship, or this one was just loaded. What it does now is no news.</summary>
        public void Switch()
        {
            seen = launched = lifted = wasInAir = spaceDone = orbitDone = false;
            upFor = orbitFor = 0;
            orbits.Clear();
            // two ships that dock become one, so the player often sits in another ship after it
            if (Moment != TouristMoment.Docked) Drop();
        }

        public void Happened(TouristMoment m)
        {
            if (Moment == m && waitWorld == world) return;
            double at;
            if (said.TryGetValue(m, out at) && now - at < Rest) return;
            Moment = m;
            waited = 0;
            waitWorld = world;
        }

        public void Drop() { Moment = TouristMoment.None; waited = 0; }

        public void Said() { said[Moment] = now; Drop(); }

        /// <summary>Every frame. In time warp a moment keeps waiting, nobody talks then.</summary>
        public void Update(TouristInput i, double dt, bool warp)
        {
            now += dt;
            if (!seen)
            {
                seen = true;
                world = i.world;
                wasInAir = i.inAir;
                orbitDone = i.orbit;
                if (i.orbit) orbits.Add(i.world ?? "");
            }
            if (i.world != world)
            {
                world = i.world;
                wasInAir = i.inAir;
                orbitDone = false;
                orbitFor = 0;
                if (i.away) Happened(TouristMoment.Arrive);
            }
            if (i.onPad) launched = true;
            upFor = i.onPad || i.down ? 0 : upFor + dt;
            if (launched && !lifted && upFor >= LiftoffTime) { lifted = true; Happened(TouristMoment.Liftoff); }
            if (lifted && !spaceDone && wasInAir && !i.inAir && !i.down) { spaceDone = true; Happened(TouristMoment.Space); }
            wasInAir = i.inAir;
            orbitFor = i.orbit ? orbitFor + dt : 0;
            if (!orbitDone && orbitFor >= OrbitTime)
            {
                orbitDone = true;
                if (orbits.Add(i.world ?? "")) Happened(TouristMoment.Orbit);
            }
            if (Moment == TouristMoment.None) return;
            if (!warp) waited += dt;
            if (!Fits(i)) Drop();
        }

        /// <summary>What they want to talk about is still so.</summary>
        bool Fits(TouristInput i)
        {
            switch (Moment)
            {
                case TouristMoment.Liftoff: return !i.down;
                case TouristMoment.Space: return !i.down && !i.inAir;
                case TouristMoment.Orbit: return i.orbit && i.world == waitWorld;
                case TouristMoment.Arrive: return !i.down && i.world == waitWorld;
                case TouristMoment.Landed: case TouristMoment.Splashed: return i.down;
                default: return true;
            }
        }
    }
}
