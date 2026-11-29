using UnityEngine;

namespace WreckRewind
{
    internal static class StreetPalette
    {
        public static readonly Color Asphalt = new Color32(41, 48, 62, 255);
        public static readonly Color Pavement = new Color32(105, 110, 123, 255);
        public static readonly Color Plaster = new Color32(183, 163, 143, 255);
        public static readonly Color Tile = new Color32(51, 60, 78, 255);
        public static readonly Color Timber = new Color32(81, 60, 56, 255);
        public static readonly Color Olive = new Color32(62, 82, 73, 255);
        public static readonly Color Steel = new Color32(109, 119, 134, 255);
        public static readonly Color Ochre = new Color32(236, 178, 51, 255);
        public static readonly Color Vermilion = new Color32(183, 71, 60, 255);
        public static readonly Color Ivory = new Color32(236, 220, 180, 255);
        public static readonly Color Mint = new Color32(104, 228, 208, 255);
        public static readonly Color Ink = new Color32(16, 24, 33, 255);
        public static readonly Color Outline = new Color32(67, 91, 97, 255);
        public static readonly Color Lamp = new Color(1.3f, .81f, .39f);

        public static Font LoadJapanese()
        {
            return Resources.Load<Font>("Fonts/NotoSansJP") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }
}
