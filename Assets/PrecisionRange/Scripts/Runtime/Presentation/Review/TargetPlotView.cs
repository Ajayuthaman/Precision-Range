using System.Collections.Generic;
using System.Globalization;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Flat drawing of the circle target with every impact numbered by shot, drawn to scale from the session's
    /// own scoring rules. Impacts that landed beyond the drawing are pinned to its edge in the right direction.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TargetPlotView : MonoBehaviour
    {
        [SerializeField] private RectTransform _area;

        [Tooltip("Share of the half-width used by the target radius; the rest leaves room for off-target marks.")]
        [SerializeField, Range(0.5f, 1f)] private float _targetFill = 0.86f;

        [SerializeField] private Color[] _zoneColors =
        {
            UiPalette.Accent,
            new Color32(0xEE, 0xEE, 0xEE, 0xFF),
            new Color32(0xD6, 0xD6, 0xD6, 0xFF),
            new Color32(0xBE, 0xBE, 0xBE, 0xFF),
            new Color32(0xA6, 0xA6, 0xA6, 0xFF),
        };

        [SerializeField] private Color _ringLineColor = UiPalette.Charcoal;
        [SerializeField] private Color _labelColor = UiPalette.WithAlpha(UiPalette.SlateDark, 0.6f);
        [SerializeField] private Color _holeColor = UiPalette.Charcoal;
        [SerializeField] private Color _hitBorderColor = UiPalette.Text;
        [SerializeField] private Color _missBorderColor = UiPalette.Danger;
        [SerializeField] private Color _numberColor = UiPalette.Charcoal;
        [SerializeField, Min(1f)] private float _ringLineWidth = 2f;
        [SerializeField, Min(2f)] private float _markerRadius = 7f;

        private readonly List<GameObject> _faceObjects = new List<GameObject>();
        private readonly List<Marker> _markers = new List<Marker>();

        public void Show(SessionSnapshot snapshot)
        {
            ScoringRules rules = snapshot.Scenario.ScoringRules;
            float halfWidth = Mathf.Min(_area.rect.width, _area.rect.height) * 0.5f;
            float pixelsPerMetre = (halfWidth * _targetFill) / (float)rules.TargetRadius;

            BuildFace(rules, pixelsPerMetre);
            PlaceMarkers(snapshot.Shots, pixelsPerMetre, halfWidth - (_markerRadius * 2f));
        }

        private void BuildFace(ScoringRules rules, float pixelsPerMetre)
        {
            foreach (GameObject faceObject in _faceObjects)
            {
                Destroy(faceObject);
            }

            _faceObjects.Clear();

            // Painted outside-in: each ring is a line-coloured disc with a slightly smaller zone-coloured disc on top.
            float halfLine = _ringLineWidth * 0.5f;
            for (int i = rules.ZoneCount - 1; i >= 0; i--)
            {
                float radius = (float)rules.Zones[i].OuterRadius * pixelsPerMetre;
                _faceObjects.Add(CreateDisc($"Ring {i + 1} Line", radius + halfLine, _ringLineColor).gameObject);
                _faceObjects.Add(CreateDisc($"Ring {i + 1}", radius - halfLine, ZoneColor(i)).gameObject);
            }

            float inner = 0f;
            for (int i = 0; i < rules.ZoneCount; i++)
            {
                float outer = (float)rules.Zones[i].OuterRadius * pixelsPerMetre;
                TextMeshProUGUI label = CreateText($"Ring {i + 1} Points", rules.Zones[i].Points.ToString(CultureInfo.InvariantCulture), 13f, _labelColor);
                // Labelled on the left only: one set of ring values is enough and leaves room for impact numbers.
                label.rectTransform.anchoredPosition = new Vector2(-(inner + outer) * 0.5f, 0f);
                _faceObjects.Add(label.gameObject);
                inner = outer;
            }

            // Markers must draw above the freshly built face.
            foreach (Marker marker in _markers)
            {
                marker.Root.SetAsLastSibling();
            }
        }

        private void PlaceMarkers(IReadOnlyList<ShotRecord> shots, float pixelsPerMetre, float maxRadius)
        {
            int used = 0;
            foreach (ShotRecord shot in shots)
            {
                if (!shot.ImpactLocal.HasValue)
                {
                    continue;
                }

                if (used == _markers.Count)
                {
                    _markers.Add(CreateMarker());
                }

                Marker marker = _markers[used++];
                Vector2D local = shot.ImpactLocal.Value;
                var position = new Vector2((float)local.X, (float)local.Y) * pixelsPerMetre;
                if (position.magnitude > maxRadius)
                {
                    position = position.normalized * maxRadius;
                }

                marker.Root.anchoredPosition = position;
                marker.Border.color = shot.IsHit ? _hitBorderColor : _missBorderColor;
                marker.Number.text = shot.ShotNumber.ToString(CultureInfo.InvariantCulture);
                marker.Root.gameObject.SetActive(true);
            }

            for (int i = used; i < _markers.Count; i++)
            {
                _markers[i].Root.gameObject.SetActive(false);
            }
        }

        private Color ZoneColor(int index)
        {
            if (_zoneColors == null || _zoneColors.Length == 0)
            {
                return Color.white;
            }

            return _zoneColors[Mathf.Min(index, _zoneColors.Length - 1)];
        }

        private Marker CreateMarker()
        {
            var root = new GameObject("Impact", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(_area, false);
            root.sizeDelta = Vector2.zero;

            Image border = CreateDisc(root, "Border", _markerRadius + 2f, _hitBorderColor);
            CreateDisc(root, "Hole", _markerRadius, _holeColor);

            TextMeshProUGUI number = CreateText(root, "Number", string.Empty, 14f, _numberColor);
            number.fontStyle = FontStyles.Bold;
            number.outlineWidth = 0.25f;
            number.outlineColor = UiPalette.Text;
            number.rectTransform.anchoredPosition = new Vector2(_markerRadius + 8f, _markerRadius + 6f);
            return new Marker(root, border, number);
        }

        private Image CreateDisc(string objectName, float radius, Color discColor) => CreateDisc(_area, objectName, radius, discColor);

        private static Image CreateDisc(RectTransform parent, string objectName, float radius, Color discColor)
        {
            var image = new GameObject(objectName, typeof(RectTransform)).AddComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.sizeDelta = Vector2.one * (radius * 2f);
            image.sprite = UiSprites.Disc;
            image.color = discColor;
            image.raycastTarget = false;
            return image;
        }

        private TextMeshProUGUI CreateText(string objectName, string text, float size, Color textColor) =>
            CreateText(_area, objectName, text, size, textColor);

        private static TextMeshProUGUI CreateText(RectTransform parent, string objectName, string text, float size, Color textColor)
        {
            var label = new GameObject(objectName, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.sizeDelta = new Vector2(40f, 20f);
            label.text = text;
            label.fontSize = size;
            label.color = textColor;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private sealed class Marker
        {
            public Marker(RectTransform root, Image border, TextMeshProUGUI number)
            {
                Root = root;
                Border = border;
                Number = number;
            }

            public RectTransform Root { get; }

            public Image Border { get; }

            public TextMeshProUGUI Number { get; }
        }
    }
}
