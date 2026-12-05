using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Enemies;

/// <summary>What the Training Bot is up to.</summary>
public enum TrainingBotState
{
    /// <summary>Coming in from ahead.</summary>
    Arriving,

    /// <summary>Running away ahead of the player (its back to them), dropping obstacles and throwing plasma rings.</summary>
    Running,

    /// <summary>Turned round to face the player: its chest core is open and can be hurt.</summary>
    Exposed,

    /// <summary>Lunging back at the player in a straight line: dodge it.</summary>
    Charging,

    /// <summary>Behind the player, matching their cruise speed and shooting: brake to let it pass.</summary>
    Behind,

    /// <summary>Passed the player again and pulling back ahead to its running spot.</summary>
    Returning,
}

/// <summary>
/// The Training Bot, the Test Range's boss: a jet-legged target robot that runs on ahead of the player, its back to
/// them, dropping crates, hurdles and mines into the path and now and then throwing out a ring of plasma. Every so
/// often it turns round and opens its chest core (the only place it can be hurt), then lunges straight back at the
/// player: dodge it and it's behind you, keeping pace and shooting. Brake to let it overtake and it pulls back ahead
/// to start again. Repeats until the core is destroyed.
/// </summary>
public sealed class TrainingBot : BossEnemy
{
    /// <summary>The id levels use to ask for this boss.</summary>
    public const string Id = "training-bot";

    /// <summary>Hits on the open core to finish it.</summary>
    public const int CoreHealth = 54;

    /// <summary>How far ahead it runs.</summary>
    public const float RunDistance = 70f;

    /// <summary>How far behind the player it sits after a lunge.</summary>
    public const float BehindDistance = 16f;

    /// <summary>Frames in its run cycle; frames 0–3 are dark, 4–7 with the core lit.</summary>
    public const int RunFrames = 4;

    private const float ArrivalDistance = 200f;
    private const float RunSeconds = 9f;
    private const float ExposedSeconds = 4.5f;
    private const float TurnSeconds = 0.5f;
    private const float ChargeSpeed = 55f;
    private const float DropInterval = 1.3f;
    private const float RingInterval = 3f;
    private const float ThrowInterval = 3.8f;
    private const float BehindFireInterval = 2.2f;
    private const float BehindGiveUpSeconds = 14f;
    private const float RunHeight = 4f;

    private float _stateTime;
    private float _dropTimer = 1f;
    private float _ringTimer = 2.5f;
    private float _throwTimer = 3f;
    private int _throwCount;
    private float _fireTimer = 1.5f;
    private int _dropCount;
    private Vector2 _chargeLane;
    private float _yawTarget = MathF.PI;

    /// <summary>Creates the bot well ahead of <paramref name="playerPosition"/>.</summary>
    public TrainingBot(Vector3 playerPosition)
        : base(EnemyKind.TrainingBot, playerPosition + new Vector3(0f, RunHeight, ArrivalDistance), CoreHealth, radius: 4.8f)
    {
        Yaw = MathF.PI;
        VisualScale = new Vector3(1.5f);
    }

    /// <summary>What it's doing now.</summary>
    public TrainingBotState State { get; private set; } = TrainingBotState.Arriving;

    /// <inheritdoc />
    public override string DisplayName => "TRAINING BOT";

    /// <inheritdoc />
    public override float HealthFraction => Health / (float)MaxHealth;

    /// <inheritdoc />
    public override bool IsVulnerableNow => State == TrainingBotState.Exposed;

    /// <inheritdoc />
    public override bool IsShielded => State != TrainingBotState.Exposed;

    /// <inheritdoc />
    public override float ContactDamage => 22f;

    /// <inheritdoc />
    public override float ExplosionSize => 6f;

    /// <inheritdoc />
    public override string? Objective => State == TrainingBotState.Behind ? "BRAKE TO LET IT PASS" : null;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        _stateTime += deltaSeconds;
        float ahead = context.AheadOfPlayer(Position);
        float ground = context.GroundY(Position.Z, spaceFloor: -8f);
        float floorY = ground + 3.5f;

