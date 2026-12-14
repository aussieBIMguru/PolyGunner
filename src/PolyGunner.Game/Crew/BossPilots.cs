using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Data;
using PolyGunner.Game.Enemies;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Meshes;

namespace PolyGunner.Game.Crew;

/// <summary>Moments a boss's pilot talks about.</summary>
public enum BossPilotCue
{
    /// <summary>The fight starts: the pilot announces themselves.</summary>
    Intro,

    /// <summary>Goading the squad now and then.</summary>
    Taunt,

    /// <summary>The boss has just landed a hit on the player.</summary>
    Struck,

    /// <summary>The player has knocked another chunk off the boss.</summary>
    Hurt,

    /// <summary>The boss changes tack (a new phase, a part lost).</summary>
    Phase,

    /// <summary>Beaten: the dying line, as the boss goes up.</summary>
    Defeat,
}

/// <summary>
/// Pilots who fly bosses: their profiles (name, face, voice) and their built-in lines, and which pilot each boss has by
/// default. A level can override the pilot and any of the lines (<see cref="BossPilotData"/>). Like the Fang aces,
/// these pilots aren't on the squad roster, but <see cref="Roster.Profile"/> knows them so the comms window can show
/// them.
/// </summary>
public static class BossPilots
{
    /// <summary>Id that silences a boss that would otherwise have a pilot.</summary>
    public const string None = "none";

    /// <summary>Gorrak: a silverback gorilla, the jungle's brawler, piloting the Silverback.</summary>
    public static readonly PilotId Gorrak = new("Gorrak");

    /// <summary>Warlord Kragg himself, flying his flagship.</summary>
    public static readonly PilotId Kragg = new("Kragg");

    private static readonly Vector4 _hostile = new(1f, 0.32f, 0.28f, 1f);

    private static readonly Dictionary<PilotId, PilotProfile> _profiles = new PilotProfile[]
    {
        new(Gorrak, "GORRAK", "Silverback gorilla with a scarred brow", "Jungle brawler: loud, proud, loves to smash.",
            Sfx.VoiceBrock, 20f, 3, 0.55f, 0.75f, new ShipMeshes.Livery(Palette.Hex(0x6A6A72), Palette.Hex(0x3A3A40), Palette.Hex(0xC02828)),
            BossPortraits.Gorrak, _hostile),
        new(Kragg, "KRAGG", "Cybernetic komodo dragon warlord", "The villain: cold, gloating, sure of his victory.",
            Sfx.VoiceKragg, 20f, 3, 0.8f, 1.05f, new ShipMeshes.Livery(Palette.Hex(0x26262C), Palette.Hex(0x101014), Palette.Hex(0x9A1A24)),
            Portraits.Kragg, _hostile),
    }.ToDictionary(p => p.Id);

    /// <summary>Every boss pilot with a profile of its own (the Fang aces are in <see cref="EnemyAces"/>).</summary>
    public static IReadOnlyList<PilotId> All { get; } = [Gorrak, Kragg];

    /// <summary>Every pilot id the editor offers for a boss: the boss pilots and the Fang aces.</summary>
    public static IReadOnlyList<PilotId> Choosable { get; } = [Gorrak, Kragg, .. EnemyAces.All];

    /// <summary>True if <paramref name="pilot"/> is a boss pilot (not an ace).</summary>
    public static bool IsBossPilot(PilotId? pilot) => pilot is { } id && _profiles.ContainsKey(id);

    /// <summary>True if lines from <paramref name="pilot"/> come in on the hostile (red) comms window.</summary>
    public static bool IsHostile(PilotId? pilot) => IsBossPilot(pilot) || EnemyAces.IsAce(pilot);

    /// <summary>Looks up a boss pilot's profile.</summary>
    public static bool TryProfile(PilotId pilot, [NotNullWhen(true)] out PilotProfile? profile) => _profiles.TryGetValue(pilot, out profile);

    /// <summary>True if <paramref name="id"/> can fly a boss (a boss pilot or an ace).</summary>
    public static bool IsKnown(string? id) => id is { Length: > 0 } && Choosable.Any(p => p.Value == id);

    /// <summary>The pilot a boss carries when its level says nothing, or null for a silent machine.</summary>
    public static PilotId? DefaultFor(string? bossId) => bossId switch
    {
        Silverback.Id => Gorrak,
        FangClaw.Id => Kragg,
        _ => null,
    };

    /// <summary>
    /// The pilot a level's boss actually carries: the level's choice, the boss's default, or none ("none" silences
    /// it; an unknown id is ignored).
    /// </summary>
    public static PilotId? Resolve(string? bossId, BossPilotData? data)
    {
        if (data?.Pilot is { Length: > 0 } chosen)
        {
            if (chosen == None)
            {
                return null;
            }

            if (IsKnown(chosen))
            {
                return new PilotId(chosen);
            }
        }

        return DefaultFor(bossId);
    }

    /// <summary>
    /// The lines <paramref name="pilot"/> says for <paramref name="cue"/>: the level's own if it gave any, otherwise the
    /// built-in ones.
    /// </summary>
    public static IReadOnlyList<string> Lines(PilotId pilot, BossPilotCue cue, BossPilotData? data = null)
    {
        if (data?.Lines is { } overrides && overrides.TryGetValue(cue.ToString(), out List<string>? own) && own.Count > 0)
        {
            return own;
        }

        if (_lines.TryGetValue((pilot, cue), out string[]? lines))
        {
            return lines;
        }

        // The aces can fly bosses too: borrow their dogfight lines.
        if (EnemyAces.IsAce(pilot))
        {
            AceCue? aceCue = cue switch
            {
                BossPilotCue.Intro => AceCue.Intro,
                BossPilotCue.Taunt or BossPilotCue.Struck => AceCue.Taunt,
                BossPilotCue.Hurt or BossPilotCue.Phase => AceCue.Hurt,
                BossPilotCue.Defeat => AceCue.Defeat,
                _ => null,
            };
            return aceCue is { } c ? AceLines.Variants(pilot, c) : [];
        }

        return [];
    }

