using System.Numerics;

namespace PolyGunner.Game.Editing;

/// <summary>
/// The level editor's main view: the rail unrolled so distance runs left to right, height is up, and the screen
/// box's lateral axis recedes diagonally up and to the right (an oblique projection, so distance stays exactly
/// horizontal and rulers, the overview strip and picking stay simple). Positions are in "straight space":
/// (at, y, lateral), where lateral is the screen box's X (+ is the pilot's right, toward the viewer).
/// Pure: the same maths drives the GL matrices, the ImGui overlay and mouse picking.
/// </summary>
public sealed class StraightView
{
    /// <summary>Default zoom: rail units across the viewport.</summary>
    public const float DefaultUnitsAcross = 400f;

    public const float MinUnitsAcross = 60f;

    public const float MaxUnitsAcross = 4000f;

    /// <summary>Screen shift per unit of depth (toward the pilot's left), as a fraction of a distance unit: 0.7 at 35°.</summary>
    public static readonly Vector2 DepthShift = new(0.7f * MathF.Cos(35f * MathF.PI / 180f), 0.7f * MathF.Sin(35f * MathF.PI / 180f));

    private const float DepthBias = 300f;

    /// <summary>Rail distance at the left edge.</summary>
    public float Start { get; set; }

    /// <summary>Rail units across the viewport (zoom).</summary>
    public float UnitsAcross { get; set; } = DefaultUnitsAcross;

    /// <summary>The height shown at the vertical middle of the viewport.</summary>
    public float CentreY { get; set; } = 4f;

    /// <summary>Viewport size in pixels.</summary>
    public Vector2 Size { get; set; } = new(800f, 400f);

    /// <summary>Rail distance at the right edge.</summary>
    public float End => Start + UnitsAcross;

    /// <summary>Pixels per unit (the same on both axes).</summary>
    public float PixelsPerUnit => Size.X / MathF.Max(1f, UnitsAcross);

    /// <summary>Where a straight-space point lands, in pixels from the viewport's top-left.</summary>
    public Vector2 ToScreen(float at, float y, float lateral = 0f)
    {
        float ppu = PixelsPerUnit;
        float x = (at - Start - (lateral * DepthShift.X)) * ppu;
        float sy = (Size.Y * 0.5f) - ((y - CentreY - (lateral * DepthShift.Y)) * ppu);
        return new Vector2(x, sy);
    }

    /// <summary>The rail distance under a screen x, on the plane at <paramref name="lateral"/>.</summary>
    public float DistanceAt(float screenX, float lateral = 0f) => Start + (screenX / PixelsPerUnit) + (lateral * DepthShift.X);

    /// <summary>The height under a screen y, on the plane at <paramref name="lateral"/>.</summary>
    public float HeightAt(float screenY, float lateral = 0f) => CentreY + (((Size.Y * 0.5f) - screenY) / PixelsPerUnit) + (lateral * DepthShift.Y);

    /// <summary>Scrolls by <paramref name="units"/> along the rail (never before the start).</summary>
    public void Pan(float units, float levelLength)
    {
        Start = Math.Clamp(Start + units, -UnitsAcross * 0.25f, MathF.Max(0f, levelLength - (UnitsAcross * 0.75f)));
    }

    /// <summary>Zooms by <paramref name="factor"/> (below 1 zooms in), keeping the distance under <paramref name="anchorX"/> still.</summary>
    public void Zoom(float factor, float anchorX)
    {
        float anchor = DistanceAt(anchorX);
        UnitsAcross = Math.Clamp(UnitsAcross * factor, MinUnitsAcross, MaxUnitsAcross);
        Start = anchor - (anchorX / PixelsPerUnit);
    }

    /// <summary>Centres the view on <paramref name="at"/>.</summary>
    public void CentreOn(float at) => Start = at - (UnitsAcross * 0.5f);

    /// <summary>World-to-view matrix for the flat renderer (straight space in, oblique view space out).</summary>
    public Matrix4x4 View => new(
        1f, 0f, 0f, 0f,
        0f, 1f, 0f, 0f,
        -DepthShift.X, -DepthShift.Y, 1f, 0f,
        -Start, -CentreY, -DepthBias, 1f);

    /// <summary>The orthographic projection matching <see cref="ToScreen"/>.</summary>
    public Matrix4x4 Projection
    {
        get
        {
            float halfHeight = Size.Y * 0.5f / PixelsPerUnit;
            return Matrix4x4.CreateOrthographicOffCenter(0f, UnitsAcross, -halfHeight, halfHeight, 0.1f, DepthBias * 2.5f);
        }
    }

    /// <summary>Turns a mesh built facing -Z to fly along the rail (toward +at) in straight space.</summary>
    public static Matrix4x4 FacingAlongRail => Matrix4x4.CreateRotationY(-MathF.PI / 2f);

    /// <summary>Turns a mesh built facing -Z to face back down the rail (toward the player).</summary>
    public static Matrix4x4 FacingThePlayer => Matrix4x4.CreateRotationY(MathF.PI / 2f);

    /// <summary>Ruler ticks between two distances: every <paramref name="minor"/>, with every <paramref name="major"/> marked.</summary>
    public static IEnumerable<(float At, bool Major)> RulerTicks(float from, float to, float minor = 50f, float major = 250f)
    {
        float first = MathF.Ceiling(MathF.Max(0f, from) / minor) * minor;
        for (float at = first; at <= to; at += minor)
        {
            yield return (at, MathF.Abs(MathF.IEEERemainder(at, major)) < 0.01f);
        }
    }

    /// <summary>Approximate time to reach <paramref name="at"/> at <paramref name="speed"/>, as m:ss.</summary>
    public static string TimeLabel(float at, float speed)
    {
        int seconds = (int)MathF.Round(at / MathF.Max(1f, speed));
        return $"{seconds / 60}:{seconds % 60:00}";
    }
}
