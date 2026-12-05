using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Meshes for the Ultra Tank boss. The hull, cones and launchers are drawn lined up with the rail, so local +X is the
/// player's right, +Y up and +Z back toward the player (the hull's front). The hull's origin is on the ground at its
/// centre; a launcher's and a cone's are at their centres (a cone's at its mid-band weak point, point up +Y).
/// </summary>
public static partial class EnemyMeshes
{
    /// <summary>Frames for the Ultra Tank's kinds, or null for any other kind.</summary>
    internal static MeshData[]? UltraTankKindFrames(EnemyKind kind) => kind switch
    {
        // Three tread phases: the belt pattern moves a third of a link each frame.
        EnemyKind.UltraTank => [UltraTankHull(0, wrecked: false, facing: 1f), UltraTankHull(1, wrecked: false, facing: 1f), UltraTankHull(2, wrecked: false, facing: 1f)],

        // 0 dark, 1 thrusters lit, 2 weak point glowing, 3 weak point and tip flaring.
        EnemyKind.TankCone => [UltraTankCone(0), UltraTankCone(1), UltraTankCone(2), UltraTankCone(3)],

        // 0 covered, 1/2 uncovered (pulsing), 3 launching.
        EnemyKind.TankLauncher => [UltraTankLauncher(0), UltraTankLauncher(1), UltraTankLauncher(2), UltraTankLauncher(3)],

        // Wreckage: 0 armour plate, 1 track section, 2 the collapsed hull (built facing -Z, as wreckage faces the player).
        EnemyKind.TankPart => [UltraTankPlate(), UltraTankTreadChunk(), UltraTankHull(0, wrecked: true, facing: -1f)],
        _ => null,
    };

    // ---- Hull --------------------------------------------------------------------------------------------

