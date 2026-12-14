using System.Numerics;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// A Round 8 boss's weak point or armoured piece, ridden on its boss: Silverback's missile launchers, the squid's eye,
/// the crab's claws and head, the Fang Claw's turrets. Armoured until its boss opens it. One enemy kind can have several
/// looks; the mesh frame is <c>look × 3 + state</c>, state 0 shut, 1 and 2 open (it flickers between them).
/// </summary>
public sealed class WeakPoint : VulnerablePart
{
    /// <summary>Mesh frames per look.</summary>
    public const int FramesPerLook = 3;

    private readonly float _explosion;

    /// <summary>Creates a part of <paramref name="kind"/> in <paramref name="look"/> (attach it to its boss).</summary>
    public WeakPoint(EnemyKind kind, int health, float radius, int look = 0, float explosionSize = 3f)
        : base(kind, health, radius)
    {
        Look = look;
        _explosion = explosionSize;
    }

    /// <summary>Which of its kind's looks it wears.</summary>
    public int Look { get; }

    /// <summary>True to turn with its boss (yaw and roll).</summary>
    public bool FollowsAttitude { get; init; } = true;

    /// <summary>An extra roll on top of the boss's (a claw raised, a launcher tilted).</summary>
    public float ExtraRoll { get; set; }

    /// <summary>
    /// Where (in its mesh space, as drawn: -Z toward the player) the part you aim at sits, if its mesh reaches out
    /// from its pivot: shots are met there, turning with the part. Zero for a part centred on its pivot.
    /// </summary>
    public Vector3 HitOffset { get; init; }

    /// <inheritdoc />
    public override Vector3 HitCentre
    {
        get
        {
            if (HitOffset == Vector3.Zero)
            {
                return Position;
            }

            Vector3 turned = Vector3.Transform(HitOffset * VisualScale, Matrix4x4.CreateFromYawPitchRoll(Yaw, Pitch, Roll));
            return Position + (turned with { X = -turned.X }); // drawn facing back down the rail, which mirrors X
        }
    }

    /// <summary>True to show even when shut (false hides it while shut: a hatch that's flush with the hull).</summary>
    public bool ShowsShut { get; init; } = true;

    /// <inheritdoc />
    public override bool IsVisible => ShowsShut || IsOpen;

    /// <inheritdoc />
    public override bool StopsShots => IsVisible;

    /// <inheritdoc />
    public override float ExplosionSize => _explosion;

    /// <inheritdoc />
    public override Vector4? Light => IsOpen ? new Vector4(1f, 0.35f, 0.25f, 6f) : null;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        UpdateOpen(deltaSeconds);
        if (FollowsAttitude && Parent is { } parent)
        {
            Yaw = parent.Yaw;
            Pitch = parent.Pitch;
            Roll = parent.Roll + ExtraRoll;
        }
        else
        {
            Roll = ExtraRoll;
        }

        Frame = (Look * FramesPerLook) + (IsOpen ? 1 + ((int)(Age * 6f) & 1) : 0);
    }
}

/// <summary>
/// A boss's thrown limb (Silverback's fist, the combiner's rocket fist): it flies out from a hand to where the player was,
/// and is drawn back in. It can't be shot; it hurts to be hit by.
/// </summary>
public sealed class ThrownFist : Enemy
{
    private readonly Enemy _owner;
    private readonly Vector3 _hand;
    private readonly Vector3 _target;
    private readonly float _out;
    private readonly float _hold;
    private readonly float _back;

    /// <summary>
    /// Creates a fist that leaves <paramref name="owner"/> at <paramref name="hand"/> (an offset from it), reaches
    /// <paramref name="target"/> (box X, Y at the player's distance) after <paramref name="outSeconds"/>, waits there for
    /// <paramref name="holdSeconds"/>, then retracts.
    /// </summary>
    public ThrownFist(EnemyKind kind, Enemy owner, Vector3 hand, Vector2 target, float outSeconds = 0.9f, float holdSeconds = 0.25f,
        float backSeconds = 0.8f, int frame = 0)
        : base(kind, owner.Position + hand, health: 999, radius: 2.2f)
    {
        _owner = owner;
        _hand = hand;
        _target = new Vector3(target, 2f);
        _out = outSeconds;
        _hold = holdSeconds;
        _back = backSeconds;
        Frame = frame;
    }

    /// <summary>True once it's on its way back.</summary>
    public bool IsReturning => Age > _out + _hold;

    /// <summary>True when it's back in the hand.</summary>
    public bool IsHome => Age >= _out + _hold + _back;

    /// <inheritdoc />
    public override bool IsShielded => true;

    /// <inheritdoc />
    public override bool CountsAsHit => false;

    /// <inheritdoc />
    public override float ContactDamage => 20f;

    /// <inheritdoc />
    public override float DespawnDistance => 60f;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        if (!_owner.IsActive)
        {
            Leave();
            return;
        }

        Vector3 home = _owner.Position + _hand;
        var target = new Vector3(_target.X, _target.Y, context.PlayerPosition.Z + _target.Z);
        Vector3 at;
        if (Age < _out)
        {
            float t = Age / _out;
            at = Vector3.Lerp(home, target, t * (2f - t));
        }
        else if (Age < _out + _hold)
        {
            at = target;
        }
        else
        {
            float t = Math.Clamp((Age - _out - _hold) / _back, 0f, 1f);
            at = Vector3.Lerp(target, home, t * t);
        }

        (float yaw, float pitch) = FlyingProp.AimAlong(home - at);
        Yaw = yaw;
        Pitch = pitch;
        Velocity = (at - Position) / MathF.Max(deltaSeconds, 1e-4f);
        Position = at - (Velocity * deltaSeconds);
        if (IsHome)
        {
            Leave();
        }
    }
}
