using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;

namespace PolyGunner.Game.Flight;

/// <summary>
/// Per-class flight and weapon tuning. The Interceptor is the baseline; the Corsair differs only a little:
/// quicker boost recharge, a little less shield, and a wider twin-laser spread.
/// </summary>
public static class ShipClasses
{
    /// <summary>Corsair boost recharge time, against the Interceptor's 2.4 s.</summary>
    public const float CorsairBoostRechargeSeconds = 2.0f;

    /// <summary>Corsair shield, against the Interceptor's 100.</summary>
    public const float CorsairMaxShield = 85f;

    /// <summary>Corsair wing-gun spacing, against the Interceptor's 1.3.</summary>
    public const float CorsairWingGunSpacing = 1.7f;

    /// <summary>Flight tuning for a class.</summary>
    public static FlightTuning Flight(ShipClass shipClass) => shipClass switch
    {
        ShipClass.Corsair => new FlightTuning { BoostRechargeSeconds = CorsairBoostRechargeSeconds, MaxShield = CorsairMaxShield },
        _ => new FlightTuning(),
    };

    /// <summary>Weapon tuning for a class.</summary>
    public static WeaponTuning Weapons(ShipClass shipClass) => shipClass switch
    {
        ShipClass.Corsair => new WeaponTuning { WingGunSpacing = CorsairWingGunSpacing },
        _ => new WeaponTuning(),
    };
}
