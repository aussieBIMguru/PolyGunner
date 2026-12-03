using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.World;

namespace PolyGunner.Tests.Combat;

/// <summary>Shared set-up: a long straight rail at height 8 with no props, so rail space is easy to reason about.</summary>
internal static class Arena
{
    public const float Step = 1f / 60f;

    public static RailPath StraightRail() => new([new Vector3(0f, 8f, 0f), new Vector3(0f, 8f, -6000f)]);

    public static CombatWorld World(IEnumerable<Wave>? waves = null, WeaponTuning? tuning = null) =>
        new(StraightRail(), new PropField([]), waves ?? [], tuning);

    /// <summary>Runs ship and combat together for <paramref name="steps"/> steps.</summary>
    public static void Run(CombatWorld world, PlayerShip ship, int steps, Func<int, bool>? fire = null)
    {
        for (int i = 0; i < steps; i++)
        {
            ship.Update(Step, FlightControls.None);
            world.Update(Step, ship, fire?.Invoke(i) ?? false);
        }
    }

    /// <summary>Fire held for one step, then released, every <paramref name="period"/> steps.</summary>
    public static Func<int, bool> Tap(int period = 8) => i => i % period == 0;
}

public class SweptCollisionTests
{
    [Fact]
    public void FastShot_StepsOverTarget_StillHits()
    {
        // 5 units per step past a sphere of radius 1: the endpoints alone would miss.
        Assert.True(Collision.SegmentVsSphere(new Vector3(0f, 0f, -2.5f), new Vector3(0f, 0f, 2.5f), Vector3.Zero, 1f));
    }

    [Fact]
    public void Segment_PassingWide_Misses()
    {
        Assert.False(Collision.SegmentVsSphere(new Vector3(3f, 0f, -5f), new Vector3(3f, 0f, 5f), Vector3.Zero, 1f));
    }
}

public class ProjectilePoolTests
{
    [Fact]
    public void Update_MovesAndExpires()
    {
        var pool = new ProjectilePool();
        pool.Spawn(new Projectile { Velocity = new Vector3(0f, 0f, 10f), Life = 0.1f });

        pool.Update(0.05f);
        Assert.Equal(1, pool.Count);
        Assert.Equal(0.5f, pool[0].Position.Z, 4);
        Assert.Equal(0f, pool[0].Previous.Z, 4);

        pool.Update(0.06f);
        Assert.Equal(0, pool.Count);
    }

    [Fact]
    public void Spawn_WhenFull_IsDropped()
    {
        var pool = new ProjectilePool(capacity: 2);

        Assert.True(pool.Spawn(new Projectile { Life = 1f }));
        Assert.True(pool.Spawn(new Projectile { Life = 1f }));
        Assert.False(pool.Spawn(new Projectile { Life = 1f }));
    }
}

public class PlayerGunTests
{
    private const float Step = Arena.Step;

    [Fact]
    public void Press_FiresOnce()
    {
        var gun = new PlayerGun(new WeaponTuning());

        Assert.True(gun.Update(Step, true).HasFlag(GunActions.Laser));
        Assert.False(gun.Update(Step, true).HasFlag(GunActions.Laser));
    }

    [Fact]
    public void TapDuringCooldown_IsBufferedAndFiresWhenReady()
    {
        var gun = new PlayerGun(new WeaponTuning { FireInterval = 0.1f });
        gun.Update(Step, true);
        gun.Update(Step, false);

        Assert.False(gun.Update(Step, true).HasFlag(GunActions.Laser)); // still cooling down

        bool fired = false;
        for (int i = 0; i < 10 && !fired; i++)
        {
            fired = gun.Update(Step, false).HasFlag(GunActions.Laser);
        }

        Assert.True(fired);
    }

