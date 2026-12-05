using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Engine.Rendering;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Big still scenery to fly round: boulders, hills, skyscrapers (with windows that light up at night) and hangar
/// tunnels. Like <see cref="TerrainMeshes"/>, each is unit-sized with its base at y = 0 and scaled per instance, and its
/// collision is a box list close to what you see.
/// </summary>
public static class LandmarkMeshes
{
    /// <summary>A boulder's collision: a broad lower block and a narrower crown, a little inside the rock.</summary>
    public static IReadOnlyList<Box3> BoulderBoxes { get; } =
    [
        new(new Vector3(-0.44f, 0f, -0.44f), new Vector3(0.44f, 0.62f, 0.44f)),
        new(new Vector3(-0.3f, 0.62f, -0.3f), new Vector3(0.3f, 0.92f, 0.3f)),
    ];

    /// <summary>A hill's collision: three stacked terraces under the mound's slopes.</summary>
    public static IReadOnlyList<Box3> HillBoxes { get; } =
    [
        new(new Vector3(-0.46f, 0f, -0.46f), new Vector3(0.46f, 0.38f, 0.46f)),
        new(new Vector3(-0.3f, 0.38f, -0.3f), new Vector3(0.3f, 0.72f, 0.3f)),
        new(new Vector3(-0.14f, 0.72f, -0.14f), new Vector3(0.14f, 0.95f, 0.14f)),
    ];

    /// <summary>
    /// A hangar tunnel: spans x = -1..1 and is 1 tall and 1 deep (z = -0.5..0.5); walls 0.18 thick and a roof 0.16
    /// thick, so the opening is x = -0.82..0.82 and 0.84 tall. Scale x and y to its half-width and height, z to its length.
    /// </summary>
    public static IReadOnlyList<Box3> HangarBoxes { get; } =
    [
        new(new Vector3(-1f, 0f, -0.5f), new Vector3(-0.82f, 1f, 0.5f)),
        new(new Vector3(0.82f, 0f, -0.5f), new Vector3(1f, 1f, 0.5f)),
        new(new Vector3(-0.82f, 0.84f, -0.5f), new Vector3(0.82f, 1f, 0.5f)),
    ];

    /// <summary>Half-width of a hangar's opening as a share of its half-width.</summary>
    public const float HangarOpeningWidth = 0.82f;

    /// <summary>Height of a hangar's opening as a share of its height.</summary>
    public const float HangarOpeningHeight = 0.84f;

    /// <summary>A craggy boulder: a squashed, lumpy rock sat on a flat base.</summary>
    public static MeshData Boulder(int seed, Vector4 light, Vector4 dark)
    {
        var b = new MeshBuilder();
        const int around = 7;
        float[] rings = [0f, 0.3f, 0.62f, 0.86f];
        float[] radii = [0.5f, 0.52f, 0.42f, 0.24f];
        var points = new Vector3[rings.Length, around];
        for (int r = 0; r < rings.Length; r++)
        {
            for (int i = 0; i < around; i++)
            {
                float angle = (i + (r * 0.5f)) * MathF.Tau / around;
                float bump = 0.82f + (Bump(seed, r, i) * 0.3f);
                points[r, i] = new Vector3(MathF.Cos(angle) * radii[r] * bump, rings[r] + ((Bump(seed, i, r + 9) - 0.5f) * 0.06f * r), MathF.Sin(angle) * radii[r] * bump);
            }
        }

        var centre = new Vector3(0f, 0.45f, 0f);
        for (int r = 0; r < rings.Length - 1; r++)
        {
            for (int i = 0; i < around; i++)
            {
                int j = (i + 1) % around;
                Vector4 colour = ((i + r) % 3) == 0 ? dark : light;
                b.AddTriangleFacing(points[r, i], points[r, j], points[r + 1, i], colour, points[r, i] - centre);
                b.AddTriangleFacing(points[r, j], points[r + 1, j], points[r + 1, i], colour, points[r, j] - centre);
            }
        }

        var top = new Vector3(Bump(seed, 3, 3) * 0.1f, 1f, 0f);
        for (int i = 0; i < around; i++)
        {
            int j = (i + 1) % around;
            b.AddTriangleFacing(points[rings.Length - 1, i], points[rings.Length - 1, j], top, (i & 1) == 0 ? light : dark, Vector3.UnitY);
        }

        return b.Build();
    }

