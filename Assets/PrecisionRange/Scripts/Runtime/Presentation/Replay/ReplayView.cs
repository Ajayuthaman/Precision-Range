using System;
using System.Collections.Generic;
using System.Globalization;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>Camera used while replaying.</summary>
    public enum ReplayCameraView
    {
        Shooter,
        Side,
        Target,
        Free,
        Bullet,
    }

    /// <summary>
    /// Replay controls: play/pause, restart, speed, camera view, a timeline with a clickable mark per shot, and
    /// the shot currently being replayed. It reports requests and displays state; the replay logic lives elsewhere.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ReplayView : MonoBehaviour
    {
        /// <summary>Speeds offered by the speed buttons, in the same order as the buttons.</summary>
        public static readonly float[] Speeds = { 0.5f, 1f, 2f, 4f };

        [SerializeField] private GameObject _root;

        [Header("Text")]
        [SerializeField] private TMP_Text _sessionText;
        [SerializeField] private TMP_Text _timeText;
        [SerializeField] private TMP_Text _shotText;

        [Header("Timeline")]
        [SerializeField] private RectTransform _timelineArea;
        [SerializeField] private Image _timelineFill;
        [SerializeField] private RectTransform _playhead;
        [SerializeField] private Button _shotMarkTemplate;
        [SerializeField] private TimelineScrubber _scrubber;

        [Header("Buttons")]
        [SerializeField] private Button _playPauseButton;
        [SerializeField] private TMP_Text _playPauseLabel;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button[] _speedButtons;
        [SerializeField] private Button[] _viewButtons;
        [SerializeField] private Button _exitButton;

        [Header("Colours")]
        [SerializeField] private Color _optionColor = UiPalette.Slate;
        [SerializeField] private Color _selectedOptionColor = UiPalette.Accent;
        [SerializeField] private Color _markColor = UiPalette.SlateLight;
        [SerializeField] private Color _firedMarkColor = UiPalette.Accent;

        private readonly List<Button> _shotMarks = new List<Button>();
        private float _shownPosition = -1f;
        private int _shownFiredCount = -1;

        public event Action PlayPauseRequested;

        public event Action RestartRequested;

        public event Action<float> SpeedSelected;

        public event Action<ReplayCameraView> ViewSelected;

        public event Action<int> ShotSelected;

        public event Action ExitRequested;

        public bool IsOpen => _root.activeSelf;

        /// <summary>Click-and-drag input on the timeline.</summary>
        public TimelineScrubber Scrubber => _scrubber;

        /// <summary>Opens the controls for a session and lays out one timeline mark per shot.</summary>
        public void Show(SessionSnapshot snapshot, double durationSeconds)
        {
            _root.SetActive(true);
            _sessionText.text = string.Format(
                CultureInfo.InvariantCulture,
                "REPLAY  ·  {0}  ·  {1}  ·  Session {2}",
                snapshot.Shooter.DisplayName,
                AnalysisText.LocalDateTime(snapshot.StartedAtUtc),
                AnalysisText.ShortId(snapshot.SessionId));
            _shotText.text = "Press PLAY to watch the session.";
            BuildShotMarks(snapshot.Shots, durationSeconds);
            _shownPosition = -1f;
            _shownFiredCount = -1;
        }

        public void Hide() => _root.SetActive(false);

        public void Render(double positionSeconds, double durationSeconds, bool playing, int firedCount)
        {
            _playPauseLabel.text = playing ? "PAUSE" : "PLAY";

            float position = (float)positionSeconds;
            if (!Mathf.Approximately(position, _shownPosition))
            {
                _shownPosition = position;
                float progress = durationSeconds > 0d ? Mathf.Clamp01((float)(positionSeconds / durationSeconds)) : 0f;
                _timeText.SetText("{0:1} / {1:1} s", position, (float)durationSeconds);
                _timelineFill.fillAmount = progress;
                _playhead.anchorMin = new Vector2(progress, _playhead.anchorMin.y);
                _playhead.anchorMax = new Vector2(progress, _playhead.anchorMax.y);
                _playhead.anchoredPosition = new Vector2(0f, _playhead.anchoredPosition.y);
            }

            if (firedCount != _shownFiredCount)
            {
                _shownFiredCount = firedCount;
                for (int i = 0; i < _shotMarks.Count; i++)
                {
                    _shotMarks[i].targetGraphic.color = i < firedCount ? _firedMarkColor : _markColor;
                }
            }
        }

        public void ShowShot(ShotRecord shot)
        {
            _shotText.text = string.Format(
                CultureInfo.InvariantCulture,
                "Shot {0} of {1}  ·  {2}  ·  {3}",
                shot.ShotNumber,
                _shotMarks.Count,
                shot.IsHit ? string.Format(CultureInfo.InvariantCulture, "ring {0}, {1} pts", shot.ZoneNumber, shot.Points) : "miss, 0 pts",
                string.Format(CultureInfo.InvariantCulture, "fired at {0:0.0} s, impact {1}", shot.ElapsedSeconds, AnalysisText.ImpactPosition(shot)));
        }

        public void ShowMessage(string message) => _shotText.text = message;

        public void SetSelectedSpeed(float speed)
        {
            for (int i = 0; i < _speedButtons.Length && i < Speeds.Length; i++)
            {
                SetSelected(_speedButtons[i], Mathf.Approximately(Speeds[i], speed));
            }
        }

        public void SetSelectedView(ReplayCameraView view)
        {
            for (int i = 0; i < _viewButtons.Length; i++)
            {
                SetSelected(_viewButtons[i], i == (int)view);
            }
        }

        private void Awake()
        {
            _root.SetActive(false);
            _shotMarkTemplate.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            _playPauseButton.onClick.AddListener(OnPlayPause);
            _restartButton.onClick.AddListener(OnRestart);
            _exitButton.onClick.AddListener(OnExit);
            for (int i = 0; i < _speedButtons.Length && i < Speeds.Length; i++)
            {
                float speed = Speeds[i];
                _speedButtons[i].onClick.AddListener(() => SpeedSelected?.Invoke(speed));
            }

            for (int i = 0; i < _viewButtons.Length; i++)
            {
                var view = (ReplayCameraView)i;
                _viewButtons[i].onClick.AddListener(() => ViewSelected?.Invoke(view));
            }
        }

        private void OnDisable()
        {
            _playPauseButton.onClick.RemoveListener(OnPlayPause);
            _restartButton.onClick.RemoveListener(OnRestart);
            _exitButton.onClick.RemoveListener(OnExit);

            // The speed and view listeners are closures, so they are removed wholesale.
            foreach (Button button in _speedButtons)
            {
                button.onClick.RemoveAllListeners();
            }

            foreach (Button button in _viewButtons)
            {
                button.onClick.RemoveAllListeners();
            }
        }

        private void BuildShotMarks(IReadOnlyList<ShotRecord> shots, double durationSeconds)
        {
            foreach (Button mark in _shotMarks)
            {
                Destroy(mark.gameObject);
            }

            _shotMarks.Clear();
            foreach (ShotRecord shot in shots)
            {
                Button mark = Instantiate(_shotMarkTemplate, _timelineArea);
                mark.name = $"Shot Mark {shot.ShotNumber}";
                var rect = (RectTransform)mark.transform;
                float x = durationSeconds > 0d ? Mathf.Clamp01((float)(shot.ElapsedSeconds / durationSeconds)) : 0f;
                rect.anchorMin = new Vector2(x, rect.anchorMin.y);
                rect.anchorMax = new Vector2(x, rect.anchorMax.y);
                rect.anchoredPosition = new Vector2(0f, rect.anchoredPosition.y);

                TMP_Text label = mark.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = shot.ShotNumber.ToString(CultureInfo.InvariantCulture);
                }

                int shotNumber = shot.ShotNumber;
                mark.onClick.AddListener(() => ShotSelected?.Invoke(shotNumber));
                mark.gameObject.SetActive(true);
                _shotMarks.Add(mark);
            }

            // Keep the playhead drawn above the marks.
            _playhead.SetAsLastSibling();
        }

        private void SetSelected(Button button, bool selected)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = selected ? _selectedOptionColor : _optionColor;
            colors.selectedColor = colors.normalColor;
            colors.highlightedColor = Color.Lerp(colors.normalColor, Color.white, 0.18f);
            button.colors = colors;
        }

        private void OnPlayPause() => PlayPauseRequested?.Invoke();

        private void OnRestart() => RestartRequested?.Invoke();

        private void OnExit() => ExitRequested?.Invoke();
    }
}
