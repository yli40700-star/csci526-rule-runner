using UnityEngine;

namespace RuleRunner.View
{
    /// <summary>Grey-box colors shared by the map, the runner and the UI legend.</summary>
    public static class Palette
    {
        public static readonly Color Background = new Color32(0x1d, 0x23, 0x2e, 0xff);
        public static readonly Color Ground = new Color32(0x8a, 0x93, 0xa3, 0xff);
        public static readonly Color GroundDark = new Color32(0x5c, 0x64, 0x73, 0xff);
        public static readonly Color PitHole = new Color32(0x0d, 0x10, 0x16, 0xff);
        /// <summary>The outline of the pit swatch in the legend, so the dark swatch stands out (map pits have no rim).</summary>
        public static readonly Color PitRim = new Color32(0x56, 0x63, 0x7a, 0xff);
        public static readonly Color Spike = new Color32(0xe0, 0x4f, 0x4f, 0xff);
        public static readonly Color LowWall = new Color32(0xc2, 0x8f, 0x5a, 0xff);
        public static readonly Color HighWall = new Color32(0x3d, 0x45, 0x55, 0xff);
        /// <summary>The lighter top edge of a low wall, and the brick lines and top of a high wall, so the two read apart.</summary>
        public static readonly Color LowWallTop = new Color32(0xe6, 0xb7, 0x80, 0xff);
        public static readonly Color HighWallLine = new Color32(0x5a, 0x66, 0x7c, 0xff);
        public static readonly Color HighWallTop = new Color32(0x7a, 0x86, 0x9c, 0xff);
        public static readonly Color TrapUp = new Color32(0xf0, 0x9a, 0x2c, 0xff);
        public static readonly Color TrapDown = new Color32(0x7a, 0x5a, 0x33, 0xff);
        public static readonly Color Orb = new Color32(0x4f, 0xd6, 0xe8, 0xff);
        public static readonly Color Finish = new Color32(0x5c, 0xc9, 0x6b, 0xff);
        /// <summary>Cracked ground (chapter 3) and the cracks drawn on it.</summary>
        public static readonly Color Crumble = new Color32(0xa3, 0x92, 0x7a, 0xff);
        public static readonly Color CrumbleCrack = new Color32(0x3a, 0x31, 0x28, 0xff);
        /// <summary>The frame on the tile Ground 2 ahead looks at (the color of the AND guide's second frame),
        /// and the slash drawn through it when there is no ground there (the color of a card's NOT).</summary>
        public static readonly Color Sight = new Color32(0x4f, 0xd6, 0xe8, 0xff);
        public static readonly Color SightMiss = new Color32(0xff, 0x6b, 0x4a, 0xff);
        public static readonly Color Runner = new Color32(0xf5, 0xd0, 0x3b, 0xff);
        public static readonly Color RunnerEye = new Color32(0x1d, 0x23, 0x2e, 0xff);
        public static readonly Color Dead = new Color32(0xe0, 0x4f, 0x4f, 0xff);
    }
}
