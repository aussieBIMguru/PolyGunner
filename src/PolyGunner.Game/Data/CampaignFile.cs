using System.Text.Json.Serialization;

namespace PolyGunner.Game.Data;

/// <summary>The player's ship type. Wingmates fly the same class in their own colours.</summary>
public enum ShipClass
{
    /// <summary>The squad's original fighter.</summary>
    Interceptor,

    /// <summary>Forward-swept wings and twin booms: quicker boost recharge, a little less shield, wider twin lasers.</summary>
    Corsair,
}

/// <summary><c>campaign.json</c>: the campaign's identity and squad settings.</summary>
public sealed record CampaignFile
{
    /// <summary>The schema this build writes.</summary>
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public string Id { get; set; } = "Default";

    public string Title { get; set; } = "PolyGunner";

    public CampaignSettings Settings { get; set; } = new();

    /// <summary>The galaxy node the run starts at.</summary>
    public string StartNodeId { get; set; } = string.Empty;

    /// <summary>Short lines shown on the campaign-complete screen (the story's last word), in order. Empty for none.</summary>
    public List<string> Epilogue { get; set; } = [];
}

/// <summary>Who flies, in what, and with how many lives and bombs.</summary>
public sealed record CampaignSettings
{
    public ShipClass ShipClass { get; set; } = ShipClass.Interceptor;

    /// <summary>The player's pilot.</summary>
    public string LeadPilot { get; set; } = "Grizz";

    /// <summary>Three distinct pilots, none of them the lead.</summary>
    public List<string> Wingmates { get; set; } = ["Lizzie", "Pedro", "Maive"];

    public int StartingLives { get; set; } = 3;

    public int StartingBombs { get; set; } = 3;

    /// <summary>Play the hangar scramble (the squad launching from the carrier) before the first mission of a run.</summary>
    public bool LaunchSequence { get; set; } = true;
}

/// <summary><c>galaxy.json</c>: the map of bodies, level nodes and the routes between them.</summary>
public sealed record GalaxyFile
{
    /// <summary>Music track id for the map and the briefings (see <c>MusicTracks</c>; "none" for silence).</summary>
    public string Music { get; set; } = "map";

    public List<BodyData> Bodies { get; set; } = [];

    public List<NodeData> Nodes { get; set; } = [];

    public List<LinkData> Links { get; set; } = [];
}

/// <summary>A level's place on the map.</summary>
public sealed record NodeData
{
    public string Id { get; set; } = "node";

    /// <summary>The body the node sits on, or null for a free position.</summary>
    public string? BodyId { get; set; }

    /// <summary>Map position when <see cref="BodyId"/> is null.</summary>
    public Vec3? Position { get; set; }

    public string LevelId { get; set; } = string.Empty;

    /// <summary>Icon offset from the body (or position).</summary>
    public Vec3 IconOffset { get; set; } = new(0f, 3f, 0f);
}

/// <summary>A one-way route between two nodes.</summary>
public sealed record LinkData
{
    public string FromNodeId { get; set; } = string.Empty;

    public string ToNodeId { get; set; } = string.Empty;
}

/// <summary>Planet surface patterns.</summary>
public enum PlanetPattern
{
    Bands,
    Continents,
    Craters,
    Ice,
    Lava,
    Gas,
}

/// <summary>Asteroid belt layouts.</summary>
public enum BeltShape
{
    Ring,
    Arc,
    Line,
}

/// <summary>Fleet formations.</summary>
public enum ArmadaFormation
{
    Wedge,
    Line,
    Cluster,
}

/// <summary>Something drawn on the galaxy map.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(PlanetBody), "Planet")]
[JsonDerivedType(typeof(AsteroidBeltBody), "AsteroidBelt")]
[JsonDerivedType(typeof(ArmadaBody), "Armada")]
[JsonDerivedType(typeof(NebulaBody), "Nebula")]
public abstract record BodyData
{
    public string Id { get; set; } = "body";

    public string Name { get; set; } = "Body";

    public Vec3 Position { get; set; }

    /// <summary>Display name of the kind (for the editor).</summary>
    [JsonIgnore]
    public abstract string KindName { get; }
}

/// <summary>Planet parameters, shared by galaxy planets and backdrop planets.</summary>
public sealed record PlanetParams
{
    public float Radius { get; set; } = 6f;

    /// <summary>Degrees per second.</summary>
    public float SpinSpeed { get; set; } = 10f;

    /// <summary>Degrees.</summary>
    public float AxialTilt { get; set; } = 15f;

    public string Primary { get; set; } = "#3A7AC8";

    public string Secondary { get; set; } = "#3F8F4A";

    public string Tertiary { get; set; } = "#E8EEF4";

