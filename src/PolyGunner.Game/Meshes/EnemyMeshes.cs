using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Meshes;

/// <summary>
/// Code-defined enemy meshes. Like the player's ship they point down -Z; the scene turns them to face
/// the player. Each is sized to roughly match its collision radius, with a distinct colour so you can tell types apart at a glance.
/// </summary>
public static partial class EnemyMeshes
{
    /// <summary>The first (resting) mesh for an enemy kind: what the editor shows.</summary>
    public static MeshData For(EnemyKind kind) => Frames(kind)[0];

    /// <summary>
    /// Every mesh an enemy kind can be drawn with, indexed by <see cref="Enemy.Frame"/>: animation frames, open and
    /// closed hatches, lit and dark windows, hull variants. Most kinds have one.
    /// </summary>
    public static MeshData[] Frames(EnemyKind kind) => kind switch
    {
        EnemyKind.Dart => [Dart()],
        EnemyKind.Weaver => [Weaver()],
        EnemyKind.Turret or EnemyKind.MountedTurret => [Turret()],
        EnemyKind.Spinner => [Spinner()],
        EnemyKind.Gunship => [Gunship()],
        EnemyKind.Bandit => [Bandit()],
        EnemyKind.Chaser => [Bandit(Palette.Hex(0xE0C020), Palette.Glow(1f, 0.9f, 0.2f))],
        EnemyKind.PlasmaBaller => [PlasmaBaller(false), PlasmaBaller(true)],
        EnemyKind.MissileLauncher or EnemyKind.MountedLauncher => [MissileLauncher(false), MissileLauncher(true)],
        EnemyKind.Missile => [Missile()],
        EnemyKind.Splitter => [Splitter()],
        EnemyKind.SplitterShard => [SplitterPod(Vector3.Zero, 1f)],
        EnemyKind.Robot => RobotFrames(),
        EnemyKind.Crate => [Crate()],
        EnemyKind.Kamikaze => [Kamikaze(false)],
        EnemyKind.KamikazeWreck => [Kamikaze(true)],
        EnemyKind.PlasmaBomb => [PlasmaBomb(false), PlasmaBomb(true)],
        EnemyKind.Phoenix => [.. Enumerable.Range(0, Enemies.Phoenix.FlapFrames).Select(Phoenix)],
        EnemyKind.CapitalShip => CapitalShipFrames(),
        EnemyKind.Window => [Window(1f), Window(0.75f), Window(0f)],
        EnemyKind.BossCore => [StationCore(0), StationCore(1), StationCore(2)],
        EnemyKind.BossGenerator => [Generator(0), Generator(1), Generator(2)],
        EnemyKind.BossHangar => [Hangar(0), Hangar(1), Hangar(2)],
        EnemyKind.TrainingBot => TrainingBotFrames(),
        EnemyKind.BotHurdle => [BotHurdle()],
        EnemyKind.Harvester => [Harvester(0), Harvester(1), Harvester(2)],
        EnemyKind.HarvesterArm => [HarvesterArm(0), HarvesterArm(1), HarvesterArm(2), HarvesterArm(3)],
        EnemyKind.HarvesterRock =>
        [
            .. Enumerable.Range(1, 3).Select(seed => TerrainMeshes.Asteroid(seed + 6, Palette.Hex(0x9A8A78), Palette.Hex(0x5E5248))),
        ],
        EnemyKind.HullSection => [.. Enum.GetValues<HullLook>().Select(HullSection)],
        EnemyKind.CruiserCore => [CruiserCore(0), CruiserCore(1)],
        EnemyKind.RoboWarrior => RoboWarriorFrames(),
        EnemyKind.WarriorVisor => [WarriorVisor(0), WarriorVisor(1), WarriorVisor(2)],
        EnemyKind.SlashWave => [SlashWave(0), SlashWave(1)],
        _ => Round7EnemyFrames(kind) ?? Round8EnemyFrames(kind) ?? ObstacleFrames(kind) ?? AstroSpiderKindFrames(kind) ?? UltraTankKindFrames(kind) ?? HydraKindFrames(kind)
             ?? [EffectMeshes.Octahedron(Palette.Hex(0xB0B0B0), Palette.Hex(0x707070))],
    };

