using NUnit.Framework;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class ShotResolverTests
    {
        private static readonly Vector3D Muzzle = new Vector3D(0.05d, 0.9d, 0d);

        private TargetPlane _target;
        private ShotResolver _resolver;

        [SetUp]
        public void SetUp()
        {
            _target = DomainTestData.CreateTargetPlane();
            _resolver = new ShotResolver(
                new BallisticSimulator(BallisticSettings.CreateDefault()),
                _target,
                DomainTestData.Rules);
        }

        private ShotResolver CreateEnclosedResolver() => new ShotResolver(
            new BallisticSimulator(BallisticSettings.CreateDefault()),
            _target,
            DomainTestData.Rules,
            new RangeEnclosure(0.6d, 0.6d, 1.35d, 2.9d, 1d));

        [Test]
        public void AimAtCentre_ScoresTen()
        {
            ShotOutcome outcome = _resolver.Resolve(Muzzle, _target.ToWorld(Vector2D.Zero));

            Assert.That(outcome.ImpactLocal.HasValue, Is.True);
            Assert.That(outcome.ImpactLocal.Value.Magnitude, Is.LessThan(1e-4));
            Assert.That(outcome.Score.ZoneNumber, Is.EqualTo(1));
            Assert.That(outcome.Score.Points, Is.EqualTo(10));
        }

        [TestCase(0.15, 0.0, 8)]
        [TestCase(0.0, -0.25, 6)]
        [TestCase(-0.25, 0.25, 4)]
        [TestCase(0.0, 0.45, 2)]
        public void AimInsideRing_ScoresThatRing(double x, double y, int expectedPoints)
        {
            ShotOutcome outcome = _resolver.Resolve(Muzzle, _target.ToWorld(new Vector2D(x, y)));

            Assert.That(outcome.Score.Points, Is.EqualTo(expectedPoints));
            Assert.That(outcome.ImpactLocal.Value.X, Is.EqualTo(x).Within(1e-4));
            Assert.That(outcome.ImpactLocal.Value.Y, Is.EqualTo(y).Within(1e-4));
        }

        [Test]
        public void AimOffTheTargetFace_IsAMissWithRecordedImpact()
        {
            ShotOutcome outcome = _resolver.Resolve(Muzzle, _target.ToWorld(new Vector2D(1.5d, 0d)));

            Assert.That(outcome.ImpactPoint.HasValue, Is.True, "The bullet still reaches the target plane.");
            Assert.That(outcome.Score.IsInScoringArea, Is.False);
            Assert.That(outcome.Score.Points, Is.Zero);
        }

        [Test]
        public void WithEnclosure_ShotOnTheBoard_StopsAtTheTarget()
        {
            ShotResolver resolver = CreateEnclosedResolver();

            ShotOutcome outcome = resolver.Resolve(Muzzle, _target.ToWorld(new Vector2D(0.1d, 0.1d)));

            Assert.That(_target.SignedDistance(outcome.StopPoint), Is.EqualTo(0d).Within(1e-6));
            Assert.That(outcome.Score.Points, Is.GreaterThan(0));
        }

        [Test]
        public void WithEnclosure_ShotBesideTheBoard_FliesOnToTheBackstop()
        {
            ShotResolver resolver = CreateEnclosedResolver();
            ShotOutcome atPlane = _resolver.Resolve(Muzzle, _target.ToWorld(new Vector2D(1d, 0d)));

            ShotOutcome outcome = resolver.Resolve(Muzzle, _target.ToWorld(new Vector2D(1d, 0d)));

            Assert.That(_target.SignedDistance(outcome.StopPoint), Is.EqualTo(-1.35d).Within(1e-6), "Stops on the backstop.");
            Assert.That(outcome.ImpactLocal.Value.X, Is.EqualTo(1d).Within(1e-4), "Still scored where it crossed the target face.");
            Assert.That(outcome.Score.Points, Is.Zero);
            Assert.That(outcome.FlightTimeSeconds, Is.GreaterThan(atPlane.FlightTimeSeconds));
        }

        [Test]
        public void WithEnclosure_ShotTowardsTheWall_StopsAtTheWall()
        {
            ShotResolver resolver = CreateEnclosedResolver();

            ShotOutcome outcome = resolver.Resolve(Muzzle, _target.ToWorld(new Vector2D(2.8d, 0d)));

            Assert.That(_target.ToLocal(outcome.StopPoint).X, Is.EqualTo(2.9d).Within(1e-6));
            Assert.That(_target.SignedDistance(outcome.StopPoint), Is.LessThan(0d));
        }

        [Test]
        public void WithEnclosure_LowShot_StopsAtTheFloor()
        {
            ShotResolver resolver = CreateEnclosedResolver();

            ShotOutcome outcome = resolver.Resolve(Muzzle, _target.ToWorld(new Vector2D(0d, -0.95d)));

            Assert.That(_target.ToLocal(outcome.StopPoint).Y, Is.EqualTo(-1d).Within(1e-6));
        }

        [Test]
        public void Outcome_KeepsAimPointAndTrajectory()
        {
            Vector3D aim = _target.ToWorld(new Vector2D(0.1d, 0.1d));

            ShotOutcome outcome = _resolver.Resolve(Muzzle, aim);

            Assert.That(outcome.AimPoint, Is.EqualTo(aim));
            Assert.That(outcome.Trajectory.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(outcome.Trajectory[0].Position, Is.EqualTo(Muzzle));
            Assert.That(outcome.FlightTimeSeconds, Is.GreaterThan(0d));
        }
    }
}
