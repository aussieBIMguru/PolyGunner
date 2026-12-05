using System.Numerics;
using PolyGunner.Engine.Rendering;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// The carrier's launch bay for the scramble at the start of a run (<see cref="Scenes.LaunchScene"/>): a long hall seen
/// from inside, the blast doors at its far end, and the sky beyond them. Ships launch toward -Z; the floor is at y = 0.
/// </summary>
public static class HangarBayMeshes
{
    /// <summary>Half the bay's width.</summary>
    public const float HalfWidth = 16f;

    /// <summary>Height of the roof.</summary>
    public const float Height = 14f;

    /// <summary>Where the back wall stands (behind the ships at the start).</summary>
    public const float BackZ = 24f;

    /// <summary>Where the bay opens: the blast doors and the mouth (at -<see cref="Length"/>).</summary>
    public const float Length = 260f;

    /// <summary>Spacing between the hall's ribs.</summary>
    public const float RibSpacing = 16f;

    private static readonly Vector4 _floorA = Palette.Hex(0x3A3E46);
    private static readonly Vector4 _floorB = Palette.Hex(0x33363D);
    private static readonly Vector4 _lane = Palette.Hex(0x24262B);
    private static readonly Vector4 _paint = Palette.Hex(0xD8B030);
    private static readonly Vector4 _wallA = Palette.Hex(0x5A6070);
    private static readonly Vector4 _wallB = Palette.Hex(0x4C5160);
    private static readonly Vector4 _skirt = Palette.Hex(0x2A2D34);
    private static readonly Vector4 _rib = Palette.Hex(0x707888);
    private static readonly Vector4 _ribTop = Palette.Hex(0x8C94A4);
    private static readonly Vector4 _roof = Palette.Hex(0x1E2026);
    private static readonly Vector4 _stripeA = Palette.Hex(0xE0B020);
    private static readonly Vector4 _stripeB = Palette.Hex(0x202020);
    private static readonly Vector4 _crate = Palette.Hex(0x6A7A4A);
    private static readonly Vector4 _crateTop = Palette.Hex(0x86965E);
    private static readonly Vector4 _tank = Palette.Hex(0xA03028);

    /// <summary>The hall: floor with the launch lane and chevrons, walls, ribs, roof, lights, the back wall and the mouth's frame.</summary>
    public static MeshData Bay()
    {
        var b = new MeshBuilder();
        const float w = HalfWidth, h = Height, back = BackZ, front = -Length;
        Vector3 up = Vector3.UnitY;

        // Floor: big tiles, a dark launch lane down the middle with paint lines either side.
        const float tile = 8f;
        for (float z = back; z > front; z -= tile)
        {
            for (float x = -w; x < w; x += tile)
            {
                bool odd = (((int)MathF.Floor(x / tile) + (int)MathF.Floor(z / tile)) & 1) == 0;
                b.AddQuadFacing(new Vector3(x, 0f, z), new Vector3(x + tile, 0f, z), new Vector3(x + tile, 0f, z - tile), new Vector3(x, 0f, z - tile), odd ? _floorA : _floorB, up);
            }
        }

        b.AddQuadFacing(new Vector3(-3.2f, 0.02f, back), new Vector3(3.2f, 0.02f, back), new Vector3(3.2f, 0.02f, front), new Vector3(-3.2f, 0.02f, front), _lane, up);
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * 7.5f;
            b.AddQuadFacing(new Vector3(x - 0.25f, 0.03f, back), new Vector3(x + 0.25f, 0.03f, back), new Vector3(x + 0.25f, 0.03f, front), new Vector3(x - 0.25f, 0.03f, front), _paint, up);
        }