    /// <summary>
    /// Enemy fighter for crew events: dark gunmetal with red forward-swept wings, so it reads as hostile
    /// next to the squad's fighters. Usually seen from behind, so the engine glow is generous.
    /// Tail-chasers use the same airframe with yellow trim (<paramref name="trimColour"/>, <paramref name="canopyColour"/>).
    /// </summary>
    public static MeshData Bandit(Vector4? trimColour = null, Vector4? canopyColour = null)
    {
        var b = new MeshBuilder();
        Vector4 hull = Palette.Hex(0x4A4A58);
        Vector4 under = Palette.Hex(0x26262E);
        Vector4 trim = trimColour ?? Palette.Hex(0xD03030);
        Vector4 canopy = canopyColour ?? Palette.Glow(1f, 0.35f, 0.3f);
        Vector4 engine = Palette.Glow(1f, 0.55f, 0.1f);

        // ---- Fuselage: a closed spindle ------------------------------------------------
        Vector3 nose = new(0f, 0f, -1.6f);
        Vector3 top = new(0f, 0.35f, 0.15f), keel = new(0f, -0.25f, 0.2f);
        Vector3 left = new(-0.35f, 0f, 0.25f), right = new(0.35f, 0f, 0.25f);
        Vector3 tail = new(0f, 0.05f, 0.95f);
        Vector3 centre = new(0f, 0f, 0.15f);

        void Hull(Vector3 a, Vector3 c, Vector3 d, Vector4 colour) =>
            b.AddTriangleFacing(a, c, d, colour, ((a + c + d) / 3f) - centre);

        Hull(nose, left, top, canopy);
        Hull(nose, top, right, hull);
        Hull(nose, keel, left, under);
        Hull(nose, right, keel, under);
        Hull(top, left, tail, hull);
        Hull(top, tail, right, hull);
        Hull(keel, tail, left, engine);
        Hull(keel, right, tail, engine);

        // ---- Forward-swept wings, both faces ---------------------------------------------
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 M(float x, float y, float z) => new(x * side, y, z);

            Vector3 rootFront = M(0.3f, 0f, 0.1f);
            Vector3 rootRear = M(0.3f, 0f, 0.85f);
            Vector3 tipFront = M(1.7f, 0.12f, -0.35f);
            Vector3 tipRear = M(1.6f, 0.12f, 0.1f);

            b.AddTriangleFacing(rootFront, tipFront, tipRear, trim, Vector3.UnitY);
            b.AddTriangleFacing(rootFront, tipRear, rootRear, hull, Vector3.UnitY);
            b.AddTriangleFacing(rootFront, tipFront, tipRear, under, -Vector3.UnitY);
            b.AddTriangleFacing(rootFront, tipRear, rootRear, under, -Vector3.UnitY);
        }

        // ---- Single tail fin -----------------------------------------------------------
        Vector3 finFront = new(0f, 0.25f, 0.35f), finRear = new(0f, 0.15f, 0.95f), finTop = new(0f, 0.85f, 1.05f);
        b.AddTriangleFacing(finFront, finRear, finTop, trim, Vector3.UnitX);
        b.AddTriangleFacing(finFront, finRear, finTop, trim, -Vector3.UnitX);

