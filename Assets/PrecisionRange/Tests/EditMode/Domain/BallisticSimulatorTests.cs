using System;
using NUnit.Framework;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Geometry;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class BallisticSimulatorTests
    {
        private static readonly Vector3D Muzzle = new Vector3D(0d, 1d, 0d);

        [Test]
        public void Fly_WithoutGravityOrDrag_TravelsInStraightLine()
        {
            var simulator = new BallisticSimulator(Settings(gravity: 0d, drag: 0d));

            BallisticFlight flight = simulator.Fly(Muzzle, Vector3D.Forward, DomainTestData.CreateTargetPlane());

            Assert.That(flight.HasImpact, Is.True);
            Assert.That(flight.ImpactPoint.Value.X, Is.EqualTo(0d).Within(1e-9));
            Assert.That(flight.ImpactPoint.Value.Y, Is.EqualTo(1d).Within(1e-9));
            Assert.That(flight.ImpactPoint.Value.Z, Is.EqualTo(10d).Within(1e-9));
            Assert.That(flight.FlightTimeSeconds, Is.EqualTo(10d / 330d).Within(1e-9));
        }

        [Test]
        public void Fly_WithGravity_DropsByHalfGTSquared()
        {
            var simulator = new BallisticSimulator(Settings(gravity: 9.81d, drag: 0d));

            BallisticFlight flight = simulator.Fly(Muzzle, Vector3D.Forward, DomainTestData.CreateTargetPlane());

            double time = 10d / 330d;
            double expectedDrop = 0.5d * 9.81d * time * time;
            Assert.That(1d - flight.ImpactPoint.Value.Y, Is.EqualTo(expectedDrop).Within(2e-4));
        }

        [Test]
        public void Fly_WithDrag_TakesLongerThanWithout()
        {
            BallisticFlight withDrag = new BallisticSimulator(Settings(gravity: 0d, drag: 0.0019d))
                .Fly(Muzzle, Vector3D.Forward, DomainTestData.CreateTargetPlane());
            BallisticFlight withoutDrag = new BallisticSimulator(Settings(gravity: 0d, drag: 0d))
                .Fly(Muzzle, Vector3D.Forward, DomainTestData.CreateTargetPlane());

            Assert.That(withDrag.FlightTimeSeconds, Is.GreaterThan(withoutDrag.FlightTimeSeconds));
        }

        [Test]
        public void Fly_PathRunsFromMuzzleToImpactInTimeOrder()
        {
            BallisticSettings settings = BallisticSettings.CreateDefault();
            var simulator = new BallisticSimulator(settings);

            BallisticFlight flight = simulator.Fly(Muzzle, Vector3D.Forward, DomainTestData.CreateTargetPlane());

            Assert.That(flight.Path.Count, Is.LessThanOrEqualTo(settings.TrajectorySampleCount));
            Assert.That(flight.Path.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(flight.Path[0].Position, Is.EqualTo(Muzzle));
            Assert.That(flight.Path[0].TimeOffsetSeconds, Is.Zero);
            Assert.That(flight.Path[flight.Path.Count - 1].Position, Is.EqualTo(flight.ImpactPoint.Value));
            Assert.That(flight.Path[flight.Path.Count - 1].TimeOffsetSeconds, Is.EqualTo(flight.FlightTimeSeconds).Within(1e-12));
            for (int i = 1; i < flight.Path.Count; i++)
            {
                Assert.That(flight.Path[i].TimeOffsetSeconds, Is.GreaterThan(flight.Path[i - 1].TimeOffsetSeconds));
            }
        }

        [Test]
        public void Fly_AwayFromTarget_HasNoImpactAndStopsAtMaxFlightTime()
        {
            BallisticSettings settings = BallisticSettings.CreateDefault();
            var simulator = new BallisticSimulator(settings);

            BallisticFlight flight = simulator.Fly(Muzzle, new Vector3D(0d, 0d, -1d), DomainTestData.CreateTargetPlane());

            Assert.That(flight.HasImpact, Is.False);
            Assert.That(flight.ImpactPoint, Is.Null);
            Assert.That(flight.FlightTimeSeconds, Is.EqualTo(settings.MaxFlightTime).Within(settings.TimeStep));
            Assert.That(flight.Path.Count, Is.EqualTo(settings.TrajectorySampleCount));
        }

        [Test]
        public void SolveLaunchDirection_ZeroesTheShotOnTheAimPoint()
        {
            var simulator = new BallisticSimulator(BallisticSettings.CreateDefault());
            var muzzle = new Vector3D(0.1d, 0.85d, 0d);
            var aimPoint = new Vector3D(0.2d, 1.1d, 10d);

            Vector3D direction = simulator.SolveLaunchDirection(muzzle, aimPoint);
            BallisticFlight flight = simulator.Fly(muzzle, direction, DomainTestData.CreateTargetPlane());

            Assert.That(flight.HasImpact, Is.True);
            Assert.That(Vector3D.Distance(flight.ImpactPoint.Value, aimPoint), Is.LessThan(1e-5));
        }

        [Test]
        public void SolveLaunchDirection_AimsAboveLineOfSightToCompensateForDrop()
        {
            var simulator = new BallisticSimulator(BallisticSettings.CreateDefault());
            var aimPoint = new Vector3D(0d, 1d, 10d);

            Vector3D direction = simulator.SolveLaunchDirection(Muzzle, aimPoint);
            BallisticFlight flight = simulator.Fly(Muzzle, direction, DomainTestData.CreateTargetPlane());

            Assert.That(direction.Y, Is.GreaterThan(0d));
            double highestPoint = double.MinValue;
            foreach (var point in flight.Path)
            {
                highestPoint = Math.Max(highestPoint, point.Position.Y);
            }

            Assert.That(highestPoint, Is.GreaterThan(1d), "A zeroed bullet rises above the line of sight before falling onto the aim point.");
        }

        [Test]
        public void SolveLaunchDirection_AimPointAtMuzzle_Throws()
        {
            var simulator = new BallisticSimulator(BallisticSettings.CreateDefault());

            Assert.Throws<ArgumentException>(() => simulator.SolveLaunchDirection(Muzzle, Muzzle));
        }

        [Test]
        public void Settings_RejectInvalidValues()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BallisticSettings(0d, 9.81d, 0d, 0.001d, 1d, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BallisticSettings(300d, -1d, 0d, 0.001d, 1d, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BallisticSettings(300d, 9.81d, 0d, 2d, 1d, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BallisticSettings(300d, 9.81d, 0d, 0.001d, 1d, 1));
        }

        private static BallisticSettings Settings(double gravity, double drag) =>
            new BallisticSettings(330d, gravity, drag, 0.0005d, 2d, 24);
    }
}
