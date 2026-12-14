namespace PolyGunner.Game.Data;

/// <summary>
/// Finds campaign folders.
/// <list type="bullet">
/// <item>In a development checkout the repo's own <c>campaigns/</c> folder is used for everything, so the editor saves
/// into source control rather than into <c>bin/</c>.</item>
/// <item>Otherwise (an installed copy) the campaigns that ship with the game sit read-only beside the exe, and the
/// player's own live in <c>Documents\PolyGunner\Campaigns</c>, which an upgrade or uninstall never touches. The
/// editor works on a copy of the default campaign there.</item>
/// </list>
/// </summary>
public static class CampaignLocator
{
    /// <summary>Name of the folder beside the exe (or in the repo) that holds the shipped campaigns.</summary>
    public const string CampaignsFolderName = "campaigns";

    /// <summary>The default campaign's folder name.</summary>
    public const string DefaultName = "Default";

    /// <summary>The repo's <c>campaigns/</c> folder in a development checkout, or null in an installed copy.</summary>
    public static string? DevCampaignsRoot()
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

        return null;
    }

    /// <summary>The campaigns that came with the game (read-only once installed).</summary>
    public static string ShippedCampaignsRoot() => DevCampaignsRoot() ?? Path.Combine(AppContext.BaseDirectory, CampaignsFolderName);

    /// <summary>Where the player's own campaigns live: <c>Documents\PolyGunner\Campaigns</c>.</summary>
    public static string UserCampaignsRoot() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PolyGunner", "Campaigns");

    /// <summary>The folder the editor saves into and opens from: the repo's in a checkout, else the player's own.</summary>
    public static string CampaignsRoot() => DevCampaignsRoot() ?? UserCampaignsRoot();

    /// <summary>The shipped default campaign's folder (what plays when no campaign is named).</summary>
    public static string DefaultCampaignFolder() => Path.Combine(ShippedCampaignsRoot(), DefaultName);

    /// <summary>
    /// The default campaign as the editor should open it: the shipped folder in a checkout; in an installed copy, the
    /// player's own copy of it (made from the shipped one the first time), so their edits are saved somewhere writable.
    /// </summary>
    public static string EditableDefaultFolder()
    {
        string shipped = DefaultCampaignFolder();
        if (DevCampaignsRoot() is not null)
        {
            return shipped;
        }

        string copy = Path.Combine(UserCampaignsRoot(), DefaultName);
        if (!File.Exists(Path.Combine(copy, "campaign.json")) && Directory.Exists(shipped))
        {
            CopyFolder(shipped, copy);
        }

        return File.Exists(Path.Combine(copy, "campaign.json")) ? copy : shipped;
    }

    /// <summary>
    /// Resolves a folder given on the command line: absolute, relative to the working directory, or a campaign name
    /// (the player's own first, then the shipped ones).
    /// </summary>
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

        string own = Path.Combine(CampaignsRoot(), folderOrName);
        return Directory.Exists(own) ? own : Path.Combine(ShippedCampaignsRoot(), folderOrName);
    }

    private static void CopyFolder(string source, string target)
    {
        try
        {
            foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(source, file);
                if (relative.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) || relative.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string destination = Path.Combine(target, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination, overwrite: false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Can't write to Documents: the editor falls back to the shipped folder (and says so if a save fails).
        }
    }
}
