using System;
using UnityEngine;

namespace PrecisionRange.Shooting
{
    /// <summary>What a bullet stopped against; each surface has its own impact sound.</summary>
    public enum ImpactSurface
    {
        /// <summary>The target board: a sharp, bright knock.</summary>
        Board,

        /// <summary>The backstop, a wall or the floor: a dull, heavier thud.</summary>
        Backstop,
    }

    /// <summary>
    /// Synthesises the sound of a bullet striking a surface at runtime, like <see cref="GunshotSound"/>, so the
    /// project needs no audio assets.
    /// </summary>
    public static class ImpactSound
    {
        public const int SampleRate = 44100;
        public const float DurationSeconds = 0.25f;

        public static AudioClip Create(ImpactSurface surface)
        {
            float[] samples = Synthesise(surface);
            AudioClip clip = AudioClip.Create($"Impact {surface}", samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>Generates the mono samples, peak-normalised to 0.9. Deterministic for a given surface.</summary>
        public static float[] Synthesise(ImpactSurface surface)
        {
            bool board = surface == ImpactSurface.Board;

            // The board rings higher and dies quickly; the backstop is lower, softer and longer.
            float toneHz = board ? 230f : 85f;
            float toneDecay = board ? 0.03f : 0.07f;
            float noiseDecay = board ? 0.006f : 0.02f;
            float smoothing = board ? 0.45f : 0.12f;

            int count = Mathf.CeilToInt(SampleRate * DurationSeconds);
            var samples = new float[count];
            var random = new System.Random(board ? 4111 : 4127);
            float filtered = 0f;
            float peak = 0f;

            for (int i = 0; i < count; i++)
            {
                float time = i / (float)SampleRate;
                float noise = (float)((random.NextDouble() * 2d) - 1d);
                filtered += smoothing * (noise - filtered);

                float hit = filtered * Mathf.Exp(-time / noiseDecay);
                float body = Mathf.Sin(2f * Mathf.PI * toneHz * time) * Mathf.Exp(-time / toneDecay);
                float attack = Mathf.Clamp01(time / 0.0005f);

                float value = attack * ((hit * 0.9f) + (body * 0.7f));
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
