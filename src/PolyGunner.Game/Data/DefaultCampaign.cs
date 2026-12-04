using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Data;

/// <summary>
/// Builds the shipped <c>campaigns/Default</c> campaign from code: the original test range, converted from its code
/// builders (rail, scatter, waves, chasers and crew cues), three shorter variations on two branches, the Fang
/// Ambush dogfight, and the Tidecrest Sea finale. Each rail level ends with its own boss: the Training Bot on the test
/// range, the Pirate Station at Cinder Reach, the Battlecruiser in the Veil, the Asteroid Harvester at Ironhold and the
/// Robo Warrior over Tidecrest.
/// The JSON in the repo was written from this (<c>PolyGunner --write-default-campaign &lt;folder&gt;</c>), and a test
/// checks the two still agree.
/// </summary>
public static class DefaultCampaign
{
    public const string TestRangeId = "test-range";
    public const string CinderReachId = "cinder-reach";
    public const string VeilNebulaId = "veil-nebula";
    public const string IronholdBeltId = "ironhold-belt";
    public const string FangAmbushId = "fang-ambush";
    public const string TidecrestSeaId = "tidecrest-sea";

    /// <summary>The whole default campaign.</summary>
    public static Campaign Create()
    {
        var campaign = new Campaign
        {
            Info = new CampaignFile
            {
                Id = "Default",
                Title = "PolyGunner",
                StartNodeId = "node-test-range",
                Settings = new CampaignSettings { LeadPilot = "Sable", Wingmates = ["Rook", "Brock", "Rivet"] },
            },
            Galaxy = CreateGalaxy(),
        };

        LevelFile testRange = CreateTestRange();
        campaign.Levels[testRange.Id] = testRange;

        foreach (LevelFile level in CreateVariations())
        {
            campaign.Levels[level.Id] = level;
        }

        return campaign;
    }

