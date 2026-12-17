using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PrecisionRange.Shooting
{
    /// <summary>
    /// Fly camera for inspecting a replay from any angle, moved like the Unity scene view: hold the right mouse
    /// button and move to look around, WASD to fly in the direction you are looking, Q/E to move down/up, scroll to
    /// move forward or back, Shift to move faster and F to return to the starting view. The camera is kept inside the
    /// range. Only active while its camera is enabled.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class FreeCameraController : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float _lookDegreesPerPixel = 0.15f;
        [SerializeField, Min(0.1f)] private float _moveSpeed = 2.5f;
        [SerializeField, Min(1f)] private float _fastMultiplier = 3f;
        [SerializeField, Min(0.01f)] private float _scrollStep = 0.5f;

        [Tooltip("The camera stays inside this box, which matches the inside of the range.")]
        [SerializeField] private Bounds _limits = new Bounds(new Vector3(0f, 1.5f, 4.6f), new Vector3(5.4f, 2.6f, 13f));

        private Camera _camera;
        private Vector3 _startPosition;
        private float _startYaw;
        private float _startPitch;
        private float _yaw;
        private float _pitch;

        public void ResetView()
        {
            _yaw = _startYaw;
            _pitch = _startPitch;
            transform.SetPositionAndRotation(_startPosition, Quaternion.Euler(_pitch, _yaw, 0f));
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();

            // The starting view is wherever the camera was placed in the scene.
            _startPosition = transform.position;
            Vector3 euler = transform.rotation.eulerAngles;
            _startYaw = euler.y;
            _startPitch = Mathf.DeltaAngle(0f, euler.x);
            ResetView();
        }

        private void LateUpdate()
        {
            if (!_camera.enabled)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            float deltaTime = Time.unscaledDeltaTime;
            bool overInterface = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (keyboard != null && keyboard.fKey.wasPressedThisFrame)
            {
                ResetView();
                return;
            }

            if (mouse != null && mouse.rightButton.isPressed && !overInterface)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * _lookDegreesPerPixel;
                _pitch = Mathf.Clamp(_pitch - (delta.y * _lookDegreesPerPixel), -85f, 85f);
            }

            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 move = Vector3.zero;

            if (keyboard != null)
            {
                move += keyboard.wKey.isPressed ? Vector3.forward : Vector3.zero;
                move += keyboard.sKey.isPressed ? Vector3.back : Vector3.zero;
                move += keyboard.dKey.isPressed ? Vector3.right : Vector3.zero;
                move += keyboard.aKey.isPressed ? Vector3.left : Vector3.zero;
                move = rotation * move;
                move += keyboard.eKey.isPressed ? Vector3.up : Vector3.zero;
                move += keyboard.qKey.isPressed ? Vector3.down : Vector3.zero;

                float speed = _moveSpeed * (keyboard.shiftKey.isPressed ? _fastMultiplier : 1f);
                move = Vector3.ClampMagnitude(move, 1f) * (speed * deltaTime);
            }

            if (mouse != null && !overInterface)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    // Scroll values differ between devices; only the direction is used, one step per notch.
                    move += rotation * Vector3.forward * (Mathf.Sign(scroll) * _scrollStep);
                }
            }

            transform.SetPositionAndRotation(_limits.ClosestPoint(transform.position + move), rotation);
        }
    }
}
