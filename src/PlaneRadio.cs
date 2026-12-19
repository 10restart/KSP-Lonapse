// When a plane calls on the radio: takeoff, approach, final, go-around, landing. Pure C#, no Unity or KSP, so the offline tests
// can fly it. ChatterDirector.Planes picks the lines. The limits are reasoned starting values, not tuned in the game.
using System;

namespace Lonapse
{
    public enum PlaneCall { None, Takeoff, Handoff, Approach, Final, GoAround, Landed }

    /// <summary>One moment of the flight. Meters, m/s and seconds.</summary>
    public struct PlaneRadioInput
    {
        public bool plane, onGround;
        public bool ready;          // physics runs, inside an atmosphere
        public GearState gear;
        public double height;       // wheels above the ground
        public double vs, speed;
        public double towerDist;    // along the ground to the space center, infinity when there is none here
    }

    /// <summary>
    /// Landing anywhere looks the same: wheels down, low and sinking. So it also works for a base or another planet. Only
    /// near the space center a plane that comes in from far is an approach before its wheels are down.
    /// </summary>
    public sealed class PlaneRadio
    {
        public const double TowerRange = 15000;    // the tower answers an approach
        public const double ZoneIn = 16000;        // the radius of the tower, measured through the air
        public const double ZoneOut = 18000;       // a bit wider on the way out, so the edge does not flicker
        public const double FieldRange = 6000;     // the final call
        public const double StopTime = 3;          // s on the ground without a break that end a flight, shorter is a bounce

        /// <summary>Inside the radius of the tower. There only the tower talks, outside only Mission Control.</summary>
        public bool Zone { get; private set; }

        /// <summary>The wheels touched, but it can still be a bounce.</summary>
        public bool Settling { get { return tookOff && groundFor > 0; } }

        private bool known, tookOff, approached, final, low;
        private double groundFor, airTime, sinceCall, approachFor, climbFor, wait, lowest, lastDist, closing;

        public void Reset()
        {
            Zone = known = tookOff = approached = final = low = false;
            groundFor = airTime = sinceCall = approachFor = climbFor = wait = closing = 0;
            lowest = lastDist = double.PositiveInfinity;
        }

        public PlaneRadio() { Reset(); }

        public PlaneCall Update(PlaneRadioInput i, double dt)
        {
            if (!i.plane) { Reset(); return PlaneCall.None; }
            if (!i.ready || !(dt > 0) || double.IsNaN(i.height) || double.IsNaN(i.vs)) return PlaneCall.None;
            if (!known)
            {
                known = true;
                // loaded in flight: no takeoff to talk about
                if (!i.onGround) { tookOff = true; airTime = 30; }
            }
            sinceCall += dt;
            wait -= dt;
            double away = double.IsInfinity(i.towerDist) ? i.towerDist : Math.Sqrt(i.towerDist * i.towerDist + i.height * i.height);
            bool wasInside = Zone;
            Zone = away < (Zone ? ZoneOut : ZoneIn);
            if (i.onGround)
            {
                groundFor += dt;
                approachFor = climbFor = 0;
                if (groundFor < StopTime) return PlaneCall.None;
                bool landed = tookOff;
                tookOff = approached = final = low = false;
                airTime = wait = 0;
                return landed ? Call(PlaneCall.Landed) : PlaneCall.None;
            }
            groundFor = 0;
            airTime += dt;

            if (!double.IsInfinity(i.towerDist) && !double.IsInfinity(lastDist))
                closing += ((lastDist - i.towerDist) / dt - closing) * Math.Min(1, dt);
            else closing = 0;
            lastDist = i.towerDist;
            if (wasInside && !Zone)
            {
                approached = final = low = false;
                tookOff = true;
                return Call(PlaneCall.Handoff);
            }

            if (!tookOff)
            {
                if (airTime > 30) tookOff = true;   // a hop along the ground
                else if (airTime >= 4 && i.height > 25 && i.vs > 0) { tookOff = true; return Call(PlaneCall.Takeoff); }
                return PlaneCall.None;
            }

            if (!approached)
            {
                bool inbound = i.towerDist < TowerRange && i.towerDist > 2500 && closing > 0.5 * i.speed && i.speed < 350
                               && i.vs < -1 && i.height < 3000;
                bool landing = i.gear == GearState.Down && i.vs < -1 && i.height < 600;
                bool fixedGear = i.gear == GearState.None && i.vs < -1.5 && i.height < 200;
                approachFor = inbound || landing || fixedGear ? approachFor + dt : 0;
                if (approachFor >= 4 && airTime > 40 && wait <= 0 && sinceCall > 10)
                {
                    approached = true;
                    lowest = i.height;
                    return Call(PlaneCall.Approach);
                }
                return PlaneCall.None;
            }

            lowest = Math.Min(lowest, i.height);
            if (i.height < 100 && i.gear != GearState.Up) low = true;
            climbFor = i.vs > 3 ? climbFor + dt : 0;
            if (climbFor >= 2.5 && i.height > lowest + (low ? 25 : 300))
            {
                // high up the plane just flew on, that needs no call
                bool around = low;
                approached = final = low = false;
                approachFor = 0;
                wait = around ? 25 : 60;
                return around ? Call(PlaneCall.GoAround) : PlaneCall.None;
            }
            if (!final && i.towerDist < FieldRange && i.height < 300 && i.height > 40 && i.vs < -1 && i.gear != GearState.Up && sinceCall > 8)
            {
                final = true;
                return Call(PlaneCall.Final);
            }
            return PlaneCall.None;
        }

        private PlaneCall Call(PlaneCall c) { sinceCall = 0; return c; }

        /// <summary>The phrase event of a call, null when nobody has lines for it (a final away from the tower).</summary>
        public static string Event(PlaneCall c, bool tower)
        {
            switch (c)
            {
                case PlaneCall.Takeoff: return tower ? "tower_airborne" : "plane_takeoff";
                case PlaneCall.Handoff: return "tower_handoff";
                case PlaneCall.Approach: return tower ? "tower_approach" : "plane_approach";
                case PlaneCall.Final: return tower ? "tower_final" : null;
                case PlaneCall.GoAround: return tower ? "tower_go_around" : "plane_go_around";
                case PlaneCall.Landed: return tower ? "tower_landed" : "plane_landed";
                default: return null;
            }
        }

        /// <summary>Distance along the ground between two places, in meters. Angles in degrees.</summary>
        public static double GroundDistance(double lat1, double lon1, double lat2, double lon2, double radius)
        {
            const double D = Math.PI / 180;
            double a = Math.Sin((lat2 - lat1) * D / 2), b = Math.Sin((lon2 - lon1) * D / 2);
            double h = a * a + Math.Cos(lat1 * D) * Math.Cos(lat2 * D) * b * b;
            return 2 * radius * Math.Asin(Math.Min(1, Math.Sqrt(h)));
        }
    }
}
