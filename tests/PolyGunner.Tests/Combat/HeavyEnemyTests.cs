using System.Numerics;
using PolyGunner.Engine.Physics;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;

namespace PolyGunner.Tests.Combat;

public class HeavyEnemyTests
{
    private static int Count<T>(CombatWorld world) where T : Enemy => world.Enemies.OfType<T>().Count(e => e.IsActive);

    private static int EnemyShots(CombatWorld world, ProjectileKind? kind = null) =>
        world.Projectiles.Active.ToArray().Count(p => p.Owner == ProjectileOwner.Enemy && (kind is null || p.Kind == kind));

    [Fact]
    public void Splitter_BreaksIntoThreeShards_WhenShotDown()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        var splitter = new Splitter(new Vector3(0f, 2f, 60f));
        world.Add(splitter);
        world.Update(Arena.Step, ship, false);

        splitter.TakeDamage(99);
        Arena.Run(world, ship, 2);

        Assert.Equal(1, world.Hits);
        Assert.Equal(Splitter.ShardCount, Count<SplitterShard>(world));
    }

    [Fact]
    public void Kamikaze_ShotDown_LungesAtThePlayer()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip(new FlightTuning { InvulnerableSeconds = 0f });
        var kamikaze = new Kamikaze(new Vector3(0f, 0f, 30f));
        world.Add(kamikaze);
        world.Update(Arena.Step, ship, false);

        kamikaze.TakeDamage(99);
        Arena.Run(world, ship, 2);
        KamikazeWreck wreck = Assert.Single(world.Enemies.OfType<KamikazeWreck>());

        // The wreck can't be shot off course; it comes straight in and hits.
        Assert.False(wreck.TakeDamage(5));
        Arena.Run(world, ship, 120);

        Assert.True(ship.Shield < ship.Tuning.MaxShield);
        Assert.Equal(0, Count<KamikazeWreck>(world));
    }

    [Fact]
    public void PlasmaBomb_ThrowsARing_WhenThePlayerGetsClose()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        world.Add(new PlasmaBomb(new Vector3(0f, 0f, PlasmaBomb.TriggerRange + 30f)));

        Arena.Run(world, ship, 10);
        Assert.Equal(0, EnemyShots(world));

        Arena.Run(world, ship, 60);
        Assert.Equal(PlasmaBomb.RingCount, EnemyShots(world, ProjectileKind.EnemyPlasma));
        Assert.Equal(0, world.Hits); // going off isn't a kill
    }

    [Fact]
    public void PlasmaBaller_ThrowsPlasma_AsThePlayerApproaches()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        world.Add(new PlasmaBaller(new Vector3(0f, 2f, 140f)));

        Arena.Run(world, ship, 60 * 3);

        Assert.True(EnemyShots(world, ProjectileKind.EnemyPlasma) >= PlasmaBaller.BallsPerVolley);
    }

    [Fact]
    public void Missile_TurnsTowardThePlayer()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var missile = new Missile(new Vector3(12f, 4f, 70f), new Vector3(0f, 0f, -world.Tuning.MissileSpeed), world.Tuning);
        world.Add(missile);

        Arena.Run(world, ship, 45);

        Assert.True(MathF.Abs(missile.Position.X) < 12f);
        Assert.True(missile.Position.Y < 4f);
    }

    [Fact]
    public void MissileLauncher_LaunchesTorpedoes()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        world.Add(new MissileLauncher(new Vector3(5f, -8f + MissileLauncher.CentreHeight, 120f), firstLaunchDelay: 0.2f));

        Arena.Run(world, ship, 60);

        Assert.True(Count<Missile>(world) >= 1);
    }

    [Fact]
    public void Robot_DropsItsCrates_WhichLandAndBlockTheWay()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var robot = new Robot(new Vector3(-28f, -8f + Robot.BodyHeight, 80f), direction: 1f);
        world.Add(robot);

        bool sawLandedCrate = false;
        bool crateWasSolid = false;
        for (int i = 0; i < 60 * 14 && robot.CratesLeft > 0 || i < 60 * 3; i++)
        {
            ship.Update(Arena.Step, FlightControls.None);
            world.Update(Arena.Step, ship, false);
            foreach (Crate crate in world.Enemies.OfType<Crate>().Where(c => c.HasLanded))
            {
                sawLandedCrate = true;
                crateWasSolid |= world.TryCollideSolids(crate.Position + new Vector3(0f, Crate.HalfSize + 0.5f, 0f), 1f, out _);
                Assert.Equal(-8f + Crate.HalfSize, crate.Position.Y, 1);
            }
        }

        Assert.Equal(0, robot.CratesLeft);
        Assert.True(sawLandedCrate);
        Assert.True(crateWasSolid);
    }

    [Fact]
    public void Turret_FiresBackAtThePlayer_OnceTheyGoPast()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        world.Add(new Turret(new Vector3(4f, -8f + Turret.CentreHeight, 20f)));

        // Fly past it, then watch for shots coming from behind.
        bool shotFromBehind = false;
        for (int i = 0; i < 60 * 3; i++)
        {
            ship.Update(Arena.Step, FlightControls.None);
            world.Update(Arena.Step, ship, false);
            shotFromBehind |= world.Projectiles.Active.ToArray().Any(p => p.Owner == ProjectileOwner.Enemy && p.Position.Z < ship.RailDistance - 5f && p.Velocity.Z > ship.Speed);
        }

        Assert.True(shotFromBehind);
    }

    [Fact]
    public void ShotsFromBehind_AreKeptWhileCatchingUp()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        world.Projectiles.Spawn(new Projectile
        {
            Kind = ProjectileKind.EnemyBolt,
            Owner = ProjectileOwner.Enemy,
            Position = new Vector3(0f, 0f, -40f),
            Velocity = new Vector3(0f, 0f, ship.Speed + 30f),
            Radius = 0.7f,
            ShieldDamage = 10f,
            Life = 5f,
        });

        Arena.Run(world, ship, 10);

        Assert.Equal(1, EnemyShots(world));
    }

    [Fact]
    public void HitRate_CountsShotsFiredAndShotsThatStruck()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip();
        world.Add(new DummyEnemy(new Vector3(0f, 0f, 40f), health: 1000));

        Arena.Run(world, ship, 60, Arena.Tap(10));

        Assert.True(world.ShotsFired > 0);
        Assert.True(world.ShotsHit > 0);
        Assert.InRange(world.HitRate, 0.01f, 1f);
    }
}

