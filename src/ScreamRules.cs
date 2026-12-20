// When somebody aboard screams, and which kind of scream fits. Pure C#, so the offline tests can drive it.
// The recordings are in Sounds/screams/<kind>_<m|f>, made by audio/build_screams.py.
using System;

namespace Lonapse
{
    public enum Scream { None, Yelp, Spin, Fall, Impact, Gasp, Whimper }   // the last two come from GaspRules

    public struct ScreamInput
    {
        public bool ready;           // physics runs and somebody can scream
        public bool down;            // on the ground or in the water
        public bool partLost;        // a part of the ship was destroyed since the last tick
        public bool plane;           // flies as a plane, so it can pull up
        public bool air;
        public bool chuteOpen;       // a parachute is open, or opens by itself
        public bool chutePacked;     // somebody can still open one
        public double height, vs, gravity;
        public double stopAccel;     // m/s2 at full thrust, NaN or 0 when nothing can brake
        public double stopSpeed;     // m/s the fuel can still take away, NaN when unknown
        public double wallTime;      // s until a plane flies into a slope or a building, 0 for none. Measured a few times a second
        public double spinTime;      // s that the ship is out of control (StressModel.lossOfControlTime)
    }

    public sealed class ScreamRules
    {
        public const double CrashSpeed = 20;       // m/s at the ground that is worth a scream
        public const double ImpactLead = 0.9;      // s before the ground. The recordings are longer, so the crash cuts them off
        public const double WallLead = 1.1, WallSure = 0.3;   // s, a slope that close can not be missed anymore
        public const double FallLead = 8, PackedLead = 4;   // s before the ground, later while there is still a parachute to open
        public const double FallGap = 2.5, YelpGap = 15, SpinGap = 25;   // FallGap: who does not scream yet joins in
        public const double SafeAfter = 1, DownAfter = 0.15;   // s until a held scream stops, after a rescue and on the ground

        double wallSeen, wallLeft, wallFor, doomedFor, safeFor, sinceFall, sinceYelp, sinceSpin, quiet, calmFor;
        bool impactDone;

        /// <summary>The last scream is out, so a part that breaks now is the crash.</summary>
        public bool ImpactSaid { get { return impactDone; } }

        /// <summary>The crash is seconds away and nothing helps anymore. Nobody talks now, they scream.</summary>
        public bool Certain { get; private set; }

        /// <summary>The long scream goes on. It starts with the fall or the last second and ends when they are saved, a short
        /// moment later, because the height and the wall are not steady. The crash cuts it off before that.</summary>
        public bool Holding { get; private set; }

        public ScreamRules() { Reset(); }

        public void Reset()
        {
            doomedFor = safeFor = quiet = wallSeen = wallFor = 0;
            wallLeft = double.PositiveInfinity;
            sinceFall = sinceYelp = sinceSpin = 1e6;
            calmFor = 0;
            impactDone = Certain = Holding = false;
        }

        /// <summary>The Sounds folder of a kind for one gender.</summary>
        public static string Folder(Scream s, bool female)
        {
            return "screams/" + s.ToString().ToLowerInvariant() + (female ? "_f" : "_m");
        }

        public static string Subtitle(Scream s)
        {
            switch (s)
            {
                case Scream.Yelp: return "Aah!";
                case Scream.Spin: return "Aa-a-a-aah!";
                case Scream.Fall: return "Aaaaaah!";
                case Scream.Impact: return "AAAAAAH!";
                case Scream.Gasp: return "[gasps]";
                case Scream.Whimper: return "[whimpers]";
                default: return null;
            }
        }

        /// <summary>Seconds until the ship hits the ground. In the air the drag holds the speed about where it is.</summary>
        public static double TimeLeft(ScreamInput i)
        {
            double sink = -i.vs, h = Math.Max(0, i.height);
            if (!(sink > 0)) return double.PositiveInfinity;
            if (i.air || !(i.gravity > 0)) return h / sink;
            return (Math.Sqrt(sink * sink + 2 * i.gravity * h) - sink) / i.gravity;
        }

