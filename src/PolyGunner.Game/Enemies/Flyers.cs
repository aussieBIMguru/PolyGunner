using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// Splitter: a three-part ship that holds station ahead of the player, level with them, firing now and then. Shoot it
/// down and it splits into three <see cref="SplitterShard"/>s that fan out, swing back in and take a shot each.
/// </summary>
public sealed class Splitter : Enemy
{
    /// <summary>Shards it splits into.</summary>
    public const int ShardCount = 3;

    /// <summary>How far ahead it holds station.</summary>
    public const float StationDistance = 48f;

    private const float StayTime = 22f;
    private const float FireInterval = 2.2f;

    private float _cooldown = 1.5f;

    /// <summary>Creates a splitter.</summary>
    public Splitter(Vector3 position)
        : base(EnemyKind.Splitter, position, health: 6, radius: 2.4f)
    {
    }

    /// <inheritdoc />
    public override float ExplosionSize => 2.5f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float ahead = context.AheadOfPlayer(Position);

        if (Age > StayTime)
        {
            Velocity = new Vector3(Velocity.X * 0.97f, 10f, context.PlayerSpeed + 40f);
            if (ahead > 240f)
            {
                Leave();
            }

            return;
        }

        UpdateEvasion(deltaSeconds, context, strength: 6f, cooldown: 2.5f, minAhead: 20f);

        // Ease to station ahead and stay level with the player.
        float closing = Math.Clamp((ahead - StationDistance) * 1.4f, -20f, 40f);
        float targetX = context.PlayerPosition.X + (MathF.Sin(Age * 0.8f) * 3f) + EvadeVelocity.X;
        float targetY = context.PlayerPosition.Y + 1f + EvadeVelocity.Y;
        Velocity = new Vector3(
            Math.Clamp((targetX - Position.X) * 1.6f, -12f, 12f),
            Math.Clamp((targetY - Position.Y) * 1.6f, -8f, 8f),
            context.PlayerSpeed - closing);
        Roll = Age * 0.9f;

        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && ahead > 20f)
        {
            _cooldown = FireInterval;
            context.FireAtPlayer(Position + new Vector3(0f, 0f, -1.5f), lead: 0.4f);
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        for (int i = 0; i < ShardCount; i++)
        {
            float angle = (MathF.PI * 0.5f) + (i * MathF.Tau / ShardCount);
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            Vector3 position = Position + new Vector3(direction.X * 1.4f, direction.Y * 1.4f, 0f);
            context.Spawn(new SplitterShard(position, direction, i * 0.35f));
        }
    }
}

/// <summary>
/// One third of a splitter: bursts outward, then swings back toward the player's lane, fires once and dives past.
/// </summary>
public sealed class SplitterShard : Enemy
{
    private const float BurstSpeed = 14f;
    private const float ClosingSpeed = 22f;

    private readonly Vector2 _direction;
    private float _fireTimer;
    private bool _fired;

    /// <summary>Creates a shard flying out along <paramref name="direction"/>.</summary>
    public SplitterShard(Vector3 position, Vector2 direction, float fireDelay)
        : base(EnemyKind.SplitterShard, position, health: 1, radius: 1.1f)
    {
        _direction = direction;
        _fireTimer = 1.2f + fireDelay;
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float burst = MathF.Max(0f, 1f - (Age * 1.5f));
        Vector2 toPlayer = new(context.PlayerPosition.X - Position.X, context.PlayerPosition.Y - Position.Y);
        Vector2 home = Age > 0.6f && toPlayer.LengthSquared() > 1f ? Vector2.Normalize(toPlayer) * 6f : Vector2.Zero;
        Vector2 lateral = (_direction * BurstSpeed * burst) + home;
        Velocity = new Vector3(lateral.X, lateral.Y, context.PlayerSpeed - (ClosingSpeed * (1f - burst)));
        Roll = Age * 12f;

        _fireTimer -= deltaSeconds;
        if (!_fired && _fireTimer <= 0f && context.AheadOfPlayer(Position) > 15f)
        {
            _fired = true;
            context.FireAtPlayer(Position, lead: 0.5f);
        }
    }
}

/// <summary>
/// Kamikaze: settles in ahead of the player and shadows their lane, firing now and then. Shoot it down and its
/// burning wreck lunges straight at where the player is, so get out of the way.
/// </summary>
public sealed class Kamikaze : Enemy
{
    private const float StationDistance = 40f;
    private const float StayTime = 18f;
    private const float FireInterval = 2.8f;

    private float _cooldown = 2f;

    /// <summary>Creates a kamikaze.</summary>
    public Kamikaze(Vector3 position)
        : base(EnemyKind.Kamikaze, position, health: 4, radius: 1.6f)
    {
    }

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float ahead = context.AheadOfPlayer(Position);
        if (Age > StayTime)
        {
            Velocity = new Vector3(0f, 12f, context.PlayerSpeed + 40f);
            if (ahead > 240f)
            {
                Leave();
            }

            return;
        }

