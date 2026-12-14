using System.Numerics;
using System.Text.Json.Nodes;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;
using PolyGunner.Game.World;

namespace PolyGunner.Tests.Data;

/// <summary>Shared helpers: temp folders and the repo's shipped campaign.</summary>
internal static class DataTestHelpers
{
    /// <summary>A fresh empty folder under the temp directory.</summary>
    public static string TempFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "PolyGunnerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>The repo's <c>campaigns/Default</c> folder.</summary>
    public static string RepoDefaultCampaign()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "PolyGunner.sln")))
        {
            directory = Path.GetDirectoryName(directory.TrimEnd(Path.DirectorySeparatorChar));
        }

        Assert.NotNull(directory);
        return Path.Combine(directory!, "campaigns", "Default");
    }

    /// <summary>All of a campaign's files as JSON text, for comparing.</summary>
    public static string Fingerprint(Campaign campaign) =>
        CampaignJson.Write(campaign.Info) + CampaignJson.Write(campaign.Galaxy) +
        string.Concat(campaign.Levels.Values.Select(CampaignJson.Write));
}

public class CampaignStoreTests
{
    [Fact]
    public void SaveThenLoad_RoundTripsEveryFile()
    {
        Campaign original = DefaultCampaign.Create();
        string folder = DataTestHelpers.TempFolder();

        Assert.Empty(CampaignStore.Save(original, folder));
        Result<Campaign, LoadError> loaded = CampaignStore.Load(folder);

        Assert.True(loaded.IsOk, string.Join("\n", loaded.Errors));
        Assert.Equal(DataTestHelpers.Fingerprint(original), DataTestHelpers.Fingerprint(loaded.Value!));
    }

    [Fact]
    public void Save_Twice_KeepsOneBackupAndNoTempFiles()
    {
        Campaign campaign = DefaultCampaign.Create();
        string folder = DataTestHelpers.TempFolder();

        CampaignStore.Save(campaign, folder);
        campaign.Info.Title = "Changed";
        CampaignStore.Save(campaign, folder);

        Assert.True(File.Exists(Path.Combine(folder, "campaign.json.bak")));
        Assert.Contains("PolyGunner", File.ReadAllText(Path.Combine(folder, "campaign.json.bak")));
        Assert.Contains("Changed", File.ReadAllText(Path.Combine(folder, "campaign.json")));
        Assert.Empty(Directory.GetFiles(folder, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void Save_RemovedLevel_IsRetiredToBackup()
    {
        Campaign campaign = DefaultCampaign.Create();
        string folder = DataTestHelpers.TempFolder();
        CampaignStore.Save(campaign, folder);

        campaign.Levels.Remove(DefaultCampaign.VeilNebulaId);
        CampaignStore.Save(campaign, folder);

        Assert.False(File.Exists(Path.Combine(folder, "levels", "veil-nebula.json")));
        Assert.True(File.Exists(Path.Combine(folder, "levels", "veil-nebula.json.bak")));
    }

    [Fact]
    public void Load_BrokenJson_ReportsFileAndNeverThrows()
    {
        string folder = DataTestHelpers.TempFolder();
        CampaignStore.Save(DefaultCampaign.Create(), folder);
        File.WriteAllText(Path.Combine(folder, "levels", "test-range.json"), "{ \"id\": \"test-range\", \"rail\": { \"baseSpeed\": \"fast\" } }");

        Result<Campaign, LoadError> loaded = CampaignStore.Load(folder);

        Assert.False(loaded.IsOk);
        LoadError error = Assert.Single(loaded.Errors);
        Assert.Equal("levels/test-range.json", error.File);
        Assert.Contains("baseSpeed", error.Path);
    }

    [Fact]
    public void Load_MissingFolder_Fails()
    {
        Result<Campaign, LoadError> loaded = CampaignStore.Load(Path.Combine(Path.GetTempPath(), "no-such-campaign-" + Guid.NewGuid()));
        Assert.False(loaded.IsOk);
    }

    [Fact]
    public void Load_LevelIdNotMatchingFileName_IsAnError()
    {
        string folder = DataTestHelpers.TempFolder();
        CampaignStore.Save(DefaultCampaign.Create(), folder);
        File.Move(Path.Combine(folder, "levels", "veil-nebula.json"), Path.Combine(folder, "levels", "renamed.json"));

        Result<Campaign, LoadError> loaded = CampaignStore.Load(folder);

        Assert.Contains(loaded.Errors, e => e.File == "levels/renamed.json" && e.Path == "$.id");
    }

    [Fact]
    public void Load_CurrentSchema_LoadsUnchanged()
    {
        string folder = DataTestHelpers.TempFolder();
        Campaign original = DefaultCampaign.Create();
        CampaignStore.Save(original, folder);

        JsonObject campaignJson = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "campaign.json")))!.AsObject();
        Assert.Equal(CampaignFile.CurrentSchemaVersion, (int)campaignJson["schemaVersion"]!);

        Result<Campaign, LoadError> loaded = CampaignStore.Load(folder);
        Assert.True(loaded.IsOk);
        Assert.Equal(DataTestHelpers.Fingerprint(original), DataTestHelpers.Fingerprint(loaded.Value!));
    }

