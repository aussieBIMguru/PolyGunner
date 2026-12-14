using System.IO.Compression;
using PolyGunner.Game.Data;

namespace PolyGunner.Tests.Data;

public sealed class CampaignPackageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "PolyGunnerPackageTests", Guid.NewGuid().ToString("N"));

    private string Campaigns => Path.Combine(_root, "campaigns");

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
    public void PackThenLoad_GivesBackTheSameCampaign()
    {
        Campaign campaign = DefaultCampaign.Create();
        string file = Path.Combine(_root, "Default.pgcampaign");

        Assert.Empty(CampaignPackage.Pack(campaign, file));
        Result<Campaign, LoadError> loaded = CampaignPackage.Load(file);

        Assert.True(loaded.IsOk, string.Join("; ", loaded.Errors));
        Assert.Equal(campaign.Info.Title, loaded.Value!.Info.Title);
        Assert.Equal(campaign.Levels.Count, loaded.Value.Levels.Count);
        Assert.Equal(campaign.Info.Epilogue, loaded.Value.Info.Epilogue);
    }

    [Fact]
    public void Pack_HoldsOnlyTheCampaignFiles()
    {
        string file = Path.Combine(_root, "Default.pgcampaign");
        CampaignPackage.Pack(DefaultCampaign.Create(), file);

        using ZipArchive zip = ZipFile.OpenRead(file);
        Assert.Contains(zip.Entries, e => e.FullName == "campaign.json");
        Assert.All(zip.Entries, e => Assert.EndsWith(".json", e.FullName, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Import_UnpacksIntoAFolderNamedAfterTheTitle_AndNeverOverwrites()
    {
        Campaign campaign = DefaultCampaign.Create();
        string file = Path.Combine(_root, "shared.pgcampaign");
        CampaignPackage.Pack(campaign, file);

        Result<string, LoadError> first = CampaignPackage.Import(file, Campaigns);
        Result<string, LoadError> second = CampaignPackage.Import(file, Campaigns);

        Assert.True(first.IsOk, string.Join("; ", first.Errors));
        Assert.True(second.IsOk, string.Join("; ", second.Errors));
        Assert.Equal(Path.Combine(Campaigns, Path.GetFileNameWithoutExtension(CampaignPackage.FileNameFor(campaign.Info.Title))), first.Value);
        Assert.NotEqual(first.Value, second.Value);
        Assert.True(CampaignStore.Load(first.Value!).IsOk);
        Assert.True(CampaignStore.Load(second.Value!).IsOk);
    }

    [Fact]
    public void Import_RefusesAFileThatIsNotACampaign_AndLeavesNothingBehind()
    {
        Directory.CreateDirectory(_root);
        string junk = Path.Combine(_root, "junk.pgcampaign");
        File.WriteAllText(junk, "not a zip");

        string emptyZip = Path.Combine(_root, "empty.pgcampaign");
        using (ZipArchive zip = ZipFile.Open(emptyZip, ZipArchiveMode.Create))
        {
            zip.CreateEntry("readme.txt");
        }

        Assert.False(CampaignPackage.Import(junk, Campaigns).IsOk);
        Assert.False(CampaignPackage.Import(emptyZip, Campaigns).IsOk);
        Assert.False(Directory.Exists(Campaigns) && Directory.EnumerateFileSystemEntries(Campaigns).Any());
    }

    [Theory]
    [InlineData("My Campaign", "My Campaign.pgcampaign")]
    [InlineData("What? Now", "What_ Now.pgcampaign")]
    [InlineData("   ", "Campaign.pgcampaign")]
    public void FileNameFor_MakesASafeFileName(string title, string expected) =>
        Assert.Equal(expected, CampaignPackage.FileNameFor(title));

    [Fact]
    public void IsPackage_GoesByTheExtension()
    {
        Assert.True(CampaignPackage.IsPackage(@"C:\x\Brine Run.PGCAMPAIGN"));
        Assert.False(CampaignPackage.IsPackage(@"C:\x\campaign.json"));
        Assert.False(CampaignPackage.IsPackage(null));
    }
}
