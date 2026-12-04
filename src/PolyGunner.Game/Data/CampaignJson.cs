using System.Text.Json;
using System.Text.Json.Serialization;

namespace PolyGunner.Game.Data;

/// <summary>Source-generated System.Text.Json metadata for campaign files: camelCase, enums as strings, indented.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    WriteIndented = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowOutOfOrderMetadataProperties = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(CampaignFile))]
[JsonSerializable(typeof(GalaxyFile))]
[JsonSerializable(typeof(LevelFile))]
[JsonSerializable(typeof(GameManifest))]
[JsonSerializable(typeof(EditorPreferences))]
public sealed partial class CampaignJson : JsonSerializerContext
{
    /// <summary>Serialises a level to JSON text (used by save, undo snapshots and tests).</summary>
    public static string Write(LevelFile level) => JsonSerializer.Serialize(level, Default.LevelFile);

    /// <summary>Serialises the campaign file.</summary>
    public static string Write(CampaignFile campaign) => JsonSerializer.Serialize(campaign, Default.CampaignFile);

    /// <summary>Serialises the galaxy file.</summary>
    public static string Write(GalaxyFile galaxy) => JsonSerializer.Serialize(galaxy, Default.GalaxyFile);

    /// <summary>Deep copy of a level via JSON.</summary>
    public static LevelFile Clone(LevelFile level) => JsonSerializer.Deserialize(Write(level), Default.LevelFile)!;

    /// <summary>Deep copy of a galaxy via JSON.</summary>
    public static GalaxyFile Clone(GalaxyFile galaxy) => JsonSerializer.Deserialize(Write(galaxy), Default.GalaxyFile)!;

    /// <summary>Deep copy of a campaign file via JSON.</summary>
    public static CampaignFile Clone(CampaignFile campaign) => JsonSerializer.Deserialize(Write(campaign), Default.CampaignFile)!;
}

/// <summary><c>game.json</c> beside an exported game's exe.</summary>
public sealed record GameManifest
{
    public string Title { get; set; } = "PolyGunner";

    /// <summary>Campaign folder, relative to the exe.</summary>
    public string CampaignPath { get; set; } = "campaign";

    public bool EditorEnabled { get; set; }
}

/// <summary>Editor preferences kept between sessions (in the user's app-data folder).</summary>
public sealed record EditorPreferences
{
    /// <summary>The campaign folder open last time.</summary>
    public string? LastCampaign { get; set; }
}