    /// <summary>
    /// The wide, low hull on its two conveyor tracks: sloped front with hazard stripes and headlights, three launcher
    /// sockets on the deck, fenders over the tracks. <paramref name="treadFrame"/> picks the belt and wheel phase;
    /// <paramref name="wrecked"/> darkens it and puts its lights out; <paramref name="facing"/> -1 mirrors it front to back.
    /// </summary>
    public static MeshData UltraTankHull(int treadFrame, bool wrecked, float facing)
    {
        var b = new MeshBuilder();
        Vector4 armour = wrecked ? Palette.Hex(0x34362C) : Palette.Hex(0x66704A);
        Vector4 armourTop = wrecked ? Palette.Hex(0x40423A) : Palette.Hex(0x808C5C);
        Vector4 armourDark = wrecked ? Palette.Hex(0x26271F) : Palette.Hex(0x48503A);
        Vector4 socket = Palette.Hex(0x22261E);
        Vector4 stripe = wrecked ? Palette.Hex(0x4A4428) : Palette.Hex(0xE0B828);
        Vector4 headlight = wrecked ? Palette.Hex(0x3A3A30) : Palette.Glow(1f, 0.95f, 0.75f);
        Vector4 exhaust = wrecked ? Palette.Hex(0x2A2620) : Palette.Glow(1f, 0.45f, 0.1f);
        Vector4 mast = Palette.Hex(0x30302C);

        Vector3 V(float x, float y, float z) => new(x, y, z * facing);
        void Box(Vector3 a, Vector3 c, Vector4 colour, Vector4? top = null) =>
            b.AddBox(Vector3.Min(V(a.X, a.Y, a.Z), V(c.X, c.Y, c.Z)), Vector3.Max(V(a.X, a.Y, a.Z), V(c.X, c.Y, c.Z)), colour, top);

        // Body and deck.
        Box(new Vector3(-11.8f, 0.6f, -7f), new Vector3(11.8f, 2.4f, 6f), armour);
        Box(new Vector3(-11.8f, 2.4f, -7f), new Vector3(11.8f, UltraTank.DeckHeight, 4.5f), armour, armourTop);

        // Sloped glacis up from the front of the body to the deck, with its side wedges.
        b.AddQuadFacing(V(-11.8f, 2.4f, 6f), V(11.8f, 2.4f, 6f), V(11.8f, UltraTank.DeckHeight, 4.5f), V(-11.8f, UltraTank.DeckHeight, 4.5f),
            armourTop, V(0f, 1f, 1f));
        foreach (float side in new[] { -1f, 1f })
        {
            b.AddTriangleFacing(V(side * 11.8f, 2.4f, 6f), V(side * 11.8f, UltraTank.DeckHeight, 4.5f), V(side * 11.8f, 2.4f, 4.5f),
                armour, V(side, 0f, 0f));
        }

        // Hazard stripes across the front face, slanted.
        for (int i = 0; i < 12; i++)
        {
            float x = -11.3f + (i * 1.95f);
            b.AddQuadFacing(V(x, 0.8f, 6.02f), V(x + 0.7f, 0.8f, 6.02f), V(x + 1.3f, 2.2f, 6.02f), V(x + 0.6f, 2.2f, 6.02f),
                stripe, V(0f, 0f, 1f));
        }

        // Headlights on the glacis.
        foreach (float x in new[] { -8.5f, -6.8f, 6.8f, 8.5f })
        {
            Box(new Vector3(x - 0.6f, 2.55f, 5.0f), new Vector3(x + 0.6f, 2.95f, 5.75f), headlight);
        }

        // Launcher sockets on the deck, and exhausts and aerials at the back.
        for (int i = -1; i <= 1; i++)
        {
            float x = i * UltraTank.LauncherSpacing;
            Box(new Vector3(x - 2.6f, UltraTank.DeckHeight, -2.6f), new Vector3(x + 2.6f, UltraTank.DeckHeight + 0.06f, 2.6f), socket);
        }

        foreach (float side in new[] { -1f, 1f })
        {
            Box(new Vector3((side * 5f) - 1.2f, 1.1f, -7.12f), new Vector3((side * 5f) + 1.2f, 2.0f, -7f), exhaust);
            Box(new Vector3((side * 10.4f) - 0.12f, UltraTank.DeckHeight, -6.2f), new Vector3((side * 10.4f) + 0.12f, UltraTank.DeckHeight + 2.4f, -5.96f), mast);

            // Fender over the track.
            Box(new Vector3(side * 11.8f, 3.0f, -UltraTank.HalfLength), new Vector3(side * UltraTank.HalfWidth, 3.35f, UltraTank.HalfLength),
                armourDark, armour);
            UltraTankTrack(b, side, wrecked ? 0 : treadFrame, wrecked, V);
        }

        return b.Build();
    }

