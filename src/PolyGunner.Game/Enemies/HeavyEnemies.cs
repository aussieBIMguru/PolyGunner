using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// Plasma baller: a stationary octagonal pod hanging in the air. As the player closes it glows, then lobs a fan of
/// plasma balls at them, up to <see cref="Volleys"/> times. It takes several hits to crack.
/// </summary>
public sealed class PlasmaBaller : Enemy
{
    /// <summary>Volleys it fires before it's spent.</summary>
    public const int Volleys = 3;

    /// <summary>Balls per volley.</summary>
    public const int BallsPerVolley = 3;

    private const float FireRangeMin = 30f;
    private const float FireRangeMax = 110f;
    private const float VolleyInterval = 2.4f;
    private const float ChargeSeconds = 0.6f;

    private float _cooldown = 0.6f;
    private int _volleysLeft = Volleys;

    /// <summary>Creates a plasma baller hanging at <paramref name="position"/>.</summary>
    public PlasmaBaller(Vector3 position)
        : base(EnemyKind.PlasmaBaller, position, health: 6, radius: 2.2f)
    {
    }

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.5f);

    /// <inheritdoc />
    public override float ExplosionSize => 3f;

    /// <summary>True in the moment before it fires (it glows).</summary>
    public bool IsCharging => _volleysLeft > 0 && _cooldown < ChargeSeconds && InRange;

    private bool InRange { get; set; }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Velocity = Vector3.Zero;
        Roll = Age * 0.8f;
        Yaw = MathF.Sin(Age * 0.7f) * 0.3f;

        float ahead = context.AheadOfPlayer(Position);
        InRange = ahead is > FireRangeMin and < FireRangeMax;
        if (InRange)
        {
            _cooldown -= deltaSeconds;
        }

        Frame = IsCharging && ((int)(Age * 14f) & 1) == 0 ? 1 : 0;

        if (_cooldown <= 0f && InRange && _volleysLeft > 0)
        {
            _volleysLeft--;
            _cooldown = VolleyInterval;
            for (int i = 0; i < BallsPerVolley; i++)
            {
                float spread = (i - ((BallsPerVolley - 1) * 0.5f)) * 3.5f;
                context.FirePlasmaAtPlayer(Position, speedScale: 0.75f, spreadX: spread, spreadY: i == 1 ? 1.5f : 0f);
            }
        }
    }
}

/// <summary>
/// Missile launcher: a ground box with a raised tube. While the player is ahead in range it launches a slow homing
/// torpedo every few seconds, and if it's left standing it sends one more after them once they've passed.
/// Mounted launchers (on capital ships) don't fire behind.
/// </summary>
public sealed class MissileLauncher : Enemy
{
    /// <summary>Height of the launcher's centre above the ground.</summary>
    public const float CentreHeight = 1f;

    private const float LaunchInterval = 4.2f;
    private const float RangeMin = 40f;
    private const float RangeMax = 140f;
    private const float RearMin = 12f;
    private const float RearMax = 50f;

    private readonly bool _firesBehind;
    private float _cooldown;
    private bool _rearShotLeft;

    /// <summary>Creates a ground launcher; <paramref name="position"/> is its centre.</summary>
    public MissileLauncher(Vector3 position, float firstLaunchDelay = 1.2f)
        : this(EnemyKind.MissileLauncher, position, firstLaunchDelay, firesBehind: true)
    {
    }

    private MissileLauncher(EnemyKind kind, Vector3 position, float firstLaunchDelay, bool firesBehind)
        : base(kind, position, health: 4, radius: 1.9f)
    {
        _cooldown = firstLaunchDelay;
        _firesBehind = firesBehind;
        _rearShotLeft = firesBehind;
    }

    /// <summary>A launcher bolted to a capital ship (attach it after creating it).</summary>
    public static MissileLauncher Mounted(Vector3 position, float firstLaunchDelay) =>
        new(EnemyKind.MountedLauncher, position, firstLaunchDelay, firesBehind: false);

    /// <inheritdoc />
    public override float DespawnDistance => _firesBehind ? RearMax + 10f : DespawnBehind;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.3f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (Parent is null)
        {
            Velocity = Vector3.Zero;
        }

        Vector3 toPlayer = context.PlayerPosition - Position;
        Yaw = MathF.Atan2(toPlayer.X, -toPlayer.Z) * 0.5f;

        float ahead = context.AheadOfPlayer(Position);
        bool inRange = ahead is > RangeMin and < RangeMax;
        bool behind = _rearShotLeft && -ahead is > RearMin and < RearMax;

        _cooldown -= deltaSeconds;
        Frame = _cooldown < 0.5f && (inRange || behind) ? 1 : 0; // the hatch opens just before a launch

        if (_cooldown > 0f || !(inRange || behind))
        {
            return;
        }

