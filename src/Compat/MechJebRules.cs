// MechJeb autopilots without KSP: when a new state counts, how a job ended and which mod event that is. MechJebBridge
// reads MechJeb and asks these. A done ascent, landing or node burn has no event of its own: Lonapse's own
// orbit_reached, land_done, touchdown and burn_done play then, and the scenes written for the autopilot (mechjeb=1) go
// first, so there is one reaction and nobody praises the pilot for the computer's work.
using System;

namespace Lonapse
{
    public static class MechJebRules
    {
        public const string Ascent = "ascent", Rendezvous = "rdv", Docking = "dock", Landing = "land", Node = "node";

        /// <summary>MechJeb switches its modules for a moment while it works: a new state counts after this many seconds.</summary>
        public const float Settle = 1.5f;

        /// <summary>After an autopilot did its job its scenes still go first this long, so orbit_reached, land_done and
        /// burn_done can come a little after the autopilot let go.</summary>
        public const float MomentAfter = 30f;

        /// <summary>A rendezvous counts as done with the target this close, in meters.</summary>
        public const double RendezvousDone = 1000;

        /// <summary>The mod event for an autopilot switched on, null for the node executor while another autopilot
        /// drives it (a rendezvous or a landing runs its burns through it).</summary>
        public static string OnEvent(string key, bool otherRunning)
        {
            if (key == Node && otherRunning) return null;
            return "mechjeb." + key + "_on";
        }

        /// <summary>How a job ended: "done" (it did it), "off" (switched off before), or null for no line: a docking that
        /// ended docked (Lonapse has its own docking lines), a node burn switched off before the end.</summary>
        public static string Outcome(string key, bool orbiting, bool landed, double targetDistance,
                                     int nodesNow, int nodesAtStart, int partsNow, int partsAtStart)
        {
            switch (key)
            {
                case Ascent: return orbiting ? "done" : "off";
                case Landing: return landed ? "done" : "off";
                case Rendezvous: return targetDistance < RendezvousDone ? "done" : "off";
                case Docking: return partsNow > partsAtStart ? null : "off";
                case Node: return nodesNow < nodesAtStart ? "done" : null;
                default: return null;
            }
        }

        /// <summary>The mod event for the end of a job, or null. Only a rendezvous has a done event: the other jobs end
        /// in a moment Lonapse already talks about.</summary>
        public static string EndEvent(string key, string outcome)
        {
            if (outcome == "off") return "mechjeb." + key + "_off";
            if (outcome == "done" && key == Rendezvous) return "mechjeb.rdv_done";
            return null;
        }

        /// <summary>A scene written for the autopilot: its when asks for mechjeb=1.</summary>
        public static bool AsksMechJeb(string when)
        {
            if (string.IsNullOrEmpty(when)) return false;
            foreach (string t in when.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                if (t == "mechjeb=1") return true;
            return false;
        }
    }

    /// <summary>One autopilot: its raw state from MechJeb and the state that counts after MechJebRules.Settle.</summary>
    public sealed class AutopilotState
    {
        public bool Raw { get; private set; }
        public bool On { get; private set; }
        private float rawSince;

        /// <summary>A new reading. True when the state that counts changed now. Settling (a vessel switch or a load)
        /// takes the reading as it is, without a change.</summary>
        public bool Step(bool raw, float now, bool settling)
        {
            if (raw != Raw) { Raw = raw; rawSince = now; }
            if (settling) { On = Raw; return false; }
            if (Raw == On || now - rawSince < MechJebRules.Settle) return false;
            On = Raw;
            return true;
        }
    }
}
