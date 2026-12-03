using System.Numerics;

namespace PolyGunner.Engine.Rendering;

/// <summary>
/// Helpers for vertex colours. The alpha channel is repurposed as a "lit" factor:
/// 1 = fully affected by lighting, 0 = full-bright (engine glows, lasers, shot cores).
/// </summary>
public static class Palette
{
    /// <summary>A colour that is shaded by the scene light.</summary>
    public static Vector4 Lit(float r, float g, float b) => new(r, g, b, 1f);

    /// <summary>A full-bright colour that ignores lighting.</summary>
    public static Vector4 Glow(float r, float g, float b) => new(r, g, b, 0f);

    /// <summary>Converts a 0xRRGGBB hex value to a lit colour.</summary>
    public static Vector4 Hex(int rgb) =>
        Lit(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
}