    /// <summary>
    /// One conveyor track: a belt round a six-sided loop with alternating links (shifted a third of a link per frame so
    /// it appears to roll forward over the top), filled sides, and road wheels whose spokes turn with it.
    /// </summary>
    private static void UltraTankTrack(MeshBuilder b, float side, int frame, bool wrecked, Func<float, float, float, Vector3> v)
    {
        const float Inner = 12.2f, Outer = 16f, Pitch = 0.9f;
        Vector4 linkA = wrecked ? Palette.Hex(0x222220) : Palette.Hex(0x34342F);
        Vector4 linkB = wrecked ? Palette.Hex(0x2C2B28) : Palette.Hex(0x5E5B50);
        Vector4 fill = Palette.Hex(0x262622);
        Vector4 hubA = wrecked ? Palette.Hex(0x2E2E2A) : Palette.Hex(0x707468);
        Vector4 hubB = wrecked ? Palette.Hex(0x24241F) : Palette.Hex(0x3C3E36);

        // The loop in (z, y), walked the way the belt moves: over the top front to back, down the back, along the
        // bottom back to front, up the front.
        (float Z, float Y)[] loop = [(7f, 2.9f), (-7f, 2.9f), (-8.2f, 1.5f), (-7f, 0.05f), (7f, 0.05f), (8.2f, 1.5f)];
        var centre = new Vector2(0f, 1.5f);
        float phase = frame * (Pitch * 2f / 3f);
        float travelled = 0f;
        for (int i = 0; i < loop.Length; i++)
        {
            (float z0, float y0) = loop[i];
            (float z1, float y1) = loop[(i + 1) % loop.Length];
            float length = MathF.Sqrt(((z1 - z0) * (z1 - z0)) + ((y1 - y0) * (y1 - y0)));
            Vector2 outward2 = new Vector2((z0 + z1) * 0.5f, (y0 + y1) * 0.5f) - centre;

            float t = 0f;
            while (t < length - 1e-4f)
            {
                // Up to the next link boundary along the belt.
                float s = travelled + t;
                float link = MathF.Floor((s - phase) / Pitch);
                float end = MathF.Min(length, phase + ((link + 1f) * Pitch) - travelled);
                if (end <= t + 1e-4f)
                {
                    end = MathF.Min(length, t + Pitch);
                }

                float za = z0 + ((z1 - z0) * (t / length)), ya = y0 + ((y1 - y0) * (t / length));
                float zb = z0 + ((z1 - z0) * (end / length)), yb = y0 + ((y1 - y0) * (end / length));
                Vector4 colour = (((int)link % 2) + 2) % 2 == 0 ? linkA : linkB;
                b.AddQuadFacing(v(side * Inner, ya, za), v(side * Outer, ya, za), v(side * Outer, yb, zb), v(side * Inner, yb, zb),
                    colour, v(0f, outward2.Y, outward2.X));
                t = end;
            }

            travelled += length;
        }

        // Filled sides of the loop.
        foreach ((float x, float outward) in new[] { (Outer, 1f), (Inner, -1f) })
        {
            Vector3 middle = v(side * x, centre.Y, 0f);
            for (int i = 0; i < loop.Length; i++)
            {
                (float z0, float y0) = loop[i];
                (float z1, float y1) = loop[(i + 1) % loop.Length];
                b.AddTriangleFacing(middle, v(side * x, y0, z0), v(side * x, y1, z1), fill, v(side * outward, 0f, 0f));
            }
        }

        // Road wheels and the end sprockets on the outer side; their spokes turn a sixth of a turn-pair each frame.
        const int Sectors = 8;
        float turn = frame * (MathF.PI / 6f);
        (float Z, float Y, float R)[] wheels = [(-5.6f, 1f, 0.85f), (-2.8f, 1f, 0.85f), (0f, 1f, 0.85f), (2.8f, 1f, 0.85f), (5.6f, 1f, 0.85f), (-7.2f, 1.5f, 1.1f), (7.2f, 1.5f, 1.1f)];
        float wheelX = side * (Outer + 0.06f);
        foreach ((float wz, float wy, float r) in wheels)
        {
            Vector3 hub = v(wheelX, wy, wz);
            for (int k = 0; k < Sectors; k++)
            {
                float a0 = turn + (k * MathF.Tau / Sectors), a1 = turn + ((k + 1) * MathF.Tau / Sectors);
                Vector3 p0 = v(wheelX, wy + (MathF.Sin(a0) * r), wz + (MathF.Cos(a0) * r));
                Vector3 p1 = v(wheelX, wy + (MathF.Sin(a1) * r), wz + (MathF.Cos(a1) * r));
                b.AddTriangleFacing(hub, p0, p1, (k & 1) == 0 ? hubA : hubB, v(side, 0f, 0f));
            }
        }
    }

    // ---- Cone --------------------------------------------------------------------------------------------

