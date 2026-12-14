using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Enemies;

/// <summary>Enemy types from the brief.</summary>
public enum EnemyKind
{
    /// <summary>Formation fodder that flies across the screen.</summary>
    Dart,

    /// <summary>Sine-wave strafer with one aimed shot.</summary>
    Weaver,

    /// <summary>Ground gun that tracks the player.</summary>
    Turret,

    /// <summary>Head-on spinner that bursts into a radial spread.</summary>
    Spinner,

    /// <summary>Tough mid-size ship with 3-shot bursts.</summary>
    Gunship,

    /// <summary>Enemy fighter in crew events: flees a wingmate, or chases one. Steered by the squadron.</summary>
    Bandit,

    /// <summary>Fighter that sits on the player's tail and shoots from behind. Brake to make it overshoot.</summary>
    Chaser,

    /// <summary>Plain target for tests and debugging.</summary>
    Dummy,

    /// <summary>Stationary octagonal pod that lobs plasma balls as the player closes. Takes a few hits.</summary>
    PlasmaBaller,

    /// <summary>Ground launcher that fires slow homing torpedoes (ahead of the player, and once from behind).</summary>
    MissileLauncher,

    /// <summary>Three-part ship that holds station ahead and splits into three shards when destroyed.</summary>
    Splitter,

    /// <summary>Large walker that crosses the screen dropping crates that become obstacles.</summary>
    Robot,

    /// <summary>Follows the player's lane ahead; its wreck lunges at the player when it's shot down.</summary>
    Kamikaze,

    /// <summary>Floating mine that blasts a ring of plasma when the player gets close.</summary>
    PlasmaBomb,

    /// <summary>Bird-like ship that flaps about the screen and brakes in front of the player to be rammed.</summary>
    Phoenix,

    /// <summary>A procedurally built capital ship with turrets, launchers and windows (armadas).</summary>
    CapitalShip,

    // ---- Spawned by other enemies, never placed -------------------------------------------------------

    /// <summary>A homing torpedo (shoot it down or dodge it).</summary>
    Missile,

    /// <summary>One of a splitter's three pieces.</summary>
    SplitterShard,

    /// <summary>A crate dropped by a robot: an obstacle once it lands.</summary>
    Crate,

    /// <summary>A shot-down kamikaze's burning wreck, lunging at the player.</summary>
    KamikazeWreck,

    /// <summary>A capital ship's lit window: shoot them all out to sink the ship.</summary>
    Window,

    /// <summary>A gun turret mounted on a capital ship or a boss.</summary>
    MountedTurret,

    /// <summary>A missile launcher mounted on a capital ship.</summary>
    MountedLauncher,

    /// <summary>The Pirate Station's central hull.</summary>
    BossCore,

    /// <summary>One of the Pirate Station's generator boxes (opens to show its weak point).</summary>
    BossGenerator,

    /// <summary>The Pirate Station's hangar dock (opens to launch fighters).</summary>
    BossHangar,

    /// <summary>A broken-off chunk of a big ship, falling away.</summary>
    Wreckage,

    // ---- Bosses and their pieces (added after the first boss, so saved files keep their numbers) ----

    /// <summary>The Training Bot boss: a running, flying target robot.</summary>
    TrainingBot,

    /// <summary>A hurdle the Training Bot drops: a low barrier across part of the path.</summary>
    BotHurdle,

    /// <summary>The Asteroid Harvester's diamond hull and processing core.</summary>
    Harvester,

    /// <summary>One of the Asteroid Harvester's four laser arms.</summary>
    HarvesterArm,

    /// <summary>An asteroid the Harvester collects, or a rock from the cluster it spits back.</summary>
    HarvesterRock,

    /// <summary>The Battlecruiser's controller (never drawn: the ship is its hull sections).</summary>
    Battlecruiser,

    /// <summary>A section of the Battlecruiser's hull: deck, wall, ceiling, tower or bulkhead.</summary>
    HullSection,

    /// <summary>The Battlecruiser's reactor core, at the end of the trench.</summary>
    CruiserCore,

    /// <summary>The Robo Warrior boss: a samurai mech with a katana.</summary>
    RoboWarrior,

    /// <summary>The Robo Warrior's eye visor: its weak point.</summary>
    WarriorVisor,

    /// <summary>A katana slash: a line of energy flying at the player at the blade's angle.</summary>
    SlashWave,

    // ---- Round 7 enemies (placeable) ------------------------------------------------------------

    /// <summary>A quick stealth fighter that keeps pace, phasing in and out of sight and firing while visible.</summary>
    StealthShip,

    /// <summary>A ground tank that keeps pace in formation and fires missiles; a weak point on its back shows now and then.</summary>
    MissileTank,

    /// <summary>A butterfly-winged fighter that throws plasma rings.</summary>
    Butterfly,

    /// <summary>A tumbling asteroid with a missile installation bolted on.</summary>
    MissileAsteroid,

