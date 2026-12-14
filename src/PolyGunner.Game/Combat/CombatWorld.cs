using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.World;

namespace PolyGunner.Game.Combat;

/// <summary>What happened in one combat step, for the scene's screen flash, shake, crew callouts and so on.</summary>
/// <param name="PlayerHit">The player took damage from a shot or a ram.</param>
/// <param name="Kills">Enemies destroyed this step.</param>
/// <param name="BigExplosion">A large enemy blew up (worth a camera kick).</param>
/// <param name="Chasers">Chaser events this step (one got on the player's tail, overshot, or is about to fire).</param>
public readonly record struct CombatStepResult(bool PlayerHit, int Kills, bool BigExplosion, ChaserEvents Chasers = ChaserEvents.None);

/// <summary>
/// All combat in a level: spawning from the script, the player's gun, enemies, projectiles,
/// collisions, explosions and pickups. Pure simulation in rail space (see <see cref="RailSpace"/>):
/// no GL, no devices. Sounds are requested through <see cref="Sounds"/>.
/// </summary>
public sealed class CombatWorld
{
    private const float BigExplosionSize = 3f;
    private const float EnemyShotBehind = 20f;
    private const float EnemyShotFarBehind = 90f;
    private const float PickupBehind = 15f;
    private const float ChargeSplashRadius = 7f;
    private const float DeflectedLife = 1.5f;

    /// <summary>Enemies treat the player as "firing" for this long after a shot.</summary>
    private const float FiringMemory = 0.35f;

    private readonly RailPath _rail;
    private readonly PropField _props;
    private readonly EnemyContext _context;
    private readonly List<Enemy> _enemies = [];
    private readonly List<Pickup> _pickups = [];
    private readonly Random _random;
    private float _sinceLastShot = float.PositiveInfinity;

    /// <summary>Creates a combat world for a level.</summary>
    /// <param name="rail">The level's rail.</param>
    /// <param name="props">Scenery that stops player shots.</param>
    /// <param name="waves">Spawn table.</param>
    /// <param name="tuning">Weapon numbers (defaults if null).</param>
    /// <param name="seed">Seed for drops and debris, so runs are repeatable.</param>
    public CombatWorld(RailPath rail, PropField props, IEnumerable<Wave> waves, WeaponTuning? tuning = null, int seed = 1)
    {
        _rail = rail;
        _props = props;
        _random = new Random(seed);
        Tuning = tuning ?? new WeaponTuning();
        Gun = new PlayerGun(Tuning);
        Script = new SpawnScript(waves);
        Explosions = new ExplosionField(seed);
        _context = new EnemyContext(rail, Projectiles, Tuning, Sounds, Explosions);
    }

    /// <summary>Player bolts fired this level (each bolt of a twin pair counts).</summary>
    public int ShotsFired { get; private set; }

    /// <summary>Player bolts that struck an enemy (armour included).</summary>
    public int ShotsHit { get; private set; }

    /// <summary>Share of the player's shots that struck something, 0..1 (0 before the first shot).</summary>
    public float HitRate => ShotsFired == 0 ? 0f : ShotsHit / (float)ShotsFired;

    /// <summary>The enemies' view of the world (the boss fight uses it to spawn and to read the player).</summary>
    public EnemyContext Context => _context;

    public WeaponTuning Tuning { get; }

    public PlayerGun Gun { get; }

    public SpawnScript Script { get; }

    public ProjectilePool Projectiles { get; } = new();

    public ExplosionField Explosions { get; }

    /// <summary>Sounds requested since the scene last drained the queue.</summary>
    public SoundQueue Sounds { get; } = new();

    public IReadOnlyList<Enemy> Enemies => _enemies;

    public IReadOnlyList<Pickup> Pickups => _pickups;

    /// <summary>Enemies destroyed by the player (the HUD hit counter).</summary>
    public int Hits { get; private set; }

    /// <summary>When false, the spawn script is paused (debug).</summary>
    public bool SpawningEnabled { get; set; } = true;

