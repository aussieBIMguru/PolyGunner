using System.Numerics;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Flow;
using PolyGunner.Game.Meshes;
using PolyGunner.Game.World;
using PolyGunner.Tests.Combat;

namespace PolyGunner.Tests.Flow;

/// <summary>Runs the Ultra Tank through its fight in a bare world (flat ground 8 below the rail, an invulnerable ship).</summary>
public class UltraTankTests
{
    private sealed class Fight
    {
        public required BossFight Boss { get; init; }

        public required CombatWorld World { get; init; }

        public required PlayerShip Ship { get; init; }

        public HashSet<string> Callouts { get; } = [];

        public BossEvents Events { get; private set; }

        public UltraTank Tank => (UltraTank)Boss.Boss!;

        public void Step(int steps = 1)
        {
            for (int i = 0; i < steps; i++)
            {
                Ship.Update(Arena.Step, FlightControls.None);
                World.Update(Arena.Step, Ship, false);
                Events |= Boss.Update(Arena.Step, World, Ship, squad: null);
                foreach (BossCallout callout in Boss.Callouts)
                {
                    Callouts.Add(callout.Text);
                }
            }
        }

        /// <summary>Steps until <paramref name="done"/> holds, or fails after <paramref name="seconds"/>.</summary>
        public void Until(Func<bool> done, float seconds)
        {
            for (int i = 0; i < seconds * 60f; i++)
            {
                if (done())
                {
                    return;
                }

                Step();
            }

            Assert.Fail($"Not reached within {seconds} s.");
        }

        public int EnemyBolts()
        {
            int count = 0;
            foreach (ref readonly Projectile shot in World.Projectiles.Active)
            {
                count += shot.Kind == ProjectileKind.EnemyBolt ? 1 : 0;
            }

            return count;
        }

        public int EnemyPlasma()
        {
            int count = 0;
            foreach (ref readonly Projectile shot in World.Projectiles.Active)
            {
                count += shot.Kind == ProjectileKind.EnemyPlasma ? 1 : 0;
            }

            return count;
        }
    }

    private static Fight Start()
    {
        var world = new CombatWorld(new RailPath([new Vector3(0f, 8f, 0f), new Vector3(0f, 8f, -40000f)]), new PropField([]), []);
        var ship = new PlayerShip { GodMode = true, IsUntouchable = true };
        var fight = new Fight { Boss = new BossFight(UltraTank.Id), World = world, Ship = ship };
        Assert.Equal(BossEvents.Started, fight.Boss.Start(world, ship));
        fight.Step(2);
        return fight;
    }

    [Fact]
    public void IsInTheCatalog_StartsWithAFullBar_AndBuildsSixParts()
    {
        Assert.True(BossCatalog.HasBoss(UltraTank.Id));
        Assert.NotNull(Game.Audio.MusicTracks.BossThemeFor(UltraTank.Id));
        Fight fight = Start();
        Assert.Equal("ULTRA TANK", fight.Boss.Name);
        Assert.Equal(1f, fight.Boss.HealthFraction, 2);
        Assert.Equal("PARTS LEFT 6", fight.Boss.Objective);
        Assert.Equal(3, fight.World.Enemies.Count(e => e.Kind == EnemyKind.TankCone));
        Assert.Equal(3, fight.World.Enemies.Count(e => e.Kind == EnemyKind.TankLauncher));
        Assert.False(fight.Boss.IsVulnerableNow);
    }

    [Fact]
    public void DrivesOnTheGround_KeepingPaceAhead_BelowTheFlightBox()
    {
        Fight fight = Start();
        fight.Step(60 * 8);
        UltraTank tank = fight.Tank;
        float ahead = tank.Position.Z - fight.Ship.RailDistance;
        Assert.InRange(ahead, UltraTank.StationDistance - 10f, UltraTank.StationDistance + 10f);
        Assert.Equal(-8f, tank.Position.Y, 1);
        Assert.True(tank.HasArrived);

        // The hull's top stays under (or near) the bottom of the flight box, so the ship can fly over it.
        float hullTop = tank.Solids.Max(box => box.Max.Y);
        Assert.True(hullTop < fight.Ship.Tuning.BoxMinY + 2f, $"hull top {hullTop}");
        Assert.InRange(tank.Solids[0].Max.X - tank.Solids[0].Min.X, 30f, 36f);
    }

    [Fact]
    public void ConesRise_TipTowardThePlayer_AndFireLaserStreams()
    {
        Fight fight = Start();
        UltraTank tank = fight.Tank;
        fight.Until(() => tank.Cones.Any(c => c.State == TankConeState.Aiming), 20f);
        TankCone cone = tank.Cones.First(c => c.State == TankConeState.Aiming);
        Assert.Contains("CONE RISING - HIT ITS CORE!", fight.Callouts);
        Assert.True(cone.Lift > TankCone.RiseHeight - 0.1f);

        // Warned first: no bolts yet while it glows.
        Assert.Equal(0, fight.EnemyBolts());
        fight.Until(() => cone.State == TankConeState.Firing, 2f);
        fight.Step(30);
        Assert.True(fight.EnemyBolts() >= TankCone.BoltsPerBurst);

        // Its point faces the player: mostly back down the rail.
        Assert.True(cone.PointDirection.Z < -0.8f, $"point {cone.PointDirection}");

        // Then it drops back down and the next one goes up; later two go at once.
        fight.Until(() => cone.State == TankConeState.Resting, 10f);
        fight.Until(() => tank.Cones.Count(c => c.State != TankConeState.Resting) >= 2, 45f);
        Assert.Contains("WARNING  CONES RISING", fight.Callouts);
    }