    [Fact]
    public void Hold_ChargesThenReleaseFiresChargeShot()
    {
        var tuning = new WeaponTuning { ChargeDelay = 0.2f, ChargeTime = 0.5f };
        var gun = new PlayerGun(tuning);
        GunActions seen = GunActions.None;

        for (int i = 0; i < 60; i++)
        {
            seen |= gun.Update(Step, true);
        }

        Assert.True(gun.IsCharged);
        Assert.True(seen.HasFlag(GunActions.ChargeStarted));
        Assert.True(seen.HasFlag(GunActions.ChargeReady));
        Assert.True(gun.Update(Step, false).HasFlag(GunActions.ChargeShot));
        Assert.False(gun.IsCharging);
    }

    [Fact]
    public void EarlyRelease_DoesNotFireChargeShot()
    {
        var gun = new PlayerGun(new WeaponTuning { ChargeDelay = 0.1f, ChargeTime = 1f });

        for (int i = 0; i < 20; i++)
        {
            gun.Update(Step, true);
        }

        GunActions release = gun.Update(Step, false);
        Assert.False(release.HasFlag(GunActions.ChargeShot));
        Assert.True(release.HasFlag(GunActions.ChargeCancelled));
    }
}

public class LaserTests
{
    [Fact]
    public void Tiers_FireOneOrTwoBolts()
    {
        foreach ((LaserTier tier, int bolts) in new[] { (LaserTier.Single, 1), (LaserTier.Twin, 2), (LaserTier.Hyper, 2) })
        {
            CombatWorld world = Arena.World();
            var ship = new PlayerShip { LaserTier = tier };

            world.Update(Arena.Step, ship, fireHeld: true);

            Assert.Equal(bolts, world.Projectiles.Count);
        }
    }

    [Fact]
    public void Hyper_HitsHarder()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { LaserTier = LaserTier.Hyper };

        world.Update(Arena.Step, ship, fireHeld: true);

        Assert.All(world.Projectiles.Active.ToArray(), p => Assert.Equal(world.Tuning.HyperDamage, p.Damage));
    }

    [Fact]
    public void Laser_DestroysEnemyAhead_AndCountsHit()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        world.Add(new DummyEnemy(new Vector3(0f, 0f, 40f)));

        Arena.Run(world, ship, 30, fire: i => i == 0);

        Assert.Empty(world.Enemies);
        Assert.Equal(1, world.Hits);
        Assert.NotEmpty(world.Explosions.Shards);
        Assert.Contains(world.Sounds.Requests, r => r.Sound == Sfx.ExplosionSmall);
    }

    [Fact]
    public void Laser_MissesEnemyOffToTheSide()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        world.Add(new DummyEnemy(new Vector3(8f, 0f, 40f)));

        Arena.Run(world, ship, 30, fire: i => i == 0);

        Assert.Single(world.Enemies);
        Assert.Equal(0, world.Hits);
    }

    [Fact]
    public void Laser_StoppedByGround()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();

        // Spawn a bolt heading straight down: the rail is 8 units up.
        world.Projectiles.Spawn(new Projectile
        {
            Owner = ProjectileOwner.Player,
            Position = new Vector3(0f, -7.5f, 5f), // ground is 8 below the rail; one step takes it under
            Velocity = new Vector3(0f, -100f, 0f),
            Radius = 0.4f,
            Damage = 1,
            Life = 1f,
        });

        world.Update(Arena.Step, ship, false);

        Assert.Equal(0, world.Projectiles.Count);
    }
}

public class EnemyShotTests
{
    private static Projectile ShotAtPlayer(float z = 6f) => new()
    {
        Kind = ProjectileKind.EnemyBolt,
        Owner = ProjectileOwner.Enemy,
        Position = new Vector3(0f, 0f, z),
        Velocity = Vector3.Zero, // world-stationary: the player flies into it
        Radius = 0.7f,
        ShieldDamage = 10f,
        Life = 5f,
    };

    [Fact]
    public void EnemyShot_DamagesPlayer()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        world.Projectiles.Spawn(ShotAtPlayer());

