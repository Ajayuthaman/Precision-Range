using NUnit.Framework;
using PrecisionRange.Shooting;
using UnityEngine;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class SpringVector3Tests
    {
        private const float Stiffness = 170f;
        private const float Damping = 15f;

        [Test]
        public void Impulse_MovesAwayThenSettlesBackToRest()
        {
            var spring = new SpringVector3();
            spring.AddImpulse(new Vector3(0f, 0f, -0.8f));

            spring.Step(Vector3.zero, Stiffness, Damping, 0.03f);
            Assert.That(spring.Value.z, Is.LessThan(-0.01f), "The impulse should push the value away from rest.");

            Simulate(ref spring, Vector3.zero, 2f);
            Assert.That(spring.Value.magnitude, Is.LessThan(1e-4f));
            Assert.That(spring.Velocity.magnitude, Is.LessThan(1e-3f));
        }

        [Test]
        public void Step_ConvergesOnTarget()
        {
            var spring = new SpringVector3();
            var target = new Vector3(1f, -2f, 0.5f);

            Simulate(ref spring, target, 2f);

            Assert.That(Vector3.Distance(spring.Value, target), Is.LessThan(1e-3f));
        }

        [Test]
        public void LongFrame_StaysStable()
        {
            var spring = new SpringVector3();
            spring.AddImpulse(new Vector3(-120f, 0f, 0f));

            // One very long frame (an Editor hitch) must not blow up the integration.
            spring.Step(Vector3.zero, Stiffness, Damping, 0.5f);

            Assert.That(float.IsNaN(spring.Value.x), Is.False);
            Assert.That(Mathf.Abs(spring.Value.x), Is.LessThan(20f));
        }

        [Test]
        public void Reset_ClearsMotion()
        {
            var spring = new SpringVector3();
            spring.AddImpulse(Vector3.one);
            spring.Step(Vector3.zero, Stiffness, Damping, 0.02f);

            spring.Reset();

            Assert.That(spring.Value, Is.EqualTo(Vector3.zero));
            Assert.That(spring.Velocity, Is.EqualTo(Vector3.zero));
        }

        private static void Simulate(ref SpringVector3 spring, Vector3 target, float seconds)
        {
            const float frame = 1f / 60f;
            for (float time = 0f; time < seconds; time += frame)
            {
                spring.Step(target, Stiffness, Damping, frame);
            }
        }
    }
}
