using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.World;

namespace PolyGunner.Game.Enemies;

/// <summary>Where the Battlecruiser run has got to.</summary>
public enum CruiserStage
{
    /// <summary>Flying low over the deck, turrets and fighters on you, counting down to the trench.</summary>
    Surface,

    /// <summary>Diving down into the trench.</summary>
    Dive,

    /// <summary>Down the trench toward the reactor core.</summary>
    Trench,

    /// <summary>The core is ahead in its bulkhead: shoot it or ram it.</summary>
    Core,

    /// <summary>Core gone, the ship coming apart: get out.</summary>
    Escape,

    /// <summary>Out the far end; the hull drops away and blows.</summary>
    Clear,
}

/// <summary>
/// The Battlecruiser, the Veil Nebula's boss: a ship so big it becomes the ground. The player flies low over its deck
/// (turrets, towers and fighters) for about a minute, counting down to a trench cut into the hull; then dives in and
/// runs the trench (bulkheads, beams, wall guns) to the reactor core. Shoot the core out or ram straight through it,
/// and the ship starts to break up: escape down the rest of the trench through falling wreckage, out the far end,
/// and it blows. It has no health as such: the bar shows how much of the run is left.
/// </summary>
/// <remarks>
/// The controller is invisible and rides with the player. The ship itself is <see cref="HullSection"/>s, laid out
/// along the rail ahead as the player goes, stationary in rail space. The dive is done by lifting every section up
/// round the player (<see cref="Lift"/>), so the trench walls rise either side.
/// </remarks>
public sealed class Battlecruiser : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "battlecruiser";

    /// <summary>Length of the deck run before the trench (about a minute at cruise).</summary>
    public const float SurfaceLength = 2400f;

    /// <summary>Length of the trench to the core.</summary>
    public const float TrenchLength = 2000f;

    /// <summary>Length of the escape from the core to the way out.</summary>
    public const float EscapeLength = 1400f;

    /// <summary>Top of the deck, in rail space (just below the lowest the player can fly).</summary>
    public const float DeckTop = -8f;

    /// <summary>How deep the trench is cut, and how far the hull lifts round the player in the dive.</summary>
    public const float TrenchDepth = 26f;

    /// <summary>Inner faces of the trench walls (just outside the flight box).</summary>
    public const float WallInner = 11.5f;

    private const float SectionLength = 60f;
    private const float BuildAhead = 460f;
    private const float DeckHalfWidth = 46f;
    private const float WallOuter = 16f;
    private const float CeilingBottom = 9.6f;
    private const float DiveSeconds = 2.2f;
    private const float SinkSeconds = 2.5f;
    private const float FighterInterval = 5f;

    private readonly Random _random;
    private readonly List<HullSection> _sections = [];
    private readonly float _startZ;
    private readonly float _mouthZ;
    private readonly float _coreZ;
    private readonly float _exitZ;
    private readonly bool _resumed;
    private float _builtTo;
    private int _deckSections;
    private float _lift;
    private float _stageTime;
    private float _fighterTimer = 3f;
    private int _fighterWave;
    private float _debrisTimer;
    private CruiserCore? _core;

    /// <summary>Creates the run ahead of <paramref name="playerPosition"/>; from <paramref name="stage"/> 1 it starts at the trench.</summary>
    public Battlecruiser(Vector3 playerPosition, int stage = 0)
        : base(EnemyKind.Battlecruiser, playerPosition, health: 1, radius: 0f)
    {
        _random = new Random(77);
        _resumed = stage >= 1;
        _startZ = playerPosition.Z + 40f;
        _mouthZ = _startZ + (_resumed ? 160f : SurfaceLength);
        _coreZ = _mouthZ + TrenchLength;
        _exitZ = _coreZ + EscapeLength;
        _builtTo = _startZ;
    }

    /// <summary>Where the run has got to.</summary>
    public CruiserStage Run { get; private set; } = CruiserStage.Surface;

    /// <summary>How far every hull section is raised from where it was laid (0 on the surface, <see cref="TrenchDepth"/> in the trench).</summary>
    public float Lift => _lift;

    /// <summary>True once the core is gone: the ship is breaking up (red lights).</summary>
    public bool IsBreakingUp => Run >= CruiserStage.Escape;

    /// <summary>Where the trench starts.</summary>
    public float MouthZ => _mouthZ;

    /// <summary>Where the core sits.</summary>
    public float CoreZ => _coreZ;

    /// <summary>Where the way out is.</summary>
    public float ExitZ => _exitZ;

    /// <inheritdoc />
    public override int Stage => Run >= CruiserStage.Dive ? 1 : 0;

    /// <inheritdoc />
    public override string DisplayName => "BATTLECRUISER";

    /// <inheritdoc />
    public override float HealthFraction =>
        Math.Clamp((_exitZ - Position.Z) / MathF.Max(1f, _exitZ - _startZ), 0f, 1f);

    /// <inheritdoc />
    public override bool IsVulnerableNow => Run == CruiserStage.Core;

    /// <inheritdoc />
    public override string? Objective => Run switch
    {
        CruiserStage.Surface => $"TRENCH {Math.Max(0f, _mouthZ - Position.Z):0}",
        CruiserStage.Dive => "DIVE! DIVE!",
        CruiserStage.Trench => $"CORE {Math.Max(0f, _coreZ - Position.Z):0}",
        CruiserStage.Core => "SHOOT THE CORE OR RAM IT",
        CruiserStage.Escape => $"ESCAPE {Math.Max(0f, _exitZ - Position.Z):0}",
        _ => null,
    };

    /// <inheritdoc />
    public override Vector3 WreckPosition => Position + new Vector3(0f, -22f, 70f);

    /// <inheritdoc />
    public override bool IsVisible => false;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        // The controller rides with the player.
        Position = context.PlayerPosition with { X = 0f, Y = 0f };
        Velocity = Vector3.Zero;
        _stageTime += deltaSeconds;
        float z = context.PlayerPosition.Z;

        BuildAheadOf(z, context);

        switch (Run)
        {
            case CruiserStage.Surface:
                SendFighters(deltaSeconds, context, z);
                if (z >= _mouthZ + 6f)
                {
                    StartDive(context, z);
                }

                break;

            case CruiserStage.Dive:
                _lift = TrenchDepth * SmoothStep(_stageTime / DiveSeconds);
                if (_stageTime >= DiveSeconds)
                {
                    _lift = TrenchDepth;
                    Enter(CruiserStage.Trench);
                }

                break;

            case CruiserStage.Trench:
                SendTailChasers(deltaSeconds, context);
                if (z >= _coreZ - 220f)
                {
                    Enter(CruiserStage.Core);
                    Callout("WARNING  REACTOR CORE AHEAD", 2);
                }

                break;

            case CruiserStage.Core:
                if (_core is { IsActive: false } || z >= _coreZ + 2f)
                {
                    if (_core is { IsActive: true } core)
                    {
                        core.Destroy();
                    }

                    Enter(CruiserStage.Escape);
                    context.Play(Sfx.BossExplosion);
                    context.Play(Sfx.BossWarning);
                    Callout("WARNING  CORE BREACH - GET OUT!", 3);
                }

                break;

            case CruiserStage.Escape:
                BreakUp(deltaSeconds, context, z);
                if (z >= _exitZ)
                {
                    Enter(CruiserStage.Clear);
                    Callout("WE'RE CLEAR!");
                    context.Play(Sfx.Boost, 1f, 0.8f);
                }

                break;

            case CruiserStage.Clear:
                // The hull drops away beneath and behind, then goes up.
                _lift = TrenchDepth - (90f * SmoothStep(_stageTime / SinkSeconds));
                if (_stageTime >= SinkSeconds)
                {
                    Destroy();
                }

                break;
        }
    }

    private void Enter(CruiserStage stage)
    {
        Run = stage;
        _stageTime = 0f;
    }

    private void StartDive(EnemyContext context, float z)
    {
        Enter(CruiserStage.Dive);
        Callout("DIVE! INTO THE TRENCH!", 1);
        context.Play(Sfx.Boost, 1f, 0.7f);

        // Deck behind the player goes now, so nothing rises through the camera.
        foreach (HullSection section in _sections.Where(s => s.IsActive && s.Position.Z + (s.Size.Z * 0.5f) < z + 4f))
        {
            section.Leave();
        }
    }

    // ---- Laying out the hull ------------------------------------------------------------------------

    /// <summary>Lays hull sections out ahead of the player as they go.</summary>
    private void BuildAheadOf(float z, EnemyContext context)
    {
        float limit = MathF.Min(z + BuildAhead, _exitZ);
        while (_builtTo < limit)
        {
            float from = _builtTo;
            float to = MathF.Min(from + SectionLength, _exitZ);
            if (from < _mouthZ)
            {
                to = MathF.Min(to, _mouthZ);
                BuildSurface(from, to, context);
            }
            else
            {
                BuildTrench(from, to, context);
            }

            _builtTo = to;
        }

        _sections.RemoveAll(s => !s.IsActive);
    }

    /// <summary>Deck plates, a tower or two, and deck guns.</summary>
    private void BuildSurface(float from, float to, EnemyContext context)
    {
        float mid = (from + to) * 0.5f, length = to - from;
        Add(context, HullLook.Deck, new Vector3(0f, DeckTop - 3f, mid), new Vector3(DeckHalfWidth * 2f, 6f, length));

        // The stern: a band of engine glow where the player first comes over the hull.
        if (from <= _startZ + 1f && !_resumed)
        {
            Add(context, HullLook.Engine, new Vector3(0f, DeckTop - 1f, from + 2f), new Vector3(DeckHalfWidth * 2f, 4f, 4f));
            return;
        }

        if (to > _mouthZ - 80f)
        {
            return; // keep the approach to the trench clear
        }

        // Superstructure: towers either side, some reaching up into the flight path.
        float side = _random.NextSingle() < 0.5f ? -1f : 1f;
        float x = side * (5f + (_random.NextSingle() * 14f));
        float height = 4f + (_random.NextSingle() * 10f);
        float width = 3f + (_random.NextSingle() * 3f);
        float at = from + 10f + (_random.NextSingle() * (length - 20f));
        Add(context, HullLook.Tower, new Vector3(x, DeckTop + (height * 0.5f), at), new Vector3(width, height, width + 2f));

        if (_random.NextSingle() < 0.35f)
        {
            // A cross-gantry to fly under or over.
            float y = -2f + (_random.NextSingle() * 7f);
            Add(context, HullLook.Beam, new Vector3(0f, y, at + 25f), new Vector3(28f, 1.6f, 1.6f));
        }

        // Deck guns, off to the side, firing up at the player: few at first (none on every other section for the first
        // third of the run, then one a section), two a section for the last stretch to the trench.
        float progress = (from - _startZ) / MathF.Max(1f, _mouthZ - _startZ);
        _deckSections++;
        int guns = progress < 0.35f ? (_deckSections & 1) : progress < 0.7f ? 1 : 2;
        for (int i = 0; i < guns; i++)
        {
            float gx = (i == 0 ? -1f : 1f) * (13f + (_random.NextSingle() * 10f));
            HullSection pad = Add(context, HullLook.Deck, new Vector3(gx, DeckTop + 0.4f, from + 15f + (i * 25f)), new Vector3(4f, 0.8f, 4f));
            Turret gun = Turret.Mounted(Vector3.Zero, firstShotDelay: 0.8f + (i * 0.6f));
            gun.AttachTo(pad, new Vector3(0f, 1.2f, 0f));
            context.Spawn(gun);
        }
    }

    /// <summary>The trench: floor, walls and side decks, sometimes a roof, and obstacles; the core; the escape.</summary>
    private void BuildTrench(float from, float to, EnemyContext context)
    {
        float mid = (from + to) * 0.5f, length = to - from;
        float sunk = -TrenchDepth; // laid sunk into the hull; the dive lifts it all up round the player
        float floorTop = DeckTop + sunk;
        float wallTop = DeckTop + TrenchDepth + sunk;
        bool escape = from >= _coreZ;
        bool nearExit = to > _exitZ - 420f;

        Add(context, HullLook.Floor, new Vector3(0f, floorTop - 3f, mid), new Vector3(WallInner * 2f + 1f, 6f, length));
        foreach (float side in new[] { -1f, 1f })
        {
            float wallMid = side * ((WallInner + WallOuter) * 0.5f);
            Add(context, HullLook.Wall, new Vector3(wallMid, (floorTop + wallTop) * 0.5f, mid), new Vector3(WallOuter - WallInner, wallTop - floorTop, length));
            Add(context, HullLook.Deck, new Vector3(side * ((WallOuter + DeckHalfWidth) * 0.5f), wallTop - 3f, mid), new Vector3(DeckHalfWidth - WallOuter, 6f, length));
        }

        // Covered stretches: a roof over the trench (above the flight box), never near the way out.
        int index = (int)((from - _mouthZ) / SectionLength);
        bool roofed = !nearExit && from > _mouthZ + 240f && (index % 5) is 2 or 3;
        if (roofed)
        {
            Add(context, HullLook.Ceiling, new Vector3(0f, CeilingBottom + sunk + TrenchDepth + 2f, mid), new Vector3(WallInner * 2f + 1f, 4f, length));
        }

        // The core sits in a bulkhead across the trench.
        if (from <= _coreZ && to > _coreZ)
        {
            BuildCore(context, sunk);
            return;
        }

        if (from < _mouthZ + 200f || nearExit || from > _coreZ - 260f && from < _coreZ + 60f)
        {
            return; // room to settle in after the dive, before the core and before the way out
        }

        float spacing = escape ? 45f : 70f;
        for (float at = from + (spacing * 0.5f); at < to; at += spacing)
        {
            BuildObstacle(context, at, sunk);
        }

        // Wall guns now and then.
        if (!escape && (index % 2) == 0)
        {
            float side = (index & 2) == 0 ? -1f : 1f;
            HullSection mount = Add(context, HullLook.Wall, new Vector3(side * (WallInner + 0.4f), 1f + sunk, mid), new Vector3(0.8f, 3f, 3f));
            Turret gun = Turret.Mounted(Vector3.Zero, firstShotDelay: 0.6f);
            gun.AttachTo(mount, new Vector3(-side * 1.6f, 0f, 0f));
            context.Spawn(gun);
        }
    }

    /// <summary>One obstacle in the trench: a beam, a pillar, or a bulkhead with one way through.</summary>
    private void BuildObstacle(EnemyContext context, float at, float sunk)
    {
        float floor = DeckTop;
        const float top = CeilingBottom;
        float roll = _random.NextSingle();
        if (roll < 0.35f)
        {
            // A beam across: over or under it.
            float y = -3.5f + (_random.NextSingle() * 8f);
            Add(context, HullLook.Beam, new Vector3(0f, y + sunk, at), new Vector3(WallInner * 2f, 1.6f, 2f));
        }
        else if (roll < 0.6f)
        {
            // A pillar: round it.
            float x = -7f + (_random.NextSingle() * 14f);
            Add(context, HullLook.Beam, new Vector3(x, ((floor + top) * 0.5f) + sunk, at), new Vector3(2f, top - floor, 2f));
        }
        else
        {
            // A bulkhead with one gap (a quarter of the trench) to fly through.
            int gap = _random.Next(4);
            float gx = (gap & 1) == 0 ? -5f : 5f;
            float gy = (gap & 2) == 0 ? -2.5f : 4.5f;
            const float halfGap = 4.2f;
            float left = -WallInner, right = WallInner;
            AddBox(context, HullLook.Bulkhead, new Vector3(left, floor, at - 1f), new Vector3(gx - halfGap, top, at + 1f), sunk);
            AddBox(context, HullLook.Bulkhead, new Vector3(gx + halfGap, floor, at - 1f), new Vector3(right, top, at + 1f), sunk);
            AddBox(context, HullLook.Bulkhead, new Vector3(gx - halfGap, floor, at - 1f), new Vector3(gx + halfGap, gy - halfGap * 0.7f, at + 1f), sunk);
            AddBox(context, HullLook.Bulkhead, new Vector3(gx - halfGap, gy + halfGap * 0.7f, at - 1f), new Vector3(gx + halfGap, top, at + 1f), sunk);
        }
    }

    /// <summary>The reactor in its bulkhead: a square opening the core fills.</summary>
    private void BuildCore(EnemyContext context, float sunk)
    {
        const float half = 6.2f;
        const float centreY = 0.75f;
        float z = _coreZ;
        AddBox(context, HullLook.Bulkhead, new Vector3(-WallInner, DeckTop, z - 1.5f), new Vector3(-half, CeilingBottom, z + 1.5f), sunk);
        AddBox(context, HullLook.Bulkhead, new Vector3(half, DeckTop, z - 1.5f), new Vector3(WallInner, CeilingBottom, z + 1.5f), sunk);
        AddBox(context, HullLook.Bulkhead, new Vector3(-half, DeckTop, z - 1.5f), new Vector3(half, centreY - half, z + 1.5f), sunk);
        AddBox(context, HullLook.Bulkhead, new Vector3(-half, centreY + half, z - 1.5f), new Vector3(half, CeilingBottom, z + 1.5f), sunk);
        Add(context, HullLook.Ceiling, new Vector3(0f, CeilingBottom + 2f + sunk, z), new Vector3(WallInner * 2f + 1f, 4f, 40f));

        _core = new CruiserCore(new Vector3(0f, centreY + sunk, z), this);
        context.Spawn(_core);
    }

    private HullSection Add(EnemyContext context, HullLook look, Vector3 centre, Vector3 size)
    {
        var section = new HullSection(this, look, centre, size);
        _sections.Add(section);
        context.Spawn(section);
        return section;
    }

    private void AddBox(EnemyContext context, HullLook look, Vector3 min, Vector3 max, float sunk)
    {
        if (max.X - min.X < 0.1f || max.Y - min.Y < 0.1f)
        {
            return;
        }

        Vector3 centre = (min + max) * 0.5f;
        Add(context, look, centre + new Vector3(0f, sunk, 0f), max - min);
    }

    // ---- Things attacking ---------------------------------------------------------------------------

    /// <summary>On the deck: waves of fighters every few seconds.</summary>
    private void SendFighters(float deltaSeconds, EnemyContext context, float z)
    {
        _fighterTimer -= deltaSeconds;
        if (_fighterTimer > 0f || z > _mouthZ - 300f)
        {
            return;
        }

        _fighterTimer = FighterInterval;
        Wave wave = (_fighterWave++ % 5) switch
        {
            0 => new Wave(z, EnemyKind.Dart) { Count = 5, Offset = new Vector2(-12f, 3f), Step = new Vector2(6f, 0f), Ahead = 140f, AheadStep = 6f },
            1 => new Wave(z, EnemyKind.Weaver) { Count = 2, Offset = new Vector2(-6f, 2f), Step = new Vector2(12f, 1f), Ahead = 130f, AheadStep = 15f },
            2 => new Wave(z, EnemyKind.Kamikaze) { Count = 2, Offset = new Vector2(-5f, 3f), Step = new Vector2(10f, 0f), Ahead = 130f, AheadStep = 20f },
            3 => new Wave(z, EnemyKind.Chaser) { Offset = new Vector2(0f, 1f), Ahead = -45f },
            _ => new Wave(z, EnemyKind.Gunship) { Offset = new Vector2(0f, 4f), Ahead = 140f },
        };

        foreach (Enemy enemy in SpawnScript.CreateMembers(wave, z, context.Rail))
        {
            context.Spawn(enemy);
        }
    }

    /// <summary>Down in the trench: a chaser on your tail now and then.</summary>
    private void SendTailChasers(float deltaSeconds, EnemyContext context)
    {
        _fighterTimer -= deltaSeconds;
        if (_fighterTimer > 0f)
        {
            return;
        }

        _fighterTimer = 14f;
        var wave = new Wave(context.PlayerPosition.Z, EnemyKind.Chaser) { Offset = new Vector2(0f, 0f), Ahead = -45f };
        foreach (Enemy enemy in SpawnScript.CreateMembers(wave, context.PlayerPosition.Z, context.Rail))
        {
            context.Spawn(enemy);
        }
    }

    /// <summary>The escape: explosions along the walls and wreckage dropping from above into the path.</summary>
    private void BreakUp(float deltaSeconds, EnemyContext context, float z)
    {
        _debrisTimer -= deltaSeconds;
        if (((int)(_stageTime * 60f) % 7) == 0)
        {
            float side = _random.NextSingle() < 0.5f ? -1f : 1f;
            var blast = new Vector3(side * WallInner, -6f + (_random.NextSingle() * 14f), z + 30f + (_random.NextSingle() * 120f));
            context.Effects.Explode(blast, Vector3.Zero, 1.5f + (_random.NextSingle() * 2f));
            if (_random.Next(3) == 0)
            {
                context.Play(Sfx.ExplosionLarge, 0.6f, 0.7f + (_random.NextSingle() * 0.4f));
            }
        }

        if (_debrisTimer > 0f || z > _exitZ - 300f)
        {
            return;
        }

        _debrisTimer = 1.1f;
        float x = -7f + (_random.NextSingle() * 14f);
        var start = new Vector3(x, 14f, z + 70f + (_random.NextSingle() * 40f));
        Vector3 size = _random.NextSingle() < 0.5f ? new Vector3(8f, 2f, 2f) : new Vector3(3f, 3f, 3f);
        var debris = new HullSection(this, HullLook.Debris, start, size) { FallSpeed = 9f, FloorY = DeckTop + (size.Y * 0.5f) };
        debris.Position = start; // laid where it is: wreckage ignores the lift
        _sections.Add(debris);
        context.Spawn(debris);
        context.Play(Sfx.Impact, 0.6f, 0.6f);
    }

    private static float SmoothStep(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - (2f * t));
    }
}

