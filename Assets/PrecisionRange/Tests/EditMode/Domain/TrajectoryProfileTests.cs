using System;
using System.Collections.Generic;
using NUnit.Framework;
using PrecisionRange.Domain.Analysis;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class TrajectoryProfileTests
    {
        [Test]
        public void StraightPath_HasZeroHeightEverywhere()
        {
            var path = new[]
            {
                new TrajectoryPoint(0d, new Vector3D(0d, 1d, 0d)),
                new TrajectoryPoint(0.01d, new Vector3D(0d, 1d, 5d)),
                new TrajectoryPoint(0.02d, new Vector3D(0d, 1d, 10d)),
            };

            IReadOnlyList<ProfilePoint> profile = TrajectoryProfile.Compute(path);

            foreach (ProfilePoint point in profile)
            {
                Assert.That(point.HeightMetres, Is.EqualTo(0d).Within(1e-12));
            }

            Assert.That(profile[1].DistanceMetres, Is.EqualTo(5d).Within(1e-12));
            Assert.That(profile[2].DistanceMetres, Is.EqualTo(10d).Within(1e-12));
        }

        [Test]
        public void ArcAboveTheLine_IsPositiveInTheMiddle()
        {
            var path = new[]
            {
                new TrajectoryPoint(0d, new Vector3D(0d, 1d, 0d)),
                new TrajectoryPoint(0.01d, new Vector3D(0d, 1.02d, 5d)),
                new TrajectoryPoint(0.02d, new Vector3D(0d, 1d, 10d)),
            };

            IReadOnlyList<ProfilePoint> profile = TrajectoryProfile.Compute(path);
            ProfilePoint peak = TrajectoryProfile.PeakRise(profile);

            Assert.That(profile[0].HeightMetres, Is.EqualTo(0d).Within(1e-12));
            Assert.That(profile[2].HeightMetres, Is.EqualTo(0d).Within(1e-12));
            Assert.That(peak.HeightMetres, Is.EqualTo(0.02d).Within(1e-4));
            Assert.That(peak.DistanceMetres, Is.EqualTo(5d).Within(1e-3));
        }

        [Test]
        public void ZeroedShot_RisesAboveLineOfFire()
        {
            var simulator = new BallisticSimulator(BallisticSettings.CreateDefault());
            var muzzle = new Vector3D(0.1d, 1.4d, 0d);
            var aim = new Vector3D(0d, 1.5d, 10d);
            var target = new TargetPlane(new Vector3D(0d, 1.5d, 10d), new Vector3D(0d, 0d, -1d), Vector3D.Up);

            BallisticFlight flight = simulator.Fly(muzzle, simulator.SolveLaunchDirection(muzzle, aim), target);
            ProfilePoint peak = TrajectoryProfile.PeakRise(TrajectoryProfile.Compute(flight.Path));

            Assert.That(peak.HeightMetres, Is.GreaterThan(0d));
            Assert.That(peak.HeightMetres, Is.LessThan(0.05d), "Rise over 10 m at 330 m/s is only a few millimetres.");
            Assert.That(peak.DistanceMetres, Is.InRange(3d, 7d), "The highest point is near the middle of the flight.");
        }

        [Test]
        public void ProfileToEndPoint_LeavesOutTheFlightPastIt()
        {
            var path = new[]
            {
                new TrajectoryPoint(0d, new Vector3D(0d, 1d, 0d)),
                new TrajectoryPoint(0.01d, new Vector3D(0d, 1.02d, 5d)),
                new TrajectoryPoint(0.03d, new Vector3D(0d, 0.99d, 10.9d)),
            };

            IReadOnlyList<ProfilePoint> profile = TrajectoryProfile.Compute(path, new Vector3D(0d, 1d, 10d));

            Assert.That(profile.Count, Is.EqualTo(3));
            Assert.That(profile[1].HeightMetres, Is.EqualTo(0.02d).Within(1e-4));
            Assert.That(profile[2].DistanceMetres, Is.EqualTo(10d).Within(1e-12));
            Assert.That(profile[2].HeightMetres, Is.EqualTo(0d).Within(1e-12));
        }

        [Test]
        public void ProfileToEndPoint_KeepsAPathThatStopsShortOfIt()
        {
            var path = new[]
            {
                new TrajectoryPoint(0d, new Vector3D(0d, 1d, 0d)),
                new TrajectoryPoint(0.01d, new Vector3D(0.5d, 1d, 4d)),
                new TrajectoryPoint(0.02d, new Vector3D(1d, 1d, 8d)),
            };

            IReadOnlyList<ProfilePoint> profile = TrajectoryProfile.Compute(path, new Vector3D(1.25d, 1d, 10d));

            Assert.That(profile.Count, Is.EqualTo(3));
            Assert.That(profile[2].DistanceMetres, Is.EqualTo(Math.Sqrt(65d)).Within(1e-9));
        }

        [Test]
        public void InvalidPaths_AreRejected()
        {
            Assert.Throws<ArgumentNullException>(() => TrajectoryProfile.Compute(null));
            Assert.Throws<ArgumentException>(() => TrajectoryProfile.Compute(new[] { new TrajectoryPoint(0d, Vector3D.Zero) }));
            Assert.Throws<ArgumentException>(() => TrajectoryProfile.Compute(new[] { new TrajectoryPoint(0d, Vector3D.Zero), new TrajectoryPoint(1d, Vector3D.Zero) }));
        }
    }
}
