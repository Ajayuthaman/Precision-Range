using System;
using System.IO;
using PrecisionRange.Domain.Session;
using PrecisionRange.Persistence;
using PrecisionRange.Presentation;
using PrecisionRange.Reporting;
using UnityEngine;

namespace PrecisionRange.App
{
    /// <summary>
    /// Everything that happens after a session: saving it locally, uploading its results, showing them, and
    /// browsing earlier sessions. The local save comes first and never depends on the database.
    /// </summary>
    public sealed class ReviewController : IDisposable
    {
        // Leaves time for the last tracer and impact marker before the results cover the range.
        private const float ResultsDelaySeconds = 1.5f;

        private readonly SessionRecorder _recorder;
        private readonly SessionHistoryStore _store;
        private readonly SessionHudView _hud;
        private readonly ResultsView _results;
        private readonly HistoryView _history;
        private readonly ReplayController _replay;
        private readonly DatabaseSync _database;

        private SessionSnapshot _lastSnapshot;
        private SessionSnapshot _shownSnapshot;
        private string _lastStorageNote;
        private string _shownStorageNote;
        private float _resultsCountdown = -1f;
        private bool _hasHistory;

        public ReviewController(
            SessionRecorder recorder,
            SessionHistoryStore store,
            SessionHudView hud,
            ResultsView results,
            HistoryView history,
            ReplayController replay,
            DatabaseSync database)
        {
            _recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _hud = hud;
            _results = results;
            _history = history;
            _replay = replay ?? throw new ArgumentNullException(nameof(replay));
            _database = database ?? throw new ArgumentNullException(nameof(database));

            _recorder.SessionCompleted += OnSessionCompleted;
            _recorder.StateChanged += OnStateChanged;
            _hud.ResultsRequested += ShowLastResults;
            _hud.HistoryRequested += ShowHistory;
            _results.ReplayRequested += StartReplay;
            _results.ExportRequested += ExportReport;
            _results.HistoryRequested += ShowHistory;
            _replay.Exited += OnReplayExited;
            _results.CloseRequested += CloseAll;
            _history.SessionSelected += ShowSavedSession;
            _history.OpenFolderRequested += OpenHistoryFolder;
            _history.CloseRequested += CloseAll;
            _database.StatusChanged += OnDatabaseStatusChanged;

            _hasHistory = _store.HasSessions();
            UpdateReviewButtons();
        }

        /// <summary>True while a review panel covers the range; shooting is disabled meanwhile.</summary>
        public bool IsOpen => _results.IsOpen || _history.IsOpen;

        /// <summary>True between the end of a session and its results opening.</summary>
        public bool IsCompletionPending => _resultsCountdown >= 0f && _lastSnapshot != null && _recorder.State == SessionState.Completed;

        /// <summary>0 when the session has just ended, 1 when its results open.</summary>
        public float CompletionProgress => IsCompletionPending ? Mathf.Clamp01(1f - (_resultsCountdown / ResultsDelaySeconds)) : 1f;

        public SessionSnapshot LastSnapshot => _lastSnapshot;

        /// <summary>True when at least one session is saved, so HISTORY has something to list.</summary>
        public bool HasHistory => _hasHistory || _lastSnapshot != null;

        /// <summary>Where the last session has been saved so far: the local file and the database.</summary>
        public string CompletionStatus =>
            _lastSnapshot == null ? string.Empty : _lastStorageNote + "   \u00B7   " + _database.Describe(_lastSnapshot.SessionId);

        /// <summary>Opens the results straight away instead of waiting for the short pause after a session.</summary>
        public void SkipCompletion()
        {
            if (IsCompletionPending)
            {
                ShowLastResults();
            }
        }

        public void Tick(float deltaTime)
        {
            _database.Tick();
            if (_resultsCountdown < 0f)
            {
                return;
            }

            _resultsCountdown -= deltaTime;
            if (_resultsCountdown < 0f && _lastSnapshot != null && _recorder.State == SessionState.Completed)
            {
                ShowLastResults();
            }
        }

        public void Dispose()
        {
            _recorder.SessionCompleted -= OnSessionCompleted;
            _recorder.StateChanged -= OnStateChanged;
            _hud.ResultsRequested -= ShowLastResults;
            _hud.HistoryRequested -= ShowHistory;
            _results.ReplayRequested -= StartReplay;
            _results.ExportRequested -= ExportReport;
            _results.HistoryRequested -= ShowHistory;
            _replay.Exited -= OnReplayExited;
            _results.CloseRequested -= CloseAll;
            _history.SessionSelected -= ShowSavedSession;
            _history.OpenFolderRequested -= OpenHistoryFolder;
            _history.CloseRequested -= CloseAll;
            _database.StatusChanged -= OnDatabaseStatusChanged;
        }

