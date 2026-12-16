using NUnit.Framework;
using PrecisionRange.Shooting;
using UnityEngine;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class BoltSoundTests
    {
        [Test]
        public void Click_IsPeakNormalisedToLevel()
        {
            float[] samples = BoltSound.Synthesise(3000f, 0.5f, 1);

            float peak = 0f;
            foreach (float sample in samples)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }

            Assert.That(peak, Is.EqualTo(0.4f).Within(1e-4f));
        }

        [Test]
        public void Click_IsShort()
        {
            float[] samples = BoltSound.Synthesise(3000f, 1f, 1);

            Assert.That(samples.Length, Is.EqualTo(Mathf.CeilToInt(BoltSound.SampleRate * BoltSound.DurationSeconds)));
        }

        [Test]
        public void OpenAndClose_CreatePlayableClips()
        {
            AudioClip open = BoltSound.CreateOpen();
            AudioClip close = BoltSound.CreateClose();
            try
            {
                Assert.That(open.length, Is.EqualTo(BoltSound.DurationSeconds).Within(0.01f));
                Assert.That(close.channels, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(open);
                Object.DestroyImmediate(close);
            }
        }
    }
}
