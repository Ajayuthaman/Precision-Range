using NUnit.Framework;
using PrecisionRange.Shooting;
using UnityEngine;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class AimSwayTests
    {
        private const float Frame = 1f / 60f;

        private AimSwaySettings _settings;

        [SetUp]
        public void SetUp() => _settings = new AimSwaySettings();

        [Test]
        public void Sway_StaysWithinHipAmplitude()
        {
            var sway = new AimSway(_settings);

            float largest = MaxOffset(sway, 10f, scoped: false, holdBreath: false);

            Assert.That(largest, Is.GreaterThan(_settings.HipDegrees * 0.5f), "The aim should actually move.");
            Assert.That(largest, Is.LessThanOrEqualTo(_settings.HipDegrees * 1.01f));
        }

        [Test]
        public void Scope_ReducesSway()
        {
            float hip = MaxOffset(new AimSway(_settings), 10f, scoped: false, holdBreath: false);
            float scoped = MaxOffset(new AimSway(_settings), 10f, scoped: true, holdBreath: false);

            Assert.That(scoped, Is.LessThan(hip * 0.6f));
        }

        [Test]
        public void HoldingBreath_SteadiesTheAim()
        {
            var sway = new AimSway(_settings);
            Run(sway, 1f, holdBreath: true);

            Assert.That(sway.IsHoldingBreath, Is.True);
            float held = MaxOffset(sway, 2f, scoped: false, holdBreath: true);
            Assert.That(held, Is.LessThan(_settings.HipDegrees * 0.25f));
        }

        [Test]
        public void HoldingTooLong_ForcesRecovery()
        {
            var sway = new AimSway(_settings);

            Run(sway, _settings.HoldBreathSeconds + 0.1f, holdBreath: true);

            Assert.That(sway.IsHoldingBreath, Is.False);
            Assert.That(sway.IsRecovering, Is.True);
            Run(sway, _settings.RecoverySeconds + 0.1f, holdBreath: false);
            Assert.That(sway.IsRecovering, Is.False);
            Assert.That(sway.BreathRemaining, Is.EqualTo(1f));
        }

        [Test]
        public void ReleasingEarly_RefillsBreath()
        {
            var sway = new AimSway(_settings);
            Run(sway, 2f, holdBreath: true);
            Assert.That(sway.BreathRemaining, Is.LessThan(1f));

            Run(sway, 2.1f, holdBreath: false);

            Assert.That(sway.BreathRemaining, Is.EqualTo(1f).Within(1e-4f));
        }

        private static void Run(AimSway sway, float seconds, bool holdBreath)
        {
            for (float time = 0f; time < seconds; time += Frame)
            {
                sway.Update(Frame, false, holdBreath);
            }
        }

        private static float MaxOffset(AimSway sway, float seconds, bool scoped, bool holdBreath)
        {
            float largest = 0f;
            for (float time = 0f; time < seconds; time += Frame)
            {
                Vector2 offset = sway.Update(Frame, scoped, holdBreath);
                largest = Mathf.Max(largest, Mathf.Abs(offset.x), Mathf.Abs(offset.y));
            }

            return largest;
        }
    }
}
