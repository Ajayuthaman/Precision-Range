using System.Collections.Generic;
using System.Globalization;
using PrecisionRange.Common;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Shots;
using PrecisionRange.Presentation;
using TMPro;
using UnityEngine;

namespace PrecisionRange.Shooting
{
    /// <summary>
    /// Places a numbered bullet mark at each recorded impact on the target plane.
    /// Hits get a light border; impacts outside the scoring area get a red border.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ImpactMarkerView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // Lifts markers slightly off the target face towards the shooter so they never z-fight with the rings.
        private const float SurfaceOffset = 0.002f;
        private const int Segments = 32;

        [SerializeField] private Material _markerMaterial;
        [SerializeField, Min(0.002f)] private float _markerRadius = 0.012f;
        [SerializeField] private Color _holeColor = UiPalette.Charcoal;
        [SerializeField] private Color _hitBorderColor = UiPalette.Text;
        [SerializeField] private Color _missBorderColor = UiPalette.Danger;
        [SerializeField] private Color _labelColor = UiPalette.Charcoal;
        [SerializeField] private Color _labelOutlineColor = UiPalette.Text;
        [SerializeField, Min(0.05f)] private float _labelFontSize = 0.4f;

        private readonly List<Marker> _markers = new List<Marker>();
        private TargetPlane _plane;
        private Mesh _holeMesh;
        private Mesh _borderMesh;
        private MaterialPropertyBlock _propertyBlock;
        private int _activeCount;

        public void Initialize(TargetPlane plane)
        {
            _plane = plane;
        }

        public void Show(ShotRecord shot)
        {
            if (_plane == null || shot == null || !shot.ImpactLocal.HasValue)
            {
                return;
            }

            EnsureMeshes();
            if (_activeCount == _markers.Count)
            {
                _markers.Add(CreateMarker(_markers.Count));
            }

            Marker marker = _markers[_activeCount++];
            Vector3 normal = _plane.Normal.ToUnity();
            Vector3 position = _plane.ToWorld(shot.ImpactLocal.Value).ToUnity() + (normal * SurfaceOffset);

            // Face the marker along the shooter's view direction so the number reads correctly.
            marker.Root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-normal, _plane.Up.ToUnity()));
            marker.Label.text = shot.ShotNumber.ToString(CultureInfo.InvariantCulture);

            _propertyBlock.SetColor(BaseColorId, shot.IsHit ? _hitBorderColor : _missBorderColor);
            marker.Border.SetPropertyBlock(_propertyBlock);
            marker.Root.SetActive(true);
        }

        public void Clear()
        {
            for (int i = 0; i < _activeCount; i++)
            {
                _markers[i].Root.SetActive(false);
            }

            _activeCount = 0;
        }

        private void OnDestroy()
        {
            if (_holeMesh != null)
            {
                Destroy(_holeMesh);
            }

            if (_borderMesh != null)
            {
                Destroy(_borderMesh);
            }
        }

        private void EnsureMeshes()
        {
            if (_holeMesh != null)
            {
                return;
            }

            _holeMesh = RingMeshBuilder.CreateRing(0f, _markerRadius, Segments, "Impact Hole");
            _borderMesh = RingMeshBuilder.CreateRing(_markerRadius, _markerRadius * 1.35f, Segments, "Impact Border");
            _propertyBlock = new MaterialPropertyBlock();
        }

        private Marker CreateMarker(int index)
        {
            var root = new GameObject($"Impact Marker {index + 1}");
            root.transform.SetParent(transform, false);

            MeshRenderer hole = CreateMeshChild(root.transform, "Hole", _holeMesh);
            _propertyBlock.SetColor(BaseColorId, _holeColor);
            hole.SetPropertyBlock(_propertyBlock);

            MeshRenderer border = CreateMeshChild(root.transform, "Border", _borderMesh);

            var labelObject = new GameObject("Number");
            labelObject.transform.SetParent(root.transform, false);

            // Up and to the right of the hole, and slightly nearer the shooter (local -Z).
            labelObject.transform.localPosition = new Vector3(_markerRadius * 2.6f, _markerRadius * 2.6f, -0.0005f);
            var label = labelObject.AddComponent<TextMeshPro>();
            label.fontSize = _labelFontSize;
            label.fontStyle = FontStyles.Bold;
            label.color = _labelColor;
            label.outlineColor = _labelOutlineColor;
            label.outlineWidth = 0.25f;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(0.06f, 0.04f);

            root.SetActive(false);
            return new Marker(root, border, label);
        }

        private MeshRenderer CreateMeshChild(Transform parent, string childName, Mesh mesh)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(parent, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = child.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = _markerMaterial;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return meshRenderer;
        }

        private sealed class Marker
        {
            public Marker(GameObject root, MeshRenderer border, TextMeshPro label)
            {
                Root = root;
                Border = border;
                Label = label;
            }

            public GameObject Root { get; }

            public MeshRenderer Border { get; }

            public TextMeshPro Label { get; }
        }
    }
}