        // Glowing chevrons down the lane, pointing the way out.
        for (float z = 6f; z > front + 6f; z -= 10f)
        {
            Vector4 glow = Palette.Glow(1f, 0.7f, 0.15f);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 tip = new(0f, 0.04f, z - 1.6f), outer = new(side * 2.4f, 0.04f, z + 0.6f);
                Vector3 across = new(0f, 0f, 0.7f);
                b.AddQuadFacing(tip, outer, outer + across, tip + across, glow, up);
            }
        }

        // Walls: alternating panels over a dark skirting, a glowing strip along each.
        for (float z = back; z > front; z -= RibSpacing)
        {
            float z1 = MathF.Max(front, z - RibSpacing);
            bool odd = ((int)(z / RibSpacing) & 1) == 0;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * w;
                Vector3 inward = new(-side, 0f, 0f);
                b.AddQuadFacing(new Vector3(x, 0f, z), new Vector3(x, 0f, z1), new Vector3(x, 2f, z1), new Vector3(x, 2f, z), _skirt, inward);
                b.AddQuadFacing(new Vector3(x, 2f, z), new Vector3(x, 2f, z1), new Vector3(x, h, z1), new Vector3(x, h, z), odd ? _wallA : _wallB, inward);
                float xs = x - (side * 0.02f);
                b.AddQuadFacing(new Vector3(xs, 6.8f, z - 2f), new Vector3(xs, 6.8f, z1 + 2f), new Vector3(xs, 7.3f, z1 + 2f), new Vector3(xs, 7.3f, z - 2f),
                    Palette.Glow(0.35f, 0.85f, 1f), inward);
            }

            // Roof panel and a light strip across it.
            b.AddQuadFacing(new Vector3(-w, h, z), new Vector3(w, h, z), new Vector3(w, h, z1), new Vector3(-w, h, z1), _roof, -up);
            float zl = z - (RibSpacing * 0.5f);
            b.AddQuadFacing(new Vector3(-9f, h - 0.02f, zl + 0.4f), new Vector3(9f, h - 0.02f, zl + 0.4f), new Vector3(9f, h - 0.02f, zl - 0.4f),
                new Vector3(-9f, h - 0.02f, zl - 0.4f), Palette.Glow(1f, 0.97f, 0.88f), -up);
        }

        // Ribs: a pillar up each wall and a beam across the roof.
        for (float z = back - RibSpacing; z > front + 1f; z -= RibSpacing)
        {
            b.AddBox(new Vector3(-w, 0f, z - 0.8f), new Vector3(-w + 1.3f, h, z + 0.8f), _rib, _ribTop);
            b.AddBox(new Vector3(w - 1.3f, 0f, z - 0.8f), new Vector3(w, h, z + 0.8f), _rib, _ribTop);
            b.AddBox(new Vector3(-w, h - 1.3f, z - 0.8f), new Vector3(w, h, z + 0.8f), _rib, _ribTop);
        }

        // Kit along the walls: crate stacks and fuel tanks.
        for (int i = 0; i < 12; i++)
        {
            float z = back - 20f - (i * 19f);
            float side = (i & 1) == 0 ? -1f : 1f;
            float x = side * (w - 3.5f);
            if (i % 3 == 2)
            {
                b.AddBox(new Vector3(x - 1.4f, 0f, z - 3f), new Vector3(x + 1.4f, 2.8f, z + 3f), _tank, Palette.Hex(0xC04838));
            }
            else
            {
                b.AddBox(new Vector3(x - 1.5f, 0f, z - 1.5f), new Vector3(x + 1.5f, 3f, z + 1.5f), _crate, _crateTop);
                b.AddBox(new Vector3(x - 1.2f, 3f, z - 1.2f), new Vector3(x + 1.2f, 5.2f, z + 1.2f), _crate, _crateTop);
            }
        }

        // The back wall, with a big lit sign.
        Vector3 forward = -Vector3.UnitZ;
        b.AddQuadFacing(new Vector3(-w, 0f, back), new Vector3(w, 0f, back), new Vector3(w, h, back), new Vector3(-w, h, back), _wallB, forward);
        b.AddQuadFacing(new Vector3(-6f, 8f, back - 0.02f), new Vector3(6f, 8f, back - 0.02f), new Vector3(6f, 11f, back - 0.02f), new Vector3(-6f, 11f, back - 0.02f),
            Palette.Glow(0.9f, 0.25f, 0.15f), forward);

        // The mouth: a heavy frame striped with hazard paint on the inside face.
        b.AddBox(new Vector3(-w, 0f, front - 2f), new Vector3(-w + 2.2f, h, front + 2f), _rib, _ribTop);
        b.AddBox(new Vector3(w - 2.2f, 0f, front - 2f), new Vector3(w, h, front + 2f), _rib, _ribTop);
        b.AddBox(new Vector3(-w, h - 2.2f, front - 2f), new Vector3(w, h + 4f, front + 2f), _rib, _ribTop);
        const int stripes = 14;
        Vector3 inwardZ = Vector3.UnitZ;
        for (int s = 0; s < stripes; s++)
        {
            Vector4 colour = (s & 1) == 0 ? _stripeA : _stripeB;
            float y0 = h * s / stripes, y1 = h * (s + 1) / stripes;
            float zf = front + 2.02f;
            b.AddQuadFacing(new Vector3(-w, y0, zf), new Vector3(-w + 2.2f, y0, zf), new Vector3(-w + 2.2f, y1, zf), new Vector3(-w, y1, zf), colour, inwardZ);
            b.AddQuadFacing(new Vector3(w - 2.2f, y0, zf), new Vector3(w, y0, zf), new Vector3(w, y1, zf), new Vector3(w - 2.2f, y1, zf), colour, inwardZ);
            float x0 = -w + (2f * w * s / stripes), x1 = -w + (2f * w * (s + 1) / stripes);
            b.AddQuadFacing(new Vector3(x0, h - 2.2f, zf), new Vector3(x1, h - 2.2f, zf), new Vector3(x1, h, zf), new Vector3(x0, h, zf), colour, inwardZ);
        }

        return b.Build();
    }

    /// <summary>One leaf of the blast doors: the left half of the opening (mirror it for the right), facing the ships.</summary>
    public static MeshData DoorLeaf()
    {
        var b = new MeshBuilder();
        float halfOpen = HalfWidth - 2.2f, top = Height - 2.2f;
        b.AddBox(new Vector3(-halfOpen, 0f, -0.6f), new Vector3(0f, top, 0.6f), Palette.Hex(0x6A707E), Palette.Hex(0x80889A));
        Vector3 face = Vector3.UnitZ;
        for (int s = 0; s < 8; s++)
        {
            float y = 1.2f + (s * 1.3f);
            b.AddQuadFacing(new Vector3(-halfOpen + 0.6f, y, 0.62f), new Vector3(-0.6f, y, 0.62f), new Vector3(-0.6f, y + 0.25f, 0.62f),
                new Vector3(-halfOpen + 0.6f, y + 0.25f, 0.62f), Palette.Hex(0x4A505C), face);
        }

        // A chevron of hazard paint where the leaves meet.
        for (int s = 0; s < 6; s++)
        {
            float y0 = s * top / 6f, y1 = (s + 1) * top / 6f;
            b.AddQuadFacing(new Vector3(-1.2f, y0, 0.63f), new Vector3(0f, y0, 0.63f), new Vector3(0f, y1, 0.63f), new Vector3(-1.2f, y1, 0.63f),
                (s & 1) == 0 ? _stripeA : _stripeB, face);
        }

        return b.Build();
    }

    /// <summary>
    /// What's outside: a wall of sky in bands, deep blue at the top to a bright haze at the horizon, a green world
    /// below, and a few clouds. Facing the ships; all full-bright.
    /// </summary>
    public static MeshData Sky()
    {
        var b = new MeshBuilder();
        const float halfWidth = 140f;
        Vector3 face = Vector3.UnitZ;
        (float Y0, float Y1, Vector4 Colour)[] bands =
        [
            (-60f, -6f, Palette.Glow(0.25f, 0.5f, 0.28f)),
            (-6f, 0f, Palette.Glow(0.45f, 0.65f, 0.4f)),
            (0f, 4f, Palette.Glow(0.92f, 0.97f, 1f)),
            (4f, 14f, Palette.Glow(0.7f, 0.87f, 1f)),
            (14f, 30f, Palette.Glow(0.48f, 0.72f, 0.98f)),
            (30f, 90f, Palette.Glow(0.3f, 0.52f, 0.9f)),
        ];
        foreach ((float y0, float y1, Vector4 colour) in bands)
        {
            b.AddQuadFacing(new Vector3(-halfWidth, y0, 0f), new Vector3(halfWidth, y0, 0f), new Vector3(halfWidth, y1, 0f), new Vector3(-halfWidth, y1, 0f), colour, face);
        }

        Vector4 cloud = Palette.Glow(1f, 1f, 1f);
        (float X, float Y, float W)[] clouds = [(-40f, 9f, 26f), (22f, 12f, 34f), (60f, 7f, 18f), (-85f, 15f, 30f), (-10f, 20f, 16f)];
        foreach ((float x, float y, float width) in clouds)
        {
            b.AddQuadFacing(new Vector3(x - width, y, 0.5f), new Vector3(x + width, y, 0.5f), new Vector3(x + (width * 0.6f), y + 3f, 0.5f), new Vector3(x - (width * 0.7f), y + 2.5f, 0.5f), cloud, face);
        }

        return b.Build();
    }
}
