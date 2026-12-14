using System.Numerics;
using PolyGunner.Game.Combat;

namespace PolyGunner.Game.Flight;

/// <summary>Whether the ship is under control, going down, or a wreck waiting to respawn.</summary>
public enum ShipState
{
    Flying,

    /// <summary>Shield gone: tumbling down and bouncing along the ground.</summary>
    Crashing,

    /// <summary>Blown up; respawns after <see cref="FlightTuning.RespawnDelay"/>.</summary>
    Wrecked,
}

/// <summary>One-step events the scene reacts to (sounds, debris, comms). Cleared at the start of each update.</summary>
[Flags]
public enum ShipEvents
{
    None = 0,

    /// <summary>The shield ran out and the crash began.</summary>
    Crashed = 1,

    /// <summary>The falling wreck hit the ground and bounced.</summary>
    Bounced = 2,

    /// <summary>The wreck blew up.</summary>
    Exploded = 4,

    /// <summary>Back in control after a crash.</summary>
    Respawned = 8,
}

/// <summary>
/// The player's fighter: rail progress, screen-box movement, attitude, boost, barrel roll and shield.
/// Pure simulation - no rendering or input devices - so it can be unit tested.
/// </summary>
/// <remarks>
/// Position is split into <see cref="RailDistance"/> (how far along the level) and <see cref="Offset"/>
/// (where in the screen box, x right / y up relative to the rail).
/// </remarks>
public sealed class PlayerShip
{
    /// <summary>Creates a ship at the start of the rail.</summary>
    public PlayerShip(FlightTuning? tuning = null)
    {
        Tuning = tuning ?? new FlightTuning();
        Shield = Tuning.MaxShield;
        Speed = Tuning.CruiseSpeed;
        Boost = new BoostMeter { RechargeSeconds = Tuning.BoostRechargeSeconds };
    }

    public FlightTuning Tuning { get; }

    public BoostMeter Boost { get; }

    public BarrelRoll BarrelRoll { get; } = new();

    /// <summary>Distance travelled along the rail.</summary>
    public float RailDistance { get; set; }

    /// <summary>Current forward speed along the rail (units per second).</summary>
    public float Speed { get; private set; }

    /// <summary>What boost/brake is doing this step.</summary>
    public BoostMode BoostMode { get; private set; }

    /// <summary>Position in the screen box relative to the rail.</summary>
    public Vector2 Offset { get; set; }

    /// <summary>Velocity in the screen box.</summary>
    public Vector2 Velocity { get; private set; }

    /// <summary>Bank roll from movement / held bank, excluding the barrel roll (radians, right = negative).</summary>
    public float BankRoll { get; private set; }

    /// <summary>Total visual roll including any barrel roll and crash tumble.</summary>
    public float Roll => BankRoll + BarrelRoll.Angle + CrashSpin;

    /// <summary>Extra roll from tumbling during a crash.</summary>
    public float CrashSpin { get; private set; }

    /// <summary>Flying, crashing or wrecked.</summary>
    public ShipState State { get; private set; }

    /// <summary>True while the player has control (and can shoot and be hit).</summary>
    public bool IsFlying => State == ShipState.Flying;

    /// <summary>Seconds into the current crash or wreck phase.</summary>
    public float CrashTime { get; private set; }

    /// <summary>Ground bounces so far in the current crash.</summary>
    public int CrashBouncesDone { get; private set; }

    /// <summary>
    /// What happened during the last step (crash, bounce, explosion, respawn). Cleared when <see cref="Update"/>
    /// starts, so a crash from a hit after the update (combat, collisions) shows up for the rest of that step.
    /// </summary>
    public ShipEvents Events { get; private set; }

    public float Pitch { get; private set; }

    public float Yaw { get; private set; }

    /// <summary>
    /// How far the nose is turned past the box (-1..1 each way): builds while the ship is held against an edge and
    /// still pushed outward, and lets go when it isn't. Adds to <see cref="Pitch"/> and <see cref="Yaw"/>, and so to the aim.
    /// </summary>
    public Vector2 EdgeAim { get; private set; }

    /// <summary>-1 holding bank left, +1 holding bank right, 0 neither.</summary>
    public int BankHold { get; private set; }

    public float Shield { get; private set; }

    /// <summary>Shield as 0..1.</summary>
    public float ShieldFraction => Shield / Tuning.MaxShield;

    /// <summary>Bars of shield left, counting a part-full bar (0 only when the shield is gone).</summary>
    public int ShieldBarsLeft
    {
        get
        {
            if (Shield <= 0f)
            {
                return 0;
            }

            float perBar = Tuning.MaxShield / Tuning.ShieldBars;
            return Math.Clamp((int)MathF.Ceiling((Shield / perBar) - 1e-3f), 1, Tuning.ShieldBars);
        }
    }

