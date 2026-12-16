using System;
using NUnit.Framework;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Scoring;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class ScoringRulesTests
    {
        private ScoringRules _rules;

        [SetUp]
        public void SetUp() => _rules = ScoringRules.CreateDefault();

        [Test]
        public void Default_HasFiveRingsWorth10To2()
        {
            Assert.That(_rules.ZoneCount, Is.EqualTo(5));
            Assert.That(_rules.TargetRadius, Is.EqualTo(0.5d));
            Assert.That(_rules.MaximumPointsPerShot, Is.EqualTo(10));
            int[] expectedPoints = { 10, 8, 6, 4, 2 };
            for (int i = 0; i < expectedPoints.Length; i++)
            {
                Assert.That(_rules.Zones[i].Points, Is.EqualTo(expectedPoints[i]));
            }
        }

        [TestCase(0.00, 1, 10)]
        [TestCase(0.05, 1, 10)]
        [TestCase(0.10, 1, 10)]
        [TestCase(0.1001, 2, 8)]
        [TestCase(0.20, 2, 8)]
        [TestCase(0.25, 3, 6)]
        [TestCase(0.30, 3, 6)]
        [TestCase(0.35, 4, 4)]
        [TestCase(0.40, 4, 4)]
        [TestCase(0.45, 5, 2)]
        [TestCase(0.50, 5, 2)]
        public void ScoreRadialDistance_ReturnsZoneAndPoints(double distance, int expectedZone, int expectedPoints)
        {
            ZoneScore score = _rules.ScoreRadialDistance(distance);

            Assert.That(score.ZoneNumber, Is.EqualTo(expectedZone));
            Assert.That(score.Points, Is.EqualTo(expectedPoints));
            Assert.That(score.IsInScoringArea, Is.True);
        }

        [TestCase(0.5001)]
        [TestCase(1.0)]
        [TestCase(100.0)]
        public void ScoreRadialDistance_OutsideTarget_ScoresZero(double distance)
        {
            ZoneScore score = _rules.ScoreRadialDistance(distance);

            Assert.That(score.ZoneNumber, Is.Zero);
            Assert.That(score.Points, Is.Zero);
            Assert.That(score.IsInScoringArea, Is.False);
        }

        [TestCase(-0.1)]
        [TestCase(double.NaN)]
        public void ScoreRadialDistance_InvalidDistance_ScoresZero(double distance)
        {
            Assert.That(_rules.ScoreRadialDistance(distance).IsInScoringArea, Is.False);
        }

        [Test]
        public void Score_UsesDistanceFromCentreInAnyDirection()
        {
            // (0.12, 0.16) is 0.2 m from the centre: exactly on the zone 2 boundary.
            Assert.That(_rules.Score(new Vector2D(0.12, -0.16)).Points, Is.EqualTo(8));
            Assert.That(_rules.Score(new Vector2D(-0.3, 0.0)).Points, Is.EqualTo(6));
        }

        [Test]
        public void CustomRules_AreApplied()
        {
            var rules = new ScoringRules(new[] { new ScoringZone(1d, 5), new ScoringZone(2d, 1) });

            Assert.That(rules.ScoreRadialDistance(1.5d).Points, Is.EqualTo(1));
            Assert.That(rules.TargetRadius, Is.EqualTo(2d));
        }

        [Test]
        public void Constructor_RejectsEmptyZones()
        {
            Assert.Throws<ArgumentException>(() => new ScoringRules(Array.Empty<ScoringZone>()));
        }

        [Test]
        public void Constructor_RejectsNonIncreasingRadii()
        {
            Assert.Throws<ArgumentException>(() => new ScoringRules(new[] { new ScoringZone(0.2, 10), new ScoringZone(0.2, 8) }));
            Assert.Throws<ArgumentException>(() => new ScoringRules(new[] { new ScoringZone(0.3, 10), new ScoringZone(0.2, 8) }));
        }

        [Test]
        public void Constructor_RejectsNonPositiveRadiusAndNegativePoints()
        {
            Assert.Throws<ArgumentException>(() => new ScoringRules(new[] { new ScoringZone(0d, 10) }));
            Assert.Throws<ArgumentException>(() => new ScoringRules(new[] { new ScoringZone(0.1, -1) }));
        }

        [Test]
        public void Constructor_RejectsNull()
        {
            Assert.Throws<ArgumentNullException>(() => new ScoringRules(null));
        }
    }
}
