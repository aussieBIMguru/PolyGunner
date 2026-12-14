using System.Numerics;

namespace PolyGunner.Game.Dogfight;

/// <summary>What kind of bolt a dogfight shot is (how it's drawn and sounds).</summary>
public enum DogfightShotKind
{
    /// <summary>The player's laser.</summary>
    Laser,

    /// <summary>The player's Plasma laser: fatter, blue, double damage.</summary>
    PlasmaLaser,

    /// <summary>The player's charge shot: a big ball that homes on an ace.</summary>
    ChargeShot,

    /// <summary>A wingmate's laser.</summary>
    AllyLaser,

    /// <summary>A rival ace's laser.</summary>
    RivalLaser,
}

/// <summary>A bolt in flight, in world space. Hits fighters on the other side of <see cref="Side"/>.</summary>
public struct DogfightShot
{
    public Vector3 Position;
    public Vector3 Velocity;
    public DogfightShotKind Kind;

    /// <summary>The side that fired it.</summary>
    public FighterSide Side;

    /// <summary>Who fired it (kill credit).</summary>
    public Fighter Owner;

    public float Damage;
    public float Radius;
    public float Age;
    public float Life;
}

/// <summary>Something that happened in a dogfight step (the comms and the scene react to these).</summary>
public enum DogfightEventKind
{
    /// <summary><see cref="DogfightEvent.Subject"/> was hit by <see cref="DogfightEvent.Other"/> and is still flying.</summary>
    Hit,

    /// <summary><see cref="DogfightEvent.Subject"/> was shot down by <see cref="DogfightEvent.Other"/> and is falling.</summary>
    Downed,

    /// <summary><see cref="DogfightEvent.Subject"/>'s wreck blew up.</summary>
    Destroyed,

    /// <summary>The player reached the edge: the turn-around autopilot has taken over.</summary>
    TurnAroundStarted,

    /// <summary>The turn-around is over: the player has control again.</summary>
    TurnAroundEnded,

    /// <summary>A barrel roll knocked away a rival shot.</summary>
    Deflected,

    /// <summary>The player is back in the fight after a crash.</summary>
    Respawned,

    /// <summary>One of the station's guns was knocked out (Subject: the player, Other: who did it).</summary>
    VentDown,

    /// <summary>An ace has joined the fight from the station (Subject: the ace).</summary>
    AceJoined,

    /// <summary>The station launched a wave of drones.</summary>
    DronesLaunched,

    /// <summary>The station's tractor beam has locked onto the player: boost away!</summary>
    TractorLocked,

    /// <summary>The player boosted out of the tractor beam.</summary>
    TractorBroken,

    /// <summary>The tractor beam slammed the player into the station.</summary>
    TractorSlammed,

    /// <summary>The station's last gun is down: the fight is won.</summary>
    StationDown,
}

/// <summary>One dogfight event.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Subject">Who it happened to.</param>
/// <param name="Other">Who did it, if anyone.</param>
public readonly record struct DogfightEvent(DogfightEventKind Kind, Fighter Subject, Fighter? Other = null);
