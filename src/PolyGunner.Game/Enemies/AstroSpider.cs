using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>What the Astro Spider is doing.</summary>
public enum SpiderState
{
    /// <summary>Scuttling in from ahead.</summary>
    Arriving,

    /// <summary>Scuttling about ahead of the player, shooting bolts, missiles and (from the second cycle) lava.</summary>
    Walking,

    /// <summary>Too few legs left to stand: crashing to the ground.</summary>
    Falling,

    /// <summary>Down on the ground with its core open: the window to knock a third off it.</summary>
    Down,

    /// <summary>Growing fresh legs and standing back up.</summary>
    Rising,
}

/// <summary>
/// The Astro Spider: a big blue robot spider with a black-topped body, standing on eight legs. It scuttles about ahead
/// of the player in quick, twitchy dashes, firing bolts from its eyes and now and then a salvo of missiles from the
/// pods on its back. Its legs can be shot: a damaged leg splays outward and a destroyed one falls off. Once one side
/// is down to a single leg it can't stand, so it crashes to the ground and opens the core on its back: knock a third
/// of its health off (or wait out the window) and it grows fresh legs and stands up again. Three falls finish it. From
/// its second cycle on it also spits streams of lava at the player.
/// </summary>
public sealed class AstroSpider : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "astro-spider";

    /// <summary>How far ahead it keeps station (it wanders a few units either way).</summary>
    public const float StationDistance = 78f;

    /// <summary>Legs it stands on.</summary>
    public const int LegCount = 8;

    /// <summary>Hits to knock a leg off.</summary>
    public const int LegHealth = 12;

    /// <summary>A leg splays outward once its health is down to this.</summary>
    public const int SplayHealth = 6;

    /// <summary>The core's health: the whole boss health bar.</summary>
    public const int CoreHealth = 90;

    /// <summary>Health knocked off in each fall (a third of the bar).</summary>
    public const int ThirdHealth = CoreHealth / 3;

    /// <summary>It falls once either side is down to this many legs or fewer.</summary>
    public const int LegsNeededPerSide = 2;

    /// <summary>How long the core stays open once it's down, at most.</summary>
    public const float DownSeconds = 10f;

    /// <summary>Height of the body's centre above the ground while it stands.</summary>
    public const float StandHeight = 8.5f;

    /// <summary>Height of the body's centre above the ground once it has fallen.</summary>
    public const float DownHeight = 2.9f;

    /// <summary>How far the body leans forward (radians, top toward the player) while down, showing its core.</summary>
    public const float DownLean = 0.42f;

    private const float ArrivalDistance = 240f;
    private const float RiseSeconds = 1.8f;
    private const float MissileWindUp = 0.9f;
    private const float LavaWindUp = 1f;
    private const float LavaBlobInterval = 0.05f;
    private const float LavaFlightSeconds = 1.25f;
    private const float DashSpeed = 26f;
    private const float RoamHalfWidth = 15f;

    /// <summary>Leg directions on the right (rail +X) side, radians from +X toward +Z: front (toward the player) to back.</summary>
    private static readonly float[] RightLegAngles = [-1.1f, -0.25f, 0.25f, 1.1f];

    private static readonly Vector3 EyeLeft = new(-0.9f, 0.6f, -6.4f);
    private static readonly Vector3 EyeRight = new(0.9f, 0.6f, -6.4f);
    private static readonly Vector3 Mouth = new(0f, -0.9f, -6.4f);
    private static readonly Vector3 PodLeft = new(-2.4f, 3.2f, 3.2f);
    private static readonly Vector3 PodRight = new(2.4f, 3.2f, 3.2f);
    private static readonly Vector3 CoreMount = new(0f, 2.3f, -1.6f);

    private readonly Random _random = new(31);
    private SpiderLeg[] _legs = [];
    private SpiderCore? _core;
    private bool _built;
    private float _stateTime;
    private int _cycle = 1;
    private int _thirdsAtFall;

    // Moving about.
    private float _gait;
    private float _dashTimer;
    private float _targetX;
    private float _station = StationDistance;
    private float _sideSpeed;

    // Attacks.
    private SpiderAction _action;
    private float _actionTime;
    private float _boltTimer = 1.5f;
    private float _missileTimer = 5f;
    private float _lavaTimer = 3.5f;
    private int _lavaBlobs;
    private float _lavaBlobTimer;
    private bool _lavaWarned;
    private Vector3 _lavaTarget;
    private float _eyeFlash;
    private int _nextEye;

    private enum SpiderAction
    {
        None,
        MissileWindUp,
        LavaWindUp,
        Lava,
    }

    /// <summary>Creates the spider well ahead of <paramref name="playerPosition"/>.</summary>
    public AstroSpider(Vector3 playerPosition)
        : base(EnemyKind.AstroSpider, playerPosition + new Vector3(0f, 0f, ArrivalDistance), health: 1, radius: 3.2f)
    {
    }

    /// <summary>What it's doing now.</summary>
    public SpiderState State { get; private set; } = SpiderState.Arriving;

    /// <summary>Which cycle of the fight it's in (1–3): lava streams start in the second.</summary>
    public int Cycle => _cycle;

    /// <summary>Its current set of legs (destroyed ones included), indexed 0–3 right side front to back, 4–7 left.</summary>
    public IReadOnlyList<SpiderLeg> Legs => _legs;

    /// <summary>Its core: the weak point, open only while it's down.</summary>
    public SpiderCore? Core => _core;

    /// <summary>Legs still attached.</summary>
    public int LegsLeft => _legs.Count(l => l.IsActive);

    /// <summary>Thirds of its health knocked off so far (0–3).</summary>
    public int ThirdsTaken => _core is null ? 0 : (CoreHealth - _core.Health) / ThirdHealth;

    /// <inheritdoc />
    public override string DisplayName => "ASTRO SPIDER";

    /// <inheritdoc />
    public override float HealthFraction => _core is null ? 1f : _core.IsActive ? _core.Health / (float)CoreHealth : 0f;

    /// <inheritdoc />
    public override bool IsVulnerableNow => State switch
    {
        SpiderState.Arriving or SpiderState.Walking => LegsLeft > 0,
        SpiderState.Down => _core is { IsOpen: true },
        _ => false,
    };

    /// <inheritdoc />
    public override string? Objective => !_built ? null
        : State == SpiderState.Down ? (_core is { IsOpen: true } ? "CORE EXPOSED" : null)
        : $"LEGS LEFT {LegsLeft}";

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <summary>
    /// The armoured body soaks up shots while it stands (it's small enough not to shadow the front legs); once it's down,
    /// shots go past it to the open core.
    /// </summary>
    public override bool StopsShots => State is not (SpiderState.Falling or SpiderState.Down);

    /// <inheritdoc />
    public override float ExplosionSize => 8f;

    /// <inheritdoc />
    public override float ContactDamage => 25f;

    /// <inheritdoc />
    public override Vector4? Light => State is SpiderState.Falling or SpiderState.Down
        ? new Vector4(1f, 0.25f, 0.2f, 8f)
        : new Vector4(1f, 0.3f, 0.25f, 16f);

    /// <inheritdoc />
    public override Vector3 LightOffset => ToRail(new Vector3(0f, 0.6f, -6.6f));

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            Build(context);
        }

        _stateTime += deltaSeconds;
        _eyeFlash = MathF.Max(0f, _eyeFlash - deltaSeconds);
        float ahead = context.AheadOfPlayer(Position);
        float ground = context.GroundY(Position.Z, spaceFloor: -12f);

        // The core gone: it's finished.
        if (_core is { IsActive: false } core)
        {
            Destroy(core.LastHitByPlayer);
            return;
        }

        switch (State)
        {
            case SpiderState.Arriving:
                if (CannotStand())
                {
                    StartFall(context);
                }
                else if (ahead < StationDistance + 25f)
                {
                    Enter(SpiderState.Walking);
                }

                break;

            case SpiderState.Walking:
                if (CannotStand())
                {
                    StartFall(context);
                    break;
                }

                Attack(deltaSeconds, context);
                break;

            case SpiderState.Falling:
                if (Position.Y - (ground + DownHeight) < 0.4f || _stateTime > 1.6f)
                {
                    Land(context);
                }

                break;

            case SpiderState.Down:
                UpdateDown(context);
                break;

            case SpiderState.Rising:
                if (_stateTime >= RiseSeconds)
                {
                    Enter(SpiderState.Walking);
                    foreach (SpiderLeg leg in _legs)
                    {
                        leg.Braced = false;
                    }
                }

                break;
        }

        Move(deltaSeconds, context, ahead, ground);
        PlaceParts();
        Frame = BodyFrame();
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        for (int i = 0; i < 5; i++)
        {
            float angle = i * MathF.Tau / 5f;
            var drift = new Vector3(MathF.Cos(angle) * 7f, (MathF.Sin(angle) * 4f) + 4f, context.PlayerSpeed * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.SpiderPart, Position + (drift * 0.3f), drift, 0, new Vector3(1.6f),
                sinkRate: 12f, lifetime: 2.2f + (i * 0.25f), spin: new Vector3(1.3f, 0.8f, 2f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    // ---- States --------------------------------------------------------------------------------------

    private void Enter(SpiderState state)
    {
        State = state;
        _stateTime = 0f;
    }

    private void Build(EnemyContext context)
    {
        _built = true;
        _core = new SpiderCore();
        _core.AttachTo(this, ToRail(CoreMount));
        context.Spawn(_core);
        GrowLegs(context, braced: false);
    }

    /// <summary>A fresh set of eight legs (the old ones, if any, retract out of play).</summary>
    private void GrowLegs(EnemyContext context, bool braced)
    {
        foreach (SpiderLeg old in _legs.Where(l => l.IsActive))
        {
            old.Leave();
        }

        _legs = new SpiderLeg[LegCount];
        for (int i = 0; i < LegCount; i++)
        {
            var leg = new SpiderLeg(i) { Braced = braced };
            (Vector3 mount, float yaw) = LegPlacement(i, SpiderLeg.Pose(SpiderLeg.CollapsedPose), 0f);
            leg.AttachTo(this, mount);
            leg.Place(mount, yaw, SpiderLeg.CollapsedPose);
            _legs[i] = leg;
            context.Spawn(leg);
        }
    }

    /// <summary>
    /// True once it can't hold itself up: either side down to a single leg (a spider needs at least two a side to
    /// stand; five lost in all always leaves one side that short).
    /// </summary>
    private bool CannotStand() =>
        _built && (_legs.Take(4).Count(l => l.IsActive) < LegsNeededPerSide || _legs.Skip(4).Count(l => l.IsActive) < LegsNeededPerSide);

    private void StartFall(EnemyContext context)
    {
        Enter(SpiderState.Falling);
        _action = SpiderAction.None;
        _thirdsAtFall = ThirdsTaken;
        foreach (SpiderLeg leg in _legs)
        {
            leg.Braced = true;
        }

        context.Play(Sfx.Impact, 1f, 0.6f);
        Callout("IT'S GOING DOWN!");
    }

    private void Land(EnemyContext context)
    {
        Enter(SpiderState.Down);
        _core?.Open(DownSeconds);
        context.Play(Sfx.Stomp, 1f, 0.6f);
        context.Play(Sfx.ExplosionLarge, 0.8f, 0.6f);
        context.Play(Sfx.HatchOpen, 1f, 0.9f);

        // Dust and broken armour thrown up where it hits.
        for (int i = 0; i < 6; i++)
        {
            float x = (i - 2.5f) * 3.2f;
            context.Effects.Smoke(Position + new Vector3(x, -2f, (i % 2) * 3f - 1.5f), new Vector3(0f, 1f, Velocity.Z * 0.6f), 2.2f);
        }

        for (int i = 0; i < 3; i++)
        {
            float side = i - 1f;
            var drift = new Vector3(side * 6f, 9f, Velocity.Z * 0.85f);
            context.Spawn(new Wreckage(EnemyKind.SpiderPart, Position + new Vector3(side * 3f, 1.5f, 0f), drift, 0, Vector3.One,
                sinkRate: 18f, lifetime: 1.4f + (i * 0.2f), spin: new Vector3(2f, 1.4f, 2.6f) * (i % 2 == 0 ? 1f : -1f)));
        }

        Callout("CORE EXPOSED - FIRE!");
    }

    /// <summary>The core stays open until a third of the health is knocked off or the window runs out.</summary>
    private void UpdateDown(EnemyContext context)
    {
        bool tookAThird = ThirdsTaken > _thirdsAtFall;
        if (!tookAThird && _stateTime < DownSeconds)
        {
            return;
        }

        _core?.Close();
        if (tookAThird)
        {
            _cycle = Math.Min(3, ThirdsTaken + 1);
            _lavaWarned = false;
            _lavaTimer = 3.5f;
            Callout(_cycle == 2 ? "WARNING  IT'S ANGRY" : "WARNING  LAST LEGS", 1);
        }
        else
        {
            Callout("IT'S GETTING BACK UP");
        }

        Enter(SpiderState.Rising);
        GrowLegs(context, braced: true);
        context.Play(Sfx.HatchOpen, 1f, 0.6f);
        _boltTimer = RiseSeconds + 0.8f;
        _missileTimer = RiseSeconds + 4f;
    }

    // ---- Moving ------------------------------------------------------------------------------------

    /// <summary>
    /// Quick, twitchy dashes from side to side, pausing between them; a bob in time with its steps; and down on its
    /// belly (leaning forward to show its core) when it falls.
    /// </summary>
    private void Move(float deltaSeconds, EnemyContext context, float ahead, float ground)
    {
        bool standing = State is SpiderState.Arriving or SpiderState.Walking;
        if (standing)
        {
            _dashTimer -= deltaSeconds;
            if (_dashTimer <= 0f)
            {
                // A new spot: somewhere ahead of the player, never far off their line. Sometimes it just holds still.
                _dashTimer = 0.45f + (_random.NextSingle() * 1.1f);
                float jump = (_random.NextSingle() - 0.5f) * 2f * 12f;
                _targetX = Math.Clamp((context.PlayerPosition.X * 0.4f) + jump, -RoamHalfWidth, RoamHalfWidth);
                _station = StationDistance + ((_random.NextSingle() - 0.5f) * 12f);
            }
        }
        else
        {
            _targetX = Position.X;
        }

        float wanted = standing ? Math.Clamp((_targetX - Position.X) * 5f, -DashSpeed, DashSpeed) : 0f;
        _sideSpeed = Approach(_sideSpeed, wanted, standing ? 9f : 4f, deltaSeconds);

        // Steps quicken as it scuttles faster.
        if (standing || State == SpiderState.Rising)
        {
            _gait += deltaSeconds * (5f + (MathF.Abs(_sideSpeed) * 0.35f));
        }

        float targetY;
        float rate, fastest;
        switch (State)
        {
            case SpiderState.Falling:
            case SpiderState.Down:
                targetY = ground + DownHeight;
                rate = 6f;
                fastest = 30f;
                break;
            case SpiderState.Rising:
                targetY = ground + StandHeight;
                rate = 2.5f;
                fastest = 8f;
                break;
            default:
                targetY = ground + StandHeight + (0.35f * MathF.Sin(_gait * 2f));
                rate = 3f;
                fastest = 12f;
                break;
        }

        float closing = Math.Clamp((ahead - _station) * 0.9f, -20f, 70f);
        Velocity = new Vector3(
            _sideSpeed,
            Math.Clamp((targetY - Position.Y) * rate, -fastest, fastest),
            context.PlayerSpeed - closing);

        // Turns a touch into its dashes (twitchy), and leans forward on its belly while down.
        float yaw = standing ? Math.Clamp(-_sideSpeed * 0.008f, -0.2f, 0.2f) + (0.03f * MathF.Sin(Age * 9f)) : 0f;
        Yaw = Approach(Yaw, yaw, 8f, deltaSeconds);
        float lean = State is SpiderState.Falling or SpiderState.Down ? -DownLean : 0f;
        Pitch = Approach(Pitch, lean, State == SpiderState.Rising ? 2.5f : 5f, deltaSeconds);
    }

    /// <summary>Puts the legs and core where they belong on the body this step, with the walking gait.</summary>
    private void PlaceParts()
    {
        if (_core is { } core)
        {
            core.Mount = ToRail(CoreMount);
            core.Follow(Yaw, Pitch);
        }

        bool collapsed = State is SpiderState.Falling or SpiderState.Down ||
                         (State == SpiderState.Rising && _stateTime < RiseSeconds * 0.4f);
        for (int i = 0; i < _legs.Length; i++)
        {
            SpiderLeg leg = _legs[i];
            if (!leg.IsActive)
            {
                continue;
            }

            // Alternating tetrapod gait: legs 0, 2, 5, 7 step together, then 1, 3, 4, 6.
            int group = ((i % 4) + (i / 4)) % 2;
            float phase = _gait + (group * MathF.PI);
            int pose;
            float swing = 0f;
            if (collapsed)
            {
                pose = SpiderLeg.CollapsedPose;
            }
            else if (leg.IsSplayed)
            {
                pose = SpiderLeg.SplayedPose;
                swing = 0.05f * MathF.Sin(Age * 23f + i);
            }
            else
            {
                pose = MathF.Sin(phase) > 0.3f ? SpiderLeg.LiftedPose : SpiderLeg.PlantedPose;
                swing = 0.13f * MathF.Cos(phase);
            }

            (Vector3 mount, float yaw) = LegPlacement(i, SpiderLeg.Pose(pose), swing);
            leg.Place(mount, yaw, pose);
        }
    }

    /// <summary>Where leg <paramref name="index"/>'s knee (its hit point) sits off the body, and the yaw to draw it with.</summary>
    private (Vector3 Mount, float Yaw) LegPlacement(int index, SpiderLegPose pose, float swing)
    {
        float side = index < 4 ? 1f : -1f;
        float angle = RightLegAngles[index % 4];
        if (side < 0f)
        {
            angle = MathF.PI - angle;
        }

        angle += swing * side;
        var root = new Vector3(MathF.Cos(angle) * 3.6f, -0.5f, MathF.Sin(angle) * 4.4f);
        Vector3 rootRail = ToRail(root);

        // The leg's outward direction, turned with the body (level: legs don't lean when the body does).
        Vector3 outward = ToRail(new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)), level: true);
        outward = Vector3.Normalize(outward with { Y = 0f });
        Vector3 mount = rootRail + (outward * pose.Knee.X) + new Vector3(0f, pose.Knee.Y, 0f);

        // The leg mesh reaches along +X; drawn facing the player (mirrored X), a yaw of a + pi points it along rail
        // angle a.
        float yaw = MathF.Atan2(outward.Z, outward.X) + MathF.PI;
        return (mount, yaw);
    }

    /// <summary>
    /// Turns an offset from the body's centre (rail axes) by the body's yaw and pitch, as the scene draws it (the mesh is
    /// turned to face the player, which mirrors X).
    /// </summary>
    private Vector3 ToRail(Vector3 local, bool level = false)
    {
        Matrix4x4 turn = Matrix4x4.CreateFromYawPitchRoll(Yaw, level ? 0f : Pitch, 0f);
        Vector3 mesh = Vector3.Transform(new Vector3(-local.X, local.Y, local.Z), turn);
        return new Vector3(-mesh.X, mesh.Y, mesh.Z);
    }

    // ---- Attacks -----------------------------------------------------------------------------------

    /// <summary>Bolts from the eyes often; a missile salvo now and then; lava streams from the second cycle.</summary>
    private void Attack(float deltaSeconds, EnemyContext context)
    {
        _actionTime += deltaSeconds;
        _missileTimer -= deltaSeconds;
        if (_cycle >= 2)
        {
            _lavaTimer -= deltaSeconds;
        }

        switch (_action)
        {
            case SpiderAction.None:
                if (_missileTimer <= 0f)
                {
                    StartAction(SpiderAction.MissileWindUp);
                    context.Play(Sfx.HatchOpen, 0.9f, 1.2f);
                }
                else if (_cycle >= 2 && _lavaTimer <= 0f)
                {
                    StartAction(SpiderAction.LavaWindUp);
                    context.Play(Sfx.Roar, 0.8f, 1.5f);
                    Callout("WARNING  LAVA", _lavaWarned ? 0 : 1);
                    _lavaWarned = true;
                }

                break;

            case SpiderAction.MissileWindUp:
                if (_actionTime >= MissileWindUp)
                {
                    LaunchMissiles(context);
                    _missileTimer = 7.5f - (_cycle * 0.5f);
                    _lavaTimer = MathF.Max(_lavaTimer, 1.5f);
                    StartAction(SpiderAction.None);
                }

                break;

            case SpiderAction.LavaWindUp:
                if (((int)(_actionTime * 30f) & 1) == 0)
                {
                    context.Effects.Spark(Position + ToRail(Mouth), Velocity, 0.6f);
                }

                if (_actionTime >= LavaWindUp)
                {
                    // The stream goes where the player was when it starts: keep moving and it misses.
                    _lavaTarget = context.PlayerPosition;
                    _lavaBlobs = 0;
                    _lavaBlobTimer = 0f;
                    StartAction(SpiderAction.Lava);
                }

                break;

            case SpiderAction.Lava:
                PourLava(deltaSeconds, context);
                break;
        }

        // Bolts, except while it's spitting lava.
        _boltTimer -= deltaSeconds;
        if (_boltTimer <= 0f && _action != SpiderAction.Lava)
        {
            _boltTimer = 1.05f - ((_cycle - 1) * 0.15f);
            FireBolts(context);
        }
    }

    private void StartAction(SpiderAction action)
    {
        _action = action;
        _actionTime = 0f;
    }

    /// <summary>A pair (three in the last cycle) of bolts from the eyes, leading the player a little.</summary>
    private void FireBolts(EnemyContext context)
    {
        Vector3 eye = Position + ToRail(_nextEye++ % 2 == 0 ? EyeLeft : EyeRight);
        int shots = _cycle >= 3 ? 3 : 2;
        for (int i = 0; i < shots; i++)
        {
            float spread = (i - ((shots - 1) * 0.5f)) * 1.6f;
            context.FireAtPlayer(eye, speedScale: 1f, spreadX: spread, lead: 0.3f);
        }

        _eyeFlash = 0.12f;
    }

    /// <summary>Missiles from the pods on its back, more each cycle (2, 3, 4).</summary>
    private void LaunchMissiles(EnemyContext context)
    {
        int count = 1 + _cycle;
        for (int i = 0; i < count; i++)
        {
            float side = (i & 1) == 0 ? -1f : 1f;
            float spread = (i / 2) * 0.35f;
            Vector3 pod = Position + ToRail(side < 0f ? PodLeft : PodRight);
            Vector3 relative = Vector3.Normalize(new Vector3(side * (0.45f + spread), 0.9f, -1f)) * context.Tuning.MissileSpeed;
            context.Spawn(new Missile(pod, relative, context.Tuning));
        }

        context.Play(Sfx.MissileLaunch);
    }

    /// <summary>A stream of lava blobs, sweeping a little across where the player was.</summary>
    private void PourLava(float deltaSeconds, EnemyContext context)
    {
        int total = _cycle >= 3 ? 16 : 12;
        _lavaBlobTimer -= deltaSeconds;
        while (_lavaBlobTimer <= 0f && _lavaBlobs < total)
        {
            _lavaBlobTimer += LavaBlobInterval;
            float t = _lavaBlobs / (float)(total - 1);
            var spread = new Vector3((t - 0.5f) * 4f, 0.8f * MathF.Sin(_lavaBlobs * 1.7f), 0f);
            context.FireLava(Position + ToRail(Mouth), _lavaTarget + spread, LavaFlightSeconds, playSound: _lavaBlobs % 3 == 0);
            _lavaBlobs++;
        }

        if (_lavaBlobs >= total)
        {
            _lavaTimer = _cycle >= 3 ? 5f : 6.5f;
            _missileTimer = MathF.Max(_missileTimer, 1.5f);
            StartAction(SpiderAction.None);
        }
    }

    /// <summary>0 plain, 1 eyes flashing (just fired), 2 missile pods glowing, 3 mouth glowing, 4 down (eyes dim).</summary>
    private int BodyFrame()
    {
        if (State is SpiderState.Falling or SpiderState.Down)
        {
            return 4;
        }

        return _action switch
        {
            SpiderAction.MissileWindUp => ((int)(_actionTime * 12f) & 1) == 0 ? 2 : 0,
            SpiderAction.LavaWindUp or SpiderAction.Lava => 3,
            _ => _eyeFlash > 0f ? 1 : 0,
        };
    }
}

