using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Engine.Rendering;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Code-defined ground and prop meshes for planet-surface levels.
/// Prop shapes are defined as box lists that are used for both the mesh and its collision,
/// so what you see is exactly what you hit.
/// </summary>
public static class TerrainMeshes
{
    /// <summary>Unit pillar: 1 x 1 footprint, 1 tall, base at y = 0. Scale per instance.</summary>
    public static IReadOnlyList<Box3> PillarBoxes { get; } =
    [
        new(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 1f, 0.5f)),
    ];

    /// <summary>
    /// Arch spanning x = -1..1, 1 tall, 0.3 deep: two legs and a lintel.
    /// The opening is 1.4 wide and 0.8 tall. Scale uniformly per instance.
    /// </summary>
    public static IReadOnlyList<Box3> ArchBoxes { get; } =
    [
        new(new Vector3(-1f, 0f, -0.15f), new Vector3(-0.7f, 0.8f, 0.15f)),
        new(new Vector3(0.7f, 0f, -0.15f), new Vector3(1f, 0.8f, 0.15f)),
        new(new Vector3(-1f, 0.8f, -0.15f), new Vector3(1f, 1f, 0.15f)),
    ];

    /// <summary>Height of the arch opening in unscaled units.</summary>
    public const float ArchOpeningHeight = 0.8f;

    /// <summary>
    /// Free-standing gate centred on the origin: an opening spanning x and y = -1..1, framed by bars 0.08 thick,
    /// 0.2 deep. Scale x and y to the half-size of the opening.
    /// </summary>
    public static IReadOnlyList<Box3> GateBoxes { get; } =
    [
        new(new Vector3(-1.08f, -1.08f, -0.1f), new Vector3(-1f, 1.08f, 0.1f)),
        new(new Vector3(1f, -1.08f, -0.1f), new Vector3(1.08f, 1.08f, 0.1f)),
        new(new Vector3(-1f, 1f, -0.1f), new Vector3(1f, 1.08f, 0.1f)),
        new(new Vector3(-1f, -1.08f, -0.1f), new Vector3(1f, -1f, 0.1f)),
    ];

    /// <summary>
    /// The goal: a gate frame (same shape as <see cref="GateBoxes"/>) built from alternating dark and light blocks,
    /// like a chequered flag.
    /// </summary>
    public static MeshData CheckeredGate(Vector4 dark, Vector4 light)
    {
        const int blocksPerSide = 10;
        const float t = 0.08f;
        var b = new MeshBuilder();
        int n = 0;

        // Uprights.
        foreach (float x in new[] { -1f - t, 1f })
        {
            for (int i = 0; i < blocksPerSide; i++)
            {
                float y0 = -1f - t + ((2f + (2f * t)) * i / blocksPerSide);
                float y1 = -1f - t + ((2f + (2f * t)) * (i + 1) / blocksPerSide);
                b.AddBox(new Vector3(x, y0, -0.1f), new Vector3(x + t, y1, 0.1f), (n++ & 1) == 0 ? dark : light);
            }

            n++;
        }

        // Top and bottom bars.
        foreach (float y in new[] { -1f - t, 1f })
        {
            for (int i = 0; i < blocksPerSide; i++)
            {
                float x0 = -1f + (2f * i / blocksPerSide);
                float x1 = -1f + (2f * (i + 1) / blocksPerSide);
                b.AddBox(new Vector3(x0, y, -0.1f), new Vector3(x1, y + t, 0.1f), (n++ & 1) == 0 ? dark : light);
            }

            n++;
        }

        return b.Build();
    }

    /// <summary>Gate mesh: a frame with contrasting tops on each bar.</summary>
    public static MeshData Gate(Vector4 body, Vector4 cap) => FromBoxes(GateBoxes, body, cap);

    /// <summary>
    /// A square checkerboard patch on the XZ plane (y = 0) centred on the origin.
    /// Draw it at a position snapped to two tiles and the pattern stays fixed to the world.
    /// </summary>
    /// <param name="tilesPerSide">Tiles along each side (use an even number).</param>
    /// <param name="tileSize">Tile edge length in world units.</param>
    /// <param name="colourA">First checker colour.</param>
    /// <param name="colourB">Second checker colour.</param>
    public static MeshData CheckerPatch(int tilesPerSide, float tileSize, Vector4 colourA, Vector4 colourB)
    {
        var b = new MeshBuilder();
        float half = tilesPerSide * tileSize * 0.5f;

        for (int row = 0; row < tilesPerSide; row++)
        {
            float z0 = -half + (row * tileSize);
            float z1 = z0 + tileSize;

            for (int column = 0; column < tilesPerSide; column++)
            {
                float x0 = -half + (column * tileSize);
                float x1 = x0 + tileSize;
                Vector4 colour = ((row + column) & 1) == 0 ? colourA : colourB;

                b.AddQuadFacing(
                    new Vector3(x0, 0f, z0),
                    new Vector3(x1, 0f, z0),
                    new Vector3(x1, 0f, z1),
                    new Vector3(x0, 0f, z1),
                    colour,
                    Vector3.UnitY);
            }
        }

        return b.Build();
    }

    /// <summary>Pillar mesh with a contrasting cap.</summary>
    public static MeshData Pillar(Vector4 body, Vector4 cap) => FromBoxes(PillarBoxes, body, cap);

    /// <summary>Arch mesh; only the lintel gets the cap colour on top.</summary>
    public static MeshData Arch(Vector4 body, Vector4 cap)
    {
        var b = new MeshBuilder();
        for (int i = 0; i < ArchBoxes.Count; i++)
        {
            bool isLintel = i == ArchBoxes.Count - 1;
            b.AddBox(ArchBoxes[i].Min, ArchBoxes[i].Max, body, isLintel ? cap : null);
        }

        return b.Build();
    }

    /// <summary>A unit box centred on the origin (cross bars). Scale to length, thickness and depth.</summary>
    public static IReadOnlyList<Box3> CentredBoxes { get; } =
    [
        new(new Vector3(-0.5f), new Vector3(0.5f)),
    ];

    /// <summary>
    /// An asteroid's collision: a cube a little inside the rock (radius about 0.5), so grazing a bump forgives you.
    /// </summary>
    public static IReadOnlyList<Box3> AsteroidBoxes { get; } =
    [
        new(new Vector3(-0.36f), new Vector3(0.36f)),
    ];

    /// <summary>Rise tower: a unit pillar with a hazard-striped crown.</summary>
    public static MeshData RiseTower(Vector4 body, Vector4 stripeA, Vector4 stripeB)
    {
        var b = new MeshBuilder();
        b.AddBox(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0.82f, 0.5f), body, body);
        for (int i = 0; i < 4; i++)
        {
            float y = 0.82f + (i * 0.045f);
            b.AddBox(new Vector3(-0.52f, y, -0.52f), new Vector3(0.52f, y + 0.045f, 0.52f), (i & 1) == 0 ? stripeA : stripeB);
        }

        return b.Build();
    }

    /// <summary>Cross bar: a centred beam with glowing end caps so its reach reads at a glance.</summary>
    public static MeshData CrossBar(Vector4 body, Vector4 top, Vector4 ends)
    {
        var b = new MeshBuilder();
        b.AddBox(new Vector3(-0.47f, -0.5f, -0.5f), new Vector3(0.47f, 0.5f, 0.5f), body, top);
        b.AddBox(new Vector3(-0.5f, -0.55f, -0.55f), new Vector3(-0.47f, 0.55f, 0.55f), ends);
        b.AddBox(new Vector3(0.47f, -0.55f, -0.55f), new Vector3(0.5f, 0.55f, 0.55f), ends);
        return b.Build();
    }

    /// <summary>A lumpy rock about 1 across (radius 0.5), faceted and shaded in two tones.</summary>
    public static MeshData Asteroid(int seed, Vector4 light, Vector4 dark)
    {
        float t = (1f + MathF.Sqrt(5f)) * 0.5f;
        Vector3[] v =
        [
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
            new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
            new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        ];
        for (int i = 0; i < v.Length; i++)
        {
            uint h = unchecked((uint)((i + 1) * 0x9E3779B1u) ^ (uint)(seed * 0x85EBCA77u));
            h ^= h >> 13;
            float bump = 0.75f + ((h % 1000) / 1000f * 0.4f);
            v[i] = Vector3.Normalize(v[i]) * 0.5f * bump;
        }

        int[] faces =
        [
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        ];
        var b = new MeshBuilder();
        for (int f = 0; f < faces.Length; f += 3)
        {
            Vector3 a = v[faces[f]], c = v[faces[f + 1]], d = v[faces[f + 2]];
            b.AddTriangleFacing(a, c, d, ((f / 3) % 3) == 0 ? dark : light, (a + c + d) / 3f);
        }

        return b.Build();
    }

    private static MeshData FromBoxes(IReadOnlyList<Box3> boxes, Vector4 body, Vector4 cap)
    {
        var b = new MeshBuilder();
        foreach (Box3 box in boxes)
        {
            b.AddBox(box.Min, box.Max, body, cap);
        }

        return b.Build();
    }
}
