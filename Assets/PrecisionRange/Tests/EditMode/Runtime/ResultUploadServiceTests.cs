using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using NUnit.Framework;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Persistence;
using PrecisionRange.Tests.EditMode.Domain;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class ResultUploadServiceTests
    {
        private sealed class FakeRepository : IResultRepository
        {
            private readonly object _lock = new object();
            private readonly List<SessionResult> _saved = new List<SessionResult>();

            public Exception Failure { get; set; }

            public ManualResetEventSlim Gate { get; } = new ManualResetEventSlim(true);

            public int SavedCount
            {
                get
                {
                    lock (_lock)
                    {
                        return _saved.Count;
                    }
                }
            }

            public void Save(SessionResult result)
            {
                Gate.Wait(TimeSpan.FromSeconds(5));
                if (Failure != null)
                {
                    throw Failure;
                }

                lock (_lock)
                {
                    _saved.Add(result);
                }
            }
        }

        private static SessionSnapshot NewSnapshot() => DomainTestData.CreateSnapshot(new Vector2D(0d, 0d));

        private static void TickUntil(ResultUploadService service, Func<bool> condition)
        {
            var timer = Stopwatch.StartNew();
            while (!condition() && timer.Elapsed < TimeSpan.FromSeconds(5))
            {
                service.Tick();
                Thread.Sleep(5);
            }

            service.Tick();
        }

        [Test]
        public void SuccessfulUpload_ReportsQueuedUploadingSaved()
        {
            var repository = new FakeRepository();
            using (var service = new ResultUploadService(repository))
            {
                var states = new List<UploadState>();
                service.StatusChanged += status => states.Add(status.State);
                SessionSnapshot snapshot = NewSnapshot();

                service.Submit(snapshot);
                TickUntil(service, () => states.Contains(UploadState.Saved));

                Assert.That(states, Is.EqualTo(new[] { UploadState.Queued, UploadState.Uploading, UploadState.Saved }));
                Assert.That(service.GetStatus(snapshot.SessionId).State, Is.EqualTo(UploadState.Saved));
                Assert.That(repository.SavedCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void FailedUpload_ReportsTheReason()
        {
            var repository = new FakeRepository { Failure = new ResultSaveException("MySQL server not reachable", null) };
            using (var service = new ResultUploadService(repository))
            {
                SessionSnapshot snapshot = NewSnapshot();

                service.Submit(snapshot);
                TickUntil(service, () => service.GetStatus(snapshot.SessionId).State == UploadState.Failed);

                UploadStatus status = service.GetStatus(snapshot.SessionId);
                Assert.That(status.State, Is.EqualTo(UploadState.Failed));
                Assert.That(status.Message, Is.EqualTo("MySQL server not reachable"));
                Assert.That(status.Error, Is.InstanceOf<ResultSaveException>());
            }
        }

        [Test]
        public void UnexpectedError_IsReportedAsFailure()
        {
            var repository = new FakeRepository { Failure = new InvalidOperationException("boom") };
            using (var service = new ResultUploadService(repository))
            {
                SessionSnapshot snapshot = NewSnapshot();

                service.Submit(snapshot);
                TickUntil(service, () => service.GetStatus(snapshot.SessionId).State == UploadState.Failed);

                Assert.That(service.GetStatus(snapshot.SessionId).Message, Is.EqualTo("unexpected error, see the Console"));
            }
        }

        [Test]
        public void FailedSession_CanBeSubmittedAgain()
        {
            var repository = new FakeRepository { Failure = new ResultSaveException("down", null) };
            using (var service = new ResultUploadService(repository))
            {
                SessionSnapshot snapshot = NewSnapshot();
                service.Submit(snapshot);
                TickUntil(service, () => service.GetStatus(snapshot.SessionId).State == UploadState.Failed);

                repository.Failure = null;
                service.Submit(snapshot);
                TickUntil(service, () => service.GetStatus(snapshot.SessionId).State == UploadState.Saved);

                Assert.That(service.GetStatus(snapshot.SessionId).State, Is.EqualTo(UploadState.Saved));
                Assert.That(repository.SavedCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void SubmittingTwiceWhileWaiting_UploadsOnce()
        {
            var repository = new FakeRepository();
            repository.Gate.Reset();
            using (var service = new ResultUploadService(repository))
            {
                SessionSnapshot snapshot = NewSnapshot();

                service.Submit(snapshot);
                service.Submit(snapshot);
                repository.Gate.Set();
                TickUntil(service, () => service.GetStatus(snapshot.SessionId).State == UploadState.Saved);
                Thread.Sleep(50);
                service.Tick();

                Assert.That(repository.SavedCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void StatusChanges_AreOnlyRaisedFromTick()
        {
            var repository = new FakeRepository();
            using (var service = new ResultUploadService(repository))
            {
                int raised = 0;
                service.StatusChanged += _ => raised++;

                service.Submit(NewSnapshot());
                Thread.Sleep(100);

                Assert.That(raised, Is.EqualTo(1), "Only the Queued status, raised by Submit on the calling thread.");
                service.Tick();
                Assert.That(raised, Is.EqualTo(3));
            }
        }
    }
}