    /// <summary>
    /// A cone-shaped ship, point up: an octagonal cone with four base fins, a raised mid-band (the weak point) and a
    /// tip emitter. Frame 0 dark, 1 thrusters lit, 2 the mid-band glowing, 3 the band and the tip flaring.
    /// </summary>
    public static MeshData UltraTankCone(int frame)
    {
        var b = new MeshBuilder();
        Vector4 sideA = Palette.Hex(0x8A98B0), sideB = Palette.Hex(0x5E6A82), fin = Palette.Hex(0x9A3030), under = Palette.Hex(0x2A2E38);
        Vector4 band = frame switch
        {
            >= 3 => Palette.Glow(1f, 0.65f, 1f),
            2 => Palette.Glow(0.95f, 0.25f, 0.8f),
            _ => Palette.Hex(0x4A2038),
        };
        Vector4 tip = frame switch
        {
            >= 3 => Palette.Glow(1f, 0.75f, 0.6f),
            2 => Palette.Glow(0.9f, 0.25f, 0.25f),
            _ => Palette.Hex(0x7A2424),
        };
        Vector4 thruster = frame >= 1 ? Palette.Glow(1f, 0.6f, 0.2f) : Palette.Hex(0x3A2A20);

        const int Sides = 8;
        const float BaseY = -TankCone.BaseBelowCentre, BaseR = 2.4f, ApexY = 3f;
        const float BandLow = -0.35f, BandHigh = 0.35f, BandR = 1.65f, TipY = 2.1f;
        float R(float y) => BaseR * (ApexY - y) / (ApexY - BaseY);
        Vector3 P(int i, float y, float r)
        {
            float angle = (MathF.PI / Sides) + (i * MathF.Tau / Sides);
            return new Vector3(MathF.Cos(angle) * r, y, MathF.Sin(angle) * r);
        }

        // Outward from the axis, tilted up a little to match the cone's slope.
        Vector3 Out(int i) => ((P(i, 0f, 1f) + P(i + 1, 0f, 1f)) * 0.5f) with { Y = 0.35f };

        Vector3 apex = new(0f, ApexY, 0f);
        for (int i = 0; i < Sides; i++)
        {
            Vector4 skin = (i & 1) == 0 ? sideA : sideB;

            // Lower body, upper body, tip.
            b.AddQuadFacing(P(i, BaseY, BaseR), P(i + 1, BaseY, BaseR), P(i + 1, BandLow, R(BandLow)), P(i, BandLow, R(BandLow)), skin, Out(i));
            b.AddQuadFacing(P(i, BandHigh, R(BandHigh)), P(i + 1, BandHigh, R(BandHigh)), P(i + 1, TipY, R(TipY)), P(i, TipY, R(TipY)), skin, Out(i));
            b.AddTriangleFacing(P(i, TipY, R(TipY)), P(i + 1, TipY, R(TipY)), apex, tip, Out(i));

            // The raised mid-band: its face, and the ledges top and bottom.
            b.AddQuadFacing(P(i, BandLow, BandR), P(i + 1, BandLow, BandR), P(i + 1, BandHigh, BandR), P(i, BandHigh, BandR), band, Out(i) with { Y = 0f });
            b.AddQuadFacing(P(i, BandHigh, R(BandHigh)), P(i + 1, BandHigh, R(BandHigh)), P(i + 1, BandHigh, BandR), P(i, BandHigh, BandR), band, Vector3.UnitY);
            b.AddQuadFacing(P(i, BandLow, R(BandLow)), P(i + 1, BandLow, R(BandLow)), P(i + 1, BandLow, BandR), P(i, BandLow, BandR), band, -Vector3.UnitY);

            // Underside, with the thruster ring in the middle.
            b.AddQuadFacing(P(i, BaseY, BaseR), P(i + 1, BaseY, BaseR), P(i + 1, BaseY, 1.2f), P(i, BaseY, 1.2f), under, -Vector3.UnitY);
            b.AddTriangleFacing(new Vector3(0f, BaseY - 0.02f, 0f), P(i, BaseY - 0.02f, 1.2f), P(i + 1, BaseY - 0.02f, 1.2f), thruster, -Vector3.UnitY);
        }

        // Four swept fins round the base, both faces.
        for (int k = 0; k < 4; k++)
        {
            float angle = (MathF.PI / 4f) + (k * MathF.PI / 2f);
            var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
            var across = new Vector3(-dir.Z, 0f, dir.X);
            Vector3 root = (dir * 2.1f) + new Vector3(0f, BaseY + 0.1f, 0f);
            Vector3 high = (dir * 1.6f) + new Vector3(0f, -1.1f, 0f);
            Vector3 tipOut = (dir * 3.3f) + new Vector3(0f, BaseY - 0.4f, 0f);
            b.AddTriangleFacing(root, high, tipOut, fin, across);
            b.AddTriangleFacing(root, high, tipOut, fin, -across);
        }

        return b.Build();
    }

    // ---- Launcher ----------------------------------------------------------------------------------------