    /// <summary>Every (pilot, cue) pair with built-in lines (tests check their lengths).</summary>
    public static IEnumerable<(PilotId Pilot, BossPilotCue Cue)> Keys => _lines.Keys;

    private static readonly Dictionary<(PilotId, BossPilotCue), string[]> _lines = new()
    {
        // ---- Gorrak: the jungle brawler ---------------------------------------------------------------------
        [(Gorrak, BossPilotCue.Intro)] =
        [
            "This is MY jungle, little birds! Gorrak flatten you!",
            "You flew into the wrong canopy, {lead}. Silverback, UP!",
        ],
        [(Gorrak, BossPilotCue.Taunt)] =
        [
            "Hoo hoo! Too slow!",
            "Come closer! Gorrak has a fist for each of you!",
            "Swing, jump, SMASH! That's how we do it here!",
            "You call that flying? Gorrak has seen better from coconuts.",
        ],
        [(Gorrak, BossPilotCue.Struck)] = ["BAM! Right in the beak!", "Ha! Felt that one, didn't you?", "Gorrak never misses!"],
        [(Gorrak, BossPilotCue.Hurt)] = ["Hey! That's my good launcher!", "Grr... lucky shot, bird.", "Silverback is DENTED! Now Gorrak is mad!"],
        [(Gorrak, BossPilotCue.Phase)] = ["Missiles! All the missiles!", "Okay, no more playing nice!"],
        [(Gorrak, BossPilotCue.Defeat)] =
        [
            "No... not my Silverback! The jungle... remembers...",
            "Gorrak... going down... to the trees...",
        ],

        // ---- Kragg: the warlord, in his flagship ------------------------------------------------------------
        [(Kragg, BossPilotCue.Intro)] =
        [
            "So you came all this way to die at my claws. How touching.",
            "Kragg here. Welcome to the Fang Claw, {lead}. It's your coffin.",
        ],
        [(Kragg, BossPilotCue.Taunt)] =
        [
            "Every system you saved will burn after you.",
            "You are a gnat against a warship, pup.",
            "My Fangs fell. My Hydra fell. I do not fall.",
            "Keep flying. I enjoy watching you tire.",
        ],
        [(Kragg, BossPilotCue.Struck)] = ["Ah. That one hurt you, didn't it?", "Feel that, pup? There is more.", "Your shields are failing."],
        [(Kragg, BossPilotCue.Hurt)] = ["A scratch. My Claw has a hundred more guns.", "Insolent pup! You'll pay for that hull plate."],
        [(Kragg, BossPilotCue.Phase)] = ["Broadside! Turn us about!", "Charge the warp beam. Erase them."],
        [(Kragg, BossPilotCue.Defeat)] =
        [
            "No... my Claw... my empire... this cannot be... the end...",
            "Curse you, {lead}... curse you all... KRAGG... FALLS...",
        ],
    };
}

/// <summary>
/// A level's choice of pilot for its boss, and any lines it wants instead of the built-in ones. Saved in
/// <c>levels/&lt;id&gt;.json</c> as <c>bossPilot</c>; null uses the boss's own pilot (if it has one).
/// </summary>
public sealed record BossPilotData
{
    /// <summary>A pilot id (<see cref="BossPilots.Choosable"/>), <see cref="BossPilots.None"/> to silence the boss, or null for the default.</summary>
    public string? Pilot { get; set; }

    /// <summary>Lines by cue name (<see cref="BossPilotCue"/>); a cue left out uses the built-in lines.</summary>
    public Dictionary<string, List<string>> Lines { get; set; } = [];
}

/// <summary>Comms faces for the boss pilots (the same 16×16 format as <see cref="Portraits"/>).</summary>
public static class BossPortraits
{
    /// <summary>Gorrak: a black-faced silverback with a grey brow, scarred, wearing a red flight harness.</summary>
    public static Portrait Gorrak { get; } = new(
        [
            "....kkkkkkkk....",
            "...kssssssssk...",
            "..kssggggggssk..",
            ".ksgggggggggggsk",
            ".ksgkkggggkkgsk.",
            ".kgfekffffekfgk.",
            ".kgffffffffffgk.",
            ".kgfffnnnnfffgk.",
            "..kfffnffnfffk..",
            "..kffffffffffk..",
            "..kfkmmmmmmkfk..",
            "...kffffffffk...",
            "....kkffffkk....",
            "...krrkkkkrrk...",
            "..krrrrrrrrrrk..",
            ".krrrrrrrrrrrrk.",
        ],
        new Dictionary<char, Vector4>
        {
            ['k'] = Palette.Hex(0x101012),
            ['s'] = Palette.Hex(0x8A8A90),
            ['g'] = Palette.Hex(0x3A3A40),
            ['f'] = Palette.Hex(0x22222A),
            ['e'] = Palette.Hex(0xF0B030),
            ['n'] = Palette.Hex(0x4A4A54),
            ['m'] = Palette.Hex(0x5A1010),
            ['w'] = Palette.Hex(0xF0F0E0),
            ['r'] = Palette.Hex(0xB02424),
        },
        new Dictionary<int, string>
        {
            [10] = "..kfkwwwwwwkfk..",
            [11] = "...kfmmmmmmfk...",
        },
        new Dictionary<int, string>
        {
            [5] = ".kgfkkffffkkfgk.",
        });
}