public class CapitalShipTests
{
    private static (CombatWorld World, PlayerShip Ship, CapitalShip Hull) Fleet()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var hull = new CapitalShip(new Vector3(22f, 2f, 200f), seed: 5);
        world.Add(hull);
        Arena.Run(world, ship, 2);
        return (world, ship, hull);
    }

    [Fact]
    public void IsBuiltFromItsSeed_WithWindowsAndGunsOnTheSideFacingThePlayer()
    {
        (CombatWorld world, _, CapitalShip hull) = Fleet();

        Assert.InRange(hull.WindowsLeft, 3, 5);
        Assert.Contains(hull.Parts, p => p.Kind == EnemyKind.MountedTurret);
        Assert.All(hull.Parts, p => Assert.True(p.Position.X < hull.Position.X)); // on the inside face
        Assert.All(hull.Parts, p => Assert.Contains(p, world.Enemies));

        var twin = new CapitalShip(new Vector3(22f, 2f, 200f), seed: 5);
        Assert.Equal(hull.Size, twin.Size);
    }

    [Fact]
    public void Hull_IsArmour_ButSolid()
    {
        (CombatWorld world, _, CapitalShip hull) = Fleet();

        Assert.False(hull.TakeDamage(50));
        Assert.True(world.TryCollideSolids(hull.Position - new Vector3(hull.Size.X * 0.5f - 0.5f, 0f, 0f), 1f, out CollisionHit hit));
        Assert.True(hit.Penetration > 0f);
    }

    [Fact]
    public void ShootingOutEveryWindow_SinksIt_AndSilencesItsGuns()
    {
        (CombatWorld world, PlayerShip ship, CapitalShip hull) = Fleet();
        List<Enemy> guns = [.. hull.Parts.Where(p => p.Kind != EnemyKind.Window)];

        foreach (Enemy window in hull.Parts.Where(p => p.Kind == EnemyKind.Window).ToList())
        {
            window.TakeDamage(99);
        }

        Arena.Run(world, ship, 3);

        Assert.True(hull.IsDestroyed);
        Wreckage wreck = Assert.Single(world.Enemies.OfType<Wreckage>(), w => w.MeshKind == EnemyKind.CapitalShip);
        Assert.All(guns, g => Assert.True(g.IsDisabled));
        Assert.All(guns, g => Assert.Same(wreck, g.Parent));

        float startY = wreck.Position.Y;
        Arena.Run(world, ship, 60);
        Assert.True(wreck.Position.Y < startY - 1f);
    }
}
