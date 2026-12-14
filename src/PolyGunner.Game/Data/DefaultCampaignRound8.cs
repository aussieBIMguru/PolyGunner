using PolyGunner.Game.Audio;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Data;

/// <summary>
/// Round 8's levels: Arborea, the Brine Nebula, the Fangship, Terra Nova, Lunar, Ignus, Dark Space and the Fang
/// Blockade (the finale, with Warlord Kragg in the Fang Claw).
/// </summary>
public static partial class DefaultCampaign
{
    public const string ArboreaId = "arborea";
    public const string BrineNebulaId = "brine-nebula";
    public const string FangshipId = "fangship";
    public const string TerraNovaId = "terra-nova";
    public const string LunarId = "lunar";
    public const string IgnusId = "ignus";
    public const string DarkSpaceId = "dark-space";
    public const string FangBlockadeId = "fang-blockade";

    /// <summary>Every Round 8 level.</summary>
    public static IEnumerable<LevelFile> CreateRound8Levels() =>
    [
        CreateArborea(), CreateBrineNebula(), CreateFangship(), CreateTerraNova(),
        CreateLunar(), CreateIgnus(), CreateDarkSpace(), CreateFangBlockade(),
    ];

    private static WavePlacement W8(EnemyKind kind, float at, int count = 1, float x = 0f, float y = 0f, float stepX = 8f, float stepY = 0f,
        float ahead = 140f, float aheadStep = 0f, float direction = 1f) =>
        new() { Kind = kind, At = at, Count = count, Offset = new Vec2(x, y), Step = new Vec2(stepX, stepY), Ahead = ahead, AheadStep = aheadStep, Direction = direction };

    private static FogZone Fog(float goal, float from, float share, string colour, float visibility, float darken = 0f, float ramp = 90f) => new()
    {
        At = At(goal, from),
        Length = At(goal, share),
        Ramp = ramp,
        Colour = colour,
        Visibility = visibility,
        Darken = darken,
    };

    /// <summary>Raises (or lowers) the whole rail.</summary>
    private static void Lift(LevelFile level, float dy) =>
        level.Rail.ControlPoints = [.. level.Rail.ControlPoints.Select(p => p with { Y = p.Y + dy })];

