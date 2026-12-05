using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>What a missile tank is doing.</summary>
public enum TankState
{
    /// <summary>Rolling along in formation, launching missiles.</summary>
    Patrol,

    /// <summary>Swinging round to show its back.</summary>
    Turning,

    /// <summary>Back turned and hatch up: the weak point is open.</summary>
    Revealed,

    /// <summary>Swinging back to face the player.</summary>
    TurningBack,
}

/// <summary>
/// Missile tank: an armoured ground tank that keeps pace ahead in its formation slot (the members of one wave move as
/// a block) and launches homing missiles. Its hull shrugs off shots. After a couple of launches it swings round and
/// raises its rear hatch, showing a glowing weak point for a few seconds; destroy that and the tank goes with it.
/// It never shows the weak point before its first launches, and rolls off ahead after about 25 seconds.
/// </summary>
public sealed class MissileTank : Enemy
{
    /// <summary>Height of the tank's centre above the ground.</summary>
    public const float CentreHeight = 1.3f;

    /// <summary>How far ahead the front of the formation holds.</summary>
    public const float StationDistance = 60f;

    /// <summary>Launches before it first shows its weak point (and between later showings).</summary>
    public const int LaunchesPerReveal = 2;

    /// <summary>Seconds the weak point stays open.</summary>
    public const float RevealSeconds = 2.5f;

    /// <summary>Seconds between launches.</summary>
    public const float LaunchInterval = 3.4f;

    /// <summary>Offset of the weak point from the tank's centre (on top, where the raised hatch opens).</summary>
    public static readonly Vector3 WeakPointMount = new(0f, 2.8f, 0f);

    private const float TurnSeconds = 0.5f;
    private const float StayTime = 25f;
    private const float RangeMin = 25f;
    private const float RangeMax = 140f;

    private readonly float _slotX;
    private readonly float _station;
    private float _cooldown;
    private float _stateTime;
    private int _launchesSinceReveal;
    private TankWeakPoint? _weakPoint;

    /// <summary>Creates a tank; <paramref name="position"/> is its centre.</summary>
    /// <param name="position">Rail-space centre (on the ground).</param>
    /// <param name="slotX">Its sideways place in the formation.</param>
    /// <param name="stationDistance">How far ahead of the player it holds.</param>
    /// <param name="firstLaunchDelay">Seconds before its first launch.</param>
    public MissileTank(Vector3 position, float slotX = 0f, float stationDistance = StationDistance, float firstLaunchDelay = 1.5f)
        : base(EnemyKind.MissileTank, position, health: 1, radius: 2f)
    {
        _slotX = slotX;
        _station = stationDistance;
        _cooldown = firstLaunchDelay;
    }

    /// <summary>What it's doing now.</summary>
    public TankState State { get; private set; } = TankState.Patrol;

    /// <summary>Its weak point, once built (on its first step).</summary>
    public TankWeakPoint? WeakPoint => _weakPoint;

    /// <summary>Missiles launched so far.</summary>
    public int Launches { get; private set; }

    /// <summary>True while the weak point is showing.</summary>
    public bool IsRevealed => _weakPoint is { IsOpen: true };

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool IsTough => true;

