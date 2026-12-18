using System.Collections.Generic;
using PrecisionRange.Common;
using PrecisionRange.Domain.Shots;
using PrecisionRange.Presentation;
using UnityEngine;

namespace PrecisionRange.Shooting
{
    public enum TrajectoryStyle
    {
        /// <summary>Short streak that flies along the path and drains into the impact, like a real tracer round.</summary>
        Tracer,

        /// <summary>The whole recorded path drawn and kept on screen, for analysis and replay.</summary>
        Path,

        /// <summary>Only the bullet, flying slowly along its path; used by the replay's bullet camera.</summary>
        Bullet,
    }

    /// <summary>
    /// Draws shots along their stored trajectory points. Nothing is recomputed here: the positions and timings
    /// come straight from the recorded shot, so live play, analysis and replay all show the same path.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrajectoryView : MonoBehaviour
    {
        [SerializeField] private Material _lineMaterial;
        [SerializeField] private Material _bulletMaterial;
        [SerializeField] private Color _tracerColor = new Color32(0xF2, 0xD0, 0x6B, 0xFF);
        [SerializeField] private Color _pathColor = UiPalette.Accent;
        [SerializeField] private Color _settledPathColor = UiPalette.AccentDark;
        [SerializeField, Min(0.001f)] private float _tracerWidth = 0.012f;
        [SerializeField, Min(0.001f)] private float _pathWidth = 0.01f;
        [SerializeField, Min(0.001f)] private float _bulletDiameter = 0.02f;

        [Tooltip("Length of the tracer streak, in seconds of bullet flight (330 m/s × 0.006 s ≈ 2 m).")]
        [SerializeField, Min(0.0005f)] private float _tracerLengthSeconds = 0.006f;

        [Tooltip("Distance from the muzzle before the tracer becomes visible. Real tracers ignite down-range, and starting the "
            + "streak away from the barrel keeps it from looking detached while the rifle recoils.")]
        [SerializeField, Min(0f)] private float _tracerStartDistance = 1.5f;

        [Tooltip("Slow-motion factor for tracers. A 10 m flight lasts about 0.03 s in reality.")]
        [SerializeField, Min(1f)] private float _tracerSlowMotion = 8f;

        [Tooltip("Slow-motion factor when a full path is animated (analysis and replay).")]
        [SerializeField, Min(1f)] private float _pathSlowMotion = 25f;

        [SerializeField, Min(1f)] private float _bulletSlowMotion = 60f;

        [Tooltip("When a path is drawn from the rifle's muzzle, the distance down-range at which it joins the recorded path. "
            + "Shots are resolved along the line of sight, which runs a few centimetres from the barrel.")]
        [SerializeField, Min(0.1f)] private float _muzzleJoinDistance = 2.5f;

        private readonly List<TrajectoryLine> _lines = new List<TrajectoryLine>();

        /// <summary>
        /// How fast bullets move along their paths: 1 in live play, the replay speed during replay, 0 while it is paused.
        /// </summary>
        public float PlaybackRate { get; set; } = 1f;
        private int _activeCount;

        /// <param name="launchPoint">
        /// Optional world position of the muzzle. When given, a path starts there and joins the recorded path a short
        /// way down-range, so it visibly leaves the barrel. Only the drawing changes, never the recorded shot.
        /// </param>
        public void Show(ShotRecord shot, TrajectoryStyle style, bool animate = true, Vector3? launchPoint = null)
        {
            if (shot == null || shot.Trajectory.Count < 2)
            {
                return;
            }

            if (_activeCount == _lines.Count)
            {
                _lines.Add(new TrajectoryLine(transform, _lineMaterial, _bulletMaterial, _bulletDiameter));
            }

            TrajectoryLine line = _lines[_activeCount++];
            if (style == TrajectoryStyle.Tracer)
            {
                line.BeginTracer(shot, _tracerSlowMotion, _tracerLengthSeconds, _tracerStartDistance, _tracerWidth, _tracerColor);
            }
            else if (style == TrajectoryStyle.Bullet)
            {
                line.BeginBullet(shot, launchPoint, _muzzleJoinDistance, _bulletSlowMotion);
            }
            else
            {
                line.BeginPath(shot, launchPoint, _muzzleJoinDistance, _pathSlowMotion, animate, _pathWidth, _pathColor, _settledPathColor);
            }
        }

        /// <summary>Real seconds from firing until the drawn bullet reaches the end of its path in the given style.</summary>
        public float ArrivalDelay(ShotRecord shot, TrajectoryStyle style)
        {
            if (shot == null || shot.Trajectory.Count == 0)
            {
                return 0f;
            }

            float flightTime = (float)shot.Trajectory[shot.Trajectory.Count - 1].TimeOffsetSeconds;
            return flightTime * SlowMotionFor(style);
        }

        /// <summary>Position and direction of the most recently fired bullet that is still in the air.</summary>
        public bool TryGetFlyingBullet(out Vector3 position, out Vector3 direction)
        {
            for (int i = _activeCount - 1; i >= 0; i--)
            {
                if (_lines[i].TryGetBullet(out position, out direction))
                {
                    return true;
                }
            }

            position = Vector3.zero;
            direction = Vector3.forward;
            return false;
        }

        private float SlowMotionFor(TrajectoryStyle style)
        {
            switch (style)
            {
                case TrajectoryStyle.Tracer:
                    return _tracerSlowMotion;
                case TrajectoryStyle.Bullet:
                    return _bulletSlowMotion;
                default:
                    return _pathSlowMotion;
            }
        }

        /// <summary>Hides every trajectory. The line objects are kept for reuse.</summary>
        public void Clear()
        {
            for (int i = 0; i < _activeCount; i++)
            {
                _lines[i].Hide();
            }

            _activeCount = 0;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime * Mathf.Max(0f, PlaybackRate);
            for (int i = 0; i < _activeCount; i++)
            {
                _lines[i].Advance(deltaTime);
            }
        }

        private sealed class TrajectoryLine
        {
            private readonly GameObject _root;
            private readonly LineRenderer _line;
            private readonly GameObject _bullet;
            private Vector3[] _positions = new Vector3[0];
            private float[] _times = new float[0];
            private int _pointCount;
            private float _flightTime;
            private float _slowMotion;
            private float _tailLength;
            private float _visibleFrom;
            private float _elapsed;
            private bool _playing;
            private bool _isTracer;
            private bool _bulletOnly;
            private float _currentFlightTime;
            private Color _settledColor;

            public TrajectoryLine(Transform parent, Material lineMaterial, Material bulletMaterial, float bulletDiameter)
            {
                _root = new GameObject("Trajectory");
                _root.transform.SetParent(parent, false);

                _line = _root.AddComponent<LineRenderer>();
                _line.sharedMaterial = lineMaterial;
                _line.useWorldSpace = true;
                _line.numCapVertices = 2;
                _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _line.receiveShadows = false;
                _line.positionCount = 0;

                _bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _bullet.name = "Bullet";
                Object.Destroy(_bullet.GetComponent<Collider>());
                _bullet.transform.SetParent(_root.transform, false);
                _bullet.transform.localScale = Vector3.one * bulletDiameter;
                var bulletRenderer = _bullet.GetComponent<MeshRenderer>();
                bulletRenderer.sharedMaterial = bulletMaterial;
                bulletRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _bullet.SetActive(false);
            }

            public void BeginTracer(ShotRecord shot, float slowMotion, float tailLength, float startDistance, float width, Color color)
            {
                Load(shot);
                _isTracer = true;
                _bulletOnly = false;
                _visibleFrom = TimeAtDistanceFromMuzzle(startDistance);
                _slowMotion = slowMotion;
                _tailLength = tailLength;
                _line.widthMultiplier = width;
                _line.startColor = color;
                _line.endColor = color;
                _bullet.SetActive(false);
                StartPlaying();
            }

            public void BeginPath(ShotRecord shot, Vector3? launchPoint, float joinDistance, float slowMotion, bool animate, float width, Color color, Color settledColor)
            {
                Load(shot);
                if (launchPoint.HasValue)
                {
                    StartFrom(launchPoint.Value, joinDistance);
                }

                _isTracer = false;
                _bulletOnly = false;
                _visibleFrom = 0f;
                _slowMotion = slowMotion;
                _tailLength = 0f;
                _settledColor = settledColor;
                _line.widthMultiplier = width;
                _line.startColor = color;
                _line.endColor = color;

                if (animate)
                {
                    _bullet.SetActive(true);
                    StartPlaying();
                }
                else
                {
                    ShowWholePath();
                }
            }

            public void BeginBullet(ShotRecord shot, Vector3? launchPoint, float joinDistance, float slowMotion)
            {
                Load(shot);
                if (launchPoint.HasValue)
                {
                    StartFrom(launchPoint.Value, joinDistance);
                }

                _isTracer = false;
                _bulletOnly = true;
                _slowMotion = slowMotion;
                _line.positionCount = 0;
                _bullet.transform.position = _positions[0];
                _bullet.SetActive(true);
                StartPlaying();
            }

            public bool TryGetBullet(out Vector3 position, out Vector3 direction)
            {
                position = Vector3.zero;
                direction = Vector3.forward;
                if (!_playing || _isTracer)
                {
                    return false;
                }

                position = Sample(_currentFlightTime);
                Vector3 ahead = Sample(Mathf.Min(_flightTime, _currentFlightTime + 0.002f)) - position;
                if (ahead.sqrMagnitude < 1e-8f)
                {
                    ahead = position - Sample(Mathf.Max(0f, _currentFlightTime - 0.002f));
                }

                if (ahead.sqrMagnitude > 1e-8f)
                {
                    direction = ahead.normalized;
                }

                return true;
            }

            public void Advance(float deltaTime)
            {
                if (!_playing)
                {
                    return;
                }

                _elapsed += deltaTime;
                float flightTime = _elapsed / _slowMotion;

                if (_isTracer)
                {
                    // The head stops at the impact while the tail keeps going, so the streak drains into the hole.
                    float tail = flightTime - _tailLength;
                    if (tail >= _flightTime)
                    {
                        Hide();
                        return;
                    }

                    float head = Mathf.Min(flightTime, _flightTime);
                    if (head <= _visibleFrom)
                    {
                        _line.positionCount = 0;
                        return;
                    }

                    DrawSpan(Mathf.Max(_visibleFrom, tail), head);
                    return;
                }

                _currentFlightTime = Mathf.Min(flightTime, _flightTime);
                if (flightTime >= _flightTime)
                {
                    if (_bulletOnly)
                    {
                        Hide();
                    }
                    else
                    {
                        ShowWholePath();
                    }

                    return;
                }

                if (!_bulletOnly)
                {
                    DrawSpan(0f, flightTime);
                }

                _bullet.transform.position = Sample(flightTime);
            }

            public void Hide()
            {
                _playing = false;
                _root.SetActive(false);
            }

            private void Load(ShotRecord shot)
            {
                IReadOnlyList<TrajectoryPoint> trajectory = shot.Trajectory;
                _pointCount = trajectory.Count;

                // Reuse buffers so repeated shots and replays don't allocate every time.
                if (_positions.Length < _pointCount)
                {
                    _positions = new Vector3[_pointCount];
                    _times = new float[_pointCount];
                }

                for (int i = 0; i < _pointCount; i++)
                {
                    _positions[i] = trajectory[i].Position.ToUnity();
                    _times[i] = (float)trajectory[i].TimeOffsetSeconds;
                }

                _flightTime = _times[_pointCount - 1];
                _root.SetActive(true);
            }

            /// <summary>Replaces the start of the path with a straight run from the launch point to the first stored point past the join distance.</summary>
            private void StartFrom(Vector3 launchPoint, float joinDistance)
            {
                Vector3 origin = _positions[0];
                int join = 1;
                while (join < _pointCount - 1 && Vector3.Distance(origin, _positions[join]) < joinDistance)
                {
                    join++;
                }

                int removed = join - 1;
                for (int i = join; i < _pointCount; i++)
                {
                    _positions[i - removed] = _positions[i];
                    _times[i - removed] = _times[i];
                }

                _pointCount -= removed;
                _positions[0] = launchPoint;
                _times[0] = 0f;
            }

            private void StartPlaying()
            {
                _elapsed = 0f;
                _currentFlightTime = 0f;
                _playing = true;
                _line.positionCount = 0;
            }

            /// <summary>Flight time at which the stored path first reaches the given distance from the muzzle.</summary>
            private float TimeAtDistanceFromMuzzle(float distance)
            {
                Vector3 muzzle = _positions[0];
                for (int i = 1; i < _pointCount; i++)
                {
                    float reached = Vector3.Distance(muzzle, _positions[i]);
                    if (reached >= distance)
                    {
                        float previous = Vector3.Distance(muzzle, _positions[i - 1]);
                        float fraction = reached > previous ? (distance - previous) / (reached - previous) : 1f;
                        return Mathf.Lerp(_times[i - 1], _times[i], fraction);
                    }
                }

                return _flightTime;
            }

            private void ShowWholePath()
            {
                _playing = false;
                _bullet.SetActive(false);
                _line.startColor = _settledColor;
                _line.endColor = _settledColor;
                DrawSpan(0f, _flightTime);
            }

            /// <summary>Draws the stored path between two flight times, interpolating the end points.</summary>
            private void DrawSpan(float fromTime, float toTime)
            {
                int inner = 0;
                for (int i = 1; i < _pointCount - 1; i++)
                {
                    if (_times[i] > fromTime && _times[i] < toTime)
                    {
                        inner++;
                    }
                }

                _line.positionCount = inner + 2;
                _line.SetPosition(0, Sample(fromTime));
                int index = 1;
                for (int i = 1; i < _pointCount - 1; i++)
                {
                    if (_times[i] > fromTime && _times[i] < toTime)
                    {
                        _line.SetPosition(index++, _positions[i]);
                    }
                }

                _line.SetPosition(index, Sample(toTime));
            }

            private Vector3 Sample(float time)
            {
                if (time <= _times[0])
                {
                    return _positions[0];
                }

                for (int i = 1; i < _pointCount; i++)
                {
                    if (time <= _times[i])
                    {
                        float span = _times[i] - _times[i - 1];
                        float fraction = span > 0f ? (time - _times[i - 1]) / span : 1f;
                        return Vector3.Lerp(_positions[i - 1], _positions[i], fraction);
                    }
                }

                return _positions[_pointCount - 1];
            }
        }
    }
}
