using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Meshes;

namespace PolyGunner.Game.Crew;

/// <summary>Moments the rival aces talk about in a dogfight.</summary>
public enum AceCue
{
    /// <summary>The fight is about to start: the ace announces themselves.</summary>
    Intro,

    /// <summary>Goading the squad lead: now and then, and after landing a hit on them.</summary>
    Taunt,

    /// <summary>The ace has taken a beating (below half health).</summary>
    Hurt,

    /// <summary>Shot down: said as the ship goes down.</summary>
    Defeat,
}

/// <summary>
/// Fang Squadron: Warlord Kragg's four aces, the rival squad in dogfight levels. They aren't in
/// <see cref="Roster.All"/> (nobody can pick them for the squad), but <see cref="Roster.Profile"/> knows them, so the
/// comms window shows their names, faces and voices like anyone else's.
/// </summary>
public static class EnemyAces
{
    /// <summary>The rival squadron's name (banners and the title card).</summary>
    public const string SquadronName = "FANG SQUADRON";

    /// <summary>Vex: a viper, the Fangs' cold and patient leader.</summary>
    public static readonly PilotId Vex = new("Vex");

    /// <summary>Gnash: a hyena who never stops cackling, even when it's going badly.</summary>
    public static readonly PilotId Gnash = new("Gnash");

    /// <summary>Talon: a hawk, a proud duellist who respects a good pilot.</summary>
    public static readonly PilotId Talon = new("Talon");

    /// <summary>Krunch: a rhino. Big, loud, talks about himself in the third person.</summary>
    public static readonly PilotId Krunch = new("Krunch");

    /// <summary>Name colour on the comms window: hostile red for every ace.</summary>
    public static Vector4 CommsColour { get; } = new(1f, 0.32f, 0.28f, 1f);

    private static readonly Vector4 _hull = Palette.Hex(0x4A4A58);
    private static readonly Vector4 _hullDark = Palette.Hex(0x26262E);

    private static readonly Dictionary<PilotId, PilotProfile> _profiles = new PilotProfile[]
    {
        new(Vex, "VEX", "Green viper with purple scales", "Fang leader: cold, patient, hisses when amused.",
            Sfx.VoiceKragg, 24f, 2, 1.05f, 1.3f, new ShipMeshes.Livery(_hull, _hullDark, Palette.Hex(0x9A40D0)),
            AcePortraits.Vex, CommsColour),
        new(Gnash, "GNASH", "Spotted hyena with red eyes", "Cackling maniac; laughs at everything, even losing.",
            Sfx.VoiceRook, 38f, 2, 1.2f, 1.65f, new ShipMeshes.Livery(_hull, _hullDark, Palette.Hex(0x90D030)),
            AcePortraits.Gnash, CommsColour),
        new(Talon, "TALON", "Brown hawk with a hooked beak", "Proud duellist; respects a good pilot.",
            Sfx.VoiceSable, 26f, 2, 0.72f, 0.9f, new ShipMeshes.Livery(_hull, _hullDark, Palette.Hex(0xE07818)),
            AcePortraits.Talon, CommsColour),
        new(Krunch, "KRUNCH", "Grey rhino with a big horn", "Brute; loud, slow-witted, talks about himself.",
            Sfx.VoiceBrock, 20f, 3, 0.6f, 0.8f, new ShipMeshes.Livery(_hull, _hullDark, Palette.Hex(0xD02828)),
            AcePortraits.Krunch, CommsColour),
    }.ToDictionary(p => p.Id);

    /// <summary>The four aces, leader first.</summary>
    public static IReadOnlyList<PilotId> All { get; } = [Vex, Gnash, Talon, Krunch];

    /// <summary>True if <paramref name="pilot"/> is one of the rival aces.</summary>
    public static bool IsAce(PilotId? pilot) => pilot is { } id && _profiles.ContainsKey(id);

    /// <summary>Looks up an ace's profile.</summary>
    public static bool TryProfile(PilotId pilot, [NotNullWhen(true)] out PilotProfile? profile) =>
        _profiles.TryGetValue(pilot, out profile);
}