    /// <summary>A rounded hill: a faceted mound, grassy (or sandy, snowy...) on top and earthy on the flanks.</summary>
    public static MeshData Hill(Vector4 top, Vector4 flank, Vector4 rock)
    {
        var b = new MeshBuilder();
        const int around = 10;
        float[] heights = [0f, 0.35f, 0.7f, 0.92f];
        float[] radii = [0.5f, 0.4f, 0.24f, 0.08f];
        var centre = new Vector3(0f, 0.3f, 0f);
        for (int r = 0; r < heights.Length - 1; r++)
        {
            for (int i = 0; i < around; i++)
            {
                float a0 = (i + (r * 0.5f)) * MathF.Tau / around, a1 = (i + 1 + (r * 0.5f)) * MathF.Tau / around;
                float b0 = (i + ((r + 1) * 0.5f)) * MathF.Tau / around, b1 = (i + 1 + ((r + 1) * 0.5f)) * MathF.Tau / around;
                var p0 = new Vector3(MathF.Cos(a0) * radii[r], heights[r], MathF.Sin(a0) * radii[r]);
                var p1 = new Vector3(MathF.Cos(a1) * radii[r], heights[r], MathF.Sin(a1) * radii[r]);
                var q0 = new Vector3(MathF.Cos(b0) * radii[r + 1], heights[r + 1], MathF.Sin(b0) * radii[r + 1]);
                var q1 = new Vector3(MathF.Cos(b1) * radii[r + 1], heights[r + 1], MathF.Sin(b1) * radii[r + 1]);
                Vector4 colour = r == 0 ? ((i % 4) == 0 ? rock : flank) : top;
                b.AddTriangleFacing(p0, p1, q0, colour, p0 - centre);
                b.AddTriangleFacing(p1, q1, q0, colour, p1 - centre);
            }
        }

        var peak = new Vector3(0f, 1f, 0f);
        for (int i = 0; i < around; i++)
        {
            float a0 = (i + 1.5f) * MathF.Tau / around, a1 = (i + 2.5f) * MathF.Tau / around;
            var p0 = new Vector3(MathF.Cos(a0) * radii[^1], heights[^1], MathF.Sin(a0) * radii[^1]);
            var p1 = new Vector3(MathF.Cos(a1) * radii[^1], heights[^1], MathF.Sin(a1) * radii[^1]);
            b.AddTriangleFacing(p0, p1, peak, top, Vector3.UnitY);
        }

        return b.Build();
    }

    /// <summary>
    /// A skyscraper: a unit block (base at y = 0) in bands, with rows of windows on every face, a roof crown and a
    /// blinking-red aerial light. By day the windows are dark glass; <paramref name="night"/> lights most of them warm
    /// yellow (glowing), with a scattering left dark, so a city at night is a field of lit windows.
    /// </summary>
    public static MeshData Skyscraper(int seed, Vector4 body, Vector4 trim, bool night)
    {
        var b = new MeshBuilder();
        b.AddBox(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0.96f, 0.5f), body, trim);
        b.AddBox(new Vector3(-0.38f, 0.96f, -0.38f), new Vector3(0.38f, 1f, 0.38f), trim);
        b.AddBox(new Vector3(-0.02f, 1f, -0.02f), new Vector3(0.02f, 1.08f, 0.02f), trim);
        b.AddBox(new Vector3(-0.035f, 1.08f, -0.035f), new Vector3(0.035f, 1.1f, 0.035f), Palette.Glow(1f, 0.15f, 0.1f));

