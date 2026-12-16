using NUnit.Framework;
using PrecisionRange.Common;
using PrecisionRange.Domain.Geometry;
using UnityEngine;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class DomainConversionsTests
    {
        [Test]
        public void Vector3_RoundTripKeepsComponents()
        {
            var original = new Vector3(1.25f, -2.5f, 10f);

            Vector3 roundTrip = original.ToDomain().ToUnity();

            Assert.That(roundTrip, Is.EqualTo(original));
        }

        [Test]
        public void Vector2_RoundTripKeepsComponents()
        {
            var original = new Vector2(960f, 540f);

            Vector2 roundTrip = original.ToDomain().ToUnity();

            Assert.That(roundTrip, Is.EqualTo(original));
        }

        [Test]
        public void Vector3D_MapsAxesOneToOne()
        {
            Vector3 converted = new Vector3D(1d, 2d, 3d).ToUnity();

            Assert.That(converted.x, Is.EqualTo(1f));
            Assert.That(converted.y, Is.EqualTo(2f));
            Assert.That(converted.z, Is.EqualTo(3f));
        }
    }
}