    [Fact]
    public void Load_UnversionedFiles_RunTheMigrationAndGainAMode()
    {
        string folder = DataTestHelpers.TempFolder();
        CampaignStore.Save(DefaultCampaign.Create(), folder);

        // Strip the version and a level's mode, as a hand-written pre-versioning file would be.
        string campaignPath = Path.Combine(folder, "campaign.json");
        JsonObject campaignJson = JsonNode.Parse(File.ReadAllText(campaignPath))!.AsObject();
        campaignJson.Remove("schemaVersion");
        File.WriteAllText(campaignPath, campaignJson.ToJsonString());

        string levelPath = Path.Combine(folder, "levels", "test-range.json");
        JsonObject levelJson = JsonNode.Parse(File.ReadAllText(levelPath))!.AsObject();
        levelJson.Remove("mode");
        File.WriteAllText(levelPath, levelJson.ToJsonString());

        Result<Campaign, LoadError> loaded = CampaignStore.Load(folder);

        Assert.True(loaded.IsOk, string.Join("\n", loaded.Errors));
        Assert.Equal(CampaignFile.CurrentSchemaVersion, loaded.Value!.Info.SchemaVersion);
        Assert.Equal(LevelMode.Rail, loaded.Value.Levels[DefaultCampaign.TestRangeId].Mode);
    }

    [Fact]
    public void Migrations_RunEachStepInOrder()
    {
        var docs = new CampaignDocuments();
        var ran = new List<int>();
        var steps = new Dictionary<int, Action<CampaignDocuments>>
        {
            [1] = _ => ran.Add(1),
            [2] = _ => ran.Add(2),
        };

        Assert.Null(Migrations.Apply(docs, 1, 3, steps));
        Assert.Equal([1, 2], ran);
        Assert.Equal(3, (int)docs.Campaign["schemaVersion"]!);
    }

    [Fact]
    public void Migrations_MissingStep_IsReported()
    {
        Assert.NotNull(Migrations.Apply(new CampaignDocuments(), 1, 2, new Dictionary<int, Action<CampaignDocuments>>()));
    }

    [Fact]
    public void Load_NewerSchema_IsRefused()
    {
        string folder = DataTestHelpers.TempFolder();
        Campaign campaign = DefaultCampaign.Create();
        CampaignStore.Save(campaign, folder);
        string path = Path.Combine(folder, "campaign.json");
        File.WriteAllText(path, File.ReadAllText(path).Replace($"\"schemaVersion\": {CampaignFile.CurrentSchemaVersion}", "\"schemaVersion\": 99"));

        Assert.False(CampaignStore.Load(folder).IsOk);
    }

