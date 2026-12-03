using System.Numerics;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// Dart: fodder that sweeps across the screen in formation while slowly closing. Doesn't shoot.
/// </summary>
public sealed class Dart : Enemy
{
    private const float CrossSpeed = 11f;
    private const float ClosingSpeed = 14f;
    private const float ExitX = 34f;

    private readonly float _direction;

    /// <summary>Creates a Dart.</summary>
    /// <param name="position">Rail-space start.</param>
    /// <param name="direction">+1 flies left-to-right, -1 right-to-left.</param>
    public Dart(Vector3 position, float direction)
        : base(EnemyKind.Dart, position, health: 1, radius: 1.3f)
    {
        _direction = direction >= 0f ? 1f : -1f;
    }

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.1f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float bob = MathF.Cos(Age * 3f) * 1.5f;
        Velocity = new Vector3(_direction * CrossSpeed, bob, context.PlayerSpeed - ClosingSpeed);

        // Bank into the sweep with a little wobble.
        Roll = (_direction * 0.5f) + (MathF.Sin(Age * 3f) * 0.15f);
        Yaw = -_direction * 0.5f;

        // Gone once off the far side; if it gets too close, it pulls up over the player.
        if (Position.X * _direction > ExitX)
        {
            Leave();
        }
        else if (context.AheadOfPlayer(Position) < 8f)
        {
            Velocity = Velocity with { Y = 18f };
        }
    }
}

/// <summary>
/// Weaver: strafes in a sine wave while closing, fires one aimed shot, then peels away upward.
/// </summary>
public sealed class Weaver : Enemy
{
    private const float ClosingSpeed = 14f;
    private const float Amplitude = 7f;
    private const float Frequency = 2.2f;
    private const float FireRange = 70f;
    private const float PeelRange = 18f;

    private readonly float _centreX;
    private readonly float _centreY;
    private readonly float _phase;
    private bool _fired;
    private bool _peeling;

    /// <summary>Creates a Weaver weaving around its start position.</summary>
    public Weaver(Vector3 position, float phase = 0f)
        : base(EnemyKind.Weaver, position, health: 2, radius: 1.5f)
    {
        _centreX = position.X;
        _centreY = position.Y;
        _phase = phase;
    }

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.35f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float ahead = context.AheadOfPlayer(Position);

        if (_peeling)
        {
            Velocity = new Vector3(Velocity.X * 0.98f, 16f, context.PlayerSpeed + 30f);
            Pitch = 0.6f;
            if (ahead > 220f)
            {
                Leave();
            }

            return;
        }

        // Steer toward the sine-wave target so the path stays smooth.
        float t = (Age * Frequency) + _phase;
        float targetX = _centreX + (Amplitude * MathF.Sin(t));
        float targetY = _centreY + (2f * MathF.Sin(t * 0.5f));
        Velocity = new Vector3((targetX - Position.X) * 6f, (targetY - Position.Y) * 6f, context.PlayerSpeed - ClosingSpeed);
        Roll = -Math.Clamp(Velocity.X / 20f, -1f, 1f) * 0.9f;

        if (!_fired && ahead < FireRange)
        {
            _fired = true;
            context.FireAtPlayer(Position);
        }

        if (ahead < PeelRange)
        {
            _peeling = true;
        }
    }
}

/// <summary>
/// Turret: fixed to the ground, swings to track the player, and fires slow bright bolts while the
/// player is in range ahead of it.
/// </summary>
public sealed class Turret : Enemy
{
    /// <summary>Height of the gun's centre above its base.</summary>
    public const float CentreHeight = 1.2f;

    private const float FireInterval = 2.2f;
    private const float MinRange = 25f;
    private const float MaxRange = 130f;

    private float _cooldown;

    /// <summary>Creates a turret; <paramref name="position"/> is the gun centre (base + <see cref="CentreHeight"/>).</summary>
    public Turret(Vector3 position, float firstShotDelay = 0.8f)
        : base(EnemyKind.Turret, position, health: 3, radius: 1.8f)
    {
        _cooldown = firstShotDelay;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Velocity = Vector3.Zero;

        Vector3 toPlayer = context.PlayerPosition - Position;
        Yaw = MathF.Atan2(toPlayer.X, MathF.Max(-toPlayer.Z, 0.01f));
        Pitch = MathF.Atan2(toPlayer.Y, MathF.Max(-toPlayer.Z, 1f)) * 0.7f;

        float ahead = context.AheadOfPlayer(Position);
        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && ahead is > MinRange and < MaxRange)
        {
            _cooldown = FireInterval;
            context.FireAtPlayer(Position + new Vector3(0f, 0.6f, 0f));
        }
    }
}

