using NUnit.Framework;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Persistence;
using PrecisionRange.Tests.EditMode.Domain;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class SessionResultTests
    {
        [Test]
        public void From_CopiesSessionTotals()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(new Vector2D(0d, 0d), null, new Vector2D(0.3d, 0d));

            SessionResultRow row = SessionResult.From(snapshot).Session;

            Assert.That(row.SessionId, Is.EqualTo(snapshot.SessionId));
            Assert.That(row.ShooterId, Is.EqualTo(snapshot.Shooter.ShooterId));
            Assert.That(row.ShooterName, Is.EqualTo(snapshot.Shooter.DisplayName));
            Assert.That(row.ScenarioName, Is.EqualTo(snapshot.Scenario.Name));
            Assert.That(row.StartedAtUtc, Is.EqualTo(snapshot.StartedAtUtc));
            Assert.That(row.EndedAtUtc, Is.EqualTo(snapshot.EndedAtUtc));
            Assert.That(row.EndReason, Is.EqualTo(snapshot.EndReason.ToString()));
            Assert.That(row.MaxShots, Is.EqualTo(snapshot.Settings.MaxShots));
            Assert.That(row.ShotCount, Is.EqualTo(3));
            Assert.That(row.HitCount, Is.EqualTo(snapshot.HitCount));
            Assert.That(row.TotalScore, Is.EqualTo(snapshot.TotalScore));
        }

        [Test]
        public void From_CopiesEachShotInOrder()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(new Vector2D(0d, 0d), null, new Vector2D(0.3d, 0d));

            SessionResult result = SessionResult.From(snapshot);

            Assert.That(result.Shots.Count, Is.EqualTo(snapshot.ShotCount));
            for (int i = 0; i < result.Shots.Count; i++)
            {
                ShotResultRow row = result.Shots[i];
                var shot = snapshot.Shots[i];
                Assert.That(row.ShotNumber, Is.EqualTo(i + 1));
                Assert.That(row.ShotId, Is.EqualTo(shot.ShotId));
                Assert.That(row.ElapsedSeconds, Is.EqualTo(shot.ElapsedSeconds));
                Assert.That(row.FiredAtUtc, Is.EqualTo(shot.FiredAtUtc));
                Assert.That(row.IsHit, Is.EqualTo(shot.IsHit));
                Assert.That(row.ZoneNumber, Is.EqualTo(shot.ZoneNumber));
                Assert.That(row.Points, Is.EqualTo(shot.Points));
            }

            Assert.That(result.Shots[1].IsHit, Is.False, "The shot without an impact is a miss.");
            Assert.That(result.Shots[1].Points, Is.EqualTo(0));
        }
    }
}
