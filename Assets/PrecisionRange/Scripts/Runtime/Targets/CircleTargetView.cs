using System.Collections.Generic;
using System.Globalization;
using PrecisionRange.Common;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Presentation;
using TMPro;
using UnityEngine;

namespace PrecisionRange.Targets
{
    /// <summary>
    /// The circle target in the scene. Its rings are generated from the same <see cref="ScoringRules"/> used for
    /// scoring, so the drawn target and the scoring can never disagree.
    /// The transform's forward axis must point towards the shooter.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CircleTargetView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // Small offsets towards the shooter keep the ring lines and labels from z-fighting with the zone faces.
        private const float RingLineOffset = 0.0005f;
        private const float LabelOffset = 0.001f;

        [SerializeField] private Material _faceMaterial;

        [Tooltip("Zone colours from the centre outwards. The last colour is reused if there are more zones.")]
        [SerializeField] private Color[] _zoneColors =
        {
            UiPalette.Accent,
            new Color32(0xEE, 0xEF, 0xF0, 0xFF),
            new Color32(0xD5, 0xD9, 0xDD, 0xFF),
            new Color32(0xBC, 0xC2, 0xC8, 0xFF),
            new Color32(0xA3, 0xAB, 0xB3, 0xFF),
        };

        [SerializeField] private Color _ringLineColor = UiPalette.Charcoal;
        [SerializeField] private Color _labelColor = UiPalette.Charcoal;
        [SerializeField, Min(0.0005f)] private float _ringLineWidth = 0.003f;
        [SerializeField, Range(24, 256)] private int _segments = 128;
        [SerializeField, Min(0.05f)] private float _labelFontSize = 0.45f;

        private readonly List<Mesh> _generatedMeshes = new List<Mesh>();
        private Transform _generatedRoot;
        private MaterialPropertyBlock _propertyBlock;

        /// <summary>The target face as a domain plane, taken from this transform.</summary>
        public TargetPlane CreatePlane() =>
            new TargetPlane(transform.position.ToDomain(), transform.forward.ToDomain(), transform.up.ToDomain());

        /// <summary>Builds the zone faces, ring lines and point labels for the given rules, replacing any previous build.</summary>
        public void Build(ScoringRules rules)
        {
            ClearGenerated();
            _propertyBlock = _propertyBlock ?? new MaterialPropertyBlock();

            _generatedRoot = new GameObject("Generated Face").transform;
            _generatedRoot.SetParent(transform, false);

            float innerRadius = 0f;
            for (int i = 0; i < rules.ZoneCount; i++)
            {
                ScoringZone zone = rules.Zones[i];
                float outerRadius = (float)zone.OuterRadius;

                CreateRingObject($"Zone {i + 1} ({zone.Points} pts)", innerRadius, outerRadius, ZoneColor(i), 0f);

                float halfLine = _ringLineWidth * 0.5f;
                CreateRingObject($"Ring Line {i + 1}", Mathf.Max(0f, outerRadius - halfLine), outerRadius + halfLine, _ringLineColor, RingLineOffset);

                float labelRadius = (innerRadius + outerRadius) * 0.5f;
                string points = zone.Points.ToString(CultureInfo.InvariantCulture);
                CreateLabel(points, new Vector3(labelRadius, 0f, LabelOffset));
                CreateLabel(points, new Vector3(-labelRadius, 0f, LabelOffset));

                innerRadius = outerRadius;
            }
        }

        private void OnDestroy() => ClearGenerated();

        private Color ZoneColor(int index)
        {
            if (_zoneColors == null || _zoneColors.Length == 0)
            {
                return Color.white;
            }

            return _zoneColors[Mathf.Min(index, _zoneColors.Length - 1)];
        }

        private void CreateRingObject(string objectName, float innerRadius, float outerRadius, Color color, float offsetTowardsShooter)
        {
            Mesh mesh = RingMeshBuilder.CreateRing(innerRadius, outerRadius, _segments, objectName);
            _generatedMeshes.Add(mesh);

            var ring = new GameObject(objectName);
            ring.transform.SetParent(_generatedRoot, false);
            ring.transform.localPosition = new Vector3(0f, 0f, offsetTowardsShooter);
            ring.AddComponent<MeshFilter>().sharedMesh = mesh;

            var meshRenderer = ring.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = _faceMaterial;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _propertyBlock.SetColor(BaseColorId, color);
            meshRenderer.SetPropertyBlock(_propertyBlock);
        }

        private void CreateLabel(string text, Vector3 localPosition)
        {
            var labelObject = new GameObject($"Label {text}");
            labelObject.transform.SetParent(_generatedRoot, false);
            labelObject.transform.localPosition = localPosition;

            // TextMeshPro faces its local -Z; the target's forward points at the shooter, so turn the label around.
            labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var label = labelObject.AddComponent<TextMeshPro>();
            label.text = text;
            label.fontSize = _labelFontSize;
            label.color = _labelColor;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(0.1f, 0.05f);
        }

        private void ClearGenerated()
        {
            if (_generatedRoot != null)
            {
                Destroy(_generatedRoot.gameObject);
                _generatedRoot = null;
            }

            foreach (Mesh mesh in _generatedMeshes)
            {
                if (mesh != null)
                {
                    Destroy(mesh);
                }
            }

            _generatedMeshes.Clear();
        }
    }
}
