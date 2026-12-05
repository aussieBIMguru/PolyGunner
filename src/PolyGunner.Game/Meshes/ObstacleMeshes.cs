using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Meshes for the interactive obstacles. They're drawn lined up with the rail (local +X right, +Y up, the face toward
/// the player at +Z) and scaled by the obstacle's opening, so they're built round a unit opening (x, y = -1..1) with
/// walls out to <see cref="Obstacle.WallReach"/> times that, matching the collision exactly. Depth is in real units.
/// </summary>
public static partial class EnemyMeshes
{
    private const float GateDepth = 0.6f;

    /// <summary>Frames for the obstacle kinds, or null for any other kind.</summary>
    internal static MeshData[]? ObstacleFrames(EnemyKind kind) => kind switch
    {
        EnemyKind.ShootGate => [.. Enumerable.Range(0, ShootGate.DoorFrames).Select(i => GateFrame(i / (float)(ShootGate.DoorFrames - 1), cycling: false))],
        EnemyKind.CycleGate => [.. Enumerable.Range(0, ShootGate.DoorFrames).Select(i => GateFrame(i / (float)(ShootGate.DoorFrames - 1), cycling: true))],
        EnemyKind.HangarDoor => [.. Enumerable.Range(0, HangarDoor.DoorFrames).Select(i => HangarDoorFrame(i / (float)(HangarDoor.DoorFrames - 1)))],
        EnemyKind.Shutter =>
        [
            .. Enum.GetValues<ShutterArrow>().SelectMany(arrow =>
                Enumerable.Range(0, Shutter.OpenSteps).Select(i => ShutterFrame(arrow, i / (float)(Shutter.OpenSteps - 1)))),
        ],
        EnemyKind.LavaPlume => [LavaColumn(0), LavaColumn(1), LavaColumn(2), LavaVent(false), LavaVent(true)],
        EnemyKind.ObstacleLock => [LockFrame(0), LockFrame(1), LockFrame(2)],
        _ => null,
    };

    /// <summary>The walls round a unit opening, with a glowing hazard band round its edge so it reads at night.</summary>
    private static void AddWalls(MeshBuilder b, Vector4 wall, Vector4 wallTop, Vector4 band, Vector4 stripeA, Vector4 stripeB)
    {
        float reach = 1f + Obstacle.WallReach;
        float d = GateDepth;
        b.AddBox(new Vector3(-reach, -reach, -d), new Vector3(-1f, reach, d), wall, wallTop);
        b.AddBox(new Vector3(1f, -reach, -d), new Vector3(reach, reach, d), wall, wallTop);
        b.AddBox(new Vector3(-1f, 1f, -d), new Vector3(1f, reach, d), wall, wallTop);
        b.AddBox(new Vector3(-1f, -reach, -d), new Vector3(1f, -1f, d), wall, wallTop);

        // Hazard stripes round the opening on the player's side, and a lit band just inside them.
        const int stripes = 8;
        const float w = 0.12f;
        float z = d + 0.01f;
        for (int i = 0; i < stripes; i++)
        {
            float a = -1f - w + ((2f + (2f * w)) * i / stripes), c = -1f - w + ((2f + (2f * w)) * (i + 1) / stripes);
            Vector4 colour = (i & 1) == 0 ? stripeA : stripeB;
            b.AddQuadFacing(new Vector3(a, 1f, z), new Vector3(c, 1f, z), new Vector3(c, 1f + w, z), new Vector3(a, 1f + w, z), colour, Vector3.UnitZ);
            b.AddQuadFacing(new Vector3(a, -1f - w, z), new Vector3(c, -1f - w, z), new Vector3(c, -1f, z), new Vector3(a, -1f, z), colour, Vector3.UnitZ);
            b.AddQuadFacing(new Vector3(-1f - w, a, z), new Vector3(-1f, a, z), new Vector3(-1f, c, z), new Vector3(-1f - w, c, z), colour, Vector3.UnitZ);
            b.AddQuadFacing(new Vector3(1f, a, z), new Vector3(1f + w, a, z), new Vector3(1f + w, c, z), new Vector3(1f, c, z), colour, Vector3.UnitZ);
        }

        float g = 0.035f;
        b.AddBox(new Vector3(-1f - g, -1f, -d - 0.02f), new Vector3(-1f + g, 1f, d + 0.02f), band);
        b.AddBox(new Vector3(1f - g, -1f, -d - 0.02f), new Vector3(1f + g, 1f, d + 0.02f), band);
    }

