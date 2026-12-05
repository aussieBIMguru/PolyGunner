using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Meshes;

namespace PolyGunner.Tests.Combat;

public class Round7EnemyTests
{
    /// <summary>Rail-space height of the ground on the test rail.</summary>
    private const float Ground = -8f;

    private static int Count<T>(CombatWorld world) where T : Enemy => world.Enemies.OfType<T>().Count(e => e.IsActive);

    private static int EnemyShots(CombatWorld world, ProjectileKind? kind = null) =>
        world.Projectiles.Active.ToArray().Count(p => p.Owner == ProjectileOwner.Enemy && (kind is null || p.Kind == kind));

    /// <summary>Runs until <paramref name="done"/> holds (or <paramref name="maxSeconds"/> pass); true if it held.</summary>
    private static bool RunUntil(CombatWorld world, PlayerShip ship, Func<bool> done, float maxSeconds)
    {
        for (int i = 0; i < maxSeconds * 60f; i++)
        {
            if (done())
            {
                return true;
            }

            Arena.Run(world, ship, 1);
        }

        return done();
    }

    // ---- Stealth ship -----------------------------------------------------------------------------------

    [Fact]
    public void StealthShip_ShotsPassThrough_WhileCloaked()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var stealth = new StealthShip(new Vector3(0f, 2f, 60f));
        world.Add(stealth);
        Arena.Run(world, ship, 1);

        Assert.Equal(StealthPhase.Cloaked, stealth.Phase);
        Assert.False(stealth.IsVisible);
        Assert.False(stealth.StopsShots);
        Assert.False(stealth.TakeDamage(1));

        world.Projectiles.Spawn(new Projectile
        {
            Kind = ProjectileKind.Laser,
            Owner = ProjectileOwner.Player,
            Position = stealth.Position - new Vector3(0f, 0f, 3f),
            Velocity = new Vector3(0f, 0f, 400f),
            Radius = 0.4f,
            Damage = 1f,
            Life = 1f,
        });
        Arena.Run(world, ship, 1);

