using PolyGunner.Game.Combat;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Data;

/// <summary>How a level is played.</summary>
/// <summary>What a dogfight level is won by.</summary>
public enum DogfightGoal
{
    /// <summary>Shoot down every ace.</summary>
    Aces,

    /// <summary>Knock out every gun on the Fangship station at the middle of the arena; the aces join as guns fall.</summary>
    Station,
}

public enum LevelMode
{
    /// <summary>On rails: the level scrolls along a rail and the player moves in a screen box.</summary>
    Rail,

    /// <summary>Reserved for free-flight squad dogfights (BRIEF §12a). Refused by the validator for now.</summary>
    Dogfight,
}

/// <summary>Scenery prop kinds that can be placed by hand or scattered.</summary>
public enum PropPlacementKind
{
    /// <summary>Tall tower (scale = width, height, depth).</summary>
    Pillar,

    /// <summary>Low block on the flight line, to fly over.</summary>
    Block,

    /// <summary>Arch straddling the rail, to fly through (uniform scale).</summary>
    Arch,

    /// <summary>Thin tall pillar.</summary>
    Post,

    /// <summary>A free-standing frame sized to the screen box, to fly through.</summary>
    Gate,

    /// <summary>A tower that shoots up out of the ground and sinks back, over and over (scale = width, height, depth).</summary>
    RiseTower,

    /// <summary>A bar across the screen at box offset (X, Y) that slides up and down (scale = length, thickness, depth).</summary>
    CrossBar,

    /// <summary>A tumbling rock hanging in the flight path (uniform scale).</summary>
    Asteroid,

    /// <summary>A big rock on the ground to fly round (scale = width, height, depth).</summary>
    Boulder,

    /// <summary>A wide mound to fly round or over (scale = width, height, depth).</summary>
    Hill,

    /// <summary>A wide tower block whose windows light up at night (scale = width, height, depth).</summary>
    Skyscraper,

    /// <summary>A tunnel straddling the rail to fly through (scale = half-width, height, length).</summary>
    Hangar,

    /// <summary>A hangar tunnel with a door across its mouth that has to be shot open (scale as Hangar).</summary>
    HangarDoor,

    /// <summary>A gate across the path whose doors have to be shot open (scale = opening half-width, half-height).</summary>
    ShootGate,

    /// <summary>A gate that, once shot, opens and shuts on a rhythm (scale as ShootGate).</summary>
    CycleGate,

    /// <summary>A shutter wall that slides 75% in its arrow's direction as you near it; shoot to flip the arrow (scale as ShootGate).</summary>
    Shutter,

    /// <summary>A ground vent that blasts a column of lava up on a cycle (scale = column radius, height).</summary>
    LavaPlume,

    /// <summary>A tall jungle tree standing up through the flight box (scale = crown width, height, crown depth).</summary>
    TallTree,

    /// <summary>
    /// An enclosed station: a tunnel (walls, roof and floor) with shoot-gates inside, a reactor to destroy at
    /// 70% of its length, and an alarm-lit escape run after it (scale = half-width, half-height, length). Ram the
    /// reactor instead of shooting it and it costs heavy damage.
    /// </summary>
    Station,
}

/// <summary>Facts about prop placement kinds.</summary>
public static class PropPlacementKinds
{
    /// <summary>True for the obstacles that move or can be shot: they run as enemies, not scenery.</summary>
    public static bool IsInteractive(PropPlacementKind kind) =>
        kind is PropPlacementKind.HangarDoor or PropPlacementKind.ShootGate or PropPlacementKind.CycleGate
            or PropPlacementKind.Shutter or PropPlacementKind.LavaPlume;

    /// <summary>True for kinds centred on a box offset (X, Y) rather than standing on the ground.</summary>
    public static bool IsBoxCentred(PropPlacementKind kind) =>
        kind is PropPlacementKind.Gate or PropPlacementKind.CrossBar or PropPlacementKind.Asteroid
            or PropPlacementKind.ShootGate or PropPlacementKind.CycleGate or PropPlacementKind.Shutter;

    /// <summary>The enemy kind an interactive placement runs as.</summary>
    public static EnemyKind ObstacleKind(PropPlacementKind kind) => kind switch
    {
        PropPlacementKind.HangarDoor => EnemyKind.HangarDoor,
        PropPlacementKind.CycleGate => EnemyKind.CycleGate,
        PropPlacementKind.Shutter => EnemyKind.Shutter,
        PropPlacementKind.LavaPlume => EnemyKind.LavaPlume,
        _ => EnemyKind.ShootGate,
    };
}

