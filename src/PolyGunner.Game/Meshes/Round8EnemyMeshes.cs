using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Meshes for the Round 8 hazards and enemies: telegraphs, thrown props, black holes, derelicts, comets, fire rings,
/// lava waves, and the canopy lurker, jump mine, fish ship, whale, shark, firebird, lava leaper, drone and reactor.
/// Like the other enemies they face -Z (toward the player, or along their flight).
/// </summary>
public static partial class EnemyMeshes
{
    /// <summary>The frames for a Round 8 kind, or null if it isn't one.</summary>
    private static MeshData[]? Round8EnemyFrames(EnemyKind kind) => kind switch
    {
        EnemyKind.Telegraph => [TelegraphRect(0), TelegraphRect(1), TelegraphRect(2), TelegraphDisc(0), TelegraphDisc(1), TelegraphDisc(2), TelegraphLine(0), TelegraphLine(1), TelegraphLine(2)],
        EnemyKind.Prop8 => [.. Enum.GetValues<PropLook>().Select(PropMesh)],
        EnemyKind.CanopyLurker => [CanopyLurker(false), CanopyLurker(true)],
        EnemyKind.JumpMine => [JumpMine(false, false), JumpMine(false, true), JumpMine(true, false), JumpMine(true, true)],
        EnemyKind.FishShip => [FishShip(-0.4f), FishShip(0f), FishShip(0.4f)],
        EnemyKind.SpaceWhale => [SpaceWhale(-0.25f), SpaceWhale(0f), SpaceWhale(0.25f)],
        EnemyKind.SpaceShark => [SpaceShark(false), SpaceShark(true)],
        EnemyKind.BlackHole => [BlackHole(0), BlackHole(1)],
        EnemyKind.Derelict => [Derelict(0), Derelict(1)],
        EnemyKind.Comet => [Comet()],
        EnemyKind.FireRing => [FireRing(0), FireRing(1)],
        EnemyKind.LavaWave => [LavaWave(0), LavaWave(1)],
        EnemyKind.Firebird => [.. Enumerable.Range(0, Enemies.Firebird.FlapFrames).Select(Firebird)],
        EnemyKind.LavaLeaper => [LavaLeaper()],
        EnemyKind.Reactor => [Reactor(false), Reactor(true)],
        EnemyKind.Drone => [Drone(false), Drone(true)],
        _ => Round8BossFrames(kind),
    };

    // ---- Shared shapes -------------------------------------------------------------------------------------

