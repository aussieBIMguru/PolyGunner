using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Meshes for the bosses after the Pirate Station: the Training Bot, the Asteroid Harvester, the Battlecruiser's hull
/// and core, and the Robo Warrior. Like the other enemies they face -Z (toward the player); hull sections are unit
/// cubes stretched to size.
/// </summary>
public static partial class EnemyMeshes
{
    // ---- Shared ------------------------------------------------------------------------------------------

    /// <summary>
    /// A box at <paramref name="centre"/> with edges along three (not necessarily axis-aligned) half-extent vectors.
    /// </summary>
    private static void AddOrientedBox(MeshBuilder b, Vector3 centre, Vector3 halfX, Vector3 halfY, Vector3 halfZ, Vector4 colour, Vector4? top = null)
    {
        Vector3 P(float x, float y, float z) => centre + (halfX * x) + (halfY * y) + (halfZ * z);

        void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outward, Vector4 c) =>
            b.AddQuadFacing(p0, p1, p2, p3, c, outward);

        Face(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), halfX, colour);
        Face(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), -halfX, colour);
        Face(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), halfY, top ?? colour);
        Face(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), -halfY, colour);
        Face(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), halfZ, colour);
        Face(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), -halfZ, colour);
    }

    /// <summary>A bar from <paramref name="from"/> to <paramref name="to"/>, <paramref name="halfWidth"/> across and <paramref name="halfDepth"/> deep.</summary>
    private static void AddBar(MeshBuilder b, Vector3 from, Vector3 to, float halfWidth, float halfDepth, Vector4 colour, Vector3? depthHint = null)
    {
        Vector3 axis = (to - from) * 0.5f;
        Vector3 dir = Vector3.Normalize(axis);
        Vector3 hint = depthHint ?? Vector3.UnitZ;
        if (MathF.Abs(Vector3.Dot(dir, Vector3.Normalize(hint))) > 0.95f)
        {
            hint = Vector3.UnitX;
        }

        Vector3 side = Vector3.Normalize(Vector3.Cross(dir, hint));
        Vector3 depth = Vector3.Normalize(Vector3.Cross(side, dir));
        AddOrientedBox(b, (from + to) * 0.5f, axis, side * halfWidth, depth * halfDepth, colour);
    }

    /// <summary>A flat double-sided triangle.</summary>
    private static void AddPlate(MeshBuilder b, Vector3 a, Vector3 c, Vector3 d, Vector4 front, Vector4 back)
    {
        Vector3 normal = Vector3.Cross(c - a, d - a);
        b.AddTriangleFacing(a, c, d, front, normal);
        b.AddTriangleFacing(a, c, d, back, -normal);
    }

    // ---- Training Bot -------------------------------------------------------------------------------------

    /// <summary>Run frames, dark core then lit core (frame = step + 4 × lit).</summary>
    public static MeshData[] TrainingBotFrames()
    {
        var frames = new MeshData[TrainingBot.RunFrames * 2];
        for (int lit = 0; lit < 2; lit++)
        {
            for (int step = 0; step < TrainingBot.RunFrames; step++)
            {
                frames[step + (lit * TrainingBot.RunFrames)] = TrainingBotMesh(step, lit == 1);
            }
        }

        return frames;
    }

    /// <summary>
    /// A white and orange target robot with jet legs. Its front (-Z) has the chest core; its back (+Z, what the player
    /// sees while it runs) is painted as a bullseye.
    /// </summary>
    public static MeshData TrainingBotMesh(int step, bool lit)
    {
        var b = new MeshBuilder();
        Vector4 white = Palette.Hex(0xE8E8E0), whiteTop = Palette.Hex(0xFFFFF4), orange = Palette.Hex(0xE86A18), dark = Palette.Hex(0x2A2C34);
        Vector4 joint = Palette.Hex(0x50545E), red = Palette.Hex(0xD02020);
        Vector4 core = lit ? Palette.Glow(1f, 0.95f, 0.5f) : Palette.Hex(0x603018);
        Vector4 coreRim = lit ? Palette.Glow(1f, 0.45f, 0.1f) : Palette.Hex(0x3A2010);
        Vector4 visor = Palette.Glow(0.3f, 0.9f, 1f), jet = Palette.Glow(0.5f, 0.8f, 1f);

        // Torso, chest plate, hips.
        b.AddBox(new Vector3(-2.2f, -0.6f, -1.4f), new Vector3(2.2f, 2.6f, 1.4f), white, whiteTop);
        b.AddBox(new Vector3(-1.6f, -1.6f, -1.1f), new Vector3(1.6f, -0.6f, 1.1f), joint);
        b.AddBox(new Vector3(-2.4f, 1.8f, -1.5f), new Vector3(2.4f, 2.8f, 1.5f), orange);

        // Chest core in a rim (the weak point).
        AddPrism(b, new Vector3(0f, 0.9f, -1.5f), 1.2f, 0.15f, 8, coreRim, coreRim, core, coreRim, MathF.PI / 8f);
        AddPrism(b, new Vector3(0f, 0.9f, -1.65f), 0.7f, 0.1f, 8, core, core, core, core, MathF.PI / 8f);

        // Bullseye on the back.
        AddPrism(b, new Vector3(0f, 1f, 1.45f), 1.7f, 0.06f, 12, red, red, red, red);
        AddPrism(b, new Vector3(0f, 1f, 1.52f), 1.15f, 0.06f, 12, white, white, white, white);
        AddPrism(b, new Vector3(0f, 1f, 1.59f), 0.55f, 0.06f, 12, red, red, red, red);

        // Head: a box with a wide visor and an antenna.
        b.AddBox(new Vector3(-1f, 2.8f, -1f), new Vector3(1f, 4.2f, 1f), white, whiteTop);
        b.AddBox(new Vector3(-0.85f, 3.3f, -1.08f), new Vector3(0.85f, 3.75f, -1f), visor);
        b.AddBox(new Vector3(0.5f, 4.2f, 0.2f), new Vector3(0.65f, 5.4f, 0.35f), dark);
        b.AddBox(new Vector3(0.42f, 5.4f, 0.12f), new Vector3(0.73f, 5.7f, 0.43f), Palette.Glow(1f, 0.3f, 0.2f));

        // Arms, pumping as it runs.
        float[] swing = [0.8f, 0f, -0.8f, 0f];
        foreach (float side in new[] { -1f, 1f })
        {
            float s = swing[step % 4] * side;
            Vector3 shoulder = new(side * 2.6f, 2.2f, 0f);
            Vector3 elbow = shoulder + new Vector3(side * 0.4f, -1.4f, s);
            Vector3 hand = elbow + new Vector3(0f, -0.9f, s * 0.8f - 0.6f);
            AddBar(b, shoulder, elbow, 0.45f, 0.45f, orange);
            AddBar(b, elbow, hand, 0.4f, 0.4f, white);
            b.AddBox(hand - new Vector3(0.45f), hand + new Vector3(0.45f), dark);
        }

        // Jet legs: thighs, shins and glowing thruster feet.
        foreach (float side in new[] { -1f, 1f })
        {
            float s = -swing[step % 4] * side;
            Vector3 hip = new(side * 1f, -1.4f, 0f);
            Vector3 knee = hip + new Vector3(0f, -1.6f, s * 0.9f);
            Vector3 foot = knee + new Vector3(0f, -1.6f, (s * 0.4f) + 0.4f);
            AddBar(b, hip, knee, 0.55f, 0.55f, white);
            AddBar(b, knee, foot, 0.5f, 0.5f, orange);
            b.AddBox(foot + new Vector3(-0.6f, -0.4f, -0.8f), foot + new Vector3(0.6f, 0.2f, 0.8f), dark);
            AddSpike(b, foot + new Vector3(0f, -0.4f, 0f), foot + new Vector3(0f, -1.8f - (0.4f * (step & 1)), 0.4f), 0.4f, jet, jet);
        }

        return b.Build();
    }

    /// <summary>A hazard-striped barrier (half-size <see cref="BotHurdle.HalfSize"/>).</summary>
    public static MeshData BotHurdle()
    {
        var b = new MeshBuilder();
        Vector3 h = Enemies.BotHurdle.HalfSize;
        Vector4 yellow = Palette.Hex(0xE8C020), black = Palette.Hex(0x1A1A1A), post = Palette.Hex(0x707680), lamp = Palette.Glow(1f, 0.3f, 0.2f);
        int stripes = 7;
        float width = (h.X * 2f) / stripes;
        for (int i = 0; i < stripes; i++)
        {
            float x0 = -h.X + (i * width);
            b.AddBox(new Vector3(x0, h.Y * 0.1f, -h.Z), new Vector3(x0 + width, h.Y, h.Z), (i & 1) == 0 ? yellow : black);
        }

        b.AddBox(new Vector3(-h.X, -h.Y, -h.Z * 0.6f), new Vector3(-h.X + 0.8f, h.Y * 0.1f, h.Z * 0.6f), post);
        b.AddBox(new Vector3(h.X - 0.8f, -h.Y, -h.Z * 0.6f), new Vector3(h.X, h.Y * 0.1f, h.Z * 0.6f), post);
        b.AddBox(new Vector3(-h.X, h.Y, -0.3f), new Vector3(-h.X + 0.6f, h.Y + 0.5f, 0.3f), lamp);
        b.AddBox(new Vector3(h.X - 0.6f, h.Y, -0.3f), new Vector3(h.X, h.Y + 0.5f, 0.3f), lamp);
        return b.Build();
    }

    // ---- Asteroid Harvester -------------------------------------------------------------------------------

    /// <summary>
    /// The harvester's diamond hull with its processing core: idle (frame 0), or with the intake glowing as it
    /// harvests (1, 2).
    /// </summary>
    public static MeshData Harvester(int frame)
    {
        var b = new MeshBuilder();
        Vector4 hullA = Palette.Hex(0x8A8268), hullB = Palette.Hex(0x6A624C), trim = Palette.Hex(0xE0A020), dark = Palette.Hex(0x2A2820);
        Vector4 core = frame == 0 ? Palette.Glow(0.3f, 0.9f, 0.5f) : frame == 1 ? Palette.Glow(0.7f, 1f, 0.7f) : Palette.Glow(1f, 1f, 0.85f);
        Vector4 intake = frame == 0 ? Palette.Hex(0x1A2A20) : Palette.Glow(0.4f, 1f, 0.6f);

        // Diamond hull: a flattened octahedron (points up, down, left, right), with a smaller dark one behind.
        AddOctahedron(b, Vector3.Zero, new Vector3(9f, 9f, 3.6f), hullA, hullB);
        AddOctahedron(b, new Vector3(0f, 0f, 1.5f), new Vector3(6f, 6f, 3.2f), dark, hullB);

        // Gold trim bars along the diamond's front edges.
        Vector3[] tips = [new(0f, 8.6f, -0.5f), new(8.6f, 0f, -0.5f), new(0f, -8.6f, -0.5f), new(-8.6f, 0f, -0.5f)];
        for (int i = 0; i < 4; i++)
        {
            AddBar(b, tips[i], tips[(i + 1) % 4], 0.3f, 0.3f, trim);
        }

        // Processing core: an octagonal intake ring round a glowing heart, with grinder teeth.
        AddPrism(b, new Vector3(0f, 0f, -3.2f), 4.2f, 0.6f, 8, trim, hullB, dark, dark, MathF.PI / 8f);
        AddPrism(b, new Vector3(0f, 0f, -3.85f), 3.2f, 0.08f, 8, intake, intake, intake, intake, MathF.PI / 8f);
        AddOctahedron(b, new Vector3(0f, 0f, -3.9f), new Vector3(2.1f, 2.1f, 1.3f), core, Palette.Hex(0x205030));
        for (int i = 0; i < 8; i++)
        {
            float angle = (i * MathF.Tau / 8f) + (frame * 0.2f);
            Vector3 root = new(MathF.Cos(angle) * 3.6f, MathF.Sin(angle) * 3.6f, -3.8f);
            AddSpike(b, root, root * 0.72f + new Vector3(0f, 0f, -1.3f), 0.35f, Palette.Hex(0xB8B8C0), dark);
        }

        return b.Build();
    }

    /// <summary>A laser arm pointing up (+Y): sealed (0), firing (1), or open and flashing (2, 3).</summary>
    public static MeshData HarvesterArm(int frame)
    {
        var b = new MeshBuilder();
        Vector4 armour = Palette.Hex(0x7A7460), armourTop = Palette.Hex(0x9A9478), dark = Palette.Hex(0x2A2820), trim = Palette.Hex(0xE0A020);
        Vector4 emitter = frame == 1 ? Palette.Glow(1f, 0.85f, 0.9f) : Palette.Glow(1f, 0.25f, 0.5f);
        Vector4 vent = frame switch
        {
            2 => Palette.Glow(1f, 0.55f, 0.1f),
            3 => Palette.Glow(1f, 1f, 0.7f),
            _ => Palette.Hex(0x3A3428),
        };

        // Boom from the hull out to the emitter head.
        b.AddBox(new Vector3(-1.1f, -3.5f, -1.2f), new Vector3(1.1f, 2.5f, 1.2f), armour, armourTop);
        b.AddBox(new Vector3(-1.4f, -1.5f, -1.4f), new Vector3(1.4f, -0.5f, 1.4f), trim);

        // Vents down the boom's front: they glow when the arm is open.
        for (int i = 0; i < 3; i++)
        {
            float y = -3f + (i * 1.7f);
            b.AddBox(new Vector3(-0.8f, y, -1.35f), new Vector3(0.8f, y + 0.8f, -1.2f), vent);
        }

        // Emitter head: a block with three barrels pointing at the player.
        b.AddBox(new Vector3(-1.8f, 2.5f, -1.8f), new Vector3(1.8f, 4.6f, 1.6f), armour, armourTop);
        foreach (float x in new[] { -0.9f, 0f, 0.9f })
        {
            b.AddBox(new Vector3(x - 0.25f, 3.3f, -3.2f), new Vector3(x + 0.25f, 3.8f, -1.8f), dark);
            b.AddBox(new Vector3(x - 0.3f, 3.25f, -3.4f), new Vector3(x + 0.3f, 3.85f, -3.2f), emitter);
        }

        AddSpike(b, new Vector3(0f, 4.6f, 0f), new Vector3(0f, 6.2f, 0.4f), 0.6f, trim, dark);
        return b.Build();
    }

    // ---- Battlecruiser ------------------------------------------------------------------------------------

    /// <summary>A hull section's look for each <see cref="HullLook"/>, in a unit cube (stretched to size when drawn).</summary>
    public static MeshData HullSection(HullLook look)
    {
        var b = new MeshBuilder();
        Vector4 steel = Palette.Hex(0x5A6070), steelTop = Palette.Hex(0x707888), dark = Palette.Hex(0x262A34), panel = Palette.Hex(0x4A505E);
        Vector4 blue = Palette.Glow(0.35f, 0.75f, 1f), red = Palette.Glow(1f, 0.2f, 0.15f), amber = Palette.Glow(1f, 0.65f, 0.15f);
        Vector4 yellow = Palette.Hex(0xE0B020), black = Palette.Hex(0x181818);

        void Box(float x0, float y0, float z0, float x1, float y1, float z1, Vector4 colour, Vector4? top = null) =>
            b.AddBox(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), colour, top);

        switch (look)
        {
            case HullLook.Deck:
                Box(-0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0.5f, steel, steelTop);
                for (int i = 0; i < 4; i++)
                {
                    float z = -0.45f + (i * 0.25f);
                    Box(-0.5f, 0.5f, z, 0.5f, 0.505f, z + 0.03f, panel);
                }

                Box(-0.02f, 0.5f, -0.5f, 0.02f, 0.51f, 0.5f, amber);
                Box(-0.35f, 0.5f, -0.5f, -0.33f, 0.508f, 0.5f, dark);
                Box(0.33f, 0.5f, -0.5f, 0.35f, 0.508f, 0.5f, dark);
                break;

            case HullLook.Wall:
            case HullLook.WallAlarm:
                Box(-0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0.5f, dark, steel);
                Vector4 strip = look == HullLook.WallAlarm ? red : blue;
                foreach (float y in new[] { -0.2f, 0.25f })
                {
                    Box(-0.52f, y, -0.5f, 0.52f, y + 0.04f, 0.5f, strip);
                }

                for (int i = 0; i < 5; i++)
                {
                    float z = -0.45f + (i * 0.2f);
                    Box(-0.51f, -0.5f, z, 0.51f, 0.5f, z + 0.03f, panel);
                }

                break;

            case HullLook.Tower:
                Box(-0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0.5f, steel, steelTop);
                for (int i = 0; i < 3; i++)
                {
                    float y = -0.3f + (i * 0.3f);
                    Box(-0.4f, y, -0.52f, 0.4f, y + 0.08f, -0.5f, amber);
                    Box(-0.52f, y, -0.4f, -0.5f, y + 0.08f, 0.4f, blue);
                    Box(0.5f, y, -0.4f, 0.52f, y + 0.08f, 0.4f, blue);
                }

                Box(-0.1f, 0.5f, -0.1f, 0.1f, 0.6f, 0.1f, red);
                break;

            case HullLook.Beam:
                Box(-0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0.5f, dark);
                for (int i = 0; i < 10; i++)
                {
                    float x = -0.5f + (i * 0.1f);
                    Box(x, -0.52f, -0.52f, x + 0.1f, 0.52f, -0.5f, (i & 1) == 0 ? yellow : black);
                    Box(x, -0.52f, 0.5f, x + 0.1f, 0.52f, 0.52f, (i & 1) == 0 ? yellow : black);
                }

                Box(-0.5f, -0.1f, 0.5f, 0.5f, 0.1f, 0.52f, red);
                break;

            case HullLook.Ceiling:
                Box(-0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0.5f, dark);
                for (int i = 0; i < 6; i++)
                {
                    float z = -0.45f + (i * 0.17f);
                    Box(-0.5f, -0.6f, z, 0.5f, -0.5f, z + 0.05f, panel);
                }

                Box(-0.03f, -0.53f, -0.5f, 0.03f, -0.5f, 0.5f, blue);
                break;

            case HullLook.Bulkhead:
                Box(-0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0.5f, Palette.Hex(0x6A6E7A), steel);
                foreach (float z in new[] { -0.53f, 0.5f })
                {
                    Box(-0.5f, -0.5f, z, 0.5f, -0.42f, z + 0.03f, yellow);
                    Box(-0.5f, 0.42f, z, 0.5f, 0.5f, z + 0.03f, yellow);
                    Box(-0.5f, -0.5f, z, -0.44f, 0.5f, z + 0.03f, yellow);
                    Box(0.44f, -0.5f, z, 0.5f, 0.5f, z + 0.03f, yellow);
                    Box(-0.02f, -0.5f, z, 0.02f, 0.5f, z + 0.03f, amber);
                }
                break;

            case HullLook.Engine:
                Box(-0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0.5f, dark);
                for (int i = 0; i < 6; i++)
                {
                    float x = -0.45f + (i * 0.16f);
                    Box(x, -0.4f, -0.52f, x + 0.12f, 0.4f, -0.5f, amber);
                }

                break;

            case HullLook.Floor:
                Box(-0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0.5f, Palette.Hex(0x30343E), panel);
                Box(-0.02f, 0.5f, -0.5f, 0.02f, 0.51f, 0.5f, blue);
                Box(-0.42f, 0.5f, -0.5f, -0.4f, 0.51f, 0.5f, amber);
                Box(0.4f, 0.5f, -0.5f, 0.42f, 0.51f, 0.5f, amber);
                break;

            default:
                // Falling wreckage: scorched plate with glowing edges.
                Box(-0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0.5f, Palette.Hex(0x2A2624), Palette.Hex(0x3A3430));
                Box(-0.52f, -0.1f, -0.52f, 0.52f, 0.1f, 0.52f, Palette.Glow(1f, 0.45f, 0.1f));
                break;
        }

        return b.Build();
    }

    /// <summary>The reactor core: a glowing crystal in a spinning cage, pulsing (frame 1 brighter).</summary>
    public static MeshData CruiserCore(int frame)
    {
        var b = new MeshBuilder();
        Vector4 heart = frame == 0 ? Palette.Glow(0.4f, 0.85f, 1f) : Palette.Glow(0.9f, 1f, 1f);
        Vector4 heartB = frame == 0 ? Palette.Glow(0.2f, 0.5f, 1f) : Palette.Glow(0.5f, 0.85f, 1f);
        Vector4 cage = Palette.Hex(0x50586A), cageDark = Palette.Hex(0x2A2E38);

        AddOctahedron(b, Vector3.Zero, new Vector3(3.6f, 4.6f, 3.6f), heart, heartB);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * MathF.Tau / 6f;
            Vector3 dir = new(MathF.Cos(angle), MathF.Sin(angle), 0f);
            AddBar(b, dir * 4.4f + new Vector3(0f, 0f, -1.2f), dir * 4.4f + new Vector3(0f, 0f, 1.2f), 0.5f, 0.5f, cage);
            Vector3 next = new(MathF.Cos(angle + (MathF.Tau / 6f)), MathF.Sin(angle + (MathF.Tau / 6f)), 0f);
            AddBar(b, dir * 4.4f, next * 4.4f, 0.35f, 0.35f, i % 2 == 0 ? cage : cageDark);
        }

        return b.Build();
    }

    // ---- Robo Warrior -------------------------------------------------------------------------------------

    /// <summary>The mech in each pose: guard (0), katana raised (1), follow-through (2).</summary>
    public static MeshData[] RoboWarriorFrames() => [.. Enumerable.Range(0, RoboWarrior.PoseFrames).Select(RoboWarriorMesh)];

    /// <summary>
    /// The samurai mech, about 24 units tall, centred on its waist: lacquered crimson plate over black, gold trim, a
    /// crested helmet with a visor slot (the visor itself is a separate part), great angled shoulder plates, a plated
    /// skirt, and a long katana in its right hand.
    /// </summary>
    public static MeshData RoboWarriorMesh(int pose)
    {
        var b = new MeshBuilder();
        Vector4 lacquer = Palette.Hex(0xA01C20), lacquerTop = Palette.Hex(0xC8302C), black = Palette.Hex(0x1C1C22), blackTop = Palette.Hex(0x34343E);
        Vector4 gold = Palette.Hex(0xE0B040), steel = Palette.Hex(0x9098A8), edge = Palette.Glow(0.75f, 0.95f, 1f);
        Vector4 thruster = Palette.Glow(1f, 0.5f, 0.15f), wrap = Palette.Hex(0x3A2A60);

        // ---- Legs: armoured thighs and greaves, splayed in a fighting stance -------------------------------
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 hip = new(side * 2.2f, -2.5f, 0f);
            Vector3 knee = new(side * 3.6f, -8f, -1f);
            Vector3 ankle = new(side * 4.4f, -13f, 0.4f);
            AddBar(b, hip, knee, 1.3f, 1.4f, black);
            AddBar(b, knee, ankle, 1.2f, 1.3f, lacquer);
            AddOrientedBox(b, knee + new Vector3(0f, 0f, -1.3f), new Vector3(1.1f, 0f, 0f), new Vector3(0f, 1.2f, 0f), new Vector3(0f, 0f, 0.4f), gold);
            b.AddBox(ankle + new Vector3(-1.6f, -1.2f, -2.4f), ankle + new Vector3(1.6f, 0.2f, 1.6f), black, blackTop);
            b.AddBox(ankle + new Vector3(-1.2f, -1.6f, -1.6f), ankle + new Vector3(1.2f, -1.2f, 1.2f), thruster);
        }

        // ---- Skirt (kusazuri): angled plates round the hips ------------------------------------------------
        b.AddBox(new Vector3(-2.8f, -3f, -1.8f), new Vector3(2.8f, 0f, 1.8f), black, blackTop);
        for (int i = -2; i <= 2; i++)
        {
            float x = i * 1.25f;
            Vector3 top = new(x, -0.5f, -2f), bottom = new(x * 1.35f, -5.2f, -2.9f);
            AddOrientedBox(b, (top + bottom) * 0.5f, new Vector3(0.6f, 0f, 0f), (top - bottom) * 0.5f, new Vector3(0f, 0.1f, -0.25f), (i & 1) == 0 ? lacquer : lacquerTop);
            b.AddBox(new Vector3((x * 1.35f) - 0.6f, -5.4f, -3.1f), new Vector3((x * 1.35f) + 0.6f, -5f, -2.7f), gold);
        }

        // ---- Torso (do): a broad chest tapering to the waist, layered plates ----------------------------
        b.AddBox(new Vector3(-2.4f, 0f, -1.6f), new Vector3(2.4f, 2.5f, 1.6f), black, blackTop);
        Vector3[] chest = [new(-4f, 7f, -2.2f), new(4f, 7f, -2.2f), new(2.6f, 2f, -1.9f), new(-2.6f, 2f, -1.9f)];
        b.AddBox(new Vector3(-3.6f, 2f, -1.8f), new Vector3(3.6f, 7f, 1.8f), lacquer, lacquerTop);
        b.AddQuadFacing(chest[0], chest[1], chest[2], chest[3], lacquerTop, -Vector3.UnitZ);
        for (int i = 0; i < 3; i++)
        {
            float y = 2.6f + (i * 1.4f);
            b.AddBox(new Vector3(-3.3f + (i * 0.2f), y, -2.35f), new Vector3(3.3f - (i * 0.2f), y + 0.25f, -2.1f), gold);
        }

        // ---- Shoulder plates (sode): great angled slabs ----------------------------------------------------
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 centre = new(side * 5.6f, 5.2f, 0f);
            AddOrientedBox(b, centre, new Vector3(side * 1.9f, -0.9f, 0f), new Vector3(0.35f, 0.6f, 0f) * 0.9f + new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 2.2f), lacquer, lacquerTop);
            AddOrientedBox(b, centre + new Vector3(side * 0.3f, -1.6f, 0f), new Vector3(side * 1.7f, -1f, 0f), new Vector3(0.3f, 0.5f, 0f), new Vector3(0f, 0f, 2f), lacquerTop);
            AddBar(b, centre + new Vector3(side * -1.8f, 1.2f, -2.25f), centre + new Vector3(side * 1.8f, -0.6f, -2.25f), 0.2f, 0.12f, gold);
        }

        // ---- Head (kabuto): helmet, face guard, visor slot, crest --------------------------------------------
        b.AddBox(new Vector3(-1.5f, 7f, -1.6f), new Vector3(1.5f, 9.8f, 1.6f), black, blackTop);
        b.AddBox(new Vector3(-1.9f, 9.2f, -2f), new Vector3(1.9f, 10.4f, 2f), lacquer, lacquerTop);
        AddPlate(b, new Vector3(-1.9f, 9.2f, -2f), new Vector3(-3.2f, 8.2f, 0.4f), new Vector3(-1.9f, 9.2f, 2f), lacquer, black);
        AddPlate(b, new Vector3(1.9f, 9.2f, -2f), new Vector3(3.2f, 8.2f, 0.4f), new Vector3(1.9f, 9.2f, 2f), lacquer, black);
        b.AddBox(new Vector3(-1.3f, 7f, -2.1f), new Vector3(1.3f, 7.8f, -1.6f), steel); // face guard
        b.AddBox(new Vector3(-1.75f, 7.85f, -2.25f), new Vector3(1.75f, 8.55f, -1.6f), black); // visor slot surround

        // Crest: a golden V of horns with a disc between them.
        AddBar(b, new Vector3(0f, 10.2f, -2f), new Vector3(-2.6f, 13.6f, -2.6f), 0.22f, 0.12f, gold);
        AddBar(b, new Vector3(0f, 10.2f, -2f), new Vector3(2.6f, 13.6f, -2.6f), 0.22f, 0.12f, gold);
        AddPrism(b, new Vector3(0f, 10.9f, -2.1f), 0.6f, 0.1f, 8, gold, gold, Palette.Glow(1f, 0.3f, 0.2f), gold);

        // ---- Arms and the katana, by pose ------------------------------------------------------------------------
        // Hands: both on the hilt, which moves with the pose; the blade runs from the hilt along the pose's direction.
        (Vector3 hilt, Vector3 bladeDir) = pose switch
        {
            1 => (new Vector3(1f, 11.5f, -2.5f), Vector3.Normalize(new Vector3(-0.35f, 1f, 0.45f))),   // raised overhead
            2 => (new Vector3(-2.8f, -0.5f, -4f), Vector3.Normalize(new Vector3(-0.75f, -0.55f, -0.2f))), // swept down and across
            _ => (new Vector3(2.6f, 2.6f, -4f), Vector3.Normalize(new Vector3(0.45f, 1f, -0.35f))),      // guard: blade up and out
        };

        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 shoulder = new(side * 4.4f, 5.6f, 0f);
            Vector3 hand = hilt + new Vector3(side * 0.6f, -0.4f * side, 0f);
            Vector3 elbow = ((shoulder + hand) * 0.5f) + new Vector3(side * 1.8f, -1.2f, 1f);
            AddBar(b, shoulder, elbow, 0.95f, 0.95f, black);
            AddBar(b, elbow, hand, 0.9f, 0.9f, lacquer);
            AddOrientedBox(b, elbow, new Vector3(0.9f, 0f, 0f), new Vector3(0f, 0.6f, 0f), new Vector3(0f, 0f, 0.9f), gold);
            b.AddBox(hand - new Vector3(0.8f), hand + new Vector3(0.8f), black, blackTop);
        }

        Vector3 guard = hilt + (bladeDir * 1.4f);
        AddBar(b, hilt - (bladeDir * 1.6f), guard, 0.35f, 0.35f, wrap);
        AddOrientedBox(b, guard, Vector3.Normalize(Vector3.Cross(bladeDir, Vector3.UnitZ)) * 1f, bladeDir * 0.2f,
            Vector3.Normalize(Vector3.Cross(Vector3.Cross(bladeDir, Vector3.UnitZ), bladeDir)) * 1f, gold);
        Vector3 tip = guard + (bladeDir * 17f);
        AddBar(b, guard, tip - (bladeDir * 1.2f), 0.45f, 0.12f, steel, Vector3.UnitZ);
        AddBar(b, guard + (bladeDir * 0.5f), tip - (bladeDir * 1.2f), 0.12f, 0.16f, edge, Vector3.UnitZ);
        AddSpike(b, tip - (bladeDir * 1.2f), tip, 0.35f, steel, edge);

        // Back thrusters.
        foreach (float side in new[] { -1f, 1f })
        {
            b.AddBox(new Vector3(side * 1.4f - 0.7f, 3f, 1.8f), new Vector3(side * 1.4f + 0.7f, 6.5f, 3f), black, blackTop);
            b.AddBox(new Vector3(side * 1.4f - 0.5f, 2.6f, 2f), new Vector3(side * 1.4f + 0.5f, 3f, 2.8f), thruster);
        }

        return b.Build();
    }

    /// <summary>The visor slot: dark armour (frame 0), or a glowing eye (1, 2).</summary>
    public static MeshData WarriorVisor(int frame)
    {
        var b = new MeshBuilder();
        Vector4 glow = frame switch
        {
            1 => Palette.Glow(1f, 0.2f, 0.15f),
            2 => Palette.Glow(1f, 0.85f, 0.6f),
            _ => Palette.Hex(0x3A1010),
        };

        b.AddBox(new Vector3(-1.6f, -0.3f, -0.2f), new Vector3(1.6f, 0.3f, 0.2f), glow);
        b.AddBox(new Vector3(-0.5f, -0.45f, -0.25f), new Vector3(0.5f, 0.45f, 0.2f), glow);
        return b.Build();
    }

    /// <summary>A slash wave: a long thin blade of light along X (double-sided so it shows from any side).</summary>
    public static MeshData SlashWave(int frame)
    {
        var b = new MeshBuilder();
        Vector4 core = frame == 0 ? Palette.Glow(0.75f, 1f, 1f) : Palette.Glow(1f, 1f, 1f);
        Vector4 fringe = frame == 0 ? Palette.Glow(0.3f, 0.7f, 1f) : Palette.Glow(0.5f, 0.85f, 1f);
        float half = Enemies.SlashWave.HalfLength, thick = Enemies.SlashWave.HalfThickness;

        // A flat diamond-ended blade in the XY plane, plus a thinner fin in XZ so it reads edge-on too.
        Vector3 l = new(-half, 0f, 0f), r = new(half, 0f, 0f);
        Vector3 up = new(-half * 0.85f, thick, 0f), upR = new(half * 0.85f, thick, 0f);
        Vector3 dn = new(-half * 0.85f, -thick, 0f), dnR = new(half * 0.85f, -thick, 0f);
        AddPlate(b, l, up, dn, fringe, fringe);
        AddPlate(b, r, upR, dnR, fringe, fringe);
        AddPlate(b, up, upR, dnR, core, core);
        AddPlate(b, up, dnR, dn, core, core);
        Vector3 fwd = new(-half * 0.85f, 0f, -thick * 0.8f), fwdR = new(half * 0.85f, 0f, -thick * 0.8f);
        Vector3 back = new(-half * 0.85f, 0f, thick * 0.8f), backR = new(half * 0.85f, 0f, thick * 0.8f);
        AddPlate(b, fwd, fwdR, backR, fringe, fringe);
        AddPlate(b, fwd, backR, back, fringe, fringe);
        return b.Build();
    }
}
