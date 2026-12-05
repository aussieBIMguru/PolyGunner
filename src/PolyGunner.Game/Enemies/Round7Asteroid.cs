using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// Missile asteroid: a big tumbling rock drifting in the flight path with a missile pod bolted to it. The rock is solid
/// (shots spark off it, and it hurts to fly into); the pod launches homing missiles as the player closes. Shoot the
/// pod off and the rock, its anchor blown out, crumbles apart. Works in space or over ground.
/// </summary>
public sealed class MissileAsteroid : Enemy
{
    /// <summary>Radius of the rock.</summary>
    public const float RockRadius = 3f;

    /// <summary>How far the pod sits from the rock's centre.</summary>
    public const float PodDistance = 3.4f;

    private const float SpinRate = 0.35f;
    private const int Chunks = 4;

    private readonly float _firstLaunchDelay;
    private readonly Vector2 _drift;
    private AsteroidLauncher? _pod;

    /// <summary>Creates a rock at <paramref name="position"/>; <paramref name="seed"/> picks its drift and tumble.</summary>
    public MissileAsteroid(Vector3 position, int seed = 1, float firstLaunchDelay = 1f)
        : base(EnemyKind.MissileAsteroid, position, health: 99, radius: RockRadius)
    {
        var random = new Random(seed);
        _drift = new Vector2((random.NextSingle() * 3f) - 1.5f, (random.NextSingle() * 1.2f) - 0.6f);
        Roll = random.NextSingle() * MathF.Tau;
        _firstLaunchDelay = firstLaunchDelay;
    }

    /// <summary>Its missile pod, once built (on its first step).</summary>
    public AsteroidLauncher? Pod => _pod;

    /// <summary>True once the pod has been shot off.</summary>
    public bool IsDisarmed => _pod is { IsDestroyed: true };

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float ContactDamage => 20f;

    /// <inheritdoc />
    public override float ExplosionSize => 3.5f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.5f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (_pod is null)
        {
            _pod = new AsteroidLauncher(_firstLaunchDelay);
            _pod.AttachTo(this, PodMount());
            context.Spawn(_pod);
        }

        if (IsDisarmed)
        {
            Destroy(_pod.LastHitByPlayer);
            return;
        }

        // Drifts slowly across the path, tumbling end over end; the pod rides round with it.
        Velocity = new Vector3(_drift.X, _drift.Y, 0f);
        Roll += SpinRate * deltaSeconds;
        _pod.Mount = PodMount();
    }

    /// <summary>Crumbles into a few tumbling chunks.</summary>
    public override void OnDestroyed(EnemyContext context)
    {
        for (int i = 0; i < Chunks; i++)
        {
            float angle = Roll + (i * MathF.Tau / Chunks);
            var drift = new Vector3(MathF.Cos(angle) * 5f, MathF.Sin(angle) * 5f, context.PlayerSpeed * 0.2f);
            context.Spawn(new Wreckage(EnemyKind.MissileAsteroid, Position + (drift * 0.3f), drift, 0, new Vector3(0.4f),
                sinkRate: 1.5f, lifetime: 2f + (i * 0.3f), spin: new Vector3(1.7f, 1.1f, 2.3f) * (i % 2 == 0 ? 1f : -1f)));
        }
    }

    /// <summary>
    /// The pod's offset for the rock's current roll. The rock is drawn facing the player (which mirrors X), so its
    /// local "up" at roll r points along (sin r, cos r) in rail space.
    /// </summary>
    private Vector3 PodMount() => new(MathF.Sin(Roll) * PodDistance, MathF.Cos(Roll) * PodDistance, -0.5f);
}

/// <summary>
/// The missile installation on a missile asteroid: a pod that opens and launches a homing missile every few seconds
/// while the player is in range. Shooting it out disarms the rock (which then crumbles).
/// </summary>
public sealed class AsteroidLauncher : Enemy
{
    /// <summary>Seconds between launches.</summary>
    public const float LaunchInterval = 3.8f;

    private const float RangeMin = 35f;
    private const float RangeMax = 150f;

    private float _cooldown;

    /// <summary>Creates a pod (the rock attaches it).</summary>
    public AsteroidLauncher(float firstLaunchDelay = 1f)
        : base(EnemyKind.AsteroidLauncher, Vector3.Zero, health: 3, radius: 1.2f)
    {
        _cooldown = firstLaunchDelay;
    }

    /// <summary>Missiles launched so far.</summary>
    public int Launches { get; private set; }

    /// <inheritdoc />
    public override float ExplosionSize => 2f;

    /// <inheritdoc />
    public override Vector4? Light => ((int)(Age * 3f) & 1) == 0 ? new Vector4(1f, 0.2f, 0.1f, 6f) : null;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Roll = Parent?.Roll ?? 0f;

        float ahead = context.AheadOfPlayer(Position);
        bool inRange = ahead is > RangeMin and < RangeMax;
        if (inRange)
        {
            _cooldown -= deltaSeconds;
        }

        Frame = inRange && _cooldown < 0.5f ? 1 : 0; // the hatch opens just before a launch
        if (!inRange || _cooldown > 0f)
        {
            return;
        }

        _cooldown = LaunchInterval;
        Launches++;

        // Out of the tube away from the rock, then round toward the player.
        Vector3 outward = Parent is not null && Mount.LengthSquared() > 1e-4f ? Vector3.Normalize(Mount) : Vector3.UnitY;
        Vector3 toPlayer = Vector3.Normalize(context.PlayerPosition - Position);
        Vector3 initial = Vector3.Normalize((outward * 1.5f) + toPlayer) * context.Tuning.MissileSpeed;
        context.Spawn(new Missile(Position + (outward * 1.2f), initial, context.Tuning));
        context.Play(Sfx.MissileLaunch, 0.9f, 1.1f);
    }
}
