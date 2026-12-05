using System.Numerics;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.Flow;
using PolyGunner.Tests.Combat;

namespace PolyGunner.Tests.Flow;

public class BossFightTests
{
    private static (BossFight Fight, CombatWorld World, PlayerShip Ship) Started()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var fight = new BossFight(PirateStation.Id);
        Assert.Equal(BossEvents.Started, fight.Start(world, ship));
        Step(fight, world, ship, 2);
        return (fight, world, ship);
    }

    private static BossEvents Step(BossFight fight, CombatWorld world, PlayerShip ship, int steps)
    {
        BossEvents events = BossEvents.None;
        for (int i = 0; i < steps; i++)
        {
            ship.Update(Arena.Step, FlightControls.None);
            world.Update(Arena.Step, ship, false);
            events |= fight.Update(Arena.Step, world, ship, squad: null);
        }

        return events;
    }

    [Fact]
    public void TheStation_ComesWithTwoGeneratorsAndAHangar_AndKeepsPaceAhead()
    {
        (BossFight fight, CombatWorld world, PlayerShip ship) = Started();
        var station = (PirateStation)fight.Boss!;

        Assert.Equal(2, station.Parts.Count(p => p.Kind == EnemyKind.BossGenerator));
        Assert.Single(station.Parts, p => p.Kind == EnemyKind.BossHangar);
        Assert.Equal("PIRATE STATION", fight.Name);
        Assert.Equal(1f, fight.HealthFraction, 2);

        Step(fight, world, ship, 60 * 10);
        float ahead = station.Position.Z - ship.RailDistance;
        Assert.InRange(ahead, PirateStation.StationDistance - 25f, PirateStation.StationDistance + 25f);
    }

    [Fact]
    public void Parts_AreArmouredUntilTheyOpen_AndTheCoreUntilThePartsAreGone()
    {
        (BossFight fight, CombatWorld world, PlayerShip ship) = Started();
        var station = (PirateStation)fight.Boss!;
        Assert.False(station.TakeDamage(99));

        foreach (BossPart part in station.Parts)
        {
            Assert.False(part.TakeDamage(99));
            part.Open(5f);
            Step(fight, world, ship, 1);
            Assert.True(part.TakeDamage(99));
        }

        BossEvents events = Step(fight, world, ship, 2);

        Assert.True(station.IsExposed);
        Assert.True(events.HasFlag(BossEvents.Exposed));
        Assert.True(fight.HealthFraction < 0.6f);
    }

    [Fact]
    public void TheGenerators_TakeTurnsOpening_AndTheHangarLaunchesFighters()
    {
        (BossFight fight, CombatWorld world, PlayerShip ship) = Started();
        var station = (PirateStation)fight.Boss!;
        var opened = new HashSet<BossPart>();
        bool bothAtOnce = false;
        bool launched = false;

        for (int i = 0; i < 60 * 25; i++)
        {
            Step(fight, world, ship, 1);
            List<BossPart> open = [.. station.Parts.Where(p => p.Kind == EnemyKind.BossGenerator && p.IsOpen)];
            opened.UnionWith(open);
            bothAtOnce |= open.Count > 1;
            launched |= world.Enemies.Any(e => e.Kind == EnemyKind.Weaver);
        }

        Assert.Equal(2, opened.Count);
        Assert.False(bothAtOnce);
        Assert.True(launched);
    }

    [Fact]
    public void Destroyed_ItBlowsApart_ThenTheFightIsDone()
    {
        (BossFight fight, CombatWorld world, PlayerShip ship) = Started();
        var station = (PirateStation)fight.Boss!;
        foreach (BossPart part in station.Parts)
        {
            part.Open(5f);
            Step(fight, world, ship, 1);
            part.TakeDamage(99);
        }

        Step(fight, world, ship, 2);
        station.TakeDamage(99);
        BossEvents events = Step(fight, world, ship, 2);
        Assert.True(events.HasFlag(BossEvents.Defeated));
        Assert.Equal(BossPhase.Defeated, fight.Phase);

        events = Step(fight, world, ship, (int)(BossFight.DefeatSeconds * 60f) + 5);
        Assert.True(events.HasFlag(BossEvents.Finished));
        Assert.Equal(BossPhase.Done, fight.Phase);
        Assert.False(fight.ShowsHealthBar);
    }

    [Fact]
    public void Reset_PutsTheFightBackBeforeItStarted()
    {
        (BossFight fight, _, _) = Started();
        fight.Reset();
        Assert.Equal(BossPhase.Waiting, fight.Phase);
        Assert.Null(fight.Boss);
    }
}

