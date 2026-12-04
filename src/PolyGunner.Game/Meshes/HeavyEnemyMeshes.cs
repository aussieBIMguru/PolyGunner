using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Meshes for the heavier enemies, the armada's capital ships and the Pirate Station. Like the others they point
/// down -Z (the side the player sees), except capital ship hulls, which are built in a unit cube and stretched to
/// each ship's size, lined up with the rail.
/// </summary>
public static partial class EnemyMeshes
{
    // ---- Shared shapes ---------------------------------------------------------------------------------

    /// <summary>An n-sided prism along Z, its front (-Z) and back faces flat.</summary>
    private static void AddPrism(MeshBuilder b, Vector3 centre, float radius, float halfDepth, int sides,
        Vector4 sideA, Vector4 sideB, Vector4 front, Vector4 back, float rotation = 0f)
    {
        Vector3 Corner(int i, float z)
        {
            float angle = rotation + (i * MathF.Tau / sides);
            return centre + new Vector3(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius, z);
        }

        Vector3 frontCentre = centre + new Vector3(0f, 0f, -halfDepth);
        Vector3 backCentre = centre + new Vector3(0f, 0f, halfDepth);
        for (int i = 0; i < sides; i++)
        {
            Vector3 f0 = Corner(i, -halfDepth), f1 = Corner(i + 1, -halfDepth);
            Vector3 k0 = Corner(i, halfDepth), k1 = Corner(i + 1, halfDepth);
            Vector3 outward = (((f0 + f1) * 0.5f) - frontCentre) with { Z = 0f };
            b.AddQuadFacing(f0, f1, k1, k0, (i & 1) == 0 ? sideA : sideB, outward);
            b.AddTriangleFacing(frontCentre, f0, f1, front, -Vector3.UnitZ);
            b.AddTriangleFacing(backCentre, k0, k1, back, Vector3.UnitZ);
        }
    }