    /// <summary>The original test course as data, exactly as the code builders lay it out.</summary>
    public static LevelFile CreateTestRange()
    {
        IReadOnlyList<Vector3> points = RailPath.TestCoursePoints();
        float length = new RailPath(points).Length;

        // The old scene restarted 60 units before the end of the rail; the goal sits there.
        float goal = MathF.Floor((length - 60f) / 10f) * 10f;

        var level = new LevelFile
        {
            Id = TestRangeId,
            Name = "Test Range",
            Environment = EnvironmentPresets.Create(EnvironmentPreset.GrasslandDay),
            Rail = new RailData { ControlPoints = [.. points.Select(Vec3.From)], BaseSpeed = new FlightTuning().CruiseSpeed },
            Boss = TrainingBot.Id,
            RandomAssists = true,
        };

        // The original scatter over the whole course, plus stretches of moving obstacles.
        level.Placements.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 1, Density = 1f });
        level.Placements.ScatterZones.Add(new ScatterZone { At = 4950f, Length = 400f, Seed = 11, Kinds = [ScatterKind.RiseTower] });
        level.Placements.ScatterZones.Add(new ScatterZone { At = 8050f, Length = 300f, Seed = 12, Kinds = [ScatterKind.CrossBars] });

        foreach (Wave wave in TestCourseWaves.Create())
        {
            if (wave.Kind == EnemyKind.Chaser)
            {
                level.Placements.Tails.Add(new TailPlacement
                {
                    At = wave.At,
                    Count = wave.Count,
                    Offset = Vec2.From(wave.Offset),
                    Step = wave.Count > 1 ? Vec2.From(wave.Step) : new Vec2(6f, 0f),
                });
            }
            else
            {
                level.Placements.Waves.Add(FromWave(wave));
            }
        }

        // The newer enemies, one stretch each, in the gaps between the original waves.
        level.Placements.Waves.AddRange(
        [
            new WavePlacement { Kind = EnemyKind.PlasmaBaller, At = 1100f, Count = 2, Offset = new Vec2(-6f, 1f), Step = new Vec2(12f, 2f), Ahead = 150f, AheadStep = 30f },
            new WavePlacement { Kind = EnemyKind.Kamikaze, At = 1850f, Count = 2, Offset = new Vec2(-5f, 2f), Step = new Vec2(10f, 0f), Ahead = 130f, AheadStep = 20f },
            new WavePlacement { Kind = EnemyKind.MissileLauncher, At = 2250f, Count = 2, Offset = new Vec2(-8f, 0f), Step = new Vec2(16f, 0f), Ahead = 160f, AheadStep = 40f },
            new WavePlacement { Kind = EnemyKind.Splitter, At = 2800f, Offset = new Vec2(0f, 2f), Ahead = 140f },
            new WavePlacement { Kind = EnemyKind.PlasmaBomb, At = 3350f, Count = 3, Offset = new Vec2(-6f, -1f), Step = new Vec2(6f, 2.5f), Ahead = 150f, AheadStep = 35f },
            new WavePlacement { Kind = EnemyKind.Robot, At = 3850f, Ahead = 140f, Direction = 1f },
            new WavePlacement { Kind = EnemyKind.Phoenix, At = 5150f, Count = 2, Offset = new Vec2(-6f, 3f), Step = new Vec2(12f, 0f), Ahead = 140f, AheadStep = 10f },
            new WavePlacement { Kind = EnemyKind.Splitter, At = 6300f, Count = 2, Offset = new Vec2(-6f, 2f), Step = new Vec2(12f, 0f), Ahead = 140f, AheadStep = 20f },
            new WavePlacement { Kind = EnemyKind.Robot, At = 7000f, Ahead = 150f, Direction = -1f },
            new WavePlacement { Kind = EnemyKind.Kamikaze, At = 8700f, Count = 3, Offset = new Vec2(-7f, 0f), Step = new Vec2(7f, 2f), Ahead = 130f, AheadStep = 15f },
            new WavePlacement { Kind = EnemyKind.PlasmaBaller, At = 9300f, Offset = new Vec2(0f, 3f), Ahead = 150f },
            new WavePlacement { Kind = EnemyKind.Phoenix, At = 9900f, Offset = new Vec2(0f, 2f), Ahead = 140f },
        ]);

        foreach (CrewEventCue cue in TestCourseCrewEvents.Create(length))
        {
            level.Placements.CrewEvents.Add(new CrewEventPlacement
            {
                At = cue.At,
                Kind = cue.Kind switch
                {
                    CrewEventKind.Intro => CrewEventPlacementKind.Intro,
                    CrewEventKind.Rescue => CrewEventPlacementKind.Rescue,
                    _ => CrewEventPlacementKind.Chase,
                },
                Who = cue.Who.ToString(),
            });
        }

        level.Placements.Checkpoints = new CheckpointsData
        {
            Midway = MathF.Round(goal * 0.5f / 10f) * 10f,
            PreBoss = MathF.Round(goal * 0.88f / 10f) * 10f,
            Goal = goal,
        };

        level.Briefing = new BriefingData
        {
            PlanetZoomSeconds = 3f,
            Lines =
            [
                new BriefingLine { Speaker = "Hale", Text = "Morning, squad. The range on Verdance is set up for live fire. Targets are real.", Hold = 2.5f },
                new BriefingLine { Speaker = "Hale", Text = "Watch your six out there. If something sits on your tail, brake and let it pass.", Hold = 2.5f },
                new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Copy, Admiral. Wings, keep it tight and try not to embarrass me.", Hold = 2f },
            ],
        };

        return level;
    }

    /// <summary>
    /// The galaxy: Test Range leads to Cinder Reach or the Veil Nebula; both lead to Ironhold Belt, then Fang Ambush,
    /// then the Tidecrest Sea.
    /// </summary>
    public static GalaxyFile CreateGalaxy() => new()
    {
        Bodies =
        [
            new PlanetBody
            {
                Id = "verdance", Name = "Verdance", Position = new Vec3(-30f, 0f, 10f),
                Planet = new PlanetParams { Radius = 6f, Primary = "#3A7AC8", Secondary = "#3F8F4A", Tertiary = "#E8EEF4", Pattern = PlanetPattern.Continents, PatternSeed = 3, Atmosphere = "#A0D0FF" },
            },
            new PlanetBody
            {
                Id = "cinder", Name = "Cinder Reach", Position = new Vec3(0f, 4f, -18f),
                Planet = new PlanetParams { Radius = 5f, SpinSpeed = 14f, Primary = "#3A2420", Secondary = "#FF6A10", Tertiary = "#FFB030", Pattern = PlanetPattern.Lava, PatternSeed = 7, Atmosphere = "#FF5010", Moons = [new MoonData { Radius = 0.8f, Distance = 9f, Speed = 30f, Colour = "#806050" }] },
            },
            new NebulaBody
            {
                Id = "veil", Name = "Veil Nebula", Position = new Vec3(2f, -3f, 22f),
                Size = new Vec3(18f, 7f, 12f), ColourA = "#8040C0", ColourB = "#30A0D0", PuffCount = 26, Density = 0.55f, Seed = 3,
            },
            new AsteroidBeltBody
            {
                Id = "ironhold", Name = "Ironhold Belt", Position = new Vec3(34f, 0f, 0f),
                Shape = BeltShape.Ring, Radius = 10f, Width = 4f, RockCount = 48, RockSizeMin = 0.5f, RockSizeMax = 1.3f, Colour = "#A09080", Seed = 5,
            },
            new ArmadaBody
            {
                Id = "kragg-fleet", Name = "Kragg's Armada", Position = new Vec3(40f, 6f, -10f),
                ShipCount = 5, Formation = ArmadaFormation.Wedge, Spread = 4f,
            },
            new PlanetBody
            {
                Id = "ringed-giant", Name = "Thule", Position = new Vec3(40f, -14f, -64f),
                Planet = new PlanetParams { Radius = 9f, SpinSpeed = 6f, AxialTilt = 25f, Primary = "#C8A070", Secondary = "#A07850", Tertiary = "#E8D0A0", Pattern = PlanetPattern.Gas, Rings = new PlanetRings() },
            },
            new ArmadaBody
            {
                Id = "fang-nest", Name = "Fang Nest", Position = new Vec3(52f, 2f, 8f),
                ShipCount = 4, Formation = ArmadaFormation.Wedge, Spread = 3f,
            },
            new PlanetBody
            {
                Id = "tidecrest", Name = "Tidecrest", Position = new Vec3(70f, -4f, 26f),
                Planet = new PlanetParams { Radius = 6.5f, SpinSpeed = 9f, AxialTilt = 12f, Primary = "#1A5AB0", Secondary = "#2A9AC8", Tertiary = "#F0F6FF", Pattern = PlanetPattern.Continents, PatternSeed = 11, Atmosphere = "#70C0FF", Moons = [new MoonData { Radius = 0.7f, Distance = 10f, Speed = 22f, Colour = "#C8D0D8" }] },
            },
        ],
        Nodes =
        [
            new NodeData { Id = "node-test-range", BodyId = "verdance", LevelId = TestRangeId },
            new NodeData { Id = "node-cinder", BodyId = "cinder", LevelId = CinderReachId },
            new NodeData { Id = "node-veil", BodyId = "veil", LevelId = VeilNebulaId },
            new NodeData { Id = "node-ironhold", BodyId = "ironhold", LevelId = IronholdBeltId },
            new NodeData { Id = "node-fang", BodyId = "fang-nest", LevelId = FangAmbushId },
            new NodeData { Id = "node-tidecrest", BodyId = "tidecrest", LevelId = TidecrestSeaId },
        ],
        Links =
        [
            new LinkData { FromNodeId = "node-test-range", ToNodeId = "node-cinder" },
            new LinkData { FromNodeId = "node-test-range", ToNodeId = "node-veil" },
            new LinkData { FromNodeId = "node-cinder", ToNodeId = "node-ironhold" },
            new LinkData { FromNodeId = "node-veil", ToNodeId = "node-ironhold" },
            new LinkData { FromNodeId = "node-ironhold", ToNodeId = "node-fang" },
            new LinkData { FromNodeId = "node-fang", ToNodeId = "node-tidecrest" },
        ],
    };

    /// <summary>The short follow-on levels, each made from the test range with a different look, the dogfight, and the finale.</summary>
    public static IEnumerable<LevelFile> CreateVariations()
    {
        // ---- Cinder Reach: lava world with two suns ------------------------------------------------
        LevelFile cinder = LevelEditing.CreateVariation(CreateTestRange(), CinderReachId, "Cinder Reach", seed: 2, pointCount: 34, EnvironmentPreset.LavaWorld);
        cinder.Environment.Backdrop.Add(new SunBackdrop { Azimuth = 35f, Elevation = 12f, Size = 5f, Colour = "#FFF0D0", GlowColour = "#FF9040", GlowSize = 1.8f });
        cinder.Environment.Music = "inferno";
        cinder.Boss = PirateStation.Id;
        foreach (WavePlacement turrets in cinder.Placements.Waves.Where(w => w.Kind == EnemyKind.Turret && w.At == 4900f))
        {
            turrets.At = 4910f; // moved in the editor, clear of the scenery there
        }
        cinder.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Cinder Reach. Kragg's foundries sit in the lava fields. Knock out their turrets.", Hold = 2.5f },
            new BriefingLine { Speaker = "Kragg", Text = "Little pups, flying into my furnace? I'll have your hulls melted by supper.", Hold = 2.5f },
        ];

        // ---- Veil Nebula: open space, stars streaming past ----------------------------------------------
        LevelFile veil = LevelEditing.CreateVariation(CreateTestRange(), VeilNebulaId, "Veil Nebula", seed: 3, pointCount: 30, EnvironmentPreset.DeepSpaceNebula);
        veil.Environment.Music = "nebula";
        veil.Boss = Battlecruiser.Id;
        veil.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "The Veil hides a supply route. No ground out there, so nothing to hide behind.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Stay close, everyone. Sensors go fuzzy in the gas.", Hold = 2f },
            new BriefingLine { Speaker = "Hale", Text = "Something big is guarding that route. If it's a capital ship, find a way inside.", Hold = 2.5f },
        ];

        // ---- Ironhold Belt: asteroid field with a moon backdrop -------------------------------------------
        LevelFile ironhold = LevelEditing.CreateVariation(CreateTestRange(), IronholdBeltId, "Ironhold Belt", seed: 4, pointCount: 38, EnvironmentPreset.AsteroidField);
        ironhold.Environment.Music = "siege";
        ironhold.Boss = AsteroidHarvester.Id;
        float ironholdGoal = ironhold.Placements.Checkpoints.Goal;
        ironhold.Placements.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 41, Density = 0.8f, Kinds = [ScatterKind.Asteroids] });
        ironhold.Placements.ScatterZones.Add(new ScatterZone
        {
            At = MathF.Round(ironholdGoal * 0.3f / 10f) * 10f,
            Length = MathF.Round(ironholdGoal * 0.35f / 10f) * 10f,
            Seed = 42,
            Kinds = [ScatterKind.Armada],
        });
        ironhold.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Kragg's armada is massing at Ironhold. Punch through the belt and break them up.", Hold = 2.5f },
            new BriefingLine { Speaker = "Kragg", Text = "Come, then. My fleet has been so bored waiting for you.", Hold = 2f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Let's not keep him waiting. Wings, on me.", Hold = 2f },
        ];

        // ---- Tidecrest Sea: the finale, low over an ocean world --------------------------------------------
        LevelFile tidecrest = LevelEditing.CreateVariation(CreateTestRange(), TidecrestSeaId, "Tidecrest Sea", seed: 5, pointCount: 36, EnvironmentPreset.Ocean);
        tidecrest.Environment.Music = MusicTracks.Action;
        tidecrest.Boss = RoboWarrior.Id;
        tidecrest.Environment.Backdrop.Add(new SunBackdrop { Azimuth = -25f, Elevation = 18f, Size = 4f, Colour = "#FFF8E8", GlowColour = "#FFD890", GlowSize = 1.6f });
        tidecrest.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Kragg has fallen back to Tidecrest. Nothing but ocean down there, and his last card.", Hold = 2.5f },
            new BriefingLine { Speaker = "Kragg", Text = "You've met my fleet. Now meet my champion. Steel does not bleed, pups.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Everything's got a weak spot. Find it. Wings, on me, one last time.", Hold = 2f },
        ];

        return [cinder, veil, ironhold, CreateFangAmbush(), tidecrest];
    }

    /// <summary>
    /// Fang Ambush: the 4-on-4 dogfight against Kragg's aces, past Ironhold. Free flight, so it has no placements;
    /// the short rail is only there so the editor has something to draw.
    /// </summary>
    public static LevelFile CreateFangAmbush()
    {
        var level = new LevelFile
        {
            Id = FangAmbushId,
            Name = "Fang Ambush",
            Mode = LevelMode.Dogfight,
            Environment = EnvironmentPresets.Create(EnvironmentPreset.Space),
            Rail = new RailData { ControlPoints = [new Vec3(0f, 8f, 0f), new Vec3(0f, 8f, -400f)] },
        };

        level.Environment.Music = "siege";
        level.Placements.Checkpoints.Goal = 390f;
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Fang Squadron is waiting past the belt. Four aces, no escorts. Take them all down.", Hold = 2.5f },
            new BriefingLine { Speaker = "Kragg", Text = "My Fangs will pick your little squad apart.", Hold = 2f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Four on four. Pick a target and stay on it.", Hold = 2f },
        ];

        return level;
    }

    private static WavePlacement FromWave(Wave wave) => new()
    {
        Kind = wave.Kind,
        At = wave.At,
        Count = wave.Count,
        Offset = Vec2.From(wave.Offset),
        Step = Vec2.From(wave.Step),
        Ahead = wave.Ahead,
        AheadStep = wave.AheadStep,
        Direction = wave.Direction,
        Bonus = wave.Bonus,
    };
}
