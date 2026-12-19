using System;
using NUnit.Framework;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using PrecisionRange.Persistence;
using PrecisionRange.Tests.EditMode.Domain;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class SessionFileMapperTests
    {
        [Test]
        public void RoundTrip_PreservesSessionDetails()
        {
            SessionSnapshot original = DomainTestData.CreateSnapshot(new Vector2D(0.05d, -0.02d), null, new Vector2D(0.7d, 0d));

            SessionSnapshot loaded = SessionFileMapper.FromDto(SessionFileMapper.ToDto(original));

            Assert.That(loaded.SessionId, Is.EqualTo(original.SessionId));
            Assert.That(loaded.Shooter.ShooterId, Is.EqualTo(original.Shooter.ShooterId));
            Assert.That(loaded.Shooter.DisplayName, Is.EqualTo(original.Shooter.DisplayName));
            Assert.That(loaded.Scenario.Name, Is.EqualTo(original.Scenario.Name));
            Assert.That(loaded.Scenario.TargetDistanceMetres, Is.EqualTo(original.Scenario.TargetDistanceMetres));
            Assert.That(loaded.Scenario.ScoringRules.ZoneCount, Is.EqualTo(original.Scenario.ScoringRules.ZoneCount));
            Assert.That(loaded.Scenario.Ballistics.MuzzleVelocity, Is.EqualTo(original.Scenario.Ballistics.MuzzleVelocity));
            Assert.That(loaded.Settings.MaxShots, Is.EqualTo(original.Settings.MaxShots));
            Assert.That(loaded.StartedAtUtc, Is.EqualTo(original.StartedAtUtc));
            Assert.That(loaded.StartedAtUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(loaded.EndedAtUtc, Is.EqualTo(original.EndedAtUtc));
            Assert.That(loaded.ActiveDurationSeconds, Is.EqualTo(original.ActiveDurationSeconds));
            Assert.That(loaded.EndReason, Is.EqualTo(original.EndReason));
            Assert.That(loaded.TotalScore, Is.EqualTo(original.TotalScore));
            Assert.That(loaded.ShotCount, Is.EqualTo(original.ShotCount));
        }

        [Test]
        public void RoundTrip_PreservesEveryShotField()
        {
            SessionSnapshot original = DomainTestData.CreateSnapshot(new Vector2D(0.05d, -0.02d), null);

            SessionSnapshot loaded = SessionFileMapper.FromDto(SessionFileMapper.ToDto(original));

            for (int i = 0; i < original.ShotCount; i++)
            {
                ShotRecord expected = original.Shots[i];
                ShotRecord actual = loaded.Shots[i];
                Assert.That(actual.ShotId, Is.EqualTo(expected.ShotId));
                Assert.That(actual.ShotNumber, Is.EqualTo(expected.ShotNumber));
                Assert.That(actual.ElapsedSeconds, Is.EqualTo(expected.ElapsedSeconds));
                Assert.That(actual.FiredAtUtc, Is.EqualTo(expected.FiredAtUtc));
                Assert.That(actual.MousePosition.Pixels, Is.EqualTo(expected.MousePosition.Pixels));
                Assert.That(actual.MousePosition.Viewport, Is.EqualTo(expected.MousePosition.Viewport));
                Assert.That(actual.Outcome.AimPoint, Is.EqualTo(expected.Outcome.AimPoint));
                Assert.That(actual.HasImpact, Is.EqualTo(expected.HasImpact));
                Assert.That(actual.ImpactLocal, Is.EqualTo(expected.ImpactLocal));
                Assert.That(actual.Outcome.ImpactPoint, Is.EqualTo(expected.Outcome.ImpactPoint));
                Assert.That(actual.ZoneNumber, Is.EqualTo(expected.ZoneNumber));
                Assert.That(actual.Points, Is.EqualTo(expected.Points));
                Assert.That(actual.WasScoped, Is.EqualTo(expected.WasScoped));
                Assert.That(actual.Trajectory.Count, Is.EqualTo(expected.Trajectory.Count));
                for (int p = 0; p < expected.Trajectory.Count; p++)
                {
                    Assert.That(actual.Trajectory[p].TimeOffsetSeconds, Is.EqualTo(expected.Trajectory[p].TimeOffsetSeconds));
                    Assert.That(actual.Trajectory[p].Position, Is.EqualTo(expected.Trajectory[p].Position));
                }
            }
        }

        [Test]
        public void RoundTrip_PreservesScopedFlag()
        {
            SessionSnapshot source = DomainTestData.CreateSnapshot(new Vector2D(0d, 0d));
            ShotRecord original = source.Shots[0];
            var scopedShot = new ShotRecord(original.ShotId, original.SessionId, 1, original.ElapsedSeconds, original.FiredAtUtc, original.MousePosition, original.Outcome, wasScoped: true);
            var snapshot = new SessionSnapshot(
                source.SessionId,
                source.Shooter,
                source.Scenario,
                source.Settings,
                source.StartedAtUtc,
                source.EndedAtUtc,
                source.ActiveDurationSeconds,
                source.EndReason,
                new[] { scopedShot });

            SessionSnapshot loaded = SessionFileMapper.FromDto(SessionFileMapper.ToDto(snapshot));

            Assert.That(loaded.Shots[0].WasScoped, Is.True);
        }

        [Test]
        public void TamperedTotal_IsRejected()
        {
            SessionFileDto dto = SessionFileMapper.ToDto(DomainTestData.CreateSnapshot(new Vector2D(0d, 0d)));
            dto.TotalScore = 100;

            Assert.Throws<FormatException>(() => SessionFileMapper.FromDto(dto));
        }

        [Test]
        public void TamperedShotPoints_AreRejected()
        {
            SessionFileDto dto = SessionFileMapper.ToDto(DomainTestData.CreateSnapshot(new Vector2D(0.25d, 0d)));
            dto.Shots[0].Points = 10;
            dto.TotalScore = 10;

            Assert.Throws<FormatException>(() => SessionFileMapper.FromDto(dto));
        }

        [TestCase("999")]
        [TestCase("-1")]
        [TestCase(" +1")]
        [TestCase("1")]
        [TestCase("Finished")]
        public void UnknownEndReason_IsRejected(string endReason)
        {
            SessionFileDto dto = SessionFileMapper.ToDto(DomainTestData.CreateSnapshot(new Vector2D(0d, 0d)));
            dto.EndReason = endReason;

            Assert.Throws<FormatException>(() => SessionFileMapper.FromDto(dto));
        }

        [Test]
        public void UnknownVersion_IsRejected()
        {
            SessionFileDto dto = SessionFileMapper.ToDto(DomainTestData.CreateSnapshot());
            dto.FormatVersion = 99;

            Assert.Throws<FormatException>(() => SessionFileMapper.FromDto(dto));
        }

        [Test]
        public void MissingValues_AreRejectedAsFormatErrors()
        {
            SessionFileDto dto = SessionFileMapper.ToDto(DomainTestData.CreateSnapshot(new Vector2D(0d, 0d)));
            dto.ShooterId = null;

            Assert.Throws<FormatException>(() => SessionFileMapper.FromDto(dto));
            Assert.Throws<FormatException>(() => SessionFileMapper.FromDto(null));
        }
    }
}
