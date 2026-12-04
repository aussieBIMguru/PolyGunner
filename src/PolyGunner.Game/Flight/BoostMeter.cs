namespace PolyGunner.Game.Flight;

/// <summary>What the boost meter is letting the ship do this step.</summary>
public enum BoostMode
{
    Cruise,
    Boost,
    Brake,
}

/// <summary>
/// Shared boost/brake meter. It can only be used from full; once you let go or it runs dry,
/// it must recharge completely before the next use. That stops boost being feathered forever.
/// </summary>
public sealed class BoostMeter
{
    private enum State
    {
        Ready,
        Active,
        Recharging,
    }

    private State _state = State.Ready;

    /// <summary>Seconds of continuous boost/brake from a full meter.</summary>
    public float DurationSeconds { get; init; } = 1.6f;

    /// <summary>Seconds to refill from empty.</summary>
    public float RechargeSeconds { get; init; } = 2.4f;

    /// <summary>Meter level, 0..1.</summary>
    public float Value { get; private set; } = 1f;

    /// <summary>True while refilling (cannot be used).</summary>
    public bool IsRecharging => _state == State.Recharging;

    /// <summary>Advances the meter and returns the effective mode for this step.</summary>
    /// <param name="deltaSeconds">Step length.</param>
    /// <param name="boostHeld">Boost input held.</param>
    /// <param name="brakeHeld">Brake input held. Holding both cancels out.</param>
    public BoostMode Update(float deltaSeconds, bool boostHeld, bool brakeHeld)
    {
        BoostMode request = (boostHeld, brakeHeld) switch
        {
            (true, false) => BoostMode.Boost,
            (false, true) => BoostMode.Brake,
            _ => BoostMode.Cruise,
        };

        switch (_state)
        {
            case State.Ready when request != BoostMode.Cruise:
            case State.Active when request != BoostMode.Cruise:
                _state = State.Active;
                Value -= deltaSeconds / DurationSeconds;
                if (Value <= 0f)
                {
                    Value = 0f;
                    _state = State.Recharging;
                    return BoostMode.Cruise;
                }

                return request;

            case State.Active:
                // Released mid-use: must refill before the next go.
                _state = State.Recharging;
                return BoostMode.Cruise;

            case State.Recharging:
                Value += deltaSeconds / RechargeSeconds;
                if (Value >= 1f)
                {
                    Value = 1f;
                    _state = State.Ready;
                }

                return BoostMode.Cruise;

            default:
                return BoostMode.Cruise;
        }
    }

    /// <summary>Refills instantly (checkpoint respawn, debug).</summary>
    public void Reset()
    {
        Value = 1f;
        _state = State.Ready;
    }
}
