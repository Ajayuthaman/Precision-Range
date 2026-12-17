using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PrecisionRange.Shooting
{
    /// <summary>Mouse state for one frame.</summary>
    public readonly struct PointerInput
    {
        public PointerInput(Vector2 pixels, Vector2 viewport, bool isOverInterface, bool firePressed, bool scopeHeld, bool holdBreath)
        {
            HasPointer = true;
            HoldBreath = holdBreath;
            Pixels = pixels;
            Viewport = viewport;
            IsOverInterface = isOverInterface;
            FirePressed = firePressed;
            ScopeHeld = scopeHeld;
        }

        /// <summary>False when no mouse is connected.</summary>
        public bool HasPointer { get; }

        public Vector2 Pixels { get; }

        /// <summary>0..1 from the bottom-left corner of the camera view.</summary>
        public Vector2 Viewport { get; }

        /// <summary>The cursor is over a button or panel; clicks belong to the interface, not the rifle.</summary>
        public bool IsOverInterface { get; }

        /// <summary>Left button went down this frame.</summary>
        public bool FirePressed { get; }

        /// <summary>Right button is held.</summary>
        public bool ScopeHeld { get; }

        /// <summary>Shift is held to steady the aim.</summary>
        public bool HoldBreath { get; }
    }

    /// <summary>Reads the mouse (aim, fire, scope) and Shift (hold breath) through the Input System.</summary>
    public sealed class ShooterInput
    {
        private readonly Camera _camera;

        public ShooterInput(Camera camera)
        {
            _camera = camera;
        }

        public PointerInput Read()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return default;
            }

            Vector2 pixels = mouse.position.ReadValue();
            Vector3 viewport = _camera.ScreenToViewportPoint(pixels);
            EventSystem eventSystem = EventSystem.current;
            bool overInterface = eventSystem != null && eventSystem.IsPointerOverGameObject();

            return new PointerInput(
                pixels,
                new Vector2(viewport.x, viewport.y),
                overInterface,
                mouse.leftButton.wasPressedThisFrame,
                mouse.rightButton.isPressed,
                IsHoldBreathPressed());
        }

        private static bool IsHoldBreathPressed()
        {
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        }
    }
}