    [Fact]
    public void Load_SchemaV1_TurnsScatterIntoAZone_AndBossZonesIntoABoss()
    {
        string folder = DataTestHelpers.TempFolder();
        CampaignStore.Save(DefaultCampaign.Create(), folder);

        // Rewrite the files as version 1 wrote them: a level-wide scatter, boss zones, no boss or zones.
        string campaignPath = Path.Combine(folder, "campaign.json");
        JsonObject campaignJson = JsonNode.Parse(File.ReadAllText(campaignPath))!.AsObject();
        campaignJson["schemaVersion"] = 1;
        File.WriteAllText(campaignPath, campaignJson.ToJsonString());

        string rangePath = Path.Combine(folder, "levels", "test-range.json");
        JsonObject range = JsonNode.Parse(File.ReadAllText(rangePath))!.AsObject();
        range.Remove("boss");
        range["scatter"] = new JsonObject { ["seed"] = 7, ["density"] = 1.5, ["kinds"] = new JsonArray("Pillar", "Arch") };
        JsonObject placements = range["placements"]!.AsObject();
        placements.Remove("scatterZones");
        placements["bossZones"] = new JsonArray(new JsonObject { ["at"] = 9000, ["length"] = 400, ["bossId"] = "placeholder" });
        File.WriteAllText(rangePath, range.ToJsonString());

        string cinderPath = Path.Combine(folder, "levels", "cinder-reach.json");
        JsonObject cinder = JsonNode.Parse(File.ReadAllText(cinderPath))!.AsObject();
        cinder.Remove("boss");
        cinder["placements"]!.AsObject().Remove("scatterZones");
        File.WriteAllText(cinderPath, cinder.ToJsonString());

        Result<Campaign, LoadError> loaded = CampaignStore.Load(folder);

        Assert.True(loaded.IsOk, string.Join("\n", loaded.Errors));
        LevelFile migrated = loaded.Value!.Levels[DefaultCampaign.TestRangeId];
        ScatterZone zone = Assert.Single(migrated.Placements.ScatterZones);
        Assert.True(zone.WholeLevel);
        Assert.Equal(7, zone.Seed);
        Assert.Equal(1.5f, zone.Density);
        Assert.Equal([ScatterKind.Pillar, ScatterKind.Arch], zone.Kinds);
        Assert.Equal(PirateStation.Id, migrated.Boss);
        Assert.Equal(BossCatalog.None, loaded.Value.Levels[DefaultCampaign.CinderReachId].Boss);
        Assert.Empty(loaded.Value.Levels[DefaultCampaign.CinderReachId].Placements.ScatterZones);
    }
}

public class DefaultCampaignTests
{
    [Fact]
    public void ShippedFiles_MatchTheCodeBuilders()
    {
        Result<Campaign, LoadError> loaded = CampaignStore.Load(DataTestHelpers.RepoDefaultCampaign());

        Assert.True(loaded.IsOk, string.Join("\n", loaded.Errors));
        Assert.Equal(DataTestHelpers.Fingerprint(DefaultCampaign.Create()), DataTestHelpers.Fingerprint(loaded.Value!));
    }

    [Fact]
    public void ShippedCampaign_RunsIronhold_ThenTheFangDogfight_ThenTidecrest()
    {
        Campaign campaign = DefaultCampaign.Create();

        Assert.Equal(LevelMode.Dogfight, campaign.Levels[DefaultCampaign.FangAmbushId].Mode);
        Assert.Contains(campaign.Galaxy.Links, l => l.FromNodeId == "node-ironhold" && l.ToNodeId == "node-fang");
        Assert.Contains(campaign.Galaxy.Links, l => l.FromNodeId == "node-fang" && l.ToNodeId == "node-tidecrest");
        Assert.Equal(EnvironmentPreset.Ocean.ToString(), campaign.Levels[DefaultCampaign.TidecrestSeaId].Environment.Ground.Scheme);
    }

    [Fact]
    public void ShippedCampaign_GivesEachRailLevelItsOwnBoss()
    {
        Campaign campaign = DefaultCampaign.Create();
        Assert.Equal(TrainingBot.Id, campaign.Levels[DefaultCampaign.TestRangeId].Boss);
        Assert.Equal(PirateStation.Id, campaign.Levels[DefaultCampaign.CinderReachId].Boss);
        Assert.Equal(Battlecruiser.Id, campaign.Levels[DefaultCampaign.VeilNebulaId].Boss);
        Assert.Equal(AsteroidHarvester.Id, campaign.Levels[DefaultCampaign.IronholdBeltId].Boss);
        Assert.Equal(RoboWarrior.Id, campaign.Levels[DefaultCampaign.TidecrestSeaId].Boss);
        Assert.All(campaign.Levels.Values.Where(l => l.Mode == LevelMode.Rail), l => Assert.NotNull(l.Placements.Checkpoints.PreBoss));
    }

