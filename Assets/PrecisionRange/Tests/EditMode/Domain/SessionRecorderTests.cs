using System;
using System.Collections.Generic;
using NUnit.Framework;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class SessionRecorderTests
    {
        [Test]
        public void NewRecorder_IsIdleAndRejectsShots()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();

            RecordShotResult result = recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));

            Assert.That(recorder.State, Is.EqualTo(SessionState.Idle));
            Assert.That(recorder.SessionId, Is.EqualTo(Guid.Empty));
            Assert.That(result.IsRecorded, Is.False);
            Assert.That(result.Rejection, Is.EqualTo(ShotRejectionReason.SessionNotStarted));
            Assert.That(recorder.ShotCount, Is.Zero);
        }

        [Test]
        public void Start_AssignsSessionIdAndRuns()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();

            Assert.That(recorder.Start(), Is.True);
            Assert.That(recorder.State, Is.EqualTo(SessionState.Running));
            Assert.That(recorder.SessionId, Is.Not.EqualTo(Guid.Empty));
            Assert.That(recorder.CanRecordShot, Is.True);
        }

        [Test]
        public void Start_WhileRunning_IsRejected()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();
            Guid id = recorder.SessionId;

            Assert.That(recorder.Start(), Is.False);
            Assert.That(recorder.SessionId, Is.EqualTo(id));
        }

        [Test]
        public void RecordedShot_CapturesOrderElapsedTimeAndPoints()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();
            recorder.Tick(3.5d);
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));
            recorder.Tick(2d);

            RecordShotResult second = recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0.25d, 0d));

            Assert.That(second.IsRecorded, Is.True);
            Assert.That(second.Shot.ShotNumber, Is.EqualTo(2));
            Assert.That(second.Shot.SessionId, Is.EqualTo(recorder.SessionId));
            Assert.That(second.Shot.ElapsedSeconds, Is.EqualTo(5.5d).Within(1e-12));
            Assert.That(second.Shot.Points, Is.EqualTo(6));
            Assert.That(recorder.TotalScore, Is.EqualTo(16));
            Assert.That(recorder.ShotCount, Is.EqualTo(2));
        }

        [Test]
        public void ScopedState_IsRecordedWithTheShot()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();

            ShotRecord hip = recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d)).Shot;
            ShotRecord scoped = recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d), wasScoped: true).Shot;

            Assert.That(hip.WasScoped, Is.False);
            Assert.That(scoped.WasScoped, Is.True);
        }

        [Test]
        public void ShotRecorded_IsRaisedForEachAcceptedShot()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            var raised = new List<ShotRecord>();
            recorder.ShotRecorded += raised.Add;
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));
            recorder.Start();

            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));

            Assert.That(raised.Count, Is.EqualTo(1));
        }

        [Test]
        public void Pause_StopsClockAndRejectsShots()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();
            recorder.Tick(10d);

            recorder.Pause();
            recorder.Tick(30d);
            RecordShotResult result = recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));

            Assert.That(recorder.State, Is.EqualTo(SessionState.Paused));
            Assert.That(recorder.ElapsedSeconds, Is.EqualTo(10d).Within(1e-12));
            Assert.That(result.Rejection, Is.EqualTo(ShotRejectionReason.SessionPaused));
        }

        [Test]
        public void Resume_KeepsShotsScoreAndElapsedTime()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();
            recorder.Tick(4d);
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0.15d, 0d));
            recorder.Pause();

            Assert.That(recorder.Resume(), Is.True);
            recorder.Tick(1d);

            Assert.That(recorder.State, Is.EqualTo(SessionState.Running));
            Assert.That(recorder.ShotCount, Is.EqualTo(1));
            Assert.That(recorder.TotalScore, Is.EqualTo(8));
            Assert.That(recorder.ElapsedSeconds, Is.EqualTo(5d).Within(1e-12));
        }

        [Test]
        public void TimeLimit_CompletesSessionWithTimeExpired()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            SessionSnapshot published = null;
            recorder.SessionCompleted += snapshot => published = snapshot;
            recorder.Start();

            recorder.Tick(59.99d);
            Assert.That(recorder.State, Is.EqualTo(SessionState.Running));
            recorder.Tick(0.5d);

            Assert.That(recorder.State, Is.EqualTo(SessionState.Completed));
            Assert.That(recorder.EndReason, Is.EqualTo(SessionEndReason.TimeExpired));
            Assert.That(recorder.RemainingSeconds, Is.Zero);
            Assert.That(published, Is.Not.Null);
            Assert.That(published.ActiveDurationSeconds, Is.EqualTo(60d));
        }

        [Test]
        public void TenthShot_CompletesSessionAndEleventhIsRejected()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();

            for (int i = 0; i < 10; i++)
            {
                Assert.That(recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d)).IsRecorded, Is.True);
            }

            RecordShotResult eleventh = recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));

            Assert.That(recorder.State, Is.EqualTo(SessionState.Completed));
            Assert.That(recorder.EndReason, Is.EqualTo(SessionEndReason.ShotLimitReached));
            Assert.That(eleventh.Rejection, Is.EqualTo(ShotRejectionReason.SessionCompleted));
            Assert.That(recorder.LastCompletedSnapshot.ShotCount, Is.EqualTo(10));
            Assert.That(recorder.LastCompletedSnapshot.TotalScore, Is.EqualTo(100));
        }

        [Test]
        public void End_PublishesSnapshotOnceWithAllShots()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            int completedEvents = 0;
            recorder.SessionCompleted += completed => completedEvents++;
            recorder.Start();
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeWithoutImpact());

            Assert.That(recorder.End(), Is.True);
            Assert.That(recorder.End(), Is.False);

            SessionSnapshot snapshot = recorder.LastCompletedSnapshot;
            Assert.That(completedEvents, Is.EqualTo(1));
            Assert.That(snapshot.EndReason, Is.EqualTo(SessionEndReason.EndedByShooter));
            Assert.That(snapshot.SessionId, Is.EqualTo(recorder.SessionId));
            Assert.That(snapshot.ShotCount, Is.EqualTo(2));
            Assert.That(snapshot.HitCount, Is.EqualTo(1));
            Assert.That(snapshot.TotalScore, Is.EqualTo(10));
        }

        [Test]
        public void End_WhilePaused_Completes()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();
            recorder.Pause();

            Assert.That(recorder.End(), Is.True);
            Assert.That(recorder.State, Is.EqualTo(SessionState.Completed));
        }

        [Test]
        public void End_WhenIdle_IsRejected()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();

            Assert.That(recorder.End(), Is.False);
            Assert.That(recorder.LastCompletedSnapshot, Is.Null);
        }

        [Test]
        public void SnapshotIsUnaffectedByLaterSessions()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));
            recorder.End();
            SessionSnapshot first = recorder.LastCompletedSnapshot;

            recorder.Start();
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0.45d, 0d));
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0.45d, 0d));

            Assert.That(first.ShotCount, Is.EqualTo(1));
            Assert.That(first.TotalScore, Is.EqualTo(10));
        }

        [Test]
        public void Restart_DiscardsProgressAndStartsNewSession()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();
            Guid firstId = recorder.SessionId;
            recorder.Tick(12d);
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));

            Assert.That(recorder.Restart(), Is.True);

            Assert.That(recorder.State, Is.EqualTo(SessionState.Running));
            Assert.That(recorder.SessionId, Is.Not.EqualTo(firstId));
            Assert.That(recorder.ShotCount, Is.Zero);
            Assert.That(recorder.TotalScore, Is.Zero);
            Assert.That(recorder.ElapsedSeconds, Is.Zero);
            Assert.That(recorder.LastCompletedSnapshot, Is.Null, "A discarded session must not be published.");
        }

        [Test]
        public void Restart_AfterCompletion_KeepsLastSnapshot()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();
            recorder.End();
            SessionSnapshot completed = recorder.LastCompletedSnapshot;

            recorder.Restart();

            Assert.That(recorder.State, Is.EqualTo(SessionState.Running));
            Assert.That(recorder.LastCompletedSnapshot, Is.SameAs(completed));
        }

        [Test]
        public void Start_AfterCompletion_BeginsFreshSession()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();
            recorder.Tick(5d);
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));
            recorder.End();
            Guid firstId = recorder.SessionId;

            Assert.That(recorder.Start(), Is.True);

            Assert.That(recorder.SessionId, Is.Not.EqualTo(firstId));
            Assert.That(recorder.ShotCount, Is.Zero);
            Assert.That(recorder.ElapsedSeconds, Is.Zero);
            Assert.That(recorder.EndReason, Is.EqualTo(SessionEndReason.None));
        }

        [TestCase(SessionState.Idle, false)]
        [TestCase(SessionState.Running, true)]
        [TestCase(SessionState.Paused, true)]
        [TestCase(SessionState.Completed, false)]
        public void IsUnfinished_OnlyWhileRunningOrPaused(SessionState state, bool expected)
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            if (state != SessionState.Idle)
            {
                recorder.Start();
            }

            if (state == SessionState.Paused)
            {
                recorder.Pause();
            }

            if (state == SessionState.Completed)
            {
                recorder.End();
            }

            Assert.That(recorder.IsUnfinished, Is.EqualTo(expected));
        }

        [Test]
        public void CustomSettings_AreRespected()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder(new SessionSettings(5d, 2));
            recorder.Start();
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));
            recorder.TryRecordShot(DomainTestData.AnyMouse, DomainTestData.OutcomeAt(0d, 0d));

            Assert.That(recorder.EndReason, Is.EqualTo(SessionEndReason.ShotLimitReached));
        }

        [Test]
        public void TryRecordShot_NullOutcome_Throws()
        {
            SessionRecorder recorder = DomainTestData.CreateRecorder();
            recorder.Start();

            Assert.Throws<ArgumentNullException>(() => recorder.TryRecordShot(DomainTestData.AnyMouse, null));
        }
    }
}
