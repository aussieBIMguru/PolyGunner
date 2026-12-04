using System.Numerics;
using PolyGunner.Game.Data;

namespace PolyGunner.Game.World;

/// <summary>One cloud slab.</summary>
/// <param name="Distance">Rail distance it sits at.</param>
/// <param name="Lateral">Sideways offset from the rail at time 0 (drift moves it).</param>
/// <param name="Size">Width, thickness, depth.</param>
/// <param name="Lower">True for the lower layer of a Both layout.</param>
public readonly record struct Cloud(float Distance, float Lateral, Vector3 Size, bool Lower);

/// <summary>
/// Where the clouds are. Deterministic per rail cell, so any stretch of the level can be asked for in any order
/// (the editor jumps about) and always gets the same clouds. Pure; the renderer turns them into slabs.
/// </summary>
public sealed class CloudField
{
    /// <summary>Length of one cell along the rail.</summary>
    public const float CellLength = 60f;

    /// <summary>Clouds wrap sideways within this distance of the rail.</summary>
    public const float LateralRange = 160f;

    private readonly CloudsData _data;
    private readonly int _seed;

    /// <summary>Creates the field for a cloud layer.</summary>
    public CloudField(CloudsData data, int seed = 1)
    {
        _data = data;
        _seed = seed;
    }

    /// <summary>The layer settings.</summary>
    public CloudsData Data => _data;

    /// <summary>Clouds whose cells overlap <paramref name="from"/>..<paramref name="to"/>.</summary>
    public IEnumerable<Cloud> Range(float from, float to)
    {
        int first = (int)MathF.Floor(from / CellLength);
        int last = (int)MathF.Floor(to / CellLength);
        float density = Math.Clamp(_data.Density, 0f, 1f);
        bool both = _data.Layer == CloudLayer.Both;

        for (int cell = first; cell <= last; cell++)
        {
            int count = (int)MathF.Floor((density * 3f) + Noise.Unit(cell, 0, 0, _seed));
            for (int i = 0; i < count; i++)
            {
                float u = Noise.Unit(cell, i, 1, _seed);
                float distance = (cell + Noise.Unit(cell, i, 2, _seed)) * CellLength;
                float lateral = (u * 2f - 1f) * LateralRange;
                float size = _data.SizeMin + ((_data.SizeMax - _data.SizeMin) * Noise.Unit(cell, i, 3, _seed));
                float depth = size * (0.5f + (0.5f * Noise.Unit(cell, i, 4, _seed)));
                float thickness = 2.5f + (3f * Noise.Unit(cell, i, 5, _seed));
                bool lower = both && Noise.Unit(cell, i, 6, _seed) < 0.5f;
                yield return new Cloud(distance, lateral, new Vector3(size, thickness, depth), lower);
            }
        }
    }

    /// <summary>A cloud's sideways offset at <paramref name="time"/>, drifting and wrapping within the range.</summary>
    public float LateralAt(Cloud cloud, float time)
    {
        float span = LateralRange * 2f;
        float x = cloud.Lateral + (_data.Drift * time) + LateralRange;
        return (((x % span) + span) % span) - LateralRange;
    }

    /// <summary>World height of a cloud, given the rail's height where it sits.</summary>
    public float HeightOf(Cloud cloud, float railHeight) =>
        cloud.Lower ? (2f * railHeight) - _data.Height : _data.Height;
}
