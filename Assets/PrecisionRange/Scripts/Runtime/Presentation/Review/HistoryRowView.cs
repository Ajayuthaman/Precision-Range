using System;
using System.Globalization;
using PrecisionRange.Domain.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>One clickable session in <see cref="HistoryView"/>.</summary>
    [DisallowMultipleComponent]
    public sealed class HistoryRowView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private TMP_Text _date;
        [SerializeField] private TMP_Text _score;
        [SerializeField] private TMP_Text _shots;
        [SerializeField] private TMP_Text _hits;
        [SerializeField] private TMP_Text _ending;
        [SerializeField] private TMP_Text _sessionId;
        [SerializeField] private Color _rowColor = UiPalette.WithAlpha(UiPalette.Slate, 0.35f);
        [SerializeField] private Color _alternateRowColor = UiPalette.WithAlpha(UiPalette.Slate, 0.6f);

        private SessionSnapshot _snapshot;

        public event Action<SessionSnapshot> Selected;

        public void Show(SessionSnapshot snapshot, bool alternate)
        {
            _snapshot = snapshot;
            CultureInfo invariant = CultureInfo.InvariantCulture;
            _background.color = alternate ? _alternateRowColor : _rowColor;
            _date.text = AnalysisText.LocalDateTime(snapshot.StartedAtUtc);
            _score.text = snapshot.TotalScore.ToString(invariant);
            _shots.text = snapshot.ShotCount.ToString(invariant);
            _hits.text = snapshot.HitCount.ToString(invariant);
            _ending.text = SessionText.EndReason(snapshot.EndReason);
            _sessionId.text = AnalysisText.ShortId(snapshot.SessionId);
        }

        private void OnEnable() => _button.onClick.AddListener(OnClicked);

        private void OnDisable() => _button.onClick.RemoveListener(OnClicked);

        private void OnClicked()
        {
            if (_snapshot != null)
            {
                Selected?.Invoke(_snapshot);
            }
        }
    }
}