    /// <summary>A flat ring (annulus) in the XY plane, seen from both sides.</summary>
    private static void AddRing(MeshBuilder b, Vector3 centre, float inner, float outer, int segments, Vector4 a, Vector4 c, float z = 0f)
    {
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * MathF.Tau / segments, a1 = (i + 1) * MathF.Tau / segments;
            Vector3 i0 = centre + new Vector3(MathF.Cos(a0) * inner, MathF.Sin(a0) * inner, z);
            Vector3 i1 = centre + new Vector3(MathF.Cos(a1) * inner, MathF.Sin(a1) * inner, z);
            Vector3 o0 = centre + new Vector3(MathF.Cos(a0) * outer, MathF.Sin(a0) * outer, z);
            Vector3 o1 = centre + new Vector3(MathF.Cos(a1) * outer, MathF.Sin(a1) * outer, z);
            Vector4 colour = (i & 1) == 0 ? a : c;
            b.AddQuadFacing(i0, o0, o1, i1, colour, -Vector3.UnitZ);
            b.AddQuadFacing(i0, o0, o1, i1, colour, Vector3.UnitZ);
        }
    }

    /// <summary>A faceted ball: latitude bands of quads, alternating colours.</summary>
    private static void AddBall(MeshBuilder b, Vector3 centre, Vector3 radii, Vector4 a, Vector4 c, int bands = 4, int segments = 8)
    {
        for (int r = 0; r < bands; r++)
        {
            float p0 = -MathF.PI / 2f + (r * MathF.PI / bands), p1 = -MathF.PI / 2f + ((r + 1) * MathF.PI / bands);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * MathF.Tau / segments, a1 = (i + 1) * MathF.Tau / segments;
                Vector3 P(float p, float t) => centre + new Vector3(MathF.Cos(p) * MathF.Cos(t) * radii.X, MathF.Sin(p) * radii.Y, MathF.Cos(p) * MathF.Sin(t) * radii.Z);
                Vector3 q00 = P(p0, a0), q01 = P(p0, a1), q10 = P(p1, a0), q11 = P(p1, a1);
                Vector3 outward = ((q00 + q11) * 0.5f) - centre;
                b.AddQuadFacing(q00, q01, q11, q10, ((r + i) & 1) == 0 ? a : c, outward);
            }
        }
    }

    /// <summary>A flat, double-sided rectangle in the XY plane.</summary>
    private static void AddPanel(MeshBuilder b, float x0, float y0, float x1, float y1, float z, Vector4 colour)
    {
        b.AddQuadFacing(new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), colour, -Vector3.UnitZ);
        b.AddQuadFacing(new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), colour, Vector3.UnitZ);
    }

    // ---- Telegraphs ------------------------------------------------------------------------------------------

    private static Vector4 TelegraphEdge(int state) => state == 0 ? Palette.Glow(0.42f, 0.1f, 0.07f) : Palette.Glow(0.95f, 0.32f, 0.16f);

    /// <summary>
    /// A warning rectangle spanning ±0.5 (scaled to its area): just its four corners marked (0 dim, 1 bright), or (2) a
    /// blast striking across it: bands of fire with gaps to see through.
    /// </summary>
    public static MeshData TelegraphRect(int state)
    {
        var b = new MeshBuilder();
        if (state < 2)
        {
            Vector4 edge = TelegraphEdge(state);
            const float arm = 0.14f, ex = 0.01f, ey = 0.025f;
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sy in new[] { -1f, 1f })
                {
                    float x = sx * 0.5f, y = sy * 0.5f;
                    AddPanel(b, MathF.Min(x, x - (sx * arm)), MathF.Min(y, y - (sy * ey)), MathF.Max(x, x - (sx * arm)), MathF.Max(y, y - (sy * ey)), 0f, edge);
                    AddPanel(b, MathF.Min(x, x - (sx * ex)), MathF.Min(y, y - (sy * arm * 1.4f)), MathF.Max(x, x - (sx * ex)), MathF.Max(y, y - (sy * arm * 1.4f)), 0f, edge);
                }
            }
        }
        else
        {
            Vector4 fill = Palette.Glow(1f, 0.45f, 0.12f);
            for (int i = 0; i < 5; i++)
            {
                float y0 = -0.42f + (i * 0.18f);
                AddPanel(b, -0.5f, y0, 0.5f, y0 + 0.09f, 0f, fill);
            }
        }

        return b.Build();
    }

    /// <summary>A warning disc of radius 1: a thin ring (0 dim, 1 bright), or (2) a blast striking through it.</summary>
    public static MeshData TelegraphDisc(int state)
    {
        var b = new MeshBuilder();
        if (state < 2)
        {
            AddRing(b, Vector3.Zero, 0.94f, 1f, 24, TelegraphEdge(state), TelegraphEdge(state));
        }
        else
        {
            AddRing(b, Vector3.Zero, 0.9f, 1f, 24, Palette.Glow(1f, 0.85f, 0.4f), Palette.Glow(1f, 0.85f, 0.4f));
            AddRing(b, Vector3.Zero, 0.55f, 0.75f, 16, Palette.Glow(1f, 0.5f, 0.15f), Palette.Glow(1f, 0.35f, 0.1f));
            AddRing(b, Vector3.Zero, 0f, 0.35f, 12, Palette.Glow(1f, 0.95f, 0.7f), Palette.Glow(1f, 0.8f, 0.4f));
        }

        return b.Build();
    }

    /// <summary>
    /// A warning band spanning ±0.5 (scaled to its length and thickness): one thin dashed line down its middle (0 dim,
    /// 1 bright), or (2) a beam firing along it: a white-hot core in an orange sheath.
    /// </summary>
    public static MeshData TelegraphLine(int state)
    {
        var b = new MeshBuilder();
        if (state < 2)
        {
            Vector4 edge = TelegraphEdge(state);
            for (int i = 0; i < 20; i++)
            {
                float x0 = -0.49f + (i * 0.05f);
                AddPanel(b, x0, -0.04f, x0 + 0.022f, 0.04f, 0f, edge);
            }
        }
        else
        {
            AddPanel(b, -0.5f, -0.42f, 0.5f, 0.42f, 0.02f, Palette.Glow(1f, 0.4f, 0.1f));
            AddPanel(b, -0.5f, -0.16f, 0.5f, 0.16f, 0f, Palette.Glow(1f, 0.95f, 0.75f));
        }

        return b.Build();
    }

    // ---- Flying props -----------------------------------------------------------------------------------------

    /// <summary>The mesh for a flying prop's look.</summary>
    public static MeshData PropMesh(PropLook look) => look switch
    {
        PropLook.Tree => ThrownTree(),
        PropLook.Nautiloid => Nautiloid(),
        PropLook.CometRock => Comet(),
        PropLook.GroundMarker => GroundMarker(),
        PropLook.Beam => Beam(),
        PropLook.LeafBurst => LeafBurst(),
        PropLook.LavaSplash => LavaSplash(),
        PropLook.Chain => Chain(),
        PropLook.WaterWall => WaterWall(),
        PropLook.Vine => Vine(),
        PropLook.IceShard => IceShard(),
        PropLook.IceWall => IceWall(),
        _ => Comet(),
    };

    /// <summary>A whole tree, roots and all, 30 long, centred, trunk along Y, crown at the top.</summary>
    private static MeshData ThrownTree()
    {
        var b = new MeshBuilder();
        Vector4 bark = Palette.Hex(0x8A7A62), barkDark = Palette.Hex(0x5A4C3C);
        AddBar(b, new Vector3(0f, -15f, 0f), new Vector3(0f, 6f, 0f), 0.9f, 0.9f, bark);
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathF.Tau / 4f;
            AddSpike(b, new Vector3(0f, -14f, 0f), new Vector3(MathF.Cos(a) * 3f, -17f, MathF.Sin(a) * 3f), 0.4f, barkDark, bark);
        }

        Vector4 g0 = Palette.Hex(0x1E5426), g1 = Palette.Hex(0x2E7036);
        AddBall(b, new Vector3(0f, 9f, 0f), new Vector3(6f, 5f, 6f), g0, g1, 4, 8);
        AddBall(b, new Vector3(2f, 12.5f, 0f), new Vector3(3.5f, 3f, 3.5f), g1, g0, 3, 6);
        return b.Build();
    }

    /// <summary>A nautiloid missile: a coiled shell with a glowing mouth and tentacle fins, about 2 across.</summary>
    private static MeshData Nautiloid()
    {
        var b = new MeshBuilder();
        Vector4 shellA = Palette.Hex(0xD8C8A0), shellB = Palette.Hex(0xA08860), mouth = Palette.Glow(0.4f, 1f, 0.7f);
        for (int i = 0; i < 10; i++)
        {
            float a = i * 0.7f;
            float r = 0.25f + (i * 0.09f);
            var at = new Vector3(MathF.Cos(a) * r * 0.8f, MathF.Sin(a) * r * 0.8f, 0f);
            AddOctahedron(b, at, new Vector3(r, r, r * 0.8f), (i & 1) == 0 ? shellA : shellB, shellB);
        }

        AddRing(b, new Vector3(0.6f, -0.4f, 0f), 0f, 0.5f, 8, mouth, mouth, -0.5f);
        for (int i = 0; i < 4; i++)
        {
            AddSpike(b, new Vector3(0.5f, -0.5f, -0.3f), new Vector3(0.3f + (i * 0.25f), -1.6f, -0.8f), 0.12f, shellB, mouth);
        }

        return b.Build();
    }

    /// <summary>A comet: a craggy glowing rock trailing fiery spikes.</summary>
    private static MeshData Comet()
    {
        var b = new MeshBuilder();
        AddOctahedron(b, Vector3.Zero, new Vector3(1.4f, 1.2f, 1.3f), Palette.Hex(0x5A4A40), Palette.Hex(0x3A302A));
        AddOctahedron(b, new Vector3(0.4f, 0.3f, -0.3f), new Vector3(0.9f), Palette.Hex(0x6A5A4E), Palette.Glow(1f, 0.55f, 0.2f));
        for (int i = 0; i < 6; i++)
        {
            float a = i * MathF.Tau / 6f;
            AddSpike(b, new Vector3(MathF.Cos(a) * 0.6f, 0.5f + (MathF.Sin(a) * 0.6f), 0.6f),
                new Vector3(MathF.Cos(a) * 1.2f, 4f + (i % 2), 3f + (i % 3)), 0.4f, Palette.Glow(1f, 0.6f, 0.2f), Palette.Glow(1f, 0.85f, 0.4f));
        }

        return b.Build();
    }

    /// <summary>A landing-spot marker: a flat red ring on the ground (radius 1, scaled).</summary>
    private static MeshData GroundMarker()
    {
        var b = new MeshBuilder();
        Vector4 a = Palette.Glow(1f, 0.25f, 0.15f), c = Palette.Glow(1f, 0.6f, 0.2f);
        for (int i = 0; i < 20; i++)
        {
            float a0 = i * MathF.Tau / 20f, a1 = (i + 1) * MathF.Tau / 20f;
            foreach ((float inner, float outer) in new[] { (0.85f, 1f), (0.3f, 0.4f) })
            {
                var i0 = new Vector3(MathF.Cos(a0) * inner, 0f, MathF.Sin(a0) * inner);
                var i1 = new Vector3(MathF.Cos(a1) * inner, 0f, MathF.Sin(a1) * inner);
                var o0 = new Vector3(MathF.Cos(a0) * outer, 0f, MathF.Sin(a0) * outer);
                var o1 = new Vector3(MathF.Cos(a1) * outer, 0f, MathF.Sin(a1) * outer);
                b.AddQuadFacing(i0, o0, o1, i1, (i & 1) == 0 ? a : c, Vector3.UnitY);
            }
        }

        return b.Build();
    }

    /// <summary>A glowing trail along +Z from 0 to 1 (scaled to its length).</summary>
    private static MeshData Beam()
    {
        var b = new MeshBuilder();
        for (int i = 0; i < 8; i++)
        {
            float z0 = i / 8f, z1 = z0 + 0.09f;
            b.AddBox(new Vector3(-0.5f, -0.5f, z0), new Vector3(0.5f, 0.5f, z1), (i & 1) == 0 ? Palette.Glow(1f, 0.55f, 0.2f) : Palette.Glow(1f, 0.3f, 0.1f));
        }

        return b.Build();
    }

    /// <summary>A burst of leaves and twigs.</summary>
    private static MeshData LeafBurst()
    {
        var b = new MeshBuilder();
        Vector4[] greens = [Palette.Hex(0x2A7034), Palette.Hex(0x3A8A3A), Palette.Hex(0x4AA040), Palette.Hex(0x1E5A2A)];
        for (int i = 0; i < 14; i++)
        {
            float a = i * 2.4f, e = ((i * 37) % 11 / 11f) - 0.3f;
            var dir = new Vector3(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e) + 0.4f, MathF.Sin(a) * MathF.Cos(e));
            Vector3 at = dir * (0.4f + ((i % 3) * 0.3f));
            AddPlate(b, at, at + new Vector3(0.35f, 0.1f, 0f), at + new Vector3(0.1f, 0.4f, 0.15f), greens[i % 4], greens[(i + 1) % 4]);
        }

        return b.Build();
    }

    /// <summary>A splash of lava: glowing spikes up and out.</summary>
    private static MeshData LavaSplash()
    {
        var b = new MeshBuilder();
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.Tau / 8f;
            AddSpike(b, Vector3.Zero, new Vector3(MathF.Cos(a) * 0.9f, 1.4f + ((i % 3) * 0.5f), MathF.Sin(a) * 0.9f), 0.25f,
                Palette.Glow(1f, 0.5f, 0.1f), Palette.Glow(1f, 0.85f, 0.3f));
        }

        AddOctahedron(b, new Vector3(0f, 0.3f, 0f), new Vector3(0.6f, 0.4f, 0.6f), Palette.Glow(1f, 0.45f, 0.1f), Palette.Glow(1f, 0.7f, 0.2f));
        return b.Build();
    }

    /// <summary>A short length of chain.</summary>
    private static MeshData Chain()
    {
        var b = new MeshBuilder();
        for (int i = 0; i < 4; i++)
        {
            AddRing(b, new Vector3(0f, i * 0.8f, 0f), 0.2f, 0.4f, 6, Palette.Hex(0x6E7684), Palette.Hex(0x4A505A));
        }

        return b.Build();
    }

    /// <summary>A crashing wall of water spanning ±1 (scaled), with foam along its top.</summary>
    private static MeshData WaterWall()
    {
        var b = new MeshBuilder();
        for (int i = 0; i < 6; i++)
        {
            float y0 = -1f + (i / 3f), y1 = y0 + (1f / 3f);
            AddPanel(b, -1f, y0, 1f, y1, (i & 1) * 0.05f, (i & 1) == 0 ? Palette.Hex(0x2470A8) : Palette.Hex(0x3A88C0));
        }

        for (int i = 0; i < 8; i++)
        {
            float x = -0.875f + (i * 0.25f);
            AddSpike(b, new Vector3(x, 0.95f, 0f), new Vector3(x + 0.1f, 1.15f, -0.1f), 0.08f, Palette.Glow(0.9f, 0.97f, 1f), Palette.Hex(0xE8F4FF));
        }

        return b.Build();
    }

    /// <summary>A thorny vine along Y (±1, scaled), with leaves.</summary>
    private static MeshData Vine()
    {
        var b = new MeshBuilder();
        Vector4 stem = Palette.Hex(0x3A6A2A), leaf = Palette.Hex(0x4AA040);
        AddBar(b, new Vector3(0f, -1f, 0f), new Vector3(0f, 1f, 0f), 0.5f, 0.5f, stem);
        for (int i = 0; i < 6; i++)
        {
            float y = -0.85f + (i * 0.33f), s = (i & 1) == 0 ? 1f : -1f;
            AddPlate(b, new Vector3(0f, y, 0f), new Vector3(s * 1.6f, y + 0.05f, 0f), new Vector3(s * 0.8f, y + 0.12f, -0.2f), leaf, stem);
            AddSpike(b, new Vector3(0f, y + 0.1f, 0f), new Vector3(-s * 1.2f, y + 0.14f, 0f), 0.2f, Palette.Hex(0x6A4A2A), stem);
        }

        return b.Build();
    }

    /// <summary>A long ice crystal along Y (±4).</summary>
    private static MeshData IceShard()
    {
        var b = new MeshBuilder();
        Vector4 a = Palette.Hex(0xC8E8FF), c = Palette.Glow(0.6f, 0.85f, 1f);
        AddSpike(b, Vector3.Zero, new Vector3(0f, 4f, 0f), 0.8f, a, c);
        AddSpike(b, Vector3.Zero, new Vector3(0f, -4f, 0f), 0.8f, c, a);
        AddSpike(b, new Vector3(0f, 1f, 0f), new Vector3(0.7f, 2.4f, 0f), 0.3f, a, c);
        return b.Build();
    }

    /// <summary>A wall of ice blocks spanning ±1 (scaled), jagged along its edge.</summary>
    private static MeshData IceWall()
    {
        var b = new MeshBuilder();
        Vector4[] ice = [Palette.Hex(0xC8E8FF), Palette.Hex(0xA8D0F0), Palette.Hex(0xE0F4FF)];
        for (int i = 0; i < 8; i++)
        {
            float x0 = -1f + (i * 0.25f);
            b.AddBox(new Vector3(x0, -1f, -0.3f), new Vector3(x0 + 0.25f, 1f - ((i % 3) * 0.12f), 0.3f), ice[i % 3], ice[(i + 1) % 3]);
            AddSpike(b, new Vector3(x0 + 0.125f, -1f, 0f), new Vector3(x0 + 0.125f, -1.3f, 0f), 0.1f, Palette.Glow(0.7f, 0.9f, 1f), ice[0]);
        }

        return b.Build();
    }

    // ---- Hazards ----------------------------------------------------------------------------------------------

    /// <summary>A black hole: a knot of darkness, a purple accretion ring and a glowing rim (radius about 2.4).</summary>
    private static MeshData BlackHole(int frame)
    {
        var b = new MeshBuilder();
        AddBall(b, Vector3.Zero, new Vector3(2.2f), Palette.Hex(0x050308), Palette.Hex(0x0A0610), 4, 10);
        Vector4 a = frame == 0 ? Palette.Glow(0.6f, 0.2f, 1f) : Palette.Glow(0.9f, 0.4f, 1f);
        Vector4 c = frame == 0 ? Palette.Glow(0.9f, 0.4f, 1f) : Palette.Glow(0.5f, 0.15f, 0.9f);
        AddRing(b, Vector3.Zero, 2.6f, 4.6f, 16, a, c);
        AddRing(b, Vector3.Zero, 5f, 5.4f, 20, Palette.Glow(0.4f, 0.1f, 0.7f), Palette.Glow(0.2f, 0.05f, 0.4f));
        return b.Build();
    }

    /// <summary>A derelict hulk (±5 × ±2.6 × ±9 at scale 1): a gutted hull, torn open, with a few red lights still on.</summary>
    private static MeshData Derelict(int look)
    {
        var b = new MeshBuilder();
        Vector4 hull = look == 0 ? Palette.Hex(0x4A4E58) : Palette.Hex(0x5A5048), hullDark = Palette.Hex(0x2E3038), rust = Palette.Hex(0x7A4A30);
        b.AddBox(new Vector3(-4.6f, -2.4f, -9f), new Vector3(4.6f, 1.2f, 2f), hull, hullDark);
        b.AddBox(new Vector3(-3.6f, -2f, 2f), new Vector3(1.5f, 2.4f, 8.5f), hullDark, rust);
        b.AddBox(new Vector3(-1.5f, 1.2f, -6f), new Vector3(1.5f, 2.6f, -2f), hull, rust);
        AddSpike(b, new Vector3(4.6f, 0f, 3f), new Vector3(5f, -1.5f, 8f), 0.8f, rust, hullDark);
        AddSpike(b, new Vector3(-4.6f, -1f, -8f), new Vector3(-5f, 1.5f, -9.2f), 0.6f, hullDark, rust);
        for (int i = 0; i < 4; i++)
        {
            b.AddBox(new Vector3(-4.7f, -0.6f + (i * 0.4f), -7f + (i * 3f)), new Vector3(-4.6f, -0.3f + (i * 0.4f), -6.4f + (i * 3f)), Palette.Glow(1f, 0.2f, 0.15f));
        }

        return b.Build();
    }

    /// <summary>A ring of fire (radius 5.5): flame tongues round a glowing rim.</summary>
    private static MeshData FireRing(int frame)
    {
        var b = new MeshBuilder();
        AddRing(b, Vector3.Zero, FireRingInner, FireRingOuter, 20, Palette.Glow(1f, 0.45f, 0.1f), Palette.Glow(1f, 0.7f, 0.2f));
        for (int i = 0; i < 14; i++)
        {
            float a = (i + (frame * 0.5f)) * MathF.Tau / 14f;
            var dir = new Vector3(MathF.Cos(a), MathF.Sin(a), 0f);
            AddSpike(b, dir * Enemies.FireRing.RingRadius, dir * (Enemies.FireRing.RingRadius + 1.6f + ((i + frame) % 3 * 0.4f)), 0.35f,
                Palette.Glow(1f, 0.55f, 0.15f), Palette.Glow(1f, 0.85f, 0.35f));
        }

        return b.Build();
    }

    private const float FireRingInner = Enemies.FireRing.RingRadius - Enemies.FireRing.RimHalf, FireRingOuter = Enemies.FireRing.RingRadius + Enemies.FireRing.RimHalf;

    /// <summary>A wall of lava across a half (x ±6, rising from the ground to 7.5), its crest curling and spitting.</summary>
    private static MeshData LavaWave(int frame)
    {
        var b = new MeshBuilder();
        for (int i = 0; i < 6; i++)
        {
            float x0 = -6f + (i * 2f);
            float top = Enemies.LavaWave.Height - (((i + frame) % 3) * 0.5f);
            b.AddBox(new Vector3(x0, 0f, -0.6f), new Vector3(x0 + 2f, top, 0.6f), (i & 1) == 0 ? Palette.Glow(1f, 0.45f, 0.08f) : Palette.Glow(0.9f, 0.3f, 0.05f),
                Palette.Glow(1f, 0.8f, 0.3f));
            AddSpike(b, new Vector3(x0 + 1f, top, -0.3f), new Vector3(x0 + 1f + (frame * 0.3f), top + 1.2f, -1.4f), 0.5f, Palette.Glow(1f, 0.7f, 0.2f), Palette.Glow(1f, 0.9f, 0.5f));
        }

        return b.Build();
    }

    // ---- Enemies ----------------------------------------------------------------------------------------------

    /// <summary>A jungle raider: a camouflage-green delta with leafy fins and a glowing amber canopy.</summary>
    private static MeshData CanopyLurker(bool flicker)
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0x4A6A30), dark = Palette.Hex(0x2E4420), brown = Palette.Hex(0x6A5030);
        AddOrientedBox(b, new Vector3(0f, 0f, 0.2f), new Vector3(0.7f, 0f, 0f), new Vector3(0f, 0.45f, 0f), new Vector3(0f, 0f, 1.6f), body, brown);
        AddPlate(b, new Vector3(0f, 0f, -1.4f), new Vector3(2.4f, -0.1f, 1.2f), new Vector3(0.6f, 0f, 1.4f), body, dark);
        AddPlate(b, new Vector3(0f, 0f, -1.4f), new Vector3(-2.4f, -0.1f, 1.2f), new Vector3(-0.6f, 0f, 1.4f), body, dark);
        AddPlate(b, new Vector3(0f, 0.4f, 0.6f), new Vector3(0f, 1.3f, 1.6f), new Vector3(0f, 0.4f, 1.7f), brown, dark);
        AddOctahedron(b, new Vector3(0f, 0.45f, -0.6f), new Vector3(0.35f, 0.25f, 0.6f), Palette.Glow(1f, 0.7f, 0.2f), Palette.Glow(0.8f, 0.5f, 0.1f));
        b.AddBox(new Vector3(-0.4f, -0.2f, 1.7f), new Vector3(0.4f, 0.2f, 1.9f), flicker ? Palette.Glow(1f, 0.6f, 0.2f) : Palette.Glow(1f, 0.35f, 0.1f));
        return b.Build();
    }

    /// <summary>A jump mine: lurking, a rustle of leaves with a red light; jumping, a spiked ball.</summary>
    private static MeshData JumpMine(bool jumping, bool lit)
    {
        var b = new MeshBuilder();
        Vector4 light = lit ? Palette.Glow(1f, 0.15f, 0.1f) : Palette.Hex(0x601010);
        if (!jumping)
        {
            // Half buried in moon dust: a grey mound, the mine's spiked crown just showing, its light blinking.
            Vector4 d0 = Palette.Hex(0x6E6E72), d1 = Palette.Hex(0x8C8C90);
            for (int i = 0; i < 6; i++)
            {
                float a = i * MathF.Tau / 6f;
                AddPlate(b, new Vector3(0f, 0.35f, 0f), new Vector3(MathF.Cos(a) * 1.8f, 0f, MathF.Sin(a) * 1.8f), new Vector3(MathF.Cos(a + 1.05f) * 1.8f, 0f, MathF.Sin(a + 1.05f) * 1.8f), d0, d1);
            }

            for (int i = 0; i < 4; i++)
            {
                float a = (i * MathF.Tau / 4f) + 0.4f;
                AddSpike(b, new Vector3(MathF.Cos(a) * 0.4f, 0.4f, MathF.Sin(a) * 0.4f), new Vector3(MathF.Cos(a) * 0.8f, 1f, MathF.Sin(a) * 0.8f), 0.12f, Palette.Hex(0x8A8E96), Palette.Hex(0x5A5E66));
            }

            AddOctahedron(b, new Vector3(0f, 0.75f, 0f), new Vector3(0.32f), light, light);
            return b.Build();
        }

        AddBall(b, Vector3.Zero, new Vector3(0.9f), Palette.Hex(0x3A3E48), Palette.Hex(0x2A2E36), 3, 6);
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.Tau / 8f;
            AddSpike(b, new Vector3(MathF.Cos(a) * 0.7f, MathF.Sin(a) * 0.7f, 0f), new Vector3(MathF.Cos(a) * 1.6f, MathF.Sin(a) * 1.6f, 0f), 0.15f, Palette.Hex(0x8A8E96), Palette.Hex(0x5A5E66));
        }

        AddOctahedron(b, new Vector3(0f, 0f, -0.9f), new Vector3(0.35f), light, light);
        return b.Build();
    }

    /// <summary>A fish ship: a sleek finned body, glowing eyes, its tail swept to <paramref name="tail"/>.</summary>
    private static MeshData FishShip(float tail)
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0x2A8A80), belly = Palette.Hex(0x9AD8C8), fin = Palette.Hex(0x1A5A60);
        AddOctahedron(b, new Vector3(0f, 0f, 0f), new Vector3(0.7f, 0.8f, 1.6f), body, belly);
        AddPlate(b, new Vector3(0f, 0.6f, -0.2f), new Vector3(0f, 1.4f, 0.6f), new Vector3(0f, 0.5f, 0.9f), fin, body);
        Vector3 root = new(0f, 0f, 1.4f);
        AddPlate(b, root, root + new Vector3(tail, 0.9f, 1.1f), root + new Vector3(tail, -0.9f, 1.1f), fin, body);
        AddPlate(b, new Vector3(0.5f, -0.2f, -0.2f), new Vector3(1.3f, -0.6f, 0.4f), new Vector3(0.5f, -0.3f, 0.5f), fin, body);
        AddPlate(b, new Vector3(-0.5f, -0.2f, -0.2f), new Vector3(-1.3f, -0.6f, 0.4f), new Vector3(-0.5f, -0.3f, 0.5f), fin, body);
        b.AddBox(new Vector3(0.35f, 0.15f, -1.1f), new Vector3(0.55f, 0.35f, -0.9f), Palette.Glow(0.4f, 1f, 0.8f));
        b.AddBox(new Vector3(-0.55f, 0.15f, -1.1f), new Vector3(-0.35f, 0.35f, -0.9f), Palette.Glow(0.4f, 1f, 0.8f));
        return b.Build();
    }

    /// <summary>A space whale, about 30 long: a vast blue body, a pale belly, glowing spots, and flukes at <paramref name="flap"/>.</summary>
    private static MeshData SpaceWhale(float flap)
    {
        var b = new MeshBuilder();
        Vector4 back = Palette.Hex(0x2A4A7A), side = Palette.Hex(0x3A5A8A), belly = Palette.Hex(0xA8B8D0);
        AddOctahedron(b, new Vector3(0f, 0f, -4f), new Vector3(5f, 4.5f, 10f), side, back);
        AddOctahedron(b, new Vector3(0f, -1.5f, -6f), new Vector3(4f, 2.5f, 8f), belly, side);
        AddOctahedron(b, new Vector3(0f, 0.3f, 7f), new Vector3(2.8f, 2.6f, 8f), back, side);
        Vector3 root = new(0f, 0.5f, 14f);
        AddPlate(b, root, root + new Vector3(6f, flap * 8f, 3f), root + new Vector3(1.5f, flap * 4f, 5f), back, belly);
        AddPlate(b, root, root + new Vector3(-6f, flap * 8f, 3f), root + new Vector3(-1.5f, flap * 4f, 5f), back, belly);
        AddPlate(b, new Vector3(4f, -2f, -6f), new Vector3(9f, -4f - (flap * 4f), -2f), new Vector3(4f, -2.5f, -1f), side, belly);
        AddPlate(b, new Vector3(-4f, -2f, -6f), new Vector3(-9f, -4f - (flap * 4f), -2f), new Vector3(-4f, -2.5f, -1f), side, belly);
        for (int i = 0; i < 8; i++)
        {
            float z = -10f + (i * 2.6f);
            b.AddBox(new Vector3(-0.4f, 3.6f - (MathF.Abs(z + 3f) * 0.12f), z), new Vector3(0.4f, 4f - (MathF.Abs(z + 3f) * 0.12f), z + 0.8f), Palette.Glow(0.5f, 0.9f, 1f));
        }

        b.AddBox(new Vector3(3.6f, 0.8f, -11f), new Vector3(4f, 1.4f, -10f), Palette.Glow(0.8f, 1f, 1f));
        b.AddBox(new Vector3(-4f, 0.8f, -11f), new Vector3(-3.6f, 1.4f, -10f), Palette.Glow(0.8f, 1f, 1f));
        return b.Build();
    }

    /// <summary>A space shark: grey and pointed, a tall fin; mouth shut, or gaping with rows of teeth.</summary>
    private static MeshData SpaceShark(bool open)
    {
        var b = new MeshBuilder();
        Vector4 grey = Palette.Hex(0x6A7480), dark = Palette.Hex(0x3A424C), belly = Palette.Hex(0xC8CCD0);
        AddOctahedron(b, new Vector3(0f, 0.3f, 0.5f), new Vector3(1.3f, 1.2f, 3.4f), grey, dark);
        AddPlate(b, new Vector3(0f, 1.2f, 0f), new Vector3(0f, 3f, 1.4f), new Vector3(0f, 1.1f, 1.8f), dark, grey);
        AddPlate(b, new Vector3(0f, 0.2f, 3.2f), new Vector3(0f, 2.2f, 4.6f), new Vector3(0f, -1.6f, 4.4f), dark, grey);
        AddPlate(b, new Vector3(1f, -0.4f, -0.4f), new Vector3(2.6f, -1.4f, 1f), new Vector3(1f, -0.5f, 1f), grey, dark);
        AddPlate(b, new Vector3(-1f, -0.4f, -0.4f), new Vector3(-2.6f, -1.4f, 1f), new Vector3(-1f, -0.5f, 1f), grey, dark);
        float jaw = open ? 1.1f : 0.2f;
        AddOrientedBox(b, new Vector3(0f, -0.6f - (jaw * 0.3f), -2.2f), new Vector3(0.9f, 0f, 0f), new Vector3(0f, 0.25f, 0f), new Vector3(0f, 0f, 1.2f), belly, grey);
        if (open)
        {
            b.AddBox(new Vector3(-0.8f, -0.9f, -3.3f), new Vector3(0.8f, 0.3f, -2.2f), Palette.Hex(0x601818));
            for (int i = 0; i < 6; i++)
            {
                float x = -0.7f + (i * 0.28f);
                AddSpike(b, new Vector3(x, 0.3f, -3.3f), new Vector3(x + 0.1f, -0.2f, -3.4f), 0.08f, Palette.Hex(0xF0F0E8), belly);
                AddSpike(b, new Vector3(x, -0.9f, -3.3f), new Vector3(x + 0.1f, -0.4f, -3.4f), 0.08f, Palette.Hex(0xF0F0E8), belly);
            }
        }

        b.AddBox(new Vector3(0.7f, 0.5f, -2.6f), new Vector3(0.95f, 0.75f, -2.3f), open ? Palette.Glow(1f, 0.2f, 0.15f) : Palette.Hex(0x101010));
        b.AddBox(new Vector3(-0.95f, 0.5f, -2.6f), new Vector3(-0.7f, 0.75f, -2.3f), open ? Palette.Glow(1f, 0.2f, 0.15f) : Palette.Hex(0x101010));
        return b.Build();
    }

    /// <summary>A firebird: a glowing body and wings of flame at <paramref name="frame"/> of the flap.</summary>
    private static MeshData Firebird(int frame)
    {
        var b = new MeshBuilder();
        float lift = MathF.Sin(frame * MathF.Tau / Enemies.Firebird.FlapFrames) * 1.4f;
        Vector4 hot = Palette.Glow(1f, 0.55f, 0.1f), hotter = Palette.Glow(1f, 0.85f, 0.35f), red = Palette.Glow(0.9f, 0.2f, 0.05f);
        AddOctahedron(b, Vector3.Zero, new Vector3(0.5f, 0.5f, 1.4f), hot, red);
        AddOctahedron(b, new Vector3(0f, 0.3f, -1.3f), new Vector3(0.35f), hotter, hot);
        AddSpike(b, new Vector3(0f, 0.4f, -1.6f), new Vector3(0f, 0.2f, -2.3f), 0.12f, Palette.Hex(0xE0B020), hot);
        AddPlate(b, new Vector3(0.3f, 0f, -0.4f), new Vector3(2.8f, lift, 0.2f), new Vector3(0.3f, 0f, 0.6f), hot, red);
        AddPlate(b, new Vector3(-0.3f, 0f, -0.4f), new Vector3(-2.8f, lift, 0.2f), new Vector3(-0.3f, 0f, 0.6f), hot, red);
        AddPlate(b, new Vector3(2.8f, lift, 0.2f), new Vector3(3.6f, lift * 1.2f, 0.9f), new Vector3(2f, lift * 0.8f, 0.6f), hotter, hot);
        AddPlate(b, new Vector3(-2.8f, lift, 0.2f), new Vector3(-3.6f, lift * 1.2f, 0.9f), new Vector3(-2f, lift * 0.8f, 0.6f), hotter, hot);
        for (int i = -1; i <= 1; i++)
        {
            AddSpike(b, new Vector3(0f, 0f, 1.2f), new Vector3(i * 0.8f, -0.2f, 3f), 0.2f, hot, hotter);
        }

        return b.Build();
    }

    /// <summary>A lava leaper: a heat-blackened shark-shaped ship with glowing seams.</summary>
    private static MeshData LavaLeaper()
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0x3A2420), dark = Palette.Hex(0x22160F), glow = Palette.Glow(1f, 0.5f, 0.1f);
        AddOctahedron(b, Vector3.Zero, new Vector3(1f, 0.8f, 2.2f), body, dark);
        AddPlate(b, new Vector3(0f, 0.6f, 0f), new Vector3(0f, 1.8f, 1.2f), new Vector3(0f, 0.5f, 1.5f), dark, body);
        AddPlate(b, new Vector3(0.8f, 0f, 0f), new Vector3(2.2f, -0.4f, 1.2f), new Vector3(0.7f, 0f, 1.2f), dark, body);
        AddPlate(b, new Vector3(-0.8f, 0f, 0f), new Vector3(-2.2f, -0.4f, 1.2f), new Vector3(-0.7f, 0f, 1.2f), dark, body);
        b.AddBox(new Vector3(-0.9f, -0.05f, -1.2f), new Vector3(0.9f, 0.05f, 1.2f), glow);
        b.AddBox(new Vector3(-0.3f, 0.2f, -2f), new Vector3(0.3f, 0.4f, -1.7f), Palette.Glow(1f, 0.85f, 0.3f));
        b.AddBox(new Vector3(-0.4f, -0.3f, 2f), new Vector3(0.4f, 0.3f, 2.2f), glow);
        return b.Build();
    }

    /// <summary>A Fang drone: a small dark-red dart with swept fins and a glowing eye.</summary>
    private static MeshData Drone(bool flicker)
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0x7A1E1E), dark = Palette.Hex(0x3A1010), trim = Palette.Hex(0x2A2A30);
        AddOctahedron(b, Vector3.Zero, new Vector3(0.45f, 0.35f, 1.3f), body, dark);
        AddPlate(b, new Vector3(0.3f, 0f, -0.2f), new Vector3(1.5f, 0.3f, 1f), new Vector3(0.3f, 0f, 1f), trim, body);
        AddPlate(b, new Vector3(-0.3f, 0f, -0.2f), new Vector3(-1.5f, 0.3f, 1f), new Vector3(-0.3f, 0f, 1f), trim, body);
        b.AddBox(new Vector3(-0.15f, 0.1f, -1.1f), new Vector3(0.15f, 0.3f, -0.9f), Palette.Glow(1f, 0.25f, 0.2f));
        b.AddBox(new Vector3(-0.2f, -0.15f, 1.2f), new Vector3(0.2f, 0.15f, 1.35f), flicker ? Palette.Glow(1f, 0.6f, 0.3f) : Palette.Glow(1f, 0.35f, 0.15f));
        return b.Build();
    }

    /// <summary>A station reactor: a glowing core in a cage, braced across the tunnel by four struts.</summary>
    private static MeshData Reactor(bool pulse)
    {
        var b = new MeshBuilder();
        Vector4 core = pulse ? Palette.Glow(0.6f, 1f, 0.7f) : Palette.Glow(0.4f, 0.9f, 0.55f);
        Vector4 cage = Palette.Hex(0x565C6A), cageDark = Palette.Hex(0x3A3E48), hazard = Palette.Hex(0xE0B020);
        AddBall(b, Vector3.Zero, new Vector3(2.8f), core, pulse ? Palette.Glow(0.9f, 1f, 0.9f) : core, 4, 10);
        AddRing(b, Vector3.Zero, 3.3f, 4.2f, 12, cage, cageDark, -0.4f);
        AddRing(b, Vector3.Zero, 3.3f, 4.2f, 12, cageDark, hazard, 0.4f);
        Vector3[] ends = [new(9.5f, 0f, 0f), new(-9.5f, 0f, 0f), new(0f, 7.2f, 0f), new(0f, -7.2f, 0f)];
        foreach (Vector3 end in ends)
        {
            AddBar(b, Vector3.Normalize(end) * 4f, end, 0.5f, 0.5f, cage);
        }

        return b.Build();
    }
}
