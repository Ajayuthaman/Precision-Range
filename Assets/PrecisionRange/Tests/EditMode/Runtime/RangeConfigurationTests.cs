using NUnit.Framework;
using PrecisionRange.App;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using UnityEngine;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class RangeConfigurationTests
    {
        private RangeConfiguration _configuration;

        [SetUp]
        public void SetUp() => _configuration = ScriptableObject.CreateInstance<RangeConfiguration>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_configuration);

        [Test]
        public void Defaults_MatchAssessmentLimits()
        {
            SessionSettings settings = _configuration.CreateSessionSettings();

            Assert.That(settings.TimeLimitSeconds, Is.EqualTo(60d));
            Assert.That(settings.MaxShots, Is.EqualTo(10));
        }

        [Test]
        public void Defaults_MatchDomainScoringRules()
        {
            ScoringRules expected = ScoringRules.CreateDefault();

            ScoringRules actual = _configuration.CreateScoringRules();

            Assert.That(actual.ZoneCount, Is.EqualTo(expected.ZoneCount));
            for (int i = 0; i < expected.ZoneCount; i++)
            {
                Assert.That(actual.Zones[i].OuterRadius, Is.EqualTo(expected.Zones[i].OuterRadius).Within(1e-6), $"Zone {i + 1} radius");
                Assert.That(actual.Zones[i].Points, Is.EqualTo(expected.Zones[i].Points), $"Zone {i + 1} points");
            }
        }

        [Test]
        public void Defaults_MatchDomainBallistics()
        {
            BallisticSettings expected = BallisticSettings.CreateDefault();

            BallisticSettings actual = _configuration.CreateBallisticSettings();

            Assert.That(actual.MuzzleVelocity, Is.EqualTo(expected.MuzzleVelocity).Within(1e-4));
            Assert.That(actual.Gravity, Is.EqualTo(expected.Gravity).Within(1e-4));
            Assert.That(actual.DragCoefficient, Is.EqualTo(expected.DragCoefficient).Within(1e-6));
            Assert.That(actual.TrajectorySampleCount, Is.EqualTo(expected.TrajectorySampleCount));
        }

        [Test]
        public void Shooter_IsPlaceholderIdentity()
        {
            ShooterIdentity shooter = _configuration.CreateShooter();

            Assert.That(shooter.ShooterId, Is.EqualTo("SHOOTER-001"));
            Assert.That(shooter.DisplayName, Is.EqualTo("Shooter 01"));
        }

        [Test]
        public void Scenario_UsesMeasuredDistance()
        {
            RangeScenario scenario = _configuration.CreateScenario(9.75d);

            Assert.That(scenario.TargetDistanceMetres, Is.EqualTo(9.75d));
            Assert.That(scenario.ScoringRules.ZoneCount, Is.EqualTo(5));
        }

        [Test]
        public void Enclosure_MatchesTheBuiltRange()
        {
            RangeEnclosure enclosure = _configuration.CreateEnclosure();

            Assert.That(enclosure.BoardHalfWidth, Is.EqualTo(0.6d).Within(1e-6));
            Assert.That(enclosure.BoardHalfHeight, Is.EqualTo(0.6d).Within(1e-6));
            Assert.That(enclosure.BackstopDistance, Is.EqualTo(1.35d).Within(1e-6));
            Assert.That(enclosure.WallHalfSpacing, Is.EqualTo(2.9d).Within(1e-6));
            Assert.That(enclosure.FloorBelowCentre, Is.EqualTo(1.5d).Within(1e-6));
        }
    }
}