/// <summary>
/// Spinner: comes head-on, spinning, drifting toward the player. Bursts into a ring of shots when it gets
/// close, or when shot. Kill it far away to give yourself room.
/// </summary>
public sealed class Spinner : Enemy
{
    /// <summary>Shots in the burst ring.</summary>
    public const int BurstCount = 8;

    private const float ClosingSpeed = 24f;
    private const float HomingSpeed = 3f;
    private const float BurstRange = 26f;
    private const float RadialSpeed = 7f;

    /// <summary>Creates a Spinner.</summary>
    public Spinner(Vector3 position)
        : base(EnemyKind.Spinner, position, health: 1, radius: 1.4f)
    {
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Vector3 toPlayer = context.PlayerPosition - Position;
        var lateral = new Vector2(toPlayer.X, toPlayer.Y);
        if (lateral.LengthSquared() > 1f)
        {
            lateral = Vector2.Normalize(lateral) * HomingSpeed;
        }

        Velocity = new Vector3(lateral.X, lateral.Y, context.PlayerSpeed - ClosingSpeed);
        Roll = Age * 9f;

        if (context.AheadOfPlayer(Position) < BurstRange)
        {
            Burst(context);
            _selfDestructed = true;
            Leave();
        }
    }

    private bool _selfDestructed;

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => _selfDestructed;

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context) => Burst(context);

    private void Burst(EnemyContext context)
    {
        for (int i = 0; i < BurstCount; i++)
        {
            float angle = (i + 0.5f) * MathF.Tau / BurstCount;
            var radial = new Vector3(MathF.Cos(angle) * RadialSpeed, MathF.Sin(angle) * RadialSpeed, -context.Tuning.EnemyShotSpeed * 0.8f);
            context.FireRelative(Position, radial, playSound: i == 0);
        }
    }
}

/// <summary>
/// Gunship: a tough mid-size ship that holds station ahead of the player, drifting to stay in line,
/// fires aimed 3-shot bursts, and leaves after a while if not destroyed. Drops a laser upgrade.
/// </summary>
public sealed class Gunship : Enemy
{
    private const float StationDistance = 65f;
    private const float StayTime = 14f;
    private const float BurstInterval = 2.8f;
    private const float ShotGap = 0.18f;
    private const int ShotsPerBurst = 3;

    private float _burstCooldown = 1.5f;
    private float _shotTimer;
    private int _shotsLeft;

    /// <summary>Creates a Gunship.</summary>
    public Gunship(Vector3 position)
        : base(EnemyKind.Gunship, position, health: 10, radius: 3.2f)
    {
    }

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.LaserUpgrade, 1f);

    /// <inheritdoc />
    public override float ExplosionSize => 4.5f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float ahead = context.AheadOfPlayer(Position);

        if (Age > StayTime)
        {
            // Time's up: climb away ahead.
            Velocity = new Vector3(Velocity.X * 0.97f, 8f, context.PlayerSpeed + 45f);
            Pitch = 0.3f;
            if (ahead > 260f)
            {
                Leave();
            }

            return;
        }

        // Ease to station ahead, and drift toward the player's lane with a lazy sway.
        float closing = Math.Clamp((ahead - StationDistance) * 1.2f, -20f, 30f);
        float sway = MathF.Sin(Age * 0.9f) * 4f;
        float targetX = context.PlayerPosition.X + sway;
        float targetY = context.PlayerPosition.Y + 3f;
        Velocity = new Vector3(
            Math.Clamp((targetX - Position.X) * 0.8f, -6f, 6f),
            Math.Clamp((targetY - Position.Y) * 0.8f, -4f, 4f),
            context.PlayerSpeed - closing);
        Roll = -Math.Clamp(Velocity.X / 6f, -1f, 1f) * 0.35f;

        // 3-shot bursts, fanned slightly.
        _burstCooldown -= deltaSeconds;
        if (_shotsLeft == 0 && _burstCooldown <= 0f && ahead > 20f)
        {
            _shotsLeft = ShotsPerBurst;
            _shotTimer = 0f;
            _burstCooldown = BurstInterval;
        }

        if (_shotsLeft > 0)
        {
            _shotTimer -= deltaSeconds;
            if (_shotTimer <= 0f)
            {
                float spread = (_shotsLeft - 2) * 2.5f;
                context.FireAtPlayer(Position + new Vector3(0f, -0.8f, -2f), spreadX: spread);
                _shotsLeft--;
                _shotTimer = ShotGap;
            }
        }
    }
}