        _cooldown = LaunchInterval;
        if (!inRange)
        {
            _rearShotLeft = false;
            context.Play(Sfx.TailLock, 0.8f);
        }

        Vector3 muzzle = Position + new Vector3(0f, 1.6f, 0f);
        Vector3 initial = Vector3.Normalize(new Vector3(toPlayer.X * 0.2f, 6f, toPlayer.Z * 0.3f)) * context.Tuning.MissileSpeed;
        context.Spawn(new Missile(muzzle, initial, context.Tuning));
        context.Play(Sfx.MissileLaunch);
    }
}

/// <summary>
/// A homing torpedo. It flies at a set speed relative to the player and turns toward them at a limited rate, so a
/// sharp sidestep at the last moment makes it overshoot; otherwise shoot it down. It runs out of fuel and pops
/// after a few seconds, and blows up on contact.
/// </summary>
public sealed class Missile : Enemy
{
    private readonly float _speed;
    private readonly float _turnRate;
    private readonly float _damage;
    private readonly float _life;
    private Vector3 _relative;

    /// <summary>Creates a torpedo with an initial velocity relative to the player.</summary>
    public Missile(Vector3 position, Vector3 relativeVelocity, WeaponTuning tuning)
        : base(EnemyKind.Missile, position, health: 1, radius: 0.9f)
    {
        _speed = tuning.MissileSpeed;
        _turnRate = tuning.MissileTurnRate;
        _damage = tuning.MissileDamage;
        _life = tuning.MissileLife;
        _relative = relativeVelocity;
    }

    /// <inheritdoc />
    public override bool FacesTravel => true;

    /// <inheritdoc />
    public override Vector3 Heading => _relative;

    /// <inheritdoc />
    public override float ContactDamage => _damage;

    /// <inheritdoc />
    public override bool DiesOnContact => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => Age >= _life;

    /// <inheritdoc />
    public override float DespawnDistance => 70f;

    /// <inheritdoc />
    public override float ExplosionSize => 1.2f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (Age >= _life)
        {
            Leave();
            return;
        }

        // Turn toward the player at a limited rate.
        Vector3 toPlayer = context.PlayerPosition - Position;
        if (toPlayer.LengthSquared() > 1e-3f)
        {
            Vector3 current = Vector3.Normalize(_relative);
            Vector3 wanted = Vector3.Normalize(toPlayer);
            float angle = MathF.Acos(Math.Clamp(Vector3.Dot(current, wanted), -1f, 1f));
            float step = _turnRate * deltaSeconds;
            Vector3 direction = angle <= step || angle < 1e-4f
                ? wanted
                : Vector3.Normalize(Vector3.Lerp(current, wanted, step / angle));
            _relative = direction * _speed;
        }

        Velocity = _relative + new Vector3(0f, 0f, context.PlayerSpeed);
        Roll = Age * 6f;

        if (((int)(Age * 60f) % 3) == 0)
        {
            context.Effects.Smoke(Position - (Vector3.Normalize(_relative) * 1.2f), new Vector3(0f, 0f, context.PlayerSpeed * 0.9f), 0.5f);
        }
    }
}

/// <summary>
/// Plasma bomb: a floating mine, pulsing faster as the player closes. Get within range and it blasts a ring of plasma
/// balls outward across the flight path, so either shoot it early or be inside or outside the ring as you cross it.
/// </summary>
public sealed class PlasmaBomb : Enemy
{
    /// <summary>Balls in the ring.</summary>
    public const int RingCount = 12;

    /// <summary>The ring goes off when the player is this close (along the rail).</summary>
    public const float TriggerRange = 30f;

    private const float RingSpeed = 9f;

    private bool _blown;

    /// <summary>Creates a mine floating at <paramref name="position"/>.</summary>
    public PlasmaBomb(Vector3 position)
        : base(EnemyKind.PlasmaBomb, position, health: 3, radius: 1.6f)
    {
    }

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => _blown;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.2f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Velocity = new Vector3(0f, MathF.Sin(Age * 1.7f) * 0.6f, 0f);
        Roll = Age * 1.2f;

        float ahead = context.AheadOfPlayer(Position);
        float urgency = Math.Clamp(1f - ((ahead - TriggerRange) / 90f), 0.15f, 1f);
        Frame = ((int)(Age * 4f * (1f + (urgency * 5f))) & 1) == 0 ? 0 : 1;

        if (ahead < TriggerRange && ahead > 0f)
        {
            // A ring in the plane square to the rail, hanging where the bomb was as the player flies into it.
            for (int i = 0; i < RingCount; i++)
            {
                float angle = i * MathF.Tau / RingCount;
                var radial = new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0f) * RingSpeed;
                context.FirePlasmaAbsolute(Position, radial, playSound: i == 0);
            }

            context.Play(Sfx.ExplosionSmall, 0.8f, 0.7f);
            _blown = true;
            Leave();
        }
    }
}
