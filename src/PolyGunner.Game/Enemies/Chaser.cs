using System.Numerics;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Enemies;

/// <summary>One-step events from a chaser, for crew callouts and sounds.</summary>
[Flags]
public enum ChaserEvents
{
    None = 0,

    /// <summary>Settled onto the player's tail (first time, or again after an overshoot or a veer).</summary>
    OnTail = 1,

    /// <summary>Carried past the player by a brake.</summary>
    Overshot = 2,

    /// <summary>About to fire (the warning beep).</summary>
    Warning = 4,

    /// <summary>Took a hit and broke away.</summary>
    VeeredOff = 8,
}

/// <summary>
/// Chaser: a fighter that comes up from behind and sits on the player's tail, out of sight, firing slow
/// bolts forward at them (the HUD shows where it is, and flashes before each shot). <b>Brake</b> and it's carried
/// well forward into the middle of your sights for a few seconds; <b>boost</b> and you can leave it behind for good;
/// <b>hit</b> it and it breaks away, then swings back round onto your tail. Steered by <see cref="TailBehaviour"/>.
/// </summary>
public sealed class Chaser : Enemy
{
    /// <summary>How far behind the player it likes to sit (the default tuning).</summary>
    public static float TailDistance => DefaultTuning.TailDistance;

    /// <summary>Seconds of warning (HUD flash, beep) before each shot.</summary>
    public const float WarningSeconds = 0.6f;

    private const float FirstShotDelay = 1.6f;
    private const float FireInterval = 1.8f;
    private const float ShotSpeedScale = 0.6f;

    private static readonly TailTuning DefaultTuning = new();

    private float _fireTimer;

    /// <summary>Creates a chaser behind the player.</summary>
    /// <param name="position">Rail-space start (behind the player).</param>
    /// <param name="slot">Box offset from the player it holds while tailing (pairs sit side by side).</param>
    /// <param name="tuning">Behaviour numbers (defaults if null).</param>
    public Chaser(Vector3 position, Vector2 slot = default, TailTuning? tuning = null)
        : base(EnemyKind.Chaser, position, health: 3, radius: 1.4f)
    {
        int seed = (int)(position.Z * 7f) ^ (int)(slot.X * 13f);
        Behaviour = new TailBehaviour(slot, tuning ?? DefaultTuning, seed);
    }

    /// <summary>The state machine steering it.</summary>
    public TailBehaviour Behaviour { get; }

    /// <summary>What it's doing now.</summary>
    public TailState State => Behaviour.State;

    /// <summary>What happened this step (cleared each update).</summary>
    public ChaserEvents Events { get; private set; }

    /// <summary>True while it's behind the player and a threat (for the HUD tail warning).</summary>
    public bool IsBehind => State is TailState.Approach or TailState.Tailing or TailState.Reacquire && Behind;

    /// <summary>True in the moment before a shot (the HUD flashes the warning).</summary>
    public bool IsAboutToFire => State == TailState.Tailing && _fireTimer <= WarningSeconds;

    /// <summary>True just after a hit, while it trails sparks.</summary>
    public bool IsTrailingSparks => State == TailState.VeerOff && Behaviour.StateTime < 0.8f;

    /// <summary>Its own speed along the rail.</summary>
    public float Speed => Behaviour.Speed;

    /// <summary>Times it has been made to overshoot.</summary>
    public int Overshoots => Behaviour.Overshoots;

    /// <inheritdoc />
    public override float DespawnDistance => 60f;

    /// <inheritdoc />
    public override bool FacesTravel => true;

    /// <inheritdoc />
    public override float ExplosionSize => 2f;

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => (PickupKind.SmallShield, 0.5f);

    private bool Behind { get; set; } = true;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context)
    {
        Events = ChaserEvents.None;

        var input = new TailInput(Position, context.PlayerPosition, context.PlayerSpeed, context.PlayerBoost, WasHit);
        float before = Behaviour.Speed;
        TailOutput output = Behaviour.Update(deltaSeconds, input);
        Behind = context.AheadOfPlayer(Position) < 0f;

        switch (output.Entered)
        {
            case TailState.Tailing:
                _fireTimer = FirstShotDelay;
                Events |= ChaserEvents.OnTail;
                break;
            case TailState.Overshot:
                Events |= ChaserEvents.Overshot;
                break;
            case TailState.VeerOff:
                Events |= ChaserEvents.VeeredOff;
                break;
        }

        if (output.MayFire)
        {
            UpdateGun(deltaSeconds, context);
        }

        Velocity = output.Velocity;
        Roll = -Math.Clamp(output.Velocity.X / Behaviour.Tuning.LateralSpeed, -1.2f, 1.2f) * 0.8f;
        Pitch = Math.Clamp((output.Velocity.Y / Behaviour.Tuning.LateralSpeed * 0.3f) - ((Behaviour.Speed - before) * 0.5f), -0.6f, 0.6f);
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
