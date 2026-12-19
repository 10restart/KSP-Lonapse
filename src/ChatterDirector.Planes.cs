// The radio of a plane: the tower inside its radius around the space center, Mission Control everywhere else, never both. PlaneRadio decides when, the
// events tower_* and plane_* in Phrases/Crew/planes.tsv hold the lines. In a tower_* line the speaker mission_control
// is the tower: its own voice, its own radio sound and no quindar tones.
using System;
using UnityEngine;

namespace Lonapse
{
    public partial class ChatterDirector
    {
        const float PlaneCallMaxWait = 8f;   // s a call waits for a free radio, later it no longer fits the flight
        const float CheckinMaxWait = 30f;    // the check-in says the altitude of that moment, so it may come later
        const float ClearanceMaxWait = 30f;      // the plane stands still, so the clearance can wait
        const string Checkin = "plane_checkin";
        readonly PlaneRadio planeRadio = new PlaneRadio();
        Vessel planeVessel;
        Guid landedPlane;   // landed and not cleared again yet, kept while the player is on EVA
        string planeEvent;
        float planeEventAt;
        bool handingOver;   // the tower keeps the air until the pilot has called Mission Control

        /// <summary>The tower speaks this line of Mission Control. Outside the radius only its own events, like the handoff.</summary>
        static bool IsTower(PhraseEntry e) { return RuntimeDelivery.TowerSpeaks(e != null ? e.Event : null); }

        /// <summary>The tower has work to do, small talk with Mission Control waits until the plane has left its radius. The
        /// crew may still say something without an answer.</summary>
        static bool TowerAllows(PhraseScene sc)
        {
            if (!RuntimeDelivery.TowerOnAir || sc.Event != "chatter") return true;
            if (sc.McLines > 0) return false;
            foreach (PhraseEntry l in sc.Lines) if (l.English != null && l.English.IndexOf("Control", StringComparison.Ordinal) >= 0) return false;
            return true;
        }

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
            return host.sample.plane && OnTowerRunway(v) ? "tower_ready" : "launch_pad";
        }

        bool OnTowerRunway(Vessel v)
        {
            try { return v.landedAt != null && v.landedAt.IndexOf("runway", StringComparison.OrdinalIgnoreCase) >= 0 && TowerWithin(v, PlaneRadio.FieldRange); }
            catch (Exception) { return false; }
        }

        /// <summary>KSP reports a landing at the first touch, and a plane can bounce. PlaneRadio calls its landing once it
        /// stays down, so the normal touchdown exchange is left out.</summary>
        bool PlaneCallsLanding
        {
            get { FlightSample s = host.sample; return host.warnings != null && s.valid && s.plane && s.atmDensity > 0; }
        }

        static bool IsLandedEvent(string ev) { return ev == "tower_landed" || ev == "plane_landed"; }

        /// <summary>Every frame. hold: something else has the air, the call waits.</summary>
        void PlaneTick(float dt, bool hold)
        {
            Vessel v = ActiveVessel;
            if (!ReferenceEquals(v, planeVessel)) { planeVessel = v; planeRadio.Reset(); if (v != null && v.id == landedPlane) planeRadio.LandedBefore(); planeEvent = null; handingOver = false; RuntimeDelivery.TowerOnAir = false; }
            FlightSample s = host.sample;
            if (v == null || host.warnings == null || !s.valid || s.eva || host.probeMode || host.railsWarp)
            {
                if (v == null || s.eva || host.probeMode) RuntimeDelivery.TowerOnAir = false;
                return;
            }
            WarningInput w = host.warnings.input;
            var i = new PlaneRadioInput
            {
                plane = s.plane, ready = w.ready && w.inAir, onGround = w.onGround, gear = w.gear, height = w.height, vs = w.vs, speed = w.speed,
            };
            if (s.plane) i.towerDist = TowerDistance(v);
            i.runway = s.plane && w.onGround && w.speed < PlaneRadio.StandSpeed && OnTowerRunway(v);
            PlaneCall call = planeRadio.Update(i, Time.deltaTime);
            if (call == PlaneCall.Handoff && host.settings.towerRadio) handingOver = true;
            else if (call != PlaneCall.None || planeRadio.Zone || !host.settings.towerRadio || !s.plane) handingOver = false;   // another call goes to who has the air by then
            if (planeEvent == Checkin && planeRadio.Zone) planeEvent = null;   // turned back before the call
            bool tower = host.settings.towerRadio && (planeRadio.Zone || handingOver);
            if (tower != RuntimeDelivery.TowerOnAir)
            {
                RuntimeDelivery.TowerOnAir = tower;
                Log.Info("Plane radio: " + (tower ? "inside the radius of the tower" : "Mission Control has the air"));
            }
            if (call == PlaneCall.Handoff && !host.settings.towerRadio) call = PlaneCall.None;
            if (call == PlaneCall.Landed) landedPlane = v.id;
            else if (call == PlaneCall.Ready) landedPlane = Guid.Empty;
            if (call == PlaneCall.Landed && v.situation == Vessel.Situations.SPLASHED) call = PlaneCall.None;   // has its own exchange
            if (planeRadio.Settling) holdoff = Math.Max(holdoff, 0.5f);   // no talk about standing on the ground during a bounce
            if (call != PlaneCall.None)
            {
                planeEvent = PlaneRadio.Event(call, tower);
                planeEventAt = clock;
                if (planeEvent != null) Log.Info("Plane radio: " + planeEvent + " at " + i.height.ToString("0") + " m, tower "
                                                 + (double.IsInfinity(i.towerDist) ? "none" : (i.towerDist / 1000).ToString("0.0") + " km"));
            }
            if (planeEvent == null) return;
            bool ready = planeEvent == "tower_ready";
            if (ready && (!w.onGround || w.speed > 5)) { planeEvent = null; return; }   // already on its way
            bool down = w.onGround && !ready && !IsLandedEvent(planeEvent);
            if (down || clock - planeEventAt > (planeEvent == Checkin ? CheckinMaxWait : ready ? ClearanceMaxWait : PlaneCallMaxWait))
            {
                Log.Info("Plane radio: " + planeEvent + " dropped, " + (down ? "already on the ground" : "no free radio"));
                // without a goodbye to the tower the pilot still calls Mission Control
                bool next = planeEvent == "tower_handoff" && !w.onGround;
                planeEvent = next ? Checkin : null;
                planeEventAt = clock;
                if (!next) handingOver = false;
                return;
            }
            holdoff = Math.Max(holdoff, 0.5f);   // no new chatter before the call
            if (hold || !LaunchAirFree || (IsLandedEvent(planeEvent) && !w.onGround)) return;
            string ev = planeEvent;
            planeEvent = null;
            if (ev == "tower_handoff")
            {
                PlayLaunchScene(ev, 0f);
                planeEvent = Checkin;
                planeEventAt = clock;
                return;
            }
            if (ev != Checkin) { PlayLaunchScene(ev, 0f); return; }
            // the same pilot switches the frequency, calls Mission Control and says where the plane is
            handingOver = false;
            RuntimeDelivery.TowerOnAir = false;
            Log.Info("Plane radio: Mission Control has the air");
            PlayLaunchScene(Checkin, U(1.2f, 2f), lastCrewVoice != null && host.roster.voices.Contains(lastCrewVoice) ? lastCrewVoice : null);
        }
    }
}
