using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// Robot: a big bipedal walker that strides across the screen ahead of the player, keeping pace with them, with crates
/// in its arms. It drops them as it goes; each falls to the ground and becomes an obstacle in the player's path.
/// It fires from its head now and then, and takes a lot of hits to bring down.
/// </summary>
public sealed class Robot : Enemy
{
    /// <summary>Frames in the walk cycle.</summary>
    public const int WalkFrames = 4;

    /// <summary>Height of the body's centre above the ground.</summary>
    public const float BodyHeight = 7f;

    /// <summary>Crates it carries.</summary>
    public const int CrateCount = 3;

    private const float StationDistance = 80f;
    private const float WalkSpeed = 5.5f;
    private const float ExitX = 30f;
    private const float StepInterval = 0.55f;
    private const float FireInterval = 3f;

    private static readonly float[] DropAt = [-12f, 0f, 12f];

    private readonly float _direction;
    private int _cratesLeft = CrateCount;
    private float _stepTimer;
    private float _cooldown = 2f;

    /// <summary>Creates a robot; <paramref name="direction"/> +1 walks left to right.</summary>
    public Robot(Vector3 position, float direction)
        : base(EnemyKind.Robot, position, health: 16, radius: 3.6f)
    {
        _direction = direction >= 0f ? 1f : -1f;
    }

    /// <summary>Crates still in its arms (the scene draws them).</summary>
    public int CratesLeft => _cratesLeft;

    /// <inheritdoc />
    public override float ExplosionSize => 4f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.LargeShield, 1f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        float ahead = context.AheadOfPlayer(Position);
        float ground = context.GroundY(Position.Z);
        float closing = Math.Clamp((ahead - StationDistance) * 1.2f, -15f, 40f);

        Velocity = new Vector3(_direction * WalkSpeed, ((ground + BodyHeight) - Position.Y) * 4f, context.PlayerSpeed - closing);
        Frame = ((int)(Age * 4f) % WalkFrames) + (WalkFrames * Math.Clamp(CrateCount - _cratesLeft, 0, CrateCount));
        Yaw = -_direction * 0.6f;
        Roll = MathF.Sin(Age * MathF.PI * 2f) * 0.05f;

        _stepTimer -= deltaSeconds;
        if (_stepTimer <= 0f && ahead < 160f)
        {
            _stepTimer = StepInterval;
            context.Play(Sfx.Stomp, 0.35f, 0.9f);
        }

        // Drop the next crate as it reaches its spot.
        int dropped = CrateCount - _cratesLeft;
        if (_cratesLeft > 0 && CrossedDrop(dropped))
        {
            _cratesLeft--;
            Vector3 hands = Position + new Vector3(_direction * 2.5f, 1f, -2f);
            context.Spawn(new Crate(hands, new Vector3(_direction * 2f, 0f, context.PlayerSpeed)));
        }

        _cooldown -= deltaSeconds;
        if (_cooldown <= 0f && ahead > 30f)
        {
            _cooldown = FireInterval;
            context.FireAtPlayer(Position + new Vector3(0f, 3.5f, -1f), lead: 0.6f);
        }

        if (Position.X * _direction > ExitX)
        {
            Leave();
        }
    }

    private bool CrossedDrop(int index) => _direction > 0f ? Position.X >= DropAt[index] : Position.X <= -DropAt[index];
}

/// <summary>
/// A crate dropped by a robot. It falls to the ground and stays there as an obstacle. Shots bounce off it.
/// </summary>
public sealed class Crate : Enemy
{
    /// <summary>Half the crate's size.</summary>
    public const float HalfSize = 2f;

    private const float Gravity = 30f;

    private readonly Box3[] _solids = new Box3[1];
    private bool _landed;

    /// <summary>Creates a falling crate.</summary>
    public Crate(Vector3 position, Vector3 velocity)
        : base(EnemyKind.Crate, position, health: 99, radius: HalfSize)
    {
        Velocity = velocity;
    }