    /// <summary>
    /// A squat launcher block: a plasma iris on top between two missile pods, and two plasma barrels poking out the
    /// front. Frame 0 covered (everything dark), 1 uncovered, 2 uncovered and brighter, 3 launching.
    /// </summary>
    public static MeshData UltraTankLauncher(int frame)
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0x434A54), bodyTop = Palette.Hex(0x5A626E), cradle = Palette.Hex(0x30343C), pod = Palette.Hex(0x585E50);
        Vector4 iris = frame switch
        {
            3 => Palette.Glow(1f, 1f, 0.85f),
            2 => Palette.Glow(0.65f, 1f, 0.75f),
            1 => Palette.Glow(0.35f, 1f, 0.5f),
            _ => Palette.Hex(0x263026),
        };
        Vector4 caps = frame switch
        {
            3 => Palette.Glow(1f, 0.8f, 0.4f),
            >= 1 => Palette.Glow(1f, 0.45f, 0.15f),
            _ => Palette.Hex(0x5A1818),
        };

        float h = TankLauncher.HalfHeight;
        b.AddBox(new Vector3(-2.3f, -h, -2.3f), new Vector3(2.3f, 0.3f, 2.3f), body, bodyTop);
        b.AddBox(new Vector3(-1.9f, 0.3f, -1.9f), new Vector3(1.9f, h, 1.9f), cradle, bodyTop);

        // The plasma iris on top.
        const int Sides = 8;
        for (int i = 0; i < Sides; i++)
        {
            float a0 = (MathF.PI / Sides) + (i * MathF.Tau / Sides), a1 = (MathF.PI / Sides) + ((i + 1) * MathF.Tau / Sides);
            b.AddTriangleFacing(new Vector3(0f, h + 0.02f, 0f), new Vector3(MathF.Cos(a0) * 0.95f, h + 0.02f, MathF.Sin(a0) * 0.95f),
                new Vector3(MathF.Cos(a1) * 0.95f, h + 0.02f, MathF.Sin(a1) * 0.95f), iris, Vector3.UnitY);
        }

        // Missile pods either side, their tube caps facing the player.
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * 1.45f;
            b.AddBox(new Vector3(x - 0.42f, h, -1.3f), new Vector3(x + 0.42f, h + 0.7f, 1.3f), pod, bodyTop);
            b.AddBox(new Vector3(x - 0.32f, h + 0.1f, 1.3f), new Vector3(x + 0.32f, h + 0.6f, 1.34f), caps);

            // Plasma barrels out the front, glowing at the muzzle.
            float bx = side * 0.9f;
            b.AddBox(new Vector3(bx - 0.28f, -0.35f, 2.3f), new Vector3(bx + 0.28f, 0.15f, 3.2f), cradle);
            b.AddBox(new Vector3(bx - 0.2f, -0.27f, 3.2f), new Vector3(bx + 0.2f, 0.07f, 3.24f), iris);
        }

        return b.Build();
    }

    // ---- Wreckage ----------------------------------------------------------------------------------------

    /// <summary>A torn-off armour plate with a hazard stripe.</summary>
    private static MeshData UltraTankPlate()
    {
        var b = new MeshBuilder();
        b.AddBox(new Vector3(-1.6f, -0.3f, -1.2f), new Vector3(1.6f, 0.3f, 1.2f), Palette.Hex(0x5A6242), Palette.Hex(0x748050));
        b.AddBox(new Vector3(-1.6f, 0.3f, -0.3f), new Vector3(1.6f, 0.34f, 0.3f), Palette.Hex(0xC8A428));
        return b.Build();
    }

    /// <summary>A broken length of track: a few links.</summary>
    private static MeshData UltraTankTreadChunk()
    {
        var b = new MeshBuilder();
        for (int i = 0; i < 4; i++)
        {
            float z = -1.6f + (i * 0.8f);
            b.AddBox(new Vector3(-1.9f, -0.25f, z), new Vector3(1.9f, 0.25f, z + 0.8f), (i & 1) == 0 ? Palette.Hex(0x34342F) : Palette.Hex(0x5E5B50));
        }

        return b.Build();
    }
}
