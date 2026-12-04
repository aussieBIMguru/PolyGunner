using PolyGunner.Game.Combat;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Data;

/// <summary>How a level is played.</summary>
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

    /// <summary>Procedural prop scatter along the rail, or null for none.</summary>
    public ScatterData? Scatter { get; set; }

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

/// <summary>Procedural scenery: towers either side, obstacles on the line, and arches.</summary>
public sealed record ScatterData
{
    public int Seed { get; set; } = 1;

    /// <summary>1 = the test course's spacing (a row every 14 units); 2 = twice as dense.</summary>
    public float Density { get; set; } = 1f;

    /// <summary>Which prop kinds the scatter may use (Pillar, Block, Arch).</summary>
    public List<PropPlacementKind> Kinds { get; set; } = [PropPlacementKind.Pillar, PropPlacementKind.Block, PropPlacementKind.Arch];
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

    public List<BossZonePlacement> BossZones { get; set; } = [];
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

    /// <summary>Where the level ends (required).</summary>
    public float Goal { get; set; } = 900f;
}

/// <summary>Placeholder boss stretch: a banner and a siren for now.</summary>
public sealed record BossZonePlacement
{
    public float At { get; set; }

    public float Length { get; set; } = 400f;

    public string BossId { get; set; } = "placeholder";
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