        switch (State)
        {
            case TrainingBotState.Arriving:
                Station(context, RunDistance, maxClosing: 70f);
                _yawTarget = MathF.PI;
                if (ahead < RunDistance + 15f)
                {
                    Enter(TrainingBotState.Running);
                }

                break;

            case TrainingBotState.Running:
                Station(context, RunDistance, maxClosing: 40f);
                _yawTarget = MathF.PI;
                UpdateDrops(deltaSeconds, context);
                UpdateRings(deltaSeconds, context);
                UpdateThrows(deltaSeconds, context);
                if (_stateTime >= RunSeconds)
                {
                    Enter(TrainingBotState.Exposed);
                    context.Play(Sfx.HatchOpen, 1f, 1.2f);
                    Callout("CORE OPEN - FIRE!");
                }

                break;

            case TrainingBotState.Exposed:
                Station(context, RunDistance - 10f, maxClosing: 30f);
                _yawTarget = 0f; // turned round: the core faces the player
                if (_stateTime >= ExposedSeconds)
                {
                    // Lunge along a fixed line at where the player is now; they have to move out of it.
                    Enter(TrainingBotState.Charging);
                    _chargeLane = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y);
                    context.Play(Sfx.Boost, 1f, 0.7f);
                    Callout("WARNING  INCOMING - DODGE!", 1);
                }

                break;

            case TrainingBotState.Charging:
            {
                _yawTarget = 0f;
                var toLane = new Vector2(_chargeLane.X - Position.X, _chargeLane.Y - Position.Y);
                Velocity = new Vector3(toLane.X * 2.5f, toLane.Y * 2.5f, context.PlayerSpeed - ChargeSpeed);
                if (ahead < -BehindDistance)
                {
                    Enter(TrainingBotState.Behind);
                    Callout("BRAKE! LET IT PASS");
                    context.Play(Sfx.TailAlert);
                }

                Animate(deltaSeconds);
                return;
            }

            case TrainingBotState.Behind:
            {
                // It holds a cruise speed of its own: braking lets it run past.
                _yawTarget = MathF.PI;
                float cruise = context.PlayerBoost == BoostMode.Brake ? 42f : context.PlayerSpeed + ((-BehindDistance - ahead) * 0.8f);
                if (_stateTime > BehindGiveUpSeconds)
                {
                    cruise = context.PlayerSpeed + 25f; // it won't sit there forever
                }

                float targetX = context.PlayerPosition.X * 0.6f;
                Velocity = new Vector3((targetX - Position.X) * 1.5f, (floorY + RunHeight - Position.Y) * 2f, cruise);
                _fireTimer -= deltaSeconds;
                if (_fireTimer <= 0f && ahead < -6f)
                {
                    _fireTimer = BehindFireInterval;
                    context.Play(Sfx.TailLock);
                    context.FireAtPlayer(Position + new Vector3(0f, 1.5f, 2f), speedScale: 0.7f, lead: 0.3f);
                }

                if (ahead > 12f)
                {
                    Enter(TrainingBotState.Returning);
                    context.Play(Sfx.Boost, 0.8f, 1.1f);
                }

                break;
            }

            case TrainingBotState.Returning:
                _yawTarget = MathF.PI;
                Station(context, RunDistance, maxClosing: 60f);
                if (ahead > RunDistance - 12f)
                {
                    Enter(TrainingBotState.Running);
                    _ringTimer = 2f;
                }

