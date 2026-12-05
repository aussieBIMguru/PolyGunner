using System.Numerics;

namespace PolyGunner.Game.Combat;

/// <summary>Things enemies drop.</summary>
public enum PickupKind
{
    /// <summary>Silver ring: partial shield refill.</summary>
    SmallShield,

    /// <summary>Gold ring: full shield refill.</summary>
    LargeShield,

    /// <summary>Blue crystal: one laser tier up.</summary>
    LaserUpgrade,

    /// <summary>Flashing red canister: one more smart bomb.</summary>
    Bomb,
}

/// <summary>A pickup hanging in rail space, waiting to be flown through.</summary>
/// <param name="Kind">What it gives.</param>
/// <param name="Position">Rail-space position. Pickups hold still in the world, so the player catches up.</param>
/// <param name="Age">Seconds since dropped (for spin and bob).</param>
public readonly record struct Pickup(PickupKind Kind, Vector3 Position, float Age = 0f);
