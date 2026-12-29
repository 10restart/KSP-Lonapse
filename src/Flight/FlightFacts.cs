// Facts about the last seconds of the flight that a line can claim: a roll, a radio blackout, a part that broke off.
// Pure C#, no Unity or KSP, so the offline tests can fly it. The limits are reasoned starting values, not tuned in the game.
using System;

namespace Lonapse
{
    /// <summary>One moment of the flight. rad/s.</summary>
    public struct FactInput
    {
        public double rollRate;
        public double plasma, plasmaEnter;   // the strength now, and from where the radio goes
        public bool radio;                   // without the radio there is no blackout
        public bool blackout, recovering;    // the state of the BlackoutMachine
    }

    public sealed class FlightFacts
    {
        public const double RollRate = 0.1;       // rad/s, about 6 degrees per second
        public const double RollStopped = 0.03;
        public const double RollTime = 1;         // s before it is a real roll
        public const double RollMemory = 10;      // s somebody may still say that the roll is done
        public const double SoonShare = 0.5;      // of the plasma that takes the radio away
        public const double BackMemory = 120;     // s somebody may still say that the radio is back
        public const double PartMemory = 30;      // s a lost part is news

        private double time, rollFor, rolledAt, backAt, partAt, plasmaSlow;
        private bool turned;

        public FlightFacts() { Reset(); }

        public void Reset()
        {
            time = rollFor = plasmaSlow = 0;
            rolledAt = backAt = partAt = -1000;
            turned = false;
        }

        public void PartBroke() { partAt = time; }

        public void Update(FactInput i, double dt)
        {
            if (!(dt > 0)) return;
            time += dt;
            if (i.rollRate >= RollRate)
            {
                rollFor += dt;
                if (rollFor >= RollTime) turned = true;
            }
            else
            {
                rollFor = 0;
                if (turned && i.rollRate <= RollStopped) { turned = false; rolledAt = time; }
            }
            if (i.recovering) backAt = time;
            // follows the plasma a few seconds late, so the difference tells whether it grows
            plasmaSlow += (i.plasma - plasmaSlow) * Math.Min(1, dt / 3);
            BlackoutSoon = i.radio && !i.blackout && !i.recovering && !BlackoutOver
                           && i.plasma >= i.plasmaEnter * SoonShare && i.plasma > plasmaSlow + 0.01;
        }

        /// <summary>1 while it rolls, 2 just after the roll, otherwise 0.</summary>
        public int Rolling { get { return rollFor >= RollTime ? 1 : time - rolledAt <= RollMemory && rollFor <= 0 ? 2 : 0; } }
        /// <summary>The plasma grows and is halfway to a blackout.</summary>
        public bool BlackoutSoon { get; private set; }
        public bool BlackoutOver { get { return time - backAt <= BackMemory; } }
        public bool PartLost { get { return time - partAt <= PartMemory; } }
    }

    /// <summary>How the last landing went: how hard, how many bounces and how many approaches it took. For every ship,
    /// also under a parachute. The height is above the ground in m, the speeds in m/s.</summary>
    public sealed class LandingFacts
    {
        public const double FlightTime = 2;       // s in the air before the ground counts as a landing
        public const double HopTime = 0.5;        // s in the air that make a bounce
        public const double AwayTime = 10;        // s in the air and the last landing is history
        public const double ApproachHeight = 600; // the same limits as an aborted landing in the readout
        public const double Moving = 2, ClimbTime = 2;

        private bool seen, down, low;
        private double airFor, climbFor, lastSink;
        private int aborts;

        public LandingFacts() { Reset(); }

        public void Reset()
        {
            seen = down = low = Landed = false;
            airFor = climbFor = lastSink = Sink = 0;
            aborts = Bounces = Tries = 0;
        }

        /// <summary>A dt of 0 only looks for the contact, for a line that is picked before the next frame.</summary>
        public void Update(bool onGround, double vs, double height, double dt)
        {
            if (!seen) { seen = true; down = onGround; }
            if (onGround)
            {
                if (!down) Touch(Math.Max(lastSink, -vs));
                down = true; low = false;
                airFor = climbFor = 0;
                return;
            }
            if (!(dt > 0)) return;
            down = false;
            airFor += dt;
            lastSink = Math.Max(0, -vs);
            if (airFor > AwayTime) Landed = false;
            if (airFor > FlightTime && vs < -Moving && height < ApproachHeight) low = true;
            climbFor = vs > Moving ? climbFor + dt : 0;
            if (low && climbFor >= ClimbTime) { low = false; aborts++; }
        }

        private void Touch(double sink)
        {
            if (Landed)
            {
                Sink = Math.Max(Sink, sink);
                if (airFor >= HopTime) Bounces++;
                return;
            }
            if (airFor < FlightTime) return;
            Landed = true;
            Sink = sink; Bounces = 0;
            Tries = aborts + 1;
            aborts = 0;
        }

        /// <summary>The numbers below are about a landing that was seen.</summary>
        public bool Landed { get; private set; }
        public double Sink { get; private set; }
        public int Bounces { get; private set; }
        /// <summary>1 when it worked the first time.</summary>
        public int Tries { get; private set; }
    }
}
