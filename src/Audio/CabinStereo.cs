// Crew voices come from their seat while you look through the eyes of a kerbal. Also when you float around with FreeIva:
// it keeps KSP in IVA mode and moves the same InternalCamera, so there is nothing special for it here.
// Mission Control, the tower, the countdown, probes and everybody outside the ship stay in the middle.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lonapse
{
    public class CabinStereo
    {
        private Vessel vessel;
        private Transform camera;      // null when nothing should be placed this frame
        private string self;           // the kerbal you look through, always in the middle

        /// <summary>Once per frame, before Place.</summary>
        public void Begin(bool inCabin)
        {
            camera = null;
            vessel = null;
            self = null;
            if (!inCabin) return;
            try
            {
                InternalCamera ic = InternalCamera.Instance;
                Vessel v = FlightGlobals.ActiveVessel;
                if (ic == null || v == null || v.isEVA) return;
                Kerbal eyes = CameraManager.Instance != null ? CameraManager.Instance.IVACameraActiveKerbal : null;
                if (eyes != null && eyes.protoCrewMember != null) self = eyes.protoCrewMember.name;
                vessel = v;
                camera = ic.transform;
            }
            catch (Exception e) { Log.Exception("CabinStereo.Begin", e); }
        }

        /// <summary>Put the line of this crew channel at its seat, or in the middle when there is no seat to be found.</summary>
        public void Place(VoiceChannel c, Tuning tu)
        {
            if (!c.Busy) return;
            CabinPan pan = CabinPan.Center;
            float metres = 0f;
            KerbalVoice who = c.speaker;
            if (camera != null && who != null && !who.away && !who.onEva && who.name != self)
            {
                try
                {
                    Kerbal k = Find(who.name);
                    if (k != null)
                    {
                        Transform head = k.eyeTransform != null ? k.eyeTransform : k.transform;
                        // a direction, not a point: seats can scale a kerbal and the camera hangs under one
                        Vector3 to = head.position - camera.position;
                        metres = to.magnitude;
                        Vector3 at = Quaternion.Inverse(camera.rotation) * to;
                        pan = CabinPan.At(at.x, at.y, at.z, tu.cabinPanNear, tu.cabinPanFar, tu.cabinFarDistance, tu.cabinFarDb);
                    }
                }
                catch (Exception e) { pan = CabinPan.Center; Log.Exception("CabinStereo.Place", e); }
            }
            if (c.SetPan(pan, tu.cabinFarHz) && metres > 0f)
                Log.Debug("Cabin stereo: " + who.name + " at " + metres.ToString("0.0") + " m, left " + pan.left.ToString("0.00") +
                          ", right " + pan.right.ToString("0.00") + ", far " + pan.far.ToString("0.00"));
        }

        private Kerbal Find(string name)
        {
            List<ProtoCrewMember> crew = vessel.RealCrew();
            if (crew == null) return null;
            for (int i = 0; i < crew.Count; i++)
                if (crew[i] != null && crew[i].name == name) return crew[i].KerbalRef;   // null when that interior is not there
            return null;
        }
    }
}
