using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Meshes for the Round 8 bosses and their parts: Silverback, the squid, the magma crab, the Phantom, the Terraformer, the
/// Combiner and the Fang Claw. Bosses face -Z (toward the player). Weak points have three frames per look: shut, open,
/// and open-bright (they flicker between the last two).
/// </summary>
public static partial class EnemyMeshes
{
    private static MeshData[]? Round8BossFrames(EnemyKind kind) => kind switch
    {
        EnemyKind.Silverback => [.. Enumerable.Range(0, Silverback.PoseFrames).Select(SilverbackMesh)],
        EnemyKind.SilverbackFist => [SilverbackFist()],
        EnemyKind.SilverbackLauncher => [SilverbackLauncher(0), SilverbackLauncher(1), SilverbackLauncher(2)],
        EnemyKind.Squid => [SquidBody(0), SquidBody(1), SquidBody(2)],
        EnemyKind.SquidTentacle => [SquidTentacle(0), SquidTentacle(1), SquidTentacle(2)],
        EnemyKind.SquidEye => [SquidEye(0), SquidEye(1), SquidEye(2)],
        EnemyKind.LavaCrab => [LavaCrabBody(false), LavaCrabBody(true)],
        EnemyKind.CrabClaw => [.. Enumerable.Range(0, 6).Select(i => CrabClaw(i / 3 == 0 ? 1f : -1f, i % 3))],
        EnemyKind.CrabHead => [CrabHead(0), CrabHead(1), CrabHead(2)],
        EnemyKind.Phantom => [PhantomMesh(false), PhantomMesh(true)],
        EnemyKind.PhantomCore => [PhantomCore(0), PhantomCore(1), PhantomCore(2)],
        EnemyKind.Terraformer => [.. Enumerable.Range(0, 4).Select(TerraformerMesh)],
        EnemyKind.TerraformerCore => [.. Enumerable.Range(0, 12).Select(i => TerraformerCore(i / 3, i % 3))],
        EnemyKind.Combiner => [CombinerGiant(false), CombinerGiant(true)],
        EnemyKind.CombinerPart => [.. Enumerable.Range(0, CombinerPart.Looks * 2).Select(i => CombinerPiece((CombinerLook)(i % CombinerPart.Looks), i >= CombinerPart.Looks)), CombinerFist()],
        EnemyKind.CombinerJoint => [CombinerJoint(0), CombinerJoint(1), CombinerJoint(2)],
        EnemyKind.FangClaw => [FangClawMesh(false), FangClawMesh(true)],
        EnemyKind.FangClawPart => [.. Enumerable.Range(0, 9).Select(i => FangClawPart(i / 3, i % 3))],
        _ => null,
    };

    /// <summary>The weak-point colour for a part's state: shut (armour), open, open-bright.</summary>
    private static Vector4 WeakGlow(int state, Vector4 shut) => state switch
    {
        0 => shut,
        1 => Palette.Glow(1f, 0.35f, 0.2f),
        _ => Palette.Glow(1f, 0.75f, 0.35f),
    };

    // ---- Silverback --------------------------------------------------------------------------------------------

    /// <summary>
    /// Silverback in a pose: 0 idle (knuckle-walking), 1 crouched, 2 arms up (a tree overhead), 3 arms out with the fists
    /// fired off, 4 roaring with its arms spread. A hulking grey gorilla mech with red armour and glowing red eyes.
    /// </summary>
    public static MeshData SilverbackMesh(int pose)
    {
        var b = new MeshBuilder();
        Vector4 grey = Palette.Hex(0x8A8E96), dark = Palette.Hex(0x5A5E66), red = Palette.Hex(0xC02020), redDark = Palette.Hex(0x801818);
        Vector4 eye = Palette.Glow(1f, 0.2f, 0.15f);
        float crouch = pose == 1 ? -1.5f : 0f;

        // Legs, short and thick.
        foreach (float s in new[] { -1f, 1f })
        {
            AddBar(b, new Vector3(s * 2.6f, -3f + crouch, 0.5f), new Vector3(s * 3f, -6.5f, -0.5f + (pose == 1 ? -1.5f : 0f)), 1.3f, 1.3f, dark);
            b.AddBox(new Vector3((s * 3f) - 1.6f, -8f, -2.2f), new Vector3((s * 3f) + 1.6f, -6.4f, 1f), grey, red);
        }

        // Torso: barrel chest, red plate, hunched back.
        AddOrientedBox(b, new Vector3(0f, 1f + crouch, 0.5f), new Vector3(4.6f, 0f, 0f), new Vector3(0f, 4.2f, 0f), new Vector3(0f, 0.8f, 3f), grey, dark);
        b.AddBox(new Vector3(-3.2f, -1.5f + crouch, -3f), new Vector3(3.2f, 3.5f + crouch, -2.4f), pose == 4 ? Palette.Glow(1f, 0.3f, 0.15f) : red, redDark);
        b.AddBox(new Vector3(-4f, 3.8f + crouch, -1f), new Vector3(4f, 6.2f + crouch, 3.5f), dark, grey);

        // Head: jutting brow, glowing eyes, heavy jaw (open when roaring).
        float hy = 6.4f + crouch;
        b.AddBox(new Vector3(-2.2f, hy, -3.2f), new Vector3(2.2f, hy + 3f, 0f), grey, dark);
        b.AddBox(new Vector3(-2.5f, hy + 2f, -3.8f), new Vector3(2.5f, hy + 2.8f, -2.8f), dark);
        b.AddBox(new Vector3(-1.7f, hy + 1.4f, -3.4f), new Vector3(-0.6f, hy + 1.9f, -3.2f), eye);
        b.AddBox(new Vector3(0.6f, hy + 1.4f, -3.4f), new Vector3(1.7f, hy + 1.9f, -3.2f), eye);
        float jaw = pose == 4 ? -1.2f : 0f;
        b.AddBox(new Vector3(-1.8f, hy - 0.6f + jaw, -3.6f), new Vector3(1.8f, hy + 0.6f + jaw, -1f), red, redDark);
        if (pose == 4)
        {
            b.AddBox(new Vector3(-1.4f, hy - 0.6f, -3.3f), new Vector3(1.4f, hy + 0.6f, -3f), Palette.Glow(1f, 0.5f, 0.2f));
        }

        // Arms: shoulder → elbow → hand, by pose.
        (Vector3 Elbow, Vector3 Hand, bool Fist) arm = pose switch
        {
            1 => (new Vector3(7f, 1f, -1f), new Vector3(7.5f, -7f, -1.5f), true),
            2 => (new Vector3(6f, 8.5f, 0f), new Vector3(4.2f, 12.5f, -1f), true),
            3 => (new Vector3(6.5f, 3f, -3f), new Vector3(6.5f, 1.5f, -6f), false),
            4 => (new Vector3(8.5f, 6f, 0f), new Vector3(10.5f, 9f, 0f), true),
            _ => (new Vector3(6.5f, 0f, -1f), new Vector3(6.2f, -6f, -2f), true),
        };

        foreach (float s in new[] { -1f, 1f })
        {
            var shoulder = new Vector3(s * 5f, 4.8f + crouch, 0f);
            var elbow = arm.Elbow with { X = arm.Elbow.X * s };
            var hand = arm.Hand with { X = arm.Hand.X * s };
            AddOctahedron(b, shoulder, new Vector3(1.8f), red, redDark);
            AddBar(b, shoulder, elbow, 1.4f, 1.4f, grey);
            AddBar(b, elbow, hand, 1.6f, 1.6f, dark);
            AddOctahedron(b, elbow, new Vector3(1.1f), dark, grey);
            if (arm.Fist)
            {
                b.AddBox(hand - new Vector3(1.6f, 1.6f, 1.6f), hand + new Vector3(1.6f, 1.4f, 1.4f), red, grey);
            }
            else
            {
                b.AddBox(hand - new Vector3(0.6f, 0.6f, 0.2f), hand + new Vector3(0.6f, 0.6f, 0.4f), Palette.Glow(1f, 0.4f, 0.2f));
            }
        }

        return b.Build();
    }

