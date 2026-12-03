using System.Numerics;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// Dart: fodder that sweeps across the screen in formation while closing, drifting toward the player's
/// height. Gunner Darts take one leading shot as they cross the player's lane. Jinks out of a stream of fire.
/// </summary>
public sealed class Dart : Enemy
{
    private const float CrossSpeed = 11f;
    private const float ClosingSpeed = 14f;
    private const float ExitX = 34f;
    private const float LaneTracking = 0.6f;
    private const float FireRangeMin = 35f;
    private const float FireRangeMax = 110f;
    private const float FireLaneWidth = 6f;

    private readonly float _direction;
    private bool _canFire;

    /// <summary>Creates a Dart.</summary>
    /// <param name="position">Rail-space start.</param>
    /// <param name="direction">+1 flies left-to-right, -1 right-to-left.</param>
    /// <param name="gunner">True if it takes a shot as it crosses the player's lane.</param>
    public Dart(Vector3 position, float direction, bool gunner = false)
        : base(EnemyKind.Dart, position, health: 1, radius: 1.3f)
    {
        _direction = direction >= 0f ? 1f : -1f;
        _canFire = gunner;
    }

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.1f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        UpdateEvasion(deltaSeconds, context, strength: 9f, cooldown: 1.4f);

        // Sweep across, bobbing, and sink or climb toward the player's height.
        float bob = MathF.Cos(Age * 3f) * 1.5f;
        float track = (context.PlayerPosition.Y - Position.Y) * LaneTracking;
        Velocity = new Vector3(
            (_direction * CrossSpeed) + EvadeVelocity.X,
            bob + Math.Clamp(track, -4f, 4f) + EvadeVelocity.Y,
            context.PlayerSpeed - ClosingSpeed);

        // Bank into the sweep with a little wobble.
        Roll = (_direction * 0.5f) + (MathF.Sin(Age * 3f) * 0.15f) - (EvadeVelocity.X * 0.05f);
        Yaw = -_direction * 0.5f;

        float ahead = context.AheadOfPlayer(Position);
        if (_canFire && ahead is > FireRangeMin and < FireRangeMax && MathF.Abs(Position.X - context.PlayerPosition.X) < FireLaneWidth)
        {
            _canFire = false;
            context.FireAtPlayer(Position, lead: 0.7f);
        }

        // Gone once off the far side; if it gets too close, it pulls up over the player.
        if (Position.X * _direction > ExitX)
        {
            Leave();
        }
        else if (ahead < 8f)
        {
            Velocity = Velocity with { Y = 18f };
        }
    }
}

/// <summary>
/// Weaver: strafes in a sine wave while closing, sliding its weave over to the player's lane. Fires two
/// leading shots, then peels away upward. Dodges out of a stream of fire.
/// </summary>
public sealed class Weaver : Enemy
{
    /// <summary>Aimed shots per pass.</summary>
    public const int ShotsPerPass = 2;

    private const float ClosingSpeed = 14f;
    private const float Amplitude = 7f;
    private const float Frequency = 2.2f;
    private const float LaneDrift = 2.5f;
    private const float FirstShotRange = 80f;
    private const float SecondShotRange = 48f;
    private const float PeelRange = 18f;

    private readonly float _phase;
    private float _centreX;
    private float _centreY;
    private int _shotsFired;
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

        UpdateEvasion(deltaSeconds, context, strength: 11f, cooldown: 1.2f);

        // The weave's centre slides toward the player, so it can't be outflown by sitting in a corner,
        // and jumps aside when it dodges (so the dodge sticks rather than being steered straight back).
        _centreX += (Math.Clamp(context.PlayerPosition.X - _centreX, -LaneDrift, LaneDrift) + EvadeVelocity.X) * deltaSeconds;
        _centreY += ((Math.Clamp(context.PlayerPosition.Y + 2f - _centreY, -LaneDrift, LaneDrift) * 0.5f) + EvadeVelocity.Y) * deltaSeconds;

        // Steer toward the sine-wave target so the path stays smooth.
        float t = (Age * Frequency) + _phase;
        float targetX = _centreX + (Amplitude * MathF.Sin(t));
        float targetY = _centreY + (2f * MathF.Sin(t * 0.5f));
        Velocity = new Vector3((targetX - Position.X) * 6f, (targetY - Position.Y) * 6f, context.PlayerSpeed - ClosingSpeed);
        Roll = -Math.Clamp(Velocity.X / 20f, -1f, 1f) * 0.9f;

        if ((_shotsFired == 0 && ahead < FirstShotRange) || (_shotsFired == 1 && ahead < SecondShotRange))
        {
            _shotsFired++;
            context.FireAtPlayer(Position, lead: 0.6f);
        }

        if (ahead < PeelRange)
        {
            _peeling = true;
        }
    }
}

/// <summary>
/// Turret: fixed to the ground, swings to track the player, and fires pairs of bright bolts while the
/// player is in range ahead of it. The second bolt of each pair leads the player's movement.
/// </summary>
public sealed class Turret : Enemy
{
    /// <summary>Height of the gun's centre above its base.</summary>
    public const float CentreHeight = 1.2f;

