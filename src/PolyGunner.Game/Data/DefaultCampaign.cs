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
/// Ambush dogfight, the Tidecrest Sea, and the Round 8 levels through to the Fang Blockade finale (in
/// <c>DefaultCampaignRound8</c>). Each rail level ends with its own boss: the Training Bot on the test
/// range, the Pirate Station at Cinder Reach, the Battlecruiser in the Veil, the Asteroid Harvester at Ironhold and the
/// Robo Warrior over Tidecrest (the Round 8 bosses are listed there).
/// The JSON in the repo was written from this (<c>PolyGunner --write-default-campaign &lt;folder&gt;</c>), and a test
/// checks the two still agree.
/// </summary>
public static partial class DefaultCampaign
{
    public const string TestRangeId = "test-range";
    public const string CinderReachId = "cinder-reach";
    public const string VeilNebulaId = "veil-nebula";
    public const string IronholdBeltId = "ironhold-belt";
    public const string FangAmbushId = "fang-ambush";
    public const string TidecrestSeaId = "tidecrest-sea";
    public const string NeonRainId = "neon-rain";
    public const string FrostfangMoonId = "frostfang-moon";
    public const string AshfallCraterId = "ashfall-crater";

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
                Epilogue = ["KRAGG HAS FALLEN.", "THE FANGS ARE SCATTERED,", "AND THE FRONTIER IS FREE.", "", "WELL FLOWN, SQUAD."],
                Settings = new CampaignSettings { LeadPilot = "Sable", Wingmates = ["Rook", "Brock", "Rivet"] },
            },
            Galaxy = CreateGalaxy(),
        };

        LevelFile testRange = ShortenToGoal(CreateTestRange(), TestRangeShare);
        campaign.Levels[testRange.Id] = testRange;

        foreach (LevelFile level in CreateVariations().Concat(CreateRound8Levels()))
        {
            campaign.Levels[level.Id] = level;
        }

        return campaign;
    }

    /// <summary>The share of the original course the shipped Test Range flies before its boss (it felt a little long).</summary>
    public const float TestRangeShare = 0.78f;

    /// <summary>
    /// Brings a level's goal in to <paramref name="share"/> of where it was, dropping the waves, tails, crew events and
    /// scatter zones past the new goal and moving the checkpoints to match. The rail is left as it is: the boss fight
    /// starts at the goal, and nothing past it is scattered.
    /// </summary>
    public static LevelFile ShortenToGoal(LevelFile level, float share)
    {
        float goal = MathF.Floor(level.Placements.Checkpoints.Goal * share / 10f) * 10f;
        float lastWave = goal - 150f;
        level.Placements.Waves.RemoveAll(w => w.At > lastWave);
        level.Placements.Tails.RemoveAll(t => t.At > lastWave);
        level.Placements.CrewEvents.RemoveAll(c => c.At > lastWave);
        level.Placements.ScatterZones.RemoveAll(z => !z.WholeLevel && z.At >= goal);
        level.Placements.Checkpoints = new CheckpointsData
        {
            Midway = MathF.Round(goal * 0.5f / 10f) * 10f,
            PreBoss = MathF.Round(goal * 0.88f / 10f) * 10f,
            Goal = goal,
        };
        return level;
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
                new BriefingLine { Speaker = "Hale", Text = "Morning, squad. Kragg's Fangs are raiding the frontier, and you're who we send.", Hold = 2.5f },
                new BriefingLine { Speaker = "Hale", Text = "First, the range on Verdance. It's set up for live fire. Targets are real.", Hold = 2.5f },
                new BriefingLine { Speaker = "Hale", Text = "Watch your six out there. If something sits on your tail, brake and let it pass.", Hold = 2.5f },
                new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Copy, Admiral. Wings, keep it tight and try not to embarrass me.", Hold = 2f },
            ],
        };

        return level;
    }

    /// <summary>
    /// The galaxy: Test Range leads to Cinder Reach, the Veil Nebula or Arborea; all three lead to Ironhold Belt, then
    /// Fang Ambush; then the Tidecrest Sea or the Brine Nebula, both to the Fangship; then Neon Rain, Frostfang Moon or
    /// Terra Nova; then Lunar or Ignus; then Ashfall Crater, Dark Space and, last, the Fang Blockade.
    /// </summary>
    /// <summary>How much the default galaxy's layout is spread out from its drawn positions (bodies keep their size).</summary>
    public const float GalaxySpread = 1.15f;

    /// <summary>The default galaxy, spread out by <see cref="GalaxySpread"/> so the bodies have room between them.</summary>
    public static GalaxyFile CreateGalaxy()
    {
        GalaxyFile galaxy = CreateGalaxyLayout();
        foreach (BodyData body in galaxy.Bodies)
        {
            body.Position = Spread(body.Position);
        }

        foreach (NodeData node in galaxy.Nodes)
        {
            if (node.Position is { } at)
            {
                node.Position = Spread(at);
            }
        }

        return galaxy;

        static Vec3 Spread(Vec3 v) => new(v.X * GalaxySpread, v.Y * GalaxySpread, v.Z * GalaxySpread);
    }

    private static GalaxyFile CreateGalaxyLayout() => new()
    {
        Bodies =
        [
            new PlanetBody
            {
                Id = "verdance", Name = "Verdance", Position = new Vec3(0f, 0f, 0f),
                Planet = new PlanetParams { Radius = 6f, Primary = "#3A7AC8", Secondary = "#3F8F4A", Tertiary = "#E8EEF4", Pattern = PlanetPattern.Continents, PatternSeed = 3, Atmosphere = "#A0D0FF" },
            },
            new PlanetBody
            {
                Id = "cinder", Name = "Cinder Reach", Position = new Vec3(34f, 4f, -34f),
                Planet = new PlanetParams { Radius = 5f, SpinSpeed = 14f, Primary = "#3A2420", Secondary = "#FF6A10", Tertiary = "#FFB030", Pattern = PlanetPattern.Lava, PatternSeed = 7, Atmosphere = "#FF5010", Moons = [new MoonData { Radius = 0.8f, Distance = 9f, Speed = 30f, Colour = "#806050" }] },
            },
            new NebulaBody
            {
                Id = "veil", Name = "Veil Nebula", Position = new Vec3(34f, -3f, 36f),
                Size = new Vec3(18f, 7f, 12f), ColourA = "#8040C0", ColourB = "#30A0D0", PuffCount = 26, Density = 0.55f, Seed = 3,
            },
            new AsteroidBeltBody
            {
                Id = "ironhold", Name = "Ironhold Belt", Position = new Vec3(70f, 0f, 0f),
                Shape = BeltShape.Ring, Radius = 10f, Width = 4f, RockCount = 48, RockSizeMin = 0.5f, RockSizeMax = 1.3f, Colour = "#A09080", Seed = 5,
            },
            new ArmadaBody
            {
                Id = "kragg-fleet", Name = "Kragg's Armada", Position = new Vec3(62f, 14f, -56f),
                ShipCount = 5, Formation = ArmadaFormation.Wedge, Spread = 4f,
            },
            new PlanetBody
            {
                Id = "ringed-giant", Name = "Thule", Position = new Vec3(160f, -16f, -86f),
                Planet = new PlanetParams { Radius = 9f, SpinSpeed = 6f, AxialTilt = 25f, Primary = "#C8A070", Secondary = "#A07850", Tertiary = "#E8D0A0", Pattern = PlanetPattern.Gas, Rings = new PlanetRings() },
            },
            new ArmadaBody
            {
                Id = "fang-nest", Name = "Fang Nest", Position = new Vec3(104f, 2f, 0f),
                ShipCount = 4, Formation = ArmadaFormation.Wedge, Spread = 3f,
            },
            new PlanetBody
            {
                Id = "tidecrest", Name = "Tidecrest", Position = new Vec3(138f, -4f, 30f),
                Planet = new PlanetParams { Radius = 6.5f, SpinSpeed = 9f, AxialTilt = 12f, Primary = "#1A5AB0", Secondary = "#2A9AC8", Tertiary = "#F0F6FF", Pattern = PlanetPattern.Continents, PatternSeed = 11, Atmosphere = "#70C0FF", Moons = [new MoonData { Radius = 0.7f, Distance = 10f, Speed = 22f, Colour = "#C8D0D8" }] },
            },
            new PlanetBody
            {
                Id = "neon-spire", Name = "Neon Spire", Position = new Vec3(206f, 6f, 0f),
                Planet = new PlanetParams { Radius = 5.5f, SpinSpeed = 10f, Primary = "#1A1E2A", Secondary = "#30E0FF", Tertiary = "#FF40C0", Pattern = PlanetPattern.Bands, PatternSeed = 13, Atmosphere = "#6040C0" },
            },
            new PlanetBody
            {
                Id = "frostfang", Name = "Frostfang", Position = new Vec3(206f, -8f, 40f),
                Planet = new PlanetParams { Radius = 4.5f, SpinSpeed = 7f, AxialTilt = 20f, Primary = "#D0DCE8", Secondary = "#8AA8C8", Tertiary = "#F4F8FF", Pattern = PlanetPattern.Ice, PatternSeed = 17, Atmosphere = "#A0C8FF" },
            },
            new PlanetBody
            {
                Id = "ashfall", Name = "Ashfall", Position = new Vec3(274f, 0f, 0f),
                Planet = new PlanetParams { Radius = 6f, SpinSpeed = 12f, Primary = "#2E2422", Secondary = "#E05A10", Tertiary = "#5A4A44", Pattern = PlanetPattern.Lava, PatternSeed = 19, Atmosphere = "#C04010", Moons = [new MoonData { Radius = 0.6f, Distance = 9f, Speed = 26f, Colour = "#605048" }] },
            },

            // ---- Round 8 ----------------------------------------------------------------------------------
            new PlanetBody
            {
                Id = "arborea", Name = "Arborea", Position = new Vec3(34f, 6f, 0f),
                Planet = new PlanetParams { Radius = 5.5f, SpinSpeed = 9f, AxialTilt = 15f, Primary = "#1E5A24", Secondary = "#3E8A2E", Tertiary = "#8AC050", Pattern = PlanetPattern.Continents, PatternSeed = 23, Atmosphere = "#90E080" },
            },
            new NebulaBody
            {
                Id = "brine", Name = "Brine Nebula", Position = new Vec3(138f, 8f, -30f),
                Size = new Vec3(16f, 6f, 11f), ColourA = "#20A070", ColourB = "#106050", PuffCount = 24, Density = 0.6f, Seed = 8,
            },
            new ArmadaBody
            {
                Id = "fangship", Name = "Fangship", Position = new Vec3(172f, 0f, 0f),
                ShipCount = 1, Formation = ArmadaFormation.Cluster, Spread = 2f,
            },
            new PlanetBody
            {
                Id = "terra-nova", Name = "Terra Nova", Position = new Vec3(206f, 4f, -40f),
                Planet = new PlanetParams { Radius = 5f, SpinSpeed = 8f, AxialTilt = 18f, Primary = "#E8EEF4", Secondary = "#4A8A50", Tertiary = "#3A6AB0", Pattern = PlanetPattern.Continents, PatternSeed = 29, Atmosphere = "#C0E0FF" },
            },
            new PlanetBody
            {
                Id = "lunar", Name = "Lunar", Position = new Vec3(240f, 8f, -24f),
                Planet = new PlanetParams { Radius = 3.5f, SpinSpeed = 4f, Primary = "#A8A8A4", Secondary = "#7A7A76", Tertiary = "#C8C8C4", Pattern = PlanetPattern.Craters, PatternSeed = 31 },
            },
            new PlanetBody
            {
                Id = "ignus", Name = "Ignus", Position = new Vec3(240f, -8f, 24f),
                Planet = new PlanetParams { Radius = 5f, SpinSpeed = 15f, Primary = "#4A1A10", Secondary = "#FF4A10", Tertiary = "#FFC040", Pattern = PlanetPattern.Lava, PatternSeed = 37, Atmosphere = "#FF3010" },
            },
            new NebulaBody
            {
                Id = "dark-space", Name = "Dark Space", Position = new Vec3(308f, 4f, 0f),
                Size = new Vec3(15f, 6f, 10f), ColourA = "#14101E", ColourB = "#2A1A3A", PuffCount = 20, Density = 0.7f, Seed = 13,
            },
            new ArmadaBody
            {
                Id = "fang-blockade", Name = "Fang Blockade", Position = new Vec3(342f, 0f, 0f),
                ShipCount = 7, Formation = ArmadaFormation.Wedge, Spread = 4f,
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
            new NodeData { Id = "node-neon", BodyId = "neon-spire", LevelId = NeonRainId },
            new NodeData { Id = "node-frostfang", BodyId = "frostfang", LevelId = FrostfangMoonId },
            new NodeData { Id = "node-ashfall", BodyId = "ashfall", LevelId = AshfallCraterId },
            new NodeData { Id = "node-arborea", BodyId = "arborea", LevelId = ArboreaId },
            new NodeData { Id = "node-brine", BodyId = "brine", LevelId = BrineNebulaId },
            new NodeData { Id = "node-fangship", BodyId = "fangship", LevelId = FangshipId },
            new NodeData { Id = "node-terra-nova", BodyId = "terra-nova", LevelId = TerraNovaId },
            new NodeData { Id = "node-lunar", BodyId = "lunar", LevelId = LunarId },
            new NodeData { Id = "node-ignus", BodyId = "ignus", LevelId = IgnusId },
            new NodeData { Id = "node-dark-space", BodyId = "dark-space", LevelId = DarkSpaceId },
            new NodeData { Id = "node-fang-blockade", BodyId = "fang-blockade", LevelId = FangBlockadeId },
        ],
        Links =
        [
            new LinkData { FromNodeId = "node-test-range", ToNodeId = "node-cinder" },
            new LinkData { FromNodeId = "node-test-range", ToNodeId = "node-veil" },
            new LinkData { FromNodeId = "node-cinder", ToNodeId = "node-ironhold" },
            new LinkData { FromNodeId = "node-veil", ToNodeId = "node-ironhold" },
            new LinkData { FromNodeId = "node-ironhold", ToNodeId = "node-fang" },
            new LinkData { FromNodeId = "node-test-range", ToNodeId = "node-arborea" },
            new LinkData { FromNodeId = "node-arborea", ToNodeId = "node-ironhold" },
            new LinkData { FromNodeId = "node-fang", ToNodeId = "node-tidecrest" },
            new LinkData { FromNodeId = "node-fang", ToNodeId = "node-brine" },
            new LinkData { FromNodeId = "node-tidecrest", ToNodeId = "node-fangship" },
            new LinkData { FromNodeId = "node-brine", ToNodeId = "node-fangship" },
            new LinkData { FromNodeId = "node-fangship", ToNodeId = "node-neon" },
            new LinkData { FromNodeId = "node-fangship", ToNodeId = "node-frostfang" },
            new LinkData { FromNodeId = "node-fangship", ToNodeId = "node-terra-nova" },
            new LinkData { FromNodeId = "node-neon", ToNodeId = "node-lunar" },
            new LinkData { FromNodeId = "node-neon", ToNodeId = "node-ignus" },
            new LinkData { FromNodeId = "node-frostfang", ToNodeId = "node-lunar" },
            new LinkData { FromNodeId = "node-frostfang", ToNodeId = "node-ignus" },
            new LinkData { FromNodeId = "node-terra-nova", ToNodeId = "node-lunar" },
            new LinkData { FromNodeId = "node-terra-nova", ToNodeId = "node-ignus" },
            new LinkData { FromNodeId = "node-lunar", ToNodeId = "node-ashfall" },
            new LinkData { FromNodeId = "node-ignus", ToNodeId = "node-ashfall" },
            new LinkData { FromNodeId = "node-ashfall", ToNodeId = "node-dark-space" },
            new LinkData { FromNodeId = "node-dark-space", ToNodeId = "node-fang-blockade" },
        ],
    };

    /// <summary>The short follow-on levels, each made from the test range with a different look, the dogfight, and Tidecrest.</summary>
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
            new BriefingLine { Speaker = "Hale", Text = "The Veil hides Kragg's supply route. No ground out there, so nothing to hide behind.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Stay close, everyone. Sensors go fuzzy in the gas.", Hold = 2f },
            new BriefingLine { Speaker = "Hale", Text = "Something big is guarding that route. If it's a capital ship, find a way inside.", Hold = 2.5f },
        ];

        // ---- Ironhold Belt: asteroid field with a moon backdrop -------------------------------------------
        LevelFile ironhold = LevelEditing.CreateVariation(CreateTestRange(), IronholdBeltId, "Ironhold Belt", seed: 4, pointCount: 38, EnvironmentPreset.AsteroidField);
        ironhold.Environment.Music = MusicTracks.Armada;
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

        // ---- Tidecrest Sea: low over an ocean world, the Fangs' rearguard --------------------------------------------
        LevelFile tidecrest = LevelEditing.CreateVariation(CreateTestRange(), TidecrestSeaId, "Tidecrest Sea", seed: 5, pointCount: 36, EnvironmentPreset.Ocean);
        tidecrest.Environment.Music = MusicTracks.Action;
        tidecrest.Boss = RoboWarrior.Id;
        tidecrest.Environment.Backdrop.Add(new SunBackdrop { Azimuth = -25f, Elevation = 18f, Size = 4f, Colour = "#FFF8E8", GlowColour = "#FFD890", GlowSize = 1.6f });
        tidecrest.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Kragg's fleet is falling back over Tidecrest. He's left something big to cover them.", Hold = 2.5f },
            new BriefingLine { Speaker = "Kragg", Text = "You've met my fleet. Now meet my champion. Steel does not bleed, pups.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Everything's got a weak spot. Find it, and we chase that fleet home.", Hold = 2f },
        ];

        return [cinder, veil, ironhold, CreateFangAmbush(), tidecrest, CreateNeonRain(), CreateFrostfangMoon(), CreateAshfallCrater()];
    }

    /// <summary>A distance <paramref name="share"/> of the way to <paramref name="goal"/>, on a 10-unit grid.</summary>
    private static float At(float goal, float share) => MathF.Round(goal * share / 10f) * 10f;

    /// <summary>
    /// The base for the after-Tidecrest levels: a fresh rail and environment with the test range's crew events and
    /// tail-chasers kept, everything else cleared to be laid out by hand.
    /// </summary>
    private static LevelFile CreateRound7Base(string id, string name, int seed, int points, EnvironmentPreset preset, string boss, string music)
    {
        LevelFile level = LevelEditing.CreateVariation(CreateTestRange(), id, name, seed, points, preset);
        level.Boss = boss;
        level.Environment.Music = music;
        level.Placements.Waves.Clear();
        level.Placements.Props.Clear();
        level.Placements.ScatterZones.Clear();
        level.Placements.Assists.Clear();
        return level;
    }

    private static WavePlacement W(EnemyKind kind, float at, int count = 1, float x = 0f, float y = 0f, float stepX = 8f, float stepY = 0f, float ahead = 140f, float aheadStep = 0f) =>
        new() { Kind = kind, At = at, Count = count, Offset = new Vec2(x, y), Step = new Vec2(stepX, stepY), Ahead = ahead, AheadStep = aheadStep };

    private static PropPlacement P(PropPlacementKind kind, float at, float x = 0f, float y = 0f, int variant = 0, float scaleZ = 1f) =>
        new() { Kind = kind, At = at, X = x, Y = y, Variant = variant, Scale = new Vec3(1f, 1f, scaleZ) };

    /// <summary>Neon Rain: a storm-lashed city at night - skyscrapers, gates and shutters - and the Ultra Tank.</summary>
    public static LevelFile CreateNeonRain()
    {
        LevelFile level = CreateRound7Base(NeonRainId, "Neon Rain", 6, 30, EnvironmentPreset.StormCity, UltraTank.Id, "siege");
        float g = level.Placements.Checkpoints.Goal;
        PlacementsData p = level.Placements;
        p.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 71, Density = 1f, Kinds = [ScatterKind.Skyscrapers] });
        p.Props.AddRange(
        [
            P(PropPlacementKind.ShootGate, At(g, 0.12f), y: 0.75f),
            P(PropPlacementKind.Shutter, At(g, 0.2f), y: 0.75f, variant: 0),
            P(PropPlacementKind.Shutter, At(g, 0.27f), y: 0.75f, variant: 2),
            P(PropPlacementKind.CycleGate, At(g, 0.4f), y: 0.75f),
            P(PropPlacementKind.Shutter, At(g, 0.53f), y: 0.75f, variant: 3),
            P(PropPlacementKind.ShootGate, At(g, 0.62f), y: 0.75f),
            P(PropPlacementKind.CycleGate, At(g, 0.71f), y: 0.75f),
            P(PropPlacementKind.Shutter, At(g, 0.78f), y: 0.75f, variant: 1),
        ]);
        p.Waves.AddRange(
        [
            W(EnemyKind.StealthShip, At(g, 0.06f), y: 2f),
            W(EnemyKind.Dart, At(g, 0.09f), 3, -8f, 2f, 8f, 0f, 130f, 10f),
            W(EnemyKind.Helicopter, At(g, 0.16f)),
            W(EnemyKind.Butterfly, At(g, 0.23f), 2, -6f, 2f, 12f),
            W(EnemyKind.BombTank, At(g, 0.3f), x: 3f),
            W(EnemyKind.StealthShip, At(g, 0.34f), 2, -6f, 2f, 12f, 0f, 140f, 10f),
            W(EnemyKind.MissileTank, At(g, 0.45f), 3, -8f, 0f, 8f, 0f, 150f, 6f),
            W(EnemyKind.Helicopter, At(g, 0.57f), x: -3f),
            W(EnemyKind.BombTank, At(g, 0.66f), x: -4f),
            W(EnemyKind.Butterfly, At(g, 0.68f), y: 3f),
            W(EnemyKind.StealthShip, At(g, 0.74f), y: 1f),
            W(EnemyKind.Kamikaze, At(g, 0.81f), 3, -7f, 0f, 7f, 2f, 130f, 15f),
            W(EnemyKind.Weaver, At(g, 0.13f), 3, -6f, 3f, 6f, 0f, 130f, 12f),
            W(EnemyKind.Gunship, At(g, 0.37f), y: 3f),
            W(EnemyKind.Dart, At(g, 0.5f), 4, -9f, 1f, 6f, 1f, 130f, 8f),
            W(EnemyKind.Turret, At(g, 0.6f), 2, -10f, 0f, 20f),
            W(EnemyKind.PlasmaBaller, At(g, 0.76f), y: 3f),
            W(EnemyKind.Weaver, At(g, 0.86f), 3, -6f, 2f, 6f, 0f, 130f, 12f),
        ]);
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Kragg's backers run their war from Neon Spire. A storm's rolling in; you go in at night.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "The streets are gated. Shoot the locks, and watch the arrows on those shutters.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Lights on, wings. Stay off the towers and keep your eyes on the scanner.", Hold = 2f },
        ];
        return level;
    }

    /// <summary>Frostfang Moon: a snowbound moon at night - boulders, hills and hangars - and the Astro Spider.</summary>
    public static LevelFile CreateFrostfangMoon()
    {
        LevelFile level = CreateRound7Base(FrostfangMoonId, "Frostfang Moon", 7, 32, EnvironmentPreset.SnowMoon, AstroSpider.Id, MusicTracks.Frontier);
        float g = level.Placements.Checkpoints.Goal;
        PlacementsData p = level.Placements;
        p.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 81, Density = 1f, Kinds = [ScatterKind.Boulders] });
        p.Props.AddRange(
        [
            P(PropPlacementKind.Hangar, At(g, 0.15f), scaleZ: 0.7f),
            P(PropPlacementKind.ShootGate, At(g, 0.26f), y: 0.75f),
            P(PropPlacementKind.HangarDoor, At(g, 0.36f), scaleZ: 0.7f),
            P(PropPlacementKind.Shutter, At(g, 0.47f), y: 0.75f, variant: 1),
            P(PropPlacementKind.HangarDoor, At(g, 0.6f), scaleZ: 0.7f),
            P(PropPlacementKind.CycleGate, At(g, 0.7f), y: 0.75f),
            P(PropPlacementKind.Hangar, At(g, 0.79f), scaleZ: 0.7f),
        ]);
        p.Waves.AddRange(
        [
            W(EnemyKind.Butterfly, At(g, 0.07f), 2, -6f, 2f, 12f),
            W(EnemyKind.MissileTank, At(g, 0.11f), 2, -5f, 0f, 10f, 0f, 150f, 6f),
            W(EnemyKind.MissileAsteroid, At(g, 0.21f), x: 4f, y: 3f),
            W(EnemyKind.BombTank, At(g, 0.3f), x: -3f),
            W(EnemyKind.Helicopter, At(g, 0.33f)),
            W(EnemyKind.StealthShip, At(g, 0.42f), y: 2f),
            W(EnemyKind.Robot, At(g, 0.52f), ahead: 140f),
            W(EnemyKind.MissileAsteroid, At(g, 0.56f), 2, -8f, 2f, 16f, 1f, 150f, 20f),
            W(EnemyKind.BombTank, At(g, 0.65f), x: 4f),
            W(EnemyKind.Butterfly, At(g, 0.67f), y: 3f),
            W(EnemyKind.MissileTank, At(g, 0.74f), 3, -8f, 0f, 8f, 0f, 150f, 6f),
            W(EnemyKind.Helicopter, At(g, 0.82f), x: 3f),
            W(EnemyKind.Dart, At(g, 0.04f), 3, -6f, 2f, 6f, 0f, 130f, 8f),
            W(EnemyKind.Turret, At(g, 0.24f), 2, -12f, 0f, 24f),
            W(EnemyKind.Weaver, At(g, 0.45f), 3, -6f, 3f, 6f, 0f, 130f, 12f),
            W(EnemyKind.Splitter, At(g, 0.62f), y: 2f),
            W(EnemyKind.Gunship, At(g, 0.77f), y: 3f),
            W(EnemyKind.Kamikaze, At(g, 0.86f), 3, -7f, 0f, 7f, 2f, 130f, 15f),
        ]);
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Frostfang Moon. Their walker labs are buried under the ice; the hangars are the way in.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Something big nests down there. Eight legs, from the scans. Shoot them out from under it.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Spiders. Of course it's spiders. Wings, tight through the tunnels.", Hold = 2f },
        ];
        return level;
    }

    /// <summary>
    /// Ashfall Crater, before the push into Dark Space: a volcanic world under falling ash - lava plumes and hills - where the Fangs have
    /// bred their final bioweapon, the Hydra.
    /// </summary>
    public static LevelFile CreateAshfallCrater()
    {
        LevelFile level = CreateRound7Base(AshfallCraterId, "Ashfall Crater", 8, 34, EnvironmentPreset.AshWastes, Hydra.Id, MusicTracks.LastStand);
        float g = level.Placements.Checkpoints.Goal;
        PlacementsData p = level.Placements;
        p.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 91, Density = 0.7f, Kinds = [ScatterKind.Boulders] });
        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.17f), Length = At(g, 0.12f), Seed = 92, Kinds = [ScatterKind.LavaPlumes] });
        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.55f), Length = At(g, 0.13f), Seed = 93, Density = 1.3f, Kinds = [ScatterKind.LavaPlumes] });
        p.Props.AddRange(
        [
            P(PropPlacementKind.Hill, At(g, 0.1f), x: -32f),
            P(PropPlacementKind.ShootGate, At(g, 0.34f), y: 0.75f),
            P(PropPlacementKind.Hill, At(g, 0.4f), x: 30f),
            P(PropPlacementKind.Shutter, At(g, 0.47f), y: 0.75f, variant: 3),
            P(PropPlacementKind.LavaPlume, At(g, 0.5f), x: 0f, variant: 2),
            P(PropPlacementKind.HangarDoor, At(g, 0.74f), scaleZ: 0.7f),
            P(PropPlacementKind.CycleGate, At(g, 0.81f), y: 0.75f),
        ]);
        p.Waves.AddRange(
        [
            W(EnemyKind.Dino, At(g, 0.06f), x: 4f),
            W(EnemyKind.Helicopter, At(g, 0.13f)),
            W(EnemyKind.BombTank, At(g, 0.2f), x: -4f),
            W(EnemyKind.Butterfly, At(g, 0.25f), 2, -6f, 2f, 12f),
            W(EnemyKind.Dino, At(g, 0.31f), 2, -6f, 0f, 12f, 0f, 150f, 25f),
            W(EnemyKind.StealthShip, At(g, 0.38f), y: 2f),
            W(EnemyKind.MissileAsteroid, At(g, 0.44f), x: -4f, y: 4f),
            W(EnemyKind.BombTank, At(g, 0.52f), x: 4f),
            W(EnemyKind.Helicopter, At(g, 0.62f), x: -3f),
            W(EnemyKind.Dino, At(g, 0.7f), x: -4f),
            W(EnemyKind.MissileTank, At(g, 0.77f), 3, -8f, 0f, 8f, 0f, 150f, 6f),
            W(EnemyKind.StealthShip, At(g, 0.83f), 2, -6f, 2f, 12f, 0f, 140f, 10f),
            W(EnemyKind.Dart, At(g, 0.03f), 3, -6f, 2f, 6f, 0f, 130f, 8f),
            W(EnemyKind.Turret, At(g, 0.16f), 2, -12f, 0f, 24f),
            W(EnemyKind.Phoenix, At(g, 0.42f), y: 3f),
            W(EnemyKind.Weaver, At(g, 0.58f), 3, -6f, 3f, 6f, 0f, 130f, 12f),
            W(EnemyKind.PlasmaBomb, At(g, 0.66f), 3, -6f, -1f, 6f, 2.5f, 150f, 35f),
            W(EnemyKind.Gunship, At(g, 0.87f), y: 3f),
        ]);
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "His carrier's gone and his fleet is breaking up. Kragg's down to one weapon.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "In the Ashfall caldera, the Fangs bred the Hydra. Three heads, lava for blood.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "If it gets off-world, every colony falls. The vents blow on a rhythm: count, then go.", Hold = 2.5f },
            new BriefingLine { Speaker = "Kragg", Text = "Too late, Admiral. My Hydra wakes today, and your little squad burns with it.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Kill the Hydra, and Kragg has nothing left but his own flagship. Let's go.", Hold = 2f },
        ];
        return level;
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
            new BriefingLine { Speaker = "Hale", Text = "Fang Squadron is waiting past the belt. Four aces, Kragg's best. Take them all down.", Hold = 2.5f },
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