/// <summary>What a procedural zone may put down.</summary>
public enum ScatterKind
{
    /// <summary>Towers off to the sides, and now and then one on the flight line.</summary>
    Pillar,

    /// <summary>Low blocks on the flight line, to fly over.</summary>
    Block,

    /// <summary>Arches to thread.</summary>
    Arch,

    /// <summary>Towers that shoot up and sink back, to time your way past.</summary>
    RiseTower,

    /// <summary>Sets of bars sliding across the screen, to weave between.</summary>
    CrossBars,

    /// <summary>Clusters of tumbling rocks to pick a way through.</summary>
    Asteroids,

    /// <summary>Capital ships lining the route, with guns, launchers and windows to shoot out.</summary>
    Armada,

    /// <summary>Big boulders and hills, some in the flight path, to fly round.</summary>
    Boulders,

    /// <summary>A city: wide skyscrapers either side and now and then in the way (windows lit at night).</summary>
    Skyscrapers,

    /// <summary>Lava vents across the path that blast columns of lava up in turn.</summary>
    LavaPlumes,

    /// <summary>A jungle canopy: a floor of treetops under the flight box, and tall trees rising through it.</summary>
    Canopy,

    /// <summary>Drifting derelict hulks in and around the path, to fly round.</summary>
    Derelicts,
}

/// <summary>Kinds of scripted crew moment that can be placed.</summary>
public enum CrewEventPlacementKind
{
    /// <summary>The lead's opening call and the wingmates' check-ins.</summary>
    Intro,

    /// <summary>A wingmate pursuing a bandit ahead.</summary>
    Chase,

    /// <summary>A wingmate being pursued (the "pursuit point").</summary>
    Rescue,
}

/// <summary>One level: <c>levels/&lt;id&gt;.json</c>.</summary>
public sealed record LevelFile
{
    /// <summary>File-safe id, also the file name.</summary>
    public string Id { get; set; } = "new-level";

    /// <summary>Display name (the title card and the map).</summary>
    public string Name { get; set; } = "New Level";

    /// <summary>Shown on the briefing; null means the linked galaxy body's name.</summary>
    public string? PlanetName { get; set; }

    /// <summary>How the level is played.</summary>
    public LevelMode Mode { get; set; } = LevelMode.Rail;

    /// <summary>Ground, sky, clouds, backdrop and stars.</summary>
    public EnvironmentData Environment { get; set; } = EnvironmentPresets.Create(EnvironmentPreset.GrasslandDay);

    /// <summary>The path the level scrolls along.</summary>
    public RailData Rail { get; set; } = new();

    /// <summary>
    /// The boss fought at the end of the level (see <see cref="BossCatalog"/>), or <see cref="BossCatalog.None"/>
    /// for a level that's over as soon as the player reaches the goal.
    /// </summary>
    public string Boss { get; set; } = BossCatalog.None;

    /// <summary>
    /// The music track for the boss fight, or null to use the boss's own theme (see
    /// <c>MusicTracks.BossThemeFor</c>). Set it to override the theme for this level.
    /// </summary>
    public string? BossMusic { get; set; }

    /// <summary>
    /// Who flies the boss and what they say (see <see cref="Crew.BossPilots"/>), or null for the boss's own pilot, if
    /// it has one.
    /// </summary>
    public Crew.BossPilotData? BossPilot { get; set; }

    /// <summary>In a dogfight level, what has to fall to win: the aces, or the Fangship station's guns.</summary>
    public DogfightGoal DogfightGoal { get; set; } = DogfightGoal.Aces;

    /// <summary>When true, wingmates also drop in to help at random moments.</summary>
    public bool RandomAssists { get; set; } = true;

    /// <summary>Everything placed along the rail.</summary>
    public PlacementsData Placements { get; set; } = new();

    /// <summary>The pre-level briefing.</summary>
    public BriefingData Briefing { get; set; } = new();
}

/// <summary>A level's rail.</summary>
public sealed record RailData
{
    /// <summary>World-space Catmull-Rom control points (at least two).</summary>
    public List<Vec3> ControlPoints { get; set; } = [new(0f, 8f, 0f), new(0f, 8f, -1000f)];

    /// <summary>Cruise speed along the rail, in units per second.</summary>
    public float BaseSpeed { get; set; } = 40f;
}