    private const float FireInterval = 2f;
    private const float PairGap = 0.3f;
    private const float MinRange = 25f;
    private const float MaxRange = 130f;

    private float _cooldown;
    private float _secondShot = -1f;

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
        bool inRange = ahead is > MinRange and < MaxRange;
        Vector3 muzzle = Position + new Vector3(0f, 0.6f, 0f);

        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && inRange)
        {
            _cooldown = FireInterval;
            _secondShot = PairGap;
            context.FireAtPlayer(muzzle);
        }

        if (_secondShot >= 0f)
        {
            _secondShot -= deltaSeconds;
            if (_secondShot < 0f && inRange)
            {
                context.FireAtPlayer(muzzle, lead: 0.9f);
            }
        }
    }
}

/// <summary>
/// Spinner: comes head-on, spinning, homing on the player. Bursts into a ring of shots when it gets
/// close, or when shot. Kill it far away to give yourself room.
/// </summary>
public sealed class Spinner : Enemy
{
    /// <summary>Shots in the burst ring.</summary>
    public const int BurstCount = 8;

    private const float ClosingSpeed = 24f;
    private const float HomingSpeed = 5f;
    private const float BurstRange = 26f;
    private const float RadialSpeed = 7f;

    private bool _selfDestructed;

    /// <summary>Creates a Spinner.</summary>
    public Spinner(Vector3 position)
        : base(EnemyKind.Spinner, position, health: 1, radius: 1.4f)
    {
    }

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => _selfDestructed;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        // Home on where the player is heading, not just where they are.
        Vector3 toPlayer = context.PlayerPosition + (new Vector3(context.PlayerBoxVelocity.X, context.PlayerBoxVelocity.Y, 0f) * 0.5f) - Position;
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
/// Gunship: a tough mid-size ship that holds station ahead of the player and strafes from side to side
/// across their lane, firing fanned 3-shot bursts that lead the player. Sidesteps sustained fire, and gets
/// angrier (faster bursts) when badly damaged. Leaves after a while if not destroyed. Drops a laser upgrade.
/// </summary>
public sealed class Gunship : Enemy
{
    private const float StationDistance = 65f;
    private const float StayTime = 16f;
    private const float BurstInterval = 2.4f;
    private const float AngryBurstInterval = 1.6f;
    private const float ShotGap = 0.18f;
    private const int ShotsPerBurst = 3;
    private const float StrafeWidth = 8f;
    private const float StrafePeriod = 3.2f;

    private float _burstCooldown = 1.5f;
    private float _shotTimer;
    private int _shotsLeft;
    private Vector2 _dodge;

    /// <summary>Creates a Gunship.</summary>
    public Gunship(Vector3 position)
        : base(EnemyKind.Gunship, position, health: 10, radius: 3.2f)
    {
    }

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.LaserUpgrade, 1f);

    /// <inheritdoc />
    public override float ExplosionSize => 4.5f;

    /// <summary>True once below half health: it fires faster.</summary>
    public bool IsAngry => Health * 2 < MaxHealth;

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

        UpdateEvasion(deltaSeconds, context, strength: 9f, cooldown: IsAngry ? 1.4f : 2.2f, minAhead: 25f);

        // Dodges shift where it's heading for a few seconds, so they aren't steered straight back.
        _dodge = (_dodge + (EvadeVelocity * deltaSeconds)) * MathF.Exp(-0.4f * deltaSeconds);

        // Ease to station ahead, and strafe back and forth across the player's lane.
        float closing = Math.Clamp((ahead - StationDistance) * 1.2f, -20f, 30f);
        float strafe = StrafeWidth * MathF.Sin(Age * MathF.Tau / StrafePeriod);
        float targetX = context.PlayerPosition.X + strafe + _dodge.X;
        float targetY = context.PlayerPosition.Y + 3f + _dodge.Y;
        Velocity = new Vector3(
            Math.Clamp((targetX - Position.X) * 1.5f, -12f, 12f),
            Math.Clamp((targetY - Position.Y) * 0.8f, -5f, 5f),
            context.PlayerSpeed - closing);
        Roll = -Math.Clamp(Velocity.X / 10f, -1f, 1f) * 0.45f;

        // 3-shot bursts, fanned, leading the player.
        _burstCooldown -= deltaSeconds;
        if (_shotsLeft == 0 && _burstCooldown <= 0f && ahead > 20f)
        {
            _shotsLeft = ShotsPerBurst;
            _shotTimer = 0f;
            _burstCooldown = IsAngry ? AngryBurstInterval : BurstInterval;
        }

        if (_shotsLeft > 0)
        {
            _shotTimer -= deltaSeconds;
            if (_shotTimer <= 0f)
            {
                float spread = (_shotsLeft - 2) * 2.5f;
                context.FireAtPlayer(Position + new Vector3(0f, -0.8f, -2f), spreadX: spread, lead: 0.5f);
                _shotsLeft--;
                _shotTimer = ShotGap;
            }
        }
    }
}