        Assert.Equal(stealth.MaxHealth, stealth.Health);
        Assert.Contains(world.Projectiles.Active.ToArray(), p => p.Owner == ProjectileOwner.Player);
    }

    [Fact]
    public void StealthShip_ShowsItself_ThenCanBeHit_AndFires()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var stealth = new StealthShip(new Vector3(0f, 2f, 60f), seed: 3);
        world.Add(stealth);

        Assert.True(RunUntil(world, ship, () => stealth.IsSolid, 6f));
        Assert.True(stealth.IsVisible);
        Assert.True(stealth.StopsShots);
        Assert.False(stealth.TakeDamage(1));
        Assert.Equal(stealth.MaxHealth - 1, stealth.Health);

        Arena.Run(world, ship, (int)(StealthShip.VisibleSeconds * 60f));
        Assert.True(EnemyShots(world, ProjectileKind.EnemyBolt) >= 1);

        // It goes again once the window closes.
        Assert.True(RunUntil(world, ship, () => stealth.Phase == StealthPhase.Cloaked, 2f));
    }

    [Fact]
    public void StealthShip_SlipsAway_AfterAWhile()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var stealth = new StealthShip(new Vector3(0f, 2f, 60f));
        world.Add(stealth);

        Arena.Run(world, ship, (int)((StealthShip.StayTime + 8f) * 60f));

        Assert.False(stealth.IsActive);
        Assert.False(stealth.IsDestroyed);
    }

    // ---- Missile tank -----------------------------------------------------------------------------------

    [Fact]
    public void MissileTank_HidesItsWeakPoint_UntilItHasLaunched_ThenShowsIt()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var tank = new MissileTank(new Vector3(0f, Ground + MissileTank.CentreHeight, 70f), firstLaunchDelay: 0.5f);
        world.Add(tank);
        Arena.Run(world, ship, 2);

        TankWeakPoint weakPoint = Assert.IsType<TankWeakPoint>(tank.WeakPoint);
        Assert.Contains(weakPoint, world.Enemies);
        Assert.False(weakPoint.IsOpen);
        Assert.False(weakPoint.IsVisible);
        Assert.False(weakPoint.TakeDamage(1));
        Assert.False(tank.TakeDamage(5)); // armour

        Assert.True(RunUntil(world, ship, () => tank.Launches >= 1, 3f));
        Assert.False(tank.IsRevealed);
        Assert.True(Count<Missile>(world) >= 1);

        Assert.True(RunUntil(world, ship, () => tank.IsRevealed, 12f));
        Assert.True(tank.Launches >= MissileTank.LaunchesPerReveal);
        Assert.True(weakPoint.IsVisible);
        Assert.True(weakPoint.StopsShots);
    }

    [Fact]
    public void MissileTank_DestroyingTheWeakPoint_DestroysTheTank()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var tank = new MissileTank(new Vector3(0f, Ground + MissileTank.CentreHeight, 70f), firstLaunchDelay: 0.5f);
        world.Add(tank);
        Assert.True(RunUntil(world, ship, () => tank.IsRevealed, 14f));

        TankWeakPoint weakPoint = tank.WeakPoint!;
        for (int i = 0; i < TankWeakPoint.WeakPointHealth; i++)
        {
            weakPoint.TakeDamage(1);
        }

        Arena.Run(world, ship, 3);

        Assert.True(weakPoint.IsDestroyed);
        Assert.True(tank.IsDestroyed);
        Assert.Equal(1, world.Hits); // the tank takes the kill, not both
    }

    [Fact]
    public void MissileTanks_HoldTheirFormation_OnTheGround()
    {
        RailPath rail = Arena.StraightRail();
        var wave = new Wave(0f, EnemyKind.MissileTank) { Count = 3, Offset = new Vector2(-8f, 0f), Step = new Vector2(8f, 0f), Ahead = 120f };
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        List<MissileTank> tanks = [.. SpawnScript.CreateMembers(wave, 0f, rail).Cast<MissileTank>()];
        tanks.ForEach(world.Add);

        Arena.Run(world, ship, 60 * 6);

        Assert.All(tanks, t => Assert.Equal(Ground + MissileTank.CentreHeight, t.Position.Y, 1));
        Assert.All(tanks, t => Assert.InRange(world.Context.AheadOfPlayer(t.Position), 45f, 75f));
        Assert.Equal(8f, tanks[1].Position.X - tanks[0].Position.X, 1);
        Assert.Equal(8f, tanks[2].Position.X - tanks[1].Position.X, 1);
    }

    // ---- Butterfly ----------------------------------------------------------------------------------------

    [Fact]
    public void Butterfly_ThrowsAPlasmaRing()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var butterfly = new Butterfly(new Vector3(0f, 3f, 60f));
        world.Add(butterfly);

        Arena.Run(world, ship, 60 * 3);

        Assert.True(butterfly.RingsFired >= 1);
        Assert.True(EnemyShots(world, ProjectileKind.EnemyPlasma) >= Butterfly.RingCount);
    }

    [Fact]
    public void Butterfly_FlapsThroughItsFrames()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var butterfly = new Butterfly(new Vector3(0f, 3f, 60f));
        world.Add(butterfly);
        var frames = new HashSet<int>();

        for (int i = 0; i < 60; i++)
        {
            Arena.Run(world, ship, 1);
            frames.Add(butterfly.Frame);
        }

        Assert.Equal(Butterfly.FlapFrames, frames.Count);
    }

    // ---- Missile asteroid -----------------------------------------------------------------------------------

    [Fact]
    public void MissileAsteroid_PodLaunchesMissiles_AndTheRockIsSolid()
    {
        CombatWorld world = Arena.World();
        world.HasGround = false;
        var ship = new PlayerShip { GodMode = true };
        var rock = new MissileAsteroid(new Vector3(4f, 2f, 110f), firstLaunchDelay: 0.3f);
        world.Add(rock);
        Arena.Run(world, ship, 2);

        AsteroidLauncher pod = Assert.IsType<AsteroidLauncher>(rock.Pod);
        Assert.Equal(MissileAsteroid.PodDistance, Vector3.Distance(rock.Position, pod.Position), 0);
        Assert.False(rock.TakeDamage(50));

        Assert.True(RunUntil(world, ship, () => pod.Launches >= 1, 2f));
        Arena.Run(world, ship, 2);
        Assert.True(Count<Missile>(world) >= 1);
    }

    [Fact]
    public void MissileAsteroid_ShootingThePod_DisarmsIt()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var rock = new MissileAsteroid(new Vector3(4f, 2f, 110f), firstLaunchDelay: 5f);
        world.Add(rock);
        Arena.Run(world, ship, 2);

        rock.Pod!.TakeDamage(99);
        Arena.Run(world, ship, 3);

        Assert.True(rock.IsDisarmed);
        Assert.False(rock.IsActive);
        Assert.Equal(1, world.Hits); // the pod is the kill; the rock just crumbles
        Arena.Run(world, ship, 60 * 6);
        Assert.Equal(0, Count<Missile>(world));
    }

    // ---- Helicopter -----------------------------------------------------------------------------------------

    [Fact]
    public void Helicopter_Rotor_IsAWideThinDisc()
    {
        var heli = new Helicopter(new Vector3(0f, 0f, 40f));
        Vector3 rotor = heli.RotorCentre;
        const float ShipRadius = 1f;

        // Out at the rotor's edge, level with it: cut. Well below it, or clear above: missed.
        Assert.True(heli.Reaches(rotor + new Vector3(Helicopter.RotorRadius - 0.5f, 0f, 0f), ShipRadius));
        Assert.True(heli.Reaches(rotor + new Vector3(0f, 0.3f, -5f), ShipRadius));
        Assert.False(heli.Reaches(rotor + new Vector3(5f, -8f, 0f), ShipRadius));
        Assert.False(heli.Reaches(rotor + new Vector3(0f, -9f, 0f), ShipRadius));
        Assert.False(heli.Reaches(rotor + new Vector3(5f, 2.5f, 0f), ShipRadius));
    }

    [Fact]
    public void Helicopter_WindsUp_ThenLungesItsRotorThroughThePlayer()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var heli = new Helicopter(new Vector3(6f, 4f, 60f), firstLungeDelay: 0.5f);
        world.Add(heli);

        Assert.True(RunUntil(world, ship, () => heli.State == HeliState.WindUp, 2f));
        Assert.True(RunUntil(world, ship, () => heli.State == HeliState.Lunge, Helicopter.WindUpSeconds + 0.2f));

        bool bodyHit = false;
        float radius = ship.Tuning.CollisionRadius;
        for (int i = 0; i < 60 * 4 && heli.State == HeliState.Lunge; i++)
        {
            Arena.Run(world, ship, 1);
            Vector3 player = RailSpace.Of(ship);
            bodyHit |= Vector3.Distance(player, heli.Position) <= heli.Radius + radius;
        }

        Assert.Equal(1, heli.Strikes); // one strike per pass, however long the rotor takes to sweep through
        Assert.False(bodyHit); // it was the rotor, not the body
        Assert.Equal(HeliState.Recover, heli.State);

        // And it comes round again.
        Assert.True(RunUntil(world, ship, () => heli.Lunges >= 2, 12f));
    }

    // ---- Dino -----------------------------------------------------------------------------------------------

    [Fact]
    public void Dino_MouthIsArmouredShut_AndHurtableOnlyWhenOpen_AndSpitsLava()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var dino = new Dino(new Vector3(0f, Ground + Dino.CentreHeight, 70f));
        world.Add(dino);
        Arena.Run(world, ship, 2);

        DinoMouth mouth = Assert.IsType<DinoMouth>(dino.Mouth);
        Assert.False(mouth.IsOpen);
        Assert.True(mouth.IsShielded);
        Assert.True(mouth.StopsShots); // shots spark off the shut jaw
        Assert.False(mouth.TakeDamage(1));
        Assert.False(dino.TakeDamage(5)); // armoured body

        Assert.True(RunUntil(world, ship, () => dino.IsJawOpen, 8f));
        Assert.True(mouth.IsOpen);
        Assert.False(mouth.TakeDamage(1));
        Assert.Equal(DinoMouth.MouthHealth - 1, mouth.Health);

        Assert.True(RunUntil(world, ship, () => EnemyShots(world, ProjectileKind.EnemyLava) >= Dino.BlobsPerStream, 2f));
    }

    [Fact]
    public void Dino_Hops_AndDiesWithItsMouth()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        float standY = Ground + Dino.CentreHeight;
        var dino = new Dino(new Vector3(0f, standY, 70f));
        world.Add(dino);

        float highest = standY;
        for (int i = 0; i < 60 * 3; i++)
        {
            Arena.Run(world, ship, 1);
            highest = MathF.Max(highest, dino.Position.Y);
        }

        Assert.True(highest > standY + 1.5f);

        Assert.True(RunUntil(world, ship, () => dino.IsJawOpen, 8f));
        dino.Mouth!.TakeDamage(99);
        Arena.Run(world, ship, 3);

        Assert.True(dino.IsDestroyed);
        Assert.Equal(1, world.Hits);
    }

    // ---- Bomb tank ------------------------------------------------------------------------------------------

    [Fact]
    public void BombTank_AlwaysDropsASmartBomb_WhenShotDown()
    {
        for (int seed = 0; seed < 8; seed++)
        {
            CombatWorld world = new(Arena.StraightRail(), new PolyGunner.Game.World.PropField([]), [], seed: seed);
            var ship = new PlayerShip { GodMode = true };
            var tank = new BombTank(new Vector3(0f, Ground + BombTank.CentreHeight, 40f));
            world.Add(tank);
            Arena.Run(world, ship, 1);

            for (int hit = 1; hit < tank.MaxHealth; hit++)
            {
                Assert.False(tank.TakeDamage(1));
            }

            Assert.True(tank.TakeDamage(1));
            Arena.Run(world, ship, 1);

            Pickup pickup = Assert.Single(world.Pickups);
            Assert.Equal(PickupKind.Bomb, pickup.Kind);
        }
    }

    [Fact]
    public void BombTank_Flashes_AndNeverShoots()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var tank = new BombTank(new Vector3(0f, Ground + BombTank.CentreHeight, 60f));
        world.Add(tank);
        bool red = false, white = false;

        for (int i = 0; i < 60 * 2; i++)
        {
            Arena.Run(world, ship, 1);
            red |= tank.IsRed;
            white |= !tank.IsRed;
        }

        Assert.True(red && white);
        Assert.Equal(0, EnemyShots(world));
    }

    // ---- Factory and meshes ---------------------------------------------------------------------------------

    [Theory]
    [InlineData(EnemyKind.StealthShip, typeof(StealthShip))]
    [InlineData(EnemyKind.MissileTank, typeof(MissileTank))]
    [InlineData(EnemyKind.Butterfly, typeof(Butterfly))]
    [InlineData(EnemyKind.MissileAsteroid, typeof(MissileAsteroid))]
    [InlineData(EnemyKind.Helicopter, typeof(Helicopter))]
    [InlineData(EnemyKind.Dino, typeof(Dino))]
    [InlineData(EnemyKind.BombTank, typeof(BombTank))]
    public void Factory_BuildsEachRound7Kind(EnemyKind kind, Type type)
    {
        RailPath rail = Arena.StraightRail();
        Enemy enemy = Assert.Single(SpawnScript.CreateMembers(new Wave(0f, kind) { Offset = new Vector2(2f, 3f) }, 0f, rail));

        Assert.IsType(type, enemy);
        Assert.Equal(kind, enemy.Kind);
        if (EnemyKinds.NeedsGround(kind))
        {
            Assert.True(enemy.Position.Y > Ground && enemy.Position.Y < Ground + 4f);
        }
    }

    [Fact]
    public void Factory_IgnoresOtherKinds()
    {
        Assert.Null(Round7Enemies.Create(new Wave(0f, EnemyKind.Dart), 0, Vector3.Zero, Arena.StraightRail()));
    }

    [Theory]
    [InlineData(EnemyKind.StealthShip, 3)]
    [InlineData(EnemyKind.MissileTank, 3)]
    [InlineData(EnemyKind.Butterfly, Butterfly.FlapFrames)]
    [InlineData(EnemyKind.MissileAsteroid, 1)]
    [InlineData(EnemyKind.Helicopter, Helicopter.RotorFrames)]
    [InlineData(EnemyKind.Dino, 3)]
    [InlineData(EnemyKind.BombTank, 2)]
    [InlineData(EnemyKind.TankWeakPoint, 2)]
    [InlineData(EnemyKind.AsteroidLauncher, 2)]
    [InlineData(EnemyKind.DinoMouth, 2)]
    [InlineData(EnemyKind.EnemyPart, 1)]
    public void Meshes_HaveAFrameForEveryPose(EnemyKind kind, int frames)
    {
        MeshData[] meshes = EnemyMeshes.Frames(kind);

        Assert.Equal(frames, meshes.Length);
        Assert.All(meshes, m => Assert.True(m.VertexCount > 0));
    }
}
