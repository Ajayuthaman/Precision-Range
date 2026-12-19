using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    public enum SessionCard
    {
        None,
        Briefing,
        Pause,
        Completion,
    }

    /// <summary>
    /// Centre cards for the moments when the shooter isn't shooting: the briefing before a session, the pause
    /// card, and the completion card shown while the results are prepared. Only one is visible at a time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SessionOverlayView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private Image _dim;
        [SerializeField] private Button _dimButton;

        [Header("Briefing")]
        [SerializeField] private GameObject _briefingCard;
        [SerializeField] private TMP_Text _briefingTitle;
        [SerializeField] private TMP_Text _briefingSubtitle;
        [SerializeField] private TMP_Text _briefingRules;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _menuResultsButton;
        [SerializeField] private Button _menuHistoryButton;
        [SerializeField] private Button _instructionsButton;
        [SerializeField] private Button _quitButton;

        [Header("Instructions")]
        [SerializeField] private GameObject _instructionsCard;
        [SerializeField] private TMP_Text _instructionsText;
        [SerializeField] private Button _instructionsBackButton;

        [Header("Pause")]
        [SerializeField] private GameObject _pauseCard;
        [SerializeField] private TMP_Text _pauseStats;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _endButton;

        [Header("Completion")]
        [SerializeField] private GameObject _completionCard;
        [SerializeField] private TMP_Text _completionSummary;
        [SerializeField] private TMP_Text _completionStatus;
        [SerializeField] private Image _completionProgress;
        [SerializeField] private Button _resultsButton;

        [Header("Dimming")]
        [SerializeField, Range(0f, 1f)] private float _briefingDim = 0.35f;
        [SerializeField, Range(0f, 1f)] private float _pauseDim = 0.6f;

        public event Action StartRequested;

        public event Action ResumeRequested;

        public event Action RestartRequested;

        public event Action EndRequested;

        /// <summary>The shooter wants the results now rather than after the short pause.</summary>
        public event Action ResultsRequested;

        /// <summary>RESULTS on the start menu: the last session's results.</summary>
        public event Action LastResultsRequested;

        public event Action HistoryRequested;

        public event Action QuitRequested;

        public SessionCard Shown { get; private set; } = SessionCard.None;

        /// <summary>True while the instructions replace the start menu.</summary>
        public bool InstructionsOpen => _instructionsCard != null && _instructionsCard.activeSelf;

        public void ShowBriefing(string title, string subtitle, string rules)
        {
            _briefingTitle.text = title;
            _briefingSubtitle.text = subtitle;
            _briefingRules.text = rules;
            Show(SessionCard.Briefing, _briefingDim);
        }

        /// <summary>Shows RESULTS and HISTORY on the start menu only when they have something to open.</summary>
        public void SetMenuOptions(bool resultsAvailable, bool historyAvailable)
        {
            SetActive(_menuResultsButton, resultsAvailable);
            SetActive(_menuHistoryButton, historyAvailable);
        }

        public void SetInstructions(string text)
        {
            if (_instructionsText != null)
            {
                _instructionsText.text = text;
            }
        }

        public void CloseInstructions()
        {
            if (InstructionsOpen)
            {
                _instructionsCard.SetActive(false);
                _briefingCard.SetActive(Shown == SessionCard.Briefing);
            }
        }

        public void ShowPause(string stats)
        {
            _pauseStats.text = stats;
            Show(SessionCard.Pause, _pauseDim);
        }

        public void ShowCompletion(string summary)
        {
            _completionSummary.text = summary;
            Show(SessionCard.Completion, _pauseDim);
        }

        public void SetPauseStats(string stats) => _pauseStats.text = stats;

        public void SetCompletionProgress(float progress, string status)
        {
            _completionProgress.fillAmount = Mathf.Clamp01(progress);
            if (_completionStatus.text != status)
            {
                _completionStatus.text = status;
            }
        }

        public void Hide()
        {
            Shown = SessionCard.None;
            _root.SetActive(false);
        }

        private void Show(SessionCard card, float dim)
        {
            Shown = card;
            if (_instructionsCard != null)
            {
                _instructionsCard.SetActive(false);
            }

            _briefingCard.SetActive(card == SessionCard.Briefing);
            _pauseCard.SetActive(card == SessionCard.Pause);
            _completionCard.SetActive(card == SessionCard.Completion);
            Color colour = _dim.color;
            colour.a = dim;
            _dim.color = colour;
            _root.SetActive(true);
        }

        private void Awake() => Hide();

        private void OnEnable()
        {
            _startButton.onClick.AddListener(OnStart);
            _resumeButton.onClick.AddListener(OnResume);
            _restartButton.onClick.AddListener(OnRestart);
            _endButton.onClick.AddListener(OnEnd);
            _resultsButton.onClick.AddListener(OnResults);
            _dimButton.onClick.AddListener(OnDimClicked);
            AddListener(_menuResultsButton, OnLastResults);
            AddListener(_menuHistoryButton, OnHistory);
            AddListener(_instructionsButton, OnInstructions);
            AddListener(_quitButton, OnQuit);
            AddListener(_instructionsBackButton, CloseInstructions);
        }

        private void OnDisable()
        {
            _startButton.onClick.RemoveListener(OnStart);
            _resumeButton.onClick.RemoveListener(OnResume);
            _restartButton.onClick.RemoveListener(OnRestart);
            _endButton.onClick.RemoveListener(OnEnd);
            _resultsButton.onClick.RemoveListener(OnResults);
            _dimButton.onClick.RemoveListener(OnDimClicked);
            RemoveListener(_menuResultsButton, OnLastResults);
            RemoveListener(_menuHistoryButton, OnHistory);
            RemoveListener(_instructionsButton, OnInstructions);
            RemoveListener(_quitButton, OnQuit);
            RemoveListener(_instructionsBackButton, CloseInstructions);
        }

        // Cards saved before the menu buttons existed simply don't have them.
        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void RemoveListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.RemoveListener(action);
            }
        }

        private static void SetActive(Component component, bool active)
        {
            if (component != null && component.gameObject.activeSelf != active)
            {
                component.gameObject.SetActive(active);
            }
        }

        private void OnLastResults() => LastResultsRequested?.Invoke();

        private void OnHistory() => HistoryRequested?.Invoke();

        private void OnQuit() => QuitRequested?.Invoke();

        private void OnInstructions()
        {
            if (_instructionsCard != null)
            {
                _briefingCard.SetActive(false);
                _instructionsCard.SetActive(true);
            }
        }

        private void OnStart() => StartRequested?.Invoke();

        private void OnResume() => ResumeRequested?.Invoke();

        private void OnRestart() => RestartRequested?.Invoke();

        private void OnEnd() => EndRequested?.Invoke();

        private void OnResults() => ResultsRequested?.Invoke();

        // Clicking anywhere skips the wait after a session; elsewhere the dim layer only blocks stray shots.
        private void OnDimClicked()
        {
            if (Shown == SessionCard.Completion)
            {
                ResultsRequested?.Invoke();
            }
        }
    }
}
