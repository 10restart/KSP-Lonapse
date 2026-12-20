// The crew of a plane among themselves: the checklist before the takeoff, the speed calls on the runway and a few words
// about the plane in the climb. It needs two kerbals who can talk, a tourist does not count. Only
// the checklist is also there for a kerbal alone, who reads it and answers it. TakeoffCalls decides when a
// speed is called. The tower and Mission Control are in ChatterDirector.Planes.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lonapse
{
    public partial class ChatterDirector
    {
        const float TakeoffCallWait = 2f;     // s the calls that can be missed wait for free air
        const int ClimbTalks = 4;             // exchanges soon after a takeoff, later they get rare

        /// <summary>A speed call rendered at the start of the roll. Rendered at the moment itself it would come late.</summary>
        sealed class ReadyCall { public PhraseEntry entry; public AudioClip clip; public bool dropped; }

        readonly TakeoffCalls takeoffCalls = new TakeoffCalls();
        readonly Dictionary<TakeoffCall, ReadyCall> readyCalls = new Dictionary<TakeoffCall, ReadyCall>();
        /// <summary>Rotation speed per craft name, until KSP closes. A revert to the launch keeps it.</summary>
        static readonly Dictionary<string, double> rotateSpeeds = new Dictionary<string, double>();
        KerbalVoice takeoffCaller;
        TakeoffCall waitingCall;
        float waitingCallAt, checklistAt = -1f, climbTalkAt = -1f;
        int climbTalks;
        bool towerTalkNext;

        /// <summary>The pilot and the one who reads the speeds. False with fewer than two kerbals who can.</summary>
        bool CockpitPair(out KerbalVoice pilot, out KerbalVoice other)
        {
            other = null;
            List<KerbalVoice> all = host.roster.voices;
            pilot = null;
            for (int i = 0; i < all.Count && pilot == null; i++)
                if (all[i] != null && all[i].isPilot && CanChat(all[i])) pilot = all[i];
            if (pilot == null) pilot = KerbalVoice.PickWithTrait(all, null, null, rng, k => CanChat(k) && !k.persona.IsTourist);
            if (pilot == null) return false;
            KerbalVoice first = pilot;
            other = KerbalVoice.PickWithTrait(all, null, null, rng, k => k != first && CanChat(k) && !k.persona.IsTourist);
            return other != null;
        }

        bool CockpitMayTalk { get { return host.CanStartAudio && host.settings.intercomEnabled && !Somber; } }

        bool runwayCleared, stoodStill;

        /// <summary>The plane rolls before anybody cleared it: the pilot was faster than the radio. Every frame.</summary>
        bool RollsUncleared(Vessel v, FlightSample s, WarningInput w)
        {
            if (!s.plane) return false;
            if (!w.onGround) { if (w.height > 10) runwayCleared = stoodStill = false; return false; }
            if (w.speed < 3) stoodStill = true;
            return stoodStill && !runwayCleared && w.speed >= 3 && w.speed < 40 && s.throttle > 0.3 && !AftermathOn && !InWreck(v) && OnTowerRunway(v);
        }

        void ResetTakeoff()
        {
            runwayCleared = stoodStill = false;
            takeoffCalls.Reset();
            DropReadyCalls();
            waitingCall = TakeoffCall.None;
            checklistAt = climbTalkAt = listAgainAt = probeListAt = -1f;
            climbTalks = 0;
            probePadFor = 0f;
        }

        void DropReadyCalls()
        {
            foreach (ReadyCall r in readyCalls.Values)
            {
                r.dropped = true;
                if (r.clip != null) UnityEngine.Object.Destroy(r.clip);
                r.clip = null;
            }
            readyCalls.Clear();
            takeoffCaller = null;
        }

        const float ListMaxWait = 60f;                       // s a checklist waits for free air
        const float ListAgainMin = 60f, ListAgainMax = 100f;  // s until the crew that still waits checks again
        const int ListAgainTimes = 3;
        bool listAgain;          // the line picked now is for a repeat, list_again in the table
        float listAgainAt = -1f;
        int listRepeats;

        /// <summary>Two kerbals read the checklist to each other, a kerbal alone reads it and answers it.</summary>
        bool ReadList(string ev, bool again)
        {
            listAgain = again;
            rtNumbersAt = -100f;
            bool ok = false;
            KerbalVoice pilot, other;
            if (CockpitPair(out pilot, out other)) ok = CrewScene(ev, true);   // forced: a checklist is read to its end
            else if (pilot != null && host.CanStartAudio && host.settings.radioEnabled && !radioSilent && !Somber)
            {
                PhraseScene sc = PickScene(ev + "_alone", null, x => x.IsIntercom);
                ok = sc != null && QueueOpenMic(pilot, null, PlayLines(sc));
                Log.Info("Exchange " + ev + "_alone" + (ok ? ": " + sc.Id + " queued, " + pilot.displayName : ": not queued"));
            }
            listAgain = false;
            rtNumbersAt = -100f;
            padTalk |= ok;
            return ok;
        }

        void ListAgainSoon(bool first)
        {
            if (first) listRepeats = 0;
            listAgainAt = first || ++listRepeats < ListAgainTimes ? clock + U(ListAgainMin, ListAgainMax) : -1f;
        }

        /// <summary>Still not gone a while after the checklist: they go over it again, in place of one more line about
        /// being ready.</summary>
        void ListAgainTick(string ev)
        {
            if (listAgainAt < 0f || clock < listAgainAt || !TakeoffAirFree) return;
            ReadList(ev, true);
            ListAgainSoon(false);
        }

        /// <summary>The plane was cleared for takeoff: the crew goes through its checklist.</summary>
        void ChecklistSoon() { checklistAt = clock + U(0.5f, 1.5f); }

        /// <summary>The plane is in the air: the tower and the crew have more to say during the climb.</summary>
        void ClimbTalkSoon()
        {
            climbTalkAt = clock + U(12f, 18f);
            climbTalks = 0;
            towerTalkNext = rng.NextDouble() < 0.5;
        }

        bool CrewScene(string ev, bool forced = false)
        {
            KerbalVoice pilot, other;
            if (!CockpitMayTalk || !CockpitPair(out pilot, out other)) return false;
            PhraseScene sc = PickScene(ev, null, x => x.IsIntercom);
            if (sc == null) return false;
            var lines = PlayLines(sc);
            // kerbal_a is the pilot in these scenes, also when the other one starts
            bool ok = lines.Count > 0 && QueueChatTurns(pilot, other, lines, lines.Count, null, forced);
            Log.Info("Exchange " + ev + (ok ? ": " + sc.Id + " queued, " + pilot.displayName + " and " + other.displayName : ": not queued"));
            return ok;
        }

        void PrepareCalls()
        {
            DropReadyCalls();
            KerbalVoice pilot;
            if (!CockpitMayTalk || !host.settings.takeoffCalls || !CockpitPair(out pilot, out takeoffCaller)) return;
            foreach (TakeoffCall c in new[] { TakeoffCall.V1, TakeoffCall.Rotate, TakeoffCall.Speed, TakeoffCall.Climb })
            {
                var lines = PlayLinesOf(PickScene(TakeoffCalls.Event(c), null, x => x.IsIntercom));
                if (lines == null) continue;
                var r = new ReadyCall { entry = lines[0] };
                readyCalls[c] = r;
                PhraseClips.Render(r.entry, takeoffCaller.isFemale, clip =>
                {
                    if (clip == null) return;
                    if (r.dropped) UnityEngine.Object.Destroy(clip);
                    else r.clip = clip;
                });
            }
        }

        List<PhraseEntry> PlayLinesOf(PhraseScene sc)
        {
            var lines = sc != null ? PlayLines(sc) : null;
            return lines != null && lines.Count > 0 ? lines : null;
        }

        /// <summary>Plays a rendered speed call. V1 and rotate push other talk aside, they mean nothing a second later.
        /// So behind a mayday, which is never cut off, no call is made.</summary>
        void SayTakeoffCall(TakeoffCall c)
        {
            ReadyCall r;
            if (AlarmOnAir || !readyCalls.TryGetValue(c, out r) || r.clip == null || !CockpitMayTalk || !CanChat(takeoffCaller))
            {
                Log.Info("Takeoff call " + c + " not spoken");
                return;
            }
            if (c == TakeoffCall.V1 || c == TakeoffCall.Rotate) MakeRoomForAction();
            PhraseClips.SetRuntimeClip(r.entry, r.clip);
            r.clip = null;   // the clip store destroys it
            QueueIntercomLine(takeoffCaller, r.entry, 0f);
            Log.Info("Takeoff call " + c + " at " + host.sample.srfSpeed.ToString("0") + " m/s by " + takeoffCaller.displayName);
        }

        /// <summary>Every frame for a plane, from PlaneTick.</summary>
        void TakeoffTick(Vessel v, WarningInput w, bool hold)
        {
            string craft = v.vesselName ?? "";
            double known;
            takeoffCalls.RotateSpeed = rotateSpeeds.TryGetValue(craft, out known) ? known : 0;
            bool wasRolling = takeoffCalls.Rolling;
            Vector3 up = (Vector3)v.upAxis;
            Transform t = v.ReferenceTransform;
            TakeoffCall call = takeoffCalls.Update(new TakeoffInput
            {
                ready = w.ready && w.inAir && t != null, onGround = w.onGround, speed = w.speed, vs = w.vs, height = w.height,
                pitch = t != null ? Math.Asin(Math.Max(-1f, Math.Min(1f, Vector3.Dot(t.up, up)))) * 180 / Math.PI : 0,
            }, Time.deltaTime);
            if (takeoffCalls.RotateSpeed > 0) rotateSpeeds[craft] = takeoffCalls.RotateSpeed;
            if (takeoffCalls.Rolling && !wasRolling) { checklistAt = listAgainAt = -1f; StopPadTalk(); PrepareCalls(); }
            if (takeoffCalls.Rolling && readyCalls.Count > 0) holdoff = Math.Max(holdoff, 0.5f);   // no small talk on the runway
            // broken off or long in the air
            if (!takeoffCalls.Rolling && wasRolling && call == TakeoffCall.None) { DropReadyCalls(); waitingCall = TakeoffCall.None; }

            if (call != TakeoffCall.None && readyCalls.Count > 0)
            {
                if (call == TakeoffCall.V1 || call == TakeoffCall.Rotate) { waitingCall = TakeoffCall.None; SayTakeoffCall(call); }
                else { waitingCall = call; waitingCallAt = clock; }
            }
            if (waitingCall != TakeoffCall.None)
            {
                bool late = clock - waitingCallAt > TakeoffCallWait;
                if (late || (!hold && TakeoffAirFree))
                {
                    TakeoffCall c = waitingCall;
                    waitingCall = TakeoffCall.None;
                    if (!late) SayTakeoffCall(c);
                    if (c == TakeoffCall.Climb) DropReadyCalls();
                }
            }

            if (checklistAt >= 0f && clock >= checklistAt)
            {
                if (!w.onGround || w.speed > 3 || AftermathOn || clock - checklistAt > ListMaxWait) checklistAt = -1f;
                else
                {
                    holdoff = Math.Max(holdoff, 0.5f);   // no small talk before the checklist
                    if (!hold && TakeoffAirFree) { checklistAt = -1f; ReadList("crew_ready", false); ListAgainSoon(true); }
                }
            }
            else if (padTalk && TakeoffAirFree) padTalk = false;
            if (!w.onGround || w.speed > 3 || AftermathOn) listAgainAt = -1f;
            else if (!hold && planeEvent == null) ListAgainTick("crew_ready");
            if (climbTalkAt >= 0f) ClimbTalkTick(w, hold);
        }

        bool TakeoffAirFree { get { return count == 0 && Idle && !Holding && !calloutPending && !ChatHoldsAir; } }

        void ClimbTalkTick(WarningInput w, bool hold)
        {
            if (w.onGround) { climbTalkAt = -1f; return; }
            if (AftermathOn) { climbTalkAt = -1f; return; }
            if (clock < climbTalkAt || hold || planeEvent != null || planeRadio.Approaching || CriticalNow || !TakeoffAirFree) return;
            if (host.stress.stress > Tu.intercomMaxStress) { climbTalkAt = clock + 10f; return; }
            bool tower = RuntimeDelivery.TowerOnAir && !handingOver;
            if (climbTalks >= ClimbTalks && !tower) { climbTalkAt = -1f; return; }   // the normal chatter goes on from here
            bool said = false;
            // the tower and the crew take turns, and one takes the place of the other when that has nothing to say
            for (int n = 0; n < 2 && !said; n++)
            {
                bool towerTurn = towerTalkNext;
                towerTalkNext = !towerTalkNext;
                if (!towerTurn) said = CrewScene("crew_plane");
                else if (tower && LaunchAirFree)
                {
                    int before = count;
                    PlayLaunchScene("tower_departure", 0f);
                    said = count > before;
                }
            }
            climbTalks++;
            climbTalkAt = clock + (climbTalks < ClimbTalks ? U(16f, 26f) : U(60f, 100f));
        }
    }
}