    /// <summary>False in space levels: shots don't stop at world y = 0.</summary>
    public bool HasGround
    {
        get => _context.HasGround;
        set => _context.HasGround = value;
    }

    /// <summary>What happened in the most recent <see cref="Update"/> (the crew react to it).</summary>
    public CombatStepResult LastStep { get; private set; }

    /// <summary>Chasers currently behind the player (for the HUD's tail warning).</summary>
    public IEnumerable<Chaser> ChasersBehind => _enemies.OfType<Chaser>().Where(c => c.IsActive && c.IsBehind);

    /// <summary>Advances combat one step. Call after the ship has moved for this step.</summary>
    /// <param name="deltaSeconds">Step length.</param>
    /// <param name="ship">The player.</param>
    /// <param name="fireHeld">Fire button state this step.</param>
    public CombatStepResult Update(float deltaSeconds, PlayerShip ship, bool fireHeld)
    {
        Vector3 player = RailSpace.Of(ship);
        _context.PlayerPosition = player;
        _context.PlayerSpeed = ship.Speed;
        _context.PlayerBoxVelocity = ship.IsFlying ? ship.Velocity : Vector2.Zero;
        _context.PlayerAim = AimDirection(ship);
        _context.PlayerBoost = ship.IsFlying ? ship.BoostMode : BoostMode.Cruise;
        _context.Time += deltaSeconds;

        if (SpawningEnabled)
        {
            SpawnDueWaves(ship.RailDistance);
        }

        // A crashing or wrecked ship can't shoot, be shot, ram or collect anything.
        bool flying = ship.IsFlying;
        _sinceLastShot += deltaSeconds;
        if (flying)
        {
            FireGun(deltaSeconds, ship, player, fireHeld);
        }
        else
        {
            Gun.Reset();
        }

        _context.PlayerFiring = _sinceLastShot < FiringMemory;
        _context.ClearPull();
        _context.ShotPositions.Clear();
        foreach (ref readonly Projectile shot in Projectiles.Active)
        {
            if (shot.Owner != ProjectileOwner.Enemy)
            {
                _context.ShotPositions.Add(shot.Position);
            }
        }

        ChaserEvents chaserEvents = ChaserEvents.None;
        foreach (Enemy enemy in _enemies)
        {
            enemy.Update(deltaSeconds, _context);
            if (enemy is Chaser chaser)
            {
                chaserEvents |= chaser.Events;
                if (chaser.IsTrailingSparks && ((int)(chaser.Age * 60f) % 4) == 0)
                {
                    Explosions.Spark(chaser.Position, chaser.Velocity * 0.5f, 0.7f);
                }
            }
        }

        AddSpawned();

        // Black holes and tractor fields drag the ship through the box.
        if (flying && _context.Pull.LengthSquared() > 1e-6f)
        {
            ship.Nudge(_context.Pull * deltaSeconds);
        }

        if (flying && chaserEvents.HasFlag(ChaserEvents.OnTail))
        {
            Sounds.Play(Sfx.TailAlert);
        }

        if (flying && chaserEvents.HasFlag(ChaserEvents.Warning))
        {
            Sounds.Play(Sfx.TailLock);
        }

        Projectiles.Update(deltaSeconds);

        HitEnemiesWithPlayerShots();
        bool playerHit = HitPlayerWithEnemyShots(ship, player, flying);
        if (flying)
        {
            playerHit |= RamEnemies(ship, player);
        }

        (int kills, bool big) = RemoveFinishedEnemies(ship);
        UpdatePickups(deltaSeconds, ship, player, flying);
        Explosions.Update(deltaSeconds);

        LastStep = new CombatStepResult(playerHit, kills, big, chaserEvents);
        return LastStep;
    }

    /// <summary>Adds an enemy directly (tests, debugging, scripted events, bosses).</summary>
    public void Add(Enemy enemy) => _enemies.Add(enemy);

    /// <summary>Damage a smart bomb does to everything in its reach.</summary>
    public const int SmartBombDamage = 12;

    /// <summary>Damage a smart bomb does to a boss or a big boss part (a dent, not a kill).</summary>
    public const int SmartBombBossDamage = 5;

