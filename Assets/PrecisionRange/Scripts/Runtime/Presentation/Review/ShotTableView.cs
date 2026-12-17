using System.Collections.Generic;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using TMPro;
using UnityEngine;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Per-shot table in firing order, ending with the sum of the shot points next to the session total so the
    /// two can be compared directly.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShotTableView : MonoBehaviour
    {
        [SerializeField] private ShotRowView _rowTemplate;
        [SerializeField] private RectTransform _rowContainer;
        [SerializeField] private TMP_Text _emptyText;
        [SerializeField] private TMP_Text _sumText;
        [SerializeField] private TMP_Text _totalText;

        private readonly List<ShotRowView> _rows = new List<ShotRowView>();

        public void Show(SessionSnapshot snapshot)
        {
            _rowTemplate.gameObject.SetActive(false);
            IReadOnlyList<ShotRecord> shots = snapshot.Shots;
            while (_rows.Count < shots.Count)
            {
                ShotRowView row = Instantiate(_rowTemplate, _rowContainer);
                row.name = $"Shot Row {_rows.Count + 1}";
                _rows.Add(row);
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                bool used = i < shots.Count;
                _rows[i].gameObject.SetActive(used);
                if (used)
                {
                    _rows[i].Show(shots[i], i % 2 == 1);
                }
            }

            _emptyText.gameObject.SetActive(shots.Count == 0);
            _sumText.text = AnalysisText.ScoreSum(snapshot);
            _totalText.text = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "Session total {0} / {1} shots",
                snapshot.TotalScore,
                snapshot.ShotCount);
        }
    }
}
