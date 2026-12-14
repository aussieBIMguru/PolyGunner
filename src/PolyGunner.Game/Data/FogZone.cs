namespace PolyGunner.Game.Data;

/// <summary>
/// A stretch of a level swallowed by fog: a snowstorm, red haze over lava, the green murk of a nebula, black fog in
/// dark space. Inside it, things fade into <see cref="Colour"/> and are lost entirely by <see cref="Visibility"/>
/// units away (in the same hard bands as the level's own distance fade). The fog thickens over <see cref="Ramp"/>
/// units on the way in and thins over as many on the way out.
/// </summary>
public sealed record FogZone
{
    /// <summary>Where the fog starts thickening.</summary>
    public float At { get; set; }

    /// <summary>How far it runs, ramps included.</summary>
    public float Length { get; set; } = 600f;

    /// <summary>How far the fog takes to thicken (and to thin at the far end).</summary>
    public float Ramp { get; set; } = 80f;

    /// <summary><c>#RRGGBB</c> the fog is.</summary>
    public string Colour { get; set; } = "#C8D0DC";

    /// <summary>How far you can see inside it: everything further away is fully fogged (and not drawn).</summary>
    public float Visibility { get; set; } = 80f;

    /// <summary>0..1: how much it dims the light as well (black fog in dark space).</summary>
    public float Darken { get; set; }

    /// <summary>Shortest visibility allowed.</summary>
    public const float MinVisibility = 25f;

    /// <summary>
    /// How thick the fog is at rail distance <paramref name="distance"/>: 0 outside, ramping up to 1 inside.
    /// </summary>
    public float WeightAt(float distance)
    {
        float length = MathF.Max(0f, Length);
        if (distance <= At || distance >= At + length)
        {
            return 0f;
        }

        float ramp = Math.Clamp(Ramp, 1f, MathF.Max(1f, length * 0.5f));
        float into = distance - At;
        float left = At + length - distance;
        return Math.Clamp(MathF.Min(into, left) / ramp, 0f, 1f);
    }
}