public class VictoryOutroTests
{
    [Fact]
    public void TheSquadFormsUp_Reports_AndBlastsOff()
    {
        CombatWorld world = Arena.World();
        var ship = new PlayerShip { GodMode = true };
        var squad = new Squadron([], squad: SquadSetup.Default);
        squad.Reset(0f, new Dictionary<PilotId, int>
        {
            [SquadSetup.Default.Wingmates[0]] = Wingmate.MaxHealth,
            [SquadSetup.Default.Wingmates[1]] = 2,
            [SquadSetup.Default.Wingmates[2]] = 0, // out: doesn't join the formation
        });

        var outro = new VictoryOutro(squad, ship);
        Assert.Equal(2, outro.InFormation);
        Assert.False(squad.EventsEnabled);

        var spoken = new List<CrewCue>();
        for (int i = 0; i < 60 * 25 && !outro.IsFinished; i++)
        {
            ship.Update(Arena.Step, outro.Controls(ship));
            world.Update(Arena.Step, ship, false);
            outro.Update(Arena.Step, ship, squad);
            squad.Update(Arena.Step, ship, world);
            if (squad.Comms.Current is { } line && (spoken.Count == 0 || spoken[^1] != line.Cue))
            {
                spoken.Add(line.Cue);
            }
        }

        Assert.True(outro.IsFinished);
        Assert.Equal(CrewCue.Victory, spoken[0]);
        Assert.Contains(CrewCue.StatusGood, spoken);
        Assert.Contains(CrewCue.StatusDamaged, spoken);
        Assert.Equal(CrewCue.HeadHome, spoken[^1]);
        Assert.Equal(BoostMode.Boost, outro.Controls(ship).Boost ? BoostMode.Boost : BoostMode.Cruise);
    }
}

public class CrewBenchTests
{
    private static LevelResult Result(params WingmateResult[] wingmates) =>
        new() { LevelId = "x", LevelName = "X", Lives = 3, Wingmates = wingmates };

    [Fact]
    public void ShotDown_SitsOutTheNextMission_ThenComesBackRepaired()
    {
        var run = new RunState(new CampaignFile());
        string pilot = run.WingmateHealth.Keys.First();

        // Shot down in level 1: out for level 2.
        run.ClearLevel(Result(new WingmateResult(pilot, 0, 2, WingmateResult.StatusFor(Wingmate.MaxHealth, 0))));
        Assert.Equal(0, run.WingmateHealth[pilot]);

        // Level 2 flown without them: they're resting, and back at full health for level 3.
        WingmateStatus status = WingmateResult.StatusFor(run.WingmateHealth[pilot], 0);
        Assert.Equal(WingmateStatus.Resting, status);
        run.ClearLevel(Result(new WingmateResult(pilot, 0, 0, status)));
        Assert.Equal(Wingmate.MaxHealth, run.WingmateHealth[pilot]);
    }

    [Fact]
    public void Damage_IsRepairedAfterAMission()
    {
        var run = new RunState(new CampaignFile());
        string pilot = run.WingmateHealth.Keys.First();
        run.ClearLevel(Result(new WingmateResult(pilot, 2, 1, WingmateResult.StatusFor(Wingmate.MaxHealth, 2))));

        Assert.Equal(Wingmate.MaxHealth, run.WingmateHealth[pilot]);
        Assert.Equal(WingmateStatus.Damaged, WingmateResult.StatusFor(Wingmate.MaxHealth, 2));
        Assert.Equal(WingmateStatus.Ok, WingmateResult.StatusFor(2, Wingmate.MaxHealth));
    }

    [Fact]
    public void HitRate_IsShotsHitOverShotsFired()
    {
        var result = new LevelResult { LevelId = "x", LevelName = "X", ShotsFired = 200, ShotsHit = 50 };
        Assert.Equal(0.25f, result.HitRate, 3);
        Assert.Equal(0f, new LevelResult { LevelId = "x", LevelName = "X" }.HitRate);
    }
}
