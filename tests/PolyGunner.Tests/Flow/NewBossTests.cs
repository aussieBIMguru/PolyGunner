using System.Numerics;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Flow;
using PolyGunner.Game.World;
using PolyGunner.Tests.Combat;

namespace PolyGunner.Tests.Flow;

/// <summary>Runs each of the newer bosses through its cycle in a bare world (no scenery collisions, an invulnerable ship).</summary>
public class NewBossTests
{
    private sealed class Fight
    {
        public required BossFight Boss { get; init; }

        public required CombatWorld World { get; init; }

        public required PlayerShip Ship { get; init; }

        public HashSet<string> Callouts { get; } = [];

        public BossEvents Events { get; private set; }

        public BossEvents Step(int steps = 1, bool brake = false)
        {
            BossEvents events = BossEvents.None;
            for (int i = 0; i < steps; i++)
            {
                var controls = new FlightControls(Vector2.Zero, Boost: false, Brake: brake, false, false, false, false);
                Ship.Update(Arena.Step, controls);
                World.Update(Arena.Step, Ship, false);
                events |= Boss.Update(Arena.Step, World, Ship, squad: null);
                foreach (BossCallout callout in Boss.Callouts)
                {
                    Callouts.Add(callout.Text);
                }
            }

            Events |= events;
            return events;
        }

        /// <summary>Steps until <paramref name="done"/> holds, or fails after <paramref name="seconds"/>.</summary>
        public void Until(Func<bool> done, float seconds, Func<bool>? brake = null)
        {
            for (int i = 0; i < seconds * 60f; i++)
            {
                if (done())
                {
                    return;
                }

                Step(1, brake?.Invoke() ?? false);
            }

            Assert.Fail($"Not reached within {seconds} s.");
        }
    }

    private static Fight Start(string bossId)
    {
        var world = new CombatWorld(new RailPath([new Vector3(0f, 8f, 0f), new Vector3(0f, 8f, -40000f)]), new PropField([]), []);
        var ship = new PlayerShip { GodMode = true, IsUntouchable = true };
        var fight = new Fight { Boss = new BossFight(bossId), World = world, Ship = ship };
        Assert.Equal(BossEvents.Started, fight.Boss.Start(world, ship));
        fight.Step(2);
        return fight;
    }

    [Theory]
    [InlineData("training-bot", "TRAINING BOT")]
    [InlineData("asteroid-harvester", "ASTEROID HARVESTER")]
    [InlineData("battlecruiser", "BATTLECRUISER")]
    [InlineData("robo-warrior", "ROBO WARRIOR")]
    public void EachBoss_IsInTheCatalog_AndStartsWithAFullBar(string id, string name)
    {
        Assert.True(BossCatalog.HasBoss(id));
        Fight fight = Start(id);
        Assert.Equal(name, fight.Boss.Name);
        Assert.Equal(1f, fight.Boss.HealthFraction, 2);
        Assert.NotNull(Game.Audio.MusicTracks.BossThemeFor(id));
    }

    [Fact]
    public void TrainingBot_RunsAhead_TurnsToShowItsCore_ChargesPast_AndComesBackWhenYouBrake()
    {
        Fight fight = Start(TrainingBot.Id);
        var bot = (TrainingBot)fight.Boss.Boss!;
        var seen = new HashSet<TrainingBotState>();
        bool droppedSomething = false, firedRing = false, hurtWhileRunning = false;

        fight.Until(
            () =>
            {
                seen.Add(bot.State);
                droppedSomething |= fight.World.Enemies.Any(e => e.Kind is EnemyKind.BotHurdle or EnemyKind.PlasmaBomb or EnemyKind.Crate);
                firedRing |= fight.World.Projectiles.Count >= 8;
                if (bot.State == TrainingBotState.Running && bot.IsShielded)
                {
                    hurtWhileRunning |= bot.TakeDamage(1);
                }

                return seen.Contains(TrainingBotState.Returning) && bot.State == TrainingBotState.Running;
            },
            seconds: 60f,
            brake: () => bot.State == TrainingBotState.Behind);

        Assert.Superset(new HashSet<TrainingBotState> { TrainingBotState.Running, TrainingBotState.Exposed, TrainingBotState.Charging, TrainingBotState.Behind, TrainingBotState.Returning }, seen);
        Assert.True(droppedSomething);
        Assert.True(firedRing);
        Assert.False(hurtWhileRunning);
    }