        return b.Build();
    }

    /// <summary>Small red arrowhead fighter.</summary>
    public static MeshData Dart()
    {
        var b = new MeshBuilder();
        Vector4 top = Palette.Hex(0xD03838);
        Vector4 stripe = Palette.Hex(0xF0E0D0);
        Vector4 under = Palette.Hex(0x5A1A1A);
        Vector4 engine = Palette.Glow(1f, 0.6f, 0.15f);

        Vector3 nose = new(0f, 0f, -1.4f);
        Vector3 tipL = new(-1.3f, -0.1f, 0.6f), tipR = new(1.3f, -0.1f, 0.6f);
        Vector3 spine = new(0f, 0.35f, 0.45f), keel = new(0f, -0.25f, 0.45f);
        Vector3 centre = new(0f, 0f, 0.15f);

        void Hull(Vector3 a, Vector3 c, Vector3 d, Vector4 colour) =>
            b.AddTriangleFacing(a, c, d, colour, ((a + c + d) / 3f) - centre);

        Hull(nose, tipL, spine, top);
        Hull(nose, spine, tipR, stripe);
        Hull(nose, keel, tipL, under);
        Hull(nose, tipR, keel, under);
        Hull(tipL, spine, keel, engine);
        Hull(tipR, keel, spine, engine);

        return b.Build();
    }

    /// <summary>Purple strafer: a gem-shaped body with forward-swept blade wings.</summary>
    public static MeshData Weaver()
    {
        var b = new MeshBuilder();
        Vector4 body = Palette.Hex(0x8A4FD0);
        Vector4 bodyDark = Palette.Hex(0x4A2A78);
        Vector4 wing = Palette.Hex(0xC8B8F0);
        Vector4 eye = Palette.Glow(1f, 0.3f, 0.8f);

        Vector3 nose = new(0f, 0f, -1.1f), rear = new(0f, 0f, 0.8f);
        Vector3 left = new(-0.55f, 0f, 0f), right = new(0.55f, 0f, 0f);
        Vector3 top = new(0f, 0.45f, 0.1f), bottom = new(0f, -0.35f, 0.1f);

        void Hull(Vector3 a, Vector3 c, Vector3 d, Vector4 colour) =>
            b.AddTriangleFacing(a, c, d, colour, (a + c + d) / 3f);

        Hull(nose, left, top, eye);
        Hull(nose, top, right, eye);
        Hull(rear, top, left, body);
        Hull(rear, right, top, body);
        Hull(nose, bottom, left, bodyDark);
        Hull(nose, right, bottom, bodyDark);
        Hull(rear, left, bottom, bodyDark);
        Hull(rear, bottom, right, bodyDark);

        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 root = new(0.45f * side, 0f, -0.2f);
            Vector3 tip = new(1.7f * side, 0.4f, -0.8f);
            Vector3 trailing = new(1.1f * side, 0.05f, 0.7f);
            b.AddTriangleFacing(root, tip, trailing, wing, Vector3.UnitY);
            b.AddTriangleFacing(root, tip, trailing, bodyDark, -Vector3.UnitY);
        }

        return b.Build();
    }

    /// <summary>Ground gun: a squat base, an orange head and a barrel. Origin is the gun's centre.</summary>
    public static MeshData Turret()
    {
        var b = new MeshBuilder();
        Vector4 baseColour = Palette.Hex(0x6A6E78);
        Vector4 baseTop = Palette.Hex(0x8C909A);
        Vector4 head = Palette.Hex(0xE07A20);
        Vector4 headTop = Palette.Hex(0xF0A040);
        Vector4 barrel = Palette.Hex(0x30323A);
        Vector4 muzzle = Palette.Glow(1f, 0.25f, 0.5f);

        // Squat: about half the height of the old gun, so it hugs the ground.
        b.AddBox(new Vector3(-1.4f, -0.8f, -1.4f), new Vector3(1.4f, -0.35f, 1.4f), baseColour, baseTop);
        b.AddBox(new Vector3(-0.95f, -0.35f, -0.95f), new Vector3(0.95f, 0.3f, 0.95f), head, headTop);
        b.AddBox(new Vector3(-0.2f, -0.05f, -2.3f), new Vector3(0.2f, 0.22f, -0.95f), barrel);
        b.AddBox(new Vector3(-0.26f, -0.1f, -2.5f), new Vector3(0.26f, 0.28f, -2.3f), muzzle);

        return b.Build();
    }

    /// <summary>Yellow four-bladed spinner with a glowing hub (it spins about Z, facing the player).</summary>
    public static MeshData Spinner()
    {
        var b = new MeshBuilder();
        Vector4 blade = Palette.Hex(0xE8C020);
        Vector4 bladeBack = Palette.Hex(0x806810);
        Vector4 hubA = Palette.Glow(1f, 0.35f, 0.1f);
        Vector4 hubB = Palette.Hex(0x202020);

        AddOctahedron(b, Vector3.Zero, new Vector3(0.6f, 0.6f, 0.7f), hubA, hubB);

        for (int i = 0; i < 4; i++)
        {
            float angle = i * MathF.PI * 0.5f;
            Vector3 dir = new(MathF.Cos(angle), MathF.Sin(angle), 0f);
            Vector3 side = new(-dir.Y, dir.X, 0f);

            Vector3 rootA = (dir * 0.4f) + (side * 0.35f);
            Vector3 rootB = (dir * 0.4f) - (side * 0.25f);
            Vector3 tip = (dir * 1.6f) + (side * 0.45f);

            b.AddTriangleFacing(rootA, rootB, tip, blade, -Vector3.UnitZ);
            b.AddTriangleFacing(rootA, rootB, tip, bladeBack, Vector3.UnitZ);
        }

        return b.Build();
    }

    /// <summary>Chunky green gunship: hull, wedge nose, broad wings and twin engine pods.</summary>
    public static MeshData Gunship()
    {
        var b = new MeshBuilder();
        Vector4 hull = Palette.Hex(0x5A7A52);
        Vector4 hullTop = Palette.Hex(0x7A9A6A);
        Vector4 dark = Palette.Hex(0x2E3A2C);
        Vector4 cockpit = Palette.Glow(0.4f, 1f, 0.6f);
        Vector4 engine = Palette.Glow(1f, 0.5f, 0.1f);

        // Main hull and wedge nose.
        b.AddBox(new Vector3(-1.2f, -0.7f, -2.2f), new Vector3(1.2f, 0.7f, 2.4f), hull, hullTop);
        Vector3 nose = new(0f, -0.3f, -3.6f);
        Vector3 fl = new(-1.2f, 0.7f, -2.2f), fr = new(1.2f, 0.7f, -2.2f);
        Vector3 bl = new(-1.2f, -0.7f, -2.2f), br = new(1.2f, -0.7f, -2.2f);
        Vector3 noseCentre = new(0f, 0f, -2.6f);

        void Nose(Vector3 a, Vector3 c, Vector4 colour) =>
            b.AddTriangleFacing(a, c, nose, colour, ((a + c + nose) / 3f) - noseCentre);

        Nose(fl, fr, cockpit);
        Nose(fr, br, hull);
        Nose(br, bl, dark);
        Nose(bl, fl, hull);

        // Wings and engine pods.
        b.AddBox(new Vector3(-3.4f, -0.2f, -0.6f), new Vector3(3.4f, 0.2f, 1.6f), dark, hull);
        foreach (float side in new[] { -1f, 1f })
        {
            float x0 = MathF.Min(2.2f * side, 3.0f * side);
            float x1 = MathF.Max(2.2f * side, 3.0f * side);
            b.AddBox(new Vector3(x0, -0.6f, -0.4f), new Vector3(x1, 0.4f, 2.6f), hull, hullTop);
            b.AddQuadFacing(
                new Vector3(x0 + 0.1f, -0.5f, 2.61f), new Vector3(x1 - 0.1f, -0.5f, 2.61f),
                new Vector3(x1 - 0.1f, 0.3f, 2.61f), new Vector3(x0 + 0.1f, 0.3f, 2.61f),
                engine, Vector3.UnitZ);
        }

        return b.Build();
    }

    /// <summary>Adds an octahedron with faces alternating between two colours.</summary>
    internal static void AddOctahedron(MeshBuilder b, Vector3 centre, Vector3 radii, Vector4 colourA, Vector4 colourB)
    {
        Vector3 px = centre + new Vector3(radii.X, 0f, 0f), nx = centre - new Vector3(radii.X, 0f, 0f);
        Vector3 py = centre + new Vector3(0f, radii.Y, 0f), ny = centre - new Vector3(0f, radii.Y, 0f);
        Vector3 pz = centre + new Vector3(0f, 0f, radii.Z), nz = centre - new Vector3(0f, 0f, radii.Z);

        Vector3[][] faces =
        [
            [px, py, pz], [py, nx, pz], [nx, ny, pz], [ny, px, pz],
            [py, px, nz], [nx, py, nz], [ny, nx, nz], [px, ny, nz],
        ];

        for (int i = 0; i < faces.Length; i++)
        {
            Vector3[] f = faces[i];
            Vector3 outward = ((f[0] + f[1] + f[2]) / 3f) - centre;
            b.AddTriangleFacing(f[0], f[1], f[2], (i & 1) == 0 ? colourA : colourB, outward);
        }
    }
}

