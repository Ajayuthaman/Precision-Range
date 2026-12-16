using UnityEngine;

namespace PrecisionRange.Presentation
{
    /// <summary>Charcoal and slate interface palette with a restrained teal accent.</summary>
    public static class UiPalette
    {
        public static readonly Color32 Charcoal = new Color32(0x1E, 0x21, 0x24, 0xFF);
        public static readonly Color32 SlateDark = new Color32(0x2C, 0x32, 0x38, 0xFF);
        public static readonly Color32 Slate = new Color32(0x3A, 0x41, 0x49, 0xFF);
        public static readonly Color32 SlateLight = new Color32(0x55, 0x5E, 0x68, 0xFF);
        public static readonly Color32 Text = new Color32(0xE6, 0xE8, 0xEA, 0xFF);
        public static readonly Color32 TextMuted = new Color32(0x9A, 0xA3, 0xAD, 0xFF);
        public static readonly Color32 Accent = new Color32(0x2F, 0xA4, 0xA0, 0xFF);
        public static readonly Color32 AccentDark = new Color32(0x24, 0x80, 0x7D, 0xFF);
        public static readonly Color32 Warning = new Color32(0xD9, 0x9A, 0x2B, 0xFF);
        public static readonly Color32 Danger = new Color32(0xC8, 0x50, 0x4A, 0xFF);
        public static readonly Color32 Info = new Color32(0x5B, 0x8D, 0xB8, 0xFF);

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