    /// <summary>How far ahead of the player a smart bomb reaches (and this far behind).</summary>
    public const float SmartBombReach = 220f, SmartBombBehind = 40f;

    /// <summary>Smart bombs picked up since the scene last took them (<see cref="TakeBombsCollected"/>).</summary>
    public int BombsCollected { get; private set; }

    /// <summary>Hands over the smart bombs picked up since the last call (the run keeps the count).</summary>
    public int TakeBombsCollected()
    {
        int bombs = BombsCollected;
        BombsCollected = 0;
        return bombs;
    }

    /// <summary>
    /// Sets off a smart bomb: every enemy shot in the air fizzles, and every enemy in reach takes
    /// <see cref="SmartBombDamage"/> (bosses and their tough parts <see cref="SmartBombBossDamage"/>, and only where they
    /// can be hurt). Scenery obstacles are left alone. Returns how many enemies it destroyed.
    /// </summary>
    public int DetonateSmartBomb(PlayerShip ship)
    {
        Vector3 player = RailSpace.Of(ship);
        for (int i = Projectiles.Count - 1; i >= 0; i--)
        {
            if (Projectiles[i].Owner == ProjectileOwner.Enemy)
            {
                Explosions.Spark(Projectiles[i].Position, Projectiles[i].Velocity * 0.3f, 0.8f);
                Projectiles.RemoveAt(i);
            }
        }

        int destroyed = 0;
        foreach (Enemy enemy in _enemies)
        {
            float ahead = enemy.Position.Z - player.Z;
            if (!enemy.IsHittable || EnemyKinds.IsObstacle(enemy.Kind) || ahead > SmartBombReach || ahead < -SmartBombBehind)
            {
                continue;
            }

            int damage = enemy is BossEnemy || enemy.IsTough ? SmartBombBossDamage : SmartBombDamage;
            if (enemy.TakeDamage(damage))
            {
                destroyed++;
            }
            else if (!enemy.IsShielded && enemy.StopsShots)
            {
                Explosions.Spark(enemy.Position, enemy.Velocity, 1.2f);
            }
        }

        // A ring of blasts sweeping out ahead of the ship.
        for (int i = 0; i < 10; i++)
        {
            float angle = i * MathF.Tau / 10f;
            var at = player + new Vector3(MathF.Cos(angle) * 9f, MathF.Sin(angle) * 6f, 30f + (i * 6f));
            Explosions.Explode(at, new Vector3(0f, 0f, ship.Speed), 2.5f);
        }

        Sounds.Play(Sfx.SmartBomb);
        return destroyed;
    }

    /// <summary>
    /// Finds the deepest overlap between a sphere (the player) and anything solid in the fight: capital ship hulls,
    /// landed crates. Everything is in rail space; the normal points from the obstacle toward the sphere.
    /// </summary>
    public bool TryCollideSolids(Vector3 centre, float radius, out CollisionHit deepest)
    {
        deepest = default;
        bool found = false;
        foreach (Enemy enemy in _enemies)
        {
            if (!enemy.IsActive || enemy.Solids is not { } solids)
            {
                continue;
            }

            foreach (Box3 box in solids)
            {
                if (Collision.SphereVsAabb(centre, radius, box, out CollisionHit hit) && (!found || hit.Penetration > deepest.Penetration))
                {
                    deepest = hit;
                    found = true;
                }
            }
        }

        return found;
    }

    /// <summary>
    /// The fight's over: every enemy still about blows up (no kill credit) and enemy shots in flight fizzle out.
    /// </summary>
    public void ClearHostiles()
    {
        foreach (Enemy enemy in _enemies.Where(e => e.IsActive))
        {
            enemy.Detonate();
        }

        for (int i = Projectiles.Count - 1; i >= 0; i--)
        {
            if (Projectiles[i].Owner == ProjectileOwner.Enemy)
            {
                Explosions.Spark(Projectiles[i].Position, Projectiles[i].Velocity * 0.3f, 0.6f);
                Projectiles.RemoveAt(i);
            }
        }
    }

