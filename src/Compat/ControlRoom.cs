// Probe Control Room puts the player in a room at the Space Center while a probe flies. The three people at the desks there are
// made as kerbals, and for a moment they sit in the probe core. KSP can count them as crew in that moment and keeps that count
// until the ship changes. So Lonapse reads every crew through here and leaves them out, or a probe would get a crew that talks.
// The mod is found through reflection, there is no dependency.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Lonapse
{
    public static class ControlRoom
    {
        static bool looked, installed;
        static readonly Predicate<ProtoCrewMember> isDesk = Desk, isReal = k => !Desk(k);
        static FieldInfo active;
        static int frame = -1;
        static bool open;

        static bool Installed
        {
            get
            {
                if (looked) return installed;
                looked = true;
                try
                {
                    foreach (AssemblyLoader.LoadedAssembly la in AssemblyLoader.loadedAssemblies)
                    {
                        Type t = la != null && la.assembly != null ? la.assembly.GetType("ProbeControlRoom.ProbeControlRoom", false) : null;
                        if (t == null) continue;
                        installed = true;
                        active = t.GetField("isActive", BindingFlags.Static | BindingFlags.Public);
                        if (active != null && active.FieldType != typeof(bool)) active = null;
                        Log.Info("Probe Control Room found" + (active == null ? ", but not whether the player is in it (a new version?)" : ""));
                        break;
                    }
                }
                catch (Exception e) { Log.Exception("ControlRoom", e); }
                return installed;
            }
        }

        /// <summary>The player sits in the control room. That is no cabin and nobody aboard can be heard there but on the radio.</summary>
        public static bool Active
        {
            get
            {
                if (frame == Time.frameCount) return open;
                frame = Time.frameCount;
                bool was = open;
                try { open = HighLogic.LoadedSceneIsFlight && Installed && active != null && (bool)active.GetValue(null); }
                catch (Exception) { open = false; }
                if (open != was) Log.Info(open ? "The player is in the probe control room" : "The player left the probe control room");
                return open;
            }
        }

        /// <summary>Somebody at a desk of the control room. They are not in the list of kerbals of the save.</summary>
        static bool Desk(ProtoCrewMember k)
        {
            return k != null && k.type == ProtoCrewMember.KerbalType.Unowned && HighLogic.CurrentGame != null
                   && HighLogic.CurrentGame.CrewRoster != null && !HighLogic.CurrentGame.CrewRoster.Exists(k.name);
        }

        /// <summary>The crew of a vessel, as GetVesselCrew gives it, without the people of the control room.</summary>
        public static List<ProtoCrewMember> RealCrew(this Vessel v)
        {
            List<ProtoCrewMember> crew = v.GetVesselCrew();
            if (crew == null || crew.Count == 0 || !Installed || !crew.Exists(isDesk)) return crew;
            Log.WarnOnce("controlroom:desk", "KSP counts people of the probe control room as crew of " + Names.Of(v) + ", Lonapse leaves them out");
            return crew.FindAll(isReal);
        }

        public static int RealCrewCount(this Vessel v)
        {
            int n = v.GetCrewCount();
            return n == 0 || !Installed ? n : v.RealCrew().Count;
        }
    }
}
