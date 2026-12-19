using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Replay;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class ReplayTimelineTests
    {
        // DomainTestData fires shots 2 s apart: at 2, 4, 6 and 8 s; the session lasted 30 s.
        private SessionSnapshot _snapshot;
        private ReplayTimeline _timeline;
        private List<ShotRecord> _fired;

        [SetUp]
        public void SetUp()
        {
            _snapshot = DomainTestData.CreateSnapshot(new Vector2D(0d, 0d), new Vector2D(0.15d, 0d), null, new Vector2D(0.3d, 0.1d));
            _timeline = new ReplayTimeline(_snapshot);
            _fired = new List<ShotRecord>();
        }

        [Test]
        public void NewTimeline_IsPausedAtStart()
        {
            _timeline.Advance(5d, _fired);

            Assert.That(_timeline.IsPlaying, Is.False);
            Assert.That(_timeline.PositionSeconds, Is.EqualTo(0d));
            Assert.That(_fired, Is.Empty);
            Assert.That(_timeline.DurationSeconds, Is.EqualTo(30d));
        }

        [Test]
        public void Playing_ReleasesShotsAtTheirRecordedTimes()
        {
            _timeline.Play();

            _timeline.Advance(1.9d, _fired);
            Assert.That(_fired, Is.Empty);

            _timeline.Advance(0.2d, _fired);
            Assert.That(_fired.Select(shot => shot.ShotNumber), Is.EqualTo(new[] { 1 }));

            _timeline.Advance(3.9d, _fired);
            Assert.That(_fired.Select(shot => shot.ShotNumber), Is.EqualTo(new[] { 2, 3 }));
        }

        [Test]
        public void EveryShot_IsReleasedExactlyOnceInOrder()
        {
            var all = new List<int>();
            _timeline.Play();
            while (_timeline.IsPlaying)
            {
                _timeline.Advance(1d / 60d, _fired);
                all.AddRange(_fired.Select(shot => shot.ShotNumber));
            }

            Assert.That(all, Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(_timeline.IsFinished, Is.True);
        }

        [TestCase(0.5d, 4d)]
        [TestCase(2d, 1d)]
        [TestCase(4d, 0.5d)]
        public void Speed_ScalesTheTimeToEachShot(double speed, double realSecondsToFirstShot)
        {
            _timeline.Speed = speed;
            _timeline.Play();

            _timeline.Advance(realSecondsToFirstShot - 0.01d, _fired);
            Assert.That(_fired, Is.Empty);
            _timeline.Advance(0.02d, _fired);
            Assert.That(_fired.Count, Is.EqualTo(1));
        }

        [Test]
        public void Pause_StopsTheClock()
        {
            _timeline.Play();
            _timeline.Advance(1d, _fired);
            _timeline.Pause();

            _timeline.Advance(10d, _fired);

            Assert.That(_timeline.PositionSeconds, Is.EqualTo(1d));
            Assert.That(_fired, Is.Empty);
        }

        [Test]
        public void Restart_ReplaysFromTheFirstShot()
        {
            _timeline.Play();
            _timeline.Advance(5d, _fired);

            _timeline.Restart();
            _timeline.Advance(2.5d, _fired);

            Assert.That(_fired.Select(shot => shot.ShotNumber), Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void PlayingAfterTheEnd_StartsAgain()
        {
            _timeline.Play();
            _timeline.Advance(100d, _fired);
            Assert.That(_timeline.IsFinished, Is.True);

            _timeline.Play();

            Assert.That(_timeline.PositionSeconds, Is.EqualTo(0d));
            Assert.That(_timeline.FiredCount, Is.EqualTo(0));
        }

        [Test]
        public void Seek_ReportsShotsBeforeThePosition()
        {
            _timeline.Seek(5d, _fired);

            Assert.That(_fired.Select(shot => shot.ShotNumber), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(_timeline.NextShot.ShotNumber, Is.EqualTo(3));
        }

        [Test]
        public void SeekToShot_MakesThatShotTheNextOne()
        {
            _timeline.SeekToShot(3, _fired);

            Assert.That(_fired.Select(shot => shot.ShotNumber), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(_timeline.NextShot.ShotNumber, Is.EqualTo(3));
            Assert.That(_timeline.PositionSeconds, Is.LessThan(6d));
            Assert.That(_timeline.PositionSeconds, Is.GreaterThan(4d));
        }

        [Test]
        public void SeekToShot_HandlesShotsAtTheSameInstant()
        {
            // Shots 2 and 3 share a timestamp.
            ShotRecord[] shots = _snapshot.Shots
                .Select(shot => new ShotRecord(shot.ShotId, shot.SessionId, shot.ShotNumber, shot.ShotNumber == 3 ? 4d : shot.ElapsedSeconds, shot.FiredAtUtc, shot.MousePosition, shot.Outcome))
                .ToArray();
            var snapshot = new SessionSnapshot(
                _snapshot.SessionId,
                _snapshot.Shooter,
                _snapshot.Scenario,
                _snapshot.Settings,
                _snapshot.StartedAtUtc,
                _snapshot.EndedAtUtc,
                _snapshot.ActiveDurationSeconds,
                _snapshot.EndReason,
                shots);
            var timeline = new ReplayTimeline(snapshot);

            timeline.SeekToShot(3, _fired);
            Assert.That(_fired.Select(shot => shot.ShotNumber), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(timeline.NextShot.ShotNumber, Is.EqualTo(3));

            timeline.Play();
            timeline.Advance(0.01d, _fired);
            Assert.That(_fired.Select(shot => shot.ShotNumber), Is.EqualTo(new[] { 3 }));
        }

        [Test]
        public void SeekToShot_RejectsUnknownShots()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _timeline.SeekToShot(0, _fired));
            Assert.Throws<ArgumentOutOfRangeException>(() => _timeline.SeekToShot(5, _fired));
        }

        [Test]
        public void InvalidSpeed_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _timeline.Speed = 0d);
            Assert.Throws<ArgumentOutOfRangeException>(() => _timeline.Speed = 100d);
        }

        [Test]
        public void ReplayingTwice_LeavesTheSessionUnchanged()
        {
            int scoreBefore = _snapshot.TotalScore;
            Vector2D? firstImpactBefore = _snapshot.Shots[0].ImpactLocal;

            for (int run = 0; run < 2; run++)
            {
                _timeline.Restart();
                _timeline.Play();
                while (_timeline.IsPlaying)
                {
                    _timeline.Advance(0.25d, _fired);
                }
            }

            Assert.That(_snapshot.TotalScore, Is.EqualTo(scoreBefore));
            Assert.That(_snapshot.ShotCount, Is.EqualTo(4));
            Assert.That(_snapshot.Shots[0].ImpactLocal, Is.EqualTo(firstImpactBefore));
        }

        [Test]
        public void Duration_CoversTheLastShotsFlight()
        {
            var shortSession = new SessionSnapshot(
                _snapshot.SessionId,
                _snapshot.Shooter,
                _snapshot.Scenario,
                _snapshot.Settings,
                _snapshot.StartedAtUtc,
                _snapshot.StartedAtUtc.AddSeconds(8d),
                8d,
                SessionEndReason.EndedByShooter,
                _snapshot.Shots);

            var timeline = new ReplayTimeline(shortSession);

            Assert.That(timeline.DurationSeconds, Is.GreaterThan(8d), "The last shot is fired at 8 s and still needs its flight time.");
        }
    }
}
