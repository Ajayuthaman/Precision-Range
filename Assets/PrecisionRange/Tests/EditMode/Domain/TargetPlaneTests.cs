using System;
using NUnit.Framework;
using PrecisionRange.Domain.Geometry;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class TargetPlaneTests
    {
        private const double Tolerance = 1e-12;

        [Test]
        public void Axes_MatchShooterView()
        {
            TargetPlane plane = DomainTestData.CreateTargetPlane();

            AssertVector(plane.Right, new Vector3D(1d, 0d, 0d));
            AssertVector(plane.Up, new Vector3D(0d, 1d, 0d));
            AssertVector(plane.Normal, new Vector3D(0d, 0d, -1d));
        }

        [Test]
        public void ToLocal_MeasuresFromCentre()
        {
            TargetPlane plane = DomainTestData.CreateTargetPlane();

            Vector2D local = plane.ToLocal(new Vector3D(0.2d, 1.3d, 10d));

            Assert.That(local.X, Is.EqualTo(0.2d).Within(Tolerance));
            Assert.That(local.Y, Is.EqualTo(0.3d).Within(Tolerance));
        }

        [Test]
        public void ToWorld_IsInverseOfToLocal()
        {
            TargetPlane plane = DomainTestData.CreateTargetPlane();
            var original = new Vector2D(-0.17d, 0.42d);

            Vector2D roundTrip = plane.ToLocal(plane.ToWorld(original));

            Assert.That(roundTrip.X, Is.EqualTo(original.X).Within(Tolerance));
            Assert.That(roundTrip.Y, Is.EqualTo(original.Y).Within(Tolerance));
        }

        [Test]
        public void SignedDistance_IsPositiveOnShooterSide()
        {
            TargetPlane plane = DomainTestData.CreateTargetPlane();

            Assert.That(plane.SignedDistance(new Vector3D(0d, 1d, 0d)), Is.EqualTo(10d).Within(Tolerance));
            Assert.That(plane.SignedDistance(new Vector3D(0d, 1d, 12d)), Is.EqualTo(-2d).Within(Tolerance));
        }

        [Test]
        public void TryIntersectRay_HitsPlaneInFront()
        {
            TargetPlane plane = DomainTestData.CreateTargetPlane();

            bool hit = plane.TryIntersectRay(new Vector3D(0d, 1d, 0d), new Vector3D(0.01d, 0d, 1d), out Vector3D point);

            Assert.That(hit, Is.True);
            AssertVector(point, new Vector3D(0.1d, 1d, 10d));
        }

        [Test]
        public void TryIntersectRay_RejectsParallelAndBackwardRays()
        {
            TargetPlane plane = DomainTestData.CreateTargetPlane();

            Assert.That(plane.TryIntersectRay(Vector3D.Zero, new Vector3D(1d, 0d, 0d), out _), Is.False);
            Assert.That(plane.TryIntersectRay(Vector3D.Zero, new Vector3D(0d, 0d, -1d), out _), Is.False);
        }

        [Test]
        public void Constructor_OrthogonalisesUpHint()
        {
            var plane = new TargetPlane(Vector3D.Zero, new Vector3D(0d, 0d, -1d), new Vector3D(0d, 1d, 0.5d));

            AssertVector(plane.Up, new Vector3D(0d, 1d, 0d));
        }

        [Test]
        public void Constructor_RejectsDegenerateAxes()
        {
            Assert.Throws<ArgumentException>(() => new TargetPlane(Vector3D.Zero, Vector3D.Zero, Vector3D.Up));
            Assert.Throws<ArgumentException>(() => new TargetPlane(Vector3D.Zero, Vector3D.Up, Vector3D.Up));
        }

        private static void AssertVector(Vector3D actual, Vector3D expected)
        {
            Assert.That(actual.X, Is.EqualTo(expected.X).Within(Tolerance), "X");
            Assert.That(actual.Y, Is.EqualTo(expected.Y).Within(Tolerance), "Y");
            Assert.That(actual.Z, Is.EqualTo(expected.Z).Within(Tolerance), "Z");
        }
    }
}
