using System;
using System.Collections.Generic;
using System.Globalization;
using PrecisionRange.Domain.Analysis;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using TMPro;
using UnityEngine;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Flight paths of every recorded shot, seen from the side (height) and from above (left / right), measured
    /// from the target centre. The board is drawn at the target distance with its rings, so it shows which shots
    /// reached the scoring area and where the others went. Drawn from the stored trajectory points.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrajectoryChartView : MonoBehaviour
    {
        private const float LineThickness = 2f;
        private const float AxisThickness = 1f;
        private const float BoardThickness = 7f;

        // Room past the furthest point for the shot numbers.
        private const double DistanceMargin = 1.06d;

        [Serializable]
        private sealed class ViewParts
        {
            public PolylineGraphic Graphic;
            public TMP_Text HighLabel;
            public TMP_Text LowLabel;
            public TMP_Text EndLabel;
            public TMP_Text NumberTemplate;
        }

        [SerializeField] private ViewParts _side = new ViewParts();
        [SerializeField] private ViewParts _top = new ViewParts();
        [SerializeField] private TMP_Text _caption;
        [SerializeField] private Color _hitLineColor = UiPalette.Accent;
        [SerializeField] private Color _missLineColor = UiPalette.TextMuted;
        [SerializeField] private Color _axisColor = UiPalette.WithAlpha(UiPalette.TextMuted, 0.6f);
        [SerializeField] private Color _boardColor = UiPalette.SlateLight;
        [SerializeField] private Color _innerRingColor = UiPalette.Text;
        [SerializeField] private Color _centreRingColor = UiPalette.Accent;

        private readonly List<Vector2> _buffer = new List<Vector2>();
        private readonly Dictionary<TMP_Text, List<TMP_Text>> _numberPools = new Dictionary<TMP_Text, List<TMP_Text>>();
        private TargetPlane _target;

        /// <summary>The target the paths are measured against; set once by the scene.</summary>
        public void SetTarget(TargetPlane target) => _target = target;

        public void Show(SessionSnapshot snapshot)
        {
            Clear(_side);
            Clear(_top);
            if (_target == null || _side.Graphic == null || _top.Graphic == null)
            {
                SetCaption("Flight paths are not available.");
                return;
            }

            var shots = new List<ShotRecord>();
            double muzzleDistance = 0d;
            double furthest = 0d;
            double extent = snapshot.Scenario.ScoringRules.TargetRadius * 1.2d;
            double peakSum = 0d;

            foreach (ShotRecord shot in snapshot.Shots)
            {
                IReadOnlyList<TrajectoryPoint> path = shot.Trajectory;
                if (path.Count < 2)
                {
                    continue;
                }

                shots.Add(shot);
                double start = _target.SignedDistance(path[0].Position);
                muzzleDistance = Math.Max(muzzleDistance, start);
                foreach (TrajectoryPoint point in path)
                {
                    furthest = Math.Max(furthest, start - _target.SignedDistance(point.Position));
                    Vector2D local = _target.ToLocal(point.Position);
                    extent = Math.Max(extent, Math.Max(Math.Abs(local.X), Math.Abs(local.Y)));
                }

                IReadOnlyList<ProfilePoint> profile = shot.Outcome.ImpactPoint.HasValue
                    ? TrajectoryProfile.Compute(path, shot.Outcome.ImpactPoint.Value)
                    : TrajectoryProfile.Compute(path);
                peakSum += TrajectoryProfile.PeakRise(profile).HeightMetres;
            }

            if (shots.Count == 0)
            {
                SetCaption("No trajectories recorded.");
                return;
            }

            double distanceRange = Math.Max(muzzleDistance, furthest) * DistanceMargin;
            double halfRange = Math.Ceiling(extent * 1.1d * 10d) / 10d;
            ScoringRules rules = snapshot.Scenario.ScoringRules;

            DrawView(_side, shots, rules, muzzleDistance, distanceRange, halfRange, true);
            DrawView(_top, shots, rules, muzzleDistance, distanceRange, halfRange, false);

            string end = furthest > muzzleDistance + 0.05d
                ? string.Format(CultureInfo.InvariantCulture, "target {0:0.0} m  ·  back wall {1:0.0} m", muzzleDistance, furthest)
                : string.Format(CultureInfo.InvariantCulture, "target {0:0.0} m", muzzleDistance);
            _side.EndLabel.text = end;
            _top.EndLabel.text = end;
            SetLabel(_side, "+{0:0} cm", "-{0:0} cm", halfRange);
            SetLabel(_top, "R {0:0} cm", "L {0:0} cm", halfRange);

            SetCaption(string.Format(
                CultureInfo.InvariantCulture,
                "Orange = hit, grey = miss, numbered in firing order. Average rise above the line of fire {0}.",
                AnalysisText.Millimetres(peakSum / shots.Count)));
        }

        private void DrawView(ViewParts view, List<ShotRecord> shots, ScoringRules rules, double muzzleDistance, double distanceRange, double halfRange, bool height)
        {
            float boardX = (float)(muzzleDistance / distanceRange);

            // Centre line, then the board with its rings from the outside in.
            AddLine(view, 0f, 0.5f, 1f, 0.5f, _axisColor, AxisThickness);
            IReadOnlyList<ScoringZone> zones = rules.Zones;
            for (int i = zones.Count - 1; i >= 0; i--)
            {
                float half = (float)(zones[i].OuterRadius / (2d * halfRange));
                Color color = i == 0 ? _centreRingColor : Color.Lerp(_boardColor, _innerRingColor, 1f - (i / (float)zones.Count));
                AddLine(view, boardX, 0.5f - half, boardX, 0.5f + half, color, BoardThickness);
            }

            foreach (ShotRecord shot in shots)
            {
                IReadOnlyList<TrajectoryPoint> path = shot.Trajectory;
                double start = _target.SignedDistance(path[0].Position);
                _buffer.Clear();
                foreach (TrajectoryPoint point in path)
                {
                    Vector2D local = _target.ToLocal(point.Position);
                    double across = height ? local.Y : local.X;
                    _buffer.Add(new Vector2(
                        (float)((start - _target.SignedDistance(point.Position)) / distanceRange),
                        (float)(0.5d + (across / (2d * halfRange)))));
                }

                Color color = shot.IsHit ? _hitLineColor : _missLineColor;
                view.Graphic.AddLine(_buffer, color, LineThickness);
                PlaceNumber(view, shot.ShotNumber, _buffer[_buffer.Count - 1], color);
            }
        }

        private void AddLine(ViewParts view, float x0, float y0, float x1, float y1, Color color, float thickness)
        {
            _buffer.Clear();
            _buffer.Add(new Vector2(x0, y0));
            _buffer.Add(new Vector2(x1, y1));
            view.Graphic.AddLine(_buffer, color, thickness);
        }

        private void PlaceNumber(ViewParts view, int number, Vector2 normalised, Color color)
        {
            if (view.NumberTemplate == null)
            {
                return;
            }

            if (!_numberPools.TryGetValue(view.NumberTemplate, out List<TMP_Text> pool))
            {
                pool = new List<TMP_Text>();
                _numberPools.Add(view.NumberTemplate, pool);
            }

            TMP_Text label = pool.Find(candidate => !candidate.gameObject.activeSelf);
            if (label == null)
            {
                label = Instantiate(view.NumberTemplate, view.NumberTemplate.transform.parent);
                pool.Add(label);
            }

            label.text = number.ToString(CultureInfo.InvariantCulture);
            label.color = color;
            RectTransform rect = label.rectTransform;
            normalised = new Vector2(Mathf.Clamp01(normalised.x), Mathf.Clamp01(normalised.y));
            rect.anchorMin = normalised;
            rect.anchorMax = normalised;
            rect.anchoredPosition = new Vector2(5f, 0f);
            label.gameObject.SetActive(true);
        }

        private void Clear(ViewParts view)
        {
            if (view.Graphic != null)
            {
                view.Graphic.ClearLines();
            }

            if (view.NumberTemplate != null && _numberPools.TryGetValue(view.NumberTemplate, out List<TMP_Text> pool))
            {
                foreach (TMP_Text label in pool)
                {
                    label.gameObject.SetActive(false);
                }
            }
        }

        private static void SetLabel(ViewParts view, string high, string low, double halfRange)
        {
            double centimetres = halfRange * 100d;
            view.HighLabel.text = string.Format(CultureInfo.InvariantCulture, high, centimetres);
            view.LowLabel.text = string.Format(CultureInfo.InvariantCulture, low, centimetres);
        }

        private void SetCaption(string text)
        {
            if (_caption != null)
            {
                _caption.text = text;
            }
        }
    }
}