    [Fact]
    public void TrainingBot_ThrowsCratesBackAtThePlayer_ThatCanBeShot()
    {
        Fight fight = Start(TrainingBot.Id);
        ThrownCrate? crate = null;
        fight.Until(() => (crate = fight.World.Enemies.OfType<ThrownCrate>().FirstOrDefault(c => c.IsActive)) is not null, 12f);

        // It flies back toward the player, and two shots smash it.
        float before = crate!.Position.Z - fight.Ship.RailDistance;
        fight.Step(20);
        Assert.True(crate.Position.Z - fight.Ship.RailDistance < before - 5f);
        Assert.False(crate.IsShielded);
        crate.TakeDamage(ThrownCrate.CrateHealth);
        Assert.True(crate.IsDestroyed);
    }

    [Fact]
    public void TrainingBot_GoesDown_WhenItsCoreIsShotOut()
    {
        Fight fight = Start(TrainingBot.Id);
        var bot = (TrainingBot)fight.Boss.Boss!;
        fight.Until(() => bot.State == TrainingBotState.Exposed, 40f);
        Assert.True(fight.Boss.IsVulnerableNow);
        bot.TakeDamage(999);
        fight.Step(2);
        Assert.Equal(BossPhase.Defeated, fight.Boss.Phase);
    }

    [Fact]
    public void Harvester_SpitsRocks_ThenOpensItsArms_AndLosingAnArmEndsTheWindow()
    {
        Fight fight = Start(AsteroidHarvester.Id);
        var harvester = (AsteroidHarvester)fight.Boss.Boss!;
        bool spat = false;
        fight.Until(
            () =>
            {
                spat |= fight.World.Enemies.Count(e => e.Kind == EnemyKind.HarvesterRock) >= 6;
                return harvester.State == HarvesterState.Vulnerable;
            },
            60f);

        Assert.True(spat);
        Assert.Equal(4, harvester.Arms.Count);
        fight.Step(5);
        Assert.All(harvester.Arms, arm => Assert.True(arm.IsOpen));

        // Take one arm out: the window shuts and the rest seal up.
        Assert.True(harvester.Arms[0].TakeDamage(999));
        fight.Until(() => harvester.State != HarvesterState.Vulnerable, 2f);
        Assert.All(harvester.Arms.Where(a => a.IsActive), arm => Assert.False(arm.IsOpen));
        Assert.Equal("ARMS LEFT 3", fight.Boss.Objective);
    }

    [Fact]
    public void Harvester_GoesDown_OnceEveryArmIsGone()
    {
        Fight fight = Start(AsteroidHarvester.Id);
        var harvester = (AsteroidHarvester)fight.Boss.Boss!;
        for (int cycle = 0; cycle < 4; cycle++)
        {
            fight.Until(() => harvester.State == HarvesterState.Vulnerable, 60f);
            fight.Step(5);
            harvester.Arms.First(a => a.IsActive).TakeDamage(999);
            fight.Until(() => harvester.State != HarvesterState.Vulnerable || !harvester.IsActive, 2f);
        }

        fight.Step(3);
        Assert.True(fight.Events.HasFlag(BossEvents.Defeated));
    }

