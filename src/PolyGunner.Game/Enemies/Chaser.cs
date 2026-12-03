using System.Numerics;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>What a <see cref="Chaser"/> is doing.</summary>
public enum ChaserState
{
    /// <summary>Catching up from behind.</summary>
    Closing,

    /// <summary>Sitting on the player's tail, out of sight behind the camera, shooting.</summary>
    Tailing,

    /// <summary>Flew past the player (they braked): exposed in front, trying to slip back behind.</summary>
    Overshot,

    /// <summary>Gave up: drops back and leaves.</summary>
    BreakingOff,
}

/// <summary>One-step events from a chaser, for crew callouts.</summary>
[Flags]
public enum ChaserEvents
{
    None = 0,

    /// <summary>Settled onto the player's tail (first time, or again after an overshoot).</summary>
    OnTail = 1,

    /// <summary>Flew past the player.</summary>
    Overshot = 2,

    /// <summary>About to fire (the warning beep).</summary>
    Warning = 4,
}

/// <summary>
/// Chaser: a fighter that comes up from behind and sits on the player's tail, out of sight, firing slow
/// bolts forward at them (the HUD shows where it is, and flashes before each shot). It reacts slowly to
/// speed changes: <b>brake</b> and it overshoots, ending up in front of you as an easy target while it tries
/// to slip back behind; <b>boost</b> and you can leave it behind for good.
/// </summary>
public sealed class Chaser : Enemy
{
    /// <summary>How far behind the player it likes to sit.</summary>
    public const float TailDistance = 14f;

    /// <summary>Seconds of warning (HUD flash, beep) before each shot.</summary>
    public const float WarningSeconds = 0.6f;

    private const float ClosingAcceleration = 14f;
    private const float TailAcceleration = 4f;
    private const float OvershotAcceleration = 10f;
    private const float DistanceGain = 0.8f;
    private const float MaxCorrection = 10f;
    private const float ApproachSpeed = 12f;
    private const float OvershootAhead = 1.5f;
    private const float RecoverBehind = -7f;
    private const float DriftBackSpeed = 3f;
    private const float PassOverHeight = 3.5f;
    private const float LateralSpeed = 7f;
    private const float FirstShotDelay = 1.6f;
    private const float FireInterval = 1.8f;
    private const float ShotSpeedScale = 0.6f;
    private const float TailTime = 22f;

    private readonly Vector2 _slot;
    private float _speed = float.NaN;
    private float _fireTimer;
    private float _tailedFor;

    /// <summary>Creates a chaser behind the player.</summary>
    /// <param name="position">Rail-space start (behind the player).</param>
    /// <param name="slot">Box offset from the player it holds while tailing (pairs sit side by side).</param>
    public Chaser(Vector3 position, Vector2 slot = default)
        : base(EnemyKind.Chaser, position, health: 3, radius: 1.4f)
    {
        _slot = slot + new Vector2(0f, 1.5f);
    }

    /// <summary>What it's doing now.</summary>
    public ChaserState State { get; private set; } = ChaserState.Closing;

    /// <summary>What happened this step (cleared each update).</summary>
    public ChaserEvents Events { get; private set; }

    /// <summary>True while it's behind the player and a threat (for the HUD tail warning).</summary>
    public bool IsBehind => State is ChaserState.Closing or ChaserState.Tailing;

    /// <summary>True in the moment before a shot (the HUD flashes the warning).</summary>
    public bool IsAboutToFire => State == ChaserState.Tailing && _fireTimer <= WarningSeconds;

    /// <summary>Its own speed along the rail.</summary>
    public float Speed => float.IsNaN(_speed) ? 0f : _speed;

    /// <summary>Times it has been made to overshoot.</summary>
    public int Overshoots { get; private set; }

    /// <inheritdoc />
    public override float DespawnDistance => 60f;

    /// <inheritdoc />
    public override bool FacesTravel => true;

    /// <inheritdoc />
    public override float ExplosionSize => 2f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.5f);

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Events = ChaserEvents.None;
        if (float.IsNaN(_speed))
        {
            _speed = context.PlayerSpeed + ApproachSpeed;
        }

        float relative = context.AheadOfPlayer(Position);
        float player = context.PlayerSpeed;
        float tailError = -TailDistance - relative;
        float desired;
        float acceleration;

        switch (State)
        {
            case ChaserState.Closing:
                desired = player + Math.Clamp(tailError * DistanceGain, -MaxCorrection, ApproachSpeed);
                acceleration = ClosingAcceleration;
                if (relative > -TailDistance - 2f)
                {
                    StartTailing();
                }

                break;

            case ChaserState.Tailing:
                // Matches speed only sluggishly: a hard brake leaves it carrying too much speed.
                desired = player + Math.Clamp(tailError * DistanceGain, -MaxCorrection, MaxCorrection);
                acceleration = TailAcceleration;
                _tailedFor += deltaSeconds;
                UpdateGun(deltaSeconds, context);

                if (relative > OvershootAhead)
                {
                    State = ChaserState.Overshot;
                    Overshoots++;
                    Events |= ChaserEvents.Overshot;
                }
                else if (_tailedFor > TailTime)
                {
                    State = ChaserState.BreakingOff;
                }

                break;

            case ChaserState.Overshot:
                // Exposed: drift back slowly, jinking, to get behind again.
                desired = player - DriftBackSpeed;
                acceleration = OvershotAcceleration;
                if (relative < RecoverBehind)
                {
                    StartTailing();
                }

                break;

            default:
                desired = player - 25f;
                acceleration = TailAcceleration;
                break;
        }

        float change = Math.Clamp(desired - _speed, -acceleration * deltaSeconds, acceleration * deltaSeconds);
        _speed += change;

        // ---- Sideways: hold the slot behind, pass over the top when level, weave when exposed ----
        Vector2 target = new Vector2(context.PlayerPosition.X, context.PlayerPosition.Y) + _slot;
        if (MathF.Abs(relative) < 6f)
        {
            target.Y = context.PlayerPosition.Y + PassOverHeight;
        }

        if (State == ChaserState.Overshot)
        {
            target += new Vector2(6f * MathF.Sin(Age * 1.7f), 3f + (2f * MathF.Sin(Age * 2.3f)));
        }

        Vector2 lateral = (target - new Vector2(Position.X, Position.Y)) * 2f;
        if (lateral.Length() > LateralSpeed)
        {
            lateral = Vector2.Normalize(lateral) * LateralSpeed;
        }

        Velocity = new Vector3(lateral.X, lateral.Y, _speed);
        Roll = -Math.Clamp(lateral.X / LateralSpeed, -1f, 1f) * 0.8f;
        Pitch = -change / (acceleration * deltaSeconds + 1e-3f) * 0.1f;
    }

    private void StartTailing()
    {
        State = ChaserState.Tailing;
        _fireTimer = FirstShotDelay;
        Events |= ChaserEvents.OnTail;
    }

    /// <summary>A warning, then a slow bolt forward at the player.</summary>
    private void UpdateGun(float deltaSeconds, EnemyContext context)
    {
        bool wasWarning = _fireTimer <= WarningSeconds;
        _fireTimer -= deltaSeconds;

        if (!wasWarning && _fireTimer <= WarningSeconds)
        {
            Events |= ChaserEvents.Warning;
        }

        if (_fireTimer <= 0f)
        {
            _fireTimer = FireInterval;
            context.FireAtPlayer(Position + new Vector3(0f, 0f, 1.5f), speedScale: ShotSpeedScale);
        }
    }
}
