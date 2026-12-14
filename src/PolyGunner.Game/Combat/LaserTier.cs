namespace PolyGunner.Game.Combat;

/// <summary>Laser power levels, in upgrade order.</summary>
public enum LaserTier
{
    /// <summary>One bolt from the nose.</summary>
    Single,

    /// <summary>Two bolts from the wingtips.</summary>
    Twin,

    /// <summary>Two fat blue bolts that hit twice as hard.</summary>
    Plasma,
}

/// <summary>Helpers for stepping through <see cref="LaserTier"/>.</summary>
public static class LaserTierExtensions
{
    /// <summary>The next tier up, capped at <see cref="LaserTier.Plasma"/>.</summary>
    public static LaserTier Upgraded(this LaserTier tier) => tier == LaserTier.Plasma ? LaserTier.Plasma : tier + 1;

    /// <summary>The next tier down, floored at <see cref="LaserTier.Single"/>.</summary>
    public static LaserTier Downgraded(this LaserTier tier) => tier == LaserTier.Single ? LaserTier.Single : tier - 1;

    /// <summary>HUD label.</summary>
    public static string Label(this LaserTier tier) => tier switch
    {
        LaserTier.Twin => "TWIN",
        LaserTier.Plasma => "PLASMA",
        _ => "SINGLE",
    };
}