    /// <summary>Adds the enemies other enemies spawned this step (splits, launches, crates, parts).</summary>
    private void AddSpawned()
    {
        if (_context.Spawned.Count == 0)
        {
            return;
        }

        _enemies.AddRange(_context.Spawned);
        _context.Spawned.Clear();
    }

    /// <summary>Drops a pickup at a rail-space position (a wingmate's thank-you, for example).</summary>
    public void AddPickup(PickupKind kind, Vector3 position) => _pickups.Add(new Pickup(kind, position));

    /// <summary>Fires a wingmate laser with a rail-space velocity. It hurts enemies, never the player.</summary>
    public void FireAlly(Vector3 from, Vector3 velocity)
    {
        Projectiles.Spawn(new Projectile
        {
            Kind = ProjectileKind.AllyLaser,
            Owner = ProjectileOwner.Ally,
            Position = from,
            Velocity = velocity,
            Radius = Tuning.LaserRadius,
            Damage = Tuning.LaserDamage,
            Life = Tuning.LaserLife,
        });
        Sounds.Play(Sfx.AllyLaser, 1f, 0.95f + (_random.NextSingle() * 0.1f));
    }

    /// <summary>Clears the field and rewinds the spawn script (restart, or a checkpoint respawn with <paramref name="keepHits"/>).</summary>
    public void Reset(float playerDistance = 0f, bool keepHits = false)
    {
        int hits = Hits;
        _enemies.Clear();
        _context.Spawned.Clear();
        _pickups.Clear();
        Projectiles.Clear();
        Explosions.Clear();
        Sounds.Clear();
        Gun.Reset();
        Script.Reset(playerDistance);
        Hits = keepHits ? hits : 0;
        BombsCollected = 0;
        if (!keepHits)
        {
            ShotsFired = 0;
            ShotsHit = 0;
        }
        LastStep = default;
        _sinceLastShot = float.PositiveInfinity;
    }

    /// <summary>
    /// Unit rail-space direction the ship's shots travel (relative to the ship): straight down the rail,
    /// tilted by the ship's yaw and pitch.
    /// </summary>
    public Vector3 AimDirection(PlayerShip ship)
    {
        float k = Tuning.AimFromAttitude;
        return Vector3.Normalize(new Vector3(-MathF.Sin(ship.Yaw) * k, MathF.Sin(ship.Pitch) * k, 1f));
    }

    /// <summary>Rail-space points for the near and far reticles along the aim line.</summary>
    public (Vector3 Near, Vector3 Far) ReticlePoints(PlayerShip ship)
    {
        Vector3 origin = RailSpace.Of(ship);
        Vector3 aim = AimDirection(ship);
        return (origin + (aim * (Tuning.NearReticleDistance / aim.Z)),
                origin + (aim * (Tuning.FarReticleDistance / aim.Z)));
    }

    // ---- Spawning ---------------------------------------------------------------------------

    private void SpawnDueWaves(float playerDistance)
    {
        foreach (Wave wave in Script.Advance(playerDistance))
        {
            var group = new WaveGroup(wave);
            foreach (Enemy enemy in SpawnScript.CreateMembers(wave, playerDistance, _rail))
            {
                enemy.Group = group;
                _enemies.Add(enemy);
            }
        }
    }

    // ---- Player gun ---------------------------------------------------------------------------

    private void FireGun(float deltaSeconds, PlayerShip ship, Vector3 player, bool fireHeld)
    {
        GunActions actions = Gun.Update(deltaSeconds, fireHeld);

        if (actions.HasFlag(GunActions.Laser) || actions.HasFlag(GunActions.ChargeShot))
        {
            _sinceLastShot = 0f;
        }

        if (actions.HasFlag(GunActions.Laser))
        {
            FireLasers(ship, player);
        }

        if (actions.HasFlag(GunActions.ChargeStarted))
        {
            Sounds.Play(Sfx.ChargeUp);
        }

        if (actions.HasFlag(GunActions.ChargeReady))
        {
            Sounds.Play(Sfx.ChargeReady);
        }

        if (actions.HasFlag(GunActions.ChargeShot))
        {
            Vector3 aim = AimDirection(ship);
            Projectiles.Spawn(new Projectile
            {
                Kind = ProjectileKind.ChargeShot,
                Owner = ProjectileOwner.Player,
                Position = player + new Vector3(0f, 0f, Tuning.MuzzleForward + 1f),
                Velocity = (aim * Tuning.ChargeShotSpeed) + new Vector3(0f, 0f, ship.Speed),
                Radius = Tuning.ChargeShotRadius,
                Damage = Tuning.ChargeShotDamage,
                Life = Tuning.ChargeShotLife,
            });
            ShotsFired++;
            Sounds.Play(Sfx.ChargeShot);
        }
    }

