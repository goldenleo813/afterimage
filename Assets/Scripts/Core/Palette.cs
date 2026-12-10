using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Afterimage
{
    // Art bible "Night Optics": a dark instrument panel lit only by the two duelists.
    // Cyan is you (the present); coral is the opponent (always the past). Light itself is warm white.
    // Bloom only catches the bright, saturated duelist colours; the arena stays below threshold.
    [NoAutoStaticsCleanup]
    public static class Palette
    {
        public static readonly Color Void       = Hex(0x07091A);
        public static readonly Color Floor      = Hex(0x0C1028);
        public static readonly Color Grid       = Hex(0x18204A);
        public static readonly Color GridMajor  = Hex(0x243066);
        public static readonly Color Wall       = Hex(0x3A4A8C);
        public static readonly Color Glass      = Hex(0x7FA6FF);
        public static readonly Color You        = Hex(0x55F2FF);
        public static readonly Color YouDeep    = Hex(0x1C7C9C);
        public static readonly Color Foe        = Hex(0xFF6A5A);
        public static readonly Color FoeDeep    = Hex(0x9C2E3A);
        public static readonly Color LightWhite = Hex(0xFFF3D6);
        public static readonly Color Gold       = Hex(0xFFD45A);
        public static readonly Color Text       = Hex(0xE8ECFF);
        public static readonly Color TextDim    = Hex(0x8A93C2);
        public static readonly Color Panel      = Hex(0x0E1230);

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