    /// <summary>Remaining post-hit invulnerability time.</summary>
    public float InvulnerableTime { get; private set; }

    public bool IsInvulnerable => InvulnerableTime > 0f;

    /// <summary>Times the shield has hit zero. Lives and checkpoints arrive in M3; for now the ship respawns in place.</summary>
    public int Crashes { get; private set; }

    /// <summary>Current laser power. Raised by pickups, lowered by one on each crash.</summary>
    public LaserTier LaserTier { get; set; } = LaserTier.Single;

    /// <summary>Debug: take knockback but no damage.</summary>
    public bool GodMode { get; set; }

    /// <summary>
    /// True once the mission is won: nothing touches the ship at all (no damage, no knockback, no crash), so nothing
    /// can spoil the closing scenes.
    /// </summary>
    public bool IsUntouchable { get; set; }

    /// <summary>When true, a wreck stays wrecked instead of respawning (out of lives).</summary>
    public bool HoldRespawn { get; set; }

    /// <summary>Moves the ship to <paramref name="distance"/> along the rail (a checkpoint restart).</summary>
    public void PlaceAt(float distance)
    {
        RailDistance = distance;
        Offset = new Vector2(0f, 2f);
        Velocity = Vector2.Zero;
        EdgeAim = Vector2.Zero;
        Speed = Tuning.CruiseSpeed;
        Boost.Reset();
    }

    /// <summary>True while the barrel roll's deflect window is open.</summary>
    public bool IsDeflecting => BarrelRoll.IsRolling;

    /// <summary>Advances one fixed step.</summary>
    /// <param name="deltaSeconds">Step length.</param>
    /// <param name="controls">Player input (ignored while crashing).</param>
    /// <param name="groundY">
    /// Box-space height of the ground under the ship (see <c>RailSpace.GroundY</c>), so a crashing ship
    /// can bounce on it. Without one the wreck simply explodes after <see cref="FlightTuning.CrashMaxSeconds"/>.
    /// </param>
    public void Update(float deltaSeconds, in FlightControls controls, float groundY = float.NegativeInfinity)
    {
        Events = ShipEvents.None;

        if (State != ShipState.Flying)
        {
            UpdateCrash(deltaSeconds, groundY);
            return;
        }

        FlightTuning t = Tuning;

        // ---- Speed along the rail ---------------------------------------------------
        BoostMode = Boost.Update(deltaSeconds, controls.Boost, controls.Brake);
        float targetSpeed = BoostMode switch
        {
            BoostMode.Boost => t.BoostSpeed,
            BoostMode.Brake => t.BrakeSpeed,
            _ => t.CruiseSpeed,
        };
        Speed += (targetSpeed - Speed) * Ease(t.SpeedResponse, deltaSeconds);
        RailDistance += Speed * deltaSeconds;

        // ---- Bank and barrel roll ---------------------------------------------------
        BankHold = (controls.BankLeftHeld, controls.BankRightHeld) switch
        {
            (true, false) => -1,
            (false, true) => 1,
            _ => 0,
        };
        BarrelRoll.Update(deltaSeconds, controls.BankLeftPressed, controls.BankRightPressed);

        // ---- Screen-box movement ----------------------------------------------------
        Vector2 targetVelocity = controls.Move * t.MaxLateralSpeed;
        if (BankHold != 0 && MathF.Sign(controls.Move.X) == BankHold)
        {
            targetVelocity.X *= t.BankTurnMultiplier;
        }

        Velocity += (targetVelocity - Velocity) * Ease(t.LateralResponse, deltaSeconds);
        Offset += Velocity * deltaSeconds;
        ClampToBox();

        // ---- Attitude (visual only) -------------------------------------------------
        float lateral = Velocity.X / t.MaxLateralSpeed;
        float vertical = Velocity.Y / t.MaxLateralSpeed;
        float targetRoll = BankHold != 0 ? -BankHold * t.BankHoldRoll : -lateral * t.MaxMoveRoll;
        float attitudeEase = Ease(t.AttitudeResponse, deltaSeconds);

        // Held against an edge and pushing on: keep turning the nose that way (velocity is zero there).
        var edgeTarget = new Vector2(
            (Offset.X >= t.BoxMax.X - 0.01f && controls.Move.X > 0f) || (Offset.X <= t.BoxMin.X + 0.01f && controls.Move.X < 0f) ? Math.Clamp(controls.Move.X, -1f, 1f) : 0f,
            (Offset.Y >= t.BoxMax.Y - 0.01f && controls.Move.Y > 0f) || (Offset.Y <= t.BoxMin.Y + 0.01f && controls.Move.Y < 0f) ? Math.Clamp(controls.Move.Y, -1f, 1f) : 0f);
        EdgeAim += (edgeTarget - EdgeAim) * Ease(t.EdgeAimResponse, deltaSeconds);

        BankRoll += (targetRoll - BankRoll) * attitudeEase;
        Pitch += ((Math.Clamp(vertical, -1f, 1f) * t.MaxPitch) + (EdgeAim.Y * (t.MaxPitch + t.EdgeAimPitch)) - Pitch) * attitudeEase;
        Yaw += ((-Math.Clamp(lateral, -1f, 1f) * t.MaxYaw) - (EdgeAim.X * (t.MaxYaw + t.EdgeAimYaw)) - Yaw) * attitudeEase;

        if (InvulnerableTime > 0f)
        {
            InvulnerableTime = MathF.Max(0f, InvulnerableTime - deltaSeconds);
        }
    }

