using System;
using System.Collections.Generic;
using PrecisionRange.Domain.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// The always-visible dashboard: session status, remaining time, shots, score, last shot, messages and controls.
    /// It only displays values and reports button presses; it never changes the session itself.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SessionHudView : MonoBehaviour
    {
        // Remaining time below which the countdown turns amber, then red.
        private const double WarningSeconds = 10d;
        private const double CriticalSeconds = 5d;

        [Header("Status")]
        [SerializeField] private TMP_Text _shooterText;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private Image _statusBackground;

        [Header("Values")]
        [SerializeField] private TMP_Text _timeText;
        [SerializeField] private Image _timeBar;
        [SerializeField] private TMP_Text _shotsText;
        [SerializeField] private Image _shotPipTemplate;
        [SerializeField] private RectTransform _shotPipContainer;
        [SerializeField] private TMP_Text _scoreText;
        [SerializeField] private TMP_Text _lastShotText;

        [Header("Messages")]
        [SerializeField] private GameObject _messageToast;
        [SerializeField] private TMP_Text _messageText;

        [Header("Controls")]
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _pauseButton;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _endButton;

        [Header("Review")]
        [SerializeField] private Button _resultsButton;
        [SerializeField] private Button _historyButton;

        private bool _resultsAvailable;
        private bool _historyAvailable;
        private bool _menuShown;

        [Header("Hints")]
        [SerializeField] private GameObject _controlsHint;

        [Header("Panels")]
        [SerializeField] private GameObject _sessionCard;

        [Header("Colours")]
        [SerializeField] private Color _timeNormalColor = UiPalette.Text;
        [SerializeField] private Color _timeWarningColor = UiPalette.Warning;
        [SerializeField] private Color _timeCriticalColor = UiPalette.Danger;
        [SerializeField] private Color _pipFiredColor = UiPalette.Accent;
        [SerializeField] private Color _pipRemainingColor = UiPalette.Slate;
        [SerializeField] private Color _readyStatusColor = UiPalette.SlateLight;
        [SerializeField] private Color _runningStatusColor = UiPalette.Accent;
        [SerializeField] private Color _pausedStatusColor = UiPalette.Warning;
        [SerializeField] private Color _completeStatusColor = UiPalette.Info;

        private readonly List<Image> _shotPips = new List<Image>();
        private CanvasGroup _canvasGroup;

        // Last values written to the texts. Texts are only rewritten when a value changes, which keeps the
        // per-frame refresh free of string allocations.
        private SessionState? _shownState;
        private int _shownTenths = -1;
        private int _shownShots = -1;
        private int _shownMaxShots = -1;
        private int _shownScore = -1;

        public event Action StartRequested;

        public event Action PauseRequested;

        public event Action ResumeRequested;

        public event Action RestartRequested;

        public event Action EndRequested;

        public event Action ResultsRequested;

        public event Action HistoryRequested;

        /// <summary>
        /// True when the centre cards handle starting, pausing and finishing; otherwise the dock keeps every control
        /// and greys out the ones that don't apply.
        /// </summary>
        public bool CentreCardsAvailable { get; set; } = true;

        public void SetShooter(string displayName, string shooterId)
        {
            _shooterText.text = $"{displayName}  ·  {shooterId}";
        }

        /// <summary>Shows a message in the toast above the controls; an empty message hides the toast.</summary>
        public void SetMessage(string message)
        {
            _messageText.text = message;
            _messageToast.SetActive(!string.IsNullOrEmpty(message));
        }

        public void SetLastShot(string description)
        {
            _lastShotText.text = description;
        }

        /// <summary>Hides the whole dashboard (e.g. during a replay) without disabling it, so its state is kept.</summary>
        public void SetVisible(bool visible)
        {
            if (_canvasGroup == null)
            {
                _canvasGroup = GetComponent<CanvasGroup>();
                if (_canvasGroup == null)
                {
                    _canvasGroup = gameObject.AddComponent<CanvasGroup>();
                }
            }

            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.blocksRaycasts = visible;
            _canvasGroup.interactable = visible;
        }

        /// <summary>
        /// While the start menu is up it holds RESULTS and HISTORY itself, so the header copies, the status badge
        /// and the time, shots and score panel are hidden.
        /// </summary>
        public void SetMenuShown(bool shown)
        {
            if (_sessionCard != null && _sessionCard.activeSelf == shown)
            {
                _sessionCard.SetActive(!shown);
            }

            if (_menuShown != shown)
            {
                _menuShown = shown;
                ApplyReviewButtons();

                // The menu's own title already says READY, so the header badge only shows during and after a session.
                if (_statusBackground != null)
                {
                    _statusBackground.gameObject.SetActive(!shown);
                }
            }
        }

        /// <summary>RESULTS and HISTORY are shown only between sessions and only when there is something to open.</summary>
        public void SetReviewAvailability(bool resultsAvailable, bool historyAvailable)
        {
            _resultsAvailable = resultsAvailable;
            _historyAvailable = historyAvailable;
            ApplyReviewButtons();
        }

        private void ApplyReviewButtons()
        {
            if (!CentreCardsAvailable)
            {
                _resultsButton.interactable = _resultsAvailable;
                _historyButton.interactable = _historyAvailable;
                return;
            }

            bool betweenSessions = _shownState == SessionState.Idle || _shownState == SessionState.Completed;
            _resultsButton.interactable = true;
            _historyButton.interactable = true;
            SetShown(_resultsButton, betweenSessions && !_menuShown && _resultsAvailable);
            SetShown(_historyButton, betweenSessions && !_menuShown && _historyAvailable);
        }

        public void Render(SessionState state, double remainingSeconds, double timeLimitSeconds, int shotCount, int maxShots, int score)
        {
            if (_shownState != state)
            {
                _shownState = state;
                ApplyState(state);
            }

            // Round up so the display never reads 0.0 while time is still left; the epsilon stops float noise
            // turning an exact 60 into 60.1.
            int tenths = (int)Math.Ceiling((remainingSeconds * 10d) - 1e-6);
            if (tenths != _shownTenths)
            {
                _shownTenths = tenths;
                _timeText.SetText("{0:1}", tenths / 10f);
                _timeBar.fillAmount = timeLimitSeconds > 0d ? (float)(remainingSeconds / timeLimitSeconds) : 0f;

                Color timeColor = remainingSeconds <= CriticalSeconds ? _timeCriticalColor
                    : remainingSeconds <= WarningSeconds ? _timeWarningColor
                    : _timeNormalColor;

                // Only warn while the clock is actually counting; a fresh session shows the neutral colour.
                bool counting = state == SessionState.Running || state == SessionState.Paused;
                _timeText.color = counting ? timeColor : _timeNormalColor;
                _timeBar.color = counting && remainingSeconds <= WarningSeconds ? timeColor : _pipFiredColor;
            }

            if (shotCount != _shownShots || maxShots != _shownMaxShots)
            {
                _shownShots = shotCount;
                _shownMaxShots = maxShots;
                _shotsText.SetText("{0} / {1}", shotCount, maxShots);
                UpdatePips(shotCount, maxShots);
            }

            if (score != _shownScore)
            {
                _shownScore = score;
                _scoreText.SetText("{0}", score);
            }
        }

        private void Awake()
        {
            _shotPipTemplate.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            _startButton.onClick.AddListener(OnStartClicked);
            _pauseButton.onClick.AddListener(OnPauseClicked);
            _resumeButton.onClick.AddListener(OnResumeClicked);
            _restartButton.onClick.AddListener(OnRestartClicked);
            _endButton.onClick.AddListener(OnEndClicked);
            _resultsButton.onClick.AddListener(OnResultsClicked);
            _historyButton.onClick.AddListener(OnHistoryClicked);
        }

        private void OnDisable()
        {
            _startButton.onClick.RemoveListener(OnStartClicked);
            _pauseButton.onClick.RemoveListener(OnPauseClicked);
            _resumeButton.onClick.RemoveListener(OnResumeClicked);
            _restartButton.onClick.RemoveListener(OnRestartClicked);
            _endButton.onClick.RemoveListener(OnEndClicked);
            _resultsButton.onClick.RemoveListener(OnResultsClicked);
            _historyButton.onClick.RemoveListener(OnHistoryClicked);
        }

        /// <summary>One pip per allowed shot, created on first use so any configured shot limit is drawn correctly.</summary>
        private void UpdatePips(int shotCount, int maxShots)
        {
            while (_shotPips.Count < maxShots)
            {
                Image pip = Instantiate(_shotPipTemplate, _shotPipContainer);
                pip.name = $"Shot Pip {_shotPips.Count + 1}";
                pip.gameObject.SetActive(true);
                _shotPips.Add(pip);
            }

            for (int i = 0; i < _shotPips.Count; i++)
            {
                _shotPips[i].gameObject.SetActive(i < maxShots);
                _shotPips[i].color = i < shotCount ? _pipFiredColor : _pipRemainingColor;
            }
        }

        /// <summary>
        /// Only the controls that apply are shown. The control dock is for a running session; starting, pausing
        /// and finishing are handled by the centre cards, and review buttons appear only between sessions.
        /// </summary>
        private void ApplyState(SessionState state)
        {
            _statusText.text = SessionText.StatusLabel(state);
            _statusBackground.color = StatusColor(state);

            bool running = state == SessionState.Running;
            bool betweenSessions = state == SessionState.Idle || state == SessionState.Completed;
            if (!CentreCardsAvailable)
            {
                ApplyFullDock(state, betweenSessions);
                return;
            }

            _pauseButton.interactable = true;
            _restartButton.interactable = true;
            _endButton.interactable = true;
            SetShown(_startButton, false);
            SetShown(_resumeButton, false);
            SetShown(_pauseButton, running);
            SetShown(_restartButton, running);
            SetShown(_endButton, running);
            _startButton.transform.parent.gameObject.SetActive(running);

            ApplyReviewButtons();
            if (_controlsHint != null)
            {
                _controlsHint.SetActive(running);
            }

            // Force the time colours to be re-evaluated for the new state.
            _shownTenths = -1;
        }

        private void ApplyFullDock(SessionState state, bool betweenSessions)
        {
            _startButton.transform.parent.gameObject.SetActive(true);
            SetShown(_startButton, true);
            SetShown(_pauseButton, true);
            SetShown(_resumeButton, true);
            SetShown(_restartButton, true);
            SetShown(_endButton, true);
            SetShown(_resultsButton, true);
            SetShown(_historyButton, true);
            ApplyReviewButtons();
            _startButton.interactable = betweenSessions;
            _pauseButton.interactable = state == SessionState.Running;
            _resumeButton.interactable = state == SessionState.Paused;
            _restartButton.interactable = state != SessionState.Idle;
            _endButton.interactable = state == SessionState.Running || state == SessionState.Paused;
            _shownTenths = -1;
        }

        private static void SetShown(Button button, bool shown)
        {
            if (button.gameObject.activeSelf != shown)
            {
                button.gameObject.SetActive(shown);
            }
        }

        private Color StatusColor(SessionState state)
        {
            switch (state)
            {
                case SessionState.Running:
                    return _runningStatusColor;
                case SessionState.Paused:
                    return _pausedStatusColor;
                case SessionState.Completed:
                    return _completeStatusColor;
                default:
                    return _readyStatusColor;
            }
        }

        private void OnStartClicked() => StartRequested?.Invoke();

        private void OnPauseClicked() => PauseRequested?.Invoke();

        private void OnResumeClicked() => ResumeRequested?.Invoke();

        private void OnRestartClicked() => RestartRequested?.Invoke();

        private void OnEndClicked() => EndRequested?.Invoke();

        private void OnResultsClicked() => ResultsRequested?.Invoke();

        private void OnHistoryClicked() => HistoryRequested?.Invoke();
    }
}