    /// <summary>A rocket fist: a red armoured fist, knuckles toward -Z, trailing a cable stub and thruster glow.</summary>
    private static MeshData SilverbackFist()
    {
        var b = new MeshBuilder();
        Vector4 red = Palette.Hex(0xC02020), grey = Palette.Hex(0x8A8E96), dark = Palette.Hex(0x5A5E66);
        b.AddBox(new Vector3(-1.6f, -1.5f, -1.2f), new Vector3(1.6f, 1.5f, 1.4f), red, grey);
        for (int i = 0; i < 4; i++)
        {
            float x = -1.4f + (i * 0.75f);
            b.AddBox(new Vector3(x, -0.6f, -1.8f), new Vector3(x + 0.6f, 1.3f, -1.2f), grey, dark);
        }

        b.AddBox(new Vector3(1.6f, -1.2f, -0.6f), new Vector3(2.2f, 0.2f, 0.8f), grey);
        AddBar(b, new Vector3(0f, 0f, 1.4f), new Vector3(0f, 0f, 3.2f), 0.4f, 0.4f, dark);
        b.AddBox(new Vector3(-0.8f, -0.8f, 1.4f), new Vector3(0.8f, 0.8f, 1.7f), Palette.Glow(1f, 0.55f, 0.2f));
        return b.Build();
    }

    /// <summary>A shoulder missile pod: armoured shut; open, four glowing tubes.</summary>
    private static MeshData SilverbackLauncher(int state)
    {
        var b = new MeshBuilder();
        Vector4 grey = Palette.Hex(0x8A8E96), dark = Palette.Hex(0x5A5E66), red = Palette.Hex(0xC02020);
        b.AddBox(new Vector3(-1.4f, -0.9f, -1.2f), new Vector3(1.4f, 0.9f, 1.4f), grey, red);
        if (state == 0)
        {
            b.AddBox(new Vector3(-1.5f, -1f, -1.5f), new Vector3(1.5f, 1f, -1.2f), dark, red);
            return b.Build();
        }

        Vector4 tube = WeakGlow(state, dark);
        for (int i = 0; i < 4; i++)
        {
            float x = (i & 1) == 0 ? -0.65f : 0.15f, y = i < 2 ? 0.05f : -0.75f;
            b.AddBox(new Vector3(x, y, -1.5f), new Vector3(x + 0.55f, y + 0.6f, -1.2f), tube);
        }

        b.AddBox(new Vector3(-1.5f, 0.9f, -2.2f), new Vector3(1.5f, 1.1f, -1.2f), red);
        return b.Build();
    }

    // ---- Squid ----------------------------------------------------------------------------------------------

    /// <summary>The squid's body: a towering mantle with fins over a bulbous head, rows of glowing lights pulsing.</summary>
    private static MeshData SquidBody(int frame)
    {
        var b = new MeshBuilder();
        Vector4 skin = Palette.Hex(0x3A5A50), skinDark = Palette.Hex(0x24403A), plate = Palette.Hex(0x5A7A70);
        AddOctahedron(b, new Vector3(0f, 9f, 2f), new Vector3(5f, 10f, 5f), skin, skinDark);
        AddPlate(b, new Vector3(4f, 14f, 2f), new Vector3(9f, 19f, 3f), new Vector3(2f, 19f, 2f), plate, skinDark);
        AddPlate(b, new Vector3(-4f, 14f, 2f), new Vector3(-9f, 19f, 3f), new Vector3(-2f, 19f, 2f), plate, skinDark);
        AddBall(b, new Vector3(0f, 0f, -1f), new Vector3(6f, 5f, 5.5f), skin, plate, 4, 10);
        for (int i = 0; i < 6; i++)
        {
            bool lit = ((i + frame) % 3) == 0;
            Vector4 light = lit ? Palette.Glow(0.5f, 1f, 0.8f) : Palette.Glow(0.15f, 0.5f, 0.4f);
            float y = 3f + (i * 2.4f);
            float half = 3.6f - (MathF.Abs(y - 9f) * 0.25f);
            b.AddBox(new Vector3(-half, y, -2.5f + (MathF.Abs(y - 9f) * 0.35f)), new Vector3(half, y + 0.5f, -2.2f + (MathF.Abs(y - 9f) * 0.35f)), light);
        }

        return b.Build();
    }

