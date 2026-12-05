using System.Numerics;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Enemies;

/// <summary>
/// Builds the Round 7 enemies from a wave: the stealth ship, missile tank, butterfly, missile asteroid, helicopter,
/// dinosaur and bomb tank. Ground enemies are stood on the ground under where the wave puts them.
/// </summary>
public static class Round7Enemies
{
    /// <summary>
    /// Builds member <paramref name="index"/> of <paramref name="wave"/> at <paramref name="position"/> (rail space) if
    /// the wave's kind is a Round 7 enemy; null otherwise.
    /// </summary>
    public static Enemy? Create(Wave wave, int index, Vector3 position, RailPath rail)
    {
        float ground = RailSpace.GroundY(rail, position.Z);
        return wave.Kind switch
        {
            EnemyKind.StealthShip => new StealthShip(position, seed: wave.Seed + (index * 101)),
            EnemyKind.MissileTank => new MissileTank(
                position with { Y = ground + MissileTank.CentreHeight },
                slotX: position.X,
                stationDistance: MissileTank.StationDistance + Math.Clamp(wave.AheadStep * index, -5f, 30f),
                firstLaunchDelay: 1.5f + (index * 0.7f)),
            EnemyKind.Butterfly => new Butterfly(position, phase: index * 1.3f),
            EnemyKind.MissileAsteroid => new MissileAsteroid(position, seed: wave.Seed + index, firstLaunchDelay: 1f + (index * 0.8f)),
            EnemyKind.Helicopter => new Helicopter(position, firstLungeDelay: Helicopter.HoverSeconds + (index * 1.5f)),
            EnemyKind.Dino => new Dino(position with { Y = ground + Dino.CentreHeight }, seed: wave.Seed + (index * 31)),
            EnemyKind.BombTank => new BombTank(position with { Y = ground + BombTank.CentreHeight }, phase: index * 0.9f),
            _ => null,
        };
    }
}
