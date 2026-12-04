namespace PolyGunner.Game.Data;

/// <summary>
/// Finds campaign folders. In a development checkout the repo's own <c>campaigns/</c> folder is used (so the editor
/// saves into source control rather than into <c>bin/</c>); otherwise the one beside the exe.
/// </summary>
public static class CampaignLocator
{
    /// <summary>Name of the folder that holds campaigns.</summary>
    public const string CampaignsFolderName = "campaigns";

    /// <summary>The folder that holds campaign folders.</summary>
    public static string CampaignsRoot()
    {
        // Walk up from the exe looking for the solution: that's a dev checkout.
        string? directory = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && directory is not null; i++)
        {
            string candidate = Path.Combine(directory, CampaignsFolderName);
            if (File.Exists(Path.Combine(directory, "PolyGunner.sln")) && Directory.Exists(candidate))
            {
                return candidate;
            }

            directory = Path.GetDirectoryName(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }

        return Path.Combine(AppContext.BaseDirectory, CampaignsFolderName);
    }

    /// <summary>The shipped default campaign's folder.</summary>
    public static string DefaultCampaignFolder() => Path.Combine(CampaignsRoot(), "Default");

    /// <summary>Resolves a folder given on the command line: absolute, relative to the working directory, or a campaign name.</summary>
    public static string Resolve(string folderOrName)
    {
        if (Path.IsPathRooted(folderOrName))
        {
            return folderOrName;
        }

        string relative = Path.GetFullPath(folderOrName);
        if (Directory.Exists(relative))
        {
            return relative;
        }

        return Path.Combine(CampaignsRoot(), folderOrName);
    }
}