/// <summary>Meshes for shots, debris, fireballs and pickups.</summary>
public static class EffectMeshes
{
    /// <summary>Unit octahedron (radius 1) with faces alternating between two colours. Scale it per use.</summary>
    public static MeshData Octahedron(Vector4 colourA, Vector4 colourB)
    {
        var b = new MeshBuilder();
        EnemyMeshes.AddOctahedron(b, Vector3.Zero, Vector3.One, colourA, colourB);
        return b.Build();
    }

    /// <summary>A thin, double-sided triangle of debris about one unit across.</summary>
    public static MeshData Shard(Vector4 front, Vector4 back)
    {
        var b = new MeshBuilder();
        Vector3 a = new(0f, 0.6f, 0f), c = new(-0.45f, -0.4f, 0.05f), d = new(0.5f, -0.3f, -0.05f);
        b.AddTriangleFacing(a, c, d, front, Vector3.UnitZ);
        b.AddTriangleFacing(a, c, d, back, -Vector3.UnitZ);
        return b.Build();
    }

    /// <summary>
    /// A ring in the XY plane (facing ±Z): a square-section tube of <paramref name="segments"/> pieces.
    /// </summary>
    /// <param name="radius">Distance from centre to the middle of the tube.</param>
    /// <param name="thickness">Half-width of the tube.</param>
    /// <param name="segments">Pieces around the ring.</param>
    /// <param name="face">Colour of the flat faces.</param>
    /// <param name="edge">Colour of the inner and outer edges.</param>
    public static MeshData Ring(float radius, float thickness, int segments, Vector4 face, Vector4 edge)
    {
        var b = new MeshBuilder();
        float outer = radius + thickness, inner = radius - thickness;

        for (int i = 0; i < segments; i++)
        {
            float a0 = i * MathF.Tau / segments, a1 = (i + 1) * MathF.Tau / segments;
            Vector3 d0 = new(MathF.Cos(a0), MathF.Sin(a0), 0f), d1 = new(MathF.Cos(a1), MathF.Sin(a1), 0f);
            Vector3 mid = Vector3.Normalize(d0 + d1);
            Vector3 front = new(0f, 0f, thickness), back = new(0f, 0f, -thickness);

            b.AddQuadFacing((d0 * outer) + back, (d1 * outer) + back, (d1 * outer) + front, (d0 * outer) + front, edge, mid);
            b.AddQuadFacing((d0 * inner) + back, (d0 * inner) + front, (d1 * inner) + front, (d1 * inner) + back, edge, -mid);
            b.AddQuadFacing((d0 * inner) + front, (d0 * outer) + front, (d1 * outer) + front, (d1 * inner) + front, face, Vector3.UnitZ);
            b.AddQuadFacing((d0 * inner) + back, (d1 * inner) + back, (d1 * outer) + back, (d0 * outer) + back, face, -Vector3.UnitZ);
        }

        return b.Build();
    }
}
