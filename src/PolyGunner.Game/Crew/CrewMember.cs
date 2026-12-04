using PolyGunner.Game.Audio;

namespace PolyGunner.Game.Crew;

/// <summary>The squad. Wolf is the player; the other three are wingmates.</summary>
public enum CrewMember
{
    /// <summary>The player: grizzled grey wolf with an eye patch. Reckless, ruthless, superb pilot.</summary>
    Wolf,

    /// <summary>Green and blue chameleon. Cautious, motherly; forgiving of a stolen kill, very grateful for a save.</summary>
    Lizzie,

    /// <summary>Brown and pink boar. The brains: analytical, snide about stolen kills, thankful for a save.</summary>
    Pedro,

    /// <summary>Brown ape. Arrogant, blunt, takes no orders; hates kill-stealing, insists she "had it" when saved.</summary>
    Maive,
}

/// <summary>How a crew member sounds and types on the comms.</summary>
/// <param name="Member">Who.</param>
/// <param name="Name">Name shown on the comms window.</param>
/// <param name="Voice">Garble-voice syllable sound.</param>
/// <param name="CharactersPerSecond">Typewriter speed.</param>
/// <param name="CharactersPerSyllable">One voice syllable every this many letters.</param>
/// <param name="PitchLow">Lowest syllable pitch (playback rate).</param>
/// <param name="PitchHigh">Highest syllable pitch.</param>
public sealed record CrewProfile(
    CrewMember Member,
    string Name,
    Sfx Voice,
    float CharactersPerSecond,
    int CharactersPerSyllable,
    float PitchLow,
    float PitchHigh);

/// <summary>Roster data: profiles and the list of wingmates.</summary>
public static class Roster
{
    private static readonly Dictionary<CrewMember, CrewProfile> _profiles = new()
    {
        [CrewMember.Wolf] = new(CrewMember.Wolf, "WOLF", Sfx.VoiceWolf, 26f, 2, 0.85f, 1.05f),
        [CrewMember.Lizzie] = new(CrewMember.Lizzie, "LIZZIE", Sfx.VoiceLizzie, 34f, 2, 0.9f, 1.3f),
        [CrewMember.Pedro] = new(CrewMember.Pedro, "PEDRO", Sfx.VoicePedro, 24f, 2, 0.85f, 1.15f),
        [CrewMember.Maive] = new(CrewMember.Maive, "MAIVE", Sfx.VoiceMaive, 30f, 3, 0.8f, 1.4f),
    };

    /// <summary>The three wingmates, in roster order.</summary>
    public static IReadOnlyList<CrewMember> Wingmates { get; } = [CrewMember.Lizzie, CrewMember.Pedro, CrewMember.Maive];

    /// <summary>Profile for a crew member.</summary>
    public static CrewProfile Profile(CrewMember member) => _profiles[member];

    /// <summary>True if <paramref name="pilotId"/> names a built-in pilot.</summary>
    public static bool IsKnown(string pilotId) => TryParse(pilotId, out _);

    /// <summary>Looks up a pilot by id (case-sensitive, as stored in campaign files).</summary>
    public static bool TryParse(string? pilotId, out CrewMember member)
    {
        member = default;
        return pilotId is not null && Enum.TryParse(pilotId, ignoreCase: false, out member) && Enum.IsDefined(member);
    }
}
