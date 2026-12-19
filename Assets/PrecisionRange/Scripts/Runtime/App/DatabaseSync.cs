using System;
using System.Collections.Generic;
using System.IO;
using PrecisionRange.Domain.Session;
using PrecisionRange.Persistence;
using UnityEngine;

namespace PrecisionRange.App
{
    /// <summary>
    /// Sends completed sessions to MySQL in the background and remembers which ones are still waiting, so a
    /// session that could not be uploaded is retried later: when another upload succeeds and on the next start.
    /// The game keeps working without a database; results are always saved locally first.
    /// </summary>
    public sealed class DatabaseSync : IDisposable
    {
        private readonly ResultUploadService _uploads;
        private readonly PendingUploadList _pending;
        private readonly Dictionary<Guid, SessionSnapshot> _waiting = new Dictionary<Guid, SessionSnapshot>();
        private readonly string _unavailableReason;

        // Failed uploads are retried after 30 s, then 60 s, 120 s ... up to 5 minutes between attempts.
        private const float FirstRetryDelaySeconds = 30f;
        private const float MaxRetryDelaySeconds = 300f;
        private float _retryDelay = FirstRetryDelaySeconds;
        private float _nextRetryAt = float.PositiveInfinity;

        private DatabaseSync(ResultUploadService uploads, PendingUploadList pending, string unavailableReason)
        {
            _uploads = uploads;
            _pending = pending;
            _unavailableReason = unavailableReason;
            if (_uploads != null)
            {
                _uploads.StatusChanged += OnStatusChanged;
            }
        }

        /// <summary>Raised on the main thread whenever a session's database status changes.</summary>
        public event Action<Guid> StatusChanged;

        public bool IsAvailable => _uploads != null;

        /// <param name="dataFolder">The player's data folder, holding <c>database.json</c> and the pending list.</param>
        public static DatabaseSync Create(string dataFolder)
        {
            var pending = new PendingUploadList(Path.Combine(dataFolder, "database-pending.txt"));
            string environmentPassword = Environment.GetEnvironmentVariable(DatabaseSettings.PasswordEnvironmentVariable);
            DatabaseSettingsLoadResult settings = DatabaseSettingsFile.Load(Path.Combine(dataFolder, DatabaseSettingsFile.FileName), environmentPassword);

            if (settings.State == DatabaseSettingsState.Invalid)
            {
                Debug.LogWarning("Database settings: " + settings.Message);
            }

            if (settings.State != DatabaseSettingsState.Ready)
            {
                return new DatabaseSync(null, pending, settings.Message);
            }

            try
            {
                var uploads = new ResultUploadService(new MySqlResultRepository(settings.Settings));
                Debug.Log("Database: results will be saved to " + settings.Message + ".");
                return new DatabaseSync(uploads, pending, null);
            }
            catch (ArgumentException exception)
            {
                Debug.LogWarning("Database settings: " + exception.Message);
                return new DatabaseSync(null, pending, exception.Message);
            }
        }

        /// <summary>Uploads a newly completed session.</summary>
        public void Submit(SessionSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            TryRemember(snapshot);
            if (_uploads != null)
            {
                _uploads.Submit(snapshot);
            }
        }

        /// <summary>Queues every saved session that is on the pending list from an earlier run.</summary>
        public void ResumePending(IEnumerable<SessionSnapshot> savedSessions)
        {
            if (savedSessions == null)
            {
                return;
            }

            foreach (SessionSnapshot snapshot in savedSessions)
            {
                if (_pending.Contains(snapshot.SessionId))
                {
                    _waiting[snapshot.SessionId] = snapshot;
                    _uploads?.Submit(snapshot);
                }
            }
        }

        public bool HasPending => _pending.Ids.Count > 0;

        /// <summary>Sessions saved locally but not yet uploaded.</summary>
        public IReadOnlyCollection<Guid> PendingIds => _pending.Ids;

        public void Tick()
        {
            if (_uploads == null)
            {
                return;
            }

            _uploads.Tick();
            if (Time.unscaledTime >= _nextRetryAt)
            {
                _nextRetryAt = float.PositiveInfinity;
                RetryFailed();
            }
        }

        /// <summary>One line for the results screen.</summary>
        public string Describe(Guid sessionId)
        {
            if (_uploads == null)
            {
                return _pending.Contains(sessionId)
                    ? "Database: " + _unavailableReason + ". Will upload once it is set up."
                    : "Database: " + _unavailableReason + ".";
            }

            UploadStatus status = _uploads.GetStatus(sessionId);
            if (status == null)
            {
                return _pending.Contains(sessionId) ? "Database: waiting to upload." : "Database: no upload pending.";
            }

            switch (status.State)
            {
                case UploadState.Saved:
                    return "Database: saved.";
                case UploadState.Failed:
                    return "Database: not saved (" + status.Message + "). Will retry automatically.";
                default:
                    return "Database: saving...";
            }
        }

        public void Dispose()
        {
            if (_uploads != null)
            {
                _uploads.StatusChanged -= OnStatusChanged;
                _uploads.Dispose();
            }
        }

        private void RetryFailed()
        {
            foreach (SessionSnapshot waiting in new List<SessionSnapshot>(_waiting.Values))
            {
                UploadStatus waitingStatus = _uploads.GetStatus(waiting.SessionId);
                if (waitingStatus == null || waitingStatus.State == UploadState.Failed)
                {
                    _uploads.Submit(waiting);
                }
            }
        }

        private void TryRemember(SessionSnapshot snapshot)
        {
            _waiting[snapshot.SessionId] = snapshot;
            try
            {
                _pending.Add(snapshot.SessionId);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // Upload still goes ahead; only a retry after a restart is lost.
                Debug.LogWarning("Could not record pending upload: " + exception.Message);
            }
        }

        private void OnStatusChanged(UploadStatus status)
        {
            if (status.State == UploadState.Saved)
            {
                _waiting.Remove(status.SessionId);
                TryForget(status.SessionId);
                _retryDelay = FirstRetryDelaySeconds;
                if (_waiting.Count == 0)
                {
                    _nextRetryAt = float.PositiveInfinity;
                }

                // The database is reachable again: send anything that failed earlier.
                RetryFailed();
            }
            else if (status.State == UploadState.Failed)
            {
                // Several sessions failing in the same outage schedule one retry and lengthen the delay once.
                if (float.IsPositiveInfinity(_nextRetryAt))
                {
                    _nextRetryAt = Time.unscaledTime + _retryDelay;
                    _retryDelay = Mathf.Min(_retryDelay * 2f, MaxRetryDelaySeconds);
                }
                Debug.LogWarning($"Database upload of session {status.SessionId:D} failed: {status.Message}\n{status.Error}");
            }

            StatusChanged?.Invoke(status.SessionId);
        }

        private void TryForget(Guid sessionId)
        {
            try
            {
                _pending.Remove(sessionId);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not update pending uploads: " + exception.Message);
            }
        }
    }
}
