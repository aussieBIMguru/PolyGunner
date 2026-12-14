using System.Numerics;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Data;
using PolyGunner.Game.Hud;

namespace PolyGunner.Game.Crew;

/// <summary>Someone who speaks in briefings: a commander or a pilot, with how they look and sound.</summary>
/// <param name="Id">The id briefing files use ("Hale", "Kragg", a pilot id).</param>
/// <param name="Name">Name shown under the portrait (capitals).</param>
/// <param name="Voice">Garble-voice syllable sound.</param>
/// <param name="CharactersPerSecond">Typewriter speed.</param>
/// <param name="CharactersPerSyllable">One voice syllable every this many letters.</param>
/// <param name="PitchLow">Lowest syllable pitch.</param>
/// <param name="PitchHigh">Highest syllable pitch.</param>
/// <param name="Portrait">Face (32×32 for commanders, 16×16 for pilots).</param>
/// <param name="Colour">Frame and name colour.</param>
/// <param name="IsCommander">True for Hale and Kragg.</param>
public sealed record BriefingSpeaker(
    string Id,
    string Name,
    Sfx Voice,
    float CharactersPerSecond,
    int CharactersPerSyllable,
    float PitchLow,
    float PitchHigh,
    Portrait Portrait,
    Vector4 Colour,
    bool IsCommander)
{
    /// <summary>
    /// Who <paramref name="speaker"/> is: a commander, <see cref="BriefingLine.LeadSpeaker"/> (the campaign's lead),
    /// or a pilot (an unknown id borrows the lead pilot's look under its own name).
    /// </summary>
    public static BriefingSpeaker Resolve(string speaker, CampaignSettings settings)
    {
        if (Commanders.TryGet(speaker, out BriefingSpeaker? commander))
        {
            return commander;
        }

        string pilotId = speaker == BriefingLine.LeadSpeaker ? settings.LeadPilot : speaker;
        PilotProfile p = Roster.Profile(new PilotId(pilotId));
        return new BriefingSpeaker(pilotId, p.Name, p.Voice, p.CharactersPerSecond, p.CharactersPerSyllable, p.PitchLow, p.PitchHigh,
            p.Portrait, p.MarkerColour, false);
    }
}

/// <summary>The built-in commanders who brief (and threaten) the squad.</summary>
public static class Commanders
{
    /// <summary>Admiral Hale: an old walrus, the squad's commander. Gruff and warm; briefs the mission.</summary>
    public static BriefingSpeaker Hale { get; } = new("Hale", "ADMIRAL HALE", Sfx.VoiceHale, 24f, 3, 0.85f, 1.1f,
        Portraits.Hale, new Vector4(1f, 0.82f, 0.35f, 1f), true);

    /// <summary>Warlord Kragg: a cybernetic komodo dragon, the villain. Breaks in with taunts and threats.</summary>
    public static BriefingSpeaker Kragg { get; } = new("Kragg", "WARLORD KRAGG", Sfx.VoiceKragg, 20f, 3, 0.8f, 1.05f,
        Portraits.Kragg, new Vector4(1f, 0.3f, 0.3f, 1f), true);

    /// <summary>Both commanders.</summary>
    public static IReadOnlyList<BriefingSpeaker> All { get; } = [Hale, Kragg];

    /// <summary>Finds a commander by id.</summary>
    public static bool TryGet(string id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out BriefingSpeaker? commander)
    {
        commander = All.FirstOrDefault(c => c.Id == id);
        return commander is not null;
    }
}