/// <summary>How a hull section looks (its mesh frame).</summary>
public enum HullLook
{
    Deck,
    Wall,
    WallAlarm,
    Tower,
    Beam,
    Ceiling,
    Bulkhead,
    Engine,
    Floor,
    Debris,
}

/// <summary>
/// A piece of the Battlecruiser: a box of hull drawn from a unit-cube mesh stretched to its size and lined up with the
/// rail. Solid: the player bumps off it like scenery, and shots spark off it. It sits still in rail space, raised by
/// the cruiser's <see cref="Battlecruiser.Lift"/>; falling wreckage drops until it lands.
/// </summary>
public sealed class HullSection : Enemy
{
    private readonly Battlecruiser _owner;
    private readonly Box3[] _solids = new Box3[1];
    private readonly float _baseY;
    private float _drop;

    /// <summary>Creates a section centred at <paramref name="centre"/> (as laid, before any lift).</summary>
    public HullSection(Battlecruiser owner, HullLook look, Vector3 centre, Vector3 size)
        : base(EnemyKind.HullSection, centre, health: 99, radius: 0f)
    {
        _owner = owner;
        Look = look;
        Size = size;
        _baseY = centre.Y;
        VisualScale = size;
        Frame = (int)look;
        Position = centre + new Vector3(0f, owner.Lift, 0f);
    }