    /// <summary>A tentacle hanging from its root (the origin) down to about -14, curling forward at the tip.</summary>
    private static MeshData SquidTentacle(int state)
    {
        var b = new MeshBuilder();
        Vector4 skin = Palette.Hex(0x3A5A50), dark = Palette.Hex(0x24403A);
        Vector4 sucker = WeakGlow(state, Palette.Hex(0x8AA090));
        Vector3 prev = Vector3.Zero;
        for (int i = 1; i <= 7; i++)
        {
            float t = i / 7f;
            var next = new Vector3(MathF.Sin(t * 2f) * 1.2f, -t * 14f, -t * t * 4f);
            float w = 1.3f - (t * 0.9f);
            AddBar(b, prev, next, w, w, (i & 1) == 0 ? skin : dark);
            AddOctahedron(b, (prev + next) * 0.5f + new Vector3(0f, 0f, -w), new Vector3(w * 0.5f), sucker, sucker);
            prev = next;
        }

        return b.Build();
    }

    /// <summary>The squid's great eye: an armoured lid when shut; open, a glowing iris with a slit pupil.</summary>
    private static MeshData SquidEye(int state)
    {
        var b = new MeshBuilder();
        if (state == 0)
        {
            AddBall(b, Vector3.Zero, new Vector3(2.6f, 2.2f, 1.6f), Palette.Hex(0x5A7A70), Palette.Hex(0x3A5A50), 3, 10);
            b.AddBox(new Vector3(-2.6f, -0.15f, -1.7f), new Vector3(2.6f, 0.15f, -1.4f), Palette.Hex(0x24403A));
            return b.Build();
        }

        AddBall(b, Vector3.Zero, new Vector3(2.6f, 2.2f, 1.6f), Palette.Hex(0xE8E8D8), Palette.Hex(0xD0D0C0), 3, 10);
        AddRing(b, Vector3.Zero, 0f, 1.6f, 12, WeakGlow(state, default), Palette.Glow(1f, 0.85f, 0.2f), -1.65f);
        b.AddBox(new Vector3(-0.25f, -1.3f, -1.75f), new Vector3(0.25f, 1.3f, -1.7f), Palette.Hex(0x101010));
        return b.Build();
    }

    // ---- Magma crab -----------------------------------------------------------------------------------------

    /// <summary>The crab's shell: a vast spiked dome with glowing cracks and legs reaching down into the lava.</summary>
    private static MeshData LavaCrabBody(bool risen)
    {
        var b = new MeshBuilder();
        Vector4 shell = Palette.Hex(0x6A1E10), dark = Palette.Hex(0x2A1410), crack = Palette.Glow(1f, 0.45f, 0.1f);
        AddBall(b, Vector3.Zero, new Vector3(9f, 4.5f, 7f), shell, dark, 4, 12);
        for (int i = 0; i < 7; i++)
        {
            float x = -6f + (i * 2f);
            AddSpike(b, new Vector3(x, 3.6f - (MathF.Abs(x) * 0.2f), 0f), new Vector3(x * 1.1f, 6.2f - (MathF.Abs(x) * 0.25f), 1f), 0.7f, dark, shell);
        }

        for (int i = 0; i < 5; i++)
        {
            float x = -6f + (i * 3f);
            b.AddBox(new Vector3(x, 1.5f, -6.4f + (MathF.Abs(x) * 0.15f)), new Vector3(x + 1.6f, 1.8f, -6.1f + (MathF.Abs(x) * 0.15f)), crack);
        }

        foreach (float s in new[] { -1f, 1f })
        {
            for (int l = 0; l < 3; l++)
            {
                var root = new Vector3(s * 7.5f, -1f, -3f + (l * 3f));
                var knee = root + new Vector3(s * 4f, 3f, 0f);
                AddBar(b, root, knee, 0.8f, 0.8f, shell);
                AddBar(b, knee, knee + new Vector3(s * 2f, -8f, 0f), 0.6f, 0.6f, dark);
            }

            // Eye stalks, up when it's surfaced.
            var stalk = new Vector3(s * 1.6f, 3f, -5f);
            Vector3 top = stalk + new Vector3(s * 0.4f, risen ? 4f : 2.2f, -0.5f);
            AddBar(b, stalk, top, 0.3f, 0.3f, shell);
            AddOctahedron(b, top, new Vector3(0.6f), Palette.Glow(1f, 0.8f, 0.2f), Palette.Hex(0x101010));
        }

        return b.Build();
    }

    /// <summary>A claw arm reaching out to the <paramref name="side"/> (+1 for local +x) from its root at the origin.</summary>
    private static MeshData CrabClaw(float side, int state)
    {
        var b = new MeshBuilder();
        Vector4 shell = Palette.Hex(0x7A2414), dark = Palette.Hex(0x2A1410), joint = WeakGlow(state, Palette.Hex(0x4A1A10));
        var elbow = new Vector3(side * 3.5f, 2.5f, -1.5f);
        var wrist = new Vector3(side * 5f, 6f, -3f);
        AddBar(b, Vector3.Zero, elbow, 1.2f, 1.2f, shell);
        AddBar(b, elbow, wrist, 1f, 1f, dark);
        AddOctahedron(b, elbow, new Vector3(1.3f), joint, joint);
        AddOctahedron(b, wrist, new Vector3(1.2f), joint, joint);

        // The pincer: a heavy lower jaw and a hooked upper.
        AddOrientedBox(b, wrist + new Vector3(side * 1.2f, 1.6f, -1.2f), new Vector3(side * 1.6f, 0f, 0f), new Vector3(0f, 2.2f, 0f), new Vector3(0f, 0f, 1.4f), shell, dark);
        AddSpike(b, wrist + new Vector3(side * 0.2f, 3.8f, -1.2f), wrist + new Vector3(side * -1.2f, 6f, -2.4f), 0.8f, shell, dark);
        AddSpike(b, wrist + new Vector3(side * 2.2f, 3.6f, -1.2f), wrist + new Vector3(side * 0.6f, 6.4f, -2.6f), 0.7f, dark, shell);
        if (state > 0)
        {
            b.AddBox(wrist + new Vector3(-0.6f, 0.6f, -2.8f), wrist + new Vector3(0.6f, 1.8f, -2.5f), joint);
        }

        return b.Build();
    }

