using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Meshes for the Round 7 enemies and their pieces. Like the others they point down -Z (the side the player sees) with
/// their origin at the enemy's <see cref="Enemy.Position"/>; frames follow each enemy's <see cref="Enemy.Frame"/>.
/// </summary>
public static partial class EnemyMeshes
{
    /// <summary>Frames for the Round 7 enemies and their pieces, or null for any other kind.</summary>
    internal static MeshData[]? Round7EnemyFrames(EnemyKind kind) => kind switch
    {
        EnemyKind.StealthShip => StealthShipFrames(),
        EnemyKind.MissileTank => [MissileTank(0), MissileTank(1), MissileTank(2)],
        EnemyKind.Butterfly => [.. Enumerable.Range(0, Enemies.Butterfly.FlapFrames).Select(Butterfly)],
        EnemyKind.MissileAsteroid => [MissileAsteroidRock()],
        EnemyKind.Helicopter => [.. Enumerable.Range(0, Enemies.Helicopter.RotorFrames).Select(Helicopter)],
        EnemyKind.Dino => [Dino(0), Dino(1), Dino(2)],
        EnemyKind.BombTank => [BombTank(red: true), BombTank(red: false)],
        EnemyKind.TankWeakPoint => [GlowCore(bright: false, Palette.Glow(1f, 0.35f, 0.1f), Palette.Glow(1f, 0.8f, 0.3f)),
            GlowCore(bright: true, Palette.Glow(1f, 0.35f, 0.1f), Palette.Glow(1f, 0.8f, 0.3f))],
        EnemyKind.AsteroidLauncher => [AsteroidLauncher(open: false), AsteroidLauncher(open: true)],
        EnemyKind.DinoMouth => [GlowCore(bright: false, Palette.Glow(1f, 0.45f, 0.05f), Palette.Glow(1f, 0.9f, 0.4f)),
            GlowCore(bright: true, Palette.Glow(1f, 0.45f, 0.05f), Palette.Glow(1f, 0.9f, 0.4f))],
        EnemyKind.EnemyPart => [EffectMeshes.Octahedron(Palette.Hex(0x808890), Palette.Hex(0x40444A))],
        _ => null,
    };

    // ---- Stealth ship ---------------------------------------------------------------------------------------

    /// <summary>The stealth ship solid (frame 0), then two shimmer frames: its silhouette flickering in two blues.</summary>
    public static MeshData[] StealthShipFrames()
    {
        MeshData solid = StealthShip();
        return [solid, solid.Recoloured(Palette.Glow(0.3f, 0.5f, 0.8f)), solid.Recoloured(Palette.Glow(0.12f, 0.22f, 0.45f))];
    }

    /// <summary>A flat, dark, faceted wedge with swept wings, a thin cyan canopy and a blue engine slot.</summary>
    public static MeshData StealthShip()
    {
        var b = new MeshBuilder();
        Vector4 top = Palette.Hex(0x2A2E3A), topB = Palette.Hex(0x222530), under = Palette.Hex(0x14161C);
        Vector4 canopy = Palette.Glow(0.3f, 0.85f, 1f), engine = Palette.Glow(0.4f, 0.65f, 1f), trim = Palette.Glow(0.6f, 0.2f, 1f);
        Vector3 centre = new(0f, 0.05f, 0.3f);

        void Tri(Vector3 p, Vector3 q, Vector3 r, Vector4 colour) => b.AddTriangleFacing(p, q, r, colour, ((p + q + r) / 3f) - centre);

        Vector3 nose = new(0f, 0.05f, -2.4f), wingL = new(-2.3f, -0.1f, 1.1f), wingR = new(2.3f, -0.1f, 1.1f);
        Vector3 spine = new(0f, 0.45f, 0.4f), keel = new(0f, -0.3f, 0.5f);
        Vector3 tailL = new(-0.7f, 0f, 1.35f), tailR = new(0.7f, 0f, 1.35f);

        Tri(nose, wingL, spine, top);
        Tri(nose, spine, wingR, topB);
        Tri(wingL, tailL, spine, topB);
        Tri(spine, tailR, wingR, top);
        Tri(tailL, tailR, spine, topB);
        Tri(nose, keel, wingL, under);
        Tri(nose, wingR, keel, under);
        Tri(wingL, keel, tailL, under);
        Tri(keel, wingR, tailR, under);
        Tri(tailL, keel, tailR, under);

        // Canopy sliver, engine slot and wingtip trim.
        b.AddTriangleFacing(new Vector3(0f, 0.36f, -0.9f), new Vector3(-0.22f, 0.4f, 0f), new Vector3(0.22f, 0.4f, 0f), canopy, Vector3.UnitY);
        b.AddBox(new Vector3(-0.45f, -0.08f, 1.32f), new Vector3(0.45f, 0.12f, 1.4f), engine);
        AddSpike(b, wingL, wingL + new Vector3(-0.15f, 0f, 0.7f), 0.08f, trim, trim);
        AddSpike(b, wingR, wingR + new Vector3(0.15f, 0f, 0.7f), 0.08f, trim, trim);
        return b.Build();
    }

