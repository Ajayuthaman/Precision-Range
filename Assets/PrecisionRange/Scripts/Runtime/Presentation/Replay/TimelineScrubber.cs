using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Turns clicks and drags on the replay timeline into positions from 0 (start) to 1 (end).
    /// Needs a raycast-target graphic on the same object so the timeline area receives pointer events.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [DisallowMultipleComponent]
    public sealed class TimelineScrubber : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private RectTransform _rectTransform;
        private bool _scrubbing;

        public event Action ScrubStarted;

        /// <summary>Raised with the normalised position (0..1) under the pointer.</summary>
        public event Action<float> Scrubbed;

        public event Action ScrubEnded;

        public void OnPointerDown(PointerEventData eventData)
        {
            _scrubbing = true;
            ScrubStarted?.Invoke();
            Report(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_scrubbing)
            {
                // A drag that began on a shot mark still scrubs the timeline.
                _scrubbing = true;
                ScrubStarted?.Invoke();
            }

            Report(eventData);
        }

        public void OnPointerUp(PointerEventData eventData) => EndScrub();

        private void Awake() => _rectTransform = (RectTransform)transform;

        private void OnDisable() => EndScrub();

        private void EndScrub()
        {
            if (!_scrubbing)
            {
                return;
            }

            _scrubbing = false;
            ScrubEnded?.Invoke();
        }

        private void Report(PointerEventData eventData)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_rectTransform, eventData.position, eventData.pressEventCamera, out Vector2 local))
            {
                Rect rect = _rectTransform.rect;
                Scrubbed?.Invoke(Mathf.Clamp01((local.x - rect.xMin) / rect.width));
            }
        }
    }
}