    /// <summary>A gate with its two doors open by <paramref name="open"/> (0 shut, 1 tucked into the walls).</summary>
    public static MeshData GateFrame(float open, bool cycling)
    {
        var b = new MeshBuilder();
        Vector4 wall = Palette.Hex(0x5A606C), wallTop = Palette.Hex(0x7A808C);
        Vector4 door = cycling ? Palette.Hex(0xB07020) : Palette.Hex(0x4A6A9A);
        Vector4 doorEdge = cycling ? Palette.Hex(0xE0A030) : Palette.Hex(0x80A0D0);
        Vector4 seam = cycling ? Palette.Glow(1f, 0.7f, 0.15f) : Palette.Glow(0.4f, 0.8f, 1f);
        AddWalls(b, wall, wallTop, seam, Palette.Hex(0xE0B020), Palette.Hex(0x202020));

        float cover = 1f - open;
        if (cover > 0.01f)
        {
            const float d = 0.3f;
            foreach (float side in new[] { -1f, 1f })
            {
                float outer = side, inner = side - (side * cover);
                float x0 = MathF.Min(outer, inner), x1 = MathF.Max(outer, inner);
                b.AddBox(new Vector3(x0, -1f, -d), new Vector3(x1, 1f, d), door, doorEdge);

                // Ribs across the door, and a lit strip down its leading edge.
                for (int r = 0; r < 4; r++)
                {
                    float y = -0.75f + (r * 0.5f);
                    b.AddBox(new Vector3(x0, y - 0.04f, d), new Vector3(x1, y + 0.04f, d + 0.06f), doorEdge);
                }

                float edge = inner - (side * 0.03f);
                b.AddBox(new Vector3(MathF.Min(inner, edge), -1f, -d - 0.02f), new Vector3(MathF.Max(inner, edge), 1f, d + 0.02f), seam);
            }
        }

        return b.Build();
    }

    /// <summary>A hangar's door, rolled up by <paramref name="open"/>.</summary>
    public static MeshData HangarDoorFrame(float open)
    {
        var b = new MeshBuilder();
        AddWalls(b, Palette.Hex(0x4C5258), Palette.Hex(0x666C74), Palette.Glow(1f, 0.35f, 0.25f), Palette.Hex(0xD02020), Palette.Hex(0xE8E8E8));

        float bottom = -1f + (2f * open);
        if (bottom < 0.99f)
        {
            Vector4 slat = Palette.Hex(0x7A7468), slatDark = Palette.Hex(0x585248);
            int slats = 10;
            for (int i = 0; i < slats; i++)
            {
                float y0 = bottom + ((1f - bottom) * i / slats), y1 = bottom + ((1f - bottom) * (i + 1) / slats);
                b.AddBox(new Vector3(-1f, y0, -0.25f), new Vector3(1f, y1, 0.25f), (i & 1) == 0 ? slat : slatDark);
            }

            b.AddBox(new Vector3(-1f, bottom - 0.03f, -0.3f), new Vector3(1f, bottom + 0.03f, 0.3f), Palette.Glow(1f, 0.8f, 0.2f));
        }

        return b.Build();
    }

    /// <summary>A shutter panel slid by <paramref name="open"/> toward <paramref name="arrow"/>, with the arrow painted on it.</summary>
    public static MeshData ShutterFrame(ShutterArrow arrow, float open)
    {
        var b = new MeshBuilder();
        AddWalls(b, Palette.Hex(0x50565E), Palette.Hex(0x6C7280), Palette.Glow(0.3f, 1f, 0.6f), Palette.Hex(0x30C060), Palette.Hex(0x1A1A1A));

        float shift = Shutter.SlideShare * open * 2f;
        Vector2 offset = arrow switch
        {
            ShutterArrow.Up => new Vector2(0f, shift),
            ShutterArrow.Down => new Vector2(0f, -shift),
            ShutterArrow.Left => new Vector2(-shift, 0f),
            _ => new Vector2(shift, 0f),
        };

        // The panel moves as a whole; the part slid into the wall is hidden inside it.
        float x0 = MathF.Max(-1f, -1f + offset.X), x1 = MathF.Min(1f, 1f + offset.X);
        float y0 = MathF.Max(-1f, -1f + offset.Y), y1 = MathF.Min(1f, 1f + offset.Y);
        Vector4 panel = Palette.Hex(0x3E4A44), panelEdge = Palette.Hex(0x5E7A6A);
        const float d = 0.35f;
        b.AddBox(new Vector3(x0, y0, -d), new Vector3(x1, y1, d), panel, panelEdge);

        // A chevron arrow on the face (only the part still showing), glowing so it reads from far off.
        Vector4 glow = Palette.Glow(1f, 0.85f, 0.15f);
        Vector2 dir = arrow switch
        {
            ShutterArrow.Up => Vector2.UnitY,
            ShutterArrow.Down => -Vector2.UnitY,
            ShutterArrow.Left => -Vector2.UnitX,
            _ => Vector2.UnitX,
        };
        var across = new Vector2(-dir.Y, dir.X);
        Vector2 centre = offset;
        float z = d + 0.02f;
        Vector3 P(Vector2 p) => new(Math.Clamp(p.X, x0, x1), Math.Clamp(p.Y, y0, y1), z);

        // Shaft and head.
        Vector2 s0 = centre - (dir * 0.55f), s1 = centre + (dir * 0.1f);
        b.AddQuadFacing(P(s0 - (across * 0.14f)), P(s0 + (across * 0.14f)), P(s1 + (across * 0.14f)), P(s1 - (across * 0.14f)), glow, Vector3.UnitZ);
        b.AddTriangleFacing(P(s1 - (across * 0.42f)), P(s1 + (across * 0.42f)), P(centre + (dir * 0.6f)), glow, Vector3.UnitZ);

        return b.Build();
    }

