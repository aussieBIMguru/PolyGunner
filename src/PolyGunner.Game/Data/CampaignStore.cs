using System.Text.Json;
using System.Text.Json.Nodes;
using PolyGunner.Game.Enemies;

namespace PolyGunner.Game.Data;

/// <summary>Something wrong with a campaign file.</summary>
/// <param name="File">File path relative to the campaign folder (for example <c>levels/test-range.json</c>).</param>
/// <param name="Path">JSON path inside the file, or empty.</param>
/// <param name="Message">What went wrong.</param>
public sealed record LoadError(string File, string Path, string Message)
{
    /// <inheritdoc />
    public override string ToString() => string.IsNullOrEmpty(Path) ? $"{File}: {Message}" : $"{File} {Path}: {Message}";
}

/// <summary>The raw JSON of a campaign's files, before they're turned into objects (what migrations work on).</summary>
public sealed class CampaignDocuments
{
    public JsonObject Campaign { get; set; } = [];

    public JsonObject Galaxy { get; set; } = [];

    /// <summary>Level documents by file name (without extension).</summary>
    public Dictionary<string, JsonObject> Levels { get; } = new(StringComparer.Ordinal);
}

/// <summary>
/// Upgrades older campaign files. Each step takes documents written at schema version N and leaves them at N + 1.
/// Add a step here (and bump <see cref="CampaignFile.CurrentSchemaVersion"/>) whenever the format changes incompatibly.
/// </summary>
public static class Migrations
{
    /// <summary>Built-in steps, keyed by the version they upgrade from.</summary>
    public static IReadOnlyDictionary<int, Action<CampaignDocuments>> Steps { get; } = new Dictionary<int, Action<CampaignDocuments>>
    {
        // Version 0: hand-written files from before versioning. Nothing was renamed; stamp them and make the mode explicit.
        [0] = docs =>
        {
            foreach (JsonObject level in docs.Levels.Values)
            {
                level["mode"] ??= "Rail";
            }
        },

        // Version 1 → 2: the level-wide scatter became a whole-level scatter zone, and the placeholder boss zones
        // gave way to a boss chosen per level (a level that had one gets the Pirate Station).
        [1] = docs =>
        {
            foreach (JsonObject level in docs.Levels.Values)
            {
                JsonObject placements = level["placements"] as JsonObject ?? [];
                level["placements"] = placements;
                var zones = placements["scatterZones"] as JsonArray ?? [];
                placements["scatterZones"] = zones;

                if (level["scatter"] is JsonObject scatter)
                {
                    var zone = new JsonObject
                    {
                        ["wholeLevel"] = true,
                        ["at"] = 0,
                        ["length"] = 600,
                        ["seed"] = scatter["seed"]?.DeepClone() ?? 1,
                        ["density"] = scatter["density"]?.DeepClone() ?? 1,
                    };
                    if (scatter["kinds"] is JsonArray kinds)
                    {
                        // Only Pillar, Block and Arch could be scattered, and they keep their names.
                        zone["kinds"] = kinds.DeepClone();
                    }

                    zones.Add(zone);
                }

                level.Remove("scatter");
                bool hadBoss = placements["bossZones"] is JsonArray { Count: > 0 };
                placements.Remove("bossZones");
                level["boss"] ??= hadBoss ? PirateStation.Id : BossCatalog.None;
            }
        },
    };

    /// <summary>
    /// Brings <paramref name="docs"/> from <paramref name="fromVersion"/> up to <paramref name="toVersion"/>.
    /// Returns an error message if a step is missing or fails, otherwise null.
    /// </summary>
    public static string? Apply(CampaignDocuments docs, int fromVersion, int toVersion = CampaignFile.CurrentSchemaVersion,
        IReadOnlyDictionary<int, Action<CampaignDocuments>>? steps = null)
    {
        steps ??= Steps;
        for (int version = fromVersion; version < toVersion; version++)
        {
            if (!steps.TryGetValue(version, out Action<CampaignDocuments>? step))
            {
                return $"No migration from schema version {version} to {version + 1}.";
            }

            try
            {
                step(docs);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException)
            {
                return $"Migration from schema version {version} failed: {ex.Message}";
            }

            docs.Campaign["schemaVersion"] = version + 1;
        }

        return null;
    }
}