    public PlanetPattern Pattern { get; set; } = PlanetPattern.Continents;

    public int PatternSeed { get; set; } = 1;

    /// <summary>Icosphere subdivision level, 1–3.</summary>
    public int Detail { get; set; } = 2;

    /// <summary>Atmosphere glow colour, or null for none.</summary>
    public string? Atmosphere { get; set; }

    public PlanetRings? Rings { get; set; }

    public List<MoonData> Moons { get; set; } = [];
}

/// <summary>A planet's ring system.</summary>
public sealed record PlanetRings
{
    /// <summary>Inner radius as a multiple of the planet radius.</summary>
    public float Inner { get; set; } = 1.4f;

    /// <summary>Outer radius as a multiple of the planet radius.</summary>
    public float Outer { get; set; } = 2.2f;

    /// <summary>Degrees.</summary>
    public float Tilt { get; set; } = 20f;

    public string Colour { get; set; } = "#C8B890";

    public int Bands { get; set; } = 3;
}

/// <summary>A small moon orbiting a planet.</summary>
public sealed record MoonData
{
    public float Radius { get; set; } = 1f;

    public float Distance { get; set; } = 10f;

    /// <summary>Orbit speed in degrees per second.</summary>
    public float Speed { get; set; } = 20f;

    public string Colour { get; set; } = "#C0C0C8";
}

/// <summary>A planet on the map.</summary>
public sealed record PlanetBody : BodyData
{
    public PlanetParams Planet { get; set; } = new();

    /// <inheritdoc />
    [JsonIgnore]
    public override string KindName => "Planet";
}

/// <summary>An asteroid belt on the map.</summary>
public sealed record AsteroidBeltBody : BodyData
{
    public BeltShape Shape { get; set; } = BeltShape.Ring;

    /// <summary>Radius (Ring, Arc) or length (Line).</summary>
    public float Radius { get; set; } = 14f;

    public float Width { get; set; } = 4f;

    public float Thickness { get; set; } = 1.5f;

    public int RockCount { get; set; } = 40;

    public float RockSizeMin { get; set; } = 0.3f;

    public float RockSizeMax { get; set; } = 0.9f;

    public string Colour { get; set; } = "#8A8070";

    /// <summary>Degrees per second the belt turns (or units per second a line slides).</summary>
    public float Drift { get; set; } = 3f;

    public int Seed { get; set; } = 1;

    /// <inheritdoc />
    [JsonIgnore]
    public override string KindName => "Asteroid belt";
}

/// <summary>A fleet of capital ships on the map.</summary>
public sealed record ArmadaBody : BodyData
{
    public int ShipCount { get; set; } = 5;

    public ArmadaFormation Formation { get; set; } = ArmadaFormation.Wedge;

    public float Spread { get; set; } = 4f;

    public string HullColour { get; set; } = "#704048";

    /// <summary>Units per second the fleet bobs and drifts.</summary>
    public float Drift { get; set; } = 0.5f;

    /// <inheritdoc />
    [JsonIgnore]
    public override string KindName => "Armada";
}

/// <summary>A nebula cloud on the map.</summary>
public sealed record NebulaBody : BodyData
{
    public Vec3 Size { get; set; } = new(20f, 8f, 14f);

    public string ColourA { get; set; } = "#8040C0";

    public string ColourB { get; set; } = "#30A0D0";

    public int PuffCount { get; set; } = 24;

    /// <summary>0..1 opacity of each puff.</summary>
    public float Density { get; set; } = 0.5f;

    public int Seed { get; set; } = 1;

    /// <inheritdoc />
    [JsonIgnore]
    public override string KindName => "Nebula";
}

/// <summary>A whole campaign in memory: the three kinds of file, keyed as on disk.</summary>
public sealed class Campaign
{
    public CampaignFile Info { get; set; } = new();

    public GalaxyFile Galaxy { get; set; } = new();

    /// <summary>Levels by id, in a stable order.</summary>
    public SortedDictionary<string, LevelFile> Levels { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Finds the node that plays <paramref name="levelId"/>, if any.</summary>
    public NodeData? NodeForLevel(string levelId) => Galaxy.Nodes.FirstOrDefault(n => n.LevelId == levelId);

    /// <summary>The body a level's node sits on, if any.</summary>
    public BodyData? BodyForLevel(string levelId) =>
        NodeForLevel(levelId) is { BodyId: { } bodyId } ? Galaxy.Bodies.FirstOrDefault(b => b.Id == bodyId) : null;

    /// <summary>Planet name for a level's briefing: its own setting, else the body's name, else the level name.</summary>
    public string PlanetNameFor(LevelFile level) => level.PlanetName ?? BodyForLevel(level.Id)?.Name ?? level.Name;
}
