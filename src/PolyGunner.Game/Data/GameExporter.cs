using System.Text.Json;

namespace PolyGunner.Game.Data;

/// <summary>What an export did.</summary>
/// <param name="Ok">True if the game was written.</param>
/// <param name="Problems">Why it wasn't (validation errors, file errors), or empty.</param>
/// <param name="FilesCopied">How many build files were copied.</param>
public sealed record ExportResult(bool Ok, IReadOnlyList<string> Problems, int FilesCopied = 0);

/// <summary>
/// Exports a stand-alone game: the running build (without debug symbols, editor data or test files), the campaign
/// in <c>campaign/</c>, and a <c>game.json</c> that tells the exe to go straight to the title with the editor off.
/// Validation errors block the export. No exception escapes: problems come back in the <see cref="ExportResult"/>.
/// </summary>
public static class GameExporter
{
    /// <summary>The manifest's file name, beside the exe.</summary>
    public const string ManifestFile = "game.json";

    /// <summary>The exported campaign's folder, beside the exe.</summary>
    public const string CampaignFolder = "campaign";

    /// <summary>Build-output folders that are never exported (the dev campaigns; the export brings its own).</summary>
    private static readonly string[] _skippedFolders = ["campaigns", CampaignFolder];

    /// <summary>Exports <paramref name="campaign"/> as a game.</summary>
    /// <param name="campaign">The campaign to ship (exported as it is, saved or not).</param>
    /// <param name="buildFolder">The running build's output folder.</param>
    /// <param name="outputFolder">Where the game goes: a new or empty folder, or an earlier export.</param>
    /// <param name="title">The game's title (window title and manifest).</param>
    public static ExportResult Export(Campaign campaign, string buildFolder, string outputFolder, string title)
    {
        List<string> problems = [.. CampaignValidator.Validate(campaign)
            .Where(i => i.Severity == IssueSeverity.Error)
            .Select(i => i.ToString())];
        if (string.IsNullOrWhiteSpace(title))
        {
            problems.Add("The game needs a title.");
        }

        if (problems.Count > 0)
        {
            return new ExportResult(false, problems);
        }

        string source, target;
        try
        {
            source = Path.GetFullPath(buildFolder);
            target = Path.GetFullPath(outputFolder);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return new ExportResult(false, [$"Bad folder: {ex.Message}"]);
        }

        if (IsSameOrInside(target, source) || IsSameOrInside(source, target))
        {
            return new ExportResult(false, ["Choose an output folder outside the build folder."]);
        }

        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any() && !File.Exists(Path.Combine(target, ManifestFile)))
        {
            return new ExportResult(false, ["That folder isn't empty. Choose an empty folder (or an earlier export to replace)."]);
        }

        try
        {
            Directory.CreateDirectory(target);
            int copied = CopyBuild(source, target);

            // The campaign: replace any earlier export's copy wholesale, so deleted levels don't linger.
            string campaignTarget = Path.Combine(target, CampaignFolder);
            if (Directory.Exists(campaignTarget))
            {
                Directory.Delete(campaignTarget, recursive: true);
            }

            IReadOnlyList<LoadError> saveErrors = CampaignStore.Save(campaign, campaignTarget);
            if (saveErrors.Count > 0)
            {
                return new ExportResult(false, [.. saveErrors.Select(e => e.ToString())], copied);
            }

            var manifest = new GameManifest { Title = title.Trim(), CampaignPath = CampaignFolder, EditorEnabled = false };
            File.WriteAllText(Path.Combine(target, ManifestFile), JsonSerializer.Serialize(manifest, CampaignJson.Default.GameManifest));
            NameExeAfter(target, title);
            return new ExportResult(true, [], copied);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ExportResult(false, [$"Couldn't write the game: {ex.Message}"]);
        }
    }

    /// <summary>The engine's exe name in a build.</summary>
    public const string EngineExe = "PolyGunner.exe";

    /// <summary>
    /// The exe an exported game runs from: the game's title ("Brine Run.exe"), or the engine's name if the title has
    /// nothing usable in it.
    /// </summary>
    public static string ExeNameFor(string title)
    {
        string safe = new([.. title.Trim().Where(c => !Path.GetInvalidFileNameChars().Contains(c))]);
        return safe.Trim().Trim('.').Length > 0 ? safe.Trim().Trim('.') + ".exe" : EngineExe;
    }

    /// <summary>
    /// Renames the copied engine exe after the game. The .NET launcher finds <c>PolyGunner.dll</c> by the name built
    /// into it, so the exe can be called anything.
    /// </summary>
    private static void NameExeAfter(string target, string title)
    {
        string engine = Path.Combine(target, EngineExe);
        string named = Path.Combine(target, ExeNameFor(title));
        if (!File.Exists(engine) || string.Equals(engine, named, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        File.Move(engine, named, overwrite: true);
    }

    /// <summary>
    /// Reads <c>game.json</c> from <paramref name="folder"/>: null if there isn't one or it can't be read (a dev build).
    /// </summary>
    public static GameManifest? ReadManifest(string folder)
    {
        string path = Path.Combine(folder, ManifestFile);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), CampaignJson.Default.GameManifest);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>True for build files a player doesn't need.</summary>
    public static bool IsSkipped(string relativePath)
    {
        string normalised = relativePath.Replace('\\', '/');
        string name = Path.GetFileName(normalised);
        string? firstFolder = normalised.Contains('/') ? normalised[..normalised.IndexOf('/')] : null;

        return (firstFolder is not null && _skippedFolders.Contains(firstFolder, StringComparer.OrdinalIgnoreCase)) ||
               name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) ||
               name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
               name.EndsWith(".runtimeconfig.dev.json", StringComparison.OrdinalIgnoreCase) ||
               name.Equals(ManifestFile, StringComparison.OrdinalIgnoreCase) ||
               name.Equals("crash.log", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("imgui.ini", StringComparison.OrdinalIgnoreCase) ||
               name.Contains(".Tests", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("xunit", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("testhost", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("Microsoft.TestPlatform", StringComparison.OrdinalIgnoreCase);
    }

    private static int CopyBuild(string source, string target)
    {
        int copied = 0;
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            if (IsSkipped(relative))
            {
                continue;
            }

            string destination = Path.Combine(target, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
            copied++;
        }

        return copied;
    }

    private static bool IsSameOrInside(string path, string folder)
    {
        string a = Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar;
        string b = Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar;
        return a.StartsWith(b, StringComparison.OrdinalIgnoreCase);
    }
}
