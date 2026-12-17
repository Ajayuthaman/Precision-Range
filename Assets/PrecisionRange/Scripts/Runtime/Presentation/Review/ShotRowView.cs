using PrecisionRange.Domain.Shots;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>One row of <see cref="ShotTableView"/>.</summary>
    [DisallowMultipleComponent]
    public sealed class ShotRowView : MonoBehaviour
    {
        [SerializeField] private Image _background;
        [SerializeField] private TMP_Text _number;
        [SerializeField] private TMP_Text _time;
        [SerializeField] private TMP_Text _result;
        [SerializeField] private TMP_Text _ring;
        [SerializeField] private TMP_Text _points;
        [SerializeField] private TMP_Text _position;
        [SerializeField] private TMP_Text _distance;
        [SerializeField] private Color _rowColor = UiPalette.WithAlpha(UiPalette.Slate, 0.35f);
        [SerializeField] private Color _alternateRowColor = UiPalette.WithAlpha(UiPalette.Slate, 0.6f);

        public void Show(ShotRecord shot, bool alternate)
        {
            _background.color = alternate ? _alternateRowColor : _rowColor;
            _number.text = shot.ShotNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _time.text = AnalysisText.Seconds(shot.ElapsedSeconds);
            _result.text = AnalysisText.ShotResult(shot);
            _result.color = shot.IsHit ? (Color)UiPalette.Text : UiPalette.Danger;
            _ring.text = AnalysisText.Ring(shot);
            _points.text = shot.Points.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _position.text = AnalysisText.ImpactPosition(shot);
            _distance.text = AnalysisText.DistanceFromCentre(shot);
        }
    }
}