    /// <summary>A heavy helicopter with a wide rotor that lunges at the player to cut them with it.</summary>
    Helicopter,

    /// <summary>A hopping robot dinosaur that spits lava streams; its mouth is the weak point when open.</summary>
    Dino,

    /// <summary>A flashing armoured ground tank that takes a few hits and always drops a smart bomb.</summary>
    BombTank,

    // ---- Round 7 enemy pieces (spawned, never placed) -------------------------------------------

    /// <summary>The missile tank's rear weak point.</summary>
    TankWeakPoint,

    /// <summary>The missile installation on a missile asteroid.</summary>
    AsteroidLauncher,

    /// <summary>The dinosaur's mouth: its weak point, open only now and then.</summary>
    DinoMouth,

    /// <summary>A spare kind for a piece of a Round 7 enemy.</summary>
    EnemyPart,

    // ---- Round 7 interactive obstacles (placed as props, run as enemies) ------------------------

    /// <summary>A gate whose door must be shot open (it stays open).</summary>
    ShootGate,

    /// <summary>A gate that, once shot, cycles open and closed.</summary>
    CycleGate,

    /// <summary>The door at the mouth of a hangar tunnel: shoot it open.</summary>
    HangarDoor,

    /// <summary>A shutter wall with an arrow; it opens about 75% in the arrow's direction as you near it. Shoot to reverse.</summary>
    Shutter,

    /// <summary>A vent in the ground that blasts a column of lava up on a cycle.</summary>
    LavaPlume,

    // ---- Round 7 bosses and their pieces ---------------------------------------------------------

    /// <summary>The Astro Spider boss's body.</summary>
    AstroSpider,

    /// <summary>One of the Astro Spider's eight legs.</summary>
    SpiderLeg,

    /// <summary>The Astro Spider's core (hurt only once it has fallen).</summary>
    SpiderCore,

    /// <summary>A spare kind for another piece of the Astro Spider.</summary>
    SpiderPart,

    /// <summary>The Ultra Tank boss's hull.</summary>
    UltraTank,

    /// <summary>One of the Ultra Tank's three conic ships.</summary>
    TankCone,

    /// <summary>One of the Ultra Tank's three plasma/missile launchers under the cones.</summary>
    TankLauncher,

    /// <summary>A spare kind for another piece of the Ultra Tank.</summary>
    TankPart,

    /// <summary>The Hydra boss's body.</summary>
    Hydra,

    /// <summary>One of the Hydra's three heads.</summary>
    HydraHead,

    /// <summary>The Hydra's tail (a sweeping hazard).</summary>
    HydraTail,

    /// <summary>A spare kind for another piece of the Hydra (its back weak point).</summary>
    HydraPart,

    /// <summary>The shootable lock or arrow on a gate, hangar door or shutter.</summary>
    ObstacleLock,

    // ---- Round 8: shared hazards (spawned, never placed) ------------------------------------------

    /// <summary>A telegraphed strike: a glowing outline that warns, then hurts whoever is inside it.</summary>
    Telegraph,

    /// <summary>A thrown or flying prop that only looks the part (a tree, a nautiloid); never collides.</summary>
    Prop8,

    // ---- Round 8 placeable enemies and hazards --------------------------------------------------

    /// <summary>A jungle fighter that bursts out of the canopy, then charges or hovers and shoots.</summary>
    CanopyLurker,

    /// <summary>A mine lurking in the canopy (a glint gives it away) that leaps up and bursts.</summary>
    JumpMine,

    /// <summary>A small darting fish-shaped fighter that swims in schools.</summary>
    FishShip,

    /// <summary>A harmless, huge, solid space whale drifting across the path.</summary>
    SpaceWhale,

    /// <summary>A space shark that lurks ahead, bares its jaws and charges straight down the player's line.</summary>
    SpaceShark,

    /// <summary>A black hole that pulls the player in; its horizon hurts.</summary>
    BlackHole,

    /// <summary>A drifting derelict hulk to fly round.</summary>
    Derelict,

    /// <summary>A comet that falls on a projected trail and blasts a crater where it lands.</summary>
    Comet,

    /// <summary>A ring of fire hanging in the path: thread the hole, don't touch the rim.</summary>
    FireRing,

    /// <summary>A wall of lava rolling along the ground over one half of the screen.</summary>
    LavaWave,

    /// <summary>A burning bird that leaps out of the lava.</summary>
    Firebird,

    /// <summary>A ship that bursts out of the lava, arcs up and dives at the player.</summary>
    LavaLeaper,

    /// <summary>A station reactor: shoot it (or ram it) and run.</summary>
    Reactor,

    /// <summary>A small station drone fighter.</summary>
    Drone,

    // ---- Round 8 bosses and their pieces ------------------------------------------------------------

    /// <summary>The Silverback: a gorilla mech piloted by Gorrak.</summary>
    Silverback,