                break;
        }

        // Keep its feet above the ground.
        if (Position.Y < floorY && Velocity.Y < 0f)
        {
            Velocity = Velocity with { Y = 0f };
        }

        Animate(deltaSeconds);
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        context.Play(Sfx.BossExplosion);
        for (int i = 0; i < 3; i++)
        {
            var drift = new Vector3((i - 1) * 6f, 5f, context.PlayerSpeed * 0.8f);
            context.Spawn(new Wreckage(EnemyKind.TrainingBot, Position, drift, 0, new Vector3(0.45f), sinkRate: 14f,
                lifetime: 1.8f + (i * 0.4f), spin: new Vector3(2f, 1.5f, 2.5f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    private void Enter(TrainingBotState state)
    {
        State = state;
        _stateTime = 0f;
    }

    /// <summary>Holds a spot <paramref name="distance"/> ahead, weaving a little across the player's lane.</summary>
    private void Station(EnemyContext context, float distance, float maxClosing)
    {
        float ahead = context.AheadOfPlayer(Position);
        float ground = context.GroundY(Position.Z, spaceFloor: -8f);
        float targetX = (context.PlayerPosition.X * 0.4f) + (6f * MathF.Sin(Age * 0.7f));
        float targetY = MathF.Max(ground + 3.5f + RunHeight, 2f + (MathF.Sin(Age * 1.3f) * 1.5f));
        float closing = Math.Clamp((ahead - distance) * 1.2f, -maxClosing, maxClosing);
        Velocity = new Vector3(
            Math.Clamp((targetX - Position.X) * 1.2f, -12f, 12f),
            Math.Clamp((targetY - Position.Y) * 1.5f, -8f, 8f),
            context.PlayerSpeed - closing);
    }

    /// <summary>Turns toward the yaw it wants, leans into its motion, and picks a run frame (lit while exposed).</summary>
    private void Animate(float deltaSeconds)
    {
        Yaw = Approach(Yaw, _yawTarget, 1f / TurnSeconds * 4f, deltaSeconds);
        Roll = -Velocity.X * 0.02f;
        Pitch = State == TrainingBotState.Charging ? -0.35f : 0.1f * MathF.Sin(Age * 3f);
        int step = (int)(Age * 9f) % RunFrames;
        bool lit = State == TrainingBotState.Exposed ? ((int)(Age * 8f) & 1) == 0 : State == TrainingBotState.Charging;
        Frame = step + (lit ? RunFrames : 0);
    }

    /// <summary>Drops something in the path every so often: a crate, a hurdle or a mine, in turn.</summary>
    private void UpdateDrops(float deltaSeconds, EnemyContext context)
    {
        _dropTimer -= deltaSeconds;
        if (_dropTimer > 0f)
        {
            return;
        }

        _dropTimer = DropInterval;
        Vector3 hands = Position + new Vector3(0f, -1f, -2f);
        switch (_dropCount++ % 3)
        {
            case 0:
                if (context.HasGround)
                {
                    context.Spawn(new Crate(hands, new Vector3(Velocity.X * 0.3f, 2f, Velocity.Z)));
                }
                else
                {
                    context.Spawn(new PlasmaBomb(hands));
                }

                break;

            case 1:
                float side = ((_dropCount / 3) & 1) == 0 ? -1f : 1f;
                context.Spawn(new BotHurdle(hands with { X = side * 4f }, Velocity.Z, side));
                break;

            default:
                context.Spawn(new PlasmaBomb(hands + new Vector3(0f, 2f, 0f)));
                break;
        }

        context.Play(Sfx.HatchOpen, 0.5f, 1.5f);
    }

    /// <summary>A ring of plasma thrown back at the player every few seconds.</summary>
    private void UpdateRings(float deltaSeconds, EnemyContext context)
    {
        _ringTimer -= deltaSeconds;
        if (_ringTimer > 0f)
        {
            return;
        }

        _ringTimer = RingInterval;
        context.FirePlasmaRing(Position + new Vector3(0f, 0f, -3f), count: 12, spreadSpeed: 6f, closingSpeed: 26f, phase: Age);
    }

    /// <summary>
    /// Now and then it turns its head and hurls a crate back at the player: one at first, two (aimed either side of
    /// them) once it's lost half its health.
    /// </summary>
    private void UpdateThrows(float deltaSeconds, EnemyContext context)
    {
        _throwTimer -= deltaSeconds;
        if (_throwTimer > 0f)
        {
            return;
        }

        _throwTimer = ThrowInterval;
        Vector3 hands = Position + new Vector3(0f, 2f, -2.5f);
        int crates = HealthFraction <= 0.5f ? 2 : 1;
        for (int i = 0; i < crates; i++)
        {
            float miss = crates == 1 ? 0f : (i == 0 ? -3.5f : 3.5f);
            var target = new Vector3(context.PlayerPosition.X + miss, context.PlayerPosition.Y, context.PlayerPosition.Z);
            context.Spawn(ThrownCrate.Toward(hands, target, context.PlayerSpeed, seed: _throwCount++));
        }

        context.Play(Sfx.Boost, 0.6f, 1.6f);
    }
}

/// <summary>
/// A crate hurled back at the player by the Training Bot: it tumbles toward where they were on a shallow arc. Two shots
/// smash it; touching it hurts. Gone once it's behind the player.
/// </summary>
public sealed class ThrownCrate : Enemy
{
    /// <summary>How fast it closes on the player.</summary>
    public const float ClosingSpeed = 42f;

    /// <summary>Hits to smash it.</summary>
    public const int CrateHealth = 2;

    private const float Gravity = 12f;

    private readonly Vector3 _spin;

    private ThrownCrate(Vector3 position, Vector3 velocity, Vector3 spin)
        : base(EnemyKind.Crate, position, CrateHealth, radius: 1.7f)
    {
        Velocity = velocity;
        _spin = spin;
        VisualScale = new Vector3(0.8f);
    }

    /// <summary>A crate thrown from <paramref name="from"/> so it reaches <paramref name="target"/> (where the player is now).</summary>
    public static ThrownCrate Toward(Vector3 from, Vector3 target, float playerSpeed, int seed = 0)
    {
        float time = Math.Clamp((from.Z - target.Z) / ClosingSpeed, 0.6f, 3f);
        var velocity = new Vector3(
            (target.X - from.X) / time,
            ((target.Y - from.Y) / time) + (0.5f * Gravity * time),
            playerSpeed - ClosingSpeed);
        float sign = (seed & 1) == 0 ? 1f : -1f;
        return new ThrownCrate(from, velocity, new Vector3(3.1f, 1.7f * sign, 2.3f));
    }

    /// <inheritdoc />
    public override float ContactDamage => 14f;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Velocity = Velocity with { Y = Velocity.Y - (Gravity * deltaSeconds) };
        Pitch += _spin.X * deltaSeconds;
        Yaw += _spin.Y * deltaSeconds;
        Roll += _spin.Z * deltaSeconds;
        if (context.AheadOfPlayer(Position) < -20f || (context.HasGround && Position.Y < context.GroundY(Position.Z)))
        {
            Leave();
        }
    }
}

/// <summary>
/// A hurdle dropped by the Training Bot: a low barrier across half the path that falls to the ground (or hangs in
/// the air in space) and stays put. Fly over it or round it; shots bounce off.
/// </summary>
public sealed class BotHurdle : Enemy
{
    /// <summary>Half-size of the barrier (width, height, depth).</summary>
    public static readonly Vector3 HalfSize = new(7f, 2.2f, 0.8f);

    private const float Gravity = 30f;

    private readonly Box3[] _solids = new Box3[1];
    private bool _landed;

    /// <summary>Creates a hurdle falling from <paramref name="position"/>, set to one side (<paramref name="side"/> ±1).</summary>
    public BotHurdle(Vector3 position, float speed, float side)
        : base(EnemyKind.BotHurdle, position, health: 99, radius: 2f)
    {
        Velocity = new Vector3(side * 2f, 0f, speed);
    }

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override bool AlignsWithRail => true;

    /// <inheritdoc />
    public override IReadOnlyList<Box3> Solids
    {
        get
        {
            _solids[0] = new Box3(Position - HalfSize, Position + HalfSize);
            return _solids;
        }
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (_landed)
        {
            Velocity = Vector3.Zero;
            return;
        }

        float floor = context.HasGround ? context.GroundY(Position.Z) + HalfSize.Y : -3f;
        Velocity = new Vector3(Velocity.X * 0.96f, Velocity.Y - (Gravity * deltaSeconds), Velocity.Z * MathF.Exp(-2.5f * deltaSeconds));
        if (Position.Y + (Velocity.Y * deltaSeconds) <= floor)
        {
            Position = Position with { Y = floor };
            Velocity = Vector3.Zero;
            _landed = true;
            context.Play(Sfx.Stomp, 0.8f, 1f);
            context.Effects.Spark(Position - new Vector3(0f, HalfSize.Y, 0f), Vector3.Zero, 2f);
        }
    }
}
