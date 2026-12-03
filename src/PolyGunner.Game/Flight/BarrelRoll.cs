namespace PolyGunner.Game.Flight;

/// <summary>
/// Double-tap a bank button to barrel roll. While rolling the ship deflects enemy shots
/// (used from M2 onward). Direction: -1 = roll left, +1 = roll right.
/// </summary>
public sealed class BarrelRoll
{
    private float _time;
    private float _lastLeftTap = float.NegativeInfinity;
    private float _lastRightTap = float.NegativeInfinity;
    private float _elapsed;
    private float _cooldown;

    /// <summary>Max gap between taps to count as a double-tap.</summary>
    public float DoubleTapWindow { get; init; } = 0.25f;

    /// <summary>Length of one full roll (and the deflect window).</summary>
    public float DurationSeconds { get; init; } = 0.45f;

    /// <summary>Pause after a roll before another can start.</summary>
    public float CooldownSeconds { get; init; } = 0.15f;

    /// <summary>-1 rolling left, +1 rolling right, 0 not rolling.</summary>
    public int Direction { get; private set; }

    /// <summary>True during a roll. This is the shot-deflect window.</summary>
    public bool IsRolling => Direction != 0;

    /// <summary>
    /// Extra roll angle in radians to add to the ship's attitude.
    /// Uses the System.Numerics convention where rolling right is negative.
    /// </summary>
    public float Angle => IsRolling ? -Direction * MathF.Tau * Ease(_elapsed / DurationSeconds) : 0f;

    /// <summary>Advances timers and starts a roll on a double-tap.</summary>
    public void Update(float deltaSeconds, bool leftPressed, bool rightPressed)
    {
        _time += deltaSeconds;

        if (IsRolling)
        {
            _elapsed += deltaSeconds;
            if (_elapsed >= DurationSeconds)
            {
                Direction = 0;
                _elapsed = 0f;
                _cooldown = CooldownSeconds;
            }
        }
        else if (_cooldown > 0f)
        {
            _cooldown -= deltaSeconds;
        }

        if (leftPressed)
        {
            _lastLeftTap = RegisterTap(_lastLeftTap, -1);
        }

        if (rightPressed)
        {
            _lastRightTap = RegisterTap(_lastRightTap, 1);
        }
    }

    /// <summary>Starts a roll immediately if one isn't already running (debug / scripted).</summary>
    public bool TryStart(int direction)
    {
        if (IsRolling || _cooldown > 0f || direction == 0)
        {
            return false;
        }

        Direction = Math.Sign(direction);
        _elapsed = 0f;
        return true;
    }

    private float RegisterTap(float lastTap, int direction)
    {
        bool isDoubleTap = _time - lastTap <= DoubleTapWindow;
        if (isDoubleTap && TryStart(direction))
        {
            // Consume both taps so a triple-tap doesn't chain a second roll.
            return float.NegativeInfinity;
        }

        return _time;
    }

    /// <summary>Fast start, soft finish - reads as a snappy flick.</summary>
    private static float Ease(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float inverse = 1f - t;
        return 1f - (inverse * inverse);
    }
}