    private void FireLasers(PlayerShip ship, Vector3 player)
    {
        LaserTier tier = ship.LaserTier;
        bool plasma = tier == LaserTier.Plasma;
        Vector3 velocity = (AimDirection(ship) * Tuning.LaserSpeed) + new Vector3(0f, 0f, ship.Speed);
        Vector3 muzzle = player + new Vector3(0f, 0f, Tuning.MuzzleForward);

        var bolt = new Projectile
        {
            Kind = plasma ? ProjectileKind.PlasmaLaser : ProjectileKind.Laser,
            Owner = ProjectileOwner.Player,
            Velocity = velocity,
            Radius = plasma ? Tuning.PlasmaLaserRadius : Tuning.LaserRadius,
            Damage = tier switch
            {
                LaserTier.Plasma => Tuning.PlasmaLaserDamage,
                LaserTier.Twin => Tuning.TwinDamage,
                _ => Tuning.LaserDamage,
            },
            Life = Tuning.LaserLife,
        };

        if (tier == LaserTier.Single)
        {
            Projectiles.Spawn(bolt with { Position = muzzle });
            ShotsFired++;
            Sounds.Play(Sfx.LaserSingle);
            return;
        }

        ShotsFired += 2;

        // Wingtip guns follow the bank, so a banked ship fires a tilted pair.
        float roll = ship.BankRoll;
        Vector3 wing = new Vector3(MathF.Cos(roll), MathF.Sin(roll), 0f) * Tuning.WingGunSpacing;
        Projectiles.Spawn(bolt with { Position = muzzle - wing });
        Projectiles.Spawn(bolt with { Position = muzzle + wing });
        Sounds.Play(plasma ? Sfx.LaserPlasma : Sfx.LaserTwin);
    }

    // ---- Collisions ---------------------------------------------------------------------------

    /// <summary>Player and wingmate shots against enemies, then against the ground and props.</summary>
    private void HitEnemiesWithPlayerShots()
    {
        for (int i = Projectiles.Count - 1; i >= 0; i--)
        {
            ref Projectile shot = ref Projectiles[i];
            if (shot.Owner == ProjectileOwner.Enemy)
            {
                continue;
            }

            bool byPlayer = shot.Owner == ProjectileOwner.Player;

            Enemy? struck = StruckBy(shot.Previous, shot.Position, shot.Radius);

            bool consumed = false;
            if (struck is not null)
            {
                if (struck.IsShielded)
                {
                    // Armour or a closed hatch: the shot glances off.
                    Sounds.Play(Sfx.ShieldPing, 1f, 0.9f + (_random.NextSingle() * 0.2f));
                }
                else if (!struck.TakeDamage(shot.Damage, byPlayer))
                {
                    Sounds.Play(Sfx.EnemyHit);
                }

                if (shot.Owner == ProjectileOwner.Player && shot.Kind != ProjectileKind.Deflected)
                {
                    ShotsHit++;
                }

                Explosions.Spark(shot.Position, struck.Velocity);
                consumed = true;
            }
            else if (HitsSolid(shot.Position, shot.Radius) is { } hull)
            {
                Sounds.Play(Sfx.ShieldPing, 0.6f, 0.8f);
                Explosions.Spark(shot.Position, hull.Velocity, 0.7f);
                consumed = true;
            }
            else if (HitsScenery(shot.Position, shot.Radius))
            {
                Explosions.Spark(shot.Position, Vector3.Zero, 0.6f);
                consumed = true;
            }

            if (!consumed)
            {
                continue;
            }

            if (shot.Kind == ProjectileKind.ChargeShot)
            {
                ChargeSplash(shot.Position, struck);
            }

            Projectiles.RemoveAt(i);
        }
    }

