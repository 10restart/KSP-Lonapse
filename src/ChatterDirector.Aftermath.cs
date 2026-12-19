// After a crash or the death of a kerbal the normal chatter does not fit. Its place is taken by the events after_wreck,
// after_split and after_loss in Phrases/Crew/events.tsv. Aftermath decides when, this file picks who talks to whom.
using System;
using System.Collections.Generic;

namespace Lonapse
{
    public partial class ChatterDirector
    {
        readonly Aftermath aftermath = new Aftermath();
        readonly HashSet<string> aftermathSaid = new HashSet<string>();
        readonly HashSet<string> aftermathCrew = new HashSet<string>();   // everyone of this flight, in any piece
        bool splitTurn;

        /// <summary>Something bad happened a short while ago: no normal chatter, jokes or reports.</summary>
        public bool AftermathOn { get { return !host.probeMode && aftermath.Active(clock); } }

        /// <summary>From the events: the active vessel is a wreck. down: on the ground or in the water.</summary>
        public void StartWreck(bool down)
        {
            if (host.probeMode) return;
            StartAftermath(AftermathKind.Wreck, (float)(down ? Aftermath.WreckTime : Aftermath.FlyingWreckTime));
            // a wreck on the ground gets no tower calls, checklists or welcome home. One that still flies may need the tower
            if (down) somberUntil = Math.Max(somberUntil, clock + (float)Aftermath.WreckTime);
        }

        void StartAftermath(AftermathKind kind, float seconds)
        {
            if (host.probeMode) return;
            if (!AftermathOn || aftermath.Kind != kind) aftermathSaid.Clear();
            aftermath.Start(kind, clock, seconds, U(7f, 10f));
            aftermathCrew.Clear();
            if (host.events != null) host.events.crewLoss.CopyKnown(aftermathCrew);
            splitTurn = true;
            if (HasChatItems() && !chatStarted) DropChat("aftermath");
            Log.Info("Aftermath: " + aftermath.Kind + " for " + seconds.ToString("0") + " s");
        }

        /// <summary>Vessel switch. Another piece of the wreck or a kerbal who climbed out keeps the aftermath, a ship
        /// with other kerbals has nothing to do with it.</summary>
        void AftermathVesselChanged()
        {
            if (!aftermath.Active(clock)) return;
            try
            {
                Vessel v = FlightGlobals.ActiveVessel;
                if (v != null)
                    foreach (ProtoCrewMember m in v.GetVesselCrew())
                        if (m != null && aftermathCrew.Contains(m.name)) return;
            }
            catch (Exception e) { Log.Exception("AftermathVesselChanged", e); }
            if (aftermath.Kind == AftermathKind.Wreck) somberUntil = -1f;
            aftermath.Stop();
            Log.Info("Aftermath: ended, another vessel");
        }

        /// <summary>Every frame. hold: something else has the air.</summary>
        void AftermathTick(bool hold)
        {
            if (hold || !AftermathOn || !aftermath.Due(clock)) return;
            if (!host.CanStartAudio || radioSilent || !TakeoffAirFree || airEventPrio > 0 || pendingEvents.Count > 0) return;
            if (AftermathLine()) aftermath.Spoke(clock, rng.NextDouble());
            else aftermath.Later(clock);
        }

        bool AftermathLine()
        {
            bool wreck = aftermath.Kind == AftermathKind.Wreck;
            // a kerbal in another piece of the wreck comes first, and then every other time
            if (wreck)
            {
                bool now = splitTurn;
                splitTurn = !splitTurn;
                if (now && SplitCrewLine()) return true;
            }
            KerbalVoice pilot, other;
            bool cabin = CockpitPair(out pilot, out other) && host.settings.intercomEnabled && !host.evaMode;
            PhraseScene sc = PickAftermath(wreck ? "after_wreck" : "after_loss",
                                           x => x.IsIntercom ? cabin : host.settings.radioEnabled);
            if (sc == null) return false;
            bool ok;
            if (sc.IsIntercom)
            {
                var lines = PlayLines(sc);
                // forced: the crew is under stress now, and that would end a normal chat
                ok = lines.Count > 0 && QueueChatTurns(pilot, other, lines, lines.Count, null, true);
            }
            else ok = EnqueueRadioScene(sc, null, 0.2f);
            return AftermathQueued(sc, ok);
        }

        PhraseScene PickAftermath(string ev, Predicate<PhraseScene> filter)
        {
            return PickScene(ev, null, x => !aftermathSaid.Contains(x.Id) && filter(x));
        }

        bool AftermathQueued(PhraseScene sc, bool ok)
        {
            aftermathSaid.Add(sc.Id);   // also when it failed, so another one gets its turn
            Log.Info("Aftermath: " + sc.Id + (ok ? " queued" : " not queued"));
            return ok;
        }

        /// <summary>The crew ended up in two pieces: they call each other on the radio. Only kerbals who were on this
        /// flight, other vessels are parked near the space center too.</summary>
        bool SplitCrewLine()
        {
            if (!host.settings.radioEnabled || host.events == null) return false;
            KerbalVoice here = null, there = null;
            foreach (KerbalVoice k in host.roster.voices) if (CanChat(k) && !k.away) { here = k; break; }
            foreach (KerbalVoice k in host.roster.radio)
                if (CanChat(k) && !k.onEva && aftermathCrew.Contains(k.name)) { there = k; break; }
            if (here == null || there == null) return false;
            PhraseScene sc = PickAftermath("after_split", x => true);
            if (sc == null) return false;
            var lines = PlayLines(sc);
            return AftermathQueued(sc, lines.Count > 0 && QueueRadioChat(here, there, lines));
        }
    }
}
