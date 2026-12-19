using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Full-screen scope picture: black outside a circular lens, with a duplex reticle at the centre.
    /// The texture is generated at the screen's aspect ratio so the lens stays circular, and is rebuilt only
    /// when the window size changes.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    [DisallowMultipleComponent]
    public sealed class ScopeOverlayView : MonoBehaviour
    {
        private const int TextureHeight = 512;

        [SerializeField, Range(0.2f, 0.5f)] private float _lensRadius = 0.46f;
        [SerializeField] private Color _reticleColor = new Color(0.05f, 0.05f, 0.05f, 1f);

        [Header("Breath")]
        [SerializeField] private GameObject _breathMeter;
        [SerializeField] private Image _breathFill;
        [SerializeField] private TMP_Text _breathLabel;
        [SerializeField] private Color _breathReadyColor = UiPalette.TextMuted;
        [SerializeField] private Color _breathHoldingColor = UiPalette.Accent;
        [SerializeField] private Color _breathRecoveringColor = UiPalette.Danger;

        private int _shownBreathState = -1;

        private RawImage _image;
        private Texture2D _texture;
        private int _builtForWidth;
        private int _builtForHeight;

        /// <param name="showBreath">False in replay, where there is no breath to manage.</param>
        public void SetVisible(bool visible, bool showBreath = true)
        {
            if (visible)
            {
                RebuildIfScreenChanged();
            }

            _image.enabled = visible;
            bool meter = visible && showBreath;
            if (_breathMeter != null && _breathMeter.activeSelf != meter)
            {
                _breathMeter.SetActive(meter);
            }
        }

        /// <summary>Breath left (1 = full), drained while holding and refilled while breathing or recovering.</summary>
        public void SetBreath(float remaining, bool holding, bool recovering)
        {
            if (_breathMeter == null)
            {
                return;
            }

            // The bar is resized rather than image-filled, so it drains without needing a sprite.
            RectTransform fill = _breathFill.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(1f, Mathf.Clamp01(remaining));
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            int state = recovering ? 2 : holding ? 1 : 0;
            if (state == _shownBreathState)
            {
                return;
            }

            _shownBreathState = state;
            _breathFill.color = state == 2 ? _breathRecoveringColor : state == 1 ? _breathHoldingColor : _breathReadyColor;
            _breathLabel.text = state == 2 ? "OUT OF BREATH" : state == 1 ? "HOLDING" : "<b>SHIFT</b>  HOLD BREATH";
        }

        private void Awake()
        {
            _image = GetComponent<RawImage>();
            _image.raycastTarget = false;
            _image.enabled = false;
            if (_breathMeter != null)
            {
                _breathMeter.SetActive(false);
            }

            // Build up front so raising the scope for the first time doesn't stall a frame.
            RebuildIfScreenChanged();
        }

        private void OnDestroy()
        {
            if (_texture != null)
            {
                Destroy(_texture);
            }
        }

        private void RebuildIfScreenChanged()
        {
            if (_texture != null && Screen.width == _builtForWidth && Screen.height == _builtForHeight)
            {
                return;
            }

            _builtForWidth = Screen.width;
            _builtForHeight = Screen.height;
            int height = TextureHeight;
            int width = Mathf.Max(1, Mathf.RoundToInt(height * (Screen.width / (float)Mathf.Max(1, Screen.height))));

            if (_texture != null)
            {
                Destroy(_texture);
            }

            _texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Scope Overlay" };
            _texture.SetPixels32(DrawScope(width, height));
            _texture.Apply(false, true);
            _image.texture = _texture;
        }

        private Color32[] DrawScope(int width, int height)
        {
            var pixels = new Color32[width * height];
            float centreX = width * 0.5f;
            float centreY = height * 0.5f;
            float radius = _lensRadius * height;
            float edgeSoftness = height * 0.015f;
            float thinLine = Mathf.Max(1f, height * 0.0025f);
            float thickPost = height * 0.012f;
            float postStart = radius * 0.35f;
            Color32 reticle = _reticleColor;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = x + 0.5f - centreX;
                    float dy = y + 0.5f - centreY;
                    float distance = Mathf.Sqrt((dx * dx) + (dy * dy));

                    // Black housing with a soft edge, transparent lens.
                    float housing = Mathf.Clamp01((distance - (radius - edgeSoftness)) / edgeSoftness);

                    // Duplex reticle: thin cross-hair in the middle, thick posts towards the edge.
                    float absX = Mathf.Abs(dx);
                    float absY = Mathf.Abs(dy);
                    bool onHorizontal = absY <= (absX > postStart ? thickPost : thinLine) * 0.5f;
                    bool onVertical = absX <= (absY > postStart ? thickPost : thinLine) * 0.5f;
                    float line = distance < radius && (onHorizontal || onVertical) ? 1f : 0f;

                    float alpha = Mathf.Max(housing, line);
                    pixels[(y * width) + x] = new Color32(reticle.r, reticle.g, reticle.b, (byte)(alpha * 255f));
                }
            }

            return pixels;
        }
    }
}
