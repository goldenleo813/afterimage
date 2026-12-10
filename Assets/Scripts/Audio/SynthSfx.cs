using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Afterimage
{
    // Placeholder sounds synthesized at startup: no audio files, nothing to download.
    [AutoStaticsCleanup]
    public static partial class SynthSfx
    {
        const int Rate = 44100;

        public static AudioClip Build(string name, float seconds, Func<float, float, float> sample)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                data[i] = sample(t, t / seconds) * Envelope(i, n);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 5 ms fade at both ends so no clip clicks.
        static float Envelope(int i, int n)
        {
            int fade = Rate / 200;
            if (i < fade) return (float)i / fade;
            if (i > n - fade) return (float)(n - i) / fade;
            return 1f;
        }

        static float Sine(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Square(float hz, float t) => Mathf.Sign(Sine(hz, t)) * 0.5f;
        static float Decay(float k, float u) => Mathf.Exp(-k * u);

        static uint noiseState = 22222;
        static float Noise()
        {
            noiseState ^= noiseState << 13; noiseState ^= noiseState >> 17; noiseState ^= noiseState << 5;
            return (noiseState / (float)uint.MaxValue) * 2f - 1f;
        }

        // Pitch sweeps integrate phase so the sweep is smooth.
        static AudioClip Sweep(string name, float seconds, float fromHz, float toHz, float decay, float gain, bool square = false)
        {
            float phase = 0f;
            return Build(name, seconds, (t, u) =>
            {
                float hz = Mathf.Lerp(fromHz, toHz, u);
                phase += 2f * Mathf.PI * hz / Rate;
                float s = square ? Mathf.Sign(Mathf.Sin(phase)) * 0.5f : Mathf.Sin(phase);
                return s * Decay(decay, u) * gain;
            });
        }

        public static AudioClip Shot(bool foe) =>
            Sweep(foe ? "shot_foe" : "shot", 0.11f, foe ? 980f : 1500f, foe ? 260f : 420f, 4f, 0.32f, square: true);

        public static AudioClip Hit()
        {
            float phase = 0f;
            return Build("hit", 0.22f, (t, u) =>
            {
                phase += 2f * Mathf.PI * Mathf.Lerp(420f, 90f, u) / Rate;
                return (Mathf.Sin(phase) * 0.7f + Noise() * 0.45f * Decay(14f, u)) * Decay(5f, u) * 0.8f;
            });
        }

        public static AudioClip Hurt() => Sweep("hurt", 0.28f, 300f, 70f, 2.5f, 0.6f, square: true);

        public static AudioClip Dash()
        {
            float lp = 0f;
            return Build("dash", 0.2f, (t, u) =>
            {
                float cutoff = Mathf.Lerp(0.04f, 0.4f, u);
                lp += (Noise() - lp) * cutoff;
                return lp * Mathf.Sin(Mathf.PI * u) * 0.9f;
            });
        }

        public static AudioClip Spark() => Build("spark", 0.06f, (t, u) => (Noise() * 0.5f + Sine(2600f, t) * 0.3f) * Decay(9f, u) * 0.4f);

        // Soft "sonar" ping that rides on each light pulse ring.
        public static AudioClip Ping() => Build("ping", 0.5f, (t, u) => (Sine(1760f, t) + Sine(2640f, t) * 0.3f) * Decay(9f, u) * 0.12f);

        public static AudioClip Boom()
        {
            float lp = 0f, phase = 0f;
            return Build("boom", 0.9f, (t, u) =>
            {
                lp += (Noise() - lp) * 0.035f;
                phase += 2f * Mathf.PI * Mathf.Lerp(120f, 30f, u) / Rate;
                return (lp * 2.2f + Mathf.Sin(phase) * 0.8f) * Decay(3.2f, u) * 0.75f;
            });
        }

        public static AudioClip Arpeggio(string name, float[] notes, float noteLen, float gain)
        {
            float total = noteLen * notes.Length + 0.35f;
            return Build(name, total, (t, u) =>
            {
                float s = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float start = i * noteLen * 0.85f;
                    if (t < start) continue;
                    float lt = t - start;
                    s += (Sine(notes[i], t) * 0.7f + Square(notes[i] * 0.5f, t) * 0.2f) * Mathf.Exp(-lt * 5f);
                }
                return s * gain;
            });
        }

        public static AudioClip Click() { return Build("click", 0.025f, (t, u) => Noise() * Decay(8f, u) * 0.5f); }

        // Looping bed: a cold electrical hum with a slow swell, like standing inside an instrument.
        public static AudioClip AmbientBed()
        {
            float brown = 0f, lp = 0f;
            const float len = 8f;
            return Build("ambient", len, (t, u) =>
            {
                brown = Mathf.Clamp(brown + Noise() * 0.02f, -1f, 1f);
                lp += (brown - lp) * 0.05f;
                float swell = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * u); // one full cycle per loop: seamless
                float drone = (Sine(55f, t) + Sine(110f, t) * 0.35f + Sine(164.5f, t) * 0.15f + Sine(220.5f, t) * 0.06f) * 0.16f * swell;
                return lp * 0.25f + drone;
            });
        }
    }
}