        Arena.Run(world, ship, 30);

        Assert.Equal(ship.Tuning.MaxShield - 10f, ship.Shield);
        Assert.Contains(world.Sounds.Requests, r => r.Sound == Sfx.PlayerHit);
    }

    [Fact]
    public void BarrelRoll_DeflectsShot_NoDamage()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        world.Projectiles.Spawn(ShotAtPlayer(z: 4f));
        Assert.True(ship.BarrelRoll.TryStart(1));

        Arena.Run(world, ship, 20);

        Assert.Equal(ship.Tuning.MaxShield, ship.Shield);
        Assert.Equal(1, world.Projectiles.Count);
        Assert.Equal(ProjectileOwner.Player, world.Projectiles[0].Owner);
        Assert.Equal(ProjectileKind.Deflected, world.Projectiles[0].Kind);
        Assert.True(world.Projectiles[0].Position.Z > ship.RailDistance, "Deflected shot should fly back out ahead");
        Assert.Contains(world.Sounds.Requests, r => r.Sound == Sfx.Deflect);
    }

    [Fact]
    public void DeflectedShot_CanKillEnemies()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        world.Projectiles.Spawn(ShotAtPlayer(z: 4f));
        world.Add(new DummyEnemy(new Vector3(0f, 0f, 30f), radius: 4f));
        ship.BarrelRoll.TryStart(-1);

        Arena.Run(world, ship, 60);

        Assert.Equal(1, world.Hits);
    }

    [Fact]
    public void Shot_PassesThroughDuringInvulnerability()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        ship.ApplyHit(Vector2.Zero, 0f, 5f); // now invulnerable
        world.Projectiles.Spawn(ShotAtPlayer());

        Arena.Run(world, ship, 20);

        Assert.Equal(ship.Tuning.MaxShield - 5f, ship.Shield);
    }

    [Fact]
    public void RammingEnemy_HurtsBoth()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        var enemy = new DummyEnemy(new Vector3(0f, 0f, 0.5f), health: 5);
        world.Add(enemy);

        world.Update(Arena.Step, ship, false);

        Assert.True(ship.Shield < ship.Tuning.MaxShield);
        Assert.Equal(5 - world.Tuning.RamDamageToEnemy, enemy.Health);
    }
}

public class EnemyTests
{
    [Fact]
    public void Gunship_TakesSeveralHits()
    {
        var gunship = new Gunship(Vector3.Zero);

        for (int i = 0; i < gunship.MaxHealth - 1; i++)
        {
            Assert.False(gunship.TakeDamage(1));
        }

        Assert.True(gunship.HitFlash > 0f);
        Assert.True(gunship.TakeDamage(1));
        Assert.True(gunship.IsDestroyed);
        Assert.False(gunship.TakeDamage(1)); // already dead: no double kill
    }

    [Fact]
    public void Gunship_DropsLaserUpgrade_WhichRaisesTier()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        var gunship = new Gunship(new Vector3(0f, 0f, 20f));
        world.Add(gunship);

        gunship.TakeDamage(gunship.MaxHealth);
        world.Update(Arena.Step, ship, false);

        Pickup drop = Assert.Single(world.Pickups);
        Assert.Equal(PickupKind.LaserUpgrade, drop.Kind);

