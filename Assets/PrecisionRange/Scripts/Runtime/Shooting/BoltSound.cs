using UnityEngine;

namespace PrecisionRange.Shooting
{
    /// <summary>
    /// Synthesises the metallic clicks of working a rifle bolt, so no third-party audio assets are needed.
    /// Each click is a very short noise burst with a ringing high tone, the opening click slightly lower and
    /// softer than the closing one.
    /// </summary>
    public static class BoltSound
    {
        public const int SampleRate = 44100;
        public const float DurationSeconds = 0.08f;

        public static AudioClip CreateOpen() => CreateClip("Bolt Open", Synthesise(2300f, 0.7f, 11));

        public static AudioClip CreateClose() => CreateClip("Bolt Close", Synthesise(3100f, 1f, 23));

        /// <summary>Mono samples, peak-normalised to <paramref name="level"/> × 0.8. Deterministic per seed.</summary>
        public static float[] Synthesise(float ringFrequency, float level, int seed)
        {
            int count = Mathf.CeilToInt(SampleRate * DurationSeconds);
            var samples = new float[count];
            var random = new System.Random(seed);
            float previousNoise = 0f;
            float peak = 0f;

            for (int i = 0; i < count; i++)
            {
                float time = i / (float)SampleRate;
                float noise = (float)((random.NextDouble() * 2d) - 1d);

                // Differencing removes the low end, leaving a thin, metallic tick.
                float highNoise = noise - previousNoise;
                previousNoise = noise;

                float tick = highNoise * Mathf.Exp(-time / 0.004f);
                float ring = Mathf.Sin(2f * Mathf.PI * ringFrequency * time) * Mathf.Exp(-time / 0.018f);
                float value = (tick * 0.7f) + (ring * 0.5f);
                samples[i] = value;
                peak = Mathf.Max(peak, Mathf.Abs(value));
            }

            float gain = peak > 0f ? (0.8f * level) / peak : 1f;
            for (int i = 0; i < count; i++)
            {
                samples[i] *= gain;
            }

            return samples;
        }

        private static AudioClip CreateClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
