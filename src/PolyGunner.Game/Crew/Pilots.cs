using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Data;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Meshes;

namespace PolyGunner.Game.Crew;

/// <summary>
/// A pilot, by the id campaign files use ("Grizz", "Sable"...). The built-in pilots have static members;
/// <see cref="Roster"/> holds their profiles.
/// </summary>
/// <param name="Value">The id, case-sensitive.</param>
public readonly record struct PilotId(string Value)
{
    /// <summary>Old brown bear with a greying muzzle, a scar and a broken tooth. Reckless, ruthless, superb pilot. The default lead.</summary>
    public static readonly PilotId Grizz = new("Grizz");

    /// <summary>Grey goose in a blue headscarf. Cautious, motherly; forgiving of a stolen kill, very grateful for a save.</summary>
    public static readonly PilotId Lizzie = new("Lizzie");

    /// <summary>Grey raccoon with a black mask. The brains: analytical, snide about stolen kills, thankful for a save.</summary>
    public static readonly PilotId Pedro = new("Pedro");

    /// <summary>Shaggy ginger highland bull. Arrogant, blunt, takes no orders; hates kill-stealing, insists she "had it" when saved.</summary>
    public static readonly PilotId Maive = new("Maive");

    /// <summary>Grey-gold lynx. Alternate squad lead: calm, decisive, quietly funny; trusts the squad, takes the blame.</summary>
    public static readonly PilotId Sable = new("Sable");

    /// <summary>Dark-brown otter in red goggles. Hotshot ace: cocky, keeps score out loud, secretly loyal.</summary>
    public static readonly PilotId Rook = new("Rook");

    /// <summary>Badger veteran who founded the squad. Steady mentor with tactical advice; dry and patient.</summary>
    public static readonly PilotId Brock = new("Brock");

    /// <summary>Beaver mechanic who builds the ships. Nervous flyer, brilliant with gadgets, chatters about damage.</summary>
    public static readonly PilotId Rivet = new("Rivet");

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>Everything about a pilot that isn't flight data: who they are, how they sound, look and paint their ship.</summary>
/// <param name="Id">Who.</param>
/// <param name="Name">Name shown on the comms window (capitals).</param>
/// <param name="Species">Species and look, for the editor.</param>
/// <param name="Personality">A one-line personality summary, for the editor.</param>
/// <param name="Voice">Garble-voice syllable sound.</param>
/// <param name="CharactersPerSecond">Typewriter speed.</param>
/// <param name="CharactersPerSyllable">One voice syllable every this many letters.</param>
/// <param name="PitchLow">Lowest syllable pitch (playback rate).</param>
/// <param name="PitchHigh">Highest syllable pitch.</param>
/// <param name="Livery">Ship paint.</param>
/// <param name="Portrait">16×16 comms face.</param>
/// <param name="MarkerColour">Colour of their HUD marker.</param>
public sealed record PilotProfile(
    PilotId Id,
    string Name,
    string Species,
    string Personality,
    Sfx Voice,
    float CharactersPerSecond,
    int CharactersPerSyllable,
    float PitchLow,
    float PitchHigh,
    ShipMeshes.Livery Livery,
    Portrait Portrait,
    Vector4 MarkerColour)
{
    /// <summary>The name as it reads in a sentence ("Grizz").</summary>
    public string SpokenName => Id.Value;
}

/// <summary>The built-in pilots.</summary>
public static class Roster
{
    private static readonly Dictionary<PilotId, PilotProfile> _profiles = new PilotProfile[]
    {
        new(PilotId.Grizz, "GRIZZ", "Old brown bear, greying muzzle, broken tooth", "Reckless, ruthless, superb pilot.",
            Sfx.VoiceGrizz, 26f, 2, 0.85f, 1.05f, ShipMeshes.PlayerLivery, Portraits.Grizz, new Vector4(0.85f, 0.88f, 0.95f, 1f)),
        new(PilotId.Lizzie, "LIZZIE", "Grey goose in a blue headscarf", "Cautious and motherly; very grateful for a save.",
            Sfx.VoiceLizzie, 34f, 2, 0.9f, 1.3f, ShipMeshes.LizzieLivery, Portraits.Lizzie, new Vector4(0.4f, 0.95f, 0.45f, 1f)),
        new(PilotId.Pedro, "PEDRO", "Grey raccoon with a black mask", "The brains: analytical, snide about stolen kills.",
            Sfx.VoicePedro, 24f, 2, 0.85f, 1.15f, ShipMeshes.PedroLivery, Portraits.Pedro, new Vector4(1f, 0.65f, 0.7f, 1f)),
        new(PilotId.Maive, "MAIVE", "Shaggy ginger highland bull with a nose ring", "Arrogant and blunt; takes no orders, always 'had it'.",
            Sfx.VoiceMaive, 30f, 3, 0.8f, 1.4f, ShipMeshes.MaiveLivery, Portraits.Maive, new Vector4(1f, 0.65f, 0.3f, 1f)),
        new(PilotId.Sable, "SABLE", "Grey-gold lynx, black ear tufts, navy jacket", "Alternate lead: calm, decisive, quietly funny.",
            Sfx.VoiceSable, 28f, 2, 0.9f, 1.1f, ShipMeshes.SableLivery, Portraits.Sable, new Vector4(1f, 0.85f, 0.35f, 1f)),
        new(PilotId.Rook, "ROOK", "Dark-brown otter, white chin, red goggles", "Hotshot ace: cocky, keeps score, secretly loyal.",
            Sfx.VoiceRook, 36f, 2, 0.95f, 1.35f, ShipMeshes.RookLivery, Portraits.Rook, new Vector4(1f, 0.3f, 0.3f, 1f)),
        new(PilotId.Brock, "BROCK", "Badger with a grizzled muzzle and olive cap", "Veteran founder: steady mentor, dry and patient.",
            Sfx.VoiceBrock, 22f, 3, 0.85f, 1.0f, ShipMeshes.BrockLivery, Portraits.Brock, new Vector4(0.7f, 0.8f, 0.45f, 1f)),
        new(PilotId.Rivet, "RIVET", "Beaver in welding goggles and an orange jumpsuit", "Mechanic: nervous flyer, gadget genius.",
            Sfx.VoiceRivet, 38f, 2, 0.95f, 1.45f, ShipMeshes.RivetLivery, Portraits.Rivet, new Vector4(0.3f, 0.9f, 0.85f, 1f)),
    }.ToDictionary(p => p.Id);

    /// <summary>Every built-in pilot, in roster order.</summary>
    public static IReadOnlyList<PilotId> All { get; } =
        [PilotId.Grizz, PilotId.Lizzie, PilotId.Pedro, PilotId.Maive, PilotId.Sable, PilotId.Rook, PilotId.Brock, PilotId.Rivet];

    /// <summary>
    /// Profile for a pilot, including the rival aces (<see cref="EnemyAces"/>); an unknown id gets the lead's profile
    /// under its own name rather than throwing.
    /// </summary>
    public static PilotProfile Profile(PilotId pilot)
    {
        if (_profiles.TryGetValue(pilot, out PilotProfile? profile))
        {
            return profile;
        }

        if (EnemyAces.TryProfile(pilot, out PilotProfile? ace))
        {
            return ace;
        }

        return BossPilots.TryProfile(pilot, out PilotProfile? boss)
            ? boss
            : _profiles[PilotId.Grizz] with { Id = pilot, Name = pilot.ToString().ToUpperInvariant() };
    }

    /// <summary>True if <paramref name="pilotId"/> names a built-in pilot.</summary>
    public static bool IsKnown(string? pilotId) => TryParse(pilotId, out _);

    /// <summary>Looks up a pilot by id (case-sensitive, as stored in campaign files).</summary>
    public static bool TryParse(string? pilotId, out PilotId pilot)
    {
        // Campaigns saved before the lead was renamed still name him "Wolf".
        pilot = pilotId is null ? default : new PilotId(pilotId == "Wolf" ? "Grizz" : pilotId);
        return pilotId is not null && _profiles.ContainsKey(pilot);
    }
}

/// <summary>Who is flying this run: the player's pilot, three wingmates and the ship class they all fly.</summary>
/// <param name="Lead">The player's pilot.</param>
/// <param name="Wingmates">Three wingmates, in slot order.</param>
/// <param name="ShipClass">The class the whole squad flies.</param>
public sealed record SquadSetup(PilotId Lead, IReadOnlyList<PilotId> Wingmates, ShipClass ShipClass = ShipClass.Interceptor)
{
    /// <summary>Grizz leading Lizzie, Pedro and Maive in Interceptors.</summary>
    public static SquadSetup Default { get; } = new(PilotId.Grizz, [PilotId.Lizzie, PilotId.Pedro, PilotId.Maive]);

    /// <summary>
    /// The squad slots a level can write a crew event for, so it suits whoever the player put together: "Lead", then
    /// "Wingmate 1" to "Wingmate 3". Saved in level files as these strings.
    /// </summary>
    public static IReadOnlyList<PilotId> Slots { get; } = [new("Lead"), new("Wingmate 1"), new("Wingmate 2"), new("Wingmate 3")];

    /// <summary>The lead's slot.</summary>
    public static PilotId LeadSlot => Slots[0];

    /// <summary>Wingmate <paramref name="index"/>'s slot (0 to 2).</summary>
    public static PilotId WingmateSlot(int index) => Slots[index + 1];

    /// <summary>True if <paramref name="who"/> names a squad slot rather than a pilot.</summary>
    public static bool IsSlot(PilotId who) => Slots.Contains(who);

    /// <summary>The pilot flying <paramref name="who"/>'s slot in this squad, or <paramref name="who"/> itself if it names a pilot.</summary>
    public PilotId Resolve(PilotId who)
    {
        int slot = Slots.ToList().IndexOf(who);
        return slot switch
        {
            0 => Lead,
            > 0 when slot - 1 < Wingmates.Count => Wingmates[slot - 1],
            _ => who,
        };
    }

    /// <summary>
    /// The squad a campaign's settings ask for. Unknown or repeated pilots are replaced from the roster so a bad
    /// file still gives a playable squad (the validator reports the problem).
    /// </summary>
    public static SquadSetup From(CampaignSettings settings)
    {
        PilotId lead = Roster.TryParse(settings.LeadPilot, out PilotId l) ? l : PilotId.Grizz;
        var wingmates = new List<PilotId>();
        foreach (string id in settings.Wingmates)
        {
            if (Roster.TryParse(id, out PilotId pilot) && pilot != lead && !wingmates.Contains(pilot) && wingmates.Count < 3)
            {
                wingmates.Add(pilot);
            }
        }

        foreach (PilotId spare in Roster.All)
        {
            if (wingmates.Count >= 3)
            {
                break;
            }

            if (spare != lead && !wingmates.Contains(spare))
            {
                wingmates.Add(spare);
            }
        }

        return new SquadSetup(lead, wingmates, settings.ShipClass);
    }

    /// <summary>True if <paramref name="pilot"/> flies in this squad (lead or wingmate).</summary>
    public bool Contains(PilotId pilot) => pilot == Lead || Wingmates.Contains(pilot);
}