/// <summary>Where a spider leg's knee and foot sit, in its own plane: X outward from the hip, Y up (units).</summary>
/// <param name="Knee">Knee offset from the hip.</param>
/// <param name="Foot">Foot (tip) offset from the hip.</param>
public readonly record struct SpiderLegPose(Vector2 Knee, Vector2 Foot);

/// <summary>
/// One of the Astro Spider's eight legs, pinned to the body at its knee. It can be shot whenever the spider stands; past
/// half damage it splays outward and stops stepping, and at nothing it breaks off and falls away.
/// </summary>
public sealed class SpiderLeg : Enemy
{
    /// <summary>Pose (and mesh frame): foot planted.</summary>
    public const int PlantedPose = 0;

    /// <summary>Pose: foot lifted mid-step.</summary>
    public const int LiftedPose = 1;

    /// <summary>Pose: damaged, splayed outward.</summary>
    public const int SplayedPose = 2;

    /// <summary>Mesh frame: splayed, sparking.</summary>
    public const int SplayedSparkFrame = 3;

    /// <summary>Pose: flat out, the body down on the ground.</summary>
    public const int CollapsedPose = 4;

    private static readonly SpiderLegPose[] Poses =
    [
        new(new Vector2(4.6f, 3.6f), new Vector2(8.8f, -8f)),
        new(new Vector2(4.9f, 4.6f), new Vector2(9.6f, -6.2f)),
        new(new Vector2(6.2f, 1.2f), new Vector2(12f, -7.2f)),
        new(new Vector2(6.2f, 1.2f), new Vector2(12f, -7.2f)),
        new(new Vector2(5.2f, 2f), new Vector2(10.5f, -2.4f)),
    ];

