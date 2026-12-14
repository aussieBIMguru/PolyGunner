using System.IO.Compression;

namespace PolyGunner.Game.Data;

/// <summary>
/// A campaign in one file, for sharing: <c>MyCampaign.pgcampaign</c> is a zip of the campaign folder
/// (<c>campaign.json</c>, <c>galaxy.json</c>, <c>levels/*.json</c>). Packing saves the campaign fresh (so no backups or
/// temporary files go along); unpacking checks the campaign loads before it lands in the campaigns folder. Opening one
/// in the editor imports it; <c>--play</c> plays it straight from the file.
/// </summary>
public static class CampaignPackage
{
    /// <summary>The file extension, with its dot.</summary>
    public const string Extension = ".pgcampaign";

    /// <summary>The biggest package accepted, unpacked (a real campaign is well under a megabyte).</summary>
    public const long MaxUnpackedBytes = 64L * 1024 * 1024;

    /// <summary>Where shared campaigns go by default: <c>Documents\PolyGunner\Shared</c>.</summary>
    public static string SharedFolder() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PolyGunner", "Shared");

    /// <summary>True if <paramref name="path"/> names a campaign package (by its extension).</summary>
    public static bool IsPackage(string? path) =>
        path is not null && path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>A file name made from a campaign title: "My Campaign" gives "My Campaign.pgcampaign".</summary>
    public static string FileNameFor(string title)
    {
        string safe = new([.. title.Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)]);
        return (safe.Length > 0 ? safe : "Campaign") + Extension;
    }

    /// <summary>Writes <paramref name="campaign"/> to <paramref name="file"/> (replacing it). Empty on success.</summary>
    public static IReadOnlyList<LoadError> Pack(Campaign campaign, string file)
    {
        string staging = Path.Combine(Path.GetTempPath(), "PolyGunner-pack-" + Guid.NewGuid().ToString("N"));
        try
        {
            IReadOnlyList<LoadError> errors = CampaignStore.Save(campaign, staging);
            if (errors.Count > 0)
            {
                return errors;
            }

            foreach (string leftover in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories)
                         .Where(f => f.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)))
            {
                File.Delete(leftover);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            string temporary = file + ".tmp";
            File.Delete(temporary);
            ZipFile.CreateFromDirectory(staging, temporary, CompressionLevel.Optimal, includeBaseDirectory: false);
            File.Move(temporary, file, overwrite: true);
            return [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return [new LoadError(file, string.Empty, $"Couldn't write the package: {ex.Message}")];
        }
        finally
        {
            TryDelete(staging);
        }
    }

    /// <summary>
    /// Unpacks <paramref name="file"/> into a new folder under <paramref name="campaignsRoot"/>, named after the
    /// campaign's title (with " (2)" and so on if that's taken), and returns the folder. Nothing is left behind if the
    /// package is damaged or its campaign won't load.
    /// </summary>
    public static Result<string, LoadError> Import(string file, string campaignsRoot)
    {
        Result<Unpacked, LoadError> unpacked = Unpack(file);
        if (!unpacked.IsOk)
        {
            return Result<string, LoadError>.Fail(unpacked.Errors);
        }

        (string staging, Campaign campaign) = unpacked.Value!;
        try
        {
            string name = Path.GetFileNameWithoutExtension(FileNameFor(campaign.Info.Title));
            string target = Path.Combine(campaignsRoot, name);
            for (int n = 2; Directory.Exists(target); n++)
            {
                target = Path.Combine(campaignsRoot, $"{name} ({n})");
            }

            Directory.CreateDirectory(campaignsRoot);
            Directory.Move(staging, target);
            return Result<string, LoadError>.Ok(target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A move across drives fails: copy instead.
            try
            {
                string target = Path.Combine(campaignsRoot, Path.GetFileNameWithoutExtension(FileNameFor(campaign.Info.Title)) + " " + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                IReadOnlyList<LoadError> errors = CampaignStore.Save(campaign, target);
                return errors.Count == 0 ? Result<string, LoadError>.Ok(target) : Result<string, LoadError>.Fail(errors);
            }
            catch (Exception inner) when (inner is IOException or UnauthorizedAccessException)
            {
                return Result<string, LoadError>.Fail([new LoadError(file, string.Empty, $"Couldn't import: {ex.Message}")]);
            }
        }
        finally
        {
            TryDelete(staging);
        }
    }

    /// <summary>Loads the campaign in <paramref name="file"/> without keeping it (to play it straight from the package).</summary>
    public static Result<Campaign, LoadError> Load(string file)
    {
        Result<Unpacked, LoadError> unpacked = Unpack(file);
        if (!unpacked.IsOk)
        {
            return Result<Campaign, LoadError>.Fail(unpacked.Errors);
        }

        TryDelete(unpacked.Value!.Folder);
        return Result<Campaign, LoadError>.Ok(unpacked.Value.Campaign);
    }

    private static Result<Unpacked, LoadError> Unpack(string file)
    {
        string staging = Path.Combine(Path.GetTempPath(), "PolyGunner-unpack-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (ZipArchive zip = ZipFile.OpenRead(file))
            {
                long total = zip.Entries.Sum(e => e.Length);
                if (total > MaxUnpackedBytes)
                {
                    return Result<Unpacked, LoadError>.Fail([new LoadError(file, string.Empty, "That package is far too big to be a campaign.")]);
                }

                // ExtractToDirectory refuses entries that would land outside the folder.
                zip.ExtractToDirectory(staging);
            }

            Result<Campaign, LoadError> loaded = CampaignStore.Load(staging);
            if (!loaded.IsOk)
            {
                TryDelete(staging);
                return Result<Unpacked, LoadError>.Fail(loaded.Errors);
            }

            return Result<Unpacked, LoadError>.Ok(new Unpacked(staging, loaded.Value!));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            TryDelete(staging);
            return Result<Unpacked, LoadError>.Fail([new LoadError(file, string.Empty, $"Couldn't read the package: {ex.Message}")]);
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A temp folder left behind is harmless.
        }
    }

    /// <summary>A package unpacked into a temporary folder, and the campaign in it.</summary>
    private sealed record Unpacked(string Folder, Campaign Campaign);
}