    /// <summary>
    /// What a shot moving from <paramref name="from"/> to <paramref name="to"/> hits this step. Of everything it passes
    /// through, the nearest thing that can be hurt wins; armour only stops it when nothing open is in its path. A boss's
    /// weak point sits inside or on its armoured body's sphere, so taking the first sphere in the list would let the hull
    /// swallow every bolt aimed at an open weak point.
    /// </summary>
    internal Enemy? StruckBy(Vector3 from, Vector3 to, float shotRadius)
    {
        Enemy? open = null, armour = null;
        float openAlong = float.MaxValue, armourAlong = float.MaxValue;
        Vector3 path = to - from;
        float lengthSquared = MathF.Max(path.LengthSquared(), 1e-6f);
        foreach (Enemy enemy in _enemies)
        {
            if (!enemy.IsHittable || enemy.Radius <= 0f || !enemy.StopsShots ||
                !Collision.SegmentVsSphere(from, to, enemy.HitCentre, shotRadius + enemy.Radius))
            {
                continue;
            }

            float along = Vector3.Dot(enemy.HitCentre - from, path) / lengthSquared;
            if (!enemy.IsShielded)
            {
                if (along < openAlong)
                {
                    open = enemy;
                    openAlong = along;
                }
            }
            else if (along < armourAlong)
            {
                armour = enemy;
                armourAlong = along;
            }
        }

        if (open is not null || armour is null)
        {
            return open;
        }

        // Only armour so far: if something open lies further along inside the armour's reach (the weak point deeper in
        // a boss's sphere), let the bolt fly on to it next step instead of glancing off the outside of the sphere.
        Vector3 reach = to + (Vector3.Normalize(path) * armour.Radius * 2f);
        foreach (Enemy enemy in _enemies)
        {
            if (enemy.IsHittable && enemy.Radius > 0f && enemy.StopsShots && !enemy.IsShielded &&
                Collision.SegmentVsSphere(to, reach, enemy.HitCentre, shotRadius + enemy.Radius))
            {
                return null;
            }
        }

        return armour;
    }

    /// <summary>A charge shot bursts on impact, also hurting anything close by.</summary>
    private void ChargeSplash(Vector3 position, Enemy? direct)
    {
        int splash = Math.Max(1, Tuning.ChargeShotDamage / 2);
        foreach (Enemy enemy in _enemies)
        {
            if (enemy != direct && enemy.IsActive && enemy.StopsShots &&
                Vector3.Distance(enemy.HitCentre, position) < ChargeSplashRadius + enemy.Radius)
            {
                enemy.TakeDamage(splash);
            }
        }

        Explosions.Explode(position, Vector3.Zero, 2f);
        Sounds.Play(Sfx.ExplosionSmall, 1f, 0.8f);
    }

    /// <summary>The armoured hull (or crate) a shot ran into, if any.</summary>
    private Enemy? HitsSolid(Vector3 railPosition, float radius)
    {
        foreach (Enemy enemy in _enemies)
        {
            if (!enemy.IsActive || enemy.Solids is not { } solids)
            {
                continue;
            }

            foreach (Box3 box in solids)
            {
                if (Collision.SphereVsAabb(railPosition, radius, box, out _))
                {
                    return enemy;
                }
            }
        }

        return null;
    }

    private bool HitsScenery(Vector3 railPosition, float radius)
    {
        Vector3 world = RailSpace.ToWorld(_rail, railPosition);
        return (HasGround && world.Y < 0f) || _props.TryCollide(world, radius, railPosition.Z, out _, out _, _context.Time);
    }

