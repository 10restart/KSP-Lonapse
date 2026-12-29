// MechJeb 2: its autopilots become Lonapse mod events, so the lines in Compat/MechJeb2/mechjeb.tsv play when the
// ascent, rendezvous, docking, landing or node autopilot takes over or lets go too early. A done ascent, landing or
// node burn has no event: the bridge sets mechjeb=1 while an autopilot flies and for a moment after, and the scenes
// written for it go first in Lonapse's own orbit_reached, land_done, touchdown and burn_done (MechJebRules).
// MechJeb is found through reflection, there is no dependency. Crewed ships only: the lines talk to a crew.
#if !DC_OFFLINE_TEST
using System;
using System.Collections.Generic;
using System.Reflection;

namespace Lonapse
{
    public sealed class MechJebBridge
    {
        private sealed class Pilot
        {
            public string key;
            public string[] types;
            public readonly AutopilotState state = new AutopilotState();
            public bool silent;                  // the node executor under another autopilot: no lines for it
            public int nodesAtStart, partsAtStart;
        }

        private const float PollEvery = 0.25f;
        /// <summary>After a vessel switch or a load the autopilots are taken as they are this long, without lines.</summary>
        private const float SettleAfterSwitch = 3f;

        private LonapseAddon host;
        private MethodInfo getMaster, getModule;
        private PropertyInfo enabledProp;
        private readonly List<Pilot> pilots = new List<Pilot>();
        private Vessel vessel;
        private float clock, pollLeft, settleUntil, doneAt = -100f;
        private bool failed;

        public bool Active { get { return getMaster != null && enabledProp != null && !failed; } }

        /// <summary>An autopilot flies the active vessel, or did its job less than MechJebRules.MomentAfter ago:
        /// mechjeb=1 for the tables. Never while MechJeb2 is switched off in the Mods tab.</summary>
        public bool Moment
        {
            get
            {
                if (!Active || PhraseClips.mutedMods.Contains("MechJeb2")) return false;
                foreach (Pilot p in pilots) if (p.state.On) return true;
                return clock - doneAt < MechJebRules.MomentAfter;
            }
        }

        public void Init(LonapseAddon owner)
        {
            host = owner;
            // MechJeb 2.15 calls its PVG ascent MechJebModuleAscentPVGAutopilot, newer builds MechJebModulePSGAutopilot
            Add(MechJebRules.Ascent, "MechJebModuleAscentPVGAutopilot", "MechJebModulePSGAutopilot", "MechJebModuleAscentClassicAutopilot");
            Add(MechJebRules.Rendezvous, "MechJebModuleRendezvousAutopilot");
            Add(MechJebRules.Docking, "MechJebModuleDockingAutopilot");
            Add(MechJebRules.Landing, "MechJebModuleLandingAutopilot");
            Add(MechJebRules.Node, "MechJebModuleNodeExecutor");
            try
            {
                if (!PhraseClips.AssemblyLoaded("MechJeb2")) return;
                foreach (AssemblyLoader.LoadedAssembly la in AssemblyLoader.loadedAssemblies)
                {
                    if (la == null || la.assembly == null || la.assembly.GetName().Name != "MechJeb2") continue;
                    Type ext = la.assembly.GetType("MuMech.VesselExtensions", false);
                    if (ext != null) getMaster = ext.GetMethod("GetMasterMechJeb", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Vessel) }, null);
                    Type cm = la.assembly.GetType("MuMech.ComputerModule", false);
                    if (cm != null) enabledProp = cm.GetProperty("Enabled", BindingFlags.Public | BindingFlags.Instance);
                    break;
                }
                if (Active) Log.Info("MechJeb found: autopilot lines on");
                else Log.Warn("MechJeb is installed but GetMasterMechJeb or ComputerModule.Enabled is missing: no autopilot lines (a new MechJeb version?)");
            }
            catch (Exception e) { getMaster = null; Log.Exception("MechJebBridge.Init", e); }
        }

        private void Add(string key, params string[] types) { pilots.Add(new Pilot { key = key, types = types }); }

        /// <summary>Every frame: reads the autopilots a few times a second and offers the events.</summary>
        public void Tick(float dt)
        {
            clock += dt;
            if (!Active) return;
            pollLeft -= dt;
            if (pollLeft > 0f) return;
            pollLeft = PollEvery;
            try { Poll(); }
            catch (Exception e)
            {
                failed = true;
                Log.Warn("MechJeb: reading the autopilots failed, stopped: " + e.Message);
            }
        }

        private void Poll()
        {
            Vessel v = FlightGlobals.ActiveVessel;
            if (!ReferenceEquals(v, vessel))
            {
                vessel = v;
                settleUntil = clock + SettleAfterSwitch;
                doneAt = -100f;
            }
            if (v == null || v.isEVA || !HighLogic.LoadedSceneIsFlight) return;
            object core = getMaster.Invoke(null, new object[] { v });
            bool settling = clock < settleUntil;
            foreach (Pilot p in pilots)
            {
                bool on = false;
                if (core != null) foreach (string t in p.types) if (ModuleOn(core, t)) { on = true; break; }
                if (!p.state.Step(on, clock, settling)) continue;
                if (p.state.On) Engaged(p, v); else Released(p, v);
            }
        }

        private bool ModuleOn(object core, string type)
        {
            if (getModule == null)
                getModule = core.GetType().GetMethod("GetComputerModule", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null);
            if (getModule == null) return false;
            object m = getModule.Invoke(core, new object[] { type });
            return m != null && (bool)enabledProp.GetValue(m, null);
        }

        private bool OtherOn(Pilot self)
        {
            foreach (Pilot p in pilots) if (p != self && p.key != MechJebRules.Node && p.state.Raw) return true;
            return false;
        }

        private static int Nodes(Vessel v)
        {
            try { return v.patchedConicSolver != null ? v.patchedConicSolver.maneuverNodes.Count : 0; } catch (Exception) { return 0; }
        }

        private void Engaged(Pilot p, Vessel v)
        {
            p.nodesAtStart = Nodes(v);
            p.partsAtStart = v.parts.Count;
            string ev = MechJebRules.OnEvent(p.key, OtherOn(p));
            p.silent = ev == null;
            if (ev != null) Offer(ev, v);
        }

        private void Released(Pilot p, Vessel v)
        {
            if (p.silent) { p.silent = false; return; }
            string outcome = MechJebRules.Outcome(p.key, v.situation == Vessel.Situations.ORBITING, v.LandedOrSplashed,
                                                  TargetDistance(v), Nodes(v), p.nodesAtStart, v.parts.Count, p.partsAtStart);
            if (outcome == "done") doneAt = clock;
            string ev = MechJebRules.EndEvent(p.key, outcome);
            if (ev != null) Offer(ev, v);
            else Log.Info("MechJeb " + p.key + " autopilot: " + (outcome ?? "ended") + (outcome == "done" ? ", its scenes go first for a moment" : ""));
        }

        private static double TargetDistance(Vessel v)
        {
            try
            {
                ITargetable t = v.targetObject;
                if (t == null || t.GetTransform() == null) return double.MaxValue;
                return (t.GetTransform().position - v.transform.position).magnitude;
            }
            catch (Exception) { return double.MaxValue; }
        }

        private void Offer(string ev, Vessel v)
        {
            if (host == null || host.director == null) return;
            if (host.probeMode) { Log.Info("MechJeb " + ev + ": a probe, no line"); return; }
            string why = host.director.OfferModEvent(ev, v, null, null, null);
            Log.Info("MechJeb " + ev + (why == null ? "" : " (not played: " + why + ")"));
        }
    }
}
#endif