    /// <summary>The crab's head: armoured shut; open, a glowing maw between mandibles.</summary>
    private static MeshData CrabHead(int state)
    {
        var b = new MeshBuilder();
        Vector4 shell = Palette.Hex(0x6A1E10), dark = Palette.Hex(0x2A1410);
        b.AddBox(new Vector3(-2.6f, -1.4f, -1.6f), new Vector3(2.6f, 1.4f, 1.6f), shell, dark);
        Vector4 maw = WeakGlow(state, dark);
        b.AddBox(new Vector3(-1.6f, -0.8f, -1.9f), new Vector3(1.6f, 0.6f, -1.6f), maw);
        AddSpike(b, new Vector3(-1.4f, -1f, -1.6f), new Vector3(-0.6f, -2.4f, -2.6f), 0.4f, dark, shell);
        AddSpike(b, new Vector3(1.4f, -1f, -1.6f), new Vector3(0.6f, -2.4f, -2.6f), 0.4f, dark, shell);
        return b.Build();
    }

    // ---- Phantom --------------------------------------------------------------------------------------------

    /// <summary>The Phantom: a wraith ship of black hull and long scythe wings, its edges glowing violet when lit.</summary>
    private static MeshData PhantomMesh(bool lit)
    {
        var b = new MeshBuilder();
        Vector4 hull = Palette.Hex(0x1A1028), dark = Palette.Hex(0x0C0814);
        Vector4 edge = lit ? Palette.Glow(0.75f, 0.5f, 1f) : Palette.Glow(0.3f, 0.15f, 0.5f);
        AddOctahedron(b, Vector3.Zero, new Vector3(2.6f, 2f, 6f), hull, dark);
        foreach (float s in new[] { -1f, 1f })
        {
            AddPlate(b, new Vector3(s * 1.6f, 0.6f, -2f), new Vector3(s * 11f, 4f, 3f), new Vector3(s * 2f, 0f, 3f), hull, dark);
            AddPlate(b, new Vector3(s * 11f, 4f, 3f), new Vector3(s * 12f, -2f, 0f), new Vector3(s * 8f, 1.5f, 2f), dark, hull);
            AddBar(b, new Vector3(s * 1.6f, 0.6f, -2f), new Vector3(s * 11f, 4f, 3f), 0.15f, 0.15f, edge);
            for (int i = 0; i < 3; i++)
            {
                AddSpike(b, new Vector3(s * (3f + (i * 2.5f)), 0.5f + (i * 0.8f), 2.6f), new Vector3(s * (3.5f + (i * 2.5f)), -3f - i, 6f), 0.3f, dark, edge);
            }
        }

        AddSpike(b, new Vector3(0f, 0f, -5f), new Vector3(0f, -0.3f, -9f), 0.8f, hull, edge);
        b.AddBox(new Vector3(-1.2f, 0.6f, -4.2f), new Vector3(1.2f, 1f, -3.9f), edge);
        return b.Build();
    }

    /// <summary>The Phantom's core: a dark orb shut; open, a blazing white-violet star.</summary>
    private static MeshData PhantomCore(int state)
    {
        var b = new MeshBuilder();
        if (state == 0)
        {
            AddBall(b, Vector3.Zero, new Vector3(1.8f), Palette.Hex(0x1A1028), Palette.Hex(0x2A1A3A), 3, 8);
            return b.Build();
        }

        Vector4 a = state == 1 ? Palette.Glow(0.85f, 0.7f, 1f) : Palette.Glow(1f, 0.95f, 1f);
        AddBall(b, Vector3.Zero, new Vector3(2f), a, Palette.Glow(0.6f, 0.4f, 1f), 3, 8);
        for (int i = 0; i < 8; i++)
        {
            float t = i * MathF.Tau / 8f;
            AddSpike(b, new Vector3(MathF.Cos(t), MathF.Sin(t), 0f) * 1.6f, new Vector3(MathF.Cos(t), MathF.Sin(t), 0f) * (3.4f + (i % 2)), 0.25f, a, Palette.Glow(0.6f, 0.4f, 1f));
        }

        return b.Build();
    }

    // ---- Terraformer ----------------------------------------------------------------------------------------

    private static Vector4 TerraAccent(int phase) => phase switch
    {
        0 => Palette.Glow(0.6f, 0.85f, 1f),
        1 => Palette.Glow(1f, 0.45f, 0.1f),
        2 => Palette.Glow(0.25f, 0.6f, 1f),
        _ => Palette.Glow(0.45f, 1f, 0.35f),
    };