    [Fact]
    public void RoboWarrior_SlashesFour_ThenMissiles_AndEachQuarterSendsItBackToTheSword()
    {
        Fight fight = Start(RoboWarrior.Id);
        var warrior = (RoboWarrior)fight.Boss.Boss!;
        var angles = new HashSet<float>();
        fight.Until(
            () =>
            {
                foreach (SlashWave wave in fight.World.Enemies.OfType<SlashWave>())
                {
                    angles.Add(MathF.Round(wave.Angle, 2));
                }

                return warrior.State == WarriorState.Missiles;
            },
            40f);

        Assert.True(angles.Count >= 3, "the slashes come at different angles");
        Assert.True(fight.Boss.IsVulnerableNow);

        // Missiles come out while the visor glows.
        fight.Until(() => fight.World.Enemies.Any(e => e.Kind == EnemyKind.Missile), 8f);

        for (int quarter = 1; quarter <= 4; quarter++)
        {
            fight.Until(() => warrior.Visor is { IsOpen: true } || !warrior.IsActive, 40f);
            warrior.Visor!.TakeDamage(RoboWarrior.VisorHealth / 4);
            fight.Step(2);
            if (quarter < 4)
            {
                Assert.Equal(quarter, warrior.QuartersTaken);
                Assert.Equal(WarriorState.Katana, warrior.State);
                Assert.False(fight.Boss.IsVulnerableNow);
            }
        }

        fight.Step(3);
        Assert.True(fight.Events.HasFlag(BossEvents.Defeated));
    }

    [Fact]
    public void SlashWave_HitsAlongItsBlade_NotOffTheEnd()
    {
        var wave = new SlashWave(new Vector3(0f, 0f, 50f), angle: 0f, closingSpeed: 0f);
        Assert.True(wave.TouchesPlayer(new Vector3(12f, 0.5f, 50f), 0.9f));
        Assert.False(wave.TouchesPlayer(new Vector3(12f, 4f, 50f), 0.9f));
        Assert.False(wave.TouchesPlayer(new Vector3(0f, 0f, 60f), 0.9f));
    }

    [Fact]
    public void Battlecruiser_DeckRun_Dive_Trench_Core_Escape_ThenItBlows()
    {
        Fight fight = Start(Battlecruiser.Id);
        var cruiser = (Battlecruiser)fight.Boss.Boss!;
        Assert.StartsWith("TRENCH", fight.Boss.Objective);
        fight.Step(60 * 5);
        Assert.Contains(fight.World.Enemies, e => e.Kind == EnemyKind.HullSection);
        Assert.Contains(fight.World.Enemies, e => e.Kind == EnemyKind.MountedTurret);

        var stages = new List<CruiserStage>();
        bool shotTheCore = false;
        fight.Until(
            () =>
            {
                if (stages.Count == 0 || stages[^1] != cruiser.Run)
                {
                    stages.Add(cruiser.Run);
                }

                if (cruiser.Run == CruiserStage.Core && !shotTheCore && fight.World.Enemies.OfType<CruiserCore>().FirstOrDefault() is { } core)
                {
                    shotTheCore = core.TakeDamage(999);
                }

                return fight.Boss.Phase != BossPhase.Fighting;
            },
            seconds: 240f);

        Assert.Equal([CruiserStage.Surface, CruiserStage.Dive, CruiserStage.Trench, CruiserStage.Core, CruiserStage.Escape, CruiserStage.Clear], stages);
        Assert.True(shotTheCore);
        Assert.True(cruiser.Lift < 0f, "the hull drops away once you're clear");
        Assert.True(fight.Events.HasFlag(BossEvents.Defeated));
        Assert.Contains("DIVE! INTO THE TRENCH!", fight.Callouts);
    }