    [Fact]
    public void ShippedCampaign_PassesValidation()
    {
        Result<Campaign, LoadError> loaded = CampaignStore.Load(DataTestHelpers.RepoDefaultCampaign());
        Assert.True(loaded.IsOk);

        List<ValidationIssue> errors = CampaignValidator.Validate(loaded.Value!).Where(i => i.Severity == IssueSeverity.Error).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    [Fact]
    public void TestRange_BuildsTheSameRailPropsWavesAndCues()
    {
        LevelFile level = DefaultCampaign.CreateTestRange();
        LevelRuntime runtime = LevelBuilder.Build(level);
        RailPath oldRail = RailPath.CreateTestCourse();

        // The authored rail is the old one; the runtime rail runs on past it for the boss.
        Assert.Equal(oldRail.Length, LevelBuilder.BuildRail(level).Length, 3);
        Assert.True(runtime.HasBoss);
        Assert.InRange(runtime.Rail.Length, oldRail.Length + LevelBuilder.BossArenaLength - 5f, oldRail.Length + LevelBuilder.BossArenaLength + 5f);

        // Props: the whole-level zone lays out exactly the old generator's props (the last stretch of rail bends a
        // little differently once the arena is added, so compare up to there; the moving obstacles are extra).
        float compareTo = oldRail.Length - 250f;
        List<Prop> oldProps = [.. PropField.GenerateTestCourse(oldRail).Props.Where(p => p.RailDistance < compareTo)];
        List<Prop> newProps = [.. runtime.Props.Props.Where(p => p.RailDistance < compareTo && p.Kind is PropKind.Pillar or PropKind.Block or PropKind.Arch)];
        Assert.Equal(oldProps.Count, newProps.Count);
        for (int i = 0; i < oldProps.Count; i++)
        {
            Assert.Equal(oldProps[i], newProps[i]);
        }

        Assert.Contains(runtime.Props.Props, p => p.Kind == PropKind.RiseTower);
        Assert.Contains(runtime.Props.Props, p => p.Kind == PropKind.CrossBar);

        // Waves: the old set, chasers included (compare sorted, since tails are listed separately), plus the newer enemies.
        static string Key(Wave w) => $"{w.At}|{w.Kind}|{w.Count}|{w.Offset}|{w.Step}|{w.Ahead}|{w.AheadStep}|{w.Direction}|{w.Bonus}";
        HashSet<EnemyKind> oldKinds = [.. TestCourseWaves.Create().Select(w => w.Kind)];
        Assert.Equal(TestCourseWaves.Create().Select(Key).Order(), runtime.Waves.Where(w => oldKinds.Contains(w.Kind)).Select(Key).Order());

        // Crew cues.
        Assert.Equal(TestCourseCrewEvents.Create(oldRail.Length), runtime.CrewCues);

        // The old scene looped 60 units before the end; the goal is within 10 units of that.
        Assert.InRange(runtime.Goal, oldRail.Length - 70f, oldRail.Length - 60f);
    }

    [Fact]
    public void Galaxy_HasSeventeenLevels_BranchingAndMeeting_AndEndsAtTheFangBlockade()
    {
        Campaign campaign = DefaultCampaign.Create();
        GalaxyFile galaxy = campaign.Galaxy;
        Assert.Equal(17, campaign.Levels.Count);
        Assert.Equal(17, galaxy.Nodes.Count);
        Assert.All(galaxy.Nodes, n => Assert.True(campaign.Levels.ContainsKey(n.LevelId!), n.Id));
        Assert.Equal(3, galaxy.Links.Count(l => l.FromNodeId == campaign.Info.StartNodeId));
        Assert.Equal(3, galaxy.Links.Count(l => l.ToNodeId == "node-ironhold"));
        Assert.Equal(2, galaxy.Links.Count(l => l.ToNodeId == "node-fangship"));
        Assert.Equal(3, galaxy.Links.Count(l => l.FromNodeId == "node-fangship"));
        Assert.Equal(2, galaxy.Links.Count(l => l.ToNodeId == "node-ashfall"));
        Assert.DoesNotContain(galaxy.Links, l => l.FromNodeId == "node-fang-blockade");
        Assert.Equal(FangClaw.Id, campaign.Levels[DefaultCampaign.FangBlockadeId].Boss);
    }

    [Fact]
    public void Round8Levels_HaveTheirBossesFogAndNewEnemies()
    {
        Campaign campaign = DefaultCampaign.Create();
        LevelFile Level(string id) => campaign.Levels[id];

        Assert.Equal(Silverback.Id, Level(DefaultCampaign.ArboreaId).Boss);
        Assert.Equal(Squid.Id, Level(DefaultCampaign.BrineNebulaId).Boss);
        Assert.Equal(Terraformer.Id, Level(DefaultCampaign.TerraNovaId).Boss);
        Assert.Equal(Combiner.Id, Level(DefaultCampaign.LunarId).Boss);
        Assert.Equal(LavaCrab.Id, Level(DefaultCampaign.IgnusId).Boss);
        Assert.Equal(Phantom.Id, Level(DefaultCampaign.DarkSpaceId).Boss);
        Assert.Equal("Kragg", Level(DefaultCampaign.FangBlockadeId).BossPilot?.Pilot);
        Assert.Equal("Gorrak", Level(DefaultCampaign.ArboreaId).BossPilot?.Pilot);

        LevelFile fangship = Level(DefaultCampaign.FangshipId);
        Assert.Equal(LevelMode.Dogfight, fangship.Mode);
        Assert.Equal(DogfightGoal.Station, fangship.DogfightGoal);

        foreach (string id in new[] { DefaultCampaign.BrineNebulaId, DefaultCampaign.TerraNovaId, DefaultCampaign.IgnusId, DefaultCampaign.DarkSpaceId })
        {
            Assert.NotEmpty(Level(id).Environment.FogZones);
        }

        Assert.Contains(Level(DefaultCampaign.ArboreaId).Placements.Waves, w => w.Kind == EnemyKind.CanopyLurker);
        Assert.Contains(Level(DefaultCampaign.ArboreaId).Placements.ScatterZones, z => z.Kinds.Contains(ScatterKind.Canopy));
        Assert.Contains(Level(DefaultCampaign.BrineNebulaId).Placements.Waves, w => w.Kind == EnemyKind.SpaceWhale);
        Assert.Contains(Level(DefaultCampaign.LunarId).Placements.Waves, w => w.Kind == EnemyKind.Comet);
        Assert.Contains(Level(DefaultCampaign.IgnusId).Placements.Waves, w => w.Kind == EnemyKind.LavaWave);
        Assert.Contains(Level(DefaultCampaign.DarkSpaceId).Placements.Waves, w => w.Kind == EnemyKind.BlackHole);
    }

    [Fact]
    public void FangBlockade_HasThreeStations_OnAStraightRail_WithNoTailsInside()
    {
        LevelFile level = DefaultCampaign.Create().Levels[DefaultCampaign.FangBlockadeId];
        var rail = new RailPath([.. level.Rail.ControlPoints.Select(p => p.ToVector3())]);
        List<PropPlacement> stations = [.. level.Placements.Props.Where(p => p.Kind == PropPlacementKind.Station)];

        Assert.Equal(3, stations.Count);
        Assert.All(level.Rail.ControlPoints, p => Assert.Equal(0f, p.X));
        foreach (PropPlacement station in stations)
        {
            (float start, _, float end) = LevelBuilder.StationSpan(station, rail);
            Assert.True(end < level.Placements.Checkpoints.Goal - 200f);
            Assert.DoesNotContain(level.Placements.Tails, t => t.At >= start - 50f && t.At <= end);
            Assert.DoesNotContain(level.Placements.Waves, w => w.At + w.Ahead >= start && w.At <= end);
        }

        // Each station brings its own gates, reactor and escape shutter.
        List<Wave> waves = LevelBuilder.Build(level).Waves.Where(w => w.Kind == EnemyKind.Reactor).ToList();
        Assert.Equal(3, waves.Count);
    }

    [Fact]
    public void Round7Levels_ShowOffTheNightWeatherObstaclesAndNewBosses()
    {
        Campaign campaign = DefaultCampaign.Create();
        LevelFile neon = campaign.Levels[DefaultCampaign.NeonRainId];
        LevelFile frost = campaign.Levels[DefaultCampaign.FrostfangMoonId];
        LevelFile ash = campaign.Levels[DefaultCampaign.AshfallCraterId];

        Assert.Equal(UltraTank.Id, neon.Boss);
        Assert.Equal(AstroSpider.Id, frost.Boss);
        Assert.Equal(Hydra.Id, ash.Boss);

        Assert.True(neon.Environment.IsDark);
        Assert.Equal(WeatherKind.Rain, neon.Environment.Weather?.Kind);
        Assert.True(neon.Environment.Weather?.Lightning);
        Assert.Equal(WeatherKind.Snow, frost.Environment.Weather?.Kind);
        Assert.Equal(WeatherKind.Ash, ash.Environment.Weather?.Kind);

        Assert.Contains(neon.Placements.Props, p => p.Kind == PropPlacementKind.Shutter);
        Assert.Contains(neon.Placements.Props, p => p.Kind == PropPlacementKind.CycleGate);
        Assert.Contains(frost.Placements.Props, p => p.Kind == PropPlacementKind.HangarDoor);
        Assert.Contains(ash.Placements.ScatterZones, z => z.Kinds.Contains(ScatterKind.LavaPlumes));
        Assert.All([neon, frost, ash], l => Assert.Contains(l.Placements.Waves, w => w.Kind == EnemyKind.BombTank));
    }

    [Fact]
    public void Variations_ShowOffTheEnvironments()
    {
        Campaign campaign = DefaultCampaign.Create();
        LevelFile cinder = campaign.Levels[DefaultCampaign.CinderReachId];
        LevelFile veil = campaign.Levels[DefaultCampaign.VeilNebulaId];
        LevelFile ironhold = campaign.Levels[DefaultCampaign.IronholdBeltId];

        Assert.Equal(EnvironmentPreset.LavaWorld, cinder.Environment.Preset);
        Assert.Equal(2, cinder.Environment.Backdrop.OfType<SunBackdrop>().Count());

        Assert.Equal(GroundMode.None, veil.Environment.Ground.Mode);
        Assert.NotNull(veil.Environment.Stars);
        Assert.Contains(veil.Environment.Backdrop, b => b is NebulaBackdrop);
        Assert.DoesNotContain(veil.Placements.Waves, w => w.Kind == EnemyKind.Turret);

        Assert.Equal(EnvironmentPreset.AsteroidField, ironhold.Environment.Preset);
        Assert.Contains(ironhold.Environment.Backdrop, b => b is MoonBackdrop);
    }
}

public class CampaignValidatorTests
{
    private static List<ValidationIssue> Errors(Campaign campaign) =>
        CampaignValidator.Validate(campaign).Where(i => i.Severity == IssueSeverity.Error).ToList();