    /// <summary>A four-sided spike from <paramref name="root"/> out to <paramref name="tip"/>.</summary>
    private static void AddSpike(MeshBuilder b, Vector3 root, Vector3 tip, float width, Vector4 a, Vector4 c)
    {
        Vector3 axis = Vector3.Normalize(tip - root);
        Vector3 side = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY)) * width;
        Vector3 up = Vector3.Normalize(Vector3.Cross(side, axis)) * width;
        Vector3[] ring = [root + side, root + up, root - side, root - up];
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = ring[i], q = ring[(i + 1) % 4];
            b.AddTriangleFacing(p, q, tip, (i & 1) == 0 ? a : c, (((p + q) * 0.5f) - root) + (axis * 0.01f));
        }
    }

    // ---- Plasma baller ------------------------------------------------------------------------------------

    /// <summary>An octagonal pod with a glowing eye; brighter while charging.</summary>
    public static MeshData PlasmaBaller(bool charging)
    {
        var b = new MeshBuilder();
        Vector4 sideA = Palette.Hex(0x2E5A5A), sideB = Palette.Hex(0x3E7A70), back = Palette.Hex(0x1A3030);
        Vector4 face = Palette.Hex(0x1E2A2A);
        Vector4 eye = charging ? Palette.Glow(0.85f, 1f, 0.9f) : Palette.Glow(0.25f, 0.95f, 0.55f);

        AddPrism(b, Vector3.Zero, 2f, 1.1f, 8, sideA, sideB, face, back, MathF.PI / 8f);
        AddPrism(b, new Vector3(0f, 0f, -1.15f), 1.1f, 0.12f, 8, eye, eye, eye, eye, MathF.PI / 8f);
        for (int i = 0; i < 4; i++)
        {
            float angle = (i * MathF.PI * 0.5f) + (MathF.PI / 4f);
            Vector3 root = new(MathF.Cos(angle) * 1.6f, MathF.Sin(angle) * 1.6f, 0f);
            AddSpike(b, root, root * 1.55f, 0.35f, sideB, charging ? eye : back);
        }

        return b.Build();
    }

    // ---- Missile launcher and torpedo -------------------------------------------------------------------

    /// <summary>A ground box with an upright launch pod; the hatch opens just before a launch.</summary>
    public static MeshData MissileLauncher(bool open)
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0x5E6A3A), top = Palette.Hex(0x7A8A4C), pod = Palette.Hex(0x3A4028);
        Vector4 hatch = Palette.Hex(0xC83020), glow = Palette.Glow(1f, 0.6f, 0.15f);

        b.AddBox(new Vector3(-1.5f, -1f, -1.5f), new Vector3(1.5f, -0.3f, 1.5f), body, top);
        b.AddBox(new Vector3(-0.6f, -0.3f, -0.7f), new Vector3(0.6f, 1.4f, 0.7f), pod, top);
        b.AddBox(new Vector3(-0.45f, 0.2f, -0.72f), new Vector3(0.45f, 0.5f, -0.7f), hatch);
        if (open)
        {
            b.AddBox(new Vector3(-0.5f, 1.4f, -0.6f), new Vector3(0.5f, 1.45f, 0.6f), glow);
            b.AddBox(new Vector3(0.6f, 1.2f, -0.6f), new Vector3(0.75f, 2.2f, 0.6f), hatch);
        }
        else
        {
            b.AddBox(new Vector3(-0.65f, 1.4f, -0.75f), new Vector3(0.65f, 1.6f, 0.75f), hatch);
        }

        return b.Build();
    }

    /// <summary>A slim white torpedo with a red nose and a glowing tail.</summary>
    public static MeshData Missile()
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0xE8E8E0), nose = Palette.Hex(0xD03020), fin = Palette.Hex(0x505860);
        Vector4 engine = Palette.Glow(1f, 0.7f, 0.2f);

        b.AddBox(new Vector3(-0.22f, -0.22f, -0.9f), new Vector3(0.22f, 0.22f, 0.9f), body);
        AddSpike(b, new Vector3(0f, 0f, -0.9f), new Vector3(0f, 0f, -1.5f), 0.3f, nose, nose);
        foreach ((float x, float y) in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) })
        {
            Vector3 root = new(x * 0.2f, y * 0.2f, 0.9f);
            Vector3 tip = new(x * 0.6f, y * 0.6f, 1.0f);
            Vector3 front = new(x * 0.2f, y * 0.2f, 0.4f);
            Vector3 normal = new(y, x, 0f);
            b.AddTriangleFacing(front, root, tip, fin, normal);
            b.AddTriangleFacing(front, root, tip, fin, -normal);
        }

        b.AddQuadFacing(new Vector3(-0.18f, -0.18f, 0.91f), new Vector3(0.18f, -0.18f, 0.91f),
            new Vector3(0.18f, 0.18f, 0.91f), new Vector3(-0.18f, 0.18f, 0.91f), engine, Vector3.UnitZ);
        return b.Build();
    }

    // ---- Splitter ---------------------------------------------------------------------------------------

    /// <summary>Three teal pods round a glowing hub.</summary>
    public static MeshData Splitter()
    {
        var b = new MeshBuilder();
        AddOctahedron(b, Vector3.Zero, new Vector3(0.8f, 0.8f, 0.9f), Palette.Glow(0.6f, 1f, 0.9f), Palette.Hex(0x185850));
        for (int i = 0; i < Enemies.Splitter.ShardCount; i++)
        {
            float angle = (MathF.PI * 0.5f) + (i * MathF.Tau / Enemies.Splitter.ShardCount);
            Vector3 centre = new(MathF.Cos(angle) * 1.5f, MathF.Sin(angle) * 1.5f, 0f);
            AddSplitterPod(b, centre, 1f);
            b.AddBox(centre * 0.35f - new Vector3(0.15f), (centre * 0.65f) + new Vector3(0.15f), Palette.Hex(0x506060));
        }

        return b.Build();
    }

    /// <summary>A single splitter pod.</summary>
    public static MeshData SplitterPod(Vector3 centre, float scale)
    {
        var b = new MeshBuilder();
        AddSplitterPod(b, centre, scale);
        return b.Build();
    }

    private static void AddSplitterPod(MeshBuilder b, Vector3 centre, float scale)
    {
        AddOctahedron(b, centre, new Vector3(0.8f, 0.8f, 1.5f) * scale, Palette.Hex(0x30B0A0), Palette.Hex(0x1E7068));
        AddSpike(b, centre + new Vector3(0f, 0f, -1.2f * scale), centre + new Vector3(0f, 0f, -2f * scale), 0.25f * scale,
            Palette.Glow(0.7f, 1f, 0.95f), Palette.Hex(0x30B0A0));
    }

    // ---- Robot and crates ---------------------------------------------------------------------------------

    /// <summary>Walk frames for each number of crates dropped (frame = step + 4 × dropped).</summary>
    public static MeshData[] RobotFrames()
    {
        var frames = new MeshData[Robot.WalkFrames * (Robot.CrateCount + 1)];
        for (int dropped = 0; dropped <= Robot.CrateCount; dropped++)
        {
            for (int step = 0; step < Robot.WalkFrames; step++)
            {
                frames[step + (Robot.WalkFrames * dropped)] = RobotMesh(step, Robot.CrateCount - dropped);
            }
        }

        return frames;
    }

    /// <summary>The walker: a boxy torso and head on two legs, crates stacked in its arms. Origin is the body's centre.</summary>
    public static MeshData RobotMesh(int step, int crates)
    {
        var b = new MeshBuilder();
        Vector4 armour = Palette.Hex(0x6A7048), armourTop = Palette.Hex(0x8A9060), dark = Palette.Hex(0x30342A);
        Vector4 joint = Palette.Hex(0x50504C), visor = Palette.Glow(1f, 0.25f, 0.2f);

        b.AddBox(new Vector3(-2.2f, -1.5f, -1.5f), new Vector3(2.2f, 2f, 1.5f), armour, armourTop);
        b.AddBox(new Vector3(-1f, 2f, -1.1f), new Vector3(1f, 3.4f, 0.9f), armour, armourTop);
        b.AddBox(new Vector3(-0.8f, 2.5f, -1.2f), new Vector3(0.8f, 2.9f, -1.1f), visor);
        b.AddBox(new Vector3(-1.8f, -2.2f, -1f), new Vector3(1.8f, -1.5f, 1f), joint);

        // Legs swing front to back in a four-step cycle.
        float[] swing = [0.9f, 0f, -0.9f, 0f];
        foreach (float side in new[] { -1f, 1f })
        {
            float s = swing[step % 4] * side;
            float lift = MathF.Abs(swing[(step + 1) % 4]) > 0f && side * swing[(step + 1) % 4] > 0f ? 0.4f : 0f;
            float x0 = side < 0f ? -1.7f : 0.7f, x1 = x0 + 1f;
            b.AddBox(new Vector3(x0, -4.6f + lift, -0.6f + (s * 0.5f)), new Vector3(x1, -2.2f, 0.6f + (s * 0.5f)), armour);
            b.AddBox(new Vector3(x0 + 0.1f, -6.6f + lift, -0.5f + s), new Vector3(x1 - 0.1f, -4.6f + lift, 0.5f + s), dark);
            b.AddBox(new Vector3(x0 - 0.1f, -7f + lift, -1.1f + s), new Vector3(x1 + 0.1f, -6.6f + lift, 0.7f + s), joint);
        }

        // Arms reach forward round the crates.
        foreach (float side in new[] { -1f, 1f })
        {
            float x0 = side < 0f ? -3f : 2.2f;
            b.AddBox(new Vector3(x0, 0.5f, -1f), new Vector3(x0 + 0.8f, 1.8f, 1f), armour, armourTop);
            b.AddBox(new Vector3(x0, -0.6f, -4.4f), new Vector3(x0 + 0.8f, 0.4f, -1f), dark);
        }

        for (int k = 0; k < crates; k++)
        {
            float y0 = -1.3f + (k * 1.55f);
            AddCrate(b, new Vector3(0f, y0 + 0.75f, -3f), new Vector3(1.4f, 0.72f, 1.4f));
        }

        return b.Build();
    }

    /// <summary>A crate (half-size <see cref="Enemies.Crate.HalfSize"/>).</summary>
    public static MeshData Crate()
    {
        var b = new MeshBuilder();
        AddCrate(b, Vector3.Zero, new Vector3(Enemies.Crate.HalfSize));
        return b.Build();
    }

    private static void AddCrate(MeshBuilder b, Vector3 centre, Vector3 half)
    {
        Vector4 wood = Palette.Hex(0x8A6A3A), woodTop = Palette.Hex(0xA8844C), band = Palette.Hex(0xE0B020);
        b.AddBox(centre - half, centre + half, wood, woodTop);
        Vector3 bandHalf = new(half.X * 1.03f, half.Y * 0.18f, half.Z * 1.03f);
        b.AddBox(centre - bandHalf, centre + bandHalf, band);
    }

    // ---- Kamikaze ------------------------------------------------------------------------------------------

    /// <summary>A spiked dart; the wreck version is charred and burning.</summary>
    public static MeshData Kamikaze(bool wrecked)
    {
        var b = new MeshBuilder();
        Vector4 hull = wrecked ? Palette.Hex(0x2A2222) : Palette.Hex(0x8A1E1E);
        Vector4 dark = wrecked ? Palette.Hex(0x141010) : Palette.Hex(0x2A1414);
        Vector4 nose = wrecked ? Palette.Glow(1f, 0.55f, 0.1f) : Palette.Glow(1f, 0.3f, 0.2f);
        Vector4 fin = wrecked ? Palette.Glow(1f, 0.35f, 0.05f) : Palette.Hex(0x1A1A1A);

        AddOctahedron(b, new Vector3(0f, 0f, 0.3f), new Vector3(0.8f, 0.6f, 1.3f), hull, dark);
        AddSpike(b, new Vector3(0f, 0f, -0.8f), new Vector3(0f, 0f, -2.4f), 0.45f, nose, hull);
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 root = new(0.5f * side, 0f, 0.2f), tip = new(1.8f * side, 0.3f, 1.3f), rear = new(0.4f * side, 0f, 1.3f);
            b.AddTriangleFacing(root, tip, rear, fin, Vector3.UnitY);
            b.AddTriangleFacing(root, tip, rear, dark, -Vector3.UnitY);
        }

        return b.Build();
    }

    // ---- Plasma bomb ---------------------------------------------------------------------------------------

    /// <summary>A spiked magenta mine; the second frame is its bright pulse.</summary>
    public static MeshData PlasmaBomb(bool bright)
    {
        var b = new MeshBuilder();
        Vector4 core = bright ? Palette.Glow(1f, 0.5f, 1f) : Palette.Glow(0.6f, 0.15f, 0.6f);
        Vector4 shell = Palette.Hex(0x3A2A44);
        AddOctahedron(b, Vector3.Zero, new Vector3(1.1f), core, shell);
        foreach (Vector3 axis in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ })
        {
            AddSpike(b, axis * 0.6f, axis * 2f, 0.25f, shell, core);
        }

        return b.Build();
    }

    // ---- Phoenix ----------------------------------------------------------------------------------------------

    /// <summary>The bird ship at one point in its flap (frame 0 wings up to frame 2 wings down).</summary>
    public static MeshData Phoenix(int frame)
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0xD05A20), bodyDark = Palette.Hex(0x7A2A10), gold = Palette.Hex(0xF0C040);
        Vector4 flame = Palette.Glow(1f, 0.65f, 0.15f), eye = Palette.Glow(1f, 1f, 0.6f);

        AddOctahedron(b, Vector3.Zero, new Vector3(0.55f, 0.5f, 1.4f), body, bodyDark);
        AddSpike(b, new Vector3(0f, 0.2f, -1.1f), new Vector3(0f, 0.1f, -2.1f), 0.3f, gold, eye);
        AddSpike(b, new Vector3(0f, 0.35f, -0.6f), new Vector3(0f, 1.2f, 0.2f), 0.15f, flame, gold);

        // Tail feathers fanning out behind.
        for (int i = -1; i <= 1; i++)
        {
            Vector3 root = new(0f, 0f, 1.1f), tip = new(i * 0.8f, 0.2f, 2.4f), side = new(i * 0.8f + 0.3f, -0.1f, 2.1f);
            b.AddTriangleFacing(root, tip, side, i == 0 ? flame : gold, Vector3.UnitY);
            b.AddTriangleFacing(root, tip, side, bodyDark, -Vector3.UnitY);
        }

        float[] tipHeights = [1.1f, 0.3f, -0.8f, 0.3f];
        float tipY = tipHeights[frame % tipHeights.Length];
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 rootFront = new(0.4f * side, 0.1f, -0.4f), rootRear = new(0.4f * side, 0.1f, 0.6f);
            Vector3 midFront = new(1.5f * side, (tipY * 0.45f) + 0.1f, -0.5f), midRear = new(1.5f * side, tipY * 0.45f, 0.7f);
            Vector3 tip = new(2.8f * side, tipY, 0.3f);
            b.AddQuadFacing(rootFront, midFront, midRear, rootRear, gold, Vector3.UnitY);
            b.AddQuadFacing(rootFront, midFront, midRear, rootRear, bodyDark, -Vector3.UnitY);
            b.AddTriangleFacing(midFront, tip, midRear, flame, Vector3.UnitY);
            b.AddTriangleFacing(midFront, tip, midRear, body, -Vector3.UnitY);
        }

        return b.Build();
    }

    // ---- Capital ships ----------------------------------------------------------------------------------------

    /// <summary>Each hull variant, lights off then on (frame = variant × 2 + blink).</summary>
    public static MeshData[] CapitalShipFrames()
    {
        var frames = new MeshData[CapitalShip.Variants * 2];
        for (int variant = 0; variant < CapitalShip.Variants; variant++)
        {
            frames[variant * 2] = CapitalHull(variant, lit: false);
            frames[(variant * 2) + 1] = CapitalHull(variant, lit: true);
        }

        return frames;
    }

    /// <summary>
    /// A capital ship hull in a unit cube (x, y, z in -0.5..0.5; the bow at -Z), to be stretched to the ship's size.
    /// Three shapes: a frigate with a bridge tower, a flat carrier, and a two-deck cruiser.
    /// </summary>
    public static MeshData CapitalHull(int variant, bool lit)
    {
        var b = new MeshBuilder();
        Vector4 hull = Palette.Hex(0x5A6270), hullTop = Palette.Hex(0x7A8494), dark = Palette.Hex(0x2E333C);
        Vector4 stripe = Palette.Glow(0.4f, 0.8f, 1f), engine = Palette.Glow(1f, 0.6f, 0.2f);
        Vector4 portLight = lit ? Palette.Glow(1f, 0.2f, 0.2f) : Palette.Hex(0x501818);
        Vector4 starboardLight = lit ? Palette.Glow(0.2f, 1f, 0.3f) : Palette.Hex(0x185018);
        Vector4 whiteLight = lit ? Palette.Glow(1f, 1f, 1f) : Palette.Hex(0x505050);

        void Box(float x0, float y0, float z0, float x1, float y1, float z1, Vector4 colour, Vector4? top = null) =>
            b.AddBox(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), colour, top);

        switch (variant % CapitalShip.Variants)
        {
            case 0:
                Box(-0.5f, -0.35f, -0.3f, 0.5f, 0.25f, 0.42f, hull, hullTop);
                // Wedge bow.
                Vector3 tipTop = new(0f, 0.1f, -0.5f), tipBottom = new(0f, -0.2f, -0.5f);
                Vector3 fl = new(-0.5f, 0.25f, -0.3f), fr = new(0.5f, 0.25f, -0.3f), bl = new(-0.5f, -0.35f, -0.3f), br = new(0.5f, -0.35f, -0.3f);
                b.AddQuadFacing(fl, fr, tipTop, tipTop, hullTop, new Vector3(0f, 1f, -0.3f));
                b.AddTriangleFacing(fl, tipTop, fr, hullTop, new Vector3(0f, 1f, -0.4f));
                b.AddTriangleFacing(bl, br, tipBottom, dark, new Vector3(0f, -1f, -0.4f));
                b.AddQuadFacing(fl, bl, tipBottom, tipTop, hull, new Vector3(-1f, 0f, -0.3f));
                b.AddQuadFacing(fr, tipTop, tipBottom, br, hull, new Vector3(1f, 0f, -0.3f));
                Box(-0.2f, 0.25f, 0.1f, 0.2f, 0.5f, 0.4f, hull, hullTop);
                Box(-0.21f, 0.4f, 0.09f, 0.21f, 0.44f, 0.12f, stripe);
                Box(-0.45f, -0.3f, 0.42f, 0.45f, 0.2f, 0.5f, dark);
                Box(-0.35f, -0.2f, 0.5f, -0.05f, 0.1f, 0.505f, engine);
                Box(0.05f, -0.2f, 0.5f, 0.35f, 0.1f, 0.505f, engine);
                break;

            case 1:
                Box(-0.5f, -0.2f, -0.5f, 0.5f, 0.15f, 0.5f, hull, hullTop);
                Box(-0.45f, 0.15f, -0.48f, 0.1f, 0.2f, 0.48f, dark);
                Box(0.2f, 0.15f, -0.1f, 0.4f, 0.5f, 0.15f, hull, hullTop);
                Box(0.19f, 0.38f, -0.11f, 0.41f, 0.42f, -0.09f, stripe);
                Box(-0.3f, -0.5f, -0.4f, 0.3f, -0.2f, 0.4f, dark, hull);
                Box(-0.4f, -0.15f, 0.5f, 0.4f, 0.1f, 0.505f, engine);
                break;

            default:
                Box(-0.5f, -0.5f, -0.5f, 0.5f, 0f, 0.5f, hull, hullTop);
                Box(-0.35f, 0f, -0.3f, 0.35f, 0.35f, 0.45f, hull, hullTop);
                for (int i = 0; i < 4; i++)
                {
                    float z = -0.4f + (i * 0.25f);
                    Box(-0.52f, -0.42f, z, 0.52f, 0.02f, z + 0.04f, dark);
                }

                Box(-0.02f, 0.35f, 0.2f, 0.02f, 0.65f, 0.24f, dark);
                Box(-0.36f, 0.2f, -0.31f, 0.36f, 0.24f, -0.29f, stripe);
                Box(-0.3f, -0.4f, 0.5f, 0.3f, -0.1f, 0.505f, engine);
                break;
        }

        // Running lights along both flanks, and blinking beacons at the corners.
        Box(-0.505f, -0.02f, -0.3f, -0.5f, 0.02f, 0.4f, stripe);
        Box(0.5f, -0.02f, -0.3f, 0.505f, 0.02f, 0.4f, stripe);
        Box(-0.52f, 0.15f, -0.32f, -0.47f, 0.2f, -0.27f, portLight);
        Box(0.47f, 0.15f, -0.32f, 0.52f, 0.2f, -0.27f, starboardLight);
        Box(-0.03f, 0.2f, 0.44f, 0.03f, 0.26f, 0.5f, whiteLight);
        Box(-0.03f, -0.55f, -0.03f, 0.03f, -0.5f, 0.03f, whiteLight);
        return b.Build();
    }

    /// <summary>A lit window panel (brightness 0 = dark).</summary>
    public static MeshData Window(float brightness)
    {
        var b = new MeshBuilder();
        Vector4 frame = Palette.Hex(0x2A2E36);
        Vector4 pane = brightness > 0f ? Palette.Glow(1f * brightness, 0.9f * brightness, 0.5f * brightness) : Palette.Hex(0x1A1E26);
        b.AddBox(new Vector3(-0.95f, -0.6f, -0.1f), new Vector3(0.95f, 0.6f, 0.2f), frame);
        b.AddBox(new Vector3(-0.8f, -0.45f, -0.2f), new Vector3(0.8f, 0.45f, -0.1f), pane);
        return b.Build();
    }

    // ---- The Pirate Station ------------------------------------------------------------------------------------

    /// <summary>The station's central hull: armoured (frame 0) or with its plates open over the glowing core (1, 2).</summary>
    public static MeshData StationCore(int frame)
    {
        var b = new MeshBuilder();
        Vector4 rust = Palette.Hex(0x7A4A32), rustTop = Palette.Hex(0x9A6A48), steel = Palette.Hex(0x4A4A52), dark = Palette.Hex(0x24242A);
        Vector4 yellow = Palette.Hex(0xE0B020), black = Palette.Hex(0x161616), bone = Palette.Hex(0xE8E0D0), flag = Palette.Hex(0xB02020);
        Vector4 core = frame == 2 ? Palette.Glow(1f, 0.8f, 0.3f) : Palette.Glow(1f, 0.3f, 0.15f);
        Vector4 engine = Palette.Glow(1f, 0.55f, 0.15f);

        void Box(float x0, float y0, float z0, float x1, float y1, float z1, Vector4 colour, Vector4? top = null) =>
            b.AddBox(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), colour, top);

        Box(-8f, -5f, -5f, 8f, 5f, 6f, rust, rustTop);
        Box(-6f, -6.5f, -3f, 6f, -5f, 4f, dark);

        // Struts out to the generators and the hangar.
        Box(-11f, -1.2f, -1.2f, -8f, 1.2f, 1.2f, steel);
        Box(8f, -1.2f, -1.2f, 10.5f, 1.2f, 1.2f, steel);

        // Hazard stripes along the bottom of the face.
        for (int i = 0; i < 8; i++)
        {
            float x = -8f + (i * 2f);
            Box(x, -5f, -5.3f, x + 2f, -4f, -5f, (i & 1) == 0 ? yellow : black);
        }

        if (frame == 0)
        {
            Box(-5f, -3.5f, -5.6f, 5f, 3.8f, -5f, steel);
            Box(-0.2f, -3.5f, -5.7f, 0.2f, 3.8f, -5.6f, dark);
        }
        else
        {
            Box(-7.5f, -3.5f, -5.6f, -3.5f, 3.8f, -5f, steel);
            Box(3.5f, -3.5f, -5.6f, 7.5f, 3.8f, -5f, steel);
            Box(-3.5f, -3.5f, -5.05f, 3.5f, 3.8f, -5f, dark);
            AddOctahedron(b, new Vector3(0f, 0.2f, -5.2f), new Vector3(2.8f, 2.8f, 1.6f), core, Palette.Hex(0x601010));
        }

        // A skull on the brow and a flag on a mast: it's a pirate station.
        Box(-1.4f, 5f, -4.2f, 1.4f, 7f, -2f, bone);
        Box(-1f, 5.8f, -4.3f, -0.3f, 6.5f, -4.2f, black);
        Box(0.3f, 5.8f, -4.3f, 1f, 6.5f, -4.2f, black);
        Box(-0.8f, 4.6f, -4f, 0.8f, 5.2f, -2.4f, bone);
        Box(4.8f, 5f, 2f, 5.2f, 12f, 2.4f, steel);
        Box(5.2f, 9.5f, 2.1f, 8.2f, 11.8f, 2.3f, flag);

        // Torpedo pod and engines.
        Box(-2f, 5f, -1.5f, 2f, 6f, 1.5f, steel, dark);
        Box(-6f, -3f, 6f, -2f, 1f, 6.05f, engine);
        Box(2f, -3f, 6f, 6f, 1f, 6.05f, engine);
        return b.Build();
    }

    /// <summary>A generator box: closed doors (frame 0), or open on a glowing core (1, 2).</summary>
    public static MeshData Generator(int frame)
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0x5A5C64), top = Palette.Hex(0x787A84), door = Palette.Hex(0x3A3C44), edge = Palette.Hex(0xE0B020);
        Vector4 coil = Palette.Hex(0xB06A30), core = frame == 2 ? Palette.Glow(0.85f, 1f, 1f) : Palette.Glow(0.3f, 0.9f, 1f);

        b.AddBox(new Vector3(-2.4f, -2.2f, -2.4f), new Vector3(2.4f, 2.2f, 2.4f), body, top);
        foreach (float y in new[] { -1.4f, 0f, 1.4f })
        {
            b.AddBox(new Vector3(-2.7f, y - 0.3f, -1.5f), new Vector3(2.7f, y + 0.3f, 1.5f), coil);
        }

        float slide = frame == 0 ? 0f : 2.1f;
        b.AddBox(new Vector3(-2.2f - slide, -2f, -2.75f), new Vector3(0f - slide, 2f, -2.45f), door);
        b.AddBox(new Vector3(0f + slide, -2f, -2.75f), new Vector3(2.2f + slide, 2f, -2.45f), door);
        b.AddBox(new Vector3(-0.1f - slide, -2f, -2.8f), new Vector3(0f - slide, 2f, -2.75f), edge);
        b.AddBox(new Vector3(0f + slide, -2f, -2.8f), new Vector3(0.1f + slide, 2f, -2.75f), edge);
        if (frame != 0)
        {
            AddOctahedron(b, new Vector3(0f, 0f, -2.4f), new Vector3(1.6f, 1.6f, 1f), core, Palette.Hex(0x205060));
        }

        return b.Build();
    }

    /// <summary>The hangar dock: door shut (frame 0), or raised on a lit launch bay (1, 2).</summary>
    public static MeshData Hangar(int frame)
    {
        var b = new MeshBuilder();
        Vector4 rust = Palette.Hex(0x6A4030), rustTop = Palette.Hex(0x8A5A40), door = Palette.Hex(0x48484E), bay = Palette.Hex(0x101014);
        Vector4 stripe = Palette.Hex(0xE0B020), black = Palette.Hex(0x161616);
        Vector4 lightA = Palette.Glow(1f, 0.85f, 0.3f), lightB = Palette.Glow(0.3f, 0.6f, 1f);

        b.AddBox(new Vector3(-3.5f, -4.5f, -4.5f), new Vector3(3.5f, 4.5f, 4.5f), rust, rustTop);
        if (frame == 0)
        {
            b.AddBox(new Vector3(-3f, -3.8f, -4.85f), new Vector3(3f, 3.8f, -4.5f), door);
            for (int i = 0; i < 6; i++)
            {
                float x = -3f + i;
                b.AddBox(new Vector3(x, -3.8f, -4.95f), new Vector3(x + 1f, -3.2f, -4.85f), (i & 1) == 0 ? stripe : black);
            }
        }
        else
        {
            b.AddBox(new Vector3(-3f, -3.8f, -4.55f), new Vector3(3f, 3.8f, -4.5f), bay);
            b.AddBox(new Vector3(-3f, 3.8f, -4.85f), new Vector3(3f, 7.4f, -4.5f), door);
            for (int i = 0; i < 4; i++)
            {
                float y = -3f + (i * 2f);
                Vector4 colour = ((i + frame) & 1) == 0 ? lightA : lightB;
                b.AddBox(new Vector3(-3.2f, y, -4.7f), new Vector3(-2.8f, y + 0.4f, -4.5f), colour);
                b.AddBox(new Vector3(2.8f, y, -4.7f), new Vector3(3.2f, y + 0.4f, -4.5f), colour);
            }
        }

        return b.Build();
    }
}