    /// <inheritdoc />
    public override float ExplosionSize => 3f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.35f);

    /// <inheritdoc />
    public override Vector4? Light => new Vector4(1f, 0.85f, 0.6f, 5f);

    /// <inheritdoc />
    public override Vector3 LightOffset => new(0f, 0.3f, -2.2f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (_weakPoint is null)
        {
            _weakPoint = new TankWeakPoint();
            _weakPoint.AttachTo(this, WeakPointMount);
            context.Spawn(_weakPoint);
        }

        if (_weakPoint.IsDestroyed)
        {
            Destroy(_weakPoint.LastHitByPlayer);
            return;
        }

        _stateTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);
        float groundY = context.GroundY(Position.Z) + CentreHeight;
        float vy = Math.Clamp((groundY - Position.Y) * 8f, -20f, 20f);

        if (Age > StayTime && State == TankState.Patrol)
        {
            Velocity = new Vector3(0f, vy, context.PlayerSpeed + 35f);
            Yaw = Approach(Yaw, 0f, 4f, deltaSeconds);
            if (ahead > 220f)
            {
                Leave();
            }

            return;
        }

        // The whole formation sways together (a shared clock), each tank holding its own slot.
        float targetX = _slotX + (context.PlayerPosition.X * 0.3f) + (3f * MathF.Sin(context.Time * 0.35f));
        float closing = Math.Clamp((ahead - _station) * 1.2f, -20f, 40f);
        Velocity = new Vector3(Math.Clamp((targetX - Position.X) * 1.5f, -8f, 8f), vy, context.PlayerSpeed - closing);

        switch (State)
        {
            case TankState.Patrol:
                Yaw = Approach(Yaw, 0f, 6f, deltaSeconds);
                UpdateLaunches(deltaSeconds, context, ahead);
                if (_launchesSinceReveal >= LaunchesPerReveal && _cooldown > 1f)
                {
                    Enter(TankState.Turning);
                    context.Play(Sfx.HatchOpen, 0.8f, 0.8f);
                }

                break;

            case TankState.Turning:
                Yaw = MathF.PI * Math.Clamp(_stateTime / TurnSeconds, 0f, 1f);
                if (_stateTime >= TurnSeconds)
                {
                    _launchesSinceReveal = 0;
                    _weakPoint.Open(RevealSeconds);
                    Enter(TankState.Revealed);
                }

                break;

            case TankState.Revealed:
                Yaw = MathF.PI;
                if (!_weakPoint.IsOpen)
                {
                    Enter(TankState.TurningBack);
                }

                break;

            case TankState.TurningBack:
                Yaw = MathF.PI * (1f - Math.Clamp(_stateTime / TurnSeconds, 0f, 1f));
                if (_stateTime >= TurnSeconds)
                {
                    _cooldown = MathF.Max(_cooldown, 1f);
                    Enter(TankState.Patrol);
                }

                break;
        }

        // 0 = rolling, 1 = launch tube raised, 2 = rear hatch up.
        Frame = State is TankState.Turning or TankState.Revealed ? 2 : State == TankState.Patrol && _cooldown < 0.5f ? 1 : 0;
    }

    private void UpdateLaunches(float deltaSeconds, EnemyContext context, float ahead)
    {
        _cooldown -= deltaSeconds;
        if (_cooldown > 0f || ahead is < RangeMin or > RangeMax)
        {
            return;
        }

        _cooldown = LaunchInterval;
        Launches++;
        _launchesSinceReveal++;
        Vector3 toPlayer = context.PlayerPosition - Position;
        Vector3 muzzle = Position + new Vector3(0f, 1.8f, -0.6f);
        Vector3 initial = Vector3.Normalize(new Vector3(toPlayer.X * 0.2f, 6f, toPlayer.Z * 0.3f)) * context.Tuning.MissileSpeed;
        context.Spawn(new Missile(muzzle, initial, context.Tuning));
        context.Play(Sfx.MissileLaunch);
    }

    private void Enter(TankState state)
    {
        State = state;
        _stateTime = 0f;
    }
}

/// <summary>
/// The missile tank's weak point: a glowing core under its rear hatch. Hidden (and out of the way of shots) until the
/// tank opens up; destroying it destroys the tank, which takes the kill.
/// </summary>
public sealed class TankWeakPoint : VulnerablePart
{
    /// <summary>Hits to destroy it.</summary>
    public const int WeakPointHealth = 4;

    /// <summary>Creates the weak point (the tank attaches it).</summary>
    public TankWeakPoint()
        : base(EnemyKind.TankWeakPoint, WeakPointHealth, radius: 1.1f)
    {
    }

    /// <inheritdoc />
    public override bool IsVisible => IsOpen;

    /// <inheritdoc />
    public override bool StopsShots => IsOpen;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override bool TouchesPlayer(Vector3 player, float radius) => IsOpen && base.TouchesPlayer(player, radius);

    /// <inheritdoc />
    public override Vector4? Light => IsOpen ? new Vector4(1f, 0.35f, 0.1f, 7f) : null;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        UpdateOpen(deltaSeconds);
        Roll = Age * 3f;
        Frame = (int)(Age * 8f) & 1;
    }
}

/// <summary>What a dinosaur is doing.</summary>
public enum DinoState
{
    /// <summary>Standing between hops.</summary>
    Standing,

    /// <summary>In the air on a hop.</summary>
    Jumping,

    /// <summary>Jaw open, roaring: the stream is coming.</summary>
    Roaring,

    /// <summary>Spitting a lava stream, sweeping across.</summary>
    Spitting,
}