    /// <summary>One of the Silverback's rocket fists.</summary>
    SilverbackFist,

    /// <summary>One of the Silverback's shoulder missile launchers (its weak points).</summary>
    SilverbackLauncher,

    /// <summary>The robot squid of the Brine Nebula.</summary>
    Squid,

    /// <summary>One of the squid's tentacles (a sweeping hazard).</summary>
    SquidTentacle,

    /// <summary>The squid's eye: its weak point.</summary>
    SquidEye,

    /// <summary>One of the Combiner's five vehicles, or a limb of the merged robot.</summary>
    CombinerPart,

    /// <summary>The merged Combiner robot's body.</summary>
    Combiner,

    /// <summary>A joint or the chest core of the merged Combiner (its weak points).</summary>
    CombinerJoint,

    /// <summary>The Terraformer platform.</summary>
    Terraformer,

    /// <summary>The Terraformer's core vents (its weak point).</summary>
    TerraformerCore,

    /// <summary>The Phantom: a cloaked ship in the dark.</summary>
    Phantom,

    /// <summary>The Phantom's core.</summary>
    PhantomCore,

    /// <summary>The Lava Crab's body.</summary>
    LavaCrab,

    /// <summary>One of the Lava Crab's claws.</summary>
    CrabClaw,

    /// <summary>The Lava Crab's head (its last weak point).</summary>
    CrabHead,

    /// <summary>The Fang Claw warship, Kragg's flagship.</summary>
    FangClaw,

    /// <summary>A turret, launcher or core on the Fang Claw.</summary>
    FangClawPart,
}

/// <summary>Facts about enemy kinds the editor and validator need.</summary>
public static class EnemyKinds
{
    /// <summary>True if the kind can be placed as a wave (not a puppet, a test target or a piece of something else).</summary>
    public static bool IsPlaceable(EnemyKind kind) =>
        (kind < EnemyKind.TrainingBot &&
         kind is not (EnemyKind.Bandit or EnemyKind.Dummy or EnemyKind.Missile or EnemyKind.SplitterShard or EnemyKind.Crate
             or EnemyKind.KamikazeWreck or EnemyKind.Window or EnemyKind.MountedTurret or EnemyKind.MountedLauncher
             or EnemyKind.BossCore or EnemyKind.BossGenerator or EnemyKind.BossHangar or EnemyKind.Wreckage)) ||
        kind is >= EnemyKind.StealthShip and <= EnemyKind.BombTank ||
        (kind is >= EnemyKind.CanopyLurker and <= EnemyKind.Drone && kind != EnemyKind.Reactor);

    /// <summary>True for the interactive obstacles (gates, shutters, lava plumes): placed as props, run as enemies.</summary>
    public static bool IsObstacle(EnemyKind kind) => kind is (>= EnemyKind.ShootGate and <= EnemyKind.LavaPlume) or EnemyKind.ObstacleLock;

    /// <summary>True if the kind sits on the ground (warned about in levels with none).</summary>
    public static bool NeedsGround(EnemyKind kind) =>
        kind is EnemyKind.Turret or EnemyKind.MissileLauncher or EnemyKind.Robot or EnemyKind.MissileTank or EnemyKind.BombTank
            or EnemyKind.Dino or EnemyKind.CanopyLurker or EnemyKind.JumpMine or EnemyKind.Comet or EnemyKind.LavaWave
            or EnemyKind.Firebird or EnemyKind.LavaLeaper;
}

/// <summary>
/// What enemies can see and do during a step: where the player is, and how to fire.
/// Filled in by <see cref="CombatWorld"/> before enemies update.
/// </summary>
public sealed class EnemyContext
{
    internal EnemyContext(RailPath rail, ProjectilePool shots, WeaponTuning tuning, SoundQueue sounds, ExplosionField? effects = null)
    {
        Rail = rail;
        Shots = shots;
        Tuning = tuning;
        Sounds = sounds;
        Effects = effects ?? new ExplosionField();
    }

    public RailPath Rail { get; }

    /// <summary>Explosions and sparks (smoke trails, breakaway debris).</summary>
    public ExplosionField Effects { get; }

    /// <summary>False in space levels: there's no ground to stand on or land on.</summary>
    public bool HasGround { get; internal set; } = true;

    /// <summary>Time since the combat world started (for shared rhythms).</summary>
    public float Time { get; internal set; }

    /// <summary>Enemies spawned by other enemies this step; the combat world adds them once everyone has moved.</summary>
    internal List<Enemy> Spawned { get; } = [];

    /// <summary>Adds an enemy at the end of this step (a split, a launch, a dropped crate).</summary>
    public void Spawn(Enemy enemy) => Spawned.Add(enemy);

    /// <summary>Box-space drift (units per second) enemies are pulling the player with this step (black holes).</summary>
    public Vector2 Pull { get; private set; }