        Arena.Run(world, ship, 60); // fly through it
        Assert.Equal(LaserTier.Twin, ship.LaserTier);
        Assert.Empty(world.Pickups);
    }

    [Fact]
    public void LaserUpgradeAtHyper_BecomesLargeShield()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { LaserTier = LaserTier.Hyper };
        var gunship = new Gunship(new Vector3(0f, 0f, 20f));
        world.Add(gunship);

        gunship.TakeDamage(gunship.MaxHealth);
        world.Update(Arena.Step, ship, false);

        Assert.Equal(PickupKind.LargeShield, Assert.Single(world.Pickups).Kind);
    }

    [Fact]
    public void ShieldPickup_RestoresShield()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip(new FlightTuning { InvulnerableSeconds = 0f });
        ship.ApplyHit(Vector2.Zero, 0f, 50f);
        world.Add(new DummyEnemy(new Vector3(0f, 0f, 10f)) { DropOverride = (PickupKind.SmallShield, 1f) });

        world.Enemies[0].TakeDamage(1);
        Arena.Run(world, ship, 30);

        Assert.Equal(ship.Tuning.MaxShield - 50f + world.Tuning.SmallShieldAmount, ship.Shield);
    }

    [Fact]
    public void Crash_DropsOneLaserTier()
    {
        var ship = new PlayerShip(new FlightTuning { InvulnerableSeconds = 0f }) { LaserTier = LaserTier.Hyper };

        ship.ApplyHit(Vector2.Zero, 0f, 500f);

        Assert.Equal(LaserTier.Twin, ship.LaserTier);
    }

    [Fact]
    public void Turret_SpawnsOnTheGround_AndFiresWhenInRange()
    {
        CombatWorld world = Arena.World([new Wave(0f, EnemyKind.Turret) { Offset = new Vector2(4f, 0f), Ahead = 100f }]);
        var ship = new PlayerShip();

        world.Update(Arena.Step, ship, false);
        Enemy turret = Assert.Single(world.Enemies);
        Assert.Equal(-8f + Turret.CentreHeight, turret.Position.Y, 2);

        Arena.Run(world, ship, 120);
        Assert.Contains(world.Projectiles.Active.ToArray(), p => p.Owner == ProjectileOwner.Enemy);
    }

    [Fact]
    public void Spinner_BurstsIntoRadialSpread_WhenClose()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        world.Add(new Spinner(new Vector3(0f, 0f, 30f)));

        Arena.Run(world, ship, 30);

        Assert.Empty(world.Enemies);
        Assert.Equal(Spinner.BurstCount, world.Projectiles.Active.ToArray().Count(p => p.Owner == ProjectileOwner.Enemy));
        Assert.Equal(0, world.Hits); // self-destruct isn't a kill
    }

    [Fact]
    public void Spinner_ShotDown_StillBursts()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        var spinner = new Spinner(new Vector3(0f, 0f, 120f));
        world.Add(spinner);

        spinner.TakeDamage(1);
        world.Update(Arena.Step, ship, false);

        Assert.Equal(1, world.Hits);
        Assert.Equal(Spinner.BurstCount, world.Projectiles.Count);
    }

    [Fact]
    public void Weaver_FiresOneAimedShot()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        world.Add(new Weaver(new Vector3(0f, 3f, 110f)));

        int maxEnemyShots = 0;
        for (int i = 0; i < 400; i++)
        {
            ship.Update(Arena.Step, FlightControls.None);
            world.Update(Arena.Step, ship, false);
            maxEnemyShots = Math.Max(maxEnemyShots, world.Projectiles.Active.ToArray().Count(p => p.Owner == ProjectileOwner.Enemy));
        }

        Assert.Equal(1, maxEnemyShots);
    }

    [Fact]
    public void Darts_FlyAcrossAndLeave()
    {
        CombatWorld world = Arena.World([new Wave(0f, EnemyKind.Dart) { Count = 3, Offset = new Vector2(-30f, 2f), Step = new Vector2(-4f, 0f), Direction = 1f }]);
        var ship = new PlayerShip();

        world.Update(Arena.Step, ship, false);
        Assert.Equal(3, world.Enemies.Count);

        Arena.Run(world, ship, 60 * 10);
        Assert.Empty(world.Enemies);
        Assert.Equal(0, world.Hits);
    }

    [Fact]
    public void FullShootDown_PaysOutWaveBonus()
    {
        CombatWorld world = Arena.World([new Wave(0f, EnemyKind.Dummy) { Count = 3, Offset = new Vector2(-6f, 0f), Step = new Vector2(6f, 0f), Ahead = 60f, Bonus = PickupKind.LargeShield }]);
        var ship = new PlayerShip();
        world.Update(Arena.Step, ship, false);

        foreach (Enemy enemy in world.Enemies)
        {
            enemy.TakeDamage(10);
        }

        world.Update(Arena.Step, ship, false);

        Assert.Equal(3, world.Hits);
        Assert.Equal(PickupKind.LargeShield, Assert.Single(world.Pickups).Kind);
    }

    [Fact]
    public void PartialShootDown_NoBonus()
    {
        CombatWorld world = Arena.World([new Wave(0f, EnemyKind.Dummy) { Count = 2, Offset = new Vector2(-6f, 0f), Step = new Vector2(12f, 0f), Ahead = 60f, Bonus = PickupKind.LargeShield }]);
        var ship = new PlayerShip();
        world.Update(Arena.Step, ship, false);

        world.Enemies[0].TakeDamage(10);
        world.Enemies[1].Leave();
        world.Update(Arena.Step, ship, false);

        Assert.Empty(world.Pickups);
    }
}

