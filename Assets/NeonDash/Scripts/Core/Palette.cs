using UnityEngine;

namespace NeonDash
{
    /// <summary>Single source for every colour in the game.</summary>
    public static class Palette
    {
        public static readonly Color SkyTop = Hex(0x070A1F), SkyMid = Hex(0x24185A), Horizon = Hex(0xB13A8E);
        public static readonly Color Haze = Hex(0x34205F);
        public static readonly Color Asphalt = Hex(0x20263D), Concrete = Hex(0x59618A), DarkMetal = Hex(0x1B2036), Rail = Hex(0x9AA6C8);
        public static readonly Color FacadeBlue = Hex(0x27345E), FacadeViolet = Hex(0x3A2A63), FacadeWarm = Hex(0x4B3150);
        public static readonly Color Cyan = Hex(0x19E3FF), Magenta = Hex(0xFF2E9A), Yellow = Hex(0xFFC93C), Violet = Hex(0x8A5CFF);
        public static readonly Color Lamp = Hex(0xFFE9CF), WindowWarm = Hex(0xFFC98A), WindowCool = Hex(0x8FD8FF);
        public static readonly Color Jacket = Hex(0xFF6A2B), Pants = Hex(0x2A3150), Shoe = Hex(0xF2F4FF), Shell = Hex(0xDCE3F5), Visor = Hex(0x0C1230);
        public static readonly Color Foliage = Hex(0x1F6B5C), KeyLight = Hex(0xB9CCFF);

        static Color Hex(int v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
    }
}
