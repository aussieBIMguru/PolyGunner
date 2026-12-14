using PolyGunner.Game.Data;

namespace PolyGunner.Tests.Data;

public sealed class ExportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "PolyGunnerExportTests", Guid.NewGuid().ToString("N"));

    public ExportTests()
    {
        string build = Build;
        Directory.CreateDirectory(Path.Combine(build, "runtimes", "win-x64"));
        Directory.CreateDirectory(Path.Combine(build, "campaigns", "Default"));
        File.WriteAllText(Path.Combine(build, "PolyGunner.exe"), "exe");
        File.WriteAllText(Path.Combine(build, "PolyGunner.dll"), "dll");
        File.WriteAllText(Path.Combine(build, "PolyGunner.pdb"), "symbols");
        File.WriteAllText(Path.Combine(build, "crash.log"), "old crash");
        File.WriteAllText(Path.Combine(build, "runtimes", "win-x64", "native.dll"), "native");
        File.WriteAllText(Path.Combine(build, "campaigns", "Default", "campaign.json"), "{}");
    }

    private string Build => Path.Combine(_root, "build");

    private string Output => Path.Combine(_root, "out");

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // Best effort.
        }
    }

    [Fact]
    public void Export_CopiesTheBuild_WithoutSymbolsLogsOrDevCampaigns()
    {
        ExportResult result = GameExporter.Export(DefaultCampaign.Create(), Build, Output, "Star Run");

        Assert.True(result.Ok, string.Join("; ", result.Problems));
        Assert.True(File.Exists(Path.Combine(Output, "Star Run.exe")));
        Assert.False(File.Exists(Path.Combine(Output, "PolyGunner.exe")));
        Assert.True(File.Exists(Path.Combine(Output, "runtimes", "win-x64", "native.dll")));
        Assert.False(File.Exists(Path.Combine(Output, "PolyGunner.pdb")));
        Assert.False(File.Exists(Path.Combine(Output, "crash.log")));
        Assert.False(Directory.Exists(Path.Combine(Output, "campaigns")));
        Assert.Equal(3, result.FilesCopied);
    }

    [Fact]
    public void Export_WritesTheCampaignAndAPlayOnlyManifest()
    {
        Campaign campaign = DefaultCampaign.Create();
        GameExporter.Export(campaign, Build, Output, "  Star Run ");

        GameManifest? manifest = GameExporter.ReadManifest(Output);
        Assert.NotNull(manifest);
        Assert.Equal("Star Run", manifest.Title);
        Assert.Equal("campaign", manifest.CampaignPath);
        Assert.False(manifest.EditorEnabled);

        Result<Campaign, LoadError> loaded = CampaignStore.Load(Path.Combine(Output, manifest.CampaignPath));
        Assert.True(loaded.IsOk);
        Assert.Equal(campaign.Levels.Keys, loaded.Value!.Levels.Keys);
    }

    [Fact]
    public void ValidationErrors_BlockTheExport()
    {
        Campaign campaign = DefaultCampaign.Create();
        campaign.Info.StartNodeId = "nowhere";

        ExportResult result = GameExporter.Export(campaign, Build, Output, "Broken");

        Assert.False(result.Ok);
        Assert.NotEmpty(result.Problems);
        Assert.False(Directory.Exists(Output));
    }

    [Fact]
    public void AFolderWithOtherThingsInIt_IsRefused_ButAnEarlierExportIsReplaced()
    {
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "homework.txt"), "keep me");
        Assert.False(GameExporter.Export(DefaultCampaign.Create(), Build, Output, "Game").Ok);
        Assert.True(File.Exists(Path.Combine(Output, "homework.txt")));

        string second = Path.Combine(_root, "second");
        Assert.True(GameExporter.Export(DefaultCampaign.Create(), Build, second, "Game").Ok);
        Campaign smaller = DefaultCampaign.Create();
        smaller.Levels.Remove(DefaultCampaign.CinderReachId);
        smaller.Galaxy.Nodes.RemoveAll(n => n.LevelId == DefaultCampaign.CinderReachId);
        smaller.Galaxy.Links.RemoveAll(l => l.FromNodeId == "node-cinder" || l.ToNodeId == "node-cinder");

        Assert.True(GameExporter.Export(smaller, Build, second, "Game").Ok);
        Assert.False(File.Exists(Path.Combine(second, "campaign", "levels", DefaultCampaign.CinderReachId + ".json")));
    }

    [Fact]
    public void ExportingIntoTheBuildFolder_IsRefused()
    {
        Assert.False(GameExporter.Export(DefaultCampaign.Create(), Build, Path.Combine(Build, "export"), "Game").Ok);
    }

    [Fact]
    public void NoManifest_MeansADevBuild()
    {
        Assert.Null(GameExporter.ReadManifest(Build));
    }
    [Theory]
    [InlineData("Star Run", "Star Run.exe")]
    [InlineData("  Brine: The Return? ", "Brine The Return.exe")]
    [InlineData("...", "PolyGunner.exe")]
    [InlineData("", "PolyGunner.exe")]
    public void ExeNameFor_UsesTheTitle_WithoutCharactersWindowsRefuses(string title, string expected) =>
        Assert.Equal(expected, GameExporter.ExeNameFor(title));
}
