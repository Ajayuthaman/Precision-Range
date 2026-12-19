using UnityEngine;

namespace PrecisionRange.Shooting
{
    /// <summary>
    /// Replay camera that rides just behind each bullet from the muzzle to where it lands, holds on the impact
    /// for a moment, then moves back behind the rifle for the next shot. Only active while its camera is enabled.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class BulletCameraView : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float _followDistance = 0.28f;
        [SerializeField, Min(0f)] private float _followHeight = 0.035f;
        [SerializeField, Min(0f)] private float _holdSeconds = 0.9f;
        [SerializeField, Min(0.1f)] private float _returnSharpness = 5f;

        private Camera _camera;
        private TrajectoryView _trajectories;
        private Vector3 _restPosition;
        private Quaternion _restRotation = Quaternion.identity;
        private float _holdRemaining;
        private bool _hasRestPose;

        private const float SettledDistance = 0.02f;
        private const float SettledAngle = 1f;

        public void Initialize(TrajectoryView trajectories) => _trajectories = trajectories;

        public Camera Camera => _camera != null ? _camera : _camera = GetComponent<Camera>();

        /// <summary>Clears the hold and the speed so the next replay starts fresh.</summary>
        public void ResetState()
        {
            _holdRemaining = 0f;
            PlaybackRate = 1f;
            if (_hasRestPose)
            {
                transform.SetPositionAndRotation(_restPosition, _restRotation);
            }
        }

        /// <summary>Replay speed for the hold and the return move; 0 while paused.</summary>
        public float PlaybackRate { get; set; } = 1f;

        /// <summary>True while following a bullet, holding on its impact, or moving back to the rest pose.</summary>
        public bool IsBusy
        {
            get
            {
                if (_trajectories != null && _trajectories.TryGetFlyingBullet(out _, out _))
                {
                    return true;
                }

                if (_holdRemaining > 0f)
                {
                    return true;
                }

                return _hasRestPose
                    && (Vector3.Distance(transform.position, _restPosition) > SettledDistance
                        || Quaternion.Angle(transform.rotation, _restRotation) > SettledAngle);
            }
        }

        /// <summary>Where the camera waits between shots, looking at <paramref name="lookAt"/>.</summary>
        public void SetRestPose(Vector3 position, Vector3 lookAt)
        {
            _restPosition = position;
            Vector3 forward = lookAt - position;
            _restRotation = forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward) : Quaternion.identity;
            if (!_hasRestPose || !Camera.enabled)
            {
                transform.SetPositionAndRotation(_restPosition, _restRotation);
            }

            _hasRestPose = true;
        }

        private void Awake() => _camera = GetComponent<Camera>();

        private void LateUpdate()
        {
            if (!Camera.enabled || _trajectories == null)
            {
                return;
            }

            if (_trajectories.TryGetFlyingBullet(out Vector3 bullet, out Vector3 direction))
            {
                Vector3 position = bullet - (direction * _followDistance) + (Vector3.up * _followHeight);
                transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
                _holdRemaining = _holdSeconds;
                return;
            }

            if (_holdRemaining > 0f)
            {
                _holdRemaining -= Time.deltaTime * PlaybackRate;
                return;
            }

            if (!_hasRestPose)
            {
                return;
            }

            float blend = 1f - Mathf.Exp(-_returnSharpness * Time.deltaTime * PlaybackRate);
            Vector3 returning = Vector3.Lerp(transform.position, _restPosition, blend);
            Quaternion turning = Quaternion.Slerp(transform.rotation, _restRotation, blend);
            if (Vector3.Distance(returning, _restPosition) <= SettledDistance && Quaternion.Angle(turning, _restRotation) <= SettledAngle)
            {
                returning = _restPosition;
                turning = _restRotation;
            }

            transform.SetPositionAndRotation(returning, turning);
        }
    }
}