    /// <summary>
    /// Enemy shots against the player: deflected during a barrel roll, otherwise damage. Also clears
    /// away shots that have passed the player or gone into the ground.
    /// </summary>
    private bool HitPlayerWithEnemyShots(PlayerShip ship, Vector3 player, bool canBeHit)
    {
        float shipRadius = ship.Tuning.CollisionRadius;
        bool damaged = false;

        for (int i = Projectiles.Count - 1; i >= 0; i--)
        {
            ref Projectile shot = ref Projectiles[i];
            if (shot.Owner != ProjectileOwner.Enemy)
            {
                continue;
            }

            // Gone once it's well behind and not catching up (shots fired from behind are still on their way).
            bool behind = shot.Position.Z < player.Z - EnemyShotBehind;
            bool catchingUp = shot.Velocity.Z > ship.Speed + 1f && shot.Position.Z > player.Z - EnemyShotFarBehind;
            if ((behind && !catchingUp) || (HasGround && RailSpace.ToWorld(_rail, shot.Position).Y < -1f))
            {
                Projectiles.RemoveAt(i);
                continue;
            }

            if (!canBeHit)
            {
                continue;
            }

            if (ship.IsDeflecting &&
                Collision.SegmentVsSphere(shot.Previous, shot.Position, player, shot.Radius + shipRadius + Tuning.DeflectReach))
            {
                Deflect(ref shot, ship.Speed);
                continue;
            }

            if (ship.IsInvulnerable ||
                !Collision.SegmentVsSphere(shot.Previous, shot.Position, player, shot.Radius + shipRadius))
            {
                continue;
            }

            if (ship.ApplyHit(Vector2.Zero, 0f, shot.ShieldDamage))
            {
                damaged = true;
                Sounds.Play(Sfx.PlayerHit);
            }

            Explosions.Spark(shot.Position, new Vector3(0f, 0f, ship.Speed), 1.2f);
            Projectiles.RemoveAt(i);
        }

        return damaged;
    }

    /// <summary>Turns an enemy bolt into a player shot flying back roughly the way it came.</summary>
    private void Deflect(ref Projectile shot, float playerSpeed)
    {
        Vector3 relative = shot.Velocity - new Vector3(0f, 0f, playerSpeed);
        var outward = new Vector3(-relative.X, -relative.Y + 2f, MathF.Abs(relative.Z) + 10f);

        shot.Owner = ProjectileOwner.Player;
        shot.Kind = ProjectileKind.Deflected;
        shot.Damage = Tuning.DeflectedDamage;
        shot.ShieldDamage = 0f;
        shot.Velocity = (Vector3.Normalize(outward) * Tuning.DeflectedSpeed) + new Vector3(0f, 0f, playerSpeed);
        shot.Life = DeflectedLife;

        Explosions.Spark(shot.Position, new Vector3(0f, 0f, playerSpeed), 1f);
        Sounds.Play(Sfx.Deflect, 1f, 0.9f + (_random.NextSingle() * 0.2f));
    }

    /// <summary>Flying into an enemy hurts both of you.</summary>
    private bool RamEnemies(PlayerShip ship, Vector3 player)
    {
        float shipRadius = ship.Tuning.CollisionRadius;
        bool damaged = false;

        foreach (Enemy enemy in _enemies)
        {
            if (!enemy.IsHittable || enemy.Solids is not null || enemy.Radius <= 0f ||
                !enemy.TouchesPlayer(player, shipRadius))
            {
                continue;
            }

            float damage = enemy.ContactDamage >= 0f ? enemy.ContactDamage : Tuning.RamDamage;
            if (enemy.DiesOnContact)
            {
                enemy.Detonate();
            }
            else
            {
                enemy.TakeDamage(Tuning.RamDamageToEnemy);
            }

            var push = new Vector2(player.X - enemy.Position.X, player.Y - enemy.Position.Y);
            if (push.LengthSquared() < 1e-4f)
            {
                push = Vector2.UnitY;
            }

            if (ship.ApplyHit(push, 0.5f, damage))
            {
                damaged = true;
                Sounds.Play(Sfx.PlayerHit);
            }
        }

        return damaged;
    }

    // ---- Kills, drops and pickups -------------------------------------------------------------

