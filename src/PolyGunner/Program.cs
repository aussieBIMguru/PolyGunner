using PolyGunner;
using PolyGunner.Game.Data;
using PolyGunner.Game.Scenes;

// Entry point. Any failure (no GL 3.3, shader error...) is logged to crash.log beside the
// executable rather than vanishing with the console window.
//
// Run and Dispose are guarded separately: if the loop throws, Silk's window refuses to dispose
// ("cannot call Reset inside of the render loop"), and with a plain `using` that second error would
// replace the real one in the log.
int exitCode = 0;
PolyGunnerApp? app = null;

if (args.Length >= 2 && args[0] == "--write-default-campaign")
{
    // Tooling: regenerate campaigns/Default from the code builders.
    IReadOnlyList<LoadError> saveErrors = CampaignStore.Save(DefaultCampaign.Create(), Path.GetFullPath(args[1]));
    foreach (LoadError error in saveErrors)
    {
        Console.Error.WriteLine(error);
    }

    Console.WriteLine(saveErrors.Count == 0 ? $"Default campaign written to {Path.GetFullPath(args[1])}" : "Failed.");
    return saveErrors.Count == 0 ? 0 : 1;
}

LevelFile level = LoadStartLevel();

try
{
    app = new PolyGunnerApp(audio => new TestRangeScene(level, audio));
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

static LevelFile LoadStartLevel()
{
    string folder = CampaignLocator.DefaultCampaignFolder();
    Result<Campaign, LoadError> loaded = CampaignStore.Load(folder);
    if (loaded.IsOk && loaded.Value!.Levels.TryGetValue(DefaultCampaign.TestRangeId, out LevelFile? level))
    {
        Console.WriteLine($"Campaign: {folder}");
        return level;
    }

    Console.Error.WriteLine($"Couldn't load {folder}; using the built-in test range.");
    foreach (LoadError error in loaded.Errors)
    {
        Console.Error.WriteLine($"  {error}");
    }

    return DefaultCampaign.CreateTestRange();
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