        /// <summary>Nothing can prevent a hard crash anymore, not even full thrust or pulling up. An open parachute can.</summary>
        public static bool Doomed(ScreamInput i)
        {
            if (i.down || i.chuteOpen || !(i.vs < -5)) return false;
            if (i.plane && i.air) return StressModel.PlaneGround(i.vs, i.height, i.gravity) >= 0.95f;
            double accel = i.stopAccel > 0 && !(i.stopSpeed < -i.vs) ? i.stopAccel : 0;
            return LandingReader.ImpactSpeed(-i.vs, Math.Max(0, i.height), accel, i.air ? 0 : i.gravity) > CrashSpeed;
        }

        public Scream Update(ScreamInput i, double dt)
        {
            if (!(dt > 0)) return Scream.None;
            Scream s = Pick(i, dt);
            calmFor = Certain ? 0 : calmFor + dt;
            if (s == Scream.Fall || s == Scream.Impact) { Holding = true; calmFor = 0; }
            else if (calmFor > (i.down ? DownAfter : SafeAfter)) Holding = false;
            return s;
        }

        Scream Pick(ScreamInput i, double dt)
        {
            quiet = Math.Max(0, quiet - dt);
            sinceFall += dt; sinceYelp += dt; sinceSpin += dt;
            if (!i.ready) { doomedFor = wallFor = 0; Certain = false; return Scream.None; }

            // it is not measured every frame, so count down in between
            if (!(i.wallTime > 0) || i.down) { wallLeft = double.PositiveInfinity; wallFor = 0; }
            else
            {
                wallLeft = i.wallTime != wallSeen ? i.wallTime : wallLeft - dt;
                wallFor += dt;
            }
            wallSeen = i.wallTime;
            bool wall = wallFor > WallSure && wallLeft <= WallLead;

            if (wall) safeFor = 0;
            if (Doomed(i)) { doomedFor += dt; safeFor = 0; }
            else
            {
                doomedFor = 0;
                if (!wall) safeFor += dt;
                if (safeFor > 1) impactDone = false;   // saved, the next fall is a new one
            }
            double left = doomedFor > 0 ? TimeLeft(i) : double.PositiveInfinity;
            double lead = i.chutePacked ? PackedLead : FallLead;
            Certain = wall || left <= ImpactLead || (doomedFor > 0.6 && left < lead);
            // the last one goes before everything, also when somebody just screamed
            if (!impactDone && (wall || left <= ImpactLead)) { impactDone = true; return Say(Scream.Impact); }
            if (quiet > 0 || impactDone) return Scream.None;
            if (Holding && !Certain) return Scream.None;
            if (!Holding && i.partLost && sinceYelp > YelpGap) { sinceYelp = 0; return Say(Scream.Yelp); }
            // a short moment first, the height under a ship jumps at a cliff
            if (Certain && sinceFall > FallGap && left > ImpactLead + 1)
            {
                sinceFall = 0;
                return Say(Scream.Fall);
            }
            if (!Holding && !i.down && i.spinTime >= StressModel.LossOfControlTime && sinceSpin > SpinGap) { sinceSpin = 0; return Say(Scream.Spin); }
            return Scream.None;
        }

        Scream Say(Scream s) { quiet = 2.5; return s; }
    }

    /// <summary>They screamed, and then it went well after all. Once it is calm again somebody says something about it.</summary>
    public sealed class ReliefWatch
    {
        public const double Calm = 3, GiveUp = 25, Gap = 60;   // s

        bool scared;
        double calmFor, sinceLast = 1e6;

        /// <summary>The danger is over and the line still has to come.</summary>
        public bool Due { get { return scared && calmFor >= Calm; } }
        /// <summary>The same, or it is nearly over. Other talk waits for a moment.</summary>
        public bool Waiting { get { return scared && calmFor > 0; } }

        public void Reset() { scared = false; calmFor = 0; }

        public void Done() { Reset(); sinceLast = 0; }

        /// <summary>kind: what they scream now. danger: it can still go wrong. broken: it did, the crash has its own lines.</summary>
        public void Update(Scream kind, bool danger, bool broken, double dt)
        {
            if (!(dt > 0)) return;
            sinceLast += dt;
            if (broken) { Reset(); return; }
            // a yelp is about a part that is gone, and nobody is relieved about that
            if ((kind == Scream.Fall || kind == Scream.Spin || kind == Scream.Impact) && sinceLast > Gap) { scared = true; calmFor = 0; }
            if (!scared) return;
            calmFor = danger ? 0 : calmFor + dt;
            if (calmFor > GiveUp) Reset();   // too late to mention it
        }
    }
}