    /// <summary>Tugs the player through the screen box at <paramref name="velocity"/> (units per second) this step.</summary>
    public void PullPlayer(Vector2 velocity) => Pull += velocity;

    /// <summary>Banners an enemy has raised this step ("REACTOR DOWN - GET OUT!"); the scene shows and clears them.</summary>
    public List<string> Announcements { get; } = [];

    /// <summary>Raises a banner across the screen.</summary>
    public void Announce(string text) => Announcements.Add(text);

    /// <summary>Forgets last step's pull (the combat world does this before enemies think).</summary>
    internal void ClearPull() => Pull = Vector2.Zero;

    /// <summary>
    /// How dark the scene is around enemies that hide in it (0 = lit as usual). Set by the scene; the Phantom reads it.
    /// </summary>
    public float Darkness { get; internal set; }

    /// <summary>Where recent player shots are (rail space), for enemies that are lit up by them.</summary>
    public IReadOnlyList<Vector3> PlayerShotPositions => ShotPositions;

    internal List<Vector3> ShotPositions { get; } = [];

    /// <summary>Requests a sound.</summary>
    public void Play(Sfx sfx, float volume = 1f, float pitch = 1f) => Sounds.Play(sfx, volume, pitch);

    /// <summary>
    /// Rail-space height of the ground at <paramref name="distance"/>, or <paramref name="spaceFloor"/> in a level
    /// with no ground.
    /// </summary>
    public float GroundY(float distance, float spaceFloor = -10f) => HasGround ? RailSpace.GroundY(Rail, distance) : spaceFloor;

    /// <summary>
    /// Fires a plasma ball at the player: bigger, slower and harder-hitting than a bolt.
    /// </summary>
    public void FirePlasmaAtPlayer(Vector3 from, float speedScale = 0.7f, float spreadX = 0f, float spreadY = 0f, bool playSound = true)
    {
        Vector3 toPlayer = PlayerPosition + new Vector3(spreadX, spreadY, 0f) - from;
        if (toPlayer.LengthSquared() < 1e-4f)
        {
            return;
        }

        FirePlasma(from, Vector3.Normalize(toPlayer) * Tuning.EnemyShotSpeed * speedScale, playSound);
    }

    /// <summary>Fires a plasma ball with a velocity relative to the player.</summary>
    public void FirePlasma(Vector3 from, Vector3 relativeVelocity, bool playSound = true)
    {
        Shots.Spawn(new Projectile
        {
            Kind = ProjectileKind.EnemyPlasma,
            Owner = ProjectileOwner.Enemy,
            Position = from,
            Velocity = relativeVelocity + new Vector3(0f, 0f, PlayerSpeed),
            Radius = Tuning.PlasmaRadius,
            ShieldDamage = Tuning.PlasmaDamage,
            Life = Tuning.PlasmaLife,
        });

        if (playSound)
        {
            Sounds.Play(Sfx.PlasmaShot);
        }
    }

    /// <summary>Fires a plasma ball with a rail-space velocity (a ring that hangs in the air as the player flies at it).</summary>
    public void FirePlasmaAbsolute(Vector3 from, Vector3 velocity, bool playSound = true)
    {
        Shots.Spawn(new Projectile
        {
            Kind = ProjectileKind.EnemyPlasma,
            Owner = ProjectileOwner.Enemy,
            Position = from,
            Velocity = velocity,
            Radius = Tuning.PlasmaRadius,
            ShieldDamage = Tuning.PlasmaDamage,
            Life = Tuning.PlasmaLife,
        });

        if (playSound)
        {
            Sounds.Play(Sfx.PlasmaShot);
        }
    }

