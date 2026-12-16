using System;
using UnityEngine;

namespace PrecisionRange.Shooting
{
    /// <summary>
    /// Synthesises a short rifle report at runtime, so the project ships without third-party audio assets.
    /// The sound is a sharp noise crack, a low body thump and a quieter decaying tail standing in for range echo.
    /// </summary>
    public static class GunshotSound
    {
        public const int SampleRate = 44100;
        public const float DurationSeconds = 0.6f;

        public static AudioClip Create()
        {
            float[] samples = Synthesise();
            AudioClip clip = AudioClip.Create("Gunshot", samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>Generates the mono samples, peak-normalised to 0.9. Deterministic for a given build.</summary>
        public static float[] Synthesise()
        {
            int count = Mathf.CeilToInt(SampleRate * DurationSeconds);
            var samples = new float[count];

            // Fixed seed keeps the sound identical every run.
            var random = new System.Random(1729);
            float lowPassed = 0f;
            float peak = 0f;

            for (int i = 0; i < count; i++)
            {
                float time = i / (float)SampleRate;
                float noise = (float)((random.NextDouble() * 2d) - 1d);

                // One-pole low-pass gives the tail a duller, more distant colour than the crack.
                lowPassed += 0.08f * (noise - lowPassed);

                float crack = noise * Mathf.Exp(-time / 0.012f);
                float thump = Mathf.Sin(2f * Mathf.PI * 70f * time) * Mathf.Exp(-time / 0.06f);
                float tail = lowPassed * 2.5f * Mathf.Exp(-time / 0.18f);
                float attack = Mathf.Clamp01(time / 0.0008f);

                float value = attack * ((crack * 0.9f) + (thump * 0.8f) + (tail * 0.35f));
                samples[i] = value;
                peak = Math.Max(peak, Math.Abs(value));
            }

            float gain = peak > 0f ? 0.9f / peak : 1f;
            for (int i = 0; i < count; i++)
            {
                samples[i] *= gain;
            }

            return samples;
        }
    }
}