/// <summary>
/// Reads and writes campaign folders: <c>campaign.json</c>, <c>galaxy.json</c> and <c>levels/*.json</c>.
/// Loading never throws; it collects every problem it finds. Saving writes each file atomically and keeps one <c>.bak</c>.
/// </summary>
public static class CampaignStore
{
    public const string CampaignFileName = "campaign.json";
    public const string GalaxyFileName = "galaxy.json";
    public const string LevelsFolder = "levels";

    /// <summary>Loads the campaign in <paramref name="folder"/>.</summary>
    public static Result<Campaign, LoadError> Load(string folder) => Load(folder, null);

    /// <summary>Loads the campaign in <paramref name="folder"/> with a custom migration table (tests).</summary>
    public static Result<Campaign, LoadError> Load(string folder, IReadOnlyDictionary<int, Action<CampaignDocuments>>? migrations)
    {
        var errors = new List<LoadError>();
        var docs = new CampaignDocuments();

        if (!Directory.Exists(folder))
        {
            return Result<Campaign, LoadError>.Fail([new LoadError(folder, string.Empty, "Campaign folder not found.")]);
        }

        // ---- Read the raw documents --------------------------------------------------------------
        if (ReadObject(folder, CampaignFileName, errors) is { } campaignDoc)
        {
            docs.Campaign = campaignDoc;
        }
        else
        {
            return Result<Campaign, LoadError>.Fail(errors);
        }

        if (ReadObject(folder, GalaxyFileName, errors) is { } galaxyDoc)
        {
            docs.Galaxy = galaxyDoc;
        }

        string levelsPath = Path.Combine(folder, LevelsFolder);
        if (Directory.Exists(levelsPath))
        {
            foreach (string file in Directory.EnumerateFiles(levelsPath, "*.json").Order(StringComparer.Ordinal))
            {
                string relative = $"{LevelsFolder}/{Path.GetFileName(file)}";
                if (ReadObject(folder, relative, errors) is { } levelDoc)
                {
                    docs.Levels[Path.GetFileNameWithoutExtension(file)] = levelDoc;
                }
            }
        }

        // ---- Migrate ------------------------------------------------------------------------------
        int version = docs.Campaign["schemaVersion"] is JsonValue v && v.TryGetValue(out int parsed) ? parsed : 0;
        if (version > CampaignFile.CurrentSchemaVersion)
        {
            errors.Add(new LoadError(CampaignFileName, "$.schemaVersion",
                $"Schema version {version} is newer than this build understands ({CampaignFile.CurrentSchemaVersion})."));
            return Result<Campaign, LoadError>.Fail(errors);
        }

        if (Migrations.Apply(docs, version, CampaignFile.CurrentSchemaVersion, migrations) is { } migrationError)
        {
            errors.Add(new LoadError(CampaignFileName, "$.schemaVersion", migrationError));
            return Result<Campaign, LoadError>.Fail(errors);
        }

        // ---- Deserialise ----------------------------------------------------------------------------
        var campaign = new Campaign();
        if (Deserialise(docs.Campaign, CampaignFileName, CampaignJson.Default.CampaignFile, errors) is { } info)
        {
            campaign.Info = info;
        }

        if (Deserialise(docs.Galaxy, GalaxyFileName, CampaignJson.Default.GalaxyFile, errors) is { } galaxy)
        {
            campaign.Galaxy = galaxy;
        }

        foreach ((string fileId, JsonObject doc) in docs.Levels)
        {
            string relative = $"{LevelsFolder}/{fileId}.json";
            if (Deserialise(doc, relative, CampaignJson.Default.LevelFile, errors) is not { } level)
            {
                continue;
            }

            if (level.Id != fileId)
            {
                errors.Add(new LoadError(relative, "$.id", $"Level id '{level.Id}' doesn't match its file name '{fileId}'."));
                continue;
            }

            campaign.Levels[level.Id] = level;
        }

        return errors.Count == 0 ? Result<Campaign, LoadError>.Ok(campaign) : Result<Campaign, LoadError>.Fail(errors);
    }