    /// <summary>The Terraformer: a great ring on a central housing, with four emitter pods glowing in its world's colour.</summary>
    private static MeshData TerraformerMesh(int phase)
    {
        var b = new MeshBuilder();
        Vector4 metal = Palette.Hex(0x6A707C), dark = Palette.Hex(0x40454F), accent = TerraAccent(phase);
        AddRing(b, Vector3.Zero, 7.2f, 9f, 24, metal, dark, -0.8f);
        AddRing(b, Vector3.Zero, 7.2f, 9f, 24, dark, metal, 0.8f);
        AddRing(b, Vector3.Zero, 9f, 9.4f, 24, accent, dark, -0.9f);
        AddPrism(b, new Vector3(0f, 0f, 2f), 4f, 1.6f, 8, metal, dark, dark, metal);
        for (int i = 0; i < 4; i++)
        {
            float t = (i * MathF.Tau / 4f) + (MathF.PI / 4f);
            var dir = new Vector3(MathF.Cos(t), MathF.Sin(t), 0f);
            AddBar(b, dir * 4f, dir * 7.4f, 0.6f, 0.6f, dark);
            AddOctahedron(b, dir * 9.8f, new Vector3(1.6f), metal, accent);
            AddSpike(b, dir * 10.6f, dir * 13f, 0.5f, accent, metal);
        }

        return b.Build();
    }

    /// <summary>The Terraformer's core for a <paramref name="phase"/>: iris shutters when shut; open, an orb in the world's colour.</summary>
    private static MeshData TerraformerCore(int phase, int state)
    {
        var b = new MeshBuilder();
        if (state == 0)
        {
            AddPrism(b, Vector3.Zero, 3f, 0.6f, 8, Palette.Hex(0x40454F), Palette.Hex(0x565C6A), Palette.Hex(0x30343C), Palette.Hex(0x30343C), MathF.PI / 8f);
            for (int i = 0; i < 4; i++)
            {
                float t = i * MathF.Tau / 4f;
                AddBar(b, Vector3.Zero, new Vector3(MathF.Cos(t), MathF.Sin(t), -0.7f) * 2.8f, 0.12f, 0.1f, Palette.Hex(0x202428));
            }

            return b.Build();
        }

        Vector4 accent = TerraAccent(phase);
        AddBall(b, Vector3.Zero, new Vector3(2.6f), accent, state == 2 ? Palette.Glow(1f, 1f, 1f) : accent, 3, 10);
        AddRing(b, Vector3.Zero, 2.8f, 3.4f, 16, Palette.Hex(0x40454F), Palette.Hex(0x565C6A));
        return b.Build();
    }

    // ---- Combiner -------------------------------------------------------------------------------------------

    private static (Vector4 Leg, Vector4 Arm, Vector4 Torso, Vector4 Trim, Vector4 Dark) CombinerColours(bool knockedOut) => knockedOut
        ? (Palette.Hex(0x3A3E48), Palette.Hex(0x4A4448), Palette.Hex(0x5A5C60), Palette.Hex(0x4A4A40), Palette.Hex(0x22242A))
        : (Palette.Hex(0x2A50B0), Palette.Hex(0xC02828), Palette.Hex(0xE0E0D8), Palette.Hex(0xE0B020), Palette.Hex(0x2A2E36));

