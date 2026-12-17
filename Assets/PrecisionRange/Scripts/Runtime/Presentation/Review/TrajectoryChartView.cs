using System;
using System.Collections.Generic;
using System.Globalization;
using PrecisionRange.Domain.Analysis;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using TMPro;
using UnityEngine;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Side profile of every recorded trajectory: height above the line of fire against distance travelled.
    /// The vertical axis is in millimetres and the horizontal in metres, which makes the few-millimetre arc of a
    /// zeroed shot visible. The lines are drawn from the stored trajectory points, not recalculated.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrajectoryChartView : MonoBehaviour
    {
        private const float LineThickness = 2f;
        private const float AxisThickness = 1f;

        [SerializeField] private PolylineGraphic _graphic;
        [SerializeField] private TMP_Text _topLabel;
        [SerializeField] private TMP_Text _bottomLabel;
        [SerializeField] private TMP_Text _endLabel;
        [SerializeField] private TMP_Text _caption;
        [SerializeField] private Color _hitLineColor = UiPalette.Accent;
        [SerializeField] private Color _missLineColor = UiPalette.Danger;
        [SerializeField] private Color _axisColor = UiPalette.WithAlpha(UiPalette.TextMuted, 0.6f);

        private readonly List<Vector2> _buffer = new List<Vector2>();

        public void Show(SessionSnapshot snapshot)
        {
            _graphic.ClearLines();
            var profiles = new List<KeyValuePair<ShotRecord, IReadOnlyList<ProfilePoint>>>();
            double maxDistance = 0d;
            double maxHeight = 0d;
            double peakSum = 0d;

            foreach (ShotRecord shot in snapshot.Shots)
            {
                if (shot.Trajectory.Count < 2)
                {
                    continue;
                }

                IReadOnlyList<ProfilePoint> profile = TrajectoryProfile.Compute(shot.Trajectory);
                profiles.Add(new KeyValuePair<ShotRecord, IReadOnlyList<ProfilePoint>>(shot, profile));
                peakSum += TrajectoryProfile.PeakRise(profile).HeightMetres;
                foreach (ProfilePoint point in profile)
                {
                    maxDistance = Math.Max(maxDistance, point.DistanceMetres);
                    maxHeight = Math.Max(maxHeight, Math.Abs(point.HeightMetres));
                }
            }

            if (profiles.Count == 0)
            {
                SetLabels(AnalysisText.NotAvailable, AnalysisText.NotAvailable, AnalysisText.NotAvailable, "No trajectories recorded.");
                return;
            }

            // Symmetric vertical range rounded up to a whole millimetre, so the line of fire sits in the middle.
            double halfRange = Math.Max(0.001d, Math.Ceiling(maxHeight * 1.2d * 1000d) / 1000d);
            DrawAxes();
            foreach (KeyValuePair<ShotRecord, IReadOnlyList<ProfilePoint>> entry in profiles)
            {
                _buffer.Clear();
                foreach (ProfilePoint point in entry.Value)
                {
                    _buffer.Add(new Vector2(
                        (float)(point.DistanceMetres / maxDistance),
                        (float)(0.5d + (point.HeightMetres / (2d * halfRange)))));
                }

                _graphic.AddLine(_buffer, entry.Key.IsHit ? _hitLineColor : _missLineColor, LineThickness);
            }

            double averagePeak = peakSum / profiles.Count;
            SetLabels(
                string.Format(CultureInfo.InvariantCulture, "+{0:0.0} mm", halfRange * 1000d),
                string.Format(CultureInfo.InvariantCulture, "-{0:0.0} mm", halfRange * 1000d),
                string.Format(CultureInfo.InvariantCulture, "{0:0.0} m", maxDistance),
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Height above the line of fire for {0} recorded {1}. Average peak rise {2}; the sight is zeroed at the target, so each path returns to the line at impact.",
                    profiles.Count,
                    profiles.Count == 1 ? "path" : "paths",
                    AnalysisText.Millimetres(averagePeak)));
        }

        private void DrawAxes()
        {
            // Line of fire through the middle, plus the start and end of the flight.
            _buffer.Clear();
            _buffer.Add(new Vector2(0f, 0.5f));
            _buffer.Add(new Vector2(1f, 0.5f));
            _graphic.AddLine(_buffer, _axisColor, AxisThickness);

            _buffer.Clear();
            _buffer.Add(new Vector2(0f, 0f));
            _buffer.Add(new Vector2(0f, 1f));
            _graphic.AddLine(_buffer, _axisColor, AxisThickness);

            _buffer.Clear();
            _buffer.Add(new Vector2(1f, 0f));
            _buffer.Add(new Vector2(1f, 1f));
            _graphic.AddLine(_buffer, _axisColor, AxisThickness);
        }

        private void SetLabels(string top, string bottom, string end, string caption)
        {
            _topLabel.text = top;
            _bottomLabel.text = bottom;
            _endLabel.text = end;
            _caption.text = caption;
        }
    }
}
