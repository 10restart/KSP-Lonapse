// What the crew and Mission Control talk about after something bad: a wreck, a crew split over two pieces of it, or a
// dead kerbal. While it lasts these lines take the place of the normal chatter. Pure C#, no Unity or KSP, so the offline
// tests can drive it. ChatterDirector.Aftermath picks the scenes. The times are reasoned starting values.
using System;

namespace Lonapse
{
    public enum AftermathKind { None, Probe, Damage, Wreck, Loss }

    public sealed class Aftermath
    {
        public const int WreckParts = 3;          // fewer on the ground is a damaged craft (Damage)
        public const int ProbeWreckParts = 3;     // a probe has fewer parts to lose
        public const double ProbeTime = 120;      // and less to say
        public const double MinGap = 6;           // s, an exchange needs about that long itself
        public const double WreckTime = 240, FlyingWreckTime = 75, DamageTime = 90;

        public AftermathKind Kind { get; private set; }
        public int Said { get; private set; }
        private double until, next;

        public bool Active(double now) { return Kind != AftermathKind.None && now < until; }
        public bool Due(double now) { return Active(now) && now >= next; }

        /// <summary>The lost parts make it a wreck: many of them in a crash, or at least half of the craft in the air.</summary>
        public static bool IsWreck(int lost, int left, bool down, bool probe = false)
        {
            return lost >= (probe ? ProbeWreckParts : WreckParts) && (down || lost >= left);
        }

        /// <summary>A dead kerbal outweighs the wreck, and a wreck never ends the mourning.</summary>
        public void Start(AftermathKind kind, double now, double seconds, double firstIn, bool again = false)
        {
            if (kind == AftermathKind.None || !(seconds > 0)) return;
            if (Active(now) && kind < Kind) return;
            if (!Active(now) || kind != Kind || again) { Said = 0; next = now + firstIn; }
            until = Math.Max(Active(now) ? until : now, now + seconds);
            Kind = kind;
        }

        /// <summary>An exchange was queued. roll 0..1. After a wreck they come one after the other at first and get rare
        /// later. A death starts slower. The gap counts from the start of the exchange.</summary>
        /// rate is the radio amount. It counts half as much here (the square root), so a high amount still slows down.
        public void Spoke(double now, double roll, double rate = 1)
        {
            Said++;
            double gap = Said < 5 ? (Kind == AftermathKind.Loss ? 11 : 7.5) : Said < 9 ? 14 : Said < 13 ? 26 : 45;
            next = now + Math.Max(MinGap, gap / Math.Sqrt(rate > 0 ? rate : 1) * (0.8 + 0.5 * roll));
        }

        /// <summary>Nothing fits now, try again soon.</summary>
        public void Later(double now) { next = now + 5; }

        public void Stop() { Kind = AftermathKind.None; }
    }
}