    /// <summary>
    /// Fires a ring of plasma balls from <paramref name="centre"/>: it spreads outward at <paramref name="spreadSpeed"/>
    /// while closing on the player at <paramref name="closingSpeed"/>, so the player threads the middle before it
    /// widens or stays outside it.
    /// </summary>
    public void FirePlasmaRing(Vector3 centre, int count, float spreadSpeed, float closingSpeed, float phase = 0f)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = phase + (i * MathF.Tau / count);
            var velocity = new Vector3(MathF.Cos(angle) * spreadSpeed, MathF.Sin(angle) * spreadSpeed, -closingSpeed);
            FirePlasma(centre, velocity, playSound: i == 0);
        }
    }

    /// <summary>
    /// Lobs one blob of a lava stream from <paramref name="from"/> so that, falling under
    /// <see cref="ProjectilePool.LavaGravity"/>, it arrives at <paramref name="target"/> (a rail-space point given as
    /// where it is now: the player's forward motion is allowed for) after <paramref name="flightSeconds"/>. Call it
    /// every few hundredths of a second for a stream.
    /// </summary>
    public void FireLava(Vector3 from, Vector3 target, float flightSeconds = 1.1f, bool playSound = true)
    {
        float time = MathF.Max(0.2f, flightSeconds);
        Vector3 relative = (target - from) / time;
        relative.Y += 0.5f * ProjectilePool.LavaGravity * time;
        Shots.Spawn(new Projectile
        {
            Kind = ProjectileKind.EnemyLava,
            Owner = ProjectileOwner.Enemy,
            Position = from,
            Velocity = relative + new Vector3(0f, 0f, PlayerSpeed),
            Radius = Tuning.PlasmaRadius * 0.8f,
            ShieldDamage = Tuning.PlasmaDamage,
            Life = time + 1.5f,
        });

        if (playSound)
        {
            Sounds.Play(Sfx.LavaSpit);
        }
    }

    /// <summary>Lobs a lava blob at the player (offset by <paramref name="spread"/> in the screen box).</summary>
    public void FireLavaAtPlayer(Vector3 from, float flightSeconds = 1.1f, Vector2 spread = default, bool playSound = true) =>
        FireLava(from, PlayerPosition + new Vector3(spread.X, spread.Y, 0f), flightSeconds, playSound);

    public WeaponTuning Tuning { get; }

    /// <summary>Player position in rail space.</summary>
    public Vector3 PlayerPosition { get; internal set; }

    /// <summary>Player's speed along the rail.</summary>
    public float PlayerSpeed { get; internal set; }

    /// <summary>Player's movement in the screen box (x right, y up).</summary>
    public Vector2 PlayerBoxVelocity { get; internal set; }

    /// <summary>Unit rail-space direction the player's shots travel (relative to the ship).</summary>
    public Vector3 PlayerAim { get; internal set; } = Vector3.UnitZ;

    /// <summary>True if the player has fired in the last moment (enemies in the line of fire dodge).</summary>
    public bool PlayerFiring { get; internal set; }

    /// <summary>Whether the player is boosting, braking or cruising (tail chasers react to a brake).</summary>
    public BoostMode PlayerBoost { get; internal set; }

    private ProjectilePool Shots { get; }

    private SoundQueue Sounds { get; }

    /// <summary>
    /// Fires a shot from <paramref name="from"/> at the player, at the standard relative speed.
    /// <paramref name="lead"/> aims that fraction of the way toward where the player's sideways drift
    /// will carry them: 0 shoots at where they are (dodge by staying still), 1 at where they're heading
    /// (dodge by changing direction).
    /// </summary>
    /// <param name="from">Rail-space muzzle position.</param>
    /// <param name="speedScale">Multiplier on the relative shot speed.</param>
    /// <param name="spreadX">Sideways aim offset at the player, in units (for fanned bursts).</param>
    /// <param name="lead">0..1 share of the player's movement to aim ahead of.</param>
    public void FireAtPlayer(Vector3 from, float speedScale = 1f, float spreadX = 0f, float lead = 0f)
    {
        float speed = Tuning.EnemyShotSpeed * speedScale;
        Vector3 target = PlayerPosition + new Vector3(spreadX, 0f, 0f);

        if (lead > 0f && speed > 0f)
        {
            float time = Vector3.Distance(target, from) / speed;
            target += new Vector3(PlayerBoxVelocity.X, PlayerBoxVelocity.Y, 0f) * (time * lead);
        }

        Vector3 toPlayer = target - from;
        if (toPlayer.LengthSquared() < 1e-4f)
        {
            return;
        }

        FireRelative(from, Vector3.Normalize(toPlayer) * speed);
    }

    /// <summary>
    /// How far <paramref name="position"/> sits off the player's line of fire, in units (box distance from
    /// the aim line at that depth). Infinite for anything behind the player.
    /// </summary>
    public float DistanceFromAimLine(Vector3 position)
    {
        float depth = position.Z - PlayerPosition.Z;
        if (depth <= 0f || PlayerAim.Z <= 1e-3f)
        {
            return float.PositiveInfinity;
        }

        Vector3 onLine = PlayerPosition + (PlayerAim * (depth / PlayerAim.Z));
        return new Vector2(position.X - onLine.X, position.Y - onLine.Y).Length();
    }

    /// <summary>Box offset (x, y) of <paramref name="position"/> from the player's aim line at its depth.</summary>
    public Vector2 OffsetFromAimLine(Vector3 position)
    {
        float depth = MathF.Max(position.Z - PlayerPosition.Z, 0f);
        Vector3 onLine = PlayerPosition + (PlayerAim * (depth / MathF.Max(PlayerAim.Z, 1e-3f)));
        return new Vector2(position.X - onLine.X, position.Y - onLine.Y);
    }

    /// <summary>
    /// Fires a shot whose velocity is given relative to the player (so the closing speed holds whatever
    /// the rail speed).
    /// </summary>
    public void FireRelative(Vector3 from, Vector3 relativeVelocity, bool playSound = true) =>
        FireAbsolute(from, relativeVelocity + new Vector3(0f, 0f, PlayerSpeed), playSound);

    /// <summary>Fires a shot with a rail-space velocity (for shots aimed at something other than the player).</summary>
    public void FireAbsolute(Vector3 from, Vector3 velocity, bool playSound = true)
    {
        Shots.Spawn(new Projectile
        {
            Kind = ProjectileKind.EnemyBolt,
            Owner = ProjectileOwner.Enemy,
            Position = from,
            Velocity = velocity,
            Radius = Tuning.EnemyShotRadius,
            ShieldDamage = Tuning.EnemyShotDamage,
            Life = Tuning.EnemyShotLife,
        });

        if (playSound)
        {
            Sounds.Play(Sfx.EnemyShot);
        }
    }

    /// <summary>How far ahead of the player <paramref name="position"/> is, along the rail.</summary>
    public float AheadOfPlayer(Vector3 position) => position.Z - PlayerPosition.Z;
}