    /// <summary>
    /// Applies a collision: pushes the ship out along <paramref name="pushDirection"/> (box space),
    /// kicks its velocity, and takes damage unless invulnerable.
    /// </summary>
    /// <param name="pushDirection">Unit-ish direction in box space to shove the ship.</param>
    /// <param name="pushDistance">How far to move it immediately (penetration correction).</param>
    /// <param name="damage">Shield damage if not invulnerable.</param>
    /// <returns>True if damage was taken (for screen flash / shake).</returns>
    public bool ApplyHit(Vector2 pushDirection, float pushDistance, float damage)
    {
        if (State != ShipState.Flying || IsUntouchable)
        {
            return false;
        }

        if (pushDirection.LengthSquared() > 1e-6f)
        {
            pushDirection = Vector2.Normalize(pushDirection);
            Offset += pushDirection * pushDistance;
            Velocity = pushDirection * Tuning.KnockbackSpeed;
            ClampToBox();
        }

        if (IsInvulnerable)
        {
            return false;
        }

        InvulnerableTime = Tuning.InvulnerableSeconds;

        if (!GodMode)
        {
            Shield -= damage;
            if (Shield <= 0f)
            {
                BeginCrash(pushDirection);
            }
        }

        return true;
    }

    /// <summary>
    /// Drags the ship through the screen box by <paramref name="displacement"/> (a black hole's pull), kept inside the
    /// box. Does nothing unless the ship is flying and can be touched.
    /// </summary>
    public void Nudge(Vector2 displacement)
    {
        if (State != ShipState.Flying || IsUntouchable)
        {
            return;
        }

        Offset += displacement;
        ClampToBox();
    }

    /// <summary>Debug: takes the shield straight to zero and starts the crash.</summary>
    public void ForceCrash()
    {
        if (State == ShipState.Flying && !IsUntouchable)
        {
            BeginCrash(Vector2.Zero);
        }
    }

    /// <summary>
    /// Pulls a crashing or wrecked ship straight back into level flight where it is, with a full shield (the mission
    /// was won while it was going down). Does nothing to a ship that's flying.
    /// </summary>
    /// <returns>True if the ship was down and has been recovered.</returns>
    public bool Recover()
    {
        if (State == ShipState.Flying)
        {
            return false;
        }

        Respawn();
        Offset = new Vector2(Math.Clamp(Offset.X, Tuning.BoxMin.X, Tuning.BoxMax.X), 2f);
        Speed = Tuning.CruiseSpeed;
        HoldRespawn = false;
        Events &= ~ShipEvents.Respawned;
        return true;
    }

    /// <summary>Restores shield from a pickup, up to the maximum.</summary>
    public void RestoreShield(float amount) => Shield = MathF.Min(Tuning.MaxShield, Shield + amount);

    /// <summary>Raises the laser one tier (no effect at the top tier).</summary>
    public void UpgradeLaser() => LaserTier = LaserTier.Upgraded();

    /// <summary>Moves the ship back to the start of the rail with full meters.</summary>
    public void ResetToStart()
    {
        RailDistance = 0f;
        Offset = Vector2.Zero;
        Velocity = Vector2.Zero;
        EdgeAim = Vector2.Zero;
        Speed = Tuning.CruiseSpeed;
        Boost.Reset();
        State = ShipState.Flying;
        Shield = Tuning.MaxShield;
        CrashSpin = 0f;
        CrashTime = 0f;
        CrashBouncesDone = 0;
        Events = ShipEvents.None;
    }