    [Fact]
    public void Battlecruiser_LostInTheTrench_ResumesAtTheTrench()
    {
        Fight fight = Start(Battlecruiser.Id);
        var cruiser = (Battlecruiser)fight.Boss.Boss!;
        fight.Until(() => cruiser.Run == CruiserStage.Trench, 120f);

        fight.Boss.Reset();
        fight.World.Reset(fight.Ship.RailDistance, keepHits: true);
        Assert.Equal(BossEvents.Started, fight.Boss.Start(fight.World, fight.Ship));
        var resumed = (Battlecruiser)fight.Boss.Boss!;
        Assert.InRange(resumed.MouthZ - fight.Ship.RailDistance, 0f, 400f);
    }
    [Fact]
    public void HeldAgainstTheTopOfTheBox_TheAimKeepsClimbing_AndLetsGoAfter()
    {
        var ship = new PlayerShip();
        CombatWorld world = Arena.World();
        var up = new FlightControls(new Vector2(0f, 1f), false, false, false, false, false, false);
        for (int i = 0; i < 60 * 3; i++)
        {
            ship.Update(Arena.Step, up);
        }

        Assert.Equal(ship.Tuning.BoxMax.Y, ship.Offset.Y, 2);
        Assert.True(ship.EdgeAim.Y > 0.9f);
        Assert.True(ship.Pitch > ship.Tuning.MaxPitch + 0.3f, "the nose goes past the normal limit");
        Vector3 aim = world.AimDirection(ship);
        Assert.True(aim.Y / aim.Z > 0.3f, "aim rises more than 0.3 per unit ahead");

        for (int i = 0; i < 60 * 3; i++)
        {
            ship.Update(Arena.Step, FlightControls.None);
        }

        Assert.True(ship.EdgeAim.Y < 0.05f);
        Assert.True(MathF.Abs(ship.Pitch) < 0.05f);
    }

    [Fact]
    public void HeldAgainstASide_TheAimTurnsOutThatWay()
    {
        var ship = new PlayerShip();
        CombatWorld world = Arena.World();
        var right = new FlightControls(new Vector2(1f, 0f), false, false, false, false, false, false);
        for (int i = 0; i < 60 * 3; i++)
        {
            ship.Update(Arena.Step, right);
        }

        Assert.True(world.AimDirection(ship).X > 0.2f);
    }
}

/// <summary>Laser strength by tier: single 1 a shot, twin 1.5 (0.75 a bolt), plasma 2 (1 a bolt).</summary>
public class LaserTierDamageTests
{
    [Fact]
    public void Tiers_Are1_1point5_And2_AShot()
    {
        var tuning = new WeaponTuning();
        Assert.Equal(1f, tuning.LaserDamage);
        Assert.Equal(1.5f, tuning.TwinDamage * 2f);
        Assert.Equal(2f, tuning.PlasmaLaserDamage * 2f);
    }

    [Fact]
    public void PartPointsCarryOver_SoFourTwinBoltsTakeThreeHealth()
    {
        var target = new DummyEnemy(Vector3.Zero, health: 3);
        for (int i = 0; i < 3; i++)
        {
            Assert.False(target.TakeDamage(0.75f));
        }

        Assert.Equal(1, target.Health);
        Assert.True(target.TakeDamage(0.75f));
    }
}

/// <summary>Once a mission is won nothing can bring the squad down.</summary>
public class VictorySafetyTests
{
    [Fact]
    public void AnUntouchableShip_TakesNoHitsOrPushes_AndCannotCrash()
    {
        var ship = new PlayerShip { IsUntouchable = true };
        Vector2 before = ship.Offset;
        float shield = ship.Shield;
        Assert.False(ship.ApplyHit(Vector2.UnitX, 5f, 500f));
        ship.ForceCrash();
        ship.Update(Arena.Step, FlightControls.None);
        Assert.True(ship.IsFlying);
        Assert.Equal(shield, ship.Shield);
        Assert.Equal(before.X, ship.Offset.X, 2);
    }

    [Fact]
    public void Recover_PullsACrashingShipBackIntoFlight_WithAFullShield()
    {
        var ship = new PlayerShip();
        ship.ForceCrash();
        ship.Update(Arena.Step, FlightControls.None);
        Assert.False(ship.IsFlying);

        Assert.True(ship.Recover());
        Assert.True(ship.IsFlying);
        Assert.Equal(new PlayerShip().Shield, ship.Shield);
        Assert.False(ship.Recover());
    }

    [Fact]
    public void AnInvulnerableWingmate_ShrugsOffHits()
    {
        var wingmate = new Game.Crew.Wingmate(Game.Crew.SquadSetup.Default.Wingmates[0]) { IsInvulnerable = true };
        int health = wingmate.Health;
        Assert.False(wingmate.TakeHit());
        Assert.Equal(health, wingmate.Health);
    }
}