    /// <summary>
    /// Writes the campaign into <paramref name="folder"/> (created if needed). Level files no longer in the campaign are
    /// moved to <c>.bak</c>. Returns the problems met; an empty list means everything was written.
    /// </summary>
    public static IReadOnlyList<LoadError> Save(Campaign campaign, string folder)
    {
        var errors = new List<LoadError>();
        campaign.Info.SchemaVersion = CampaignFile.CurrentSchemaVersion;

        try
        {
            Directory.CreateDirectory(Path.Combine(folder, LevelsFolder));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return [new LoadError(folder, string.Empty, $"Can't create the folder: {ex.Message}")];
        }

        WriteAtomic(folder, CampaignFileName, CampaignJson.Write(campaign.Info), errors);
        WriteAtomic(folder, GalaxyFileName, CampaignJson.Write(campaign.Galaxy), errors);

        foreach (LevelFile level in campaign.Levels.Values)
        {
            WriteAtomic(folder, $"{LevelsFolder}/{level.Id}.json", CampaignJson.Write(level), errors);
        }

        // Retire level files that were deleted or renamed in the editor.
        try
        {
            foreach (string file in Directory.EnumerateFiles(Path.Combine(folder, LevelsFolder), "*.json").ToList())
            {
                if (!campaign.Levels.ContainsKey(Path.GetFileNameWithoutExtension(file)))
                {
                    string backup = file + ".bak";
                    File.Delete(backup);
                    File.Move(file, backup);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add(new LoadError(LevelsFolder, string.Empty, $"Couldn't retire old level files: {ex.Message}"));
        }

        return errors;
    }

    /// <summary>Reads a JSON level file on its own (no campaign around it).</summary>
    public static LevelFile? TryReadLevel(string text, out string? error)
    {
        try
        {
            error = null;
            return JsonSerializer.Deserialize(text, CampaignJson.Default.LevelFile);
        }
        catch (JsonException ex)
        {
            error = ex.Message;
            return null;
        }
    }

    private static JsonObject? ReadObject(string folder, string relative, List<LoadError> errors)
    {
        string path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            errors.Add(new LoadError(relative, string.Empty, "File not found."));
            return null;
        }

        try
        {
            var options = new JsonNodeOptions { PropertyNameCaseInsensitive = false };
            var documentOptions = new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
            if (JsonNode.Parse(File.ReadAllText(path), options, documentOptions) is JsonObject obj)
            {
                return obj;
            }

            errors.Add(new LoadError(relative, "$", "Expected a JSON object."));
        }
        catch (JsonException ex)
        {
            errors.Add(new LoadError(relative, ex.Path ?? $"line {ex.LineNumber + 1}", ex.Message));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add(new LoadError(relative, string.Empty, $"Can't read the file: {ex.Message}"));
        }

        return null;
    }

    private static T? Deserialise<T>(JsonObject doc, string relative, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info, List<LoadError> errors)
        where T : class
    {
        try
        {
            T? value = doc.Deserialize(info);
            if (value is null)
            {
                errors.Add(new LoadError(relative, "$", "The file is empty."));
            }

            return value;
        }
        catch (JsonException ex)
        {
            errors.Add(new LoadError(relative, ex.Path ?? "$", ex.Message));
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or FormatException)
        {
            errors.Add(new LoadError(relative, "$", ex.Message));
        }

        return null;
    }

    private static void WriteAtomic(string folder, string relative, string text, List<LoadError> errors)
    {
        string path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
        string temp = path + ".tmp";
        string backup = path + ".bak";

        try
        {
            File.WriteAllText(temp, text);
            if (File.Exists(path))
            {
                File.Replace(temp, path, backup);
            }
            else
            {
                File.Move(temp, path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            errors.Add(new LoadError(relative, string.Empty, $"Can't write the file: {ex.Message}"));
            TryDelete(temp);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Leaving a stray .tmp behind is harmless.
        }
    }
}