        // Shadow the player's lane with a lag, so it's always lined up for its lunge.
        float closing = Math.Clamp((ahead - StationDistance) * 1.3f, -20f, 40f);
        Velocity = new Vector3(
            Math.Clamp((context.PlayerPosition.X - Position.X) * 1.4f, -11f, 11f),
            Math.Clamp((context.PlayerPosition.Y + 0.5f - Position.Y) * 1.4f, -9f, 9f),
            context.PlayerSpeed - closing);
        Roll = -Math.Clamp(Velocity.X / 11f, -1f, 1f) * 0.8f;

        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && ahead > 20f)
        {
            _cooldown = FireInterval;
            context.FireAtPlayer(Position, lead: 0.3f);
        }
    }

    /// <inheritdoc />
    public override void OnDestroyed(EnemyContext context)
    {
        Vector3 toPlayer = context.PlayerPosition - Position;
        Vector3 lunge = toPlayer.LengthSquared() > 1e-3f ? Vector3.Normalize(toPlayer) * KamikazeWreck.LungeSpeed : new Vector3(0f, 0f, -KamikazeWreck.LungeSpeed);
        context.Spawn(new KamikazeWreck(Position, lunge));
        context.Play(Sfx.MissileLaunch, 0.8f, 0.7f);
    }
}

/// <summary>A shot-down kamikaze's wreck: flies straight at where the player was, burning. It can't be shot away.</summary>
public sealed class KamikazeWreck : Enemy
{
    /// <summary>Closing speed of the lunge, relative to the player.</summary>
    public const float LungeSpeed = 34f;

    private readonly Vector3 _relative;

    /// <summary>Creates a wreck lunging with <paramref name="relativeVelocity"/>.</summary>
    public KamikazeWreck(Vector3 position, Vector3 relativeVelocity)
        : base(EnemyKind.KamikazeWreck, position, health: 99, radius: 1.5f)
    {
        _relative = relativeVelocity;
    }

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override float ContactDamage => 20f;

    /// <inheritdoc />
    public override bool DiesOnContact => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => true;

    /// <inheritdoc />
    public override float DespawnDistance => 8f;

    /// <inheritdoc />
    public override bool FacesTravel => true;

    /// <inheritdoc />
    public override Vector3 Heading => _relative;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Velocity = _relative + new Vector3(0f, 0f, context.PlayerSpeed);
        Roll = Age * 8f;
        if (((int)(Age * 60f) & 1) == 0)
        {
            context.Effects.Spark(Position, Velocity * 0.7f, 0.9f);
        }

        if (Age > 4f)
        {
            Leave();
        }
    }
}

/// <summary>
/// Phoenix: a bird-like ship that flaps about the screen ahead in loops, firing pairs. Every so often it swoops into
/// the player's lane and brakes hard, so a careless pilot flies straight into it.
/// </summary>
public sealed class Phoenix : Enemy
{
    /// <summary>Wing frames in the flap cycle.</summary>
    public const int FlapFrames = 4;

    private const float StationDistance = 55f;
    private const float StayTime = 26f;
    private const float BrakeEvery = 6.5f;
    private const float BrakeSeconds = 1.6f;
    private const float BrakeDistance = 9f;
    private const float FireInterval = 3f;

    private float _brakeTimer = 4f;
    private float _braking;
    private float _cooldown = 2f;

    /// <summary>Creates a phoenix.</summary>
    public Phoenix(Vector3 position)
        : base(EnemyKind.Phoenix, position, health: 5, radius: 1.8f)
    {
    }

    /// <summary>True while it's braking in front of the player.</summary>
    public bool IsBraking => _braking > 0f;

    /// <inheritdoc />
    public override float ContactDamage => 15f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.4f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float flapRate = IsBraking ? 16f : 7f;
        Frame = (int)(Age * flapRate) % FlapFrames;
        float ahead = context.AheadOfPlayer(Position);

        if (Age > StayTime)
        {
            Velocity = new Vector3(Velocity.X * 0.98f, 14f, context.PlayerSpeed + 45f);
            Pitch = 0.5f;
            if (ahead > 240f)
            {
                Leave();
            }

            return;
        }

        UpdateEvasion(deltaSeconds, context, strength: 10f, cooldown: 1.6f, minAhead: 15f);

        _brakeTimer -= deltaSeconds;
        if (_brakeTimer <= 0f && _braking <= 0f)
        {
            _braking = BrakeSeconds;
            _brakeTimer = BrakeEvery;
            context.Play(Sfx.Brake, 0.6f, 1.4f);
        }

        float targetX, targetY, station;
        if (_braking > 0f)
        {
            // Swoop into the lane and pull up short right in front of the player.
            _braking -= deltaSeconds;
            targetX = context.PlayerPosition.X;
            targetY = context.PlayerPosition.Y;
            station = BrakeDistance;
        }
        else
        {
            // Loop about the screen ahead in a figure of eight.
            targetX = (context.PlayerPosition.X * 0.4f) + (9f * MathF.Sin(Age * 0.9f));
            targetY = 2f + (4f * MathF.Sin(Age * 1.8f));
            station = StationDistance;
        }

        float closing = Math.Clamp((ahead - station) * (IsBraking ? 3f : 1.2f), -25f, 45f);
        Velocity = new Vector3(
            Math.Clamp(((targetX - Position.X) * 2.2f) + EvadeVelocity.X, -16f, 16f),
            Math.Clamp(((targetY - Position.Y) * 2.2f) + EvadeVelocity.Y, -12f, 12f),
            context.PlayerSpeed - closing);
        Roll = -Math.Clamp(Velocity.X / 16f, -1f, 1f) * 0.9f;
        Pitch = IsBraking ? -0.5f : 0f;

        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && !IsBraking && ahead > 25f)
        {
            _cooldown = FireInterval;
            context.FireAtPlayer(Position + new Vector3(-1f, 0f, 0f), lead: 0.5f);
            context.FireAtPlayer(Position + new Vector3(1f, 0f, 0f), lead: 0.5f);
        }
    }
}
