using System.Text.Json;
using PolyGunner.Game.Data;

namespace PolyGunner.Editor;

/// <summary>The editor's own settings (last campaign), kept in the user's local app data. Never throws.</summary>
internal static class EditorPreferencesStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PolyGunner", "editor.json");

    public static EditorPreferences Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize(File.ReadAllText(FilePath), CampaignJson.Default.EditorPreferences) ?? new EditorPreferences();
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Editor preferences unreadable ({ex.Message}); using defaults.");
        }

        return new EditorPreferences();
    }

    public static void Save(EditorPreferences preferences)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(preferences, CampaignJson.Default.EditorPreferences));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Couldn't save editor preferences: {ex.Message}");
        }
    }
}