        private void OnSessionCompleted(SessionSnapshot snapshot)
        {
            _lastSnapshot = snapshot;
            string saveMessage;
            try
            {
                string path = _store.Save(snapshot);
                _lastStorageNote = "Saved locally (" + Path.GetFileName(path) + ")";
                saveMessage = "Saved to history.";
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // The snapshot stays in memory, so the results can still be reviewed in this run.
                Debug.LogException(exception);
                _lastStorageNote = "Not saved locally: " + exception.Message;
                saveMessage = "Could not save to history (" + exception.Message + ").";
            }

            _database.Submit(snapshot);
            Debug.Log(SessionText.Completion(snapshot) + " " + saveMessage);

            // The completion card shows the outcome, so the toast is cleared rather than repeating it.
            _hud.SetMessage(string.Empty);
            _resultsCountdown = ResultsDelaySeconds;
            UpdateReviewButtons();
        }

        private void OnStateChanged(SessionState previous, SessionState current)
        {
            if (current == SessionState.Running)
            {
                _resultsCountdown = -1f;
                CloseAll();
            }

            UpdateReviewButtons();
        }

        public void ShowLastResults()
        {
            _resultsCountdown = -1f;
            if (_lastSnapshot == null)
            {
                return;
            }

            _history.Hide();
            ShowResults(_lastSnapshot, _lastStorageNote);
        }

        private void ShowSavedSession(SessionSnapshot snapshot)
        {
            _history.Hide();
            string note = "Saved locally (" + SessionHistoryStore.FileNameFor(snapshot) + ")";
            ShowResults(snapshot, note);
        }

        private void ShowResults(SessionSnapshot snapshot, string storageNote)
        {
            _shownStorageNote = storageNote;
            _shownSnapshot = snapshot;
            _results.Show(snapshot, StorageLine(snapshot, storageNote));
        }

        private string StorageLine(SessionSnapshot snapshot, string localNote) =>
            localNote + "   \u00B7   " + _database.Describe(snapshot.SessionId);

        private void OnDatabaseStatusChanged(Guid sessionId)
        {
            if (_results.IsOpen && _shownSnapshot != null && _shownSnapshot.SessionId == sessionId)
            {
                _results.SetStorageNote(StorageLine(_shownSnapshot, _shownStorageNote));
            }
        }

        private void StartReplay(SessionSnapshot snapshot)
        {
            CloseAll();
            _replay.Begin(snapshot);
        }

        /// <summary>Writes the CSV and HTML reports next to the session files and opens the HTML in the browser.</summary>
        private void ExportReport(SessionSnapshot snapshot)
        {
            var exporter = new ReportExporter(Path.Combine(Application.persistentDataPath, "Reports"));
            try
            {
                ExportedReport exported = exporter.Export(snapshot, DateTime.UtcNow);
                _results.SetStorageNote($"Report exported to {exporter.DirectoryPath} ({Path.GetFileName(exported.HtmlPath)} and .csv). Opened in your browser for printing.");
                Application.OpenURL(new Uri(exported.HtmlPath).AbsoluteUri);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("Report export failed: " + exception);
                _results.SetStorageNote("Report could not be saved: " + exception.Message);
            }
        }

        /// <summary>Leaving a replay returns to the results of the session that was replayed.</summary>
        private void OnReplayExited(SessionSnapshot snapshot) => ShowResults(snapshot, _shownStorageNote);

        public void ShowHistory()
        {
            _resultsCountdown = -1f;
            HistoryLoadResult loaded = _store.LoadAll();
            _results.Hide();
            _history.Show(loaded.Sessions, loaded.UnreadableFiles.Count, _store.DirectoryPath);
        }

        private void OpenHistoryFolder()
        {
            Directory.CreateDirectory(_store.DirectoryPath);
            Application.OpenURL(new Uri(_store.DirectoryPath).AbsoluteUri);
        }

        /// <summary>Closes the review panels and cancels a pending automatic results screen.</summary>
        public void CloseReview()
        {
            _resultsCountdown = -1f;
            CloseAll();
        }

        private void CloseAll()
        {
            _results.Hide();
            _history.Hide();
        }

        private void UpdateReviewButtons()
        {
            bool betweenSessions = _recorder.State == SessionState.Idle || _recorder.State == SessionState.Completed;
            _hud.SetReviewAvailability(betweenSessions && _lastSnapshot != null, betweenSessions && (_hasHistory || _lastSnapshot != null));
        }
    }
}
