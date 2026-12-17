using UnityEngine;

namespace PrecisionRange.Shooting
{
    /// <summary>
    /// The shooter's eye. Aiming is always measured in the unzoomed "base" view: the cursor's position in that
    /// view defines the aim ray. When the scope is raised the camera turns along that same ray and narrows its
    /// field of view, so the scope reticle at the screen centre sits exactly where the cursor was aiming,
    /// and moving the mouse moves the scope.
    /// Neither zooming nor the recoil kick changes the aim ray, because it never depends on the current camera pose.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class CameraRig : MonoBehaviour
    {
        [Header("Scope")]
        [SerializeField, Range(1f, 30f)] private float _scopeFieldOfView = 7f;
        [SerializeField, Min(0.01f)] private float _scopeRaiseSeconds = 0.3f;

        [Header("Recoil kick")]
        [Tooltip("Upward view kick speed per shot, degrees per second.")]
        [SerializeField, Min(0f)] private float _kickRise = 22f;
        [SerializeField, Min(0f)] private float _kickYawJitter = 6f;
        [SerializeField, Min(1f)] private float _kickStiffness = 140f;
        [SerializeField, Min(0f)] private float _kickDamping = 16f;

        // Raising the scope has two parts: the rifle comes up to the eye, then the view zooms through the lens.
        // Zooming only after the rifle is hidden keeps the close-up rifle from filling the screen mid-zoom.
        private const float ShoulderedAt = 0.7f;

        private Camera _camera;
        private Quaternion _baseRotation;
        private float _baseFieldOfView;
        private Quaternion _scopeRotation;
        private bool _scopeRequested;
        private float _scopeProgress;
        private SpringVector3 _kick;

        // Resolved lazily: the bootstrap may ask for it before this component's Awake has run.
        public Camera Camera => _camera != null ? _camera : (_camera = GetComponent<Camera>());

        /// <summary>Eased 0..1 progress of bringing the rifle up to the eye (the first part of raising the scope).</summary>
        public float ScopeBlend => Mathf.SmoothStep(0f, 1f, _scopeProgress / ShoulderedAt);

        /// <summary>True once the rifle is at the eye; from here the view is through the scope.</summary>
        public bool IsScoped => _scopeProgress >= ShoulderedAt;

        /// <summary>Ray from the eye through a viewport point of the unzoomed view, turned by the aim sway.</summary>
        public Ray GetAimRay(Vector2 viewport, Vector2 swayDegrees)
        {
            return new Ray(transform.position, _baseRotation * SwayedLocalDirection(viewport, swayDegrees));
        }

        /// <summary>
        /// Where the swayed aim sits in the unzoomed view (0..1). The crosshair is drawn here, so it always shows
        /// exactly where a shot would go, and the recoil kick of the camera doesn't move it.
        /// </summary>
        public Vector2 GetAimViewport(Vector2 viewport, Vector2 swayDegrees)
        {
            return AimMath.LocalDirectionToViewport(SwayedLocalDirection(viewport, swayDegrees), _baseFieldOfView, Camera.aspect);
        }

        private Vector3 SwayedLocalDirection(Vector2 viewport, Vector2 swayDegrees)
        {
            Vector3 localDirection = AimMath.LocalViewportDirection(viewport, _baseFieldOfView, Camera.aspect);
            return AimMath.ApplyOffset(localDirection, swayDegrees);
        }

        /// <param name="raised">Whether the scope should be up this frame.</param>
        /// <param name="aimDirection">Current aim ray direction; the scope looks along it.</param>
        public void SetScope(bool raised, Vector3 aimDirection)
        {
            _scopeRequested = raised;
            if (aimDirection.sqrMagnitude > 0f)
            {
                _scopeRotation = Quaternion.LookRotation(aimDirection, _baseRotation * Vector3.up);
            }
        }

        /// <summary>The eye's settled rotation: straight down the lane at the hip, along the aim line through the scope.</summary>
        public Quaternion ViewRotation(bool scoped, Vector3 aimPoint)
        {
            Vector3 toAim = aimPoint - transform.position;
            return scoped && toAim.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(toAim, _baseRotation * Vector3.up)
                : _baseRotation;
        }

        /// <summary>Kicks the view up when a shot is fired. Through the scope the same angle looks much larger, as it does in reality.</summary>
        public void Kick()
        {
            _kick.AddImpulse(new Vector3(-_kickRise, Random.Range(-_kickYawJitter, _kickYawJitter), 0f));
        }

        private void Awake()
        {
            _baseRotation = transform.rotation;
            _baseFieldOfView = Camera.fieldOfView;
            _scopeRotation = _baseRotation;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            _scopeProgress = Mathf.MoveTowards(_scopeProgress, _scopeRequested ? 1f : 0f, deltaTime / _scopeRaiseSeconds);
            _kick.Step(Vector3.zero, _kickStiffness, _kickDamping, deltaTime);

            float turn = Mathf.SmoothStep(0f, 1f, _scopeProgress);
            float zoom = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ShoulderedAt, 1f, _scopeProgress));
            transform.rotation = Quaternion.Slerp(_baseRotation, _scopeRotation, turn) * Quaternion.Euler(_kick.Value);
            _camera.fieldOfView = Mathf.Lerp(_baseFieldOfView, _scopeFieldOfView, zoom);
        }
    }
}