    /// <summary>Gorrak's jungle: a deep canopy of tall trees, lurkers bursting out of the leaves, and the Silverback.</summary>
    public static LevelFile CreateArborea()
    {
        LevelFile level = CreateRound7Base(ArboreaId, "Arborea", 10, 32, EnvironmentPreset.Jungle, Silverback.Id, MusicTracks.Action);
        Lift(level, 7f); // over the treetops: the canopy floor sits just under the screen
        level.BossPilot = new BossPilotData { Pilot = BossPilots.Gorrak.Value };
        float g = level.Placements.Checkpoints.Goal;
        PlacementsData p = level.Placements;
        p.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 101, Density = 1f, Kinds = [ScatterKind.Canopy] });
        p.Props.AddRange(
        [
            P(PropPlacementKind.TallTree, At(g, 0.18f), x: -5f),
            P(PropPlacementKind.TallTree, At(g, 0.33f), x: 6f),
            P(PropPlacementKind.ShootGate, At(g, 0.48f), y: 0.75f),
            P(PropPlacementKind.TallTree, At(g, 0.61f), x: 0f),
            P(PropPlacementKind.TallTree, At(g, 0.74f), x: -7f),
            P(PropPlacementKind.CycleGate, At(g, 0.8f), y: 0.75f),
        ]);
        p.Waves.AddRange(
        [
            W8(EnemyKind.Butterfly, At(g, 0.04f), 2, -6f, 2f, 12f),
            W8(EnemyKind.CanopyLurker, At(g, 0.08f), 2, -6f, 2f, 12f, 0f, 150f, 20f),
            W8(EnemyKind.CanopyLurker, At(g, 0.12f), 2, -7f, 1f, 14f, 0f, 150f, 25f),
            W8(EnemyKind.Dart, At(g, 0.16f), 3, -6f, 3f, 6f, 0f, 130f, 8f),
            W8(EnemyKind.CanopyLurker, At(g, 0.22f), 3, -8f, 1f, 8f, 0f, 150f, 15f),
            W8(EnemyKind.Helicopter, At(g, 0.27f)),
            W8(EnemyKind.Dart, At(g, 0.31f), 4, -9f, 2f, 6f, 0f, 130f, 10f),
            W8(EnemyKind.Weaver, At(g, 0.36f), 3, -6f, 3f, 6f, 0f, 130f, 12f),
            W8(EnemyKind.CanopyLurker, At(g, 0.42f), 2, -5f, 3f, 10f, 0f, 150f, 30f),
            W8(EnemyKind.Phoenix, At(g, 0.46f), y: 3f),
            W8(EnemyKind.CanopyLurker, At(g, 0.53f), 3, -6f, 2f, 6f, 0f, 150f, 30f),
            W8(EnemyKind.Butterfly, At(g, 0.57f), 2, -6f, 3f, 12f),
            W8(EnemyKind.CanopyLurker, At(g, 0.64f), 4, -9f, 1f, 6f, 0f, 150f, 12f),
            W8(EnemyKind.Gunship, At(g, 0.69f), y: 3f),
            W8(EnemyKind.Helicopter, At(g, 0.77f)),
            W8(EnemyKind.CanopyLurker, At(g, 0.84f), 3, -7f, 2f, 7f, 0f, 150f, 20f),
            W8(EnemyKind.Kamikaze, At(g, 0.88f), 3, -7f, 0f, 7f, 2f, 130f, 15f),
        ]);
        level.Environment.FogZones.Add(Fog(g, 0.4f, 0.14f, "#8FAE8C", 90f));
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Arborea. Kragg has bought himself a brawler: a gorilla called Gorrak, in a war mech.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Fly low over the canopy. Things live in those leaves, and they burst out at you.", Hold = 2.5f },
            new BriefingLine { Speaker = "Kragg", Text = "Gorrak will enjoy you. He breaks his toys.", Hold = 2f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Watch the treetops, wings. Anything that moves down there, shoot it.", Hold = 2f },
        ];
        return level;
    }

    /// <summary>A green space-sea: fish ships, a whale, a shark, murk to fly through, and the Abyssal Squid.</summary>
    public static LevelFile CreateBrineNebula()
    {
        LevelFile level = CreateRound7Base(BrineNebulaId, "Brine Nebula", 11, 30, EnvironmentPreset.SpaceOcean, Squid.Id, "nebula");
        float g = level.Placements.Checkpoints.Goal;
        PlacementsData p = level.Placements;
        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.55f), Length = At(g, 0.2f), Seed = 111, Density = 0.5f, Kinds = [ScatterKind.Asteroids] });
        p.Waves.AddRange(
        [
            W8(EnemyKind.FishShip, At(g, 0.04f), 4, -6f, 2f, 4f, 0.5f, 140f, 6f),
            W8(EnemyKind.Dart, At(g, 0.09f), 3, -6f, 3f, 6f, 0f, 130f, 8f),
            W8(EnemyKind.SpaceWhale, At(g, 0.14f), y: 5f, ahead: 220f),
            W8(EnemyKind.FishShip, At(g, 0.18f), 5, 8f, -2f, -4f, 1f, 140f, 5f),
            W8(EnemyKind.SpaceShark, At(g, 0.25f), x: -8f, y: 1f, ahead: 160f, direction: 1f),
            W8(EnemyKind.Weaver, At(g, 0.3f), 3, -6f, 3f, 6f, 0f, 130f, 12f),
            W8(EnemyKind.FishShip, At(g, 0.36f), 4, -8f, 0f, 5f, 1f, 140f, 6f),
            W8(EnemyKind.SpaceShark, At(g, 0.42f), x: 8f, y: 2f, ahead: 160f, direction: -1f),
            W8(EnemyKind.Phoenix, At(g, 0.47f), y: 3f),
            W8(EnemyKind.SpaceWhale, At(g, 0.52f), y: -2f, ahead: 220f, direction: -1f),
            W8(EnemyKind.FishShip, At(g, 0.56f), 6, -9f, 3f, 3.5f, -1f, 140f, 4f),
            W8(EnemyKind.Gunship, At(g, 0.62f), y: 3f),
            W8(EnemyKind.SpaceShark, At(g, 0.68f), 2, -8f, 1f, 16f, 2f, 160f, 40f),
            W8(EnemyKind.FishShip, At(g, 0.74f), 4, 6f, 2f, -4f, 0f, 140f, 6f),
            W8(EnemyKind.Splitter, At(g, 0.79f), y: 2f),
            W8(EnemyKind.FishShip, At(g, 0.85f), 5, -8f, -1f, 4f, 1f, 140f, 5f),
        ]);
        level.Environment.FogZones.Add(Fog(g, 0.2f, 0.12f, "#2C6A50", 100f));
        level.Environment.FogZones.Add(Fog(g, 0.6f, 0.16f, "#245C46", 90f));
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "The Brine Nebula. The gas is thick as seawater, and things swim in it.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Fang Squadron's carrier is hiding somewhere past it. Find the way through.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Leave the whales be; they're harmless. Sharks are not. Something bigger lives below.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Sensors will drop out in the murk. Keep close and watch the scanner.", Hold = 2f },
        ];
        return level;
    }

    /// <summary>
    /// The Fangship: Fang Squadron's carrier station in a dogfight arena. Knock out its ten guns; the aces launch as
    /// they fall, drones pour out, and its tractor beam reels in anyone who doesn't boost clear.
    /// </summary>
    public static LevelFile CreateFangship()
    {
        var level = new LevelFile
        {
            Id = FangshipId,
            Name = "Fangship",
            Mode = LevelMode.Dogfight,
            DogfightGoal = DogfightGoal.Station,
            Environment = EnvironmentPresets.Create(EnvironmentPreset.StationSpace),
            Rail = new RailData { ControlPoints = [new Vec3(0f, 8f, 0f), new Vec3(0f, 8f, -400f)] },
        };

        level.Environment.Music = "siege";
        level.Placements.Checkpoints.Goal = 390f;
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "We've found Fang Squadron's carrier. Ten exhaust vents ring it: they're its weak spots.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "The aces we downed at the belt survived. They're aboard, and launch as it weakens.", Hold = 2.5f },
            new BriefingLine { Speaker = "Kragg", Text = "Fly close, pups. My Fangship loves a visitor. It never lets them leave.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Watch for that tractor beam. If it grabs you, burn the boosters. Don't get reeled in.", Hold = 2f },
        ];
        return level;
    }

    /// <summary>A snowbound colony world: snowstorms, gate walls, and the Terraformer cycling through its four worlds.</summary>
    public static LevelFile CreateTerraNova()
    {
        LevelFile level = CreateRound7Base(TerraNovaId, "Terra Nova", 12, 32, EnvironmentPreset.SnowDay, Terraformer.Id, MusicTracks.Frontier);
        level.BossPilot = new BossPilotData { Pilot = EnemyAces.Talon.Value };
        float g = level.Placements.Checkpoints.Goal;
        PlacementsData p = level.Placements;
        p.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 121, Density = 0.9f, Kinds = [ScatterKind.Boulders] });
        p.Props.AddRange(
        [
            P(PropPlacementKind.ShootGate, At(g, 0.1f), y: 0.75f),
            P(PropPlacementKind.Shutter, At(g, 0.17f), y: 0.75f, variant: 2),
            P(PropPlacementKind.Hill, At(g, 0.22f), x: 32f),
            P(PropPlacementKind.CycleGate, At(g, 0.3f), y: 0.75f),
            P(PropPlacementKind.Shutter, At(g, 0.38f), y: 0.75f, variant: 0),
            P(PropPlacementKind.ShootGate, At(g, 0.5f), y: 0.75f),
            P(PropPlacementKind.Hill, At(g, 0.55f), x: -30f),
            P(PropPlacementKind.Shutter, At(g, 0.63f), y: 0.75f, variant: 3),
            P(PropPlacementKind.CycleGate, At(g, 0.72f), y: 0.75f),
            P(PropPlacementKind.Shutter, At(g, 0.8f), y: 0.75f, variant: 1),
        ]);
        p.Waves.AddRange(
        [
            W8(EnemyKind.Dart, At(g, 0.04f), 3, -6f, 2f, 6f, 0f, 130f, 8f),
            W8(EnemyKind.MissileTank, At(g, 0.13f), 2, -5f, 0f, 10f, 0f, 150f, 6f),
            W8(EnemyKind.Butterfly, At(g, 0.2f), 2, -6f, 2f, 12f),
            W8(EnemyKind.Robot, At(g, 0.26f), ahead: 140f),
            W8(EnemyKind.StealthShip, At(g, 0.34f), y: 2f),
            W8(EnemyKind.Weaver, At(g, 0.42f), 3, -6f, 3f, 6f, 0f, 130f, 12f),
            W8(EnemyKind.BombTank, At(g, 0.46f), x: 3f),
            W8(EnemyKind.Helicopter, At(g, 0.53f), x: -3f),
            W8(EnemyKind.MissileAsteroid, At(g, 0.58f), x: 4f, y: 3f),
            W8(EnemyKind.Dino, At(g, 0.66f), x: -4f),
            W8(EnemyKind.Gunship, At(g, 0.69f), y: 3f),
            W8(EnemyKind.MissileTank, At(g, 0.76f), 3, -8f, 0f, 8f, 0f, 150f, 6f),
            W8(EnemyKind.Kamikaze, At(g, 0.84f), 3, -7f, 0f, 7f, 2f, 130f, 15f),
            W8(EnemyKind.StealthShip, At(g, 0.88f), 2, -6f, 2f, 12f, 0f, 140f, 10f),
        ]);
        level.Environment.FogZones.Add(Fog(g, 0.14f, 0.14f, "#A8B8C8", 90f));
        level.Environment.FogZones.Add(Fog(g, 0.56f, 0.18f, "#B0BECC", 80f));
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Terra Nova was meant to be our next colony. The Fangs got there first.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "They've stolen a terraformer. It can remake the weather around itself, so stay sharp.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Talon's at the controls. He got off the carrier before it blew.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Snowstorms ahead. Shoot the gate locks and read the shutter arrows early.", Hold = 2f },
        ];
        return level;
    }

    /// <summary>The moon under an earthrise: comets falling, the old enemies back, and the five-part Combiner.</summary>
    public static LevelFile CreateLunar()
    {
        LevelFile level = CreateRound7Base(LunarId, "Lunar", 13, 30, EnvironmentPreset.Lunar, Combiner.Id, MusicTracks.Armada);
        level.BossPilot = new BossPilotData { Pilot = EnemyAces.Gnash.Value };
        float g = level.Placements.Checkpoints.Goal;
        PlacementsData p = level.Placements;
        p.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 131, Density = 0.8f, Kinds = [ScatterKind.Boulders] });
        p.Props.AddRange(
        [
            P(PropPlacementKind.Hangar, At(g, 0.3f), scaleZ: 0.7f),
            P(PropPlacementKind.HangarDoor, At(g, 0.62f), scaleZ: 0.7f),
        ]);
        p.Waves.AddRange(
        [
            W8(EnemyKind.Comet, At(g, 0.05f), x: -4f, ahead: 170f),
            W8(EnemyKind.Dart, At(g, 0.08f), 3, -6f, 2f, 6f, 0f, 130f, 8f),
            W8(EnemyKind.Robot, At(g, 0.13f), ahead: 140f, direction: -1f),
            W8(EnemyKind.Comet, At(g, 0.17f), 2, 5f, 0f, -10f, 0f, 170f, 40f, -1f),
            W8(EnemyKind.Turret, At(g, 0.22f), 2, -12f, 0f, 24f),
            W8(EnemyKind.JumpMine, At(g, 0.24f), 3, -8f, 0f, 8f, 0f, 150f, 25f),
            W8(EnemyKind.Splitter, At(g, 0.26f), y: 2f),
            W8(EnemyKind.Comet, At(g, 0.36f), 3, -6f, 0f, 6f, 0f, 170f, 35f),
            W8(EnemyKind.MissileTank, At(g, 0.4f), 2, -5f, 0f, 10f, 0f, 150f, 6f),
            W8(EnemyKind.Phoenix, At(g, 0.45f), y: 3f),
            W8(EnemyKind.PlasmaBaller, At(g, 0.5f), y: 3f),
            W8(EnemyKind.Comet, At(g, 0.55f), 2, 6f, 0f, -12f, 0f, 170f, 30f, -1f),
            W8(EnemyKind.Dino, At(g, 0.58f), x: 4f),
            W8(EnemyKind.JumpMine, At(g, 0.62f), 4, -9f, 0f, 6f, 0f, 150f, 20f),
            W8(EnemyKind.Weaver, At(g, 0.67f), 3, -6f, 3f, 6f, 0f, 130f, 12f),
            W8(EnemyKind.Comet, At(g, 0.72f), 3, -6f, 0f, 6f, 0f, 170f, 25f),
            W8(EnemyKind.Robot, At(g, 0.77f), ahead: 140f),
            W8(EnemyKind.JumpMine, At(g, 0.8f), 4, -9f, 0f, 6f, 0f, 150f, 18f),
            W8(EnemyKind.PlasmaBomb, At(g, 0.82f), 3, -6f, -1f, 6f, 2.5f, 150f, 35f),
            W8(EnemyKind.Comet, At(g, 0.87f), 2, -5f, 0f, 10f, 0f, 170f, 30f),
        ]);
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "The Fangs are building something on the moon: five machines, shipped up in parts.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Gnash is running the assembly. You'll hear him laughing on every channel.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Comets overhead, and jump mines in the dust. Watch for their lights.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Break the parts before they can put themselves together. Go.", Hold = 2f },
        ];
        return level;
    }

    /// <summary>The molten world: lava plumes, fire rings, firebirds and leapers, lava waves, and the Magma Crab.</summary>
    public static LevelFile CreateIgnus()
    {
        LevelFile level = CreateRound7Base(IgnusId, "Ignus", 14, 32, EnvironmentPreset.MoltenWorld, LavaCrab.Id, "inferno");
        Lift(level, 1f); // a little higher, so the crab's claws and head sit in the guns' reach
        level.BossPilot = new BossPilotData { Pilot = EnemyAces.Krunch.Value };
        float g = level.Placements.Checkpoints.Goal;
        PlacementsData p = level.Placements;
        p.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 141, Density = 0.6f, Kinds = [ScatterKind.Boulders] });
        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.12f), Length = At(g, 0.14f), Seed = 142, Kinds = [ScatterKind.LavaPlumes] });
        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.6f), Length = At(g, 0.14f), Seed = 143, Density = 1.3f, Kinds = [ScatterKind.LavaPlumes] });
        p.Props.AddRange(
        [
            P(PropPlacementKind.LavaPlume, At(g, 0.33f), x: -3f, variant: 1),
            P(PropPlacementKind.ShootGate, At(g, 0.44f), y: 0.75f),
            P(PropPlacementKind.LavaPlume, At(g, 0.52f), x: 4f, variant: 2),
            P(PropPlacementKind.Hill, At(g, 0.56f), x: 30f),
            P(PropPlacementKind.CycleGate, At(g, 0.82f), y: 0.75f),
        ]);
        p.Waves.AddRange(
        [
            W8(EnemyKind.Firebird, At(g, 0.05f), 2, -6f, 3f, 12f, 0f, 150f, 20f),
            W8(EnemyKind.FireRing, At(g, 0.09f), y: 1f, ahead: 160f),
            W8(EnemyKind.LavaLeaper, At(g, 0.14f), 2, -5f, 0f, 10f, 0f, 150f, 20f),
            W8(EnemyKind.Dart, At(g, 0.18f), 3, -6f, 2f, 6f, 0f, 130f, 8f),
            W8(EnemyKind.FireRing, At(g, 0.23f), 2, -4f, 1f, 8f, 1f, 160f, 50f),
            W8(EnemyKind.LavaWave, At(g, 0.28f), ahead: 160f, direction: -1f),
            W8(EnemyKind.Firebird, At(g, 0.31f), 3, -7f, 2f, 7f, 1f, 150f, 15f),
            W8(EnemyKind.Dino, At(g, 0.37f), x: 4f),
            W8(EnemyKind.LavaLeaper, At(g, 0.41f), 3, -6f, 0f, 6f, 0f, 150f, 18f),
            W8(EnemyKind.FireRing, At(g, 0.47f), y: 0f, ahead: 160f),
            W8(EnemyKind.LavaWave, At(g, 0.5f), ahead: 160f, direction: 1f),
            W8(EnemyKind.Helicopter, At(g, 0.57f)),
            W8(EnemyKind.Firebird, At(g, 0.64f), 2, -6f, 3f, 12f, 0f, 150f, 20f),
            W8(EnemyKind.LavaWave, At(g, 0.7f), ahead: 160f, direction: -1f),
            W8(EnemyKind.LavaLeaper, At(g, 0.74f), 2, -5f, 0f, 10f, 0f, 150f, 20f),
            W8(EnemyKind.FireRing, At(g, 0.78f), 3, -6f, 0f, 6f, 1f, 160f, 45f),
            W8(EnemyKind.Gunship, At(g, 0.86f), y: 3f),
        ]);
        level.Environment.FogZones.Add(Fog(g, 0.26f, 0.12f, "#7A2A14", 90f));
        level.Environment.FogZones.Add(Fog(g, 0.66f, 0.14f, "#842C12", 85f));
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Ignus is a world of molten rock. Kragg mines it for his warships' armour.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Fly through the fire rings, not into them. And when the lava rolls, change sides.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Krunch is down there guarding the lava lake. Big, armoured, and built like a crab.", Hold = 2f },
        ];
        return level;
    }

    /// <summary>The black between the stars: asteroids, derelicts, black holes, black fog, and the cloaked Phantom.</summary>
    public static LevelFile CreateDarkSpace()
    {
        LevelFile level = CreateRound7Base(DarkSpaceId, "Dark Space", 15, 32, EnvironmentPreset.DarkSpace, Phantom.Id, "nebula");
        level.BossPilot = new BossPilotData { Pilot = EnemyAces.Vex.Value };
        float g = level.Placements.Checkpoints.Goal;
        PlacementsData p = level.Placements;
        p.ScatterZones.Add(new ScatterZone { WholeLevel = true, Seed = 151, Density = 0.7f, Kinds = [ScatterKind.Asteroids] });
        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.2f), Length = At(g, 0.16f), Seed = 152, Density = 0.8f, Kinds = [ScatterKind.Derelicts] });
        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.58f), Length = At(g, 0.16f), Seed = 153, Density = 1f, Kinds = [ScatterKind.Derelicts] });
        p.Waves.AddRange(
        [
            W8(EnemyKind.StealthShip, At(g, 0.05f), y: 2f),
            W8(EnemyKind.Dart, At(g, 0.09f), 3, -6f, 2f, 6f, 0f, 130f, 8f),
            W8(EnemyKind.BlackHole, At(g, 0.15f), x: 6f, y: 1f, ahead: 180f),
            W8(EnemyKind.Weaver, At(g, 0.19f), 3, -6f, 3f, 6f, 0f, 130f, 12f),
            W8(EnemyKind.StealthShip, At(g, 0.28f), 2, -6f, 2f, 12f, 0f, 140f, 10f),
            W8(EnemyKind.BlackHole, At(g, 0.4f), x: -6f, y: 2f, ahead: 180f),
            W8(EnemyKind.Splitter, At(g, 0.44f), y: 2f),
            W8(EnemyKind.Gunship, At(g, 0.5f), y: 3f),
            W8(EnemyKind.BlackHole, At(g, 0.54f), x: 5f, y: -1f, ahead: 180f),
            W8(EnemyKind.Phoenix, At(g, 0.62f), y: 3f),
            W8(EnemyKind.StealthShip, At(g, 0.68f), y: 1f),
            W8(EnemyKind.PlasmaBaller, At(g, 0.73f), y: 3f),
            W8(EnemyKind.BlackHole, At(g, 0.78f), x: -5f, y: 0f, ahead: 180f),
            W8(EnemyKind.Kamikaze, At(g, 0.84f), 3, -7f, 0f, 7f, 2f, 130f, 15f),
        ]);
        level.Environment.FogZones.Add(Fog(g, 0.32f, 0.14f, "#06070C", 85f, darken: 0.5f));
        level.Environment.FogZones.Add(Fog(g, 0.7f, 0.12f, "#040508", 80f, darken: 0.6f));
        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "Kragg's flagship hides past the edge of the charts, where the stars give out.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Black holes, old wrecks, and something that doesn't show on scanners. Shoot to see it.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Vex is out there too, flying Kragg's rearguard. The last of the Fangs.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Lights on, wings. If the dark starts glowing, get to the edges.", Hold = 2f },
        ];
        return level;
    }

    /// <summary>
    /// The finale: Kragg's blockade, three Fang stations to fly through (gates, a reactor to shoot out, an escape run)
    /// between waves of drones and gunships, and Warlord Kragg himself in the Fang Claw.
    /// </summary>
    public static LevelFile CreateFangBlockade()
    {
        LevelFile level = CreateRound7Base(FangBlockadeId, "Fang Blockade", 16, 34, EnvironmentPreset.StationSpace, FangClaw.Id, MusicTracks.LastStand);
        level.BossPilot = new BossPilotData { Pilot = BossPilots.Kragg.Value };

        // Stations follow the rail section by section, so they want it straight: a gentle drift between them only.
        int count = level.Rail.ControlPoints.Count;
        level.Rail.ControlPoints = [.. Enumerable.Range(0, count).Select(i => new Vec3(0f, 8f, -i * 200f))];
        float length = new RailPath([.. level.Rail.ControlPoints.Select(p => p.ToVector3())]).Length;
        float g = MathF.Floor((length - 60f) / 10f) * 10f;
        level.Placements.Checkpoints = new CheckpointsData { Midway = At(g, 0.5f), PreBoss = At(g, 0.88f), Goal = g };

        PlacementsData p = level.Placements;
        float[] stations = [At(g, 0.14f), At(g, 0.43f), At(g, 0.7f)];
        foreach (float at in stations)
        {
            p.Props.Add(P(PropPlacementKind.Station, at));
        }

        // Nothing chases you through a station, and the crew's chase calls wait until you're out.
        var rail = new RailPath([.. level.Rail.ControlPoints.Select(c => c.ToVector3())]);
        List<(float Start, float End)> spans = [.. p.Props.Where(s => s.Kind == PropPlacementKind.Station).Select(s =>
        {
            (float start, _, float end) = LevelBuilder.StationSpan(s, rail);
            return (start - 80f, end + 40f);
        })];
        bool Inside(float at) => spans.Any(s => at >= s.Start && at <= s.End);
        p.Tails.RemoveAll(t => Inside(t.At) || t.At > g - 250f);
        p.CrewEvents.RemoveAll(c => (c.Kind == CrewEventPlacementKind.Chase && Inside(c.At)) || c.At > g - 250f);

        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.03f), Length = At(g, 0.09f), Seed = 161, Kinds = [ScatterKind.Armada] });
        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.32f), Length = At(g, 0.08f), Seed = 162, Kinds = [ScatterKind.Armada] });
        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.6f), Length = At(g, 0.07f), Seed = 163, Density = 0.6f, Kinds = [ScatterKind.Derelicts] });
        p.ScatterZones.Add(new ScatterZone { At = At(g, 0.86f), Length = At(g, 0.08f), Seed = 164, Kinds = [ScatterKind.Armada] });

        float[] shares = [0.03f, 0.07f, 0.11f, 0.29f, 0.33f, 0.37f, 0.58f, 0.62f, 0.66f, 0.85f, 0.88f, 0.91f];
        EnemyKind[] kinds =
        [
            EnemyKind.Drone, EnemyKind.Dart, EnemyKind.Gunship, EnemyKind.Drone, EnemyKind.Weaver, EnemyKind.Drone,
            EnemyKind.Gunship, EnemyKind.Drone, EnemyKind.StealthShip, EnemyKind.Drone, EnemyKind.Kamikaze, EnemyKind.Phoenix,
        ];
        for (int i = 0; i < shares.Length; i++)
        {
            float at = At(g, shares[i]);
            if (Inside(at + 140f) || at > g - 250f)
            {
                continue; // the stations bring their own trouble
            }

            p.Waves.Add(kinds[i] switch
            {
                EnemyKind.Drone => W8(EnemyKind.Drone, at, 4, -7f, 2f, 4.5f, 0.5f, 140f, 6f),
                EnemyKind.Dart => W8(EnemyKind.Dart, at, 3, -6f, 2f, 6f, 0f, 130f, 8f),
                EnemyKind.Weaver => W8(EnemyKind.Weaver, at, 3, -6f, 3f, 6f, 0f, 130f, 12f),
                EnemyKind.Kamikaze => W8(EnemyKind.Kamikaze, at, 3, -7f, 0f, 7f, 2f, 130f, 15f),
                EnemyKind.StealthShip => W8(EnemyKind.StealthShip, at, 2, -6f, 2f, 12f, 0f, 140f, 10f),
                _ => W8(kinds[i], at, y: 3f),
            });
        }

        level.Briefing.Lines =
        [
            new BriefingLine { Speaker = "Hale", Text = "This is the one, squad. Kragg's blockade: three stations, and his flagship behind.", Hold = 2.5f },
            new BriefingLine { Speaker = "Hale", Text = "Fly through each station, shoot out its reactor, and get out before it goes up.", Hold = 2.5f },
            new BriefingLine { Speaker = "Kragg", Text = "So the pups come to my door at last. Come in. I'll be waiting in the Claw.", Hold = 2.5f },
            new BriefingLine { Speaker = BriefingLine.LeadSpeaker, Text = "Last run, wings. No second chances. We end this war right here.", Hold = 2f },
        ];
        return level;
    }
}