/// <summary>
/// What the rival aces say, for each ace and <see cref="AceCue"/>. <c>{lead}</c> stands for the squad lead's name
/// (as in <see cref="CrewLines"/>). Keep lines to <see cref="CrewLines.MaxLength"/> characters.
/// </summary>
public static class AceLines
{
    private static readonly Dictionary<(PilotId, AceCue), string[]> _lines = new()
    {
        // ---- Vex: cold, patient, the leader ---------------------------------------------------------
        [(EnemyAces.Vex, AceCue.Intro)] =
        [
            "Fang Squadron, this is Vex. Kragg wants them in pieces. Hunt.",
            "Well, well. {lead}. I've waited a long time for this dance.",
            "Vex to all Fangs. Four little birds. Pluck them.",
        ],
        [(EnemyAces.Vex, AceCue.Taunt)] =
        [
            "Tsss. You fly like prey, {lead}.",
            "I can see your engines, {lead}. So close.",
            "Run all you like. The sky is my nest.",
            "Every turn you make, I've already made.",
        ],
        [(EnemyAces.Vex, AceCue.Hurt)] = ["You scratched my paint. You'll pay for that.", "A lucky shot. It won't happen twice."],
        [(EnemyAces.Vex, AceCue.Defeat)] =
        [
            "No... not to you! Kragg will hear of this!",
            "Impossible! Fangs, finish them...",
            "Ssss... going down... curse you, {lead}!",
        ],

        // ---- Gnash: cackling maniac ------------------------------------------------------------------
        [(EnemyAces.Gnash, AceCue.Intro)] = ["Hee hee! Gnash is here! Who wants to play?", "Ooh, fresh meat! Save some for me, boss!"],
        [(EnemyAces.Gnash, AceCue.Taunt)] =
        [
            "Hee hee hee! Gotcha, gotcha, gotcha!",
            "Ha! Your shields are crackling, {lead}!",
            "Fly faster! It's more fun when you run!",
            "Peekaboo! I'm right behind you!",
        ],
        [(EnemyAces.Gnash, AceCue.Hurt)] = ["Ow! Ow! Not funny! NOT FUNNY!", "Hey! That actually hurt!"],
        [(EnemyAces.Gnash, AceCue.Defeat)] =
        [
            "Hee... hee... oh, that's not funny at all!",
            "I'm burning! Why am I still laughing?!",
            "Nooo! Boss, they got me!",
        ],

        // ---- Talon: proud duellist -------------------------------------------------------------------
        [(EnemyAces.Talon, AceCue.Intro)] = ["Talon. Face me with honour, {lead}, and fall with it.", "I have hunted better pilots than you. Let's see."],
        [(EnemyAces.Talon, AceCue.Taunt)] =
        [
            "Is this the famous {lead}? I expected more.",
            "Your squad cannot save you from me.",
            "Keep turning. You'll tire long before I do.",
            "Too slow, {lead}. Far too slow.",
        ],
        [(EnemyAces.Talon, AceCue.Hurt)] = ["A fair hit. My respect, but not my surrender.", "You draw blood. Good. Now I'm interested."],
        [(EnemyAces.Talon, AceCue.Defeat)] =
        [
            "Well flown, {lead}. Well... flown.",
            "Beaten... with honour, at least.",
            "My wings! I yield the sky... this time.",
        ],

        // ---- Krunch: the brute -----------------------------------------------------------------------
        [(EnemyAces.Krunch, AceCue.Intro)] = ["KRUNCH CRUSH LITTLE SHIPS!", "Krunch here. Krunch is hungry for scrap."],
        [(EnemyAces.Krunch, AceCue.Taunt)] =
        [
            "Hold still so Krunch can squash you!",
            "Ha! Krunch hits you! Krunch hits you again!",
            "Little ship, big trouble. HAR!",
            "You can't outrun Krunch forever, {lead}!",
        ],
        [(EnemyAces.Krunch, AceCue.Hurt)] = ["Grr! That tickles. Now Krunch is angry!", "Krunch not like that!"],
        [(EnemyAces.Krunch, AceCue.Defeat)] =
        [
            "Krunch... going... DOWN! Oof!",
            "No fair! Krunch was winning!",
            "Krunch needs... a nap... BOOM!",
        ],
    };

    /// <summary>Every (ace, cue) pair that has lines.</summary>
    public static IEnumerable<(PilotId Ace, AceCue Cue)> Keys => _lines.Keys;

    /// <summary>All the variants for an ace and cue, with the lead token unfilled (empty if none).</summary>
    public static IReadOnlyList<string> Variants(PilotId ace, AceCue cue) =>
        _lines.TryGetValue((ace, cue), out string[]? lines) ? lines : [];

    /// <summary>Picks a variant at random with the lead's name filled in, or null if the ace has nothing for this cue.</summary>
    public static string? Pick(PilotId ace, AceCue cue, Random random, string leadName = "Grizz")
    {
        IReadOnlyList<string> lines = Variants(ace, cue);
        return lines.Count == 0 ? null : CrewLines.Fill(lines[random.Next(lines.Count)], leadName);
    }

    /// <summary>
    /// The crew cue an ace line is filed under on the radio (<see cref="CommsLine.Cue"/> is a <see cref="CrewCue"/>).
    /// The nearest squad moment stands in; the dogfight's own history keeps the real <see cref="AceCue"/>.
    /// </summary>
    public static CrewCue CommsCue(AceCue cue) => cue switch
    {
        AceCue.Intro => CrewCue.Intro,
        AceCue.Taunt => CrewCue.ChaseStart,
        AceCue.Hurt => CrewCue.RescueHit,
        _ => CrewCue.PullingOut,
    };
}