/// <summary>
/// Dino: a mechanical tyrannosaur on the ground. It hops about ahead (landing with a stomp), keeping pace, and every
/// few seconds roars with its jaw open and spits a sweeping stream of lava blobs. Its armoured body shrugs off shots;
/// its mouth is the weak point, and can only be hurt while the jaw is open.
/// </summary>
public sealed class Dino : Enemy
{
    /// <summary>Height of the body's centre above the ground.</summary>
    public const float CentreHeight = 3f;

    /// <summary>Blobs in each lava stream.</summary>
    public const int BlobsPerStream = 6;

    /// <summary>Offset of the mouth from the body's centre (the head leans toward the player).</summary>
    public static readonly Vector3 MouthMount = new(0f, 2.6f, -2.4f);

    private const float StationDistance = 65f;
    private const float StayTime = 28f;
    private const float StandSeconds = 0.6f;
    private const float JumpSpeed = 11f;
    private const float Gravity = 24f;
    private const float RoarSeconds = 1.0f;
    private const float PantSeconds = 1.5f;
    private const float BlobInterval = 0.16f;
    private const float AttackInterval = 3.5f;
    private const float SweepHalfWidth = 4f;

    private readonly Random _random;
    private float _stateTime;
    private float _vy;
    private float _hopX;
    private float _attackCooldown = 2.5f;
    private int _blobsFired;
    private DinoMouth? _mouth;

    /// <summary>Creates a dinosaur standing at <paramref name="position"/> (its body's centre).</summary>
    public Dino(Vector3 position, int seed = 1)
        : base(EnemyKind.Dino, position, health: 1, radius: 2.6f)
    {
        _random = new Random(seed);
        _hopX = position.X;
    }

    /// <summary>What it's doing now.</summary>
    public DinoState State { get; private set; } = DinoState.Standing;

    /// <summary>Its mouth (the weak point), once built (on its first step).</summary>
    public DinoMouth? Mouth => _mouth;

    /// <summary>True while its jaw is open.</summary>
    public bool IsJawOpen => State is DinoState.Roaring or DinoState.Spitting;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool IsTough => true;

    /// <inheritdoc />
    public override float ContactDamage => 20f;

    /// <inheritdoc />
    public override float ExplosionSize => 4f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.LargeShield, 0.5f);

    /// <inheritdoc />
    public override Vector4? Light => IsJawOpen ? new Vector4(1f, 0.5f, 0.1f, 9f) : new Vector4(1f, 0.2f, 0.1f, 5f);

    /// <inheritdoc />
    public override Vector3 LightOffset => MouthMount;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (_mouth is null)
        {
            _mouth = new DinoMouth();
            _mouth.AttachTo(this, MouthMount);
            context.Spawn(_mouth);
        }

        if (_mouth.IsDestroyed)
        {
            Destroy(_mouth.LastHitByPlayer);
            return;
        }

        _stateTime += deltaSeconds;
        _attackCooldown -= deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);
        float standY = context.GroundY(Position.Z) + CentreHeight;
        bool leaving = Age > StayTime;
        float closing = leaving ? -45f : Math.Clamp((ahead - StationDistance) * 1.2f, -20f, 40f);
        float vz = context.PlayerSpeed - closing;

        if (leaving && ahead > 220f)
        {
            Leave();
            return;
        }

        switch (State)
        {
            case DinoState.Standing:
                Velocity = new Vector3(0f, Math.Clamp((standY - Position.Y) * 10f, -20f, 20f), vz);
                if (_stateTime < StandSeconds)
                {
                    break;
                }

                if (!leaving && _attackCooldown <= 0f && ahead > 25f)
                {
                    Enter(DinoState.Roaring);
                    _mouth.Open(RoarSeconds + (BlobsPerStream * BlobInterval) + PantSeconds + 0.1f);
                    context.Play(Sfx.Roar);
                }
                else
                {
                    Enter(DinoState.Jumping);
                    _vy = JumpSpeed;
                    _hopX = (context.PlayerPosition.X * 0.5f) + ((_random.NextSingle() * 16f) - 8f);
                }

                break;

            case DinoState.Jumping:
                _vy -= Gravity * deltaSeconds;
                Velocity = new Vector3(Math.Clamp((_hopX - Position.X) * 1.6f, -12f, 12f), _vy, vz);
                if (_vy < 0f && Position.Y + (_vy * deltaSeconds) <= standY)
                {
                    Position = Position with { Y = standY };
                    Velocity = Velocity with { Y = 0f };
                    Enter(DinoState.Standing);
                    context.Play(Sfx.Stomp, 0.8f, 1.1f);
                    context.Effects.Smoke(Position - new Vector3(0f, CentreHeight, 0f), new Vector3(0f, 1f, context.PlayerSpeed), 1.2f);
                }

                break;

            case DinoState.Roaring:
                Velocity = new Vector3(0f, Math.Clamp((standY - Position.Y) * 10f, -20f, 20f), vz);
                if (_stateTime >= RoarSeconds)
                {
                    Enter(DinoState.Spitting);
                    _blobsFired = 0;
                }

                break;

            case DinoState.Spitting:
                Velocity = new Vector3(0f, Math.Clamp((standY - Position.Y) * 10f, -20f, 20f), vz);
                while (_blobsFired < BlobsPerStream && _stateTime >= _blobsFired * BlobInterval)
                {
                    // Sweeps across the player from one side to the other.
                    float sweep = -SweepHalfWidth + (2f * SweepHalfWidth * _blobsFired / (BlobsPerStream - 1));
                    context.FireLavaAtPlayer(Position + MouthMount + new Vector3(0f, 0f, -0.8f), 1f, new Vector2(sweep, 0f), playSound: _blobsFired == 0);
                    _blobsFired++;
                }

                // The jaw hangs open, panting, for a while after the stream: the time to hit the mouth.
                if (_stateTime >= (BlobsPerStream * BlobInterval) + PantSeconds)
                {
                    _attackCooldown = AttackInterval;
                    Enter(DinoState.Standing);
                }

                break;
        }

        // 0 = standing, jaw shut; 1 = jaw open; 2 = mid-hop, legs tucked.
        Frame = IsJawOpen ? 1 : State == DinoState.Jumping ? 2 : 0;
        Pitch = State == DinoState.Jumping ? Math.Clamp(-_vy * 0.02f, -0.2f, 0.2f) : 0f;
    }

    private void Enter(DinoState state)
    {
        State = state;
        _stateTime = 0f;
    }
}

