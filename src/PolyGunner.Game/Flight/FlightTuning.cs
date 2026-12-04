using System.Numerics;

namespace PolyGunner.Game.Flight;

/// <summary>
/// Every number that shapes how the ship flies, in one place for tuning by feel.
/// Distances are world units (the fighter is ~3 units wide), times are seconds.
/// </summary>
public sealed record FlightTuning
{
    // ---- Rail speed ------------------------------------------------------------------
    public float CruiseSpeed { get; init; } = 40f;
    public float BoostSpeed { get; init; } = 75f;
    public float BrakeSpeed { get; init; } = 20f;

    /// <summary>How quickly speed eases toward its target (per second).</summary>
    public float SpeedResponse { get; init; } = 3f;

    /// <summary>Seconds for an empty boost meter to refill.</summary>
    public float BoostRechargeSeconds { get; init; } = 2.4f;

    // ---- Screen-box movement -----------------------------------------------------------
    public float MaxLateralSpeed { get; init; } = 13f;

    /// <summary>How quickly box velocity eases toward the stick target (per second). Lower = floatier.</summary>
    public float LateralResponse { get; init; } = 6f;

    /// <summary>Extra sideways speed when holding a bank toward the direction of travel.</summary>
    public float BankTurnMultiplier { get; init; } = 1.4f;

    /// <summary>Half-width of the screen box, measured from the rail.</summary>
    public float BoxHalfWidth { get; init; } = 10f;

    /// <summary>Lowest offset below the rail (deep enough to scrape the ground on low stretches).</summary>
    public float BoxMinY { get; init; } = -6.5f;

    public float BoxMaxY { get; init; } = 8f;

    // ---- Attitude (visual) -----------------------------------------------------------
    public float MaxMoveRoll { get; init; } = 0.6f;
    public float BankHoldRoll { get; init; } = 1.45f;
    public float MaxPitch { get; init; } = 0.35f;
    public float MaxYaw { get; init; } = 0.15f;
    public float AttitudeResponse { get; init; } = 8f;

    // ---- Edge aim ---------------------------------------------------------------------
    // Pinned against the edge of the box and still pushing outward, the nose keeps turning that way, so you can aim
    // (and shoot) past the box: at a boss's head, or a gun off to the side.

    /// <summary>Pitch (radians) beyond <see cref="MaxPitch"/> reached when held against the top or bottom of the box.</summary>
    public float EdgeAimPitch { get; init; } = 0.4f;

    /// <summary>Yaw (radians) beyond <see cref="MaxYaw"/> reached when held against either side of the box.</summary>
    public float EdgeAimYaw { get; init; } = 0.45f;

    /// <summary>How fast the edge aim builds and lets go (per second).</summary>
    public float EdgeAimResponse { get; init; } = 3f;

    // ---- Damage ------------------------------------------------------------------------
    public float MaxShield { get; init; } = 100f;

    /// <summary>The shield gauge is split into this many bars (the low-shield sirens sound at two and one).</summary>
    public int ShieldBars { get; init; } = 5;
    public float GroundDamage { get; init; } = 8f;
    public float ObstacleDamage { get; init; } = 12f;
    public float InvulnerableSeconds { get; init; } = 1.2f;
    public float KnockbackSpeed { get; init; } = 16f;

    /// <summary>Collision sphere radius around the ship centre.</summary>
    public float CollisionRadius { get; init; } = 0.9f;

    // ---- Crash sequence (shield at zero) -------------------------------------------------
    /// <summary>Upward pop when the shield gives out, before the ship drops.</summary>
    public float CrashPopSpeed { get; init; } = 6f;

    public float CrashGravity { get; init; } = 26f;

    /// <summary>Tumble rate while falling (radians per second).</summary>
    public float CrashSpinRate { get; init; } = 7f;

    /// <summary>Rail speed while crashing, as a fraction of cruise.</summary>
    public float CrashSpeedFactor { get; init; } = 0.7f;

    /// <summary>Ground bounces before the wreck blows up on the next contact.</summary>
    public int CrashBounces { get; init; } = 2;

    /// <summary>Fraction of downward speed kept as upward speed on a bounce.</summary>
    public float CrashBounciness { get; init; } = 0.5f;

    /// <summary>The wreck explodes after this long even if it never finds the ground.</summary>
    public float CrashMaxSeconds { get; init; } = 4f;

    /// <summary>Pause between the explosion and the respawn.</summary>
    public float RespawnDelay { get; init; } = 2f;

    /// <summary>Invulnerability after respawning.</summary>
    public float RespawnInvulnerableSeconds { get; init; } = 2.5f;

    /// <summary>Box limits as vectors.</summary>
    public Vector2 BoxMin => new(-BoxHalfWidth, BoxMinY);

    public Vector2 BoxMax => new(BoxHalfWidth, BoxMaxY);
}