        Vector4 glass = Palette.Hex(0x22324A);
        Vector4[] lit = [Palette.Glow(1f, 0.85f, 0.45f), Palette.Glow(1f, 0.95f, 0.7f), Palette.Glow(0.7f, 0.85f, 1f)];
        const int columns = 4, rows = 18;
        const float face = 0.505f;
        Vector3[] normals = [Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitX];
        for (int f = 0; f < normals.Length; f++)
        {
            Vector3 n = normals[f];
            Vector3 across = new(-n.Z, 0f, n.X);
            for (int row = 0; row < rows; row++)
            {
                // Every few floors a solid band; windows between.
                if (row % 6 == 5)
                {
                    continue;
                }

                float y0 = 0.04f + (row * 0.05f), y1 = y0 + 0.032f;
                for (int column = 0; column < columns; column++)
                {
                    float u0 = -0.4f + (column * 0.21f), u1 = u0 + 0.14f;
                    float roll = Bump(seed, (f * 100) + row, column);
                    Vector4 colour = night && roll < 0.72f ? lit[(int)(roll * 10f) % lit.Length] : glass;
                    Vector3 o = n * face;
                    b.AddQuadFacing(o + (across * u0) + new Vector3(0f, y0, 0f), o + (across * u1) + new Vector3(0f, y0, 0f),
                        o + (across * u1) + new Vector3(0f, y1, 0f), o + (across * u0) + new Vector3(0f, y1, 0f), colour, n);
                }
            }
        }

        return b.Build();
    }

    /// <summary>
    /// A hangar tunnel: thick walls and a roof (see <see cref="HangarBoxes"/>), hazard-striped round the mouth at both
    /// ends, with rows of glowing lights along the roof and walls inside.
    /// </summary>
    public static MeshData Hangar(Vector4 body, Vector4 bodyTop, Vector4 inner, Vector4 stripeA, Vector4 stripeB, Vector4 light)
    {
        var b = new MeshBuilder();
        for (int i = 0; i < HangarBoxes.Count; i++)
        {
            b.AddBox(HangarBoxes[i].Min, HangarBoxes[i].Max, i == 2 ? body : inner, bodyTop);
        }

        // Hazard stripes framing each mouth.
        foreach (float z in new[] { -0.501f, 0.501f })
        {
            Vector3 n = new(0f, 0f, MathF.Sign(z));
            const int stripes = 9;
            for (int s = 0; s < stripes; s++)
            {
                Vector4 colour = (s & 1) == 0 ? stripeA : stripeB;
                float a = -0.82f + (1.64f * s / stripes), c = -0.82f + (1.64f * (s + 1) / stripes);
                b.AddQuadFacing(new Vector3(a, 0.84f, z), new Vector3(c, 0.84f, z), new Vector3(c, 0.92f, z), new Vector3(a, 0.92f, z), colour, n);
                float y0 = 0.84f * s / stripes, y1 = 0.84f * (s + 1) / stripes;
                b.AddQuadFacing(new Vector3(-0.9f, y0, z), new Vector3(-0.82f, y0, z), new Vector3(-0.82f, y1, z), new Vector3(-0.9f, y1, z), colour, n);
                b.AddQuadFacing(new Vector3(0.82f, y0, z), new Vector3(0.9f, y0, z), new Vector3(0.9f, y1, z), new Vector3(0.82f, y1, z), colour, n);
            }
        }

        // Lights inside: strips across the roof and lamps down each wall.
        for (int i = 0; i < 8; i++)
        {
            float z = -0.45f + (i * 0.9f / 7f);
            b.AddQuadFacing(new Vector3(-0.6f, 0.835f, z - 0.012f), new Vector3(0.6f, 0.835f, z - 0.012f),
                new Vector3(0.6f, 0.835f, z + 0.012f), new Vector3(-0.6f, 0.835f, z + 0.012f), light, -Vector3.UnitY);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * 0.819f;
                b.AddQuadFacing(new Vector3(x, 0.45f, z - 0.02f), new Vector3(x, 0.45f, z + 0.02f),
                    new Vector3(x, 0.52f, z + 0.02f), new Vector3(x, 0.52f, z - 0.02f), light, new Vector3(-side, 0f, 0f));
            }
        }

        return b.Build();
    }

    private static float Bump(int seed, int a, int c)
    {
        uint h = unchecked(((uint)(seed + 1) * 0x9E3779B1u) ^ ((uint)(a + 7) * 0x85EBCA77u) ^ ((uint)(c + 3) * 0xC2B2AE3Du));
        h ^= h >> 15;
        h = unchecked(h * 0x2C1B3C6Du);
        h ^= h >> 13;
        return (h % 10000) / 10000f;
    }
}
