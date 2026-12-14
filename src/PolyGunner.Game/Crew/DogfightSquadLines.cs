namespace PolyGunner.Game.Crew;

/// <summary>Squad moments that only happen in a dogfight (the rest reuse <see cref="CrewCue"/>).</summary>
public enum SquadDogfightCue
{
    /// <summary>The last rival ace is down: the lead calls it.</summary>
    Victory,
}

/// <summary>
/// The squad's dogfight-only lines, for every built-in pilot (any of them can lead). Spoken by the lead, so they never
/// use the <c>{lead}</c> token. Keep lines to <see cref="CrewLines.MaxLength"/> characters.
/// </summary>
public static class DogfightSquadLines
{
    private static readonly Dictionary<(PilotId, SquadDogfightCue), string[]> _lines = new()
    {
        [(PilotId.Grizz, SquadDogfightCue.Victory)] = ["Fang Squadron's done. Good hunting, all wings.", "That's the last of them. Form up, we're going home."],
        [(PilotId.Lizzie, SquadDogfightCue.Victory)] = ["That's all of them! Oh, well done, everyone!", "Fangs down. Let's go home, my dears."],
        [(PilotId.Pedro, SquadDogfightCue.Victory)] = ["All hostiles eliminated. As calculated.", "Enemy squad down. Statistically impressive."],
        [(PilotId.Maive, SquadDogfightCue.Victory)] = ["Ha! Every last one! Told you we'd win!", "That's how it's done! Ooh-ooh!"],
        [(PilotId.Sable, SquadDogfightCue.Victory)] = ["All four down. Nicely done, everyone.", "That's the Fangs grounded. Form up."],
        [(PilotId.Rook, SquadDogfightCue.Victory)] = ["Scoreboard says we win! Fangs down!", "All of them! Did someone count my kills?"],
        [(PilotId.Brock, SquadDogfightCue.Victory)] = ["That's the lot. Steady work, all of you.", "Enemy squad's finished. Bring it home."],
        [(PilotId.Rivet, SquadDogfightCue.Victory)] = ["We did it! And nothing fell off! Mostly!", "All four! I need to check every ship now."],
    };

    /// <summary>Every (pilot, cue) pair that has lines.</summary>
    public static IEnumerable<(PilotId Pilot, SquadDogfightCue Cue)> Keys => _lines.Keys;

    /// <summary>All the variants for a pilot and cue (empty if none).</summary>
    public static IReadOnlyList<string> Variants(PilotId pilot, SquadDogfightCue cue) =>
        _lines.TryGetValue((pilot, cue), out string[]? lines) ? lines : [];

    /// <summary>A random variant, or null if the pilot has none.</summary>
    public static string? Pick(PilotId pilot, SquadDogfightCue cue, Random random)
    {
        IReadOnlyList<string> lines = Variants(pilot, cue);
        return lines.Count == 0 ? null : lines[random.Next(lines.Count)];
    }
}
