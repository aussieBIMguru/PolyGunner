namespace PolyGunner.Game.Combat;

/// <summary>
/// Every number that shapes how combat plays, in one place for tuning by feel.
/// Distances are world units, times are seconds. Speeds marked "relative" are measured from the player,
/// so an enemy shot closes at the same rate whatever speed the rail is scrolling.
/// </summary>
public sealed record WeaponTuning
{
    // ---- Player lasers ---------------------------------------------------------------
    /// <summary>Minimum gap between laser shots.</summary>
    public float FireInterval { get; init; } = 0.11f;

    /// <summary>Laser speed relative to the ship.</summary>
    public float LaserSpeed { get; init; } = 260f;

    public float LaserLife { get; init; } = 0.75f;

    public float LaserRadius { get; init; } = 0.45f;

    public float PlasmaLaserRadius { get; init; } = 0.7f;

    /// <summary>Damage per bolt from the single laser.</summary>
    public float LaserDamage { get; init; } = 1f;

    /// <summary>Damage per bolt from the twin laser: two bolts a shot, so 1.5x a single shot (part points carry over between hits).</summary>
    public float TwinDamage { get; init; } = 0.75f;

    /// <summary>Damage per bolt from the plasma laser: two bolts a shot, so 2x a single shot.</summary>
    public float PlasmaLaserDamage { get; init; } = 1f;

    /// <summary>How far out from the centre line the wingtip guns sit.</summary>
    public float WingGunSpacing { get; init; } = 1.3f;

    /// <summary>How far ahead of the ship's centre bolts appear.</summary>
    public float MuzzleForward { get; init; } = 1.6f;

    /// <summary>
    /// How much the ship's yaw and pitch steer its shots (1 = exactly where the nose points).
    /// Below 1 keeps aiming forgiving while you move; the reticles always show the true line.
    /// </summary>
    public float AimFromAttitude { get; init; } = 0.6f;

    // ---- Charge shot (placeholder; lock-on arrives in M3) ----------------------------
    /// <summary>Hold fire this long before charging starts.</summary>
    public float ChargeDelay { get; init; } = 0.3f;

    /// <summary>Time from charge start to fully charged.</summary>
    public float ChargeTime { get; init; } = 0.9f;

    public float ChargeShotSpeed { get; init; } = 150f;

    public float ChargeShotLife { get; init; } = 1.6f;

    public float ChargeShotRadius { get; init; } = 1.6f;

    public int ChargeShotDamage { get; init; } = 8;

    // ---- Reticles ------------------------------------------------------------------------
    public float NearReticleDistance { get; init; } = 22f;

    public float FarReticleDistance { get; init; } = 60f;

    // ---- Enemy shots ---------------------------------------------------------------------
    /// <summary>Enemy shot speed relative to the player. Slow on purpose: dodging should be readable.</summary>
    public float EnemyShotSpeed { get; init; } = 32f;

    public float EnemyShotRadius { get; init; } = 0.7f;

    public float EnemyShotDamage { get; init; } = 10f;

    public float EnemyShotLife { get; init; } = 6f;

    /// <summary>Plasma balls: big, slow and heavy.</summary>
    public float PlasmaRadius { get; init; } = 1.25f;

    public float PlasmaDamage { get; init; } = 15f;

    public float PlasmaLife { get; init; } = 7f;

    // ---- Homing torpedoes ------------------------------------------------------------------
    /// <summary>Closing speed of a torpedo relative to the player: slower than a bolt, but it keeps coming.</summary>
    public float MissileSpeed { get; init; } = 26f;

    /// <summary>How hard a torpedo turns toward the player (radians per second).</summary>
    public float MissileTurnRate { get; init; } = 1.6f;

    public float MissileDamage { get; init; } = 20f;

    /// <summary>Seconds before a torpedo runs out of fuel and blows up.</summary>
    public float MissileLife { get; init; } = 7f;

    // ---- Barrel-roll deflection -------------------------------------------------------------
    /// <summary>Extra reach around the ship that catches shots during a roll.</summary>
    public float DeflectReach { get; init; } = 2.2f;

    /// <summary>Speed, relative to the player, that deflected shots fly back out at.</summary>
    public float DeflectedSpeed { get; init; } = 120f;

    /// <summary>Damage a deflected shot deals to enemies.</summary>
    public int DeflectedDamage { get; init; } = 2;

    // ---- Collisions and pickups ---------------------------------------------------------
    /// <summary>Shield damage from flying into an enemy.</summary>
    public float RamDamage { get; init; } = 10f;

    /// <summary>Damage an enemy takes when the player flies into it.</summary>
    public int RamDamageToEnemy { get; init; } = 2;

    public float PickupRadius { get; init; } = 2.2f;

    public float SmallShieldAmount { get; init; } = 25f;

    public float LargeShieldAmount { get; init; } = 100f;
}
