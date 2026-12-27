// Where on the face texture the eyelids take their colour from. A texture mod can paint hair on the head, and a fringe can hang over
// the eye, right where a stock kerbal has bare skin. Pure maths, so it can be tested with real textures without the game.
using System;

namespace Lonapse
{
    public static class LidSkin
    {
        /// <summary>How far two colours may be apart and still both be skin, as a share of the brightest one. The shadow that is
        /// painted around the eyes stays below it (0.27 on the stock women), grey hair is above it (0.44).</summary>
        public const float Apart = 0.35f;

        // places around the eye in its own size: x to the outer corner, y up. The first one is where the stock face is cleanest
        static readonly float[] Spots = { 0f, 1.5f, -1.6f, 0f, 0f, -2f, -1.4f, -1.2f, 1.5f, -0.6f };

        /// <summary>u, v of every point of LidMesh.skin. colour reads the texture: u and v in, r, g and b from 0 to 1 out.
        /// The lids get the first place that looks like most of the others. The inside of the rim goes along when its own
        /// place has another colour. The outside of the rim lies on the face and keeps what is painted there.</summary>
        public static float[] Uv(LidMesh m, Func<float, float, float[]> colour)
        {
            var uv = (float[])m.skinUv.Clone();
            if (colour == null) return uv;
            int n = Spots.Length / 2, best = 0, most = -1;
            var c = new float[n][];
            for (int i = 0; i < n; i++)
            {
                float u, v;
                Spot(m, i, out u, out v);
                c[i] = colour(u, v);
            }
            for (int i = 0; i < n; i++)
            {
                int same = 0;
                for (int k = 0; k < n; k++) if (Same(c[i], c[k])) same++;
                if (same > most) { most = same; best = i; }
            }
            float su, sv;
            Spot(m, best, out su, out sv);
            for (int i = 0; i < uv.Length / 2; i++)
            {
                if (i < LidMesh.LidStart && (!m.inside[i] || Same(c[best], colour(uv[i * 2], uv[i * 2 + 1])))) continue;
                uv[i * 2] = su; uv[i * 2 + 1] = sv;
            }
            return uv;
        }

        static void Spot(LidMesh m, int i, out float u, out float v)
        {
            m.FaceUv(Spots[i * 2] * m.eye.outer, Spots[i * 2 + 1], out u, out v);
        }

        public static bool Same(float[] a, float[] b)
        {
            float top = 0.05f, off = 0f;    // two very dark colours are the same
            for (int k = 0; k < 3; k++)
            {
                top = Math.Max(top, Math.Max(a[k], b[k]));
                off = Math.Max(off, Math.Abs(a[k] - b[k]));
            }
            return off <= Apart * top;
        }
    }
}