/// <summary>
/// Base for all enemies. Position and velocity are in rail space. Subclasses steer in <see cref="Think"/>;
/// the base moves them, counts down the hit flash and removes them once the player has passed.
/// </summary>
public abstract class Enemy
{
    /// <summary>How far behind the player an enemy can fall before it is removed.</summary>
    public const float DespawnBehind = 25f;

    /// <summary>Creates an enemy.</summary>
    /// <param name="kind">Type, used for meshes and sounds.</param>
    /// <param name="position">Rail-space start position.</param>
    /// <param name="health">Hits (in damage points) to destroy.</param>
    /// <param name="radius">Collision radius.</param>
    protected Enemy(EnemyKind kind, Vector3 position, int health, float radius)
    {
        Kind = kind;
        Position = position;
        Health = health;
        MaxHealth = health;
        Radius = radius;
    }

    public EnemyKind Kind { get; }

    public Vector3 Position { get; set; }

    public Vector3 Velocity { get; set; }

    public int Health { get; private set; }

    public int MaxHealth { get; }

    public float Radius { get; }

    /// <summary>Seconds alive.</summary>
    public float Age { get; private set; }

    /// <summary>1 on a hit, fading to 0. The scene draws a white flash while it is above zero.</summary>
    public float HitFlash { get; private set; }

    /// <summary>Visual attitude, applied on top of facing the player.</summary>
    public float Yaw { get; protected set; }

    public float Pitch { get; protected set; }

    public float Roll { get; protected set; }

    /// <summary>True once health has run out.</summary>
    public bool IsDestroyed => Health <= 0;

    /// <summary>True once the enemy has left play without being destroyed (flown off, passed, self-destructed).</summary>
    public bool HasLeft { get; private set; }

    /// <summary>True while it should be updated, drawn and collided with.</summary>
    public bool IsActive => !IsDestroyed && !HasLeft;

    /// <summary>The spawn wave this enemy belongs to, if any (for formation bonuses).</summary>
    public WaveGroup? Group { get; set; }

    /// <summary>What it may drop when destroyed, and how likely (0..1).</summary>
    public virtual (PickupKind Kind, float Chance)? Drop => null;

    /// <summary>Explosion scale when destroyed.</summary>
    public virtual float ExplosionSize => Radius;

    /// <summary>True if leaving play should still show an explosion (a self-destruct, not a fly-off).</summary>
    public virtual bool ExplodesWhenLeaving => false;

    /// <summary>
    /// True to draw it pointing along its flight path (fighters seen from behind) rather than turned
    /// to face the player.
    /// </summary>
    public virtual bool FacesTravel => false;

    /// <summary>The direction it's drawn pointing when <see cref="FacesTravel"/> (its flight path as the player sees it).</summary>
    public virtual Vector3 Heading => Velocity;

    /// <summary>True if the last damage came from the player (rather than a wingmate). Decides who gets the kill.</summary>
    public bool LastHitByPlayer { get; private set; } = true;

    /// <summary>How far behind the player it can fall before it is removed.</summary>
    public virtual float DespawnDistance => DespawnBehind;

    // ---- Looks ---------------------------------------------------------------------------------------

    /// <summary>Whose meshes to draw it with (wreckage borrows the mesh of what it broke off).</summary>
    public virtual EnemyKind MeshKind => Kind;

    /// <summary>Which of the kind's meshes to draw (animation frames, open/closed, lit/dark, hull variants).</summary>
    public int Frame { get; protected set; }

    /// <summary>Per-axis scale on the kind's mesh (procedurally sized ships).</summary>
    public Vector3 VisualScale { get; protected set; } = Vector3.One;

    /// <summary>True to draw it lined up with the rail (big ships) rather than turned to face the player.</summary>
    public virtual bool AlignsWithRail => false;

    /// <summary>False for things with no body of their own (a boss's controller): never drawn.</summary>
    public virtual bool IsVisible => true;

    /// <summary>
    /// A glow it casts on its surroundings in dark (night) levels: rgb colour and radius in units, centred on
    /// <see cref="Position"/> plus <see cref="LightOffset"/>; null for none. Only drawn when the level is dark.
    /// </summary>
    public virtual Vector4? Light => null;