    /// <summary>A unit lava column (radius 1, height 1, base at y = 0), its faces flickering with <paramref name="frame"/>.</summary>
    public static MeshData LavaColumn(int frame)
    {
        var b = new MeshBuilder();
        Vector4[] colours = [Palette.Glow(1f, 0.45f, 0.08f), Palette.Glow(1f, 0.75f, 0.2f), Palette.Glow(0.95f, 0.3f, 0.05f)];
        const int sides = 7;
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * MathF.Tau / sides, a1 = (i + 1) * MathF.Tau / sides;
            float wobble = 0.85f + (0.15f * MathF.Sin((i * 2.3f) + frame));
            var p0 = new Vector3(MathF.Cos(a0), 0f, MathF.Sin(a0));
            var p1 = new Vector3(MathF.Cos(a1), 0f, MathF.Sin(a1));
            Vector3 top0 = (p0 * wobble * 0.7f) + Vector3.UnitY, top1 = (p1 * wobble * 0.7f) + Vector3.UnitY;
            Vector4 colour = colours[(i + frame) % colours.Length];
            Vector3 outward = (p0 + p1) * 0.5f;
            b.AddQuadFacing(p0, p1, top1, top0, colour, outward);
            b.AddTriangleFacing(top0, top1, Vector3.UnitY * 1.08f, colours[(i + frame + 1) % colours.Length], Vector3.UnitY + outward);
        }

        return b.Build();
    }

    /// <summary>A vent in the ground (radius 1, about 0.4 tall), its throat glowing brighter while it's about to blow.</summary>
    public static MeshData LavaVent(bool warning)
    {
        var b = new MeshBuilder();
        Vector4 rock = Palette.Hex(0x3A2A24), rockTop = Palette.Hex(0x5A4034);
        Vector4 throat = warning ? Palette.Glow(1f, 0.85f, 0.3f) : Palette.Glow(0.9f, 0.3f, 0.05f);
        const int sides = 8;
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * MathF.Tau / sides, a1 = (i + 1) * MathF.Tau / sides;
            var o0 = new Vector3(MathF.Cos(a0) * 1.4f, 0f, MathF.Sin(a0) * 1.4f);
            var o1 = new Vector3(MathF.Cos(a1) * 1.4f, 0f, MathF.Sin(a1) * 1.4f);
            var i0 = new Vector3(MathF.Cos(a0) * 0.7f, 0.4f, MathF.Sin(a0) * 0.7f);
            var i1 = new Vector3(MathF.Cos(a1) * 0.7f, 0.4f, MathF.Sin(a1) * 0.7f);
            b.AddQuadFacing(o0, o1, i1, i0, (i & 1) == 0 ? rock : rockTop, ((o0 + o1) * 0.5f) + Vector3.UnitY);
            b.AddTriangleFacing(i0, i1, new Vector3(0f, 0.15f, 0f), throat, Vector3.UnitY);
        }

        return b.Build();
    }

    /// <summary>A gate lock: a glowing red disc in an armoured ring. Frame 0/1 pulse, 2 dark.</summary>
    public static MeshData LockFrame(int frame)
    {
        var b = new MeshBuilder();
        Vector4 ring = Palette.Hex(0x30343C);
        Vector4 core = frame switch
        {
            0 => Palette.Glow(1f, 0.25f, 0.15f),
            1 => Palette.Glow(1f, 0.6f, 0.4f),
            _ => Palette.Hex(0x401010),
        };
        AddOctahedron(b, Vector3.Zero, new Vector3(1.8f, 1.8f, 0.5f), ring, ring);
        AddOctahedron(b, new Vector3(0f, 0f, 0.25f), new Vector3(1.15f, 1.15f, 0.45f), core, core);
        return b.Build();
    }
}
