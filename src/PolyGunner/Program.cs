using System.Globalization;
using PolyGunner;
using PolyGunner.Editor;
using PolyGunner.Game.Data;
using PolyGunner.Game.Editing;
using PolyGunner.Game.Flow;

// Entry point. Any failure (no GL 3.3, shader error...) is logged to crash.log beside the
// executable rather than vanishing with the console window.
//
// Launch modes:
//   (no arguments)                          open the editor on the last campaign, or campaigns/Default
//   --play [folder]                         play a campaign from the title screen
//   --level <folder> <levelId> [--at <d>]   play one level on a loop, optionally from rail distance d
//   --write-default-campaign <folder>       tooling: regenerate the shipped campaign from the code builders
//
// Run and Dispose are guarded separately: if the loop throws, Silk's window refuses to dispose
// ("cannot call Reset inside of the render loop"), and with a plain `using` that second error would
// replace the real one in the log.
int exitCode = 0;
PolyGunnerApp? app = null;

if (args.Length >= 2 && args[0] == "--write-default-campaign")
{
    IReadOnlyList<LoadError> saveErrors = CampaignStore.Save(DefaultCampaign.Create(), Path.GetFullPath(args[1]));
    foreach (LoadError error in saveErrors)
    {
        Console.Error.WriteLine(error);
    }

    Console.WriteLine(saveErrors.Count == 0 ? $"Default campaign written to {Path.GetFullPath(args[1])}" : "Failed.");
    return saveErrors.Count == 0 ? 0 : 1;
}

LaunchOptions launch = LaunchOptions.Parse(args);
string campaignFolder = launch.Editor ? EditorFolder() : launch.CampaignFolder is null ? CampaignLocator.DefaultCampaignFolder() : CampaignLocator.Resolve(launch.CampaignFolder);
Campaign campaign = LoadCampaign(campaignFolder);

try
{
    app = new PolyGunnerApp(audio => launch.Editor
        ? new EditorScene(new EditorDocument(campaign, campaignFolder), audio)
        : launch.LevelId is { } levelId
            ? GameFlow.ForLevel(campaign, levelId, audio, launch.StartDistance)
            : GameFlow.ForCampaign(campaign, audio));
    app.Run();
}
catch (Exception ex)
{
    Report("PolyGunner crashed", ex);
    exitCode = 1;
}

try
{
    app?.Dispose();
}
catch (Exception ex)
{
    // Only worth reporting if the run itself was clean; otherwise it's a side effect of the crash.
    if (exitCode == 0)
    {
        Report("PolyGunner failed to shut down cleanly", ex);
        exitCode = 1;
    }
}

return exitCode;

// The editor opens the campaign it last saved or opened, if that's still there; otherwise campaigns/Default.
static string EditorFolder()
{
    string? last = EditorPreferencesStore.Load().LastCampaign;
    return last is not null && File.Exists(Path.Combine(last, "campaign.json")) ? last : CampaignLocator.DefaultCampaignFolder();
}

static Campaign LoadCampaign(string folder)
{
    Result<Campaign, LoadError> loaded = CampaignStore.Load(folder);
    if (loaded.IsOk)
    {
        Console.WriteLine($"Campaign: {folder}");
        return loaded.Value!;
    }

    Console.Error.WriteLine($"Couldn't load {folder}; using the built-in default campaign.");
    foreach (LoadError error in loaded.Errors)
    {
        Console.Error.WriteLine($"  {error}");
    }

    return DefaultCampaign.Create();
}

static void Report(string title, Exception ex)
{
    string logPath = Path.Combine(AppContext.BaseDirectory, "crash.log");
    string report = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {title}\n{ex}\n";

    try
    {
        File.AppendAllText(logPath, report);
    }
    catch (IOException)
    {
        // Nowhere to write; the console output below is all we can do.
    }

    Console.Error.WriteLine(report);
    Console.Error.WriteLine($"Details written to {logPath}");
}

/// <summary>What the command line asked for.</summary>
internal sealed record LaunchOptions(string? CampaignFolder, string? LevelId, float StartDistance, bool Editor = false)
{
    /// <summary>Reads the launch mode; no arguments (or anything unrecognised) opens the editor.</summary>
    public static LaunchOptions Parse(string[] args)
    {
        if (args.Length >= 1 && args[0] == "--play")
        {
            return new LaunchOptions(args.Length >= 2 ? args[1] : null, null, 0f);
        }

        if (args.Length >= 3 && args[0] == "--level")
        {
            float at = 0f;
            int atIndex = Array.IndexOf(args, "--at");
            if (atIndex >= 0 && atIndex + 1 < args.Length)
            {
                _ = float.TryParse(args[atIndex + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out at);
            }

            return new LaunchOptions(args[1], args[2], MathF.Max(0f, at));
        }

        return new LaunchOptions(null, null, 0f, Editor: true);
    }
}
