namespace PolyGunner.Game.Dogfight;

/// <summary>
/// Every number that shapes a dogfight, in one place for tuning by feel. Distances are world units (a fighter is about
/// three units across), angles are radians and times are seconds. The player's speeds, shield, boost and laser numbers
/// come from the ship class (<see cref="Flight.FlightTuning"/>, <see cref="Combat.WeaponTuning"/>) as on the rail.
/// </summary>
public sealed record DogfightTuning
{
    // ---- Arena -------------------------------------------------------------------------------------
    /// <summary>Horizontal radius of the arena around the origin.</summary>
    public float ArenaRadius { get; init; } = 700f;

    /// <summary>Lowest and highest altitudes over a planet (the ground is at y = 0).</summary>
    public float GroundFloor { get; init; } = 30f;

    public float GroundCeiling { get; init; } = 380f;

    /// <summary>Lowest and highest altitudes in space.</summary>
    public float SpaceFloor { get; init; } = -320f;

    public float SpaceCeiling { get; init; } = 320f;

    /// <summary>How far inside the edge the AI starts steering back in.</summary>
    public float EdgeMargin { get; init; } = 140f;

    // ---- Player flight -----------------------------------------------------------------------------
    /// <summary>Player speeds, replacing the rail cruise, boost and brake speeds.</summary>
    public float PlayerCruiseSpeed { get; init; } = 46f;

    public float PlayerBoostSpeed { get; init; } = 82f;

    public float PlayerBrakeSpeed { get; init; } = 24f;

    /// <summary>Heading change at full stick (radians per second).</summary>
    public float PlayerTurnRate { get; init; } = 1.55f;

    /// <summary>Pitch change at full stick (radians per second).</summary>
    public float PlayerPitchRate { get; init; } = 1.35f;

    /// <summary>Turn-rate multiplier while holding a bank button the way you're turning.</summary>
    public float BankTurnMultiplier { get; init; } = 1.5f;

    /// <summary>Turn from a bank button alone (no stick), as a fraction of full stick.</summary>
    public float BankAloneTurn { get; init; } = 0.55f;

    /// <summary>With the stick centred, the nose drifts back to level this fast (radians per second).</summary>
    public float PlayerAutoLevel { get; init; } = 0.5f;

    /// <summary>Steepest climb or dive.</summary>
    public float MaxPitch { get; init; } = 1.2f;

    /// <summary>Visual bank in a full-stick turn, and while holding a bank button.</summary>
    public float TurnBank { get; init; } = 0.75f;

    public float HoldBank { get; init; } = 1.4f;

    /// <summary>The player's hit sphere.</summary>
    public float PlayerRadius { get; init; } = 1.4f;

    /// <summary>Invulnerability after taking a hit (shorter than on the rail: there's more incoming).</summary>
    public float PlayerInvulnerableSeconds { get; init; } = 0.45f;

    /// <summary>The wreck blows up after this long in the air.</summary>
    public float PlayerCrashSeconds { get; init; } = 2.2f;

    /// <summary>Shield damage and the bounce from scraping the ground.</summary>
    public float GroundDamage { get; init; } = 10f;

    // ---- Edge turn-around --------------------------------------------------------------------------
    /// <summary>The shortest turn-around (control comes back once pointing inward after this).</summary>
    public float TurnAroundSeconds { get; init; } = 1.5f;

    /// <summary>The longest turn-around, pointing inward or not.</summary>
    public float TurnAroundMaxSeconds { get; init; } = 3.2f;

    /// <summary>Autopilot turn-rate multiplier during the turn-around.</summary>
    public float TurnAroundRateScale { get; init; } = 1.7f;

    // ---- AI fighters -------------------------------------------------------------------------------
    public float AiCruiseSpeed { get; init; } = 44f;

    public float AiBoostSpeed { get; init; } = 70f;

    public float AiBrakeSpeed { get; init; } = 26f;

    public float AiTurnRate { get; init; } = 1.2f;

    public float AiPitchRate { get; init; } = 1.05f;