    // ---- Missile tank ---------------------------------------------------------------------------------------

    /// <summary>The missile tank: rolling (0), tubes raised to launch (1), or rear hatch up over its glowing core (2).</summary>
    public static MeshData MissileTank(int frame)
    {
        var b = new MeshBuilder();
        Vector4 hull = Palette.Hex(0x55603A), hullTop = Palette.Hex(0x6E7A4C), track = Palette.Hex(0x24261E);
        Vector4 armour = Palette.Hex(0x3E4630), stripe = Palette.Hex(0xE0B020), tube = Palette.Hex(0x3A3E34);
        Vector4 lamp = Palette.Glow(1f, 0.9f, 0.6f), glow = Palette.Glow(1f, 0.45f, 0.1f), warhead = Palette.Hex(0xD03020);

        // Hull, tracks and the thick front plate.
        b.AddBox(new Vector3(-1.8f, -0.9f, -2.2f), new Vector3(1.8f, 0f, 2.2f), hull, hullTop);
        foreach (float side in new[] { -1f, 1f })
        {
            float x0 = side < 0f ? -2.15f : 1.5f;
            b.AddBox(new Vector3(x0, -1.3f, -2.4f), new Vector3(x0 + 0.65f, -0.3f, 2.4f), track);
        }

        b.AddBox(new Vector3(-1.8f, -0.9f, -2.55f), new Vector3(1.8f, -0.1f, -2.2f), armour, hullTop);
        b.AddBox(new Vector3(-1.6f, -0.5f, -2.6f), new Vector3(1.6f, -0.35f, -2.55f), stripe);
        b.AddBox(new Vector3(-1.5f, -0.3f, -2.62f), new Vector3(-1.1f, -0.15f, -2.55f), lamp);
        b.AddBox(new Vector3(1.1f, -0.3f, -2.62f), new Vector3(1.5f, -0.15f, -2.55f), lamp);

        // Turret with a twin missile rack.
        b.AddBox(new Vector3(-1.1f, 0f, -1.1f), new Vector3(1.1f, 0.75f, 1.2f), hull, hullTop);
        foreach (float x in new[] { -0.6f, 0.6f })
        {
            if (frame == 1)
            {
                AddBar(b, new Vector3(x, 0.9f, 0.9f), new Vector3(x, 1.9f, -0.7f), 0.26f, 0.26f, tube);
                AddSpike(b, new Vector3(x, 1.9f, -0.7f), new Vector3(x, 2.2f, -1.1f), 0.2f, warhead, glow);
            }
            else
            {
                b.AddBox(new Vector3(x - 0.27f, 0.75f, -0.6f), new Vector3(x + 0.27f, 1.25f, 1.0f), tube);
                b.AddBox(new Vector3(x - 0.2f, 0.82f, -0.65f), new Vector3(x + 0.2f, 1.18f, -0.6f), warhead);
            }
        }

        if (frame == 2)
        {
            // Rear hatch flung up, the mast lifting the core out of the hull.
            b.AddBox(new Vector3(-1.3f, -0.6f, 2.2f), new Vector3(1.3f, 0f, 2.26f), glow);
            AddBar(b, new Vector3(0f, 0f, 2.1f), new Vector3(0f, 1.7f, 2.9f), 1.2f, 0.08f, armour, Vector3.UnitZ);
            b.AddBox(new Vector3(-0.3f, 0.75f, -0.3f), new Vector3(0.3f, 2.2f, 0.3f), track);
            b.AddBox(new Vector3(-0.4f, 1.6f, -0.4f), new Vector3(0.4f, 1.75f, 0.4f), glow);
        }
        else
        {
            b.AddBox(new Vector3(-1.3f, -0.1f, 1.6f), new Vector3(1.3f, 0.05f, 2.25f), armour);
        }

        return b.Build();
    }