    private static List<ValidationIssue> Warnings(Campaign campaign) =>
        CampaignValidator.Validate(campaign).Where(i => i.Severity == IssueSeverity.Warning).ToList();

    private static LevelFile TestRange(Campaign campaign) => campaign.Levels[DefaultCampaign.TestRangeId];

    [Fact]
    public void Default_HasNoErrors() => Assert.Empty(Errors(DefaultCampaign.Create()));

    [Fact]
    public void GoalPastTheRail_IsAnError()
    {
        Campaign campaign = DefaultCampaign.Create();
        TestRange(campaign).Placements.Checkpoints.Goal = 999_999f;
        Assert.Contains(Errors(campaign), e => e.Target.Path == "placements.checkpoints.goal");
    }

    [Fact]
    public void CheckpointsOutOfOrder_AreErrors()
    {
        Campaign campaign = DefaultCampaign.Create();
        CheckpointsData c = TestRange(campaign).Placements.Checkpoints;
        c.Midway = c.PreBoss + 10f;
        Assert.Contains(Errors(campaign), e => e.Target.Path == "placements.checkpoints.preBoss");
    }

    [Fact]
    public void CrewEventForSomeoneNotInTheSquad_IsAWarning()
    {
        // It still plays (another wingmate stands in), so it warns rather than blocks.
        Campaign campaign = DefaultCampaign.Create();
        TestRange(campaign).Placements.CrewEvents.Add(new CrewEventPlacement { At = 500f, Who = "Nobody" });
        List<ValidationIssue> issues = CampaignValidator.Validate(campaign);
        Assert.Contains(issues, e => e.Severity == IssueSeverity.Warning && e.Target.LevelId == DefaultCampaign.TestRangeId && e.Target.Path.StartsWith("placements.crewEvents"));
        Assert.DoesNotContain(Errors(campaign), e => e.Target.Path.StartsWith("placements.crewEvents"));
    }

