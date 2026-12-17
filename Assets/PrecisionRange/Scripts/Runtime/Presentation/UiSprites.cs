using UnityEngine;

namespace PrecisionRange.Presentation
{
    /// <summary>Sprites generated at runtime, so the interface needs no imported image assets.</summary>
    public static class UiSprites
    {
        private const int DiscSize = 256;

        private static Sprite _disc;

        /// <summary>White anti-aliased filled circle; tint it with the Image colour.</summary>
        public static Sprite Disc => _disc != null ? _disc : (_disc = CreateDisc());

        private static Sprite CreateDisc()
        {
            var texture = new Texture2D(DiscSize, DiscSize, TextureFormat.RGBA32, false)
            {
                name = "Disc",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };

            var pixels = new Color32[DiscSize * DiscSize];
            float centre = DiscSize * 0.5f;
            float radius = centre - 1f;
            for (int y = 0; y < DiscSize; y++)
            {
                for (int x = 0; x < DiscSize; x++)
                {
                    float dx = x + 0.5f - centre;
                    float dy = y + 0.5f - centre;

                    // One pixel of soft edge gives a clean outline at any display size.
                    float coverage = Mathf.Clamp01(radius - Mathf.Sqrt((dx * dx) + (dy * dy)) + 0.5f);
                    pixels[(y * DiscSize) + x] = new Color32(255, 255, 255, (byte)(coverage * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, DiscSize, DiscSize), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = "Disc";
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