    /// <summary>
    /// The giant robot the five machines make, a hero mecha: a broad V-chest in white and gold round a glowing core,
    /// armoured red arms under big pauldrons, blue legs with knee guards and heavy boots, swept wings, and a helmet with
    /// a gold V-fin over a visor. Its shoulder and hip joints sit exposed in front (see <c>Combiner.JointMounts</c>).
    /// </summary>
    private static MeshData CombinerGiant(bool flaring)
    {
        var b = new MeshBuilder();
        (Vector4 leg, Vector4 arm, Vector4 torso, Vector4 trim, Vector4 dark) = CombinerColours(false);
        Vector4 eye = flaring ? Palette.Glow(1f, 0.9f, 0.4f) : Palette.Glow(0.4f, 0.9f, 1f);
        Vector4 coreGlow = flaring ? Palette.Glow(1f, 0.95f, 0.6f) : Palette.Glow(1f, 0.7f, 0.2f);
        Vector4 jet = Palette.Glow(0.5f, 0.8f, 1f);
        Vector4 legDark = Palette.Hex(0x1A2E6A), armDark = Palette.Hex(0x761414), torsoDark = Palette.Hex(0xA8A8A0);

        // ---- Core body: pelvis, waist, abdomen, a broad chest that narrows to the waist.
        b.AddBox(new Vector3(-3.4f, -4.6f, -2f), new Vector3(3.4f, -2.2f, 2f), dark, legDark);
        b.AddBox(new Vector3(-1.2f, -4.4f, -2.4f), new Vector3(1.2f, -2.6f, -2f), trim);
        b.AddBox(new Vector3(-2.3f, -2.2f, -1.8f), new Vector3(2.3f, 0.6f, 1.8f), dark);
        for (int i = 0; i < 3; i++)
        {
            float y = -1.8f + (i * 0.85f);
            b.AddBox(new Vector3(-2f, y, -2.1f), new Vector3(2f, y + 0.6f, -1.8f), torsoDark);
        }

        AddOrientedBox(b, new Vector3(0f, 5.4f, 0.2f), new Vector3(6.2f, 0f, 0f), new Vector3(0f, 3f, 0f), new Vector3(0f, 0f, 3f), torso, torsoDark);
        AddOrientedBox(b, new Vector3(0f, 2f, 0.2f), new Vector3(3.6f, 0f, 0f), new Vector3(0f, 1.6f, 0f), new Vector3(0f, 0f, 2.5f), torso, torsoDark);

        // The V on the chest: gold plates sweeping down from the collar to the core.
        AddPlate(b, new Vector3(-6f, 8.2f, -3.05f), new Vector3(-1.4f, 3.4f, -3.2f), new Vector3(-3.6f, 8.2f, -3.05f), trim, trim);
        AddPlate(b, new Vector3(6f, 8.2f, -3.05f), new Vector3(3.6f, 8.2f, -3.05f), new Vector3(1.4f, 3.4f, -3.2f), trim, trim);
        b.AddBox(new Vector3(-1.5f, 3.6f, -3.6f), new Vector3(1.5f, 6.4f, -3f), dark);
        b.AddBox(new Vector3(-1f, 4.1f, -3.8f), new Vector3(1f, 5.9f, -3.5f), coreGlow);
        for (int i = 0; i < 3; i++)
        {
            float y = 6.8f - (i * 0.7f);
            b.AddBox(new Vector3(-5.2f, y, -3.15f), new Vector3(-3f, y + 0.3f, -3f), dark);
            b.AddBox(new Vector3(3f, y, -3.15f), new Vector3(5.2f, y + 0.3f, -3f), dark);
        }

        // ---- Head: collar, helmet, visor, face guard, the gold V-fin and a crest.
        b.AddBox(new Vector3(-2.2f, 8.4f, -1.6f), new Vector3(2.2f, 9.6f, 1.8f), dark);
        b.AddBox(new Vector3(-1.9f, 9.4f, -1.9f), new Vector3(1.9f, 12.6f, 1.9f), torso, torsoDark);
        b.AddBox(new Vector3(-2.1f, 9.2f, -1.2f), new Vector3(-1.7f, 11.6f, 1.6f), trim);
        b.AddBox(new Vector3(1.7f, 9.2f, -1.2f), new Vector3(2.1f, 11.6f, 1.6f), trim);
        b.AddBox(new Vector3(-1.5f, 10.9f, -2.15f), new Vector3(1.5f, 11.5f, -1.85f), eye);
        b.AddBox(new Vector3(-1f, 9.4f, -2.2f), new Vector3(1f, 10.5f, -1.85f), Palette.Hex(0xA61E1E));
        AddSpike(b, new Vector3(-0.3f, 12.1f, -2f), new Vector3(-3.4f, 15.2f, -1.4f), 0.35f, trim, trim);
        AddSpike(b, new Vector3(0.3f, 12.1f, -2f), new Vector3(3.4f, 15.2f, -1.4f), 0.35f, trim, trim);
        b.AddBox(new Vector3(-0.5f, 11.7f, -2.3f), new Vector3(0.5f, 12.5f, -1.9f), Palette.Hex(0xA61E1E));
        AddSpike(b, new Vector3(0f, 12.6f, 0.4f), new Vector3(0f, 14f, 1.8f), 0.4f, torso, torsoDark);

        foreach (float s in new[] { -1f, 1f })
        {
            // ---- Wings: swept back and up from behind the shoulders, with a jet under each.
            AddPlate(b, new Vector3(s * 3f, 8.4f, 2.8f), new Vector3(s * 12.5f, 14.5f, 5.5f), new Vector3(s * 6f, 5f, 3.2f), dark, trim);
            AddPlate(b, new Vector3(s * 5f, 7.6f, 3.1f), new Vector3(s * 11f, 11f, 5f), new Vector3(s * 7f, 4.6f, 3.4f), Palette.Hex(0xA61E1E), armDark);
            b.AddBox(new Vector3((s * 4f) - 0.8f, 3f, 3f), new Vector3((s * 4f) + 0.8f, 4.4f, 4.6f), dark);
            b.AddBox(new Vector3((s * 4f) - 0.5f, 3.2f, 4.6f), new Vector3((s * 4f) + 0.5f, 4.2f, 4.9f), jet);

            // ---- Arms: a big pauldron, upper arm, elbow, an armoured forearm, a heavy fist.
            AddOrientedBox(b, new Vector3(s * 8.6f, 8.9f, 0f), new Vector3(2.7f, 0f, 0f), new Vector3(0f, 1.5f, 0f), new Vector3(0f, 0f, 3f), arm, armDark);
            b.AddBox(new Vector3((s * 8.6f) - 2.8f, 7.2f, -3.1f), new Vector3((s * 8.6f) + 2.8f, 7.7f, 3.1f), trim);
            AddSpike(b, new Vector3(s * 9.6f, 10.2f, 0f), new Vector3(s * 11.4f, 12.6f, 0f), 0.6f, trim, armDark);
            AddBar(b, new Vector3(s * 8.4f, 7.2f, 0f), new Vector3(s * 8.8f, 2.8f, -0.4f), 1.4f, 1.4f, dark);
            AddBall(b, new Vector3(s * 8.8f, 2.6f, -0.4f), new Vector3(1.4f), dark, legDark, 2, 6);
            AddOrientedBox(b, new Vector3(s * 9.2f, -0.6f, -0.9f), new Vector3(1.6f, 0f, 0f), new Vector3(0f, 2.8f, 0f), new Vector3(0f, 0f, 1.7f), arm, armDark);
            b.AddBox(new Vector3((s * 9.2f) - 1.7f, -1.4f, -2.7f), new Vector3((s * 9.2f) + 1.7f, 0.2f, -2.5f), trim);
            b.AddBox(new Vector3((s * 9.4f) - 1.7f, -6.4f, -2.6f), new Vector3((s * 9.4f) + 1.7f, -3.4f, 0.8f), dark, legDark);
            b.AddBox(new Vector3((s * 9.4f) - 1.3f, -6f, -2.9f), new Vector3((s * 9.4f) + 1.3f, -4.6f, -2.6f), Palette.Hex(0x3A3E48));

            // ---- Skirt plates over the hips.
            AddPlate(b, new Vector3(s * 0.4f, -2.2f, -2.3f), new Vector3(s * 3.6f, -2.2f, -2.1f), new Vector3(s * 2.6f, -5.4f, -2.6f), torso, torsoDark);

            // ---- Legs: thigh, a gold knee guard, a heavy shin flaring into the boot, a foot with a toe cap.
            AddBar(b, new Vector3(s * 3.2f, -4.4f, 0f), new Vector3(s * 3.6f, -9.6f, 0f), 1.9f, 1.9f, leg);
            b.AddBox(new Vector3((s * 3.6f) - 1.5f, -10.8f, -2.4f), new Vector3((s * 3.6f) + 1.5f, -8.6f, -1.3f), trim, legDark);
            AddSpike(b, new Vector3(s * 3.6f, -9.7f, -2.3f), new Vector3(s * 3.6f, -9.7f, -3.8f), 0.5f, trim, legDark);
            AddOrientedBox(b, new Vector3(s * 3.8f, -13.4f, 0f), new Vector3(1.9f, 0f, 0f), new Vector3(0f, 2.9f, 0f), new Vector3(0f, 0f, 2.1f), leg, legDark);
            b.AddBox(new Vector3((s * 3.8f) - 0.5f, -15.6f, -2.25f), new Vector3((s * 3.8f) + 0.5f, -11.2f, -2.05f), trim);
            b.AddBox(new Vector3((s * 3.9f) - 2.3f, -17.6f, -3.2f), new Vector3((s * 3.9f) + 2.3f, -16.2f, 2.4f), dark, legDark);
            b.AddBox(new Vector3((s * 3.9f) - 2f, -17.4f, -4.4f), new Vector3((s * 3.9f) + 2f, -16.4f, -3.2f), Palette.Hex(0xA61E1E));
            b.AddBox(new Vector3((s * 3.9f) - 1f, -17.2f, 2.4f), new Vector3((s * 3.9f) + 1f, -16.6f, 2.7f), jet);
        }

        return b.Build();
    }