    [Fact]
    public void ChaseForTheLead_IsAWarning()
    {
        Campaign campaign = DefaultCampaign.Create();
        TestRange(campaign).Placements.CrewEvents.Add(new CrewEventPlacement { At = 500f, Kind = CrewEventPlacementKind.Chase, Who = "Grizz" });
        Assert.Contains(CampaignValidator.Validate(campaign), e => e.Severity == IssueSeverity.Warning && e.Target.Path.StartsWith("placements.crewEvents"));
    }

    [Fact]
    public void ChangingTheLead_LeavesTheDefaultCampaignWithoutErrors()
    {
        // Intros are the lead's whoever is named, and briefings use the "Lead" speaker. (Lizzie stays: she has
        // a briefing line, and a line from a pilot who isn't flying is a real error.)
        Campaign campaign = DefaultCampaign.Create();
        campaign.Info.Settings.LeadPilot = "Sable";
        campaign.Info.Settings.Wingmates = ["Lizzie", "Rook", "Rivet"];
        Assert.Empty(Errors(campaign));
    }

    [Fact]
    public void MissingStartNode_IsAnError()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Info.StartNodeId = "nowhere";
        Assert.Contains(Errors(campaign), e => e.Target.Path == "startNodeId");
    }

    [Fact]
    public void UnreachableNode_IsAnError()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Galaxy.Links.RemoveAll(l => l.ToNodeId == "node-veil");
        Assert.Contains(Errors(campaign), e => e.Target.Path == "nodes[node-veil]");
    }

    [Fact]
    public void NodeWithUnknownLevel_IsAnError()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Galaxy.Nodes[1].LevelId = "missing";
        Assert.Contains(Errors(campaign), e => e.Message.Contains("missing"));
    }

    [Fact]
    public void LinkBackIntoStart_IsOnlyAWarning()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Galaxy.Links.Add(new LinkData { FromNodeId = "node-ironhold", ToNodeId = "node-test-range" });

        Assert.Empty(Errors(campaign));
        Assert.Contains(Warnings(campaign), w => w.Target.Path == "links");
    }

    [Fact]
    public void LongBriefingLine_IsAnError()
    {
        Campaign campaign = DefaultCampaign.Create();
        TestRange(campaign).Briefing.Lines.Add(new BriefingLine { Speaker = "Hale", Text = new string('A', 91) });
        Assert.Contains(Errors(campaign), e => e.Target.Path.StartsWith("briefing.lines"));
    }

    [Fact]
    public void DogfightMode_IsAccepted_AndItsRailIsNotChecked()
    {
        Campaign campaign = DefaultCampaign.Create();
        LevelFile level = TestRange(campaign);
        level.Mode = LevelMode.Dogfight;
        level.Rail.ControlPoints.RemoveRange(1, level.Rail.ControlPoints.Count - 1); // a broken rail doesn't matter now

        Assert.Empty(Errors(campaign));
        Assert.Contains(Warnings(campaign), w => w.Target.LevelId == level.Id && w.Message.Contains("ignore"));
    }

    [Fact]
    public void BadSquadSettings_AreErrors()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Info.Settings.LeadPilot = "Grizz";
        campaign.Info.Settings.Wingmates = ["Lizzie", "Lizzie", "Grizz"];
        List<ValidationIssue> errors = Errors(campaign);
        Assert.Contains(errors, e => e.Message.Contains("different pilot"));
        Assert.Contains(errors, e => e.Message.Contains("lead pilot"));
    }

    [Fact]
    public void TurretInSpace_IsAWarning()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Levels[DefaultCampaign.VeilNebulaId].Placements.Waves.Add(new WavePlacement { Kind = EnemyKind.Turret, At = 500f });
        Assert.Contains(Warnings(campaign), w => w.Message.Contains("Turret needs ground"));
    }

    [Fact]
    public void WalkersAndLaunchersInSpace_AreWarnings()
    {
        Campaign campaign = DefaultCampaign.Create();
        LevelFile veil = campaign.Levels[DefaultCampaign.VeilNebulaId];
        veil.Placements.Waves.Add(new WavePlacement { Kind = EnemyKind.Robot, At = 500f });
        veil.Placements.Waves.Add(new WavePlacement { Kind = EnemyKind.MissileLauncher, At = 600f });
        Assert.Contains(Warnings(campaign), w => w.Message.Contains("Robot needs ground"));
        Assert.Contains(Warnings(campaign), w => w.Message.Contains("MissileLauncher needs ground"));
    }

    [Fact]
    public void PartsAndBossPieces_CantBePlacedAsWaves()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Levels[DefaultCampaign.TestRangeId].Placements.Waves.Add(new WavePlacement { Kind = EnemyKind.Window, At = 500f });
        Assert.Contains(Errors(campaign), e => e.Message.Contains("Window can't be placed"));
    }

    [Fact]
    public void UnknownBoss_IsAnError()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Levels[DefaultCampaign.CinderReachId].Boss = "giant-space-crab";
        Assert.Contains(Errors(campaign), e => e.Message.Contains("Unknown boss"));
    }

    [Fact]
    public void ZoneWithNoLength_IsAnError()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Levels[DefaultCampaign.CinderReachId].Placements.ScatterZones.Add(new ScatterZone { At = 500f, Length = 0f });
        Assert.Contains(Errors(campaign), e => e.Message.Contains("length above zero"));
    }

    [Fact]
    public void SpaceWithNothingMoving_IsAWarning()
    {
        Campaign campaign = DefaultCampaign.Create();
        LevelFile veil = campaign.Levels[DefaultCampaign.VeilNebulaId];
        veil.Environment.Stars = null;
        veil.Environment.Backdrop.Clear();
        Assert.Contains(Warnings(campaign), w => w.Target.LevelId == veil.Id && w.Target.Path == "environment");
    }
}

