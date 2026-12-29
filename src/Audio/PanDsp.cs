// Puts a voice at its place in the cabin (CabinPan), on the audio thread. It is the last filter of the channel. Before
// the compressor and the saturation those would even out most of the difference again.
// No allocation in OnAudioFilterRead.
using System;
using UnityEngine;

namespace Lonapse
{
    public class PanDsp : MonoBehaviour
    {
        // set from the main thread, read on the audio thread
        private volatile float left = 1f, right = 1f, cut = 1f;
        private volatile int snap;            // a new line starts at its own place, it does not glide from the last speaker
        public float sampleRate = 48000f;

        private const float GlideSeconds = 0.04f;   // turning your head must not click
        private int seenSnap;
        private float l = 1f, r = 1f, a = 1f;
        private readonly float[] low = new float[8];
        private bool resting = true;

        public void Set(float leftGain, float rightGain, float cutCoefficient, bool newLine)
        {
            left = leftGain; right = rightGain; cut = cutCoefficient;
            if (newLine) snap++;
        }

        private static bool One(float v) { return Math.Abs(v - 1f) < 1e-4f; }

        /// <summary>1 for the left side, 2 for the right side, 0 for the middle, in Unity's channel order.</summary>
        private static int Side(int ch, int channels)
        {
            if (channels < 2) return 0;
            if (ch < 2) return ch + 1;
            if (channels == 4) return ch - 1;            // rear left and right
            if (channels >= 6 && ch >= 4) return (ch & 1) + 1;   // rear and side pairs, after centre and subwoofer
            return 0;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (data == null || channels < 1 || channels > low.Length || data.Length % channels != 0) return;
            float tl = left, tr = right, ta = cut;
            if (seenSnap != snap) { seenSnap = snap; l = tl; r = tr; a = ta; }
            if (One(tl) && One(tr) && One(ta) && One(l) && One(r) && One(a))
            {
                l = r = a = 1f;
                resting = true;
                return;
            }
            if (resting && data.Length > 0)
            {
                // start the high cut on the signal itself, an old value here would be a click
                for (int ch = 0; ch < channels; ch++) low[ch] = data[ch];
                resting = false;
            }
            float k = 1f - (float)Math.Exp(-1.0 / (GlideSeconds * Math.Max(8000f, sampleRate)));
            for (int i = 0; i < data.Length; i += channels)
            {
                l += (tl - l) * k; r += (tr - r) * k; a += (ta - a) * k;
                for (int ch = 0; ch < channels; ch++)
                {
                    float y = low[ch] + a * (data[i + ch] - low[ch]);
                    if (Math.Abs(y) < 1e-20f) y = 0f;
                    low[ch] = y;
                    int side = Side(ch, channels);
                    data[i + ch] = y * (side == 1 ? l : side == 2 ? r : (l + r) * 0.5f);
                }
            }
        }
    }
}
