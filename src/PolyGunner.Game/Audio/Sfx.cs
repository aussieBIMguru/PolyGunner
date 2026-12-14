namespace PolyGunner.Game.Audio;

/// <summary>Every sound effect the game can request. Presets live in <see cref="GameSounds"/>.</summary>
public enum Sfx
{
    LaserSingle,
    LaserTwin,
    LaserPlasma,
    ChargeUp,
    ChargeReady,
    ChargeShot,
    EnemyShot,
    EnemyHit,
    ExplosionSmall,
    ExplosionLarge,
    PlayerHit,
    Bump,

    /// <summary>Flying into a building or other prop: a harsh metal crunch.</summary>
    Impact,
    Crash,

    // ---- Warnings ----------------------------------------------------------------------
    /// <summary>Low-shield siren, two bars left.</summary>
    AlarmLow,

    /// <summary>Low-shield siren, last bar: faster and higher.</summary>
    AlarmCritical,

    /// <summary>A chaser has got on the player's tail.</summary>
    TailAlert,

    /// <summary>A chaser is about to fire.</summary>
    TailLock,
    Deflect,
    BarrelRoll,
    Boost,
    Brake,
    BoostReady,
    ShieldPickup,
    LaserUpgrade,

    /// <summary>Flew through a checkpoint ring: a bright rising chime.</summary>
    RingPass,

    /// <summary>Entering a boss zone: a slow two-tone siren.</summary>
    BossWarning,

    /// <summary>Menu cursor move.</summary>
    MenuMove,

    /// <summary>Menu confirm.</summary>
    MenuSelect,

    // ---- Crew ----------------------------------------------------------------------------
    AllyLaser,
    AllyHit,
    CommsOpen,
    CommsClose,

    /// <summary>Garble-voice syllables, one per character. Played at varying pitch while a line types out.</summary>
    VoiceGrizz,
    VoiceLizzie,
    VoicePedro,
    VoiceMaive,
    VoiceSable,
    VoiceRook,
    VoiceBrock,
    VoiceRivet,
    VoiceHale,
    VoiceKragg,

    // ---- Heavy enemies and bosses ------------------------------------------------------------
    /// <summary>A plasma ball launched: a wet, warbling throb.</summary>
    PlasmaShot,

    /// <summary>A homing torpedo leaving its tube: a whoosh with a rising whine.</summary>
    MissileLaunch,

    /// <summary>A shot glancing off armour or a closed hatch.</summary>
    ShieldPing,

    /// <summary>A hatch or generator housing grinding open.</summary>
    HatchOpen,

    /// <summary>A heavy footstep or crate landing.</summary>
    Stomp,

    /// <summary>A big ship breaking up: a long rolling boom.</summary>
    BossExplosion,

    /// <summary>A katana slash tearing the air: a hissing swish with a ringing edge.</summary>
    Slash,

    // ---- Round 7 --------------------------------------------------------------------------------
    /// <summary>A blob of lava spat out: a thick gurgling hiss.</summary>
    LavaSpit,

    /// <summary>A lava plume erupting: a deep rumbling roar.</summary>
    LavaEruption,

    /// <summary>A smart bomb going off: a huge white-out boom.</summary>
    SmartBomb,

    /// <summary>A smart bomb picked up.</summary>
    BombPickup,

    /// <summary>A gate or door sliding open.</summary>
    DoorOpen,

    /// <summary>A heavy rotor thudding as a helicopter lunges.</summary>
    Rotor,

    /// <summary>A stealth ship phasing in or out: a shimmering sweep.</summary>
    Phase,

    /// <summary>A roar (the dinosaur, the Hydra).</summary>
    Roar,

    /// <summary>A heavy laser beam firing (the Ultra Tank's cones).</summary>
    BeamFire,

    /// <summary>Thunder after a lightning flash in a storm.</summary>
    Thunder,

    // ---- Ship computer voice (baked WAVs, see Audio/Voice) -----------------------------------
    VoiceTwinLasers,
    VoicePlasmaLasers,
    VoiceCriticalDamage,
    VoiceCheckpoint,
    VoiceBossApproaching,
}

/// <summary>A queued request to play a sound.</summary>
/// <param name="Sound">Which sound.</param>
/// <param name="Volume">Gain 0..1.</param>
/// <param name="Pitch">Playback rate (1 = normal).</param>
public readonly record struct SoundRequest(Sfx Sound, float Volume = 1f, float Pitch = 1f);

/// <summary>
/// Sounds requested by the simulation this step. Keeps gameplay code free of audio devices
/// (and lets tests check that the right sounds were asked for); the scene drains it into a <see cref="SoundBoard"/>.
/// </summary>
public sealed class SoundQueue
{
    private readonly List<SoundRequest> _requests = [];

    /// <summary>Requests waiting to be played.</summary>
    public IReadOnlyList<SoundRequest> Requests => _requests;

    /// <summary>Queues a sound.</summary>
    public void Play(Sfx sound, float volume = 1f, float pitch = 1f) => _requests.Add(new SoundRequest(sound, volume, pitch));

    /// <summary>True if <paramref name="sound"/> is queued.</summary>
    public bool Contains(Sfx sound) => _requests.Any(r => r.Sound == sound);

    /// <summary>Empties the queue.</summary>
    public void Clear() => _requests.Clear();
}