public class RailSpacePlacementTests
{
    [Fact]
    public void ReshapingTheRail_KeepsPlacementsAtTheirDistanceAndOffset()
    {
        LevelFile level = DefaultCampaign.CreateTestRange();
        level.Placements.Props.Add(new PropPlacement { Kind = PropPlacementKind.Gate, At = 2000f, X = 3f, Y = 1f });

        WavePlacement waveBefore = level.Placements.Waves[5] with { };
        PropPlacement gateBefore = level.Placements.Props[^1] with { };

        // Bend the rail hard to the side.
        LevelEditing.SetRail(level, level.Rail.ControlPoints.Select((p, i) => new Vector3(p.X + (i * 30f), p.Y, p.Z)));

        Assert.Equal(waveBefore, level.Placements.Waves[5]);
        Assert.Equal(gateBefore, level.Placements.Props[^1]);

        // And the gate still sits at its box offset on the new rail.
        RailPath rail = LevelBuilder.BuildRail(level);
        Prop gate = LevelBuilder.ToProp(level.Placements.Props[^1], rail, hasGround: true);
        RailFrame frame = rail.Evaluate(2000f);
        Assert.True(Vector3.Distance(frame.ToWorld(new Vector2(3f, 1f)), gate.Position) < 1e-3f);
    }