/// <summary>
/// A stretch of the level (or the whole of it) filled procedurally: scenery, moving obstacles, asteroid belts or an
/// armada of capital ships. Zones can overlap; each is laid out from its own seed.
/// </summary>
public sealed record ScatterZone
{
    /// <summary>When true the zone covers the whole level and <see cref="At"/> and <see cref="Length"/> are ignored.</summary>
    public bool WholeLevel { get; set; }

    /// <summary>Where the zone starts.</summary>
    public float At { get; set; }

    /// <summary>How far it runs.</summary>
    public float Length { get; set; } = 600f;

    public int Seed { get; set; } = 1;

    /// <summary>1 = the test course's spacing (a row every 14 units); 2 = twice as dense.</summary>
    public float Density { get; set; } = 1f;

    /// <summary>What the zone may put down.</summary>
    public List<ScatterKind> Kinds { get; set; } = [ScatterKind.Pillar, ScatterKind.Block, ScatterKind.Arch];

    /// <summary>The stretch it covers on a rail of <paramref name="railLength"/>.</summary>
    public (float From, float To) Span(float railLength) =>
        WholeLevel ? (0f, railLength) : (Math.Max(0f, At), Math.Min(railLength, At + Math.Max(0f, Length)));
}

/// <summary>Everything placed along a level, all in rail space.</summary>
public sealed record PlacementsData
{
    public List<PropPlacement> Props { get; set; } = [];

    public List<WavePlacement> Waves { get; set; } = [];

    public List<TailPlacement> Tails { get; set; } = [];

    public List<CrewEventPlacement> CrewEvents { get; set; } = [];

    public List<AssistPlacement> Assists { get; set; } = [];

    public CheckpointsData Checkpoints { get; set; } = new();

    /// <summary>Procedurally filled stretches.</summary>
    public List<ScatterZone> ScatterZones { get; set; } = [];
}

/// <summary>A hand-placed prop.</summary>
/// <remarks>
/// <see cref="X"/> is the lateral offset from the rail. Ground props (everything but Gate) stand on the ground,
/// raised by <see cref="Y"/>; in a level with no ground they stand at box height <see cref="Y"/> instead.
/// A Gate is centred at box offset (X, Y). Yaw is relative to square-on to the rail, in degrees.
/// </remarks>
public sealed record PropPlacement
{
    public PropPlacementKind Kind { get; set; }

    public float At { get; set; }

    public float X { get; set; }

    public float Y { get; set; }

    /// <summary>Degrees, relative to facing down the rail.</summary>
    public float Yaw { get; set; }

    /// <summary>Per-axis scale; the meaning depends on the kind (see <see cref="PropPlacementKind"/>).</summary>
    public Vec3 Scale { get; set; } = new(1f, 1f, 1f);

    /// <summary>A kind-specific option: a shutter's arrow (0 up, 1 down, 2 left, 3 right), a lava vent's timing offset.</summary>
    public int Variant { get; set; }
}

/// <summary>An enemy wave: mirrors <see cref="Wave"/>.</summary>
public sealed record WavePlacement
{
    public EnemyKind Kind { get; set; } = EnemyKind.Dart;

    public float At { get; set; }

    public int Count { get; set; } = 1;

    public Vec2 Offset { get; set; }

    public Vec2 Step { get; set; }

    public float Ahead { get; set; } = 130f;

    public float AheadStep { get; set; }

    public float Direction { get; set; } = 1f;

    public PickupKind? Bonus { get; set; }
}

/// <summary>A tail-chaser point: chasers spawn behind the player and sit on their tail.</summary>
/// <remarks>The brief lists <c>{ at, count }</c>; offset and step keep the test range's slots exact.</remarks>
public sealed record TailPlacement
{
    public float At { get; set; }

    public int Count { get; set; } = 1;

    /// <summary>Tail slot (box offset) of the first chaser.</summary>
    public Vec2 Offset { get; set; }

    /// <summary>Slot offset added for each following chaser.</summary>
    public Vec2 Step { get; set; } = new(6f, 0f);

    /// <summary>How far behind the player they appear (positive number).</summary>
    public const float Behind = 45f;

    /// <summary>Extra distance behind per following chaser.</summary>
    public const float BehindStep = 6f;
}

/// <summary>A scripted crew moment.</summary>
public sealed record CrewEventPlacement
{
    public float At { get; set; }

    public CrewEventPlacementKind Kind { get; set; } = CrewEventPlacementKind.Chase;