    // ---- Crash sequence ---------------------------------------------------------------------

    /// <summary>
    /// The shield has given out: count the crash, lose a laser tier and hand control to gravity.
    /// The ship pops up, tumbles down, bounces along the ground and then explodes (see <see cref="UpdateCrash"/>).
    /// </summary>
    private void BeginCrash(Vector2 push)
    {
        Crashes++;
        LaserTier = LaserTier.Downgraded();
        Shield = 0f;
        State = ShipState.Crashing;
        CrashTime = 0f;
        CrashBouncesDone = 0;
        InvulnerableTime = 0f;
        BoostMode = BoostMode.Cruise;

        // Drift away from whatever hit us (or keep the current sideways drift), and pop up a little.
        float sideways = MathF.Abs(push.X) > 0.1f ? MathF.Sign(push.X) * 4f : Velocity.X * 0.5f;
        Velocity = new Vector2(sideways, Tuning.CrashPopSpeed);
        Events |= ShipEvents.Crashed;
    }

    private void UpdateCrash(float deltaSeconds, float groundY)
    {
        FlightTuning t = Tuning;
        CrashTime += deltaSeconds;

        // Keep sliding along the rail, slower; let any barrel roll in progress finish.
        Speed += ((t.CruiseSpeed * t.CrashSpeedFactor) - Speed) * Ease(t.SpeedResponse, deltaSeconds);
        RailDistance += Speed * deltaSeconds;
        BarrelRoll.Update(deltaSeconds, false, false);

        if (State == ShipState.Wrecked)
        {
            if (CrashTime >= t.RespawnDelay && !HoldRespawn)
            {
                Respawn();
            }

            return;
        }

        // Falling: gravity, a little sideways drag, a nose-down tumble.
        Velocity = new Vector2(Velocity.X * MathF.Exp(-0.8f * deltaSeconds), Velocity.Y - (t.CrashGravity * deltaSeconds));
        Offset += Velocity * deltaSeconds;
        Offset = Offset with { X = Math.Clamp(Offset.X, t.BoxMin.X, t.BoxMax.X) };

        float spinDirection = Velocity.X < 0f ? 1f : -1f;
        CrashSpin += spinDirection * t.CrashSpinRate * deltaSeconds;
        Pitch += (-0.45f - Pitch) * Ease(4f, deltaSeconds);
        Yaw += (0f - Yaw) * Ease(4f, deltaSeconds);

        float bottom = Offset.Y - t.CollisionRadius;
        if (bottom < groundY)
        {
            Offset = Offset with { Y = groundY + t.CollisionRadius };

            if (CrashBouncesDone < t.CrashBounces && Velocity.Y < -3f)
            {
                CrashBouncesDone++;
                Velocity = new Vector2(Velocity.X, -Velocity.Y * t.CrashBounciness);
                Pitch = 0.3f; // nose kicks up off the ground
                Events |= ShipEvents.Bounced;
            }
            else
            {
                Explode();
            }
        }
        else if (CrashTime >= t.CrashMaxSeconds)
        {
            Explode();
        }
    }

    private void Explode()
    {
        State = ShipState.Wrecked;
        CrashTime = 0f;
        Velocity = Vector2.Zero;
        Events |= ShipEvents.Exploded;
    }

    /// <summary>Back in control in the middle of the box, with a full shield and a moment of invulnerability.</summary>
    private void Respawn()
    {
        State = ShipState.Flying;
        CrashTime = 0f;
        CrashSpin = 0f;
        CrashBouncesDone = 0;
        Offset = new Vector2(0f, 2f);
        Velocity = Vector2.Zero;
        BankRoll = 0f;
        Pitch = 0f;
        Yaw = 0f;
        EdgeAim = Vector2.Zero;
        Shield = Tuning.MaxShield;
        InvulnerableTime = Tuning.RespawnInvulnerableSeconds;
        Events |= ShipEvents.Respawned;
    }

    private void ClampToBox()
    {
        Vector2 clamped = Vector2.Clamp(Offset, Tuning.BoxMin, Tuning.BoxMax);
        Vector2 velocity = Velocity;

        // Kill velocity into the walls so you don't "stick" and then lurch away.
        if (clamped.X != Offset.X) velocity.X = 0f;
        if (clamped.Y != Offset.Y) velocity.Y = 0f;

        Offset = clamped;
        Velocity = velocity;
    }

    /// <summary>Frame-rate independent exponential ease factor.</summary>
    private static float Ease(float rate, float deltaSeconds) => 1f - MathF.Exp(-rate * deltaSeconds);
}
