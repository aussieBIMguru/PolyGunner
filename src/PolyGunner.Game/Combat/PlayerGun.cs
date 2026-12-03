namespace PolyGunner.Game.Combat;

/// <summary>What the gun did this step. Several can happen at once.</summary>
[Flags]
public enum GunActions
{
    None = 0,

    /// <summary>Fire a laser volley at the current tier.</summary>
    Laser = 1,

    /// <summary>Release a charged shot.</summary>
    ChargeShot = 2,

    /// <summary>Charging just began (for the charge-up sound).</summary>
    ChargeStarted = 4,

    /// <summary>The charge just became full.</summary>
    ChargeReady = 8,

    /// <summary>Fire was released while charging but before full: the charge fizzles.</summary>
    ChargeCancelled = 16,
}

/// <summary>
/// Fire-button logic: tap to shoot (a tap during the cooldown is buffered), hold to charge,
/// release when full for a charge shot. Pure timing; <see cref="CombatWorld"/> spawns the bolts.
/// </summary>
public sealed class PlayerGun
{
    private float _cooldown;
    private float _holdTime;
    private bool _wasHeld;
    private bool _queuedShot;

    /// <summary>Creates a gun with the given tuning.</summary>
    public PlayerGun(WeaponTuning tuning)
    {
        Tuning = tuning;
    }

    public WeaponTuning Tuning { get; }

    /// <summary>Charge level 0..1 (0 when not charging).</summary>
    public float Charge { get; private set; }

    /// <summary>True while fire is held long enough to be charging.</summary>
    public bool IsCharging => Charge > 0f;

    /// <summary>True when a release would fire a charge shot.</summary>
    public bool IsCharged => Charge >= 1f;

    /// <summary>Advances one step.</summary>
    /// <param name="deltaSeconds">Step length.</param>
    /// <param name="fireHeld">Whether fire is held this step.</param>
    public GunActions Update(float deltaSeconds, bool fireHeld)
    {
        GunActions actions = GunActions.None;
        bool pressed = fireHeld && !_wasHeld;
        bool released = !fireHeld && _wasHeld;
        _wasHeld = fireHeld;

        _cooldown = MathF.Max(0f, _cooldown - deltaSeconds);

        if (pressed)
        {
            _queuedShot = true;
            _holdTime = 0f;
        }

        if (fireHeld)
        {
            _holdTime += deltaSeconds;
            if (_holdTime > Tuning.ChargeDelay)
            {
                bool wasCharging = IsCharging;
                bool wasCharged = IsCharged;
                Charge = MathF.Min(1f, (_holdTime - Tuning.ChargeDelay) / Tuning.ChargeTime);

                if (!wasCharging)
                {
                    actions |= GunActions.ChargeStarted;
                }

                if (!wasCharged && IsCharged)
                {
                    actions |= GunActions.ChargeReady;
                }
            }
        }
        else if (released)
        {
            if (IsCharged)
            {
                actions |= GunActions.ChargeShot;
            }
            else if (IsCharging)
            {
                actions |= GunActions.ChargeCancelled;
            }

            Charge = 0f;
            _holdTime = 0f;
        }

        if (_queuedShot && _cooldown <= 0f)
        {
            actions |= GunActions.Laser;
            _queuedShot = false;
            _cooldown = Tuning.FireInterval;
        }

        return actions;
    }

    /// <summary>Clears all timers and charge (restart or respawn).</summary>
    public void Reset()
    {
        _cooldown = 0f;
        _holdTime = 0f;
        _wasHeld = false;
        _queuedShot = false;
        Charge = 0f;
    }
}