    [Fact]
    public void ConeAndLauncher_AreArmouredWhileDown_AndHurtableWhileUp()
    {
        Fight fight = Start();
        UltraTank tank = fight.Tank;
        fight.Step(30);
        foreach (Enemy part in tank.Cones.Concat<Enemy>(tank.Launchers))
        {
            Assert.True(part.IsShielded);
            Assert.False(part.TakeDamage(1));
            Assert.Equal(part.MaxHealth, part.Health);
        }

        fight.Until(() => tank.Cones.Any(c => c.State == TankConeState.Firing), 20f);
        TankCone cone = tank.Cones.First(c => c.State == TankConeState.Firing);
        TankLauncher launcher = tank.Launchers[cone.Index];
        Assert.True(fight.Boss.IsVulnerableNow);
        Assert.False(cone.IsShielded);
        Assert.False(launcher.IsShielded);
        Assert.True(launcher.IsRevealed);
        cone.TakeDamage(1);
        launcher.TakeDamage(1);
        Assert.Equal(TankCone.ConeHealth - 1, cone.Health);
        Assert.Equal(TankLauncher.LauncherHealth - 1, launcher.Health);
        Assert.True(fight.Boss.HealthFraction < 1f);

        // The others stay sealed.
        Assert.All(tank.Cones.Where(c => c != cone), c => Assert.True(c.IsShielded));

        // The uncovered launcher launches missiles while the cone is up.
        fight.Until(() => fight.World.Enemies.Any(e => e.Kind == EnemyKind.Missile), 4f);

        // Back down: both armoured again.
        fight.Until(() => cone.State == TankConeState.Resting, 10f);
        fight.Step(2);
        Assert.True(cone.IsShielded);
        Assert.True(launcher.IsShielded);
        Assert.False(fight.Boss.IsVulnerableNow);
    }

    [Fact]
    public void DestroyingACone_LeavesItsLauncherExposedForGood_FiringMissilesAndPlasma()
    {
        Fight fight = Start();
        UltraTank tank = fight.Tank;
        fight.Until(() => tank.Cones.Any(c => c.State == TankConeState.Firing), 20f);
        TankCone cone = tank.Cones.First(c => c.State == TankConeState.Firing);
        TankLauncher launcher = tank.Launchers[cone.Index];
        Assert.True(cone.TakeDamage(999));
        fight.Step(2);
        Assert.Contains("LAUNCHER EXPOSED", fight.Callouts);
        Assert.Equal("PARTS LEFT 5", fight.Boss.Objective);

        int launches = launcher.Launches;
        bool plasma = false;
        for (int i = 0; i < 60 * 10; i++)
        {
            fight.Step();
            Assert.False(launcher.IsShielded);
            plasma |= fight.EnemyPlasma() > 0;
        }

        Assert.True(launcher.IsExposedForGood);
        Assert.True(plasma, "an exposed launcher lobs plasma");
        Assert.True(launcher.Launches >= launches + 3);
        Assert.True(fight.Boss.IsVulnerableNow);
    }

    [Fact]
    public void DestroyingAllSixParts_WinsTheFight()
    {
        Fight fight = Start();
        UltraTank tank = fight.Tank;
        fight.Until(
            () =>
            {
                foreach (Enemy part in tank.Cones.Concat<Enemy>(tank.Launchers))
                {
                    if (part.IsHittable && !part.IsShielded)
                    {
                        part.TakeDamage(999);
                    }
                }

                return fight.Boss.Phase != BossPhase.Fighting;
            },
            seconds: 120f);

        Assert.True(fight.Events.HasFlag(BossEvents.Defeated));
        Assert.Equal(0, tank.PartsLeft);
        Assert.True(tank.IsDestroyed);

        // It collapses: the hull wreck and flying debris.
        fight.Step(2);
        Assert.Contains(fight.World.Enemies, e => e.MeshKind == EnemyKind.TankPart);
    }

    [Fact]
    public void EveryKind_HasMeshesForEachFrameItUses()
    {
        Assert.Equal(3, EnemyMeshes.Frames(EnemyKind.UltraTank).Length);
        Assert.Equal(4, EnemyMeshes.Frames(EnemyKind.TankCone).Length);
        Assert.Equal(4, EnemyMeshes.Frames(EnemyKind.TankLauncher).Length);
        Assert.Equal(3, EnemyMeshes.Frames(EnemyKind.TankPart).Length);
        Assert.Null(EnemyMeshes.UltraTankKindFrames(EnemyKind.Dart));

        // The tread frames differ (the belt rolls).
        Assert.NotEqual(EnemyMeshes.Frames(EnemyKind.UltraTank)[0].Vertices, EnemyMeshes.Frames(EnemyKind.UltraTank)[1].Vertices);
    }
}