/// <summary>
/// The dinosaur's mouth: its weak point. Armoured shut (shots spark off it) except while the jaw is open; destroying it
/// destroys the dinosaur, which takes the kill.
/// </summary>
public sealed class DinoMouth : VulnerablePart
{
    /// <summary>Hits to destroy it.</summary>
    public const int MouthHealth = 5;

    /// <summary>Creates the mouth (the dinosaur attaches it).</summary>
    public DinoMouth()
        : base(EnemyKind.DinoMouth, MouthHealth, radius: 1.6f)
    {
    }

    /// <inheritdoc />
    public override bool IsVisible => IsOpen;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        UpdateOpen(deltaSeconds);
        Pitch = Parent?.Pitch ?? 0f;
        Frame = (int)(Age * 10f) & 1;
    }
}

/// <summary>
/// Bomb tank: a small armoured ground tank flashing red and white, crawling slowly along. It doesn't shoot, takes a
/// few hits, and always drops a smart bomb.
/// </summary>
public sealed class BombTank : Enemy
{
    /// <summary>Height of the tank's centre above the ground.</summary>
    public const float CentreHeight = 0.9f;

    private const float CrawlSpeed = 1.5f;

    private readonly float _phase;

    /// <summary>Creates a bomb tank; <paramref name="position"/> is its centre.</summary>
    public BombTank(Vector3 position, float phase = 0f)
        : base(EnemyKind.BombTank, position, health: 5, radius: 1.6f)
    {
        _phase = phase;
    }

    /// <summary>True on the red half of its flash.</summary>
    public bool IsRed => Frame == 0;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.Bomb, 1f);

    /// <inheritdoc />
    public override float ContactDamage => 5f;

    /// <inheritdoc />
    public override Vector4? Light => IsRed ? new Vector4(1f, 0.15f, 0.1f, 7f) : new Vector4(1f, 1f, 1f, 7f);

    /// <inheritdoc />
    public override Vector3 LightOffset => new(0f, 1f, 0f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        // Crawls a slow zigzag along the ground, its beacon flashing.
        float groundY = context.GroundY(Position.Z) + CentreHeight;
        float sideways = MathF.Sin((Age * 0.5f) + _phase) * CrawlSpeed;
        Velocity = new Vector3(sideways, Math.Clamp((groundY - Position.Y) * 8f, -20f, 20f), CrawlSpeed);
        Yaw = Math.Clamp(sideways / CrawlSpeed, -1f, 1f) * 0.6f;
        Frame = (int)((Age + _phase) * 5f) & 1;
    }
}
