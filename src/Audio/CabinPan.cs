// Where a crew voice sits in the cabin: a gain for each ear and how dull it sounds, from the place of the kerbal
// relative to the camera. Pure C#, no Unity, tested offline.
// The numbers are starting values, not measurements. They are tuned in the game.
using System;

namespace Lonapse
{
    public struct CabinPan
    {
        // Up to here somebody sounds next to you, m. Neighbouring seats fall inside it.
        public const float NearM = 1.5f;
        // Closer than this there is no real side anymore, so the voice moves to the middle, m.
        public const float CenterFromM = 0.4f, CenterAtM = 0.1f;

        /// <summary>Gain per ear, 1 is unchanged. Never above 1, so a pan can not clip.</summary>
        public float left, right;
        /// <summary>0 next to you, 1 at the far distance and beyond. This drives the high cut.</summary>
        public float far;

        public static CabinPan Center { get { return new CabinPan { left = 1f, right = 1f, far = 0f }; } }

        /// <param name="x">metres to the right of the camera</param>
        /// <param name="y">metres above the camera</param>
        /// <param name="z">metres in front of the camera</param>
        /// <param name="panNear">how much the far ear loses for somebody next to you, 0 to 1</param>
        /// <param name="panFar">the same at the far distance</param>
        /// <param name="farM">from here on it gets no softer or duller</param>
        /// <param name="farDb">loudness lost at the far distance, dB (positive)</param>
        public static CabinPan At(float x, float y, float z, float panNear, float panFar, float farM, float farDb)
        {
            double d = Math.Sqrt((double)x * x + (double)y * y + (double)z * z);
            if (double.IsNaN(d) || double.IsInfinity(d) || d < CenterAtM) return Center;
            farM = Math.Max(NearM + 0.5f, DcMath.Finite(farM));
            // logarithmic, every doubling of the distance counts the same
            float t = d <= NearM ? 0f : DcMath.Clamp01((float)(Math.Log(d / NearM) / Math.Log(farM / NearM)));
            float side = (float)(x / d) * DcMath.Smooth(d, CenterAtM, CenterFromM);
            float pan = side * DcMath.Lerp(DcMath.Clamp01(DcMath.Finite(panNear)), DcMath.Clamp01(DcMath.Finite(panFar)), t);
            float level = MixMath.DbToLin(-Math.Max(0f, DcMath.Finite(farDb)) * t);
            CabinPan p;
            p.left = level * (1f - Math.Max(0f, pan));
            p.right = level * (1f + Math.Min(0f, pan));
            p.far = t;
            return p;
        }

        /// <summary>
        /// Coefficient of the one-pole high cut (y += a * (x - y)). 1 next to you, so nothing changes there, and the
        /// cutoff at the far distance.
        /// </summary>
        public static float CutCoefficient(float far, float farHz, float rate)
        {
            if (!(rate >= 8000f)) rate = 48000f;
            double a = 1.0 - Math.Exp(-2.0 * Math.PI * Math.Max(100f, DcMath.Finite(farHz, 1500f)) / rate);
            return (float)Math.Pow(a, DcMath.Clamp01(DcMath.Finite(far)));
        }
    }
}
