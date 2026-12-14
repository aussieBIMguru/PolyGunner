using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Engine.Rendering;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Round 8 scenery: the jungle canopy (low crowns that make the treetop floor, and tall trees that rise through the
/// flight box) and the enclosed station tunnel of the Fang Blockade. Like <see cref="LandmarkMeshes"/> each is
/// unit-sized with its base at y = 0 (the tunnel is centred), scaled per instance, with a close collision box list.
/// </summary>
public static class Round8PropMeshes
{
    /// <summary>A canopy crown's collision: one low lump.</summary>
    public static IReadOnlyList<Box3> CanopyBoxes { get; } =
    [
        new(new Vector3(-0.42f, 0f, -0.42f), new Vector3(0.42f, 0.8f, 0.42f)),
    ];

    /// <summary>A tall tree's collision: a thin trunk and the crown on top.</summary>
    public static IReadOnlyList<Box3> TallTreeBoxes { get; } =
    [
        new(new Vector3(-0.09f, 0f, -0.09f), new Vector3(0.09f, 0.6f, 0.09f)),
        new(new Vector3(-0.44f, 0.56f, -0.44f), new Vector3(0.44f, 0.96f, 0.44f)),
    ];

    /// <summary>
    /// A station tunnel section: spans x = -1..1, y = -1..1 (centred on the rail) and z = -0.5..0.5, with walls, roof
    /// and floor 0.14 thick, so the opening is x, y = -0.86..0.86. Scale x and y to its half-width and half-height, z
    /// to its length.
    /// </summary>
    public static IReadOnlyList<Box3> StationBoxes { get; } =
    [
        new(new Vector3(-1f, -1f, -0.5f), new Vector3(-0.86f, 1f, 0.5f)),
        new(new Vector3(0.86f, -1f, -0.5f), new Vector3(1f, 1f, 0.5f)),
        new(new Vector3(-0.86f, 0.86f, -0.5f), new Vector3(0.86f, 1f, 0.5f)),
        new(new Vector3(-0.86f, -1f, -0.5f), new Vector3(0.86f, -0.86f, 0.5f)),
    ];

    /// <summary>The open share of a station section's half-size.</summary>
    public const float StationOpening = 0.86f;

    /// <summary>A treetop: a lumpy, flattened, many-greened crown with a few bright leaf tufts on top.</summary>
    public static MeshData CanopyCrown(int seed)
    {
        var b = new MeshBuilder();
        Vector4[] greens = [Palette.Hex(0x1E5A2A), Palette.Hex(0x2A7034), Palette.Hex(0x3A8A3A), Palette.Hex(0x235F2C)];
        AddCrown(b, new Vector3(0f, 0f, 0f), 0.5f, 0.8f, seed, greens);
        AddCrown(b, new Vector3(0.18f, 0.35f, -0.1f), 0.26f, 0.55f, seed + 3, greens);
        AddCrown(b, new Vector3(-0.2f, 0.3f, 0.12f), 0.22f, 0.5f, seed + 7, greens);
        return b.Build();
    }

    /// <summary>A tall jungle tree: a pale, buttressed trunk, a couple of branches, and a big dark crown up top.</summary>
    public static MeshData TallTree(int seed)
    {
        var b = new MeshBuilder();
        Vector4 bark = Palette.Hex(0x8A7A62), barkDark = Palette.Hex(0x5A4C3C);
        Vector4[] greens = [Palette.Hex(0x1A4A22), Palette.Hex(0x245E2C), Palette.Hex(0x2E7036), Palette.Hex(0x1E5426)];

        // Trunk: an eight-sided column narrowing upward, with buttress fins at the base.
        const int sides = 8;
        float[] heights = [0f, 0.3f, 0.62f];
        float[] radii = [0.1f, 0.07f, 0.055f];
        for (int r = 0; r < heights.Length - 1; r++)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * MathF.Tau / sides, a1 = (i + 1) * MathF.Tau / sides;
                var p0 = new Vector3(MathF.Cos(a0) * radii[r], heights[r], MathF.Sin(a0) * radii[r]);
                var p1 = new Vector3(MathF.Cos(a1) * radii[r], heights[r], MathF.Sin(a1) * radii[r]);
                var q0 = new Vector3(MathF.Cos(a0) * radii[r + 1], heights[r + 1], MathF.Sin(a0) * radii[r + 1]);
                var q1 = new Vector3(MathF.Cos(a1) * radii[r + 1], heights[r + 1], MathF.Sin(a1) * radii[r + 1]);
                Vector3 outward = new(MathF.Cos((a0 + a1) * 0.5f), 0f, MathF.Sin((a0 + a1) * 0.5f));
                b.AddQuadFacing(p0, p1, q1, q0, (i & 1) == 0 ? bark : barkDark, outward);
            }
        }

        for (int f = 0; f < 4; f++)
        {
            float angle = (f * MathF.Tau / 4f) + 0.4f;
            var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
            Vector3 root = dir * 0.08f;
            AddFin(b, root + new Vector3(0f, 0.16f, 0f), root, root + (dir * 0.12f), barkDark);
        }

        // Branches out to side crowns.
        float turn = Bump(seed, 1) * MathF.Tau;
        for (int i = 0; i < 2; i++)
        {
            float angle = turn + (i * MathF.PI);
            var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
            Vector3 from = new(0f, 0.42f + (i * 0.06f), 0f);
            Vector3 to = from + (dir * 0.26f) + new Vector3(0f, 0.12f, 0f);
            AddFin(b, from, to, from + new Vector3(0f, 0.04f, 0f), bark);
            AddCrown(b, to + new Vector3(0f, -0.04f, 0f), 0.16f, 0.16f, seed + 10 + i, greens);
        }

        // The main crown: two stacked lumpy tiers.
        AddCrown(b, new Vector3(0f, 0.56f, 0f), 0.48f, 0.26f, seed, greens);
        AddCrown(b, new Vector3(0.04f, 0.76f, -0.03f), 0.34f, 0.22f, seed + 5, greens);
        return b.Build();
    }

    /// <summary>
    /// An enclosed station tunnel section (see <see cref="StationBoxes"/>): gunmetal panels, ribs round the mouth,
    /// glowing strips down the walls and along the roof and floor, and hazard bands at each end. <paramref name="alarm"/>
    /// turns the strips red (a station in meltdown).
    /// </summary>
    public static MeshData StationSection(bool alarm)
    {
        var b = new MeshBuilder();
        Vector4 outer = Palette.Hex(0x3A3E48), inner = Palette.Hex(0x565C6A), innerDark = Palette.Hex(0x40454F);
        Vector4 rib = Palette.Hex(0x6E7684);
        Vector4 strip = alarm ? Palette.Glow(1f, 0.15f, 0.1f) : Palette.Glow(0.45f, 0.85f, 1f);
        Vector4 stripeA = Palette.Hex(0xE0B020), stripeB = Palette.Hex(0x202020);

        for (int i = 0; i < StationBoxes.Count; i++)
        {
            b.AddBox(StationBoxes[i].Min, StationBoxes[i].Max, (i & 1) == 0 ? inner : innerDark, outer);
        }

        // Ribs round the opening, part way along, that break up the walls.
        foreach (float z in new[] { -0.32f, 0f, 0.32f })
        {
            b.AddBox(new Vector3(-0.86f, -0.86f, z - 0.025f), new Vector3(-0.8f, 0.86f, z + 0.025f), rib);
            b.AddBox(new Vector3(0.8f, -0.86f, z - 0.025f), new Vector3(0.86f, 0.86f, z + 0.025f), rib);
            b.AddBox(new Vector3(-0.8f, 0.8f, z - 0.025f), new Vector3(0.8f, 0.86f, z + 0.025f), rib);
            b.AddBox(new Vector3(-0.8f, -0.86f, z - 0.025f), new Vector3(0.8f, -0.8f, z + 0.025f), rib);
        }

        // Light strips along the length.
        b.AddBox(new Vector3(-0.859f, 0.3f, -0.5f), new Vector3(-0.85f, 0.38f, 0.5f), strip);
        b.AddBox(new Vector3(0.85f, 0.3f, -0.5f), new Vector3(0.859f, 0.38f, 0.5f), strip);
        b.AddBox(new Vector3(-0.06f, 0.85f, -0.5f), new Vector3(0.06f, 0.859f, 0.5f), strip);
        b.AddBox(new Vector3(-0.5f, -0.859f, -0.5f), new Vector3(-0.42f, -0.85f, 0.5f), strip);
        b.AddBox(new Vector3(0.42f, -0.859f, -0.5f), new Vector3(0.5f, -0.85f, 0.5f), strip);

        // Hazard bands round each mouth.
        foreach (float z in new[] { -0.502f, 0.502f })
        {
            var n = new Vector3(0f, 0f, MathF.Sign(z));
            const int stripes = 10;
            for (int s = 0; s < stripes; s++)
            {
                Vector4 colour = (s & 1) == 0 ? stripeA : stripeB;
                float a = -0.86f + (1.72f * s / stripes), c = -0.86f + (1.72f * (s + 1) / stripes);
                b.AddQuadFacing(new Vector3(a, 0.86f, z), new Vector3(c, 0.86f, z), new Vector3(c, 0.95f, z), new Vector3(a, 0.95f, z), colour, n);
                b.AddQuadFacing(new Vector3(a, -0.95f, z), new Vector3(c, -0.95f, z), new Vector3(c, -0.86f, z), new Vector3(a, -0.86f, z), colour, n);
                b.AddQuadFacing(new Vector3(-0.95f, a, z), new Vector3(-0.86f, a, z), new Vector3(-0.86f, c, z), new Vector3(-0.95f, c, z), colour, n);
                b.AddQuadFacing(new Vector3(0.86f, a, z), new Vector3(0.95f, a, z), new Vector3(0.95f, c, z), new Vector3(0.86f, c, z), colour, n);
            }
        }

        return b.Build();
    }

    /// <summary>A lumpy, flattened octagonal mound of leaves (base at <paramref name="at"/>).</summary>
    private static void AddCrown(MeshBuilder b, Vector3 at, float radius, float height, int seed, Vector4[] greens)
    {
        const int around = 8;
        float[] rise = [0f, 0.45f, 0.85f];
        float[] reach = [0.75f, 1f, 0.55f];
        var points = new Vector3[rise.Length, around];
        for (int r = 0; r < rise.Length; r++)
        {
            for (int i = 0; i < around; i++)
            {
                float angle = (i + (r * 0.5f)) * MathF.Tau / around;
                float bump = 0.8f + (Bump(seed + (r * 13), i) * 0.4f);
                points[r, i] = at + new Vector3(MathF.Cos(angle) * radius * reach[r] * bump, rise[r] * height, MathF.Sin(angle) * radius * reach[r] * bump);
            }
        }

        Vector3 centre = at + new Vector3(0f, height * 0.4f, 0f);
        for (int r = 0; r < rise.Length - 1; r++)
        {
            for (int i = 0; i < around; i++)
            {
                int j = (i + 1) % around;
                Vector4 colour = greens[(i + r + seed) % greens.Length];
                b.AddTriangleFacing(points[r, i], points[r, j], points[r + 1, i], colour, points[r, i] - centre);
                b.AddTriangleFacing(points[r, j], points[r + 1, j], points[r + 1, i], colour, points[r, j] - centre);
            }
        }

        Vector3 top = at + new Vector3(0f, height, 0f);
        for (int i = 0; i < around; i++)
        {
            int j = (i + 1) % around;
            b.AddTriangleFacing(points[rise.Length - 1, i], points[rise.Length - 1, j], top, greens[(i + 1) % greens.Length], Vector3.UnitY);
        }
    }

    /// <summary>A flat double-sided fin (a buttress root, a branch).</summary>
    private static void AddFin(MeshBuilder b, Vector3 a, Vector3 c, Vector3 d, Vector4 colour)
    {
        Vector3 normal = Vector3.Cross(c - a, d - a);
        b.AddTriangleFacing(a, c, d, colour, normal);
        b.AddTriangleFacing(a, c, d, colour, -normal);
    }

    private static float Bump(int seed, int i)
    {
        uint h = unchecked(((uint)seed * 0x9E3779B1u) ^ ((uint)i * 0x85EBCA77u));
        h ^= h >> 15;
        h = unchecked(h * 0x2C1B3C6Du);
        h ^= h >> 12;
        return (h & 0xFFFF) / 65535f;
    }
}
