using System;
using System.IO;
using PrecisionRange.Domain.Session;
using PrecisionRange.Persistence;
using PrecisionRange.Presentation;
using UnityEngine;

namespace PrecisionRange.App
{
    /// <summary>
    /// Everything that happens after a session: saving it locally, showing its results, and browsing earlier
    /// sessions. Saving comes first and never depends on any later step, so a completed session is on disk
    /// before anything else (such as a database upload) is attempted.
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

        private SessionSnapshot _lastSnapshot;
        private string _lastStorageNote;
        private string _shownStorageNote;
        private float _resultsCountdown = -1f;

        public ReviewController(
            SessionRecorder recorder,
            SessionHistoryStore store,
            SessionHudView hud,
            ResultsView results,
            HistoryView history,
            ReplayController replay)
        {
            _recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _hud = hud;
            _results = results;
            _history = history;
            _replay = replay ?? throw new ArgumentNullException(nameof(replay));

            _recorder.SessionCompleted += OnSessionCompleted;
            _recorder.StateChanged += OnStateChanged;
            _hud.ResultsRequested += ShowLastResults;
            _hud.HistoryRequested += ShowHistory;
            _results.ReplayRequested += StartReplay;
            _results.HistoryRequested += ShowHistory;
            _replay.Exited += OnReplayExited;
            _results.CloseRequested += CloseAll;
            _history.SessionSelected += ShowSavedSession;
            _history.OpenFolderRequested += OpenHistoryFolder;
            _history.CloseRequested += CloseAll;

            UpdateReviewButtons();
        }

        /// <summary>True while a review panel covers the range; shooting is disabled meanwhile.</summary>
        public bool IsOpen => _results.IsOpen || _history.IsOpen;

        public void Tick(float deltaTime)
        {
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
            _results.HistoryRequested -= ShowHistory;
            _replay.Exited -= OnReplayExited;
            _results.CloseRequested -= CloseAll;
            _history.SessionSelected -= ShowSavedSession;
            _history.OpenFolderRequested -= OpenHistoryFolder;
            _history.CloseRequested -= CloseAll;
        }

        private void OnSessionCompleted(SessionSnapshot snapshot)
        {
            _lastSnapshot = snapshot;
            string saveMessage;
            try
            {
                string path = _store.Save(snapshot);
                _lastStorageNote = "Saved locally: " + path;
                saveMessage = "Saved to history.";
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // The snapshot stays in memory, so the results can still be reviewed in this run.
                Debug.LogException(exception);
                _lastStorageNote = "Not saved locally: " + exception.Message;
                saveMessage = "Could not save to history (" + exception.Message + ").";
            }

            _hud.SetMessage(SessionText.Completion(snapshot) + " " + saveMessage);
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

        private void ShowLastResults()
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
            string note = "Saved locally: " + Path.Combine(_store.DirectoryPath, SessionHistoryStore.FileNameFor(snapshot));
            ShowResults(snapshot, note);
        }

        private void ShowResults(SessionSnapshot snapshot, string storageNote)
        {
            _shownStorageNote = storageNote;
            _results.Show(snapshot, storageNote);
        }

        private void StartReplay(SessionSnapshot snapshot)
        {
            CloseAll();
            _replay.Begin(snapshot);
        }

        /// <summary>Leaving a replay returns to the results of the session that was replayed.</summary>
        private void OnReplayExited(SessionSnapshot snapshot) => ShowResults(snapshot, _shownStorageNote);

        private void ShowHistory()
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

        private void CloseAll()
        {
            _results.Hide();
            _history.Hide();
        }

        private void UpdateReviewButtons()
        {
            bool betweenSessions = _recorder.State == SessionState.Idle || _recorder.State == SessionState.Completed;
            _hud.SetReviewAvailability(betweenSessions && _lastSnapshot != null, betweenSessions);
        }
    }
}