    [Fact]
    public void GroundProps_StandOnTheGround_SpacePropsFloatAtBoxHeight()
    {
        RailPath rail = RailPath.CreateTestCourse();
        var pillar = new PropPlacement { Kind = PropPlacementKind.Pillar, At = 1000f, X = 5f, Y = 0f };

        Assert.Equal(0f, LevelBuilder.ToProp(pillar, rail, hasGround: true).Position.Y, 3);
        Assert.Equal(rail.Evaluate(1000f).Position.Y, LevelBuilder.ToProp(pillar, rail, hasGround: false).Position.Y, 2);
    }

    [Fact]
    public void TailPlacement_SpawnsChasersBehind()
    {
        Wave wave = LevelBuilder.ToWave(new TailPlacement { At = 100f, Count = 2, Offset = new Vec2(-3f, 0f), Step = new Vec2(6f, 0f) });
        Assert.Equal(EnemyKind.Chaser, wave.Kind);
        Assert.True(wave.Ahead < 0f);
        Assert.True(wave.AheadStep < 0f);
    }

    [Fact]
    public void CrewCuesKeepThePilotIdForTheSquadToResolve()
    {
        var level = new LevelFile();
        level.Placements.CrewEvents.Add(new CrewEventPlacement { At = 10f, Who = "Nobody" });
        level.Placements.Assists.Add(new AssistPlacement { At = 20f });
        List<CrewEventCue> cues = LevelBuilder.BuildCrewCues(level);
        Assert.Equal(new PilotId("Nobody"), cues[0].Who);
        Assert.True(cues[1].Anyone);
    }
}

public class EnvironmentPresetTests
{
    [Theory]
    [MemberData(nameof(AllPresets))]
    public void Preset_RoundTripsThroughJson(EnvironmentPreset preset)
    {
        var level = new LevelFile { Environment = EnvironmentPresets.Create(preset) };
        string json = CampaignJson.Write(level);
        LevelFile? back = CampaignStore.TryReadLevel(json, out string? error);

        Assert.Null(error);
        Assert.Equal(json, CampaignJson.Write(back!));
    }

    [Theory]
    [MemberData(nameof(AllPresets))]
    public void Preset_HasValidColoursAndFewEnoughBackdrops(EnvironmentPreset preset)
    {
        EnvironmentData env = EnvironmentPresets.Create(preset);
        Assert.InRange(env.Ground.Colours.Count, 2, 4);
        Assert.All(env.Ground.Colours, c => Assert.True(HexColour.TryParse(c, out _)));
        Assert.InRange(env.Backdrop.Count, 0, EnvironmentData.MaxBackdrop);
    }

    [Fact]
    public void GrasslandDay_MatchesTheOriginalLook()
    {
        EnvironmentData env = EnvironmentPresets.Create(EnvironmentPreset.GrasslandDay);
        Assert.Equal(["#3F8F4A", "#34783D"], env.Ground.Colours);
        Vector3 sky = HexColour.ParseOrMagenta(env.Sky.Top);
        Assert.True(Vector3.Distance(sky, new Vector3(0.36f, 0.55f, 0.85f)) < 0.01f);
    }

    public static TheoryData<EnvironmentPreset> AllPresets()
    {
        var data = new TheoryData<EnvironmentPreset>();
        foreach (EnvironmentPreset preset in Enum.GetValues<EnvironmentPreset>())
        {
            data.Add(preset);
        }

        return data;
    }
}
