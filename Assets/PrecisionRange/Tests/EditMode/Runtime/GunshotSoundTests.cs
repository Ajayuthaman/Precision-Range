using NUnit.Framework;
using PrecisionRange.Shooting;
using UnityEngine;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class GunshotSoundTests
    {
        [Test]
        public void Samples_HaveExpectedLengthAndPeak()
        {
            float[] samples = GunshotSound.Synthesise();

            Assert.That(samples.Length, Is.EqualTo(Mathf.CeilToInt(GunshotSound.SampleRate * GunshotSound.DurationSeconds)));
            float peak = 0f;
            foreach (float sample in samples)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }

            Assert.That(peak, Is.EqualTo(0.9f).Within(1e-4f), "Peak-normalised without clipping.");
        }

        [Test]
        public void Sound_IsLoudAtStartAndDecays()
        {
            float[] samples = GunshotSound.Synthesise();

            Assert.That(Rms(samples, 0, 2000), Is.GreaterThan(Rms(samples, samples.Length - 2000, 2000) * 10f));
        }

        [Test]
        public void Synthesis_IsDeterministic()
        {
            Assert.That(GunshotSound.Synthesise(), Is.EqualTo(GunshotSound.Synthesise()));
        }

        [Test]
        public void Create_ReturnsMonoClipAtSampleRate()
        {
            AudioClip clip = GunshotSound.Create();
            try
            {
                Assert.That(clip.channels, Is.EqualTo(1));
                Assert.That(clip.frequency, Is.EqualTo(GunshotSound.SampleRate));
                Assert.That(clip.length, Is.EqualTo(GunshotSound.DurationSeconds).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }

        private static float Rms(float[] samples, int start, int count)
        {
            double sum = 0d;
            for (int i = start; i < start + count; i++)
            {
                sum += samples[i] * samples[i];
            }

            return Mathf.Sqrt((float)(sum / count));
        }
    }
}
