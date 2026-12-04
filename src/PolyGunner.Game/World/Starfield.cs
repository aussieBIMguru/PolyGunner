using System.Numerics;
using PolyGunner.Game.Data;

namespace PolyGunner.Game.World;

/// <summary>One star, in rail space (X right, Y up, Z rail distance).</summary>
/// <param name="Position">Where it is.</param>
/// <param name="Layer">Depth layer: 0 is nearest the flight box.</param>
/// <param name="Phase">Twinkle phase offset, 0..1.</param>
public readonly record struct Star(Vector3 Position, int Layer, float Phase);

/// <summary>
/// Stars streaming past the player in rail space, in up to three depth layers. A fixed set of particles is
/// recycled: one that falls behind the player is moved to the far end of its layer, so the count never changes
/// and the stars pass at rail speed, which is the main cue for speed in space. Pure.
/// </summary>
public sealed class Starfield
{
    /// <summary>How far behind the player a star lives before it's recycled.</summary>
    public const float Behind = 12f;

    /// <summary>Most stars per layer, whatever the density says.</summary>
    public const int MaxPerLayer = 250;

    // Nearer layers sit closer around the flight box and recycle over a shorter span.
    private static readonly (float MinRadius, float MaxRadius, float Span)[] _layers =
    [
        (18f, 40f, 180f),
        (40f, 90f, 260f),
        (90f, 170f, 360f),
    ];

    private readonly Star[] _stars;

    /// <summary>Creates the stars around <paramref name="playerDistance"/>.</summary>
    public Starfield(StarsData data, float playerDistance = 0f, int seed = 1)
    {
        int layers = Math.Clamp(data.Layers, 1, _layers.Length);
        int perLayer = Math.Clamp((int)MathF.Round(data.Density * 100f), 0, MaxPerLayer);
        _stars = new Star[layers * perLayer];

        int n = 0;
        for (int layer = 0; layer < layers; layer++)
        {
            (float minRadius, float maxRadius, float span) = _layers[layer];
            for (int i = 0; i < perLayer; i++)
            {
                float angle = Noise.Unit(i, layer, 1, seed) * MathF.Tau;
                float radius = minRadius + ((maxRadius - minRadius) * MathF.Sqrt(Noise.Unit(i, layer, 2, seed)));
                float z = playerDistance - Behind + (Noise.Unit(i, layer, 3, seed) * span);
                var position = new Vector3(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius * 0.75f, z);
                _stars[n++] = new Star(position, layer, Noise.Unit(i, layer, 4, seed));
            }
        }
    }

    /// <summary>All stars (the count never changes).</summary>
    public IReadOnlyList<Star> Stars => _stars;

    /// <summary>Recycles stars that have fallen behind (or, after a jump back, are too far ahead).</summary>
    public void Update(float playerDistance)
    {
        for (int i = 0; i < _stars.Length; i++)
        {
            Star star = _stars[i];
            float span = _layers[star.Layer].Span;
            float start = playerDistance - Behind;
            float z = star.Position.Z;

            if (z < start || z >= start + span)
            {
                // Keep the star's place in the repeating pattern so a jump doesn't bunch them up.
                float wrapped = start + (((z - start) % span) + span) % span;
                _stars[i] = star with { Position = star.Position with { Z = wrapped } };
            }
        }
    }

    /// <summary>The lateral spread of a layer (for sizing stars so far layers stay visible).</summary>
    public static float LayerRadius(int layer) => _layers[Math.Clamp(layer, 0, _layers.Length - 1)].MaxRadius;
}