    /// <summary>A glowing weak-point core: a faceted gem with four short spines; brighter on its pulse.</summary>
    public static MeshData GlowCore(bool bright, Vector4 dim, Vector4 hot)
    {
        var b = new MeshBuilder();
        Vector4 core = bright ? hot : dim, cage = Palette.Hex(0x30302C);
        AddOctahedron(b, Vector3.Zero, new Vector3(0.95f), core, bright ? dim : hot);
        foreach (Vector3 axis in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY })
        {
            AddSpike(b, axis * 0.6f, axis * 1.3f, 0.15f, cage, core);
        }

        return b.Build();
    }

    // ---- Butterfly ------------------------------------------------------------------------------------------

    /// <summary>
    /// The butterfly at one point in its flap. It's built as if seen from above, its body upright and its broad wings
    /// facing the player; the wings fold back (away from the player) and open again (frame 0 open to 2 folded).
    /// </summary>
    public static MeshData Butterfly(int frame)
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0x2A1A3A), bodyDark = Palette.Hex(0x160E20), back = Palette.Hex(0x301C40);
        Vector4 fore = Palette.Hex(0x2848C8), hind = Palette.Hex(0xD06020);
        Vector4 spotA = Palette.Glow(0.3f, 1f, 1f), spotB = Palette.Glow(1f, 0.3f, 0.9f), spotC = Palette.Glow(1f, 0.95f, 0.3f);
        Vector4 eye = Palette.Glow(0.6f, 1f, 0.4f);

        AddOctahedron(b, new Vector3(0f, -0.2f, 0f), new Vector3(0.35f, 1.5f, 0.4f), body, bodyDark);
        AddOctahedron(b, new Vector3(0f, 1.45f, -0.05f), new Vector3(0.42f), body, bodyDark);
        b.AddBox(new Vector3(-0.3f, 1.45f, -0.45f), new Vector3(-0.1f, 1.65f, -0.35f), eye);
        b.AddBox(new Vector3(0.1f, 1.45f, -0.45f), new Vector3(0.3f, 1.65f, -0.35f), eye);
        foreach (float side in new[] { -1f, 1f })
        {
            AddSpike(b, new Vector3(0.15f * side, 1.8f, 0f), new Vector3(0.8f * side, 2.8f, -0.3f), 0.06f, bodyDark, spotC);
        }

        float[] angles = [0.15f, 0.6f, 1.1f, 0.6f];
        float angle = angles[frame % angles.Length];
        Vector2[] foreWing = [new(0.3f, 0.1f), new(0.3f, 1.0f), new(2.2f, 2.6f), new(3.4f, 1.6f), new(2.6f, 0.1f)];
        Vector2[] hindWing = [new(0.3f, 0f), new(0.3f, -1f), new(1.4f, -2.6f), new(2.6f, -1.6f), new(2.4f, -0.2f)];

        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 front = new(side * MathF.Sin(angle), 0f, -MathF.Cos(angle));
            Vector3 Wing(Vector2 p, float lift = 0f) =>
                new Vector3(side * p.X * MathF.Cos(angle), p.Y, p.X * MathF.Sin(angle)) + (front * lift);

            void Panel(Vector2[] outline, Vector4 colour)
            {
                for (int i = 1; i < outline.Length - 1; i++)
                {
                    Vector3 p = Wing(outline[0]), q = Wing(outline[i]), r = Wing(outline[i + 1]);
                    b.AddTriangleFacing(p, q, r, colour, front);
                    b.AddTriangleFacing(p, q, r, back, -front);
                }
            }

            void Spot(Vector2 centre, float size, Vector4 colour)
            {
                Vector3 p = Wing(centre + new Vector2(0f, size), 0.03f);
                Vector3 q = Wing(centre + new Vector2(size, -size * 0.6f), 0.03f);
                Vector3 r = Wing(centre + new Vector2(-size, -size * 0.6f), 0.03f);
                b.AddTriangleFacing(p, q, r, colour, front);
            }

            Panel(foreWing, fore);
            Panel(hindWing, hind);
            Spot(new Vector2(2.4f, 1.6f), 0.55f, spotA);
            Spot(new Vector2(1.3f, 1.1f), 0.35f, spotB);
            Spot(new Vector2(1.7f, -1.3f), 0.45f, spotC);
            Spot(new Vector2(1.0f, -0.6f), 0.28f, spotB);
        }

        return b.Build();
    }

    // ---- Missile asteroid -----------------------------------------------------------------------------------

    /// <summary>
    /// A lumpy rock about <see cref="Enemies.MissileAsteroid.RockRadius"/> across its radius, with a steel collar on
    /// top where the missile pod is bolted on.
    /// </summary>
    public static MeshData MissileAsteroidRock()
    {
        var b = new MeshBuilder();
        Vector4 light = Palette.Hex(0x7A6A5A), dark = Palette.Hex(0x4A4038), steel = Palette.Hex(0x5A5E66);
        float r = Enemies.MissileAsteroid.RockRadius;
        float t = (1f + MathF.Sqrt(5f)) * 0.5f;
        Vector3[] v =
        [
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
            new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
            new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        ];
        for (int i = 0; i < v.Length; i++)
        {
            uint h = unchecked((uint)((i + 3) * 0x9E3779B1u) ^ 0x5bd1e995u);
            h ^= h >> 13;
            float bump = 0.8f + ((h % 1000) / 1000f * 0.35f);
            v[i] = Vector3.Normalize(v[i]) * r * bump;
        }

        int[] faces =
        [
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        ];
        for (int f = 0; f < faces.Length; f += 3)
        {
            Vector3 a = v[faces[f]], c = v[faces[f + 1]], d = v[faces[f + 2]];
            b.AddTriangleFacing(a, c, d, ((f / 3) % 3) == 0 ? dark : light, (a + c + d) / 3f);
        }

        b.AddBox(new Vector3(-1.1f, r * 0.75f, -1.6f), new Vector3(1.1f, (r * 0.95f) + 0.05f, 0.6f), steel);
        return b.Build();
    }

    /// <summary>The missile pod, its local up pointing away from the rock: hatch shut (closed) or open on a glow.</summary>
    public static MeshData AsteroidLauncher(bool open)
    {
        var b = new MeshBuilder();
        Vector4 plate = Palette.Hex(0x5A5E66), pod = Palette.Hex(0x7A3A30), podTop = Palette.Hex(0x9A4A3A);
        Vector4 hatch = Palette.Hex(0xE0B020), glow = Palette.Glow(1f, 0.6f, 0.15f), beacon = Palette.Glow(1f, 0.2f, 0.1f);

        b.AddBox(new Vector3(-0.9f, -0.6f, -0.9f), new Vector3(0.9f, -0.25f, 0.9f), plate);
        b.AddBox(new Vector3(-0.65f, -0.25f, -0.65f), new Vector3(0.65f, 0.75f, 0.65f), pod, podTop);
        b.AddBox(new Vector3(-0.15f, 0.75f, 0.45f), new Vector3(0.15f, 1.05f, 0.6f), beacon);
        if (open)
        {
            b.AddBox(new Vector3(-0.5f, 0.75f, -0.5f), new Vector3(0.5f, 0.8f, 0.3f), glow);
            b.AddBox(new Vector3(0.65f, 0.6f, -0.5f), new Vector3(0.8f, 1.5f, 0.3f), hatch);
        }
        else
        {
            b.AddBox(new Vector3(-0.6f, 0.75f, -0.6f), new Vector3(0.6f, 0.9f, 0.35f), hatch);
        }

        return b.Build();
    }

    // ---- Helicopter -----------------------------------------------------------------------------------------

    /// <summary>
    /// The gunship helicopter: a squat armoured cab with stub wings and skids, a tail boom, and a very wide four-blade
    /// rotor at <see cref="Enemies.Helicopter.RotorHeight"/> (red tips mark its reach). Frames turn the rotor.
    /// </summary>
    public static MeshData Helicopter(int frame)
    {
        var b = new MeshBuilder();
        Vector4 hull = Palette.Hex(0x4A5A4A), hullTop = Palette.Hex(0x627662), dark = Palette.Hex(0x222822);
        Vector4 glass = Palette.Glow(0.4f, 0.9f, 1f), blade = Palette.Hex(0x30343A), tip = Palette.Glow(1f, 0.2f, 0.15f);
        Vector4 pod = Palette.Hex(0x3A3A36), lamp = Palette.Glow(1f, 0.95f, 0.75f);
        float rotorY = Enemies.Helicopter.RotorHeight, reach = Enemies.Helicopter.RotorRadius;

        // Cab, nose glass and chin lamp.
        b.AddBox(new Vector3(-1.2f, -1.1f, -1.6f), new Vector3(1.2f, 0.9f, 1.4f), hull, hullTop);
        AddOrientedBox(b, new Vector3(0f, -0.1f, -2f), new Vector3(0.9f, 0f, 0f), new Vector3(0f, 0.75f, 0.15f), new Vector3(0f, -0.2f, 0.5f), dark);
        b.AddBox(new Vector3(-0.8f, 0f, -2.3f), new Vector3(0.8f, 0.55f, -2.2f), glass);
        b.AddBox(new Vector3(-0.25f, -1.05f, -2.15f), new Vector3(0.25f, -0.8f, -1.9f), lamp);

        // Tail boom, fin and tail rotor.
        AddBar(b, new Vector3(0f, 0.2f, 1.3f), new Vector3(0f, 0.5f, 5.2f), 0.3f, 0.35f, hull);
        b.AddBox(new Vector3(-0.08f, 0.3f, 4.6f), new Vector3(0.08f, 1.8f, 5.4f), hullTop);
        AddBar(b, new Vector3(0.12f, 1.2f - 0.9f, 5.1f), new Vector3(0.12f, 1.2f + 0.9f, 5.1f), 0.12f, 0.03f, blade, Vector3.UnitX);

        // Stub wings with rocket pods, and skids.
        b.AddBox(new Vector3(-2.6f, -0.3f, -0.4f), new Vector3(2.6f, -0.1f, 0.6f), hull, hullTop);
        foreach (float side in new[] { -1f, 1f })
        {
            AddPrism(b, new Vector3(2.3f * side, -0.55f, 0f), 0.35f, 0.8f, 6, pod, dark, tip, dark);
            b.AddBox(new Vector3((0.9f * side) - 0.08f, -1.9f, -1.6f), new Vector3((0.9f * side) + 0.08f, -1.75f, 1.4f), dark);
            b.AddBox(new Vector3((0.7f * side) - 0.06f, -1.75f, -0.6f), new Vector3((0.7f * side) + 0.06f, -1.1f, -0.4f), dark);
            b.AddBox(new Vector3((0.7f * side) - 0.06f, -1.75f, 0.6f), new Vector3((0.7f * side) + 0.06f, -1.1f, 0.8f), dark);
        }

        // Mast, hub and rotor: four long flat blades, plus a dashed ring tracing the tips' path.
        b.AddBox(new Vector3(-0.25f, 0.9f, -0.25f), new Vector3(0.25f, rotorY, 0.25f), dark);
        b.AddBox(new Vector3(-0.5f, rotorY - 0.2f, -0.5f), new Vector3(0.5f, rotorY + 0.2f, 0.5f), hull, hullTop);
        float spin = frame * (MathF.PI * 0.5f / Enemies.Helicopter.RotorFrames);
        for (int i = 0; i < 4; i++)
        {
            float a = spin + (i * MathF.PI * 0.5f);
            var dir = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
            Vector3 hub = new Vector3(0f, rotorY, 0f) + (dir * 0.4f);
            AddBar(b, hub, hub + (dir * (reach - 1.4f)), 0.32f, 0.05f, blade, Vector3.UnitY);
            AddBar(b, hub + (dir * (reach - 1.4f)), new Vector3(0f, rotorY, 0f) + (dir * reach), 0.32f, 0.05f, tip, Vector3.UnitY);
        }

        const int Dashes = 16;
        for (int i = 0; i < Dashes; i += 2)
        {
            float a0 = spin + (i * MathF.Tau / Dashes), a1 = a0 + (MathF.Tau / Dashes * 0.6f);
            var p = new Vector3(MathF.Cos(a0) * reach * 0.97f, rotorY - 0.02f, MathF.Sin(a0) * reach * 0.97f);
            var q = new Vector3(MathF.Cos(a1) * reach * 0.97f, rotorY - 0.02f, MathF.Sin(a1) * reach * 0.97f);
            AddBar(b, p, q, 0.08f, 0.02f, dark, Vector3.UnitY);
        }

        return b.Build();
    }

    // ---- Dino -----------------------------------------------------------------------------------------------

    /// <summary>
    /// The robot tyrannosaur: standing jaw shut (0), jaw gaping (1), or mid-hop with its legs tucked (2). Its origin
    /// is the body's centre, <see cref="Enemies.Dino.CentreHeight"/> above its feet; the mouth sits at
    /// <see cref="Enemies.Dino.MouthMount"/>.
    /// </summary>
    public static MeshData Dino(int frame)
    {
        var b = new MeshBuilder();
        Vector4 metal = Palette.Hex(0x4A6050), metalTop = Palette.Hex(0x6A8070), dark = Palette.Hex(0x283028);
        Vector4 joint = Palette.Hex(0x50504C), tooth = Palette.Hex(0xE8E4D8), eye = Palette.Glow(1f, 0.25f, 0.1f);
        Vector4 vent = Palette.Glow(1f, 0.5f, 0.1f), throat = Palette.Hex(0x401010);
        bool open = frame == 1, jumping = frame == 2;
        Vector3 mouth = Enemies.Dino.MouthMount;

        // Torso and neck.
        b.AddBox(new Vector3(-1.3f, -1.2f, -1.4f), new Vector3(1.3f, 1.2f, 1.8f), metal, metalTop);
        b.AddBox(new Vector3(-0.7f, 0.9f, -1.9f), new Vector3(0.7f, mouth.Y, -0.8f), metal, metalTop);

        // Head: the upper jaw lifts and the lower drops when it opens; the mouth part glows between them.
        float upperY = mouth.Y + (open ? 0.45f : 0f), lowerY = mouth.Y - (open ? 0.85f : 0f);
        float front = mouth.Z - 1.2f, rear = mouth.Z + 0.9f;
        b.AddBox(new Vector3(-0.9f, upperY, front), new Vector3(0.9f, upperY + 0.85f, rear), metal, metalTop);
        b.AddBox(new Vector3(-0.8f, lowerY - 0.55f, front + 0.2f), new Vector3(0.8f, lowerY, rear), metal);
        b.AddBox(new Vector3(-0.92f, upperY + 0.45f, front + 0.5f), new Vector3(-0.85f, upperY + 0.7f, front + 0.9f), eye);
        b.AddBox(new Vector3(0.85f, upperY + 0.45f, front + 0.5f), new Vector3(0.92f, upperY + 0.7f, front + 0.9f), eye);
        if (open)
        {
            b.AddBox(new Vector3(-0.7f, lowerY, front + 0.4f), new Vector3(0.7f, upperY, rear - 0.1f), throat);
        }

        for (int i = 0; i < 4; i++)
        {
            float x = -0.6f + (i * 0.4f);
            AddSpike(b, new Vector3(x, upperY, front + 0.15f), new Vector3(x, upperY - 0.35f, front + 0.15f), 0.08f, tooth, tooth);
            AddSpike(b, new Vector3(x, lowerY, front + 0.35f), new Vector3(x, lowerY + 0.3f, front + 0.35f), 0.07f, tooth, tooth);
        }

        // Glowing spines down the back, and the tail.
        for (int i = 0; i < 4; i++)
        {
            float z = -0.8f + (i * 0.8f);
            AddSpike(b, new Vector3(0f, 1.15f, z), new Vector3(0f, 1.9f - (i * 0.1f), z + 0.3f), 0.25f, dark, vent);
        }

        AddSpike(b, new Vector3(0f, 0.2f, 1.6f), new Vector3(0f, 1f, 5.5f), 0.8f, metal, dark);

        // Stubby arms.
        foreach (float side in new[] { -1f, 1f })
        {
            AddBar(b, new Vector3(1f * side, 0.3f, -1.4f), new Vector3(1.1f * side, -0.4f, -2.1f), 0.18f, 0.18f, joint);
        }

        // Legs: planted when standing, tucked up and back mid-hop.
        foreach (float side in new[] { -1f, 1f })
        {
            float x0 = side < 0f ? -1.9f : 1.1f, x1 = x0 + 0.8f;
            b.AddBox(new Vector3(x0, -1.4f, -0.7f), new Vector3(x1, 0.6f, 1f), metal, metalTop);
            if (jumping)
            {
                b.AddBox(new Vector3(x0 + 0.1f, -2.2f, 0.4f), new Vector3(x1 - 0.1f, -1.4f, 1.4f), dark);
                b.AddBox(new Vector3(x0 - 0.1f, -2.5f, 0.1f), new Vector3(x1 + 0.1f, -2.2f, 1.8f), joint);
            }
            else
            {
                b.AddBox(new Vector3(x0 + 0.1f, -2.7f, -0.3f), new Vector3(x1 - 0.1f, -1.4f, 0.6f), dark);
                b.AddBox(new Vector3(x0 - 0.15f, -3f, -1.3f), new Vector3(x1 + 0.15f, -2.7f, 0.7f), joint);
            }
        }

        return b.Build();
    }

    // ---- Bomb tank ------------------------------------------------------------------------------------------

    /// <summary>The small bomb carrier, its beacon and side bands flashing red (red) or white.</summary>
    public static MeshData BombTank(bool red)
    {
        var b = new MeshBuilder();
        Vector4 hull = Palette.Hex(0x3A3A42), hullTop = Palette.Hex(0x50505A), track = Palette.Hex(0x1E1E22);
        Vector4 yellow = Palette.Hex(0xE0B020), black = Palette.Hex(0x161616), bomb = Palette.Hex(0x202028);
        Vector4 flash = red ? Palette.Glow(1f, 0.15f, 0.1f) : Palette.Glow(1f, 1f, 1f);

        b.AddBox(new Vector3(-1.2f, -0.6f, -1.4f), new Vector3(1.2f, 0.1f, 1.4f), hull, hullTop);
        foreach (float side in new[] { -1f, 1f })
        {
            float x0 = side < 0f ? -1.45f : 1.0f;
            b.AddBox(new Vector3(x0, -0.9f, -1.5f), new Vector3(x0 + 0.45f, -0.2f, 1.5f), track);
            b.AddBox(new Vector3(side < 0f ? -1.22f : 1.2f, -0.3f, -1.2f), new Vector3(side < 0f ? -1.2f : 1.22f, -0.05f, 1.2f), flash);
        }

        // Hazard stripes on the front, the bomb in its cradle, and the beacon.
        for (int i = 0; i < 6; i++)
        {
            float x = -1.2f + (i * 0.4f);
            b.AddBox(new Vector3(x, -0.5f, -1.45f), new Vector3(x + 0.4f, -0.1f, -1.4f), (i & 1) == 0 ? yellow : black);
        }

        AddOctahedron(b, new Vector3(0f, 0.45f, 0.4f), new Vector3(0.6f, 0.45f, 0.75f), bomb, hull);
        AddSpike(b, new Vector3(0f, 0.6f, -0.2f), new Vector3(0f, 0.9f, -0.6f), 0.06f, yellow, flash);
        b.AddBox(new Vector3(-0.3f, 0.1f, -1.0f), new Vector3(0.3f, 0.35f, -0.4f), hull, hullTop);
        b.AddBox(new Vector3(-0.22f, 0.35f, -0.92f), new Vector3(0.22f, 0.8f, -0.48f), flash);
        return b.Build();
    }
}
