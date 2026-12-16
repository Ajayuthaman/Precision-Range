using System;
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
        [Header("Status")]
        [SerializeField] private TMP_Text _shooterText;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private Image _statusBackground;

        [Header("Values")]
        [SerializeField] private TMP_Text _timeText;
        [SerializeField] private TMP_Text _shotsText;
        [SerializeField] private TMP_Text _scoreText;
        [SerializeField] private TMP_Text _lastShotText;
        [SerializeField] private TMP_Text _messageText;

        [Header("Controls")]
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _pauseButton;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _endButton;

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

        public void SetShooter(string displayName, string shooterId)
        {
            _shooterText.text = $"{displayName}  ·  {shooterId}";
        }

        public void SetMessage(string message)
        {
            _messageText.text = message;
        }

        public void SetLastShot(string description)
        {
            _lastShotText.text = description;
        }

        public void Render(SessionState state, double remainingSeconds, int shotCount, int maxShots, int score)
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
            }

            if (shotCount != _shownShots || maxShots != _shownMaxShots)
            {
                _shownShots = shotCount;
                _shownMaxShots = maxShots;
                _shotsText.SetText("{0} / {1}", shotCount, maxShots);
            }

            if (score != _shownScore)
            {
                _shownScore = score;
                _scoreText.SetText("{0}", score);
            }
        }

        private void OnEnable()
        {
            _startButton.onClick.AddListener(OnStartClicked);
            _pauseButton.onClick.AddListener(OnPauseClicked);
            _resumeButton.onClick.AddListener(OnResumeClicked);
            _restartButton.onClick.AddListener(OnRestartClicked);
            _endButton.onClick.AddListener(OnEndClicked);
        }

        private void OnDisable()
        {
            _startButton.onClick.RemoveListener(OnStartClicked);
            _pauseButton.onClick.RemoveListener(OnPauseClicked);
            _resumeButton.onClick.RemoveListener(OnResumeClicked);
            _restartButton.onClick.RemoveListener(OnRestartClicked);
            _endButton.onClick.RemoveListener(OnEndClicked);
        }

        private void ApplyState(SessionState state)
        {
            _statusText.text = SessionText.StatusLabel(state);
            _statusBackground.color = StatusColor(state);

            _startButton.interactable = state == SessionState.Idle || state == SessionState.Completed;
            _pauseButton.interactable = state == SessionState.Running;
            _resumeButton.interactable = state == SessionState.Paused;
            _restartButton.interactable = state != SessionState.Idle;
            _endButton.interactable = state == SessionState.Running || state == SessionState.Paused;
        }

        private static Color StatusColor(SessionState state)
        {
            switch (state)
            {
                case SessionState.Running:
                    return UiPalette.Accent;
                case SessionState.Paused:
                    return UiPalette.Warning;
                case SessionState.Completed:
                    return UiPalette.Info;
                default:
                    return UiPalette.SlateLight;
            }
        }

        private void OnStartClicked() => StartRequested?.Invoke();

        private void OnPauseClicked() => PauseRequested?.Invoke();

        private void OnResumeClicked() => ResumeRequested?.Invoke();

        private void OnRestartClicked() => RestartRequested?.Invoke();

        private void OnEndClicked() => EndRequested?.Invoke();
    }
}