    /// <summary>What it looks like.</summary>
    public HullLook Look { get; }

    /// <summary>Its size (width, height, length).</summary>
    public Vector3 Size { get; }

    /// <summary>For falling wreckage: how fast it drops (0 for fixed hull).</summary>
    public float FallSpeed { get; init; }

    /// <summary>For falling wreckage: the height (before lift) it lands at.</summary>
    public float FloorY { get; init; } = float.NegativeInfinity;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override bool AlignsWithRail => true;

    /// <inheritdoc />
    public override float DespawnDistance => (Size.Z * 0.5f) + 30f;

    /// <inheritdoc />
    public override IReadOnlyList<Box3> Solids
    {
        get
        {
            Vector3 half = Size * 0.5f;
            _solids[0] = new Box3(Position - half, Position + half);
            return _solids;
        }
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_owner.IsActive)
        {
            Leave();
            return;
        }

        Velocity = Vector3.Zero;
        if (FallSpeed > 0f)
        {
            // Wreckage drops (it's laid in final, lifted coordinates already) until it lands.
            float y = _baseY - _drop;
            if (y > FloorY)
            {
                _drop += FallSpeed * deltaSeconds;
                Pitch += deltaSeconds * 0.8f;
                if (((int)(Age * 60f) % 5) == 0)
                {
                    context.Effects.Spark(Position, Vector3.Zero, 0.8f);
                }
            }
            else
            {
                Pitch = 0f;
            }

            Position = Position with { Y = MathF.Max(FloorY, _baseY - _drop) };
            return;
        }

