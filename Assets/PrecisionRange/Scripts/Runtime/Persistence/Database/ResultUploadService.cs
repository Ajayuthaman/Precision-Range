using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using PrecisionRange.Domain.Session;

namespace PrecisionRange.Persistence
{
    public enum UploadState
    {
        Queued,
        Uploading,
        Saved,
        Failed,
    }

    public sealed class UploadStatus
    {
        public UploadStatus(Guid sessionId, UploadState state, string message, Exception error)
        {
            SessionId = sessionId;
            State = state;
            Message = message;
            Error = error;
        }

        public Guid SessionId { get; }

        public UploadState State { get; }

        /// <summary>Short reason for a failure; null otherwise.</summary>
        public string Message { get; }

        /// <summary>The exception behind a failure, for the log; null otherwise.</summary>
        public Exception Error { get; }
    }

    /// <summary>
    /// Uploads session results one at a time on a background thread, so a slow or missing database never stalls
    /// the game. Status changes are queued and raised on the caller's thread from <see cref="Tick"/>.
    /// </summary>
    public sealed class ResultUploadService : IDisposable
    {
        private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

        private readonly IResultRepository _repository;
        private readonly BlockingCollection<SessionSnapshot> _queue = new BlockingCollection<SessionSnapshot>();
        private readonly ConcurrentQueue<UploadStatus> _updates = new ConcurrentQueue<UploadStatus>();
        private readonly Dictionary<Guid, UploadStatus> _statuses = new Dictionary<Guid, UploadStatus>();
        private readonly Thread _worker;
        private bool _disposed;

        public ResultUploadService(IResultRepository repository)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _worker = new Thread(Run) { IsBackground = true, Name = "Result upload" };
            _worker.Start();
        }

        /// <summary>Raised from <see cref="Tick"/>.</summary>
        public event Action<UploadStatus> StatusChanged;

        /// <summary>Latest known status of a session, or null if it was never submitted.</summary>
        public UploadStatus GetStatus(Guid sessionId) =>
            _statuses.TryGetValue(sessionId, out UploadStatus status) ? status : null;

        /// <summary>Queues a session unless it is already waiting or being uploaded.</summary>
        public void Submit(SessionSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (_disposed)
            {
                return;
            }

            UploadStatus current = GetStatus(snapshot.SessionId);
            if (current != null && (current.State == UploadState.Queued || current.State == UploadState.Uploading))
            {
                return;
            }

            Publish(new UploadStatus(snapshot.SessionId, UploadState.Queued, null, null));
            _queue.Add(snapshot);
        }

        /// <summary>Raises the status changes reported by the background thread since the last call.</summary>
        public void Tick()
        {
            while (_updates.TryDequeue(out UploadStatus update))
            {
                Publish(update);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _queue.CompleteAdding();

            // An upload in progress is bounded by the connection timeout; don't hold up quitting for longer.
            // The queue is only released once the worker has finished with it.
            if (_worker.Join(StopTimeout))
            {
                _queue.Dispose();
            }
        }

        private void Publish(UploadStatus status)
        {
            _statuses[status.SessionId] = status;
            StatusChanged?.Invoke(status);
        }

        private void Run()
        {
            foreach (SessionSnapshot snapshot in _queue.GetConsumingEnumerable())
            {
                Guid id = snapshot.SessionId;
                _updates.Enqueue(new UploadStatus(id, UploadState.Uploading, null, null));
                try
                {
                    _repository.Save(SessionResult.From(snapshot));
                    _updates.Enqueue(new UploadStatus(id, UploadState.Saved, null, null));
                }
                catch (ResultSaveException exception)
                {
                    _updates.Enqueue(new UploadStatus(id, UploadState.Failed, exception.Message, exception));
                }
                catch (Exception exception)
                {
                    _updates.Enqueue(new UploadStatus(id, UploadState.Failed, "unexpected error, see the Console", exception));
                }
            }
        }
    }
}
