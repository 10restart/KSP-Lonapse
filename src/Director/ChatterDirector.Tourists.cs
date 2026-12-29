// Tourists talk about what just happened to their ship. TouristWatch decides when. The lines are the events tour_* in
// Phrases/Crew/intercom_chatter.tsv, and for a ship with only tourists also the probe_crew scenes with the same topic in
// Phrases/Probe/crew.tsv.
using System.Collections.Generic;

namespace Lonapse
{
    public partial class ChatterDirector
    {
        const double TouristProbeShare = 0.5;   // with only tourists aboard, how often one talks to the probe and not to another tourist

        readonly TouristWatch tourists = new TouristWatch();
        Vessel touristVessel;

        /// <summary>From the events: a part of the active vessel broke off or was destroyed.</summary>
        public void TouristsSawPartLost() { tourists.Happened(TouristMoment.PartLost); }

        /// <summary>Every frame, after GroundTick and the calls of the crew.</summary>
        void TouristTick(float dt, bool hold)
        {
            Vessel v = ActiveVessel;
            FlightSample s = host.sample;
            if (v == null || !s.valid || v.isEVA || host.evaMode) return;
            if (!ReferenceEquals(v, touristVessel)) { touristVessel = v; tourists.Switch(); }
            CelestialBody b = v.mainBody;
            bool home = b != null && ReferenceEquals(b, FlightGlobals.GetHomeBody());
            tourists.Update(new TouristInput
            {
                onPad = v.situation == Vessel.Situations.PRELAUNCH,
                down = v.LandedOrSplashed,
                inAir = s.atmDepth > 0 && s.alt < s.atmDepth,
                orbit = v.situation == Vessel.Situations.ORBITING && b != null && v.orbit != null
                        && PacingRules.StableOrbit(v.orbit.eccentricity, v.orbit.PeR, b.minOrbitalDistance),
                away = b != null && !home && !FlightLogWatcher.IsStar(b),
                world = b != null ? b.bodyName : "",
            }, dt, host.railsWarp || s.packed);
            TouristMoment m = tourists.Moment;
            if (m == TouristMoment.None) return;
            bool landed = m == TouristMoment.Landed || m == TouristMoment.Splashed;
            string why = InWreck(v) || (AftermathOn && !OnlyDamaged) || Somber ? "nobody is in the mood"
                : landed && (tip.Tipped || strand.Stranded || !host.settings.groundTalk) ? "no celebration"
                : tourists.Late ? "no free air" : null;
            if (why != null) { DropTourists(why); return; }
            if (!tourists.Due || host.railsWarp || s.packed) return;
            if (!TouristAboard()) { tourists.Drop(); return; }
            // the calls of the crew itself come first
            if (hold || CriticalNow || FlightOnly || !CockpitMayTalk || !TakeoffAirFree || RadioAudible || airEventPrio != 0 || pendingEvents.Count > 0
                || planeEvent != null || momentEvent != null || (!liftoffDone && liftoffAt >= 0f && !host.probeMode) || orbitAt >= 0f) return;
            if (landed && (homeParty >= 0f || (party.Left > 0 && party.Said == 0) || (bodyTalk.Waiting && CrewOnAir))) return;
            // somebody who panics is not enjoying the view
            if (m != TouristMoment.PartLost && KerbalVoice.AnyPanic(host.roster.voices)) return;
            string id = SayTourists(m);
            if (id == null) { DropTourists("no scene for who is aboard"); return; }
            Log.Info("Tourists: " + TouristWatch.Event(m) + ", scene " + id);
            tourists.Said();
            // it takes the place of a celebration, so a landing does not get more talk with tourists aboard
            if (landed && party.Left > 0) party.Spoke(clock, rng.NextDouble());
        }

        void DropTourists(string why)
        {
            if (TouristAboard()) Log.Info("Tourists: " + TouristWatch.Event(tourists.Moment) + " dropped, " + why);
            tourists.Drop();
        }

        bool TouristAboard() { return host.roster.voices.Exists(k => k != null && k.persona.IsTourist); }

        /// <summary>Queues a scene for whoever is awake and gives its id. Null when there is none.</summary>
        string SayTourists(TouristMoment m)
        {
            string ev = TouristWatch.Event(m);
            List<KerbalVoice> guests = host.roster.voices.FindAll(k => CanChat(k) && k.persona.IsTourist);
            List<KerbalVoice> crew = host.roster.voices.FindAll(k => CanChat(k) && !k.persona.IsTourist);
            if (guests.Count == 0) return null;
            KerbalVoice guest = guests[rng.Next(guests.Count)];
            if (host.touristCabin && ProbeCrewPossible && (guests.Count < 2 || rng.NextDouble() < TouristProbeShare))
            {
                PhraseScene beeps = PickProbe(PhraseTable.ProbeCrewEvent, x => x.Topic == ev && FitsSpeaker(x, guest));
                if (beeps != null && QueueProbeCrew(guest, beeps, true)) return beeps.Id;
            }
            PhraseScene sc = PickScene(ev, null, x => x.IsIntercom && (x.Trait == Persona.TouristPair ? guests.Count > 1 : crew.Count > 0));
            if (sc == null) return null;
            KerbalVoice a = guest, b;
            if (sc.Trait == Persona.TouristPair)
            {
                guests.Remove(guest);
                b = guests[rng.Next(guests.Count)];
            }
            else
            {
                b = crew[rng.Next(crew.Count)];
                if (sc.Trait == Persona.ToTourist) { a = b; b = guest; }
            }
            List<PhraseEntry> lines = PlayLines(sc);
            // forced: a liftoff or a lost part is tense, and that would end a chat
            return lines.Count > 0 && QueueChatTurns(a, b, lines, lines.Count, null, true) ? sc.Id : null;
        }

        /// <summary>Debug tab: a scene of this event now.</summary>
        string DebugPlayTourists(TouristMoment m)
        {
            if (!host.IntercomOn) return "not played: the intercom is off";
            if (AlarmOnAir) return "not played: a mayday is on the air";
            if (HasChatItems() || IntercomAudible) return "not played: a chat is queued or playing, try again after it";
            PreemptChatter(false);
            holdUntil = -1f;
            string id = SayTourists(m);
            return id != null ? "played " + id : "not played: no tourist who can talk, or nobody to talk to";
        }
    }
}