    /// <summary>Rail-space offset of <see cref="Light"/> from <see cref="Position"/>.</summary>
    public virtual Vector3 LightOffset => Vector3.Zero;

    // ---- Combat rules ---------------------------------------------------------------------------------

    /// <summary>True while shots bounce off it (a closed hatch, an armoured hull): it sparks but takes no damage.</summary>
    public virtual bool IsShielded => false;

    /// <summary>Shield damage from flying into it; negative uses the standard ram damage.</summary>
    public virtual float ContactDamage => -1f;

    /// <summary>True if it blows up when it touches the player (missiles, wrecks).</summary>
    public virtual bool DiesOnContact => false;

    /// <summary>False for things that shouldn't count toward the player's hits (missiles, crates).</summary>
    public virtual bool CountsAsHit => true;

    /// <summary>False for things shots pass straight through (a katana's slash wave): they can still touch the player.</summary>
    public virtual bool StopsShots => true;

    /// <summary>
    /// The middle of what shots hit (a sphere of <see cref="Radius"/> round it): usually its position, but a part whose
    /// mesh reaches out from its pivot (a crab's claw on its arm) puts it where the part you aim at is drawn.
    /// </summary>
    public virtual Vector3 HitCentre => Position;

    /// <summary>
    /// True if it's touching a player sphere at <paramref name="player"/> (rail space). Most enemies are a sphere of
    /// <see cref="Radius"/>; long thin things (slash waves) override this.
    /// </summary>
    public virtual bool TouchesPlayer(Vector3 player, float radius) => Vector3.Distance(Position, player) <= Radius + radius;

    /// <summary>
    /// Rail-space boxes the player can fly into (hulls, landed crates). Null for ordinary enemies, which use their
    /// <see cref="Radius"/>. Things with solids aren't rammed; the player bumps off them like scenery.
    /// </summary>
    public virtual IReadOnlyList<Engine.Physics.Box3>? Solids => null;

    /// <summary>True for big boss pieces: wingmates help, but can't finish them off on their own.</summary>
    public virtual bool IsTough => MaxHealth > 6;

    // ---- Parts ---------------------------------------------------------------------------------------

    /// <summary>The enemy this one is bolted to (a turret on a capital ship), if any. It rides along at <see cref="Mount"/>.</summary>
    public Enemy? Parent { get; private set; }

    /// <summary>Offset from the parent's position.</summary>
    public Vector3 Mount { get; set; }

    /// <summary>True once switched off (its ship is sinking): still drawn, but no longer thinks or can be hit.</summary>
    public bool IsDisabled { get; private set; }

    /// <summary>True while it can be shot or rammed.</summary>
    public bool IsHittable => IsActive && !IsDisabled;

    /// <summary>Bolts this enemy onto <paramref name="parent"/> at <paramref name="mount"/>.</summary>
    public void AttachTo(Enemy parent, Vector3 mount)
    {
        Parent = parent;
        Mount = mount;
        Position = parent.Position + mount;
    }

    /// <summary>Lets go of its parent (a part breaking off), keeping its current motion.</summary>
    public void Detach() => Parent = null;

    /// <summary>Switches it off for good.</summary>
    public void Disable()
    {
        IsDisabled = true;
        OnDisabled();
    }

    /// <summary>Called once when disabled (a window goes dark).</summary>
    protected virtual void OnDisabled()
    {
    }

    /// <summary>Current sideways dodge velocity from <see cref="UpdateEvasion"/>, decaying to zero.</summary>
    protected Vector2 EvadeVelocity { get; private set; }

    private float _evadeCooldown;
    private bool _hitPending;

    /// <summary>True during the step after it took a hit that didn't kill it (for veer-off reactions).</summary>
    protected bool WasHit { get; private set; }

    /// <summary>Advances one step.</summary>
    public void Update(float deltaSeconds, EnemyContext context)
    {
        if (!IsActive)
        {
            return;
        }

        Age += deltaSeconds;
        HitFlash = MathF.Max(0f, HitFlash - (deltaSeconds * 8f));
        WasHit = _hitPending;
        _hitPending = false;

        if (Parent is { } parent)
        {
            // A part rides with its parent and goes when it goes.
            if (!parent.IsActive)
            {
                Leave();
                return;
            }

            if (!IsDisabled)
            {
                Think(deltaSeconds, context);
            }

            Position = parent.Position + Mount;
            Velocity = parent.Velocity;
            return;
        }

        if (!IsDisabled)
        {
            Think(deltaSeconds, context);
        }

        Position += Velocity * deltaSeconds;

        if (context.AheadOfPlayer(Position) < -DespawnDistance)
        {
            Leave();
        }
    }