    /// <summary>Hit sphere around an AI fighter (generous: they're small at range).</summary>
    public float FighterRadius { get; init; } = 1.8f;

    /// <summary>Health of a rival ace, in laser hits.</summary>
    public int AceHealth { get; init; } = 8;

    /// <summary>Hits a station drone takes.</summary>
    public int DroneHealth { get; init; } = 2;

    /// <summary>Dogfight hull points per point of run health (a wingmate at full run health has 4 × this).</summary>
    public int WingmateHullPerHealth { get; init; } = 3;

    /// <summary>How often an AI re-thinks its target.</summary>
    public float RetargetMin { get; init; } = 4f;

    public float RetargetMax { get; init; } = 7f;

    /// <summary>How many aces may hunt the player at once.</summary>
    public int MaxAcesOnPlayer { get; init; } = 2;

    /// <summary>Ace target scores are multiplied by this for the player, so they go for the lead more often.</summary>
    public float AcePlayerPreference { get; init; } = 0.55f;

    /// <summary>Within this range, something sitting behind and pointing at a fighter is "on its tail".</summary>
    public float TailRange { get; init; } = 120f;

    /// <summary>
    /// Seconds a squad wingmate is safe after a rival gets on its tail, before its hits start landing (gives the player
    /// time to help). Hits from rivals not on its tail are also ignored until then.
    /// </summary>
    public float ChaseGraceSeconds { get; init; } = 2.5f;

    /// <summary>Chance per second of breaking away while something sits on the AI's tail.</summary>
    public float EvadeChancePerSecond { get; init; } = 0.9f;

    public float EvadeMinSeconds { get; init; } = 1.2f;

    public float EvadeMaxSeconds { get; init; } = 2.2f;

    public float EvadeCooldown { get; init; } = 3.5f;

    /// <summary>Seconds before the AI opens fire after the fight starts (the opening head-on pass is just for show).</summary>
    public float HoldFireSeconds { get; init; } = 6.5f;

    /// <summary>How long the aces break away at the start before turning to fight.</summary>
    public float AceScrambleSeconds { get; init; } = 2.6f;

    // ---- AI guns -------------------------------------------------------------------------------------
    public float AceFireInterval { get; init; } = 0.3f;

    public float WingmateFireInterval { get; init; } = 0.42f;

    /// <summary>The AI fires when the target is this close...</summary>
    public float AiFireRange { get; init; } = 190f;

    /// <summary>...and within this angle of the nose.</summary>
    public float AiFireCone { get; init; } = 0.07f;

    /// <summary>Random spread on AI shots (radians).</summary>
    public float AiSpread { get; init; } = 0.025f;

    /// <summary>AI laser speed on top of the shooter's own.</summary>
    public float AiShotSpeed { get; init; } = 150f;

    public float AiShotLife { get; init; } = 1.5f;

    public float AiShotRadius { get; init; } = 0.6f;

    /// <summary>Shield damage to the player from a rival laser.</summary>
    public float RivalShotDamage { get; init; } = 7f;

    // ---- Player gun ----------------------------------------------------------------------------------
    /// <summary>Player lasers live a little longer than on the rail (targets are further away).</summary>
    public float PlayerLaserLife { get; init; } = 0.95f;

    /// <summary>Shots bend toward an ace within this angle of the nose...</summary>
    public float AimAssistCone { get; init; } = 0.14f;

    /// <summary>...by up to this much.</summary>
    public float AimAssistMax { get; init; } = 0.06f;

    /// <summary>Charge shots home on the ace nearest the nose within this angle.</summary>
    public float ChargeHomingCone { get; init; } = 0.45f;

    /// <summary>Charge-shot homing turn rate (radians per second).</summary>
    public float ChargeHomingRate { get; init; } = 2.2f;

    public int ChargeShotDamage { get; init; } = 4;

    // ---- Wrecks ---------------------------------------------------------------------------------------
    /// <summary>A downed AI fighter falls this long before it blows up (sooner if it reaches the floor).</summary>
    public float FallSeconds { get; init; } = 2.4f;

    public float FallGravity { get; init; } = 20f;
}
