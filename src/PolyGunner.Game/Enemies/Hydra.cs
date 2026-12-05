using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Audio;

namespace PolyGunner.Game.Enemies;

/// <summary>What the Hydra is doing.</summary>
public enum HydraState
{
    /// <summary>Bounding in from far ahead.</summary>
    Arriving,

    /// <summary>Between attacks: skittering, hopping, swaying its necks, now and then bolting off ahead and back.</summary>
    Prowling,

    /// <summary>Lunging its heads at the player, one at a time: each rears back with its eyes flashing, then strikes.</summary>
    Lunging,

    /// <summary>Spitting a sweeping stream of lava from one head (two once it's angry).</summary>
    SpittingLava,

    /// <summary>Spinning round and sweeping its long tail across the path at the player's height: go over or under.</summary>
    TailSweep,

    /// <summary>Turned tail and running away, the weak point on its back glowing: the only time it can be hurt.</summary>
    Exposed,
}

/// <summary>
/// The Hydra: a huge steel three-headed beast on four legs, prowling the ground about 80 units ahead and keeping
/// pace. It hops and skitters about, sways its necks, and now and then bolts off ahead and comes back. Its attacks:
/// a head rears back with its eyes flashing and lunges at where the player is (shoot it while it rears to stagger it
/// and cancel the bite); a head spits a stream of lava that sweeps across the player's height; and it spins round and
/// sweeps a long tail across the path at the player's height, which they have to go over or under. Every so often it
/// turns tail and runs, showing the glowing weak point on its back: the only place it can be hurt. Each third of the
/// weak point's health knocked off ends the run and makes it angrier: shorter pauses, more heads lunging in turn, two
/// lava streams, a faster tail, and lava spat back over its shoulder while it runs.
/// </summary>
public sealed class Hydra : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "hydra";

    /// <summary>How far ahead it prowls.</summary>
    public const float StationDistance = 80f;

    /// <summary>Hits on the weak point to bring it down (three thirds).</summary>
    public const int WeakPointHealth = 45;

    /// <summary>Hits on a rearing or lunging head that stagger it and cancel the bite.</summary>
    public const int StaggerHits = 5;

    /// <summary>Heads on long necks.</summary>
    public const int HeadCount = 3;

    /// <summary>Segments drawn along each neck.</summary>
    public const int NeckSegments = 8;

    /// <summary>The tail's full length when it sweeps.</summary>
    public const float TailLength = 95f;

    /// <summary>The tail's length at rest.</summary>
    public const float TailRestLength = 13f;

    /// <summary>How high its body rides above the ground.</summary>
    public const float StandHeight = 8f;

    /// <summary>Body frames: four walk-cycle poses, then crouched, then leaping.</summary>
    public const int WalkFrames = 4;

    /// <summary>The crouched body frame (before a hop and on landing).</summary>
    public const int CrouchFrame = 4;

    /// <summary>The leaping body frame (legs stretched out in the air).</summary>
    public const int LeapFrame = 5;

    /// <summary>Body frames in all.</summary>
    public const int BodyFrames = 6;

    private const float ArrivalDistance = 230f;
    private const float BoltDistance = 135f;
    private const float RunAwayDistance = 108f;
    private const float SpaceFloor = -14f;
    private const float Gravity = 46f;
    private const float HopSpeed = 17f;
    private const float CrouchSeconds = 0.2f;
    private const float LandSeconds = 0.25f;

    private const float TelegraphSeconds = 0.85f;
    private const float StrikeSeconds = 0.55f;
    private const float HoldSeconds = 0.3f;
    private const float RetractSeconds = 0.8f;
    private const float LungeReach = 1.5f;

    private const float LavaWindupSeconds = 0.7f;
    private const float StreamSeconds = 1.1f;
    private const float LavaRecoverSeconds = 0.5f;
    private const float BlobInterval = 0.08f;
    private const float SecondStreamDelay = 0.45f;
    private const float LavaSweep = 7f;
    private const float LavaFlightSeconds = 1.15f;

    private const float TailWindupSeconds = 1.5f;
    private const float TailRecoverSeconds = 1.1f;
    private const float TailStartAngle = 50f * MathF.PI / 180f;
    private const float TailRestPitch = -0.45f;
    private const float TailMinHeight = -3.3f; // the flight box runs -6.5..8: leave room above and below
    private const float TailMaxHeight = 4.8f;

    private const float TurnSeconds = 0.8f;
    private const float RunSeconds = 6.5f;
    private const float BackSpitInterval = 2.4f;

    /// <summary>Where the necks join the shoulders (mesh space: -Z toward the player).</summary>
    internal static readonly Vector3[] NeckBases = [new(-3.2f, 4.2f, -4.6f), new(0f, 5.2f, -5.2f), new(3.2f, 4.2f, -4.6f)];

    /// <summary>Where each head rests (mesh space).</summary>
    private static readonly Vector3[] HeadRests = [new(-7.5f, 9f, -11f), new(0f, 10.5f, -13f), new(7.5f, 9f, -11f)];

    /// <summary>A rearing head pulls up and back by this much (mesh space).</summary>
    private static readonly Vector3 RearBack = new(0f, 3f, 4.5f);

    /// <summary>Where the weak point sits on its back (mesh space).</summary>
    internal static readonly Vector3 WeakPointMount = new(0f, 5.6f, 9f);

    /// <summary>Where the tail joins its rump (mesh space).</summary>
    internal static readonly Vector3 TailRoot = new(0f, 2.6f, 15.6f);

    private static readonly Vector3 TorsoMin = new(-4.8f, -3f, -5.5f);
    private static readonly Vector3 TorsoMax = new(4.8f, 5.5f, 15.8f);
    private static readonly Vector3[] Feet = [new(-4.8f, -8f, -2f), new(4.8f, -8f, -2f), new(-4.8f, -8f, 12f), new(4.8f, -8f, 12f)];

    /// <summary>The attacks it works through, in order: the back is shown every few attacks.</summary>
    private static readonly HydraState[] AttackOrder =
    [
        HydraState.Lunging, HydraState.SpittingLava, HydraState.TailSweep, HydraState.Exposed,
        HydraState.Lunging, HydraState.SpittingLava, HydraState.Lunging, HydraState.TailSweep, HydraState.SpittingLava, HydraState.Exposed,
    ];

    private readonly Random _random = new(23);
    private readonly Box3[] _solids = new Box3[1];
    private readonly HydraHead[] _heads = new HydraHead[HeadCount];
    private readonly HydraNeck[,] _necks = new HydraNeck[HeadCount, NeckSegments];
    private readonly Vector3[] _headOffsets = new Vector3[HeadCount];
    private readonly float[] _neckStretch = new float[HeadCount];
    private HydraTail? _tail;
    private HydraWeakPoint? _weakPoint;
    private bool _built;

    private float _stateTime;
    private int _step;
    private int _attackIndex;
    private float _attackTimer;

    // Getting about.
    private float _standY;
    private float _station = StationDistance;
    private float _maxClosing = 60f;
    private float _targetX;
    private float _moveTimer = 1f;
    private float _boltTimer;
    private bool _airborne;
    private bool _hopQueued;
    private float _vy;
    private float _crouchTimer;
    private float _landTimer;
    private float _walkPhase;
    private float _gaitRate = 6f;
    private bool _planted;
    private float _yawTarget;

    // Attacks.
    private int _nextHead;
    private int _attackHead;
    private int _secondHead = -1;
    private int _lungesLeft;
    private float _phaseSeconds;
    private Vector3 _lungeFrom;
    private Vector3 _lungeTarget;
    private float _blobTimer;
    private int _blobCount;
    private Vector2 _lavaCentre;
    private float _lavaDirection = 1f;
    private float _tailSide = 1f;
    private float _tailYawOffset;
    private float _tailAngle;
    private float _tailLength = TailRestLength;
    private float _backSpitTimer;

    /// <summary>Creates the Hydra well ahead of <paramref name="playerPosition"/>.</summary>
    public Hydra(Vector3 playerPosition)
        : base(EnemyKind.Hydra, playerPosition + new Vector3(0f, 0f, ArrivalDistance), health: 1, radius: 5f)
    {
        _targetX = playerPosition.X;
    }

    /// <summary>What it's doing now.</summary>
    public HydraState State { get; private set; } = HydraState.Arriving;

    /// <summary>Its three heads (empty until its first update builds them).</summary>
    public IReadOnlyList<HydraHead> Heads => _built ? _heads : [];

    /// <summary>Its tail, once built.</summary>
    public HydraTail? Tail => _tail;

    /// <summary>The weak point on its back, once built.</summary>
    public HydraWeakPoint? WeakPoint => _weakPoint;

    /// <summary>Thirds of the weak point's health knocked off so far (0–3): each makes it angrier.</summary>
    public int ThirdsTaken { get; private set; }

    /// <summary>Hops landed so far.</summary>
    public int Hops { get; private set; }

    /// <summary>Head lunges launched so far.</summary>
    public int Lunges { get; private set; }

    /// <summary>Lunges cancelled by shooting the head while it reared or struck.</summary>
    public int Staggers { get; private set; }

    /// <summary>Tail sweeps started so far.</summary>
    public int TailSweeps { get; private set; }

    /// <summary>The head rearing or lunging right now, or null.</summary>
    public HydraHead? LungingHead => State == HydraState.Lunging && _step < 3 ? _heads[_attackHead] : null;

    /// <summary>The rail-space height the tail sweeps through at the player's depth.</summary>
    public float TailHeight { get; private set; }

    /// <inheritdoc />
    public override string DisplayName => "HYDRA";

    /// <inheritdoc />
    public override float HealthFraction =>
        _weakPoint is null ? 1f : _weakPoint.IsActive ? _weakPoint.Health / (float)WeakPointHealth : 0f;

    /// <inheritdoc />
    public override bool IsVulnerableNow => _weakPoint is { IsOpen: true };

    /// <inheritdoc />
    public override string? Objective => State == HydraState.TailSweep && _step < 2 ? "OVER OR UNDER THE TAIL" : null;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <summary>Shots aren't stopped by its (small) collision sphere: they spark off its hull's solid box instead.</summary>
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override float ExplosionSize => 9f;

    /// <inheritdoc />
    public override float ContactDamage => 25f;

    /// <summary>The molten furnace glowing in its chest.</summary>
    public override Vector4? Light => new Vector4(1f, 0.45f, 0.12f, 20f);

    /// <inheritdoc />
    public override Vector3 LightOffset => BodyToRail(new Vector3(0f, 1f, -6f));

    /// <summary>The armoured torso as a solid box: the player bumps off it and shots spark on it.</summary>
    public override IReadOnlyList<Box3> Solids
    {
        get
        {
            Vector3 min = new(float.MaxValue), max = new(float.MinValue);
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? TorsoMin.X : TorsoMax.X,
                    (i & 2) == 0 ? TorsoMin.Y : TorsoMax.Y,
                    (i & 4) == 0 ? TorsoMin.Z : TorsoMax.Z);
                Vector3 rail = BodyToRail(corner);
                min = Vector3.Min(min, rail);
                max = Vector3.Max(max, rail);
            }

            _solids[0] = new Box3(Position + min, Position + max);
            return _solids;
        }
    }

    /// <summary>
    /// Turns a point in the body's mesh space (-Z toward the player, as drawn) into a rail-space offset from its
    /// position, allowing for how it's turned. The scene faces meshes back down the rail, which mirrors X.
    /// </summary>
    public Vector3 BodyToRail(Vector3 local)
    {
        Vector3 turned = Vector3.Transform(local, Matrix4x4.CreateFromYawPitchRoll(Yaw, Pitch, Roll));
        return turned with { X = -turned.X };
    }

    /// <summary>The rail-space direction a mesh points (its -Z) when drawn with <paramref name="yaw"/> and <paramref name="pitch"/>.</summary>
    public static Vector3 PointingAlong(float yaw, float pitch) =>
        new(MathF.Cos(pitch) * MathF.Sin(yaw), MathF.Sin(pitch), -MathF.Cos(pitch) * MathF.Cos(yaw));

    /// <summary>The yaw and pitch that point a mesh (its -Z) along the rail-space <paramref name="direction"/>.</summary>
    public static (float Yaw, float Pitch) AnglesFor(Vector3 direction)
    {
        float flat = MathF.Sqrt((direction.X * direction.X) + (direction.Z * direction.Z));
        if (flat < 1e-5f && MathF.Abs(direction.Y) < 1e-5f)
        {
            return (0f, 0f);
        }

        return (MathF.Atan2(direction.X, -direction.Z), MathF.Atan2(direction.Y, flat));
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_built)
        {
            Build(context);
        }

        if (_weakPoint is { IsActive: false } weakPoint)
        {
            Destroy(weakPoint.LastHitByPlayer);
            return;
        }

        _stateTime += deltaSeconds;
        Yaw = WrapAngle(Yaw); // every target below is taken relative to this, so the wrap never shows
        _standY =context.GroundY(Position.Z, SpaceFloor) + StandHeight;
        float ahead = context.AheadOfPlayer(Position);

        // Defaults each step; the state below adjusts them.
        _planted = false;
        _station = StationDistance;
        _maxClosing = 35f;
        _gaitRate = 5f;
        _yawTarget = Nearest(0f);

        switch (State)
        {
            case HydraState.Arriving:
                _maxClosing = 60f;
                _gaitRate = 9f;
                _targetX = context.PlayerPosition.X * 0.3f;
                QueueHop();
                if (ahead < StationDistance + 20f && !_airborne)
                {
                    context.Play(Sfx.Roar, 1f, 0.8f);
                    EnterProwl(firstPause: 1.6f);
                }

                break;

            case HydraState.Prowling:
                UpdateProwl(deltaSeconds, context, ahead);
                break;

            case HydraState.Lunging:
                UpdateLunge(context);
                break;

            case HydraState.SpittingLava:
                UpdateLava(deltaSeconds, context);
                break;

            case HydraState.TailSweep:
                UpdateTail(deltaSeconds, context);
                break;

            case HydraState.Exposed:
                UpdateExposed(deltaSeconds, context);
                break;
        }

        UpdateMotion(deltaSeconds, context);
        PoseParts(deltaSeconds, context);
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.Roar, 1f, 0.6f);
        context.Play(Sfx.BossExplosion);
        foreach (HydraHead head in _heads)
        {
            if (head is null)
            {
                continue;
            }

            var drift = new Vector3(head.Mount.X * 0.6f, 8f, context.PlayerSpeed * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.HydraHead, head.Position, drift, 2, Vector3.One, sinkRate: 14f,
                lifetime: 2.2f + (head.Index * 0.3f), spin: new Vector3(2.2f, 1.4f, 1.8f) * (head.Index % 2 == 0 ? 1f : -1f)));
        }

        for (int i = 0; i < 4; i++)
        {
            float angle = i * MathF.Tau / 4f;
            var drift = new Vector3(MathF.Cos(angle) * 7f, (MathF.Sin(angle) * 4f) + 4f, context.PlayerSpeed * 0.75f);
            context.Spawn(new Wreckage(EnemyKind.Hydra, Position + (drift * 0.3f), drift, LeapFrame, new Vector3(0.3f),
                sinkRate: 12f, lifetime: 2f + (i * 0.3f), spin: new Vector3(1.2f, 1.8f, 0.9f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    // ---- Building ---------------------------------------------------------------------------------------

    private void Build(EnemyContext context)
    {
        _built = true;

        // The weak point goes in first, so shots at the back reach it before anything else.
        _weakPoint = new HydraWeakPoint();
        _weakPoint.AttachTo(this, BodyToRail(WeakPointMount));
        context.Spawn(_weakPoint);

        for (int i = 0; i < HeadCount; i++)
        {
            _headOffsets[i] = BodyToRail(HeadRests[i]);
            _heads[i] = new HydraHead(i);
            _heads[i].AttachTo(this, _headOffsets[i]);
            context.Spawn(_heads[i]);
            for (int s = 0; s < NeckSegments; s++)
            {
                var neck = new HydraNeck();
                neck.AttachTo(this, BodyToRail(NeckBases[i]));
                neck.Disable(); // scenery: never shot, rammed or targeted
                _necks[i, s] = neck;
                context.Spawn(neck);
            }
        }

        _tail = new HydraTail();
        _tail.AttachTo(this, BodyToRail(TailRoot));
        context.Spawn(_tail);
    }

    // ---- Getting about ----------------------------------------------------------------------------------

    private void EnterProwl(float firstPause)
    {
        State = HydraState.Prowling;
        _stateTime = 0f;
        _step = 0;
        _attackTimer = firstPause;
        _moveTimer = 0.6f;
        _secondHead = -1;
        foreach (HydraHead head in _heads)
        {
            head.IsStriking = false;
            head.IsGlaring = false;
        }

        if (_tail is not null)
        {
            _tail.IsSweeping = false;
        }
    }

    /// <summary>Pause between attacks: shorter as it gets angrier.</summary>
    private float AttackPause => ThirdsTaken switch
    {
        0 => 2.4f,
        1 => 1.8f,
        _ => 1.3f,
    };

    private void UpdateProwl(float deltaSeconds, EnemyContext context, float ahead)
    {
        _boltTimer -= deltaSeconds;
        if (_boltTimer > 0f)
        {
            // Bolting: scrambles off ahead (still facing the player), then comes back.
            _station = BoltDistance;
            _maxClosing = 55f;
            _gaitRate = 12f;
        }

        _moveTimer -= deltaSeconds;
        if (_moveTimer <= 0f && !_airborne && _crouchTimer <= 0f)
        {
            ChooseMove(context);
        }

        bool inRange = ahead is > 55f and < 115f && _boltTimer <= 0f;
        if (inRange)
        {
            _attackTimer -= deltaSeconds;
        }

        if (_attackTimer <= 0f && inRange && !_airborne && _crouchTimer <= 0f)
        {
            StartAttack(context);
        }
    }

    /// <summary>Picks its next bit of animal business: a skitter sideways, a hop, or (now and then) a bolt.</summary>
    private void ChooseMove(EnemyContext context)
    {
        float roll = _random.NextSingle();
        float newX = (context.PlayerPosition.X * 0.3f) + ((_random.NextSingle() - 0.5f) * 18f);
        if (roll < 0.35f)
        {
            _targetX = newX;
            _moveTimer = 1.3f + _random.NextSingle();
        }
        else if (roll < 0.9f || _attackTimer < 2f)
        {
            // (No bolting off with an attack nearly due: it would only stall the fight.)
            _targetX = newX;
            QueueHop();
            _moveTimer = 1.5f + _random.NextSingle();
        }
        else
        {
            _boltTimer = 1.8f;
            _moveTimer = 3.2f;
            context.Play(Sfx.Roar, 0.6f, 1.3f);
        }
    }

    private void QueueHop()
    {
        if (_airborne || _crouchTimer > 0f || _landTimer > 0f || _hopQueued)
        {
            return;
        }

        _hopQueued = true;
        _crouchTimer = CrouchSeconds;
    }

    /// <summary>Holds its distance and lane, hops, keeps its feet on the ground, turns and leans, and picks a body frame.</summary>
    private void UpdateMotion(float deltaSeconds, EnemyContext context)
    {
        float ahead = context.AheadOfPlayer(Position);
        float closing = Math.Clamp((ahead - _station) * 1.2f, -_maxClosing, _maxClosing);
        float sideSpeed = _airborne ? 16f : 10f;
        float vx = _planted && !_airborne ? 0f : Math.Clamp((_targetX - Position.X) * 1.5f, -sideSpeed, sideSpeed);
        float vy;

        _landTimer = MathF.Max(0f, _landTimer - deltaSeconds);
        if (_airborne)
        {
            _vy -= Gravity * deltaSeconds;
            vy = _vy;
            if (_vy < 0f && Position.Y + (vy * deltaSeconds) <= _standY)
            {
                Land(context);
                vy = 0f;
            }
        }
        else
        {
            if (_crouchTimer > 0f)
            {
                _crouchTimer -= deltaSeconds;
                if (_crouchTimer <= 0f && _hopQueued)
                {
                    _hopQueued = false;
                    _airborne = true;
                    _vy = HopSpeed;
                }
            }

            float bob = State == HydraState.Exposed ? 0.8f * MathF.Abs(MathF.Sin(_walkPhase * MathF.PI * 0.5f)) : 0.25f * MathF.Sin(Age * 2.1f);
            float crouch = _crouchTimer > 0f || _landTimer > 0f ? -1.2f : 0f;
            vy = _airborne ? _vy : Math.Clamp((_standY + bob + crouch - Position.Y) * 6f, -20f, 20f);
        }

        Velocity = new Vector3(vx, vy, context.PlayerSpeed - closing);

        // Attitude: turn toward the yaw it wants (the tail sweep drives yaw itself), lean into the motion.
        if (!(State == HydraState.TailSweep && _step == 1))
        {
            float lean = MathF.Cos(_yawTarget) > 0f ? vx * 0.02f : -vx * 0.02f;
            Yaw = Approach(Yaw, _yawTarget + lean, 4.5f, deltaSeconds);
        }

        float pitch = _airborne ? Math.Clamp(_vy * 0.012f, -0.25f, 0.25f) : 0.03f * MathF.Sin(Age * 2.1f);
        if (State == HydraState.Lunging && _step is 1 or 2)
        {
            pitch = -0.12f;
        }

        Pitch = Approach(Pitch, pitch, 8f, deltaSeconds);
        Roll = Approach(Roll, -vx * 0.012f, 5f, deltaSeconds);

        // Legs: a trot whose speed follows how hard it's moving; planted legs hold still.
        float effort = MathF.Abs(vx) + (MathF.Abs(closing) * 0.15f);
        float rate = _planted ? effort * 0.3f : _gaitRate + (effort * 0.3f);
        _walkPhase += rate * deltaSeconds * 0.5f;
        Frame = _airborne ? LeapFrame : _crouchTimer > 0f || _landTimer > 0f ? CrouchFrame : (int)_walkPhase % WalkFrames;
    }

    /// <summary>Touches down with a stomp and a puff of dust from each foot.</summary>
    private void Land(EnemyContext context)
    {
        _airborne = false;
        _vy = 0f;
        _landTimer = LandSeconds;
        Position = Position with { Y = _standY };
        Hops++;
        context.Play(Sfx.Stomp, 1f, 0.8f + (_random.NextSingle() * 0.15f));
        foreach (Vector3 foot in Feet)
        {
            Vector3 at = Position + BodyToRail(foot);
            context.Effects.Smoke(at, new Vector3(0f, 0f, context.PlayerSpeed * 0.8f), 1.2f);
            context.Effects.Spark(at, new Vector3(0f, 2f, context.PlayerSpeed), 1f);
        }
    }

    // ---- Attacks ----------------------------------------------------------------------------------------

    private void StartAttack(EnemyContext context)
    {
        HydraState attack = AttackOrder[_attackIndex % AttackOrder.Length];
        _attackIndex++;
        State = attack;
        _stateTime = 0f;
        _step = 0;
        _hopQueued = false;
        _crouchTimer = 0f;

        switch (attack)
        {
            case HydraState.Lunging:
                _lungesLeft = 1 + ThirdsTaken;
                BeginTelegraph(context);
                break;

            case HydraState.SpittingLava:
                _attackHead = TakeNextHead();
                _secondHead = ThirdsTaken >= 1 ? (_attackHead + 1) % HeadCount : -1;
                _heads[_attackHead].IsGlaring = true;
                if (_secondHead >= 0)
                {
                    _heads[_secondHead].IsGlaring = true;
                }

                context.Play(Sfx.Roar, 0.8f, 1.25f);
                break;

            case HydraState.TailSweep:
                BeginTail(context);
                break;

            case HydraState.Exposed:
                context.Play(Sfx.Roar, 0.9f, 0.9f);
                break;
        }
    }

    private int TakeNextHead()
    {
        int head = _nextHead % HeadCount;
        _nextHead++;
        return head;
    }

    private void SetStep(int step, float seconds = 0f)
    {
        _step = step;
        _stateTime = 0f;
        _phaseSeconds = seconds;
    }

    // ---- Lunge ----

    private void BeginTelegraph(EnemyContext context)
    {
        _attackHead = TakeNextHead();
        HydraHead head = _heads[_attackHead];
        head.ResetHits();
        head.IsGlaring = true;
        SetStep(0, ThirdsTaken >= 2 ? TelegraphSeconds * 0.8f : TelegraphSeconds);
        context.Play(Sfx.Roar, 0.7f, 1.5f);
    }

    /// <summary>Rear (eyes flashing), strike at where the player was, hold, pull back; once per head in the chain.</summary>
    private void UpdateLunge(EnemyContext context)
    {
        _planted = true;
        _gaitRate = 0f;
        HydraHead head = _heads[_attackHead];

        if (_step < 3 && head.HitsTaken >= StaggerHits)
        {
            // Shot while rearing or striking: it reels back and the bite is off.
            Staggers++;
            head.IsStriking = false;
            head.IsGlaring = false;
            head.Stagger();
            context.Play(Sfx.Roar, 1f, 0.7f);
            context.Effects.Spark(head.Position, Velocity, 3f);
            if (Staggers == 1)
            {
                Callout("HEAD STAGGERED!");
            }

            _lungeFrom = _headOffsets[_attackHead];
            SetStep(3, RetractSeconds * 0.7f);
            return;
        }

        if (_stateTime < _phaseSeconds)
        {
            return;
        }

        switch (_step)
        {
            case 0:
                // Strike along a fixed line at where the player is now: they have to move out of it.
                _lungeFrom = _headOffsets[_attackHead];
                _lungeTarget = context.PlayerPosition - Position + new Vector3(0f, 0f, LungeReach);
                head.IsStriking = true;
                Lunges++;
                context.Play(Sfx.Slash, 1f, 0.6f);
                SetStep(1, StrikeSeconds);
                break;

            case 1:
                context.Play(Sfx.Stomp, 0.7f, 1.6f); // jaws snapping shut
                SetStep(2, HoldSeconds);
                break;

            case 2:
                head.IsStriking = false;
                _lungeFrom = _headOffsets[_attackHead];
                SetStep(3, RetractSeconds);
                break;

            default:
                head.IsGlaring = false;
                head.IsStriking = false;
                _lungesLeft--;
                if (_lungesLeft > 0)
                {
                    BeginTelegraph(context);
                }
                else
                {
                    EnterProwl(AttackPause);
                }

                break;
        }
    }

    // ---- Lava ----

    /// <summary>Rear up with jaws open, then a stream of lava sweeping across the player's height; two heads once it's angry.</summary>
    private void UpdateLava(float deltaSeconds, EnemyContext context)
    {
        _planted = true;
        _gaitRate = 0f;

        switch (_step)
        {
            case 0:
                if (_stateTime >= LavaWindupSeconds)
                {
                    SetStep(1);
                    _blobTimer = 0f;
                    _blobCount = 0;
                    _lavaDirection = -_lavaDirection;
                    _lavaCentre = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
                }

                break;

            case 1:
            {
                _blobTimer -= deltaSeconds;
                bool secondDone = _secondHead < 0 || _stateTime >= SecondStreamDelay + StreamSeconds;
                if (_blobTimer <= 0f)
                {
                    _blobTimer += BlobInterval;
                    bool sound = _blobCount % 3 == 0;
                    if (_stateTime < StreamSeconds)
                    {
                        SpitBlob(context, _attackHead, _stateTime / StreamSeconds, _lavaDirection, sound);
                    }

                    if (_secondHead >= 0 && _stateTime >= SecondStreamDelay && _stateTime < SecondStreamDelay + StreamSeconds)
                    {
                        SpitBlob(context, _secondHead, (_stateTime - SecondStreamDelay) / StreamSeconds, -_lavaDirection, sound);
                    }

                    _blobCount++;
                }

                if (_stateTime >= StreamSeconds && secondDone)
                {
                    SetStep(2);
                }

                break;
            }

            default:
                if (_stateTime >= LavaRecoverSeconds)
                {
                    EnterProwl(AttackPause);
                }

                break;
        }
    }

    /// <summary>One blob of a stream: aimed through the locked centre (drifting a little after the player), swept across.</summary>
    private void SpitBlob(EnemyContext context, int headIndex, float progress, float direction, bool sound)
    {
        HydraHead head = _heads[headIndex];
        if (!head.IsActive)
        {
            return;
        }

        Vector3 mouth = head.Position + (PointingAlong(head.Yaw, head.Pitch) * 3.5f);
        float centreX = float.Lerp(_lavaCentre.X, context.PlayerPosition.X, 0.3f);
        float centreY = float.Lerp(_lavaCentre.Y, context.PlayerPosition.Y, 0.3f);
        float sweep = float.Lerp(-LavaSweep, LavaSweep, Math.Clamp(progress, 0f, 1f)) * direction;
        var target = new Vector3(centreX + sweep, centreY, context.PlayerPosition.Z);
        context.FireLava(mouth, target, LavaFlightSeconds, sound);
    }

    // ---- Tail ----

    private void BeginTail(EnemyContext context)
    {
        TailSweeps++;
        _tailSide = (TailSweeps & 1) == 1 ? 1f : -1f;
        TailHeight = Math.Clamp(context.PlayerPosition.Y, TailMinHeight, TailMaxHeight);

        // The body turns so the tail points out to one side, then the whole beast spins as the tail sweeps across.
        float startAngle = _tailSide * TailStartAngle;
        _tailYawOffset = Nearest(startAngle + MathF.PI) - startAngle;
        _tailAngle = startAngle;
        SetStep(0, TailWindupSeconds);
        Callout("WARNING  TAIL", 1);
        context.Play(Sfx.Roar, 1f, 1f);
        if (_tail is not null)
        {
            _tail.IsSweeping = true;
        }
    }

    /// <summary>Spin round and stretch the tail out to one side, sweep it across the player's depth, then curl it back in.</summary>
    private void UpdateTail(float deltaSeconds, EnemyContext context)
    {
        _planted = true;
        _gaitRate = 2f;
        float sweepSpeed = (22f + (ThirdsTaken * 4f)) * MathF.PI / 180f;

        switch (_step)
        {
            case 0:
            {
                _yawTarget = Nearest(_tailAngle + _tailYawOffset);
                float t = Math.Clamp(_stateTime / (TailWindupSeconds * 0.85f), 0f, 1f);
                _tailLength = float.Lerp(TailRestLength, TailLength, t * t * (3f - (2f * t)));
                if (_stateTime >= _phaseSeconds)
                {
                    SetStep(1);
                    context.Play(Sfx.Slash, 1f, 0.5f);
                }

                break;
            }

            case 1:
                _tailLength = TailLength;
                _tailAngle -= _tailSide * sweepSpeed * deltaSeconds;
                Yaw = _tailAngle + _tailYawOffset;
                _yawTarget = Yaw;
                if (_tailSide * _tailAngle <= -TailStartAngle)
                {
                    SetStep(2, TailRecoverSeconds);
                    if (_tail is not null)
                    {
                        _tail.IsSweeping = false;
                    }
                }

                break;

            default:
            {
                float t = Math.Clamp(_stateTime / (TailRecoverSeconds * 0.8f), 0f, 1f);
                _tailLength = float.Lerp(TailLength, TailRestLength, t);
                if (_stateTime >= _phaseSeconds)
                {
                    _tailLength = TailRestLength;
                    EnterProwl(AttackPause);
                }

                break;
            }
        }
    }

    // ---- Exposed ----

    /// <summary>Turn tail, run (weak point open), turn back. Losing a third of its health cuts the run short.</summary>
    private void UpdateExposed(float deltaSeconds, EnemyContext context)
    {
        switch (_step)
        {
            case 0:
                _planted = true;
                _yawTarget = Nearest(MathF.PI);
                if (_stateTime >= TurnSeconds)
                {
                    SetStep(1);
                    _weakPoint?.Open(RunSeconds);
                    _backSpitTimer = 1.2f;
                    context.Play(Sfx.HatchOpen, 1f, 1.1f);
                    Callout("WEAK POINT EXPOSED - FIRE!");
                }

                break;

            case 1:
            {
                _yawTarget = Nearest(MathF.PI);
                _station = RunAwayDistance;
                _maxClosing = 25f;
                _gaitRate = 10f;
                _targetX = (context.PlayerPosition.X * 0.3f) + (6f * MathF.Sin(Age * 0.8f));

                int thirds = _weakPoint is null ? 0 : (WeakPointHealth - _weakPoint.Health) / (WeakPointHealth / 3);
                if (thirds > ThirdsTaken)
                {
                    ThirdsTaken = Math.Min(thirds, 3);
                    _weakPoint?.Close();
                    context.Play(Sfx.Roar, 1f, 0.75f);
                    if (ThirdsTaken < 3)
                    {
                        Callout(ThirdsTaken == 1 ? "WARNING  HYDRA ENRAGED" : "WARNING  HYDRA FRENZY", 1);
                    }

                    SetStep(2);
                    break;
                }

                if (ThirdsTaken >= 2)
                {
                    // Furious: a head looks back over its shoulder and spits a short burst.
                    _backSpitTimer -= deltaSeconds;
                    if (_backSpitTimer <= 0f)
                    {
                        _backSpitTimer = BackSpitInterval;
                        HydraHead head = _heads[TakeNextHead()];
                        for (int i = 0; i < 4; i++)
                        {
                            context.FireLavaAtPlayer(head.Position, LavaFlightSeconds + (i * 0.1f), new Vector2((i - 1.5f) * 2.5f, 0f), playSound: i == 0);
                        }
                    }
                }

                if (_stateTime >= RunSeconds)
                {
                    _weakPoint?.Close();
                    SetStep(2);
                }

                break;
            }

            default:
                _planted = true;
                _yawTarget = Nearest(0f);
                if (_stateTime >= TurnSeconds)
                {
                    EnterProwl(AttackPause);
                }

                break;
        }
    }

    // ---- Posing the heads, necks, tail and weak point -------------------------------------------------------

    private void PoseParts(float deltaSeconds, EnemyContext context)
    {
        Vector3 toPlayer = context.PlayerPosition - Position;
        Vector3 facing = PointingAlong(Yaw, 0f);

        for (int i = 0; i < HeadCount; i++)
        {
            HydraHead head = _heads[i];
            if (!head.IsActive)
            {
                continue;
            }

            float phase = i * 2.1f;
            var sway = new Vector3(1.2f * MathF.Sin((Age * 1.3f) + phase), 0.8f * MathF.Sin((Age * 1.7f) + i), 1f * MathF.Cos((Age * 1.1f) + (i * 1.4f)));
            Vector3 rest = BodyToRail(HeadRests[i] + sway);
            Vector3 offset;
            float stretch = 0f;
            Vector3 look = toPlayer - _headOffsets[i];
            int frame = 0;
            bool attacking = i == _attackHead || i == _secondHead;

            if (State == HydraState.Lunging && i == _attackHead)
            {
                float t = _phaseSeconds > 0f ? Math.Clamp(_stateTime / _phaseSeconds, 0f, 1f) : 1f;
                switch (_step)
                {
                    case 0:
                        offset = Vector3.Lerp(_headOffsets[i], BodyToRail(HeadRests[i] + RearBack), 1f - MathF.Exp(-8f * deltaSeconds));
                        frame = ((int)(_stateTime * 10f) & 1) == 0 ? 1 : 0; // eyes flashing
                        break;

                    case 1:
                        offset = Vector3.Lerp(_lungeFrom, _lungeTarget, t * t);
                        stretch = t;
                        look = _lungeTarget - _lungeFrom;
                        frame = 2;
                        break;

                    case 2:
                        offset = _lungeTarget + new Vector3(0f, 0.3f * MathF.Sin(_stateTime * 40f), 0f);
                        stretch = 1f;
                        look = _lungeTarget - _lungeFrom;
                        frame = _stateTime < HoldSeconds * 0.4f ? 2 : 1;
                        break;

                    default:
                    {
                        float ease = 1f - ((1f - t) * (1f - t));
                        offset = Vector3.Lerp(_lungeFrom, rest, ease);
                        stretch = 1f - ease;
                        frame = 0;
                        break;
                    }
                }
            }
            else if (State == HydraState.SpittingLava && attacking)
            {
                bool streaming = _step == 1;
                Vector3 pose = streaming ? new Vector3(0f, -1f, -2f) : new Vector3(0f, 2.5f, 2f);
                offset = Vector3.Lerp(_headOffsets[i], BodyToRail(HeadRests[i] + pose), 1f - MathF.Exp(-7f * deltaSeconds));
                frame = streaming || ((int)(_stateTime * 12f) & 1) == 0 ? 2 : 1;
            }
            else
            {
                offset = Vector3.Lerp(_headOffsets[i], rest, 1f - MathF.Exp(-6f * deltaSeconds));
                if (State == HydraState.Exposed && _step == 1 && !(ThirdsTaken >= 2 && _backSpitTimer > BackSpitInterval - 0.5f))
                {
                    look = facing + new Vector3(0f, 0.1f, 0f); // looking where it's running
                }
            }

            // Knocked back a little by hits.
            offset += new Vector3(0f, 1.2f, 2.5f) * head.Flinch;
            _headOffsets[i] = offset;

            (float yaw, float pitch) = AnglesFor(look);
            if (stretch <= 0f)
            {
                pitch = Math.Clamp(pitch, -0.6f, 0.6f);
            }

            head.Pose(offset, yaw, pitch, frame);
            _neckStretch[i] = stretch;
            PoseNeck(i);
        }

        _weakPoint?.Pose(BodyToRail(WeakPointMount), Yaw + MathF.PI);

        if (_tail is not null)
        {
            Vector3 root = BodyToRail(TailRoot);
            float extended = Math.Clamp((_tailLength - TailRestLength) / (TailLength - TailRestLength), 0f, 1f);
            float pitch = TailRestPitch + (0.15f * MathF.Sin(Age * 1.9f));
            if (extended > 0f)
            {
                // Tilt so the tail crosses the player's depth at the sweep height.
                Vector3 rootRail = Position + root;
                float across = MathF.Max(10f, rootRail.Z - context.PlayerPosition.Z);
                float level = MathF.Atan2(TailHeight - rootRail.Y, across);
                pitch = float.Lerp(pitch, level, extended);
            }

            float wag = extended > 0f ? 0f : 0.35f * MathF.Sin(Age * 2.4f);
            _tail.Pose(root, Yaw + MathF.PI + wag, pitch, _tailLength, blade: extended > 0.5f);
        }
    }

    /// <summary>Lays a neck's segments along a curve from the shoulder up and over to the head (straight when lunging).</summary>
    private void PoseNeck(int head)
    {
        Vector3 start = BodyToRail(NeckBases[head]);
        Vector3 end = _headOffsets[head];
        Vector3 curved = start with { Y = end.Y + 1.5f };
        Vector3 control = Vector3.Lerp(curved, (start + end) * 0.5f, _neckStretch[head]);

        Vector3 Curve(float t) => ((1f - t) * (1f - t) * start) + (2f * (1f - t) * t * control) + (t * t * end);

        for (int s = 0; s < NeckSegments; s++)
        {
            Vector3 a = Curve(s / (float)NeckSegments);
            Vector3 b = Curve((s + 1) / (float)NeckSegments);
            Vector3 along = b - a;
            float length = along.Length();
            (float yaw, float pitch) = AnglesFor(along);
            float girth = float.Lerp(1.15f, 0.8f, s / (float)(NeckSegments - 1));
            float stretch = Math.Clamp(length / HydraNeck.SegmentLength * 1.25f, 0.6f, 12f);
            _necks[head, s].Pose((a + b) * 0.5f, yaw, pitch, new Vector3(girth, girth, stretch));
        }
    }

    // ---- Angles ----

    /// <summary><paramref name="angle"/> plus whichever whole turn brings it nearest the current yaw.</summary>
    private float Nearest(float angle) => angle + (MathF.Round((Yaw - angle) / MathF.Tau) * MathF.Tau);

    private static float WrapAngle(float angle) => angle - (MathF.Round(angle / MathF.Tau) * MathF.Tau);
}

/// <summary>
/// One of the Hydra's heads, on the end of a long neck. Steel, with glowing eyes and a molten throat. The Hydra poses
/// it each step; it can always be shot (it flinches), and enough hits while it rears or lunges stagger it.
/// It never goes down: the real damage is the weak point on the Hydra's back.
/// </summary>
public sealed class HydraHead : Enemy
{
    /// <summary>The head's frames: 0 jaws shut, 1 eyes flashing, 2 jaws open and throat glowing; 3 is a neck segment.</summary>
    public const int NeckFrame = 3;

    private int _lastHealth;

    /// <summary>Creates head <paramref name="index"/> (attach it to the Hydra).</summary>
    public HydraHead(int index)
        : base(EnemyKind.HydraHead, Vector3.Zero, health: 99999, radius: 2.8f)
    {
        Index = index;
        _lastHealth = Health;
    }

    /// <summary>Which of the three heads it is.</summary>
    public int Index { get; }

    /// <summary>True while it's flying at the player in a lunge.</summary>
    public bool IsStriking { get; internal set; }

    /// <summary>True while it's about to attack (eyes and throat blazing).</summary>
    public bool IsGlaring { get; internal set; }

    /// <summary>1 when hit, fading: how far it's knocked back.</summary>
    public float Flinch { get; private set; }

    /// <summary>Damage points taken since the Hydra last reset the count (for staggers).</summary>
    public int HitsTaken { get; private set; }

    /// <inheritdoc />
    public override float ContactDamage => IsStriking ? 20f : 12f;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float ExplosionSize => 3f;

    /// <summary>Its eyes (and throat, when it's about to attack).</summary>
    public override Vector4? Light => IsGlaring || IsStriking ? new Vector4(1f, 0.55f, 0.15f, 12f) : new Vector4(1f, 0.25f, 0.1f, 6f);

    /// <summary>Starts a fresh count of hits.</summary>
    public void ResetHits() => HitsTaken = 0;

    /// <summary>Reels back from a stagger.</summary>
    public void Stagger()
    {
        Flinch = 2f;
        HitsTaken = 0;
    }

    /// <summary>Puts it where the Hydra wants it this step.</summary>
    internal void Pose(Vector3 mount, float yaw, float pitch, int frame)
    {
        Mount = mount;
        Yaw = yaw;
        Pitch = pitch;
        Frame = frame;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        int lost = _lastHealth - Health;
        if (lost > 0)
        {
            HitsTaken += lost;
            Flinch = MathF.Max(Flinch, 1f);
        }

        _lastHealth = Health;
        Flinch = MathF.Max(0f, Flinch - (deltaSeconds * 3f));
    }
}

/// <summary>A segment of a Hydra's neck: scenery that's stretched and turned to join the shoulders to the head.</summary>
public sealed class HydraNeck : Enemy
{
    /// <summary>The segment mesh's length before stretching.</summary>
    public const float SegmentLength = 2.4f;

    /// <summary>Creates a segment (attach it to the Hydra, then disable it).</summary>
    public HydraNeck()
        : base(EnemyKind.HydraHead, Vector3.Zero, health: 99, radius: 0f)
    {
        Frame = HydraHead.NeckFrame;
    }

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <summary>Puts it where the Hydra wants it this step.</summary>
    internal void Pose(Vector3 mount, float yaw, float pitch, Vector3 scale)
    {
        Mount = mount;
        Yaw = yaw;
        Pitch = pitch;
        VisualScale = scale;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
    }
}

/// <summary>
/// The Hydra's tail: a spiked steel bar from its rump. At rest it's short and wags; for a sweep it stretches out to
/// <see cref="Hydra.TailLength"/> with a glowing blade edge and swings across the player's depth at their height.
/// Shots pass it by; it hurts to touch anywhere along its length.
/// </summary>
public sealed class HydraTail : Enemy
{
    /// <summary>Half the tail's thickness, for touching the player.</summary>
    public const float HalfThickness = 0.9f;

    /// <summary>Creates the tail (attach it to the Hydra's rump).</summary>
    public HydraTail()
        : base(EnemyKind.HydraTail, Vector3.Zero, health: 999, radius: 1f)
    {
        Length = Hydra.TailRestLength;
        Direction = Vector3.UnitZ;
    }

    /// <summary>How long it is now.</summary>
    public float Length { get; private set; }

    /// <summary>The rail-space direction from root to tip.</summary>
    public Vector3 Direction { get; private set; }

    /// <summary>The rail-space tip.</summary>
    public Vector3 Tip => Position + (Direction * Length);

    /// <summary>True while it's stretched out for a sweep.</summary>
    public bool IsSweeping { get; internal set; }

    /// <inheritdoc />
    public override bool StopsShots => false;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float ContactDamage => IsSweeping ? 22f : 12f;

    /// <summary>The glowing blade edge while it sweeps.</summary>
    public override Vector4? Light => IsSweeping ? new Vector4(1f, 0.45f, 0.1f, 14f) : null;

    /// <inheritdoc />
    public override Vector3 LightOffset => Direction * (Length * 0.6f);

    /// <summary>Touching anywhere along the bar from root to tip.</summary>
    public override bool TouchesPlayer(Vector3 player, float radius)
    {
        Vector3 offset = player - Position;
        float along = Math.Clamp(Vector3.Dot(offset, Direction), 0f, Length);
        return Vector3.Distance(offset, Direction * along) <= HalfThickness + radius;
    }

    /// <summary>Puts it where the Hydra wants it this step.</summary>
    internal void Pose(Vector3 mount, float yaw, float pitch, float length, bool blade)
    {
        Mount = mount;
        Yaw = yaw;
        Pitch = pitch;
        Length = length;
        Direction = Hydra.PointingAlong(yaw, pitch);
        VisualScale = new Vector3(1f, 1f, length);
        Frame = blade ? 1 : 0;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
    }
}

/// <summary>
/// The weak point on the Hydra's back: an armoured hatch over a molten core. Open (glowing, and hurt by shots) only
/// while the Hydra runs from the player with its back turned.
/// </summary>
public sealed class HydraWeakPoint : VulnerablePart
{
    /// <summary>Creates the weak point (attach it to the Hydra's back).</summary>
    public HydraWeakPoint()
        : base(EnemyKind.HydraPart, Hydra.WeakPointHealth, radius: 3.2f)
    {
    }

    /// <inheritdoc />
    public override float ExplosionSize => 4f;

    /// <summary>A hot glow while open, a faint one through the seams while shut.</summary>
    public override Vector4? Light => IsOpen ? new Vector4(1f, 0.75f, 0.25f, 16f) : new Vector4(0.9f, 0.3f, 0.05f, 4f);

    /// <summary>Puts it where the Hydra wants it this step.</summary>
    internal void Pose(Vector3 mount, float yaw)
    {
        Mount = mount;
        Yaw = yaw;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        UpdateOpen(deltaSeconds);
        Frame = IsOpen ? 1 + ((int)(Age * 6f) & 1) : 0;
    }
}
