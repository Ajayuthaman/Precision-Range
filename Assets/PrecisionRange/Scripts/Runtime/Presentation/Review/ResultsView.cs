using System;
using System.Globalization;
using PrecisionRange.Domain.Analysis;
using PrecisionRange.Domain.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Results and analysis for one completed session: totals, a numbered impact plot, the per-shot table with a
    /// score check, grouping statistics and the trajectory profile. Every value comes from a single
    /// <see cref="SessionSnapshot"/> and its <see cref="ShotAnalysis"/>, so the parts can't disagree.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResultsView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;

        [Header("Header")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _subtitleText;

        [Header("Summary")]
        [SerializeField] private TMP_Text _scoreText;
        [SerializeField] private TMP_Text _shotsText;
        [SerializeField] private TMP_Text _hitsText;
        [SerializeField] private TMP_Text _accuracyText;

        [Header("Analysis")]
        [SerializeField] private TMP_Text _statisticLabels;
        [SerializeField] private TMP_Text _statisticValues;
        [SerializeField] private TargetPlotView _targetPlot;
        [SerializeField] private ShotTableView _shotTable;
        [SerializeField] private TrajectoryChartView _trajectoryChart;
        [SerializeField] private TMP_Text _storageText;

        [Header("Buttons")]
        [SerializeField] private Button _replayButton;
        [SerializeField] private Button _exportButton;
        [SerializeField] private Button _historyButton;
        [SerializeField] private Button _closeButton;

        private SessionSnapshot _snapshot;

        /// <summary>Raised with the session currently shown when the shooter asks to replay it.</summary>
        public event Action<SessionSnapshot> ReplayRequested;

        /// <summary>Raised with the session currently shown when the shooter asks for a report.</summary>
        public event Action<SessionSnapshot> ExportRequested;

        public event Action HistoryRequested;

        public event Action CloseRequested;

        public bool IsOpen => _root.activeSelf;

        /// <param name="storageNote">Where the session is kept, e.g. the local file it was saved to.</param>
        public void Show(SessionSnapshot snapshot, string storageNote)
        {
            _snapshot = snapshot;
            ShotAnalysis analysis = ShotAnalyzer.Analyze(snapshot);
            CultureInfo invariant = CultureInfo.InvariantCulture;

            _titleText.text = "SESSION RESULTS";
            _subtitleText.text = AnalysisText.SessionSubtitle(snapshot);

            _scoreText.text = string.Format(invariant, "{0} / {1}", analysis.TotalScore, analysis.MaximumPossibleScore);
            _shotsText.text = string.Format(invariant, "{0} / {1}", analysis.ShotCount, snapshot.Settings.MaxShots);
            _hitsText.text = string.Format(invariant, "{0} / {1}", analysis.HitCount, analysis.MissCount);
            _accuracyText.text = AnalysisText.Percent(analysis.HitRatio);

            AnalysisText.StatisticLines(analysis, out string labels, out string values);
            _statisticLabels.text = labels;
            _statisticValues.text = values;
            _storageText.text = storageNote;

            _root.SetActive(true);

            // The plot sizes itself from its rectangle, so lay the panel out before drawing into it.
            Canvas.ForceUpdateCanvases();
            _targetPlot.Show(snapshot);
            _shotTable.Show(snapshot);
            _trajectoryChart.Show(snapshot);
        }

        public void Hide() => _root.SetActive(false);

        /// <summary>The target the flight paths are measured against.</summary>
        public void SetTarget(PrecisionRange.Domain.Geometry.TargetPlane target) => _trajectoryChart.SetTarget(target);

        public void SetStorageNote(string storageNote) => _storageText.text = storageNote;

        private void Awake() => _root.SetActive(false);

        private void OnEnable()
        {
            _replayButton.onClick.AddListener(OnReplayClicked);
            if (_exportButton != null)
            {
                _exportButton.onClick.AddListener(OnExportClicked);
            }

            _historyButton.onClick.AddListener(OnHistoryClicked);
            _closeButton.onClick.AddListener(OnCloseClicked);
        }

        private void OnDisable()
        {
            _replayButton.onClick.RemoveListener(OnReplayClicked);
            if (_exportButton != null)
            {
                _exportButton.onClick.RemoveListener(OnExportClicked);
            }

            _historyButton.onClick.RemoveListener(OnHistoryClicked);
            _closeButton.onClick.RemoveListener(OnCloseClicked);
        }

        private void OnReplayClicked()
        {
            if (_snapshot != null)
            {
                ReplayRequested?.Invoke(_snapshot);
            }
        }

        private void OnExportClicked()
        {
            if (_snapshot != null)
            {
                ExportRequested?.Invoke(_snapshot);
            }
        }

        private void OnHistoryClicked() => HistoryRequested?.Invoke();

        private void OnCloseClicked() => CloseRequested?.Invoke();
    }
}