        Position = Position with { Y = _baseY + _owner.Lift };
        if (Look == HullLook.Wall)
        {
            Frame = _owner.IsBreakingUp && ((int)(Age * 4f) & 1) == 0 ? (int)HullLook.WallAlarm : (int)HullLook.Wall;
        }
    }
}

/// <summary>
/// The Battlecruiser's reactor core: a big glowing core filling the opening in a bulkhead. Shoot it out, or fly
/// straight into it: either way it goes, and the escape is on. Ramming it does the player no harm.
/// </summary>
public sealed class CruiserCore : Enemy
{
    private readonly Battlecruiser _owner;
    private readonly float _baseY;

    /// <summary>Creates the core at <paramref name="position"/> (as laid, before lift).</summary>
    public CruiserCore(Vector3 position, Battlecruiser owner)
        : base(EnemyKind.CruiserCore, position, health: 30, radius: 5.2f)
    {
        _owner = owner;
        _baseY = position.Y;
    }

    /// <summary>True if the player flew into it rather than shooting it out.</summary>
    public bool Rammed { get; private set; }

    /// <inheritdoc />
    public override bool IsShielded => _owner.Run != CruiserStage.Core;

    /// <inheritdoc />
    public override float ExplosionSize => 7f;

    /// <inheritdoc />
    public override float ContactDamage => 0f;

    /// <inheritdoc />
    public override bool IsTough => true;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_owner.IsActive)
        {
            Leave();
            return;
        }

        Velocity = Vector3.Zero;
        Position = Position with { Y = _baseY + _owner.Lift };
        Roll = Age * 1.5f;
        Yaw = MathF.Sin(Age * 0.7f) * 0.3f;
        Frame = ((int)(Age * (_owner.Run == CruiserStage.Core ? 10f : 3f)) & 1);

        // Fly into it and it bursts: crashing through counts as destroying it.
        if (_owner.Run == CruiserStage.Core && Vector3.Distance(Position, context.PlayerPosition) < Radius + 1.5f)
        {
            Rammed = true;
            Destroy(byPlayer: true);
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        context.Effects.Explode(Position, new Vector3(0f, 0f, context.PlayerSpeed), 6f);
    }
}
