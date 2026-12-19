using System;
using System.Collections.Generic;
using NUnit.Framework;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class SessionSnapshotTests
    {
        private static readonly Guid SessionId = new Guid("22222222-2222-2222-2222-222222222222");

        [Test]
        public void Totals_AreDerivedFromShots()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(
                new Vector2D(0d, 0d),
                new Vector2D(0.25d, 0d),
                null,
                new Vector2D(0.9d, 0d));

            Assert.That(snapshot.ShotCount, Is.EqualTo(4));
            Assert.That(snapshot.HitCount, Is.EqualTo(2));
            Assert.That(snapshot.MissCount, Is.EqualTo(2));
            Assert.That(snapshot.TotalScore, Is.EqualTo(16));
        }

        [Test]
        public void Shots_CannotBeModified()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(new Vector2D(0d, 0d));
            var asList = (IList<ShotRecord>)snapshot.Shots;

            Assert.Throws<NotSupportedException>(() => asList.Clear());
            Assert.Throws<NotSupportedException>(() => asList[0] = null);
        }

        [Test]
        public void Trajectory_CannotBeModified()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(new Vector2D(0d, 0d));
            var trajectory = (IList<TrajectoryPoint>)snapshot.Shots[0].Trajectory;

            Assert.Throws<NotSupportedException>(() => trajectory[0] = default(TrajectoryPoint));
        }

        [Test]
        public void Snapshot_DoesNotShareTheSourceList()
        {
            var shots = new List<ShotRecord> { Shot(1, DomainTestData.OutcomeAt(0d, 0d)) };
            SessionSnapshot snapshot = Create(shots);

            shots.Add(Shot(2, DomainTestData.OutcomeAt(0d, 0d)));

            Assert.That(snapshot.ShotCount, Is.EqualTo(1));
        }

        [Test]
        public void Rejects_ShotsOutOfOrder()
        {
            var shots = new[] { Shot(2, DomainTestData.OutcomeAt(0d, 0d)) };

            Assert.Throws<ArgumentException>(() => Create(shots));
        }

        [Test]
        public void Rejects_ShotsFromAnotherSession()
        {
            var shot = new ShotRecord(Guid.NewGuid(), Guid.NewGuid(), 1, 1d, DomainTestData.StartTimeUtc, DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));

            Assert.Throws<ArgumentException>(() => Create(new[] { shot }));
        }

        [Test]
        public void Rejects_PointsThatDisagreeWithScoringRules()
        {
            var local = new Vector2D(0d, 0d);
            var world = new Vector3D(0d, 1d, 10d);
            var tampered = new ShotOutcome(world, new[] { new TrajectoryPoint(0d, world) }, 0.03d, world, local, new ZoneScore(1, 7));

            Assert.Throws<ArgumentException>(() => Create(new[] { Shot(1, tampered) }));
        }

        [Test]
        public void Rejects_MoreShotsThanAllowed()
        {
            var shots = new List<ShotRecord>();
            for (int i = 1; i <= SessionSettings.DefaultMaxShots + 1; i++)
            {
                shots.Add(Shot(i, DomainTestData.OutcomeAt(0d, 0d)));
            }

            Assert.Throws<ArgumentException>(() => Create(shots));
        }

        [Test]
        public void Rejects_MissingEndReason()
        {
            Assert.Throws<ArgumentException>(() => new SessionSnapshot(
                SessionId,
                ShooterIdentity.CreatePlaceholder(),
                DomainTestData.Scenario,
                SessionSettings.CreateDefault(),
                DomainTestData.StartTimeUtc,
                DomainTestData.StartTimeUtc,
                0d,
                SessionEndReason.None,
                Array.Empty<ShotRecord>()));
        }

        [Test]
        public void Rejects_ShotLimitReasonWithoutAllShots()
        {
            Assert.Throws<ArgumentException>(() => new SessionSnapshot(
                SessionId,
                ShooterIdentity.CreatePlaceholder(),
                DomainTestData.Scenario,
                SessionSettings.CreateDefault(),
                DomainTestData.StartTimeUtc,
                DomainTestData.StartTimeUtc.AddSeconds(5d),
                5d,
                SessionEndReason.ShotLimitReached,
                new[] { Shot(1, DomainTestData.OutcomeAt(0d, 0d)) }));
        }

        private static ShotRecord Shot(int number, ShotOutcome outcome) =>
            new ShotRecord(Guid.NewGuid(), SessionId, number, number, DomainTestData.StartTimeUtc.AddSeconds(number), DomainTestData.AnyMouse, outcome);

        private static SessionSnapshot Create(IEnumerable<ShotRecord> shots) => new SessionSnapshot(
            SessionId,
            ShooterIdentity.CreatePlaceholder(),
            DomainTestData.Scenario,
            SessionSettings.CreateDefault(),
            DomainTestData.StartTimeUtc,
            DomainTestData.StartTimeUtc.AddSeconds(20d),
            20d,
            SessionEndReason.EndedByShooter,
            shots);
    }
}