    /// <summary>Pilot id the event is written for (another steps in if they're out).</summary>
    public string Who { get; set; } = "Lizzie";
}

/// <summary>A team-assist point: the named wingmate (or anyone, if null) swoops in and takes out a target.</summary>
public sealed record AssistPlacement
{
    public float At { get; set; }

    public string? Who { get; set; }
}

/// <summary>Checkpoint rings and the goal.</summary>
public sealed record CheckpointsData
{
    public float? Midway { get; set; }

    public float? PreBoss { get; set; }

    /// <summary>Where the level ends, or where the boss fight starts if the level has one (required).</summary>
    public float Goal { get; set; } = 900f;
}

/// <summary>The bosses a level can end with.</summary>
public static class BossCatalog
{
    /// <summary>No boss: the level ends at the goal.</summary>
    public const string None = "none";

    /// <summary>Every boss id with its display name, "none" first.</summary>
    public static IReadOnlyList<(string Id, string Name)> All { get; } =
    [
        (None, "None"),
        (PirateStation.Id, "Pirate Station"),
        (TrainingBot.Id, "Training Bot"),
        (AsteroidHarvester.Id, "Asteroid Harvester"),
        (Battlecruiser.Id, "Battlecruiser"),
        (RoboWarrior.Id, "Robo Warrior"),
        (AstroSpider.Id, "Astro Spider"),
        (UltraTank.Id, "Ultra Tank"),
        (Hydra.Id, "Hydra"),
        (Silverback.Id, "Silverback"),
        (Squid.Id, "Abyssal Squid"),
        (LavaCrab.Id, "Magma Crab"),
        (Phantom.Id, "The Phantom"),
        (Terraformer.Id, "Terraformer"),
        (Combiner.Id, "Combiner"),
        (FangClaw.Id, "Fang Claw"),
    ];

    /// <summary>The enemy kind whose mesh stands for a boss in the editor.</summary>
    public static EnemyKind PreviewKind(string? id) => id switch
    {
        TrainingBot.Id => EnemyKind.TrainingBot,
        AsteroidHarvester.Id => EnemyKind.Harvester,
        Battlecruiser.Id => EnemyKind.CruiserCore,
        RoboWarrior.Id => EnemyKind.RoboWarrior,
        AstroSpider.Id => EnemyKind.AstroSpider,
        UltraTank.Id => EnemyKind.UltraTank,
        Hydra.Id => EnemyKind.Hydra,
        Silverback.Id => EnemyKind.Silverback,
        Squid.Id => EnemyKind.Squid,
        LavaCrab.Id => EnemyKind.LavaCrab,
        Phantom.Id => EnemyKind.Phantom,
        Terraformer.Id => EnemyKind.Terraformer,
        Combiner.Id => EnemyKind.Combiner,
        FangClaw.Id => EnemyKind.FangClaw,
        _ => EnemyKind.BossCore,
    };

    /// <summary>True for "none" and every boss that exists.</summary>
    public static bool IsKnown(string? id) => All.Any(b => b.Id == (id ?? None));

    /// <summary>True when <paramref name="id"/> names a real boss.</summary>
    public static bool HasBoss(string? id) => id is { Length: > 0 } && id != None && IsKnown(id);

    /// <summary>The display name for an id (the id itself if unknown).</summary>
    public static string NameOf(string? id) => All.FirstOrDefault(b => b.Id == (id ?? None)).Name ?? id ?? None;
}

/// <summary>The pre-level briefing.</summary>
public sealed record BriefingData
{
    public List<BriefingLine> Lines { get; set; } = [];

    /// <summary>Seconds for the planet to grow from a dot.</summary>
    public float PlanetZoomSeconds { get; set; } = 3f;
}

/// <summary>One line of a briefing.</summary>
public sealed record BriefingLine
{
    /// <summary>"Hale", "Kragg", a pilot id, or <see cref="LeadSpeaker"/> for whoever leads the squad.</summary>
    public string Speaker { get; set; } = "Hale";

    /// <summary>The speaker that stands for the campaign's lead pilot, so briefings survive a change of lead.</summary>
    public const string LeadSpeaker = "Lead";

    /// <summary>At most <see cref="MaxLength"/> characters.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Seconds to hold once typed.</summary>
    public float Hold { get; set; } = 2.5f;

    /// <summary>Longest line the comms window can show (3 rows).</summary>
    public const int MaxLength = 90;
}
