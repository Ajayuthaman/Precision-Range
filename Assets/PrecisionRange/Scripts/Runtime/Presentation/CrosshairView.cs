using UnityEngine;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Crosshair that replaces the system cursor while aiming at the range. Its graphics must not be raycast
    /// targets, otherwise the interface would treat every click as a click on the crosshair and never fire.
    /// </summary>
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public sealed class CrosshairView : MonoBehaviour
    {
        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;

        public void Render(Vector2 screenPosition, bool visible)
        {
            // An overlay canvas uses screen pixels as world positions.
            _rectTransform.position = screenPosition;
            _canvasGroup.alpha = visible ? 1f : 0f;
        }

        private void Awake()
        {
            _rectTransform = (RectTransform)transform;
            _canvasGroup = GetComponent<CanvasGroup>();
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;
            _canvasGroup.alpha = 0f;
        }
    }
}