    /// <summary>
    /// Dodging: when the player is shooting and this enemy sits in the line of fire, it jinks sideways
    /// (away from the aim line), then can't jink again for <paramref name="cooldown"/> seconds. Call from
    /// <see cref="Think"/> and add <see cref="EvadeVelocity"/> to the steering. Sustained, tracked fire
    /// still lands; it just stops a held trigger being a free kill.
    /// </summary>
    /// <param name="deltaSeconds">Step length.</param>
    /// <param name="context">Player state.</param>
    /// <param name="strength">Jink speed in units per second.</param>
    /// <param name="cooldown">Seconds between jinks.</param>
    /// <param name="minAhead">Closer than this it commits and stops dodging.</param>
    protected void UpdateEvasion(float deltaSeconds, EnemyContext context, float strength, float cooldown, float minAhead = 18f)
    {
        _evadeCooldown -= deltaSeconds;
        EvadeVelocity *= MathF.Exp(-3.5f * deltaSeconds);

        if (_evadeCooldown > 0f || !context.PlayerFiring || context.AheadOfPlayer(Position) < minAhead)
        {
            return;
        }

        if (context.DistanceFromAimLine(Position) > Radius + 2.5f)
        {
            return;
        }

        // Away from the line of fire; dead centre picks a side from the enemy's own clock.
        Vector2 away = context.OffsetFromAimLine(Position);
        if (away.LengthSquared() < 0.25f)
        {
            float angle = Age * 7.3f;
            away = new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.6f);
        }

        EvadeVelocity = Vector2.Normalize(away) * strength;
        _evadeCooldown = cooldown;
    }

    /// <summary>Applies damage. Returns true if this hit destroyed it.</summary>
    /// <param name="damage">Damage points.</param>
    /// <param name="byPlayer">False for wingmate fire, so the kill isn't credited to the player.</param>
    public bool TakeDamage(int damage, bool byPlayer = true)
    {
        if (!IsHittable || damage <= 0 || IsShielded)
        {
            return false;
        }

        LastHitByPlayer = byPlayer;
        Health = Math.Max(0, Health - damage);
        HitFlash = 1f;
        _hitPending = !IsDestroyed;
        return IsDestroyed;
    }

    /// <summary>
    /// Applies fractional damage (the twin laser's half-point bolts): whole points come off at once and the rest
    /// carries over to the next hit. Returns true if this hit destroyed it.
    /// </summary>
    public bool TakeDamage(float damage, bool byPlayer = true)
    {
        if (!IsHittable || damage <= 0f || IsShielded)
        {
            return false;
        }

        _damageCarry += damage;
        int whole = (int)MathF.Floor(_damageCarry + 1e-4f);
        _damageCarry = MathF.Max(0f, _damageCarry - whole);
        if (whole > 0)
        {
            return TakeDamage(whole, byPlayer);
        }

        LastHitByPlayer = byPlayer;
        HitFlash = 1f;
        _hitPending = true;
        return false;
    }

    private float _damageCarry;

    /// <summary>Destroys it outright, ignoring any shield (a ship breaking up takes its parts with it).</summary>
    public void Destroy(bool byPlayer = true)
    {
        if (!IsActive)
        {
            return;
        }

        LastHitByPlayer = byPlayer;
        Health = 0;
    }

    /// <summary>Called once when the player destroys it (Spinners burst, for example).</summary>
    public virtual void OnDestroyed(EnemyContext context)
    {
    }

    /// <summary>Removes it from play without counting as a kill.</summary>
    public void Leave() => HasLeft = true;

    /// <summary>True if it blew itself up (a torpedo on impact) rather than being shot down or flying off.</summary>
    public bool Detonated { get; private set; }

    /// <summary>Blows it up without counting as a kill (a torpedo or wreck striking the player).</summary>
    public void Detonate()
    {
        Detonated = true;
        Leave();
    }

    /// <summary>Steering and firing for this step. Set <see cref="Velocity"/>; the base applies it.</summary>
    protected abstract void Think(float deltaSeconds, EnemyContext context);

    /// <summary>Eases <paramref name="current"/> toward <paramref name="target"/> at <paramref name="rate"/> per second.</summary>
    protected static float Approach(float current, float target, float rate, float deltaSeconds) =>
        current + ((target - current) * (1f - MathF.Exp(-rate * deltaSeconds)));
}

/// <summary>A plain target: keeps pace a fixed distance ahead of the player and never fires.</summary>
public sealed class DummyEnemy : Enemy
{
    public DummyEnemy(Vector3 position, int health = 1, float radius = 1.5f)
        : base(EnemyKind.Dummy, position, health, radius)
    {
    }

    /// <summary>Optional drop, for testing drop rules.</summary>
    public (PickupKind Kind, float Chance)? DropOverride { get; init; }

    /// <inheritdoc />
    public override (PickupKind Kind, float Chance)? Drop => DropOverride;

    /// <inheritdoc />
    protected override void Think(float deltaSeconds, EnemyContext context) =>
        Velocity = new Vector3(0f, 0f, context.PlayerSpeed);
}
