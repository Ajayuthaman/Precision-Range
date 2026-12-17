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
        [SerializeField, Range(0f, 1f)] private float _impactVolume = 0.45f;

        [Header("Sound Overrides")]
        [SerializeField] private AudioClip _boardHitClip;
        [SerializeField] private AudioClip _backstopHitClip;

        private readonly List<Marker> _markers = new List<Marker>();

        // Time at which each active marker appears, so a mark shows up when the bullet arrives, not when it is fired.
        private readonly List<float> _revealTimes = new List<float>();
        private readonly List<ImpactSurface> _surfaces = new List<ImpactSurface>();
        private AudioSource _audioSource;
        private AudioClip _boardClip;
        private AudioClip _backstopClip;
        private int _pendingCount;
        private float _clock;

        /// <summary>
        /// How fast pending marks count down: 1 in live play, the replay speed during replay, 0 while it is paused.
        /// </summary>
        public float PlaybackRate { get; set; } = 1f;
        private TargetPlane _plane;
        private Mesh _holeMesh;
        private Mesh _borderMesh;
        private MaterialPropertyBlock _propertyBlock;
        private int _activeCount;

        public void Initialize(TargetPlane plane)
        {
            _plane = plane;
        }

        /// <param name="delaySeconds">How long until the bullet arrives on screen; the mark appears then.</param>
        public void Show(ShotRecord shot, float delaySeconds = 0f)
        {
            if (_plane == null || shot == null || !shot.ImpactLocal.HasValue)
            {
                return;
            }

            EnsureMeshes();
            if (_activeCount == _markers.Count)
            {
                _markers.Add(CreateMarker(_markers.Count));
                _revealTimes.Add(0f);
                _surfaces.Add(ImpactSurface.Board);
            }

            int index = _activeCount;

            Marker marker = _markers[_activeCount++];
            Vector3 normal = _plane.Normal.ToUnity();
            // Shots that missed the board are marked where they stopped (backstop, wall or floor), not in mid-air.
            Vector3D stopPoint = shot.Outcome.StopPoint;
            bool passedBoard = _plane.SignedDistance(stopPoint) < -0.01d;
            Vector3D surface = passedBoard ? stopPoint : _plane.ToWorld(shot.ImpactLocal.Value);
            _surfaces[index] = passedBoard ? ImpactSurface.Backstop : ImpactSurface.Board;
            Vector3 position = surface.ToUnity() + (normal * SurfaceOffset);

            // Face the marker along the shooter's view direction so the number reads correctly.
            marker.Root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-normal, _plane.Up.ToUnity()));
            marker.Label.text = shot.ShotNumber.ToString(CultureInfo.InvariantCulture);

            _propertyBlock.SetColor(BaseColorId, shot.IsHit ? _hitBorderColor : _missBorderColor);
            marker.Border.SetPropertyBlock(_propertyBlock);

            if (delaySeconds > 0f)
            {
                _revealTimes[index] = _clock + delaySeconds;
                _pendingCount++;
                marker.Root.SetActive(false);
            }
            else
            {
                _revealTimes[index] = 0f;
                marker.Root.SetActive(true);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _activeCount; i++)
            {
                _markers[i].Root.SetActive(false);
                _revealTimes[i] = 0f;
            }

            _activeCount = 0;
            _pendingCount = 0;
        }

        private void Update()
        {
            _clock += Time.deltaTime * Mathf.Max(0f, PlaybackRate);
            if (_pendingCount == 0)
            {
                return;
            }

            float now = _clock;
            for (int i = 0; i < _activeCount; i++)
            {
                if (_revealTimes[i] > 0f && now >= _revealTimes[i])
                {
                    _revealTimes[i] = 0f;
                    PlayImpact(_surfaces[i]);
                    _pendingCount--;
                    _markers[i].Root.SetActive(true);
                }
            }
        }

        private void Awake()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
            _boardClip = _boardHitClip != null ? _boardHitClip : ImpactSound.Create(ImpactSurface.Board);
            _backstopClip = _backstopHitClip != null ? _backstopHitClip : ImpactSound.Create(ImpactSurface.Backstop);
        }

        /// <summary>Plays when a bullet arrives, so the sound lines up with the mark appearing.</summary>
        private void PlayImpact(ImpactSurface surface)
        {
            _audioSource.PlayOneShot(surface == ImpactSurface.Board ? _boardClip : _backstopClip, _impactVolume);
        }

        private void OnDestroy()
        {
            if (_boardClip != null && _boardClip != _boardHitClip)
            {
                Destroy(_boardClip);
            }

            if (_backstopClip != null && _backstopClip != _backstopHitClip)
            {
                Destroy(_backstopClip);
            }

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