    /// <summary>One of the five machines flying alone (or, <paramref name="knockedOut"/>, dark and dead in the water).</summary>
    private static MeshData CombinerPiece(CombinerLook look, bool knockedOut)
    {
        var b = new MeshBuilder();
        (Vector4 leg, Vector4 arm, Vector4 torso, Vector4 trim, Vector4 dark) = CombinerColours(knockedOut);
        Vector4 jet = knockedOut ? dark : Palette.Glow(1f, 0.6f, 0.2f);
        Vector4 eye = knockedOut ? dark : Palette.Glow(0.4f, 0.9f, 1f);
        switch (look)
        {
            case CombinerLook.LeftLeg or CombinerLook.RightLeg:
                AddBar(b, new Vector3(0f, 3f, 0f), new Vector3(0f, -1.5f, 0f), 1.6f, 1.6f, leg);
                AddBar(b, new Vector3(0f, -1.5f, 0f), new Vector3(0f, -4.5f, 0.5f), 1.5f, 1.5f, leg);
                b.AddBox(new Vector3(-1.7f, -6f, -2.5f), new Vector3(1.7f, -4.5f, 1.8f), dark, trim);
                b.AddBox(new Vector3(-1.2f, 3f, -1.2f), new Vector3(1.2f, 4.2f, 1.2f), trim);
                b.AddBox(new Vector3(-0.8f, -5.8f, 1.8f), new Vector3(0.8f, -4.8f, 2.1f), jet);
                b.AddBox(new Vector3(-0.6f, 0f, -1.7f), new Vector3(0.6f, 0.6f, -1.5f), eye);
                break;

            case CombinerLook.LeftArm or CombinerLook.RightArm:
                AddBar(b, new Vector3(0f, 0f, 3f), new Vector3(0f, 0f, -1f), 1.5f, 1.5f, arm);
                b.AddBox(new Vector3(-1.6f, -1.4f, -3.6f), new Vector3(1.6f, 1.4f, -1f), dark, arm);
                b.AddBox(new Vector3(-2f, -1.2f, 2f), new Vector3(2f, 1.2f, 4f), arm, trim);
                AddPlate(b, new Vector3(1.5f, 0f, 1f), new Vector3(3.6f, -0.2f, 3.6f), new Vector3(1.5f, 0f, 3.6f), trim, arm);
                AddPlate(b, new Vector3(-1.5f, 0f, 1f), new Vector3(-3.6f, -0.2f, 3.6f), new Vector3(-1.5f, 0f, 3.6f), trim, arm);
                b.AddBox(new Vector3(-0.8f, -0.6f, 4f), new Vector3(0.8f, 0.6f, 4.3f), jet);
                break;

            default:
                AddOrientedBox(b, Vector3.Zero, new Vector3(4f, 0f, 0f), new Vector3(0f, 3.2f, 0f), new Vector3(0f, 0f, 2.4f), torso, trim);
                b.AddBox(new Vector3(-1.6f, 3.2f, -1.6f), new Vector3(1.6f, 6f, 1.6f), torso, trim);
                b.AddBox(new Vector3(-1.2f, 4.4f, -1.9f), new Vector3(1.2f, 5f, -1.6f), eye);
                b.AddBox(new Vector3(-3f, -1f, -2.7f), new Vector3(3f, 1.5f, -2.4f), trim);
                b.AddBox(new Vector3(-2.5f, -2.5f, 2.4f), new Vector3(2.5f, 2.5f, 2.8f), jet);
                break;
        }

        return b.Build();
    }

    /// <summary>The giant's rocket fist.</summary>
    private static MeshData CombinerFist()
    {
        var b = new MeshBuilder();
        b.AddBox(new Vector3(-1.6f, -1.4f, -1.4f), new Vector3(1.6f, 1.4f, 1.4f), Palette.Hex(0x2A2E36), Palette.Hex(0xC02828));
        b.AddBox(new Vector3(-1.2f, -1f, 1.4f), new Vector3(1.2f, 1f, 2.2f), Palette.Hex(0xC02828));
        b.AddBox(new Vector3(-0.8f, -0.6f, 2.2f), new Vector3(0.8f, 0.6f, 2.5f), Palette.Glow(1f, 0.6f, 0.2f));
        return b.Build();
    }

    /// <summary>A joint of the giant: a grey ball, glowing when open.</summary>
    private static MeshData CombinerJoint(int state)
    {
        var b = new MeshBuilder();
        AddBall(b, Vector3.Zero, new Vector3(2f), WeakGlow(state, Palette.Hex(0x6E7684)), WeakGlow(state, Palette.Hex(0x4A505A)), 3, 8);
        AddRing(b, Vector3.Zero, 2f, 2.6f, 12, Palette.Hex(0xE0B020), Palette.Hex(0x2A2E36), -0.2f);
        return b.Build();
    }

    // ---- Fang Claw ------------------------------------------------------------------------------------------

