using NUnit.Framework;
using PrecisionRange.Shooting;
using UnityEngine;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class ImpactSoundTests
    {
        [TestCase(ImpactSurface.Board)]
        [TestCase(ImpactSurface.Backstop)]
        public void Samples_HaveExpectedLengthAndPeak(ImpactSurface surface)
        {
            float[] samples = ImpactSound.Synthesise(surface);

            Assert.That(samples.Length, Is.EqualTo(Mathf.CeilToInt(ImpactSound.SampleRate * ImpactSound.DurationSeconds)));
            float peak = 0f;
            foreach (float sample in samples)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }

            Assert.That(peak, Is.EqualTo(0.9f).Within(1e-4f));
        }

        [TestCase(ImpactSurface.Board)]
        [TestCase(ImpactSurface.Backstop)]
        public void Sound_IsDeterministic(ImpactSurface surface)
        {
            Assert.That(ImpactSound.Synthesise(surface), Is.EqualTo(ImpactSound.Synthesise(surface)));
        }

        [Test]
        public void Surfaces_SoundDifferent()
        {
            Assert.That(ImpactSound.Synthesise(ImpactSurface.Board), Is.Not.EqualTo(ImpactSound.Synthesise(ImpactSurface.Backstop)));
        }
    }
}
