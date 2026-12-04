using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Audio;

/// <summary>How worried the shield siren is.</summary>
public enum AlarmLevel
{
    /// <summary>Three bars or more, or not flying.</summary>
    None,

    /// <summary>Two bars left: a steady two-tone warning.</summary>
    Low,

    /// <summary>Last bar: a faster, higher siren.</summary>
    Critical,
}

/// <summary>
/// The low-shield siren: repeats a warning while the shield is down to two bars, and a more urgent one,
/// twice as often, on the last bar. Silent while crashing or wrecked. Pure: sounds go to a <see cref="SoundQueue"/>.
/// </summary>
public sealed class ShieldAlarm
{
    /// <summary>Seconds between warnings on two bars.</summary>
    public const float LowInterval = 1.2f;

    /// <summary>Seconds between warnings on the last bar.</summary>
    public const float CriticalInterval = 0.55f;

    private float _timer;

    /// <summary>The current level (the HUD blinks to match).</summary>
    public AlarmLevel Level { get; private set; }

    /// <summary>The level for a ship's shield right now.</summary>
    public static AlarmLevel LevelFor(PlayerShip ship) => !ship.IsFlying
        ? AlarmLevel.None
        : ship.ShieldBarsLeft switch
        {
            1 => AlarmLevel.Critical,
            2 => AlarmLevel.Low,
            _ => AlarmLevel.None,
        };

    /// <summary>Advances the siren; queues a warning when one is due.</summary>
    public void Update(float deltaSeconds, PlayerShip ship, SoundQueue sounds)
    {
        AlarmLevel level = LevelFor(ship);
        if (level > Level)
        {
            _timer = 0f; // got worse: sound at once
        }

        Level = level;
        if (level == AlarmLevel.None)
        {
            _timer = 0f;
            return;
        }

        _timer -= deltaSeconds;
        if (_timer > 0f)
        {
            return;
        }

        sounds.Play(level == AlarmLevel.Critical ? Sfx.AlarmCritical : Sfx.AlarmLow);
        _timer = level == AlarmLevel.Critical ? CriticalInterval : LowInterval;
    }

    /// <summary>Quiet again (restart).</summary>
    public void Reset()
    {
        Level = AlarmLevel.None;
        _timer = 0f;
    }
}