    /// <summary>
    /// The Fang Claw: Kragg's flagship, about 46 long, nose (and its two claw prongs) toward -Z, a bridge tower aft and
    /// three drive nozzles at the stern (blazing blue-white while the warp drive fires).
    /// </summary>
    private static MeshData FangClawMesh(bool warp)
    {
        var b = new MeshBuilder();
        Vector4 hull = Palette.Hex(0x5A1414), hullDark = Palette.Hex(0x341010), metal = Palette.Hex(0x3A3E48), red = Palette.Hex(0xC02020);
        b.AddBox(new Vector3(-6f, -2f, -12f), new Vector3(6f, 2f, 18f), hull, metal);
        b.AddBox(new Vector3(-4f, -3.2f, -10f), new Vector3(4f, -2f, 16f), hullDark);
        AddOrientedBox(b, new Vector3(0f, 0f, -16f), new Vector3(4f, 0f, 0f), new Vector3(0f, 1.6f, 0f), new Vector3(0f, 0f, 4f), hull, metal);
        foreach (float s in new[] { -1f, 1f })
        {
            AddSpike(b, new Vector3(s * 4.5f, 0f, -12f), new Vector3(s * 3f, 0f, -26f), 1.4f, red, hullDark);
            AddPlate(b, new Vector3(s * 6f, 0f, -6f), new Vector3(s * 12f, -1f, 10f), new Vector3(s * 6f, 0f, 14f), hull, hullDark);
            b.AddBox(new Vector3((s * 6f) - 0.2f, -0.4f, -8f), new Vector3((s * 6f) + 0.2f, 0.4f, 12f), red);
        }

        b.AddBox(new Vector3(-2.4f, 2f, 6f), new Vector3(2.4f, 6.5f, 12f), metal, hull);
        b.AddBox(new Vector3(-2f, 5f, 5.7f), new Vector3(2f, 5.8f, 6f), Palette.Glow(1f, 0.3f, 0.2f));
        AddSpike(b, new Vector3(0f, 6.5f, 9f), new Vector3(0f, 10f, 11f), 0.4f, red, metal);

        // The drive: three nozzles across the stern.
        Vector4 drive = warp ? Palette.Glow(0.8f, 0.95f, 1f) : Palette.Glow(1f, 0.4f, 0.2f);
        for (int i = -1; i <= 1; i++)
        {
            b.AddBox(new Vector3((i * 3.6f) - 1.4f, -1.4f, 18f), new Vector3((i * 3.6f) + 1.4f, 1.4f, 21f), metal);
            b.AddBox(new Vector3((i * 3.6f) - 1f, -1f, 21f), new Vector3((i * 3.6f) + 1f, 1f, 21.3f), drive);
        }

        return b.Build();
    }

    /// <summary>A Fang Claw part: 0 a twin-gun turret, 1 a flank missile battery, 2 the warp drive core.</summary>
    private static MeshData FangClawPart(int look, int state)
    {
        var b = new MeshBuilder();
        Vector4 metal = Palette.Hex(0x3A3E48), dark = Palette.Hex(0x22242A), red = Palette.Hex(0xC02020);
        Vector4 glow = WeakGlow(state, dark);
        switch (look)
        {
            case 0:
                AddBall(b, Vector3.Zero, new Vector3(1.8f, 1.1f, 1.8f), metal, dark, 2, 8);
                AddBar(b, new Vector3(-0.6f, 0.3f, -1f), new Vector3(-0.6f, 0.3f, -3.6f), 0.25f, 0.25f, dark);
                AddBar(b, new Vector3(0.6f, 0.3f, -1f), new Vector3(0.6f, 0.3f, -3.6f), 0.25f, 0.25f, dark);
                b.AddBox(new Vector3(-1f, 0.6f, -1.7f), new Vector3(1f, 1f, -1.4f), state == 0 ? red : glow);
                break;

            case 1:
            {
                // A chunky missile pod standing proud of the flank: red-and-yellow hazard bands, a beacon on top, and
                // six tube mouths that glow warm even shut (hot, ready to fire) and blaze when it's open.
                Vector4 hazard = Palette.Hex(0xE0B020), mouth = state == 0 ? Palette.Glow(1f, 0.45f, 0.15f) : glow;
                b.AddBox(new Vector3(-2.8f, -2.2f, -2.8f), new Vector3(0.4f, 2.2f, 2.8f), metal, red);
                for (int i = 0; i < 4; i++)
                {
                    float z0 = -2.8f + (i * 1.4f);
                    b.AddBox(new Vector3(-2.9f, 2f, z0), new Vector3(0.5f, 2.4f, z0 + 0.7f), (i & 1) == 0 ? hazard : dark);
                }

                b.AddBox(new Vector3(-1.6f, 2.4f, -0.5f), new Vector3(-0.6f, 3.2f, 0.5f), Palette.Glow(1f, 0.75f, 0.2f));
                for (int i = 0; i < 6; i++)
                {
                    float y = (i % 2 == 0) ? -1.4f : 0.4f, z = -2.2f + ((i / 2) * 1.6f);
                    b.AddBox(new Vector3(-3.1f, y, z), new Vector3(-2.8f, y + 1f, z + 1.2f), mouth);
                    b.AddBox(new Vector3(0.4f, y, z), new Vector3(0.7f, y + 1f, z + 1.2f), mouth);
                }

                // Yellow hazard frames down both ends, so it stands out from the dark hull at any angle.
                foreach (float z in (float[])[-3f, 2.8f])
                {
                    b.AddBox(new Vector3(-3f, -2.4f, z), new Vector3(0.6f, 2.4f, z + 0.25f), hazard);
                }

                break;
            }

            default:
                AddBall(b, Vector3.Zero, new Vector3(2.8f), state == 0 ? metal : Palette.Glow(0.7f, 0.9f, 1f), state == 2 ? Palette.Glow(1f, 1f, 1f) : dark, 3, 10);
                if (state == 0)
                {
                    AddRing(b, Vector3.Zero, 1.4f, 3f, 8, dark, red, 2.4f);
                }

                break;
        }

        return b.Build();
    }
}
