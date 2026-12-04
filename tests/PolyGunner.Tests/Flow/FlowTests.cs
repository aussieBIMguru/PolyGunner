using System.Numerics;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flow;
using PolyGunner.Tests.Combat;
using PolyGunner.Tests.Crew;

namespace PolyGunner.Tests.Flow;

public class RunStateTests
{
    private static Campaign Default() => DefaultCampaign.Create();

    [Fact]
    public void NewRun_StartsAtTheStartNode_WithTheCampaignsLivesAndAFullSquad()
    {
        Campaign campaign = Default();
        var run = new RunState(campaign.Info);

        Assert.Equal(campaign.Info.StartNodeId, run.CurrentNodeId);
        Assert.Equal(campaign.Info.Settings.StartingLives, run.Lives);
        Assert.True(run.NeedsToPlayCurrent);
        Assert.Equal(3, run.WingmatesAlive.Count());
        Assert.Equal(2, run.AvailableLinks(campaign.Galaxy).Count); // shown once the start node is cleared
    }

    [Fact]
    public void LosingTheLastLife_IsGameOver()
    {
        var run = new RunState(new CampaignFile { Settings = new CampaignSettings { StartingLives = 2 } });

        Assert.False(run.LoseLife());
        Assert.True(run.LoseLife());
        Assert.True(run.IsGameOver);
        run.LoseLife();
        Assert.Equal(0, run.Lives); // never negative
    }

    [Fact]
    public void ClearingALevel_CarriesLaserLivesAndWingmatesForward_AndAddsTheBonus()
    {
        Campaign campaign = Default();
        var run = new RunState(campaign.Info);
        var result = new LevelResult
        {
            LevelId = DefaultCampaign.TestRangeId,
            LevelName = "Test",
            Hits = 40,
            LaserTier = LaserTier.Twin,
            Lives = 2,
            Wingmates = [new("Lizzie", 0, 3), new("Pedro", 5, 1), new("Maive", 8, 0)],
        };

        run.ClearLevel(result);

        Assert.Equal(40 + result.Bonus, run.TotalHits);
        Assert.Equal((2 * 10) + (2 * 5), result.Bonus);
        Assert.Equal(LaserTier.Twin, run.LaserTier);
        Assert.Equal(2, run.Lives);
        Assert.DoesNotContain("Lizzie", run.WingmatesAlive);
        Assert.True(run.IsCleared(campaign.Info.StartNodeId));
        Assert.False(run.NeedsToPlayCurrent);
    }

    [Fact]
    public void TheMap_OffersBothBranches_ThenConvergesAndCompletes()
    {
        Campaign campaign = Default();
        var run = new RunState(campaign.Info);
        GalaxyFile galaxy = campaign.Galaxy;

        run.ClearLevel(Cleared());
        IReadOnlyList<LinkData> branches = run.AvailableLinks(galaxy);
        Assert.Equal(2, branches.Count);
        Assert.False(run.MoveTo(galaxy, "nowhere"));

        Assert.True(run.MoveTo(galaxy, branches[0].ToNodeId));
        run.ClearLevel(Cleared());
        IReadOnlyList<LinkData> next = run.AvailableLinks(galaxy);
        Assert.Single(next);

        Assert.True(run.MoveTo(galaxy, next[0].ToNodeId));
        Assert.False(run.IsCampaignComplete(galaxy));
        run.ClearLevel(Cleared());
        Assert.True(run.IsCampaignComplete(galaxy));
    }

    private static LevelResult Cleared() => new() { LevelId = "x", LevelName = "X", Lives = 3 };
}

public class LevelProgressTests
{
    private static LevelProgress Create(float start = 0f) => new(
        new CheckpointsData { Midway = 1000f, PreBoss = 1800f, Goal = 2400f },
        [new BossZonePlacement { At = 1900f, Length = 300f, BossId = "boss" }],
        start);

    [Fact]
    public void PassingTheRings_MovesTheCheckpointForward_OncePerRing()
    {
        LevelProgress progress = Create();

        Assert.Equal(ProgressEvents.None, progress.Update(990f));
        Assert.Equal(ProgressEvents.MidwayPassed, progress.Update(1001f));
        Assert.Equal(1000f, progress.CheckpointDistance);
        Assert.Equal(ProgressEvents.None, progress.Update(1100f));

        Assert.True(progress.Update(1850f).HasFlag(ProgressEvents.PreBossPassed));
        Assert.Equal(1800f, progress.CheckpointDistance);
    }

