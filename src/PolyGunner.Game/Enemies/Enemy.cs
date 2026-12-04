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
}

/// <summary>
/// What enemies can see and do during a step: where the player is, and how to fire.
/// Filled in by <see cref="CombatWorld"/> before enemies update.
/// </summary>
public sealed class EnemyContext
{
    internal EnemyContext(RailPath rail, ProjectilePool shots, WeaponTuning tuning, SoundQueue sounds)
    {
        Rail = rail;
        Shots = shots;
        Tuning = tuning;
        Sounds = sounds;
    }

    public RailPath Rail { get; }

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

    /// <summary>True if the last damage came from the player (rather than a wingmate). Decides who gets the kill.</summary>
    public bool LastHitByPlayer { get; private set; } = true;

    /// <summary>How far behind the player it can fall before it is removed.</summary>
    public virtual float DespawnDistance => DespawnBehind;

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

        Think(deltaSeconds, context);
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
        if (!IsActive || damage <= 0)
        {
            return false;
        }

        LastHitByPlayer = byPlayer;
        Health = Math.Max(0, Health - damage);
        HitFlash = 1f;
        _hitPending = !IsDestroyed;
        return IsDestroyed;
    }

    /// <summary>Called once when the player destroys it (Spinners burst, for example).</summary>
    public virtual void OnDestroyed(EnemyContext context)
    {
    }

    /// <summary>Removes it from play without counting as a kill.</summary>
    public void Leave() => HasLeft = true;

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
