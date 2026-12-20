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
        public double spinTime;      // s that the ship is out of control (StressModel.lossOfControlTime)
    }

    public sealed class ScreamRules
    {
        public const double CrashSpeed = 20;       // m/s at the ground that is worth a scream
        public const double ImpactLead = 1.2;      // s before the ground, the crash cuts the scream off
        public const double FallLead = 8, PackedLead = 4;   // s before the ground, later while there is still a parachute to open
        public const double FallGap = 2.5, YelpGap = 15, SpinGap = 25;
        public const int FallsMost = 3;

        double doomedFor, safeFor, sinceFall, sinceYelp, sinceSpin, quiet;
        int falls;
        bool impactDone;

        /// <summary>The crash is seconds away and nothing helps anymore. Nobody talks now, they scream.</summary>
        public bool Certain { get; private set; }

        public ScreamRules() { Reset(); }

        public void Reset()
        {
            doomedFor = safeFor = quiet = 0;
            sinceFall = sinceYelp = sinceSpin = 1e6;
            falls = 0;
            impactDone = Certain = false;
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
            quiet = Math.Max(0, quiet - dt);
            sinceFall += dt; sinceYelp += dt; sinceSpin += dt;
            if (!i.ready) { doomedFor = 0; Certain = false; return Scream.None; }

            if (Doomed(i)) { doomedFor += dt; safeFor = 0; }
            else
            {
                doomedFor = 0;
                safeFor += dt;
                if (safeFor > 1) { falls = 0; impactDone = false; }   // saved, the next fall is a new one
            }
            double left = doomedFor > 0 ? TimeLeft(i) : double.PositiveInfinity;
            double lead = i.chutePacked ? PackedLead : FallLead;
            Certain = left <= ImpactLead || (doomedFor > 0.6 && left < lead);
            // the last one goes before everything, also when somebody just screamed
            if (!impactDone && left <= ImpactLead) { impactDone = true; return Say(Scream.Impact); }
            if (quiet > 0 || impactDone) return Scream.None;
            if (i.partLost && sinceYelp > YelpGap) { sinceYelp = 0; return Say(Scream.Yelp); }
            // a short moment first, the height under a ship jumps at a cliff
            if (Certain && falls < FallsMost && sinceFall > FallGap && left > ImpactLead + 1)
            {
                falls++;
                sinceFall = 0;
                return Say(Scream.Fall);
            }
            if (!i.down && i.spinTime >= StressModel.LossOfControlTime && sinceSpin > SpinGap) { sinceSpin = 0; return Say(Scream.Spin); }
            return Scream.None;
        }

        Scream Say(Scream s) { quiet = 2.5; return s; }
    }
}