    private (int Kills, bool Big) RemoveFinishedEnemies(PlayerShip ship)
    {
        int kills = 0;
        bool big = false;

        for (int i = _enemies.Count - 1; i >= 0; i--)
        {
            Enemy enemy = _enemies[i];
            if (enemy.IsActive)
            {
                continue;
            }

            bool destroyed = enemy.IsDestroyed;
            bool byPlayer = destroyed && enemy.LastHitByPlayer;

            // A wingmate's kill breaks the formation bonus just like a fly-off does.
            bool fullShootDown = enemy.Group?.MemberGone(byPlayer) ?? false;

            if (destroyed)
            {
                if (byPlayer && enemy.CountsAsHit)
                {
                    kills++;
                    Hits++;
                }

                enemy.OnDestroyed(_context);

                float size = enemy.ExplosionSize;
                Explosions.Explode(enemy.Position, enemy.Velocity, size);
                bool large = size >= BigExplosionSize;
                big |= large;
                Sounds.Play(large ? Sfx.ExplosionLarge : Sfx.ExplosionSmall, 1f, 0.9f + (_random.NextSingle() * 0.2f));

                PickupKind? drop = byPlayer ? ChooseDrop(enemy, fullShootDown) : null;
                if (drop is { } kind)
                {
                    if (kind == PickupKind.LaserUpgrade && ship.LaserTier == LaserTier.Plasma)
                    {
                        kind = PickupKind.LargeShield;
                    }

                    _pickups.Add(new Pickup(kind, enemy.Position));
                }
            }
            else if (enemy.ExplodesWhenLeaving || enemy.Detonated)
            {
                float size = MathF.Max(1f, enemy.ExplosionSize);
                Explosions.Explode(enemy.Position, enemy.Velocity, size);
                bool large = size >= BigExplosionSize;
                big |= large;
                Sounds.Play(large ? Sfx.ExplosionLarge : Sfx.ExplosionSmall);
            }

            _enemies.RemoveAt(i);
        }

        return (kills, big);
    }

    private PickupKind? ChooseDrop(Enemy enemy, bool fullShootDown)
    {
        if (fullShootDown && enemy.Group?.Wave.Bonus is { } bonus)
        {
            return bonus;
        }

        if (enemy.Drop is { } drop && _random.NextSingle() < drop.Chance)
        {
            return drop.Kind;
        }

        return null;
    }

    private void UpdatePickups(float deltaSeconds, PlayerShip ship, Vector3 player, bool canCollect)
    {
        float reach = Tuning.PickupRadius + ship.Tuning.CollisionRadius;

        for (int i = _pickups.Count - 1; i >= 0; i--)
        {
            Pickup pickup = _pickups[i] with { Age = _pickups[i].Age + deltaSeconds };

            if (canCollect && Vector3.Distance(pickup.Position, player) < reach)
            {
                Collect(pickup.Kind, ship);
                _pickups.RemoveAt(i);
            }
            else if (pickup.Position.Z < player.Z - PickupBehind)
            {
                _pickups.RemoveAt(i);
            }
            else
            {
                _pickups[i] = pickup;
            }
        }
    }

    private void Collect(PickupKind kind, PlayerShip ship)
    {
        switch (kind)
        {
            case PickupKind.SmallShield:
                ship.RestoreShield(Tuning.SmallShieldAmount);
                Sounds.Play(Sfx.ShieldPickup);
                break;
            case PickupKind.LargeShield:
                ship.RestoreShield(Tuning.LargeShieldAmount);
                Sounds.Play(Sfx.ShieldPickup, 1f, 0.8f);
                break;
            case PickupKind.Bomb:
                BombsCollected++;
                Sounds.Play(Sfx.BombPickup);
                break;
            default:
                LaserTier before = ship.LaserTier;
                ship.UpgradeLaser();
                Sounds.Play(Sfx.LaserUpgrade);
                if (ship.LaserTier != before)
                {
                    // The ship's computer announces the new guns.
                    Sounds.Play(ship.LaserTier == LaserTier.Plasma ? Sfx.VoicePlasmaLasers : Sfx.VoiceTwinLasers);
                }

                break;
        }
    }
}