    [Fact]
    public void RespawnAtTheCheckpoint_DoesNotRePassTheRing_ButTheGoalStillCounts()
    {
        LevelProgress progress = Create();
        progress.Update(1200f);
        progress.ResetTo(progress.CheckpointDistance);

        Assert.Equal(ProgressEvents.None, progress.Update(1010f));
        Assert.Equal(1000f, progress.CheckpointDistance);

        progress.Update(2300f);
        Assert.True(progress.Update(2401f).HasFlag(ProgressEvents.GoalReached));
        Assert.True(progress.IsComplete);
        Assert.Equal(ProgressEvents.None, progress.Update(2450f) & ProgressEvents.GoalReached);
    }

    [Fact]
    public void BossZone_ReportsEnteringAndLeaving()
    {
        LevelProgress progress = Create();
        progress.Update(1850f);

        Assert.True(progress.Update(1905f).HasFlag(ProgressEvents.BossZoneEntered));
        Assert.Equal("boss", progress.CurrentBossZone?.BossId);
        Assert.True(progress.Update(2205f).HasFlag(ProgressEvents.BossZoneLeft));
        Assert.Null(progress.CurrentBossZone);
    }

    [Fact]
    public void StartingPartWay_UsesThatAsTheFirstCheckpoint()
    {
        LevelProgress progress = Create(1500f);

        Assert.Equal(1500f, progress.CheckpointDistance);
        Assert.Equal(ProgressEvents.None, progress.Update(1510f)); // midway is behind us
    }
}

public class ScriptedAssistTests
{
    [Fact]
    public void AnAssistPlacement_FiresWhenThePlayerGetsThere_AndSomethingIsAhead()
    {
        var level = DefaultCampaign.CreateTestRange();
        level.Placements.Assists.Add(new AssistPlacement { At = 5f });
        IReadOnlyList<CrewEventCue> cues = LevelBuilder.Build(level).CrewCues;
        CrewEventCue assist = Assert.Single(cues, c => c.Kind == CrewEventKind.Assist);
        Assert.True(assist.Anyone);

        var arena = new CrewArena([assist]);
        arena.World.Add(new DummyEnemy(new Vector3(2f, 1f, 60f)));
        arena.Run(1f);

        Assert.IsType<AssistEvent>(arena.Squad.ActiveEvent);
    }

    [Fact]
    public void ANamedAssist_UsesThatPilot()
    {
        var level = DefaultCampaign.CreateTestRange();
        level.Placements.Assists.Add(new AssistPlacement { At = 5f, Who = "Pedro" });
        CrewEventCue assist = Assert.Single(LevelBuilder.Build(level).CrewCues, c => c.Kind == CrewEventKind.Assist);

        Assert.False(assist.Anyone);
        Assert.Equal(CrewMember.Pedro, assist.Who);
    }

    [Fact]
    public void AnAssistWithNothingToShoot_Lapses()
    {
        var arena = new CrewArena([new CrewEventCue(5f, CrewEventKind.Assist, Anyone: true)]);
        arena.Run(12f); // ~480 units at cruise: well past the lapse distance

        Assert.Null(arena.Squad.ActiveEvent);
        arena.World.Add(new DummyEnemy(new Vector3(2f, 1f, arena.Ship.RailDistance + 60f)));
        arena.Run(1f);
        Assert.Null(arena.Squad.ActiveEvent);
    }

    [Fact]
    public void RestoringTheSquad_KeepsKills_AndLeavesTheLostOut()
    {
        var squad = new Squadron([]);
        squad.Get(CrewMember.Pedro).Kills = 4;

        squad.Reset(0f, new Dictionary<CrewMember, int> { [CrewMember.Lizzie] = 0, [CrewMember.Pedro] = 3 });

        Assert.True(squad.Get(CrewMember.Lizzie).IsOut);
        Assert.Equal(3, squad.Get(CrewMember.Pedro).Health);
        Assert.Equal(4, squad.Get(CrewMember.Pedro).Kills);
        Assert.Equal(Wingmate.MaxHealth, squad.Get(CrewMember.Maive).Health);
    }
}
