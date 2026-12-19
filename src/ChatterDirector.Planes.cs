// The radio of a plane: the tower at the space center, Mission Control everywhere else. PlaneRadio decides when, the
// events tower_* and plane_* in Phrases/Crew/planes.tsv hold the lines. In a tower_* line the speaker mission_control
// is the tower: its own voice, its own radio sound and no quindar tones.
using System;
using UnityEngine;

namespace Lonapse
{
    public partial class ChatterDirector
    {
        const float PlaneCallMaxWait = 8f;   // s a call waits for a free radio, later it no longer fits the flight
        readonly PlaneRadio planeRadio = new PlaneRadio();
        Vessel planeVessel;
        string planeEvent;
        float planeEventAt;

        static bool IsTower(PhraseEntry e) { return e != null && RuntimeDelivery.IsTowerEvent(e.Event); }

        /// <summary>Meters along the ground to the space center, infinity on another body. Planet packs move the space
        /// center, KSP knows where it is.</summary>
        static double TowerDistance(Vessel v)
        {
            try
            {
                SpaceCenter sc = SpaceCenter.Instance;
                if (v == null || sc == null || v.mainBody == null || !ReferenceEquals(v.mainBody, FlightGlobals.GetHomeBody())) return double.PositiveInfinity;
                double d = PlaneRadio.GroundDistance(v.latitude, v.longitude, sc.Latitude, sc.Longitude, v.mainBody.Radius);
                return double.IsNaN(d) ? double.PositiveInfinity : d;
            }
            catch (Exception) { return double.PositiveInfinity; }
        }

        bool TowerWithin(Vessel v, double range) { return host.settings.towerRadio && TowerDistance(v) < range; }

        /// <summary>The exchange before a launch: the tower for a plane on the runway of the space center.</summary>
        string PadEvent(Vessel v)
        {
            bool runway = false;
            try { runway = v.landedAt != null && v.landedAt.IndexOf("runway", StringComparison.OrdinalIgnoreCase) >= 0; }
            catch (Exception) { }
            return host.sample.plane && runway && TowerWithin(v, PlaneRadio.FieldRange) ? "tower_ready" : "launch_pad";
        }

        /// <summary>The touchdown event of a plane, null for anything else.</summary>
        string PlaneTouchdownEvent()
        {
            FlightSample s = host.sample;
            if (!s.valid || !s.plane || s.atmDensity <= 0) return null;
            return TowerWithin(ActiveVessel, PlaneRadio.FieldRange) ? "tower_landed" : "plane_landed";
        }

        /// <summary>Every frame. hold: something else has the air, the call waits.</summary>
        void PlaneTick(float dt, bool hold)
        {
            Vessel v = ActiveVessel;
            if (!ReferenceEquals(v, planeVessel)) { planeVessel = v; planeRadio.Reset(); planeEvent = null; }
            FlightSample s = host.sample;
            if (v == null || host.warnings == null || !s.valid || s.eva || host.probeMode || host.railsWarp) return;
            WarningInput w = host.warnings.input;
            var i = new PlaneRadioInput
            {
                plane = s.plane, ready = w.ready && w.inAir, onGround = w.onGround, gear = w.gear, height = w.height, vs = w.vs, speed = w.speed,
            };
            if (s.plane) i.towerDist = TowerDistance(v);
            PlaneCall call = planeRadio.Update(i, Time.deltaTime);
            if (call != PlaneCall.None)
            {
                bool tower = host.settings.towerRadio && i.towerDist < (call == PlaneCall.Approach ? PlaneRadio.TowerRange : PlaneRadio.FieldRange);
                planeEvent = PlaneRadio.Event(call, tower);
                planeEventAt = clock;
                if (planeEvent != null) Log.Info("Plane radio: " + planeEvent + " at " + i.height.ToString("0") + " m, tower "
                                                 + (double.IsInfinity(i.towerDist) ? "none" : (i.towerDist / 1000).ToString("0.0") + " km"));
            }
            if (planeEvent == null) return;
            if (w.onGround || clock - planeEventAt > PlaneCallMaxWait)
            {
                Log.Info("Plane radio: " + planeEvent + " dropped, " + (w.onGround ? "already on the ground" : "no free radio"));
                planeEvent = null;
                return;
            }
            holdoff = Math.Max(holdoff, 0.5f);   // no new chatter before the call
            if (hold || !LaunchAirFree) return;
            string ev = planeEvent;
            planeEvent = null;
            PlayLaunchScene(ev, 0f);
        }
    }
}
