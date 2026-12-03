using PolyGunner;

// Entry point. Any failure (no GL 3.3, shader error...) is logged to crash.log beside the
// executable rather than vanishing with the console window.
//
// Run and Dispose are guarded separately: if the loop throws, Silk's window refuses to dispose
// ("cannot call Reset inside of the render loop"), and with a plain `using` that second error would
// replace the real one in the log.
int exitCode = 0;
PolyGunnerApp? app = null;

try
{
    app = new PolyGunnerApp();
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