    /// <summary>True once it's on the ground.</summary>
    public bool HasLanded => _landed;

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
            var half = new Vector3(HalfSize);
            _solids[0] = new Box3(Position - half, Position + half);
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

        float floor = context.GroundY(Position.Z) + HalfSize;
        Velocity = new Vector3(Velocity.X * 0.98f, Velocity.Y - (Gravity * deltaSeconds), Velocity.Z * MathF.Exp(-2.5f * deltaSeconds));
        Pitch += deltaSeconds * 1.5f;

        if (Position.Y + (Velocity.Y * deltaSeconds) <= floor)
        {
            Position = Position with { Y = floor };
            Velocity = Vector3.Zero;
            Pitch = 0f;
            _landed = true;
            context.Play(Sfx.Stomp, 0.8f, 1.2f);
            context.Effects.Spark(Position - new Vector3(0f, HalfSize, 0f), Vector3.Zero, 2f);
        }
    }
}

/// <summary>
/// A broken-off piece of something big (a boss part, a sunk capital ship's hull): it drifts down, tumbling and
/// smoking, then goes up in a final explosion. Drawn with another kind's mesh.
/// </summary>
public sealed class Wreckage : Enemy
{
    private readonly EnemyKind _meshKind;
    private readonly float _sinkRate;
    private readonly float _lifetime;
    private readonly Vector3 _spin;
    private readonly float _smokeSize;

    /// <summary>Creates a piece of wreckage that looks like <paramref name="meshKind"/>.</summary>
    /// <param name="meshKind">Whose mesh to draw.</param>
    /// <param name="position">Where it starts.</param>
    /// <param name="velocity">Starting velocity.</param>
    /// <param name="frame">Mesh frame.</param>
    /// <param name="scale">Mesh scale.</param>
    /// <param name="sinkRate">Downward acceleration.</param>
    /// <param name="lifetime">Seconds before the final explosion.</param>
    /// <param name="spin">Tumble rates (yaw, pitch, roll).</param>
    public Wreckage(EnemyKind meshKind, Vector3 position, Vector3 velocity, int frame, Vector3 scale, float sinkRate, float lifetime, Vector3 spin)
        : base(EnemyKind.Wreckage, position, health: 99, radius: 0f)
    {
        _meshKind = meshKind;
        _sinkRate = sinkRate;
        _lifetime = lifetime;
        _spin = spin;
        _smokeSize = MathF.Max(1f, MathF.Max(scale.X, scale.Y) * 0.15f);
        Velocity = velocity;
        Frame = frame;
        VisualScale = scale;
    }

    /// <inheritdoc />
    public override EnemyKind MeshKind => _meshKind;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override bool ExplodesWhenLeaving => true;

    /// <inheritdoc />
    public override bool AlignsWithRail => _meshKind == EnemyKind.CapitalShip;

    /// <inheritdoc />
    public override float ExplosionSize => _smokeSize * 2f;

    /// <inheritdoc />
    public override float DespawnDistance => 60f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Velocity = new Vector3(Velocity.X * 0.99f, Velocity.Y - (_sinkRate * deltaSeconds), Velocity.Z);
        Yaw += _spin.X * deltaSeconds;
        Pitch += _spin.Y * deltaSeconds;
        Roll += _spin.Z * deltaSeconds;

        if (((int)(Age * 60f) % 4) == 0)
        {
            Vector3 jitter = new(MathF.Sin(Age * 13f) * VisualScale.X * 0.3f, VisualScale.Y * 0.3f, MathF.Cos(Age * 7f) * VisualScale.Z * 0.3f);
            context.Effects.Smoke(Position + jitter, new Vector3(0f, 0f, Velocity.Z * 0.5f), _smokeSize);
        }

        if (((int)(Age * 60f) % 23) == 0)
        {
            context.Effects.Spark(Position, Velocity, _smokeSize);
        }

        if (Age >= _lifetime)
        {
            Leave();
        }
    }
}
