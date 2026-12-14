using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Data;

namespace PolyGunner.Game.World;

/// <summary>How the fog looks at one spot: the fade to use, how far to draw, and how much it hides the sky.</summary>
/// <param name="Fade">The distance fade (null: none).</param>
/// <param name="CullDistance">Nothing further away than this is drawn.</param>
/// <param name="Weight">0..1: how far into fog the player is (1 = fully).</param>
/// <param name="Colour">The fog's colour (meaningful when <see cref="Weight"/> is above zero).</param>
/// <param name="Darken">0..1: how much the fog dims the light.</param>
public readonly record struct FogState(DistanceFade? Fade, float CullDistance, float Weight, Vector3 Colour, float Darken)
{
    /// <summary>True when the fog is thick enough to swallow the sky and backdrop too.</summary>
    public bool HidesSky => Weight > 0.5f;
}

/// <summary>
/// Works out a level's fog along the rail: its own distance fade, blended into whichever <see cref="FogZone"/> is
/// thickest where the player is, and into an override a boss can throw over the whole fight (the squid's murk, the
/// Phantom's darkness). Pure.
/// </summary>
public sealed class FogField
{
    private readonly EnvironmentData _environment;
    private readonly List<FogZone> _zones;

    /// <summary>Creates the fog for <paramref name="environment"/>.</summary>
    public FogField(EnvironmentData environment)
    {
        _environment = environment;
        _zones = [.. environment.FogZones.Where(z => z.Length > 0f)];
    }

    /// <summary>The zones in play.</summary>
    public IReadOnlyList<FogZone> Zones => _zones;

    /// <summary>
    /// The fog at <paramref name="distance"/>, with <paramref name="overrideZone"/> (a boss's own fog) blended in by
    /// <paramref name="overrideWeight"/> on top.
    /// </summary>
    public FogState At(float distance, FogZone? overrideZone = null, float overrideWeight = 0f)
    {
        float baseCull = MathF.Max(20f, _environment.CullDistance);
        bool hasBaseFade = HexColour.TryParse(_environment.EffectiveSky().FadeColour, out Vector3 baseColour);
        float baseStart = hasBaseFade ? baseCull * Math.Clamp(_environment.Sky.FadeStart, 0f, 0.98f) : baseCull * 4f;
        float baseEnd = hasBaseFade ? baseCull : baseCull * 4f;

        // The thickest zone here wins (zones that overlap hand over smoothly as one thins and the other thickens).
        FogZone? zone = null;
        float weight = 0f;
        foreach (FogZone candidate in _zones)
        {
            float w = candidate.WeightAt(distance);
            if (w > weight)
            {
                weight = w;
                zone = candidate;
            }
        }

        if (overrideZone is not null && overrideWeight > weight)
        {
            zone = overrideZone;
            weight = Math.Clamp(overrideWeight, 0f, 1f);
        }

        if (zone is null || weight <= 0f)
        {
            return new FogState(hasBaseFade ? new DistanceFade(baseColour, baseStart, baseEnd) : null, baseCull, 0f, baseColour, 0f);
        }

        Vector3 colour = HexColour.ParseOrMagenta(zone.Colour);
        float visibility = Math.Clamp(zone.Visibility, FogZone.MinVisibility, baseCull);
        Vector3 fromColour = hasBaseFade ? baseColour : colour;
        Vector3 blended = Vector3.Lerp(fromColour, colour, weight);
        float start = Lerp(baseStart, visibility * 0.15f, weight);
        float end = Lerp(baseEnd, visibility, weight);
        float cull = Lerp(baseCull, MathF.Min(baseCull, visibility + 8f), weight);
        return new FogState(new DistanceFade(blended, start, MathF.Max(start + 1f, end)), cull, weight, colour,
            Math.Clamp(zone.Darken, 0f, 1f) * weight);
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);
}