public class SpawnScriptTests
{
    [Fact]
    public void Advance_ReturnsEachWaveOnceInOrder()
    {
        var script = new SpawnScript([new Wave(300f, EnemyKind.Dart), new Wave(100f, EnemyKind.Weaver), new Wave(200f, EnemyKind.Spinner)]);

        Assert.Empty(script.Advance(50f));
        Assert.Equal([EnemyKind.Weaver], script.Advance(150f).Select(w => w.Kind));
        Assert.Equal([EnemyKind.Spinner, EnemyKind.Dart], script.Advance(400f).Select(w => w.Kind).ToArray());
        Assert.Empty(script.Advance(500f));
    }

    [Fact]
    public void Reset_SkipsWavesBeforeDistance()
    {
        var script = new SpawnScript([new Wave(100f, EnemyKind.Dart), new Wave(200f, EnemyKind.Dart)]);
        script.Advance(1000f);

        script.Reset(150f);

        Assert.Single(script.Advance(1000f));
    }

    [Fact]
    public void World_SpawnsWaveWhenPlayerReachesTrigger()
    {
        CombatWorld world = Arena.World([new Wave(20f, EnemyKind.Weaver) { Count = 2 }]);
        var ship = new PlayerShip();

        Arena.Run(world, ship, 20); // ~13 units at cruise
        Assert.Empty(world.Enemies);

        Arena.Run(world, ship, 20);
        Assert.Equal(2, world.Enemies.Count);
        Assert.All(world.Enemies, e => Assert.True(e.Position.Z > ship.RailDistance + 100f));
    }

    [Fact]
    public void TestCourse_HasEveryEnemyKind_WithinTheRail()
    {
        IReadOnlyList<Wave> waves = TestCourseWaves.Create();
        float length = RailPath.CreateTestCourse().Length;

        foreach (EnemyKind kind in new[] { EnemyKind.Dart, EnemyKind.Weaver, EnemyKind.Turret, EnemyKind.Spinner, EnemyKind.Gunship })
        {
            Assert.Contains(waves, w => w.Kind == kind);
        }

        Assert.All(waves, w => Assert.InRange(w.At, 0f, length - 500f));
    }

    [Fact]
    public void Reset_ClearsTheField()
    {
        CombatWorld world = Arena.World([new Wave(0f, EnemyKind.Gunship)]);
        var ship = new PlayerShip();
        Arena.Run(world, ship, 10, Arena.Tap());

        world.Reset();

        Assert.Empty(world.Enemies);
        Assert.Equal(0, world.Projectiles.Count);
        Assert.Equal(0, world.Hits);
        Assert.Equal(0, world.Script.NextIndex);
    }
}