    private int _pose;
    private bool _wasSplayed;

    /// <summary>Creates leg <paramref name="slot"/> (0–3 right side front to back, 4–7 left); attach it to the spider.</summary>
    public SpiderLeg(int slot)
        : base(EnemyKind.SpiderLeg, Vector3.Zero, AstroSpider.LegHealth, radius: 2.6f)
    {
        Slot = slot;
    }

    /// <summary>Which leg it is.</summary>
    public int Slot { get; }

    /// <summary>True once it has taken enough damage to splay outward.</summary>
    public bool IsSplayed => Health <= AstroSpider.SplayHealth;

    /// <summary>True while it can't be hurt (the spider is down, or standing back up).</summary>
    public bool Braced { get; set; }

    /// <inheritdoc />
    public override bool IsShielded => Braced;

    /// <inheritdoc />
    public override float ExplosionSize => 2.5f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.35f);

    /// <summary>The knee and foot for pose (frame) <paramref name="pose"/>.</summary>
    public static SpiderLegPose Pose(int pose) => Poses[Math.Clamp(pose, 0, Poses.Length - 1)];

    /// <summary>Sets where it hangs off the body, the yaw it's drawn with and its pose (called by the spider).</summary>
    public void Place(Vector3 mount, float yaw, int pose)
    {
        Mount = mount;
        Yaw = yaw;
        _pose = pose;
        Frame = pose;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (IsSplayed && !_wasSplayed)
        {
            // It buckles: a crunch and a shower of sparks.
            context.Play(Sfx.Impact, 0.9f, 1.3f);
            context.Effects.Spark(Position, Velocity, 1.6f);
        }

        _wasSplayed = IsSplayed;
        Frame = _pose == SplayedPose && ((int)(Age * 10f) & 1) == 0 ? SplayedSparkFrame : _pose;
        if (IsSplayed && ((int)(Age * 60f) % 17) == 0)
        {
            context.Effects.Spark(Position, Velocity, 0.6f);
            context.Effects.Smoke(Position + new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1f, Velocity.Z * 0.5f), 0.8f);
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        float side = Slot < 4 ? 1f : -1f;
        var drift = new Vector3(side * 7f, 4f, (Parent?.Velocity.Z ?? context.PlayerSpeed) * 0.9f);
        context.Spawn(new Wreckage(EnemyKind.SpiderLeg, Position, drift, SplayedPose, Vector3.One, sinkRate: 16f, lifetime: 1.8f,
            spin: new Vector3(0.8f, 1.6f, 2.4f) * side));
        context.Play(Sfx.Impact, 1f, 0.8f);
    }
}

/// <summary>
/// The Astro Spider's core, set into the top of its body under an armoured hatch. The hatch only opens while the
/// spider is down; the core's health is the whole boss bar, a third coming off each fall.
/// </summary>
public sealed class SpiderCore : VulnerablePart
{
    /// <summary>Creates the core (attach it to the spider).</summary>
    public SpiderCore()
        : base(EnemyKind.SpiderCore, AstroSpider.CoreHealth, radius: 2.4f)
    {
    }

    /// <inheritdoc />
    public override float ExplosionSize => 4f;

    /// <summary>Sealed, shots pass over it to the body's armour (so it never shadows a leg); open, it takes them.</summary>
    public override bool StopsShots => IsOpen;

    /// <inheritdoc />
    public override Vector4? Light => IsOpen ? new Vector4(1f, 0.55f, 0.15f, 14f) : null;

    /// <summary>Turns it with the body (called by the spider).</summary>
    public void Follow(float yaw, float pitch)
    {
        Yaw = yaw;
        Pitch = pitch;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        UpdateOpen(deltaSeconds);

        // Frame 0 sealed, 1/2 open and pulsing.
        Frame = IsOpen ? 1 + ((int)(Age * 6f) & 1) : 0;
    }
}
