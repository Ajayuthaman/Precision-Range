using UnityEngine;

namespace PrecisionRange.Presentation
{
    /// <summary>Warm graphite interface palette with a range-orange accent.</summary>
    public static class UiPalette
    {
        public static readonly Color32 Charcoal = new Color32(0x1B, 0x1A, 0x18, 0xFF);
        public static readonly Color32 SlateDark = new Color32(0x2A, 0x28, 0x25, 0xFF);
        public static readonly Color32 Slate = new Color32(0x36, 0x33, 0x2F, 0xFF);
        public static readonly Color32 SlateLight = new Color32(0x57, 0x52, 0x4B, 0xFF);
        public static readonly Color32 Text = new Color32(0xED, 0xE8, 0xE1, 0xFF);
        public static readonly Color32 TextMuted = new Color32(0xA3, 0x9C, 0x92, 0xFF);
        public static readonly Color32 Accent = new Color32(0xE8, 0x77, 0x2E, 0xFF);
        public static readonly Color32 AccentDark = new Color32(0xB9, 0x5A, 0x1E, 0xFF);
        public static readonly Color32 Warning = new Color32(0xE3, 0xB5, 0x3D, 0xFF);
        public static readonly Color32 Danger = new Color32(0xB5, 0x47, 0x3A, 0xFF);
        public static readonly Color32 Info = new Color32(0xC4, 0xB4, 0x9A, 0xFF);

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
