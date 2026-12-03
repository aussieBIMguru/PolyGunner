namespace PolyGunner.Game.Crew;

/// <summary>Moments the crew talk about.</summary>
public enum CrewCue
{
    /// <summary>Level start (Wolf).</summary>
    Intro,

    /// <summary>A bandit breaks past the player with a wingmate on its tail.</summary>
    ChaseStart,

    /// <summary>The wingmate shot down the bandit it was chasing.</summary>
    ChaseGotIt,

    /// <summary>The player shot down the bandit a wingmate was chasing.</summary>
    KillStolen,

    /// <summary>A wingmate has bandits on its tail.</summary>
    RescuePlea,

    /// <summary>A wingmate took a hit while waiting to be rescued.</summary>
    RescueHit,

    /// <summary>The player shot down a wingmate's pursuers.</summary>
    Rescued,

    /// <summary>The pursuers gave up before the player helped.</summary>
    RescueEscaped,

    /// <summary>A wingmate has taken too much damage and leaves for the rest of the run.</summary>
    PullingOut,

    /// <summary>A wingmate swoops in to shoot something for the player.</summary>
    Assist,

    /// <summary>The player's shield gave out and the ship is going down.</summary>
    PlayerCrashed,

    /// <summary>The player is back after a crash (Wolf).</summary>
    Respawned,
}

/// <summary>
/// What the crew say: for each crew member and cue, a few variants to pick from. Written in plain text;
/// the comms window shows it in capitals. Keep lines under about 90 characters so they fit in three rows.
/// </summary>
public static class CrewLines
{
    private static readonly Dictionary<(CrewMember, CrewCue), string[]> _lines = new()
    {
        // ---- Wolf (the player) ---------------------------------------------------------------
        [(CrewMember.Wolf, CrewCue.Intro)] =
        [
            "All wings, form up. Keep it tight and stay sharp.",
            "Here they come. Nobody gets left behind.",
        ],
        [(CrewMember.Wolf, CrewCue.Respawned)] =
        [
            "Takes more than that. Back in formation.",
            "Still flying. Let's finish this.",
            "Shook it off. Eyes front.",
        ],

        // ---- Lizzie: cautious, motherly -------------------------------------------------------
        [(CrewMember.Lizzie, CrewCue.ChaseStart)] =
        [
            "One's making a run for it, Wolf. I'm on him.",
            "Bandit breaking past you! Stay with me, I've got him.",
        ],
        [(CrewMember.Lizzie, CrewCue.ChaseGotIt)] =
        [
            "Got him. Nice and tidy.",
            "Splash one. Everyone all right?",
        ],
        [(CrewMember.Lizzie, CrewCue.KillStolen)] =
        [
            "Oh! Well, that works too, dear.",
            "Fine, you have that one. Just be careful.",
        ],
        [(CrewMember.Lizzie, CrewCue.RescuePlea)] =
        [
            "Wolf, he's on my tail! Please, get him off!",
            "I can't shake him! Help me, Wolf!",
        ],
        [(CrewMember.Lizzie, CrewCue.RescueHit)] =
        [
            "Ow! He's chewing up my wing!",
            "I'm hit! Hurry, please!",
        ],
        [(CrewMember.Lizzie, CrewCue.Rescued)] =
        [
            "Oh, thank you, Wolf! I owe you one.",
            "Bless you! I thought I was done for.",
        ],
        [(CrewMember.Lizzie, CrewCue.RescueEscaped)] =
        [
            "Lost him... no thanks to you, dear.",
            "Made it. Barely. Watch my back next time.",
        ],
        [(CrewMember.Lizzie, CrewCue.PullingOut)] =
        [
            "I'm hit bad! Pulling out. Sorry, Wolf!",
        ],
        [(CrewMember.Lizzie, CrewCue.Assist)] =
        [
            "Let me get that one for you, dear.",
            "Careful, Wolf! I've got him.",
        ],
        [(CrewMember.Lizzie, CrewCue.PlayerCrashed)] =
        [
            "Wolf! NOOO!",
            "NOOOO! Wolf, pull up!",
        ],

        // ---- Pedro: the brains, snide ----------------------------------------------------------
        [(CrewMember.Pedro, CrewCue.ChaseStart)] =
        [
            "Target fleeing past you. Plotting an intercept.",
            "This one's mine. I've done the maths.",
        ],
        [(CrewMember.Pedro, CrewCue.ChaseGotIt)] =
        [
            "Target eliminated. As predicted.",
            "Got him. Ninety-four percent efficiency.",
        ],
        [(CrewMember.Pedro, CrewCue.KillStolen)] =
        [
            "Oh, by all means, take the easy one.",
            "I had a perfect firing solution, you know.",
        ],
        [(CrewMember.Pedro, CrewCue.RescuePlea)] =
        [
            "Hostile on my six! Assistance required!",
            "My odds aren't good, Wolf. Get him off me!",
        ],
        [(CrewMember.Pedro, CrewCue.RescueHit)] =
        [
            "Hull integrity dropping! Hurry!",
            "I'm taking damage here!",
        ],
        [(CrewMember.Pedro, CrewCue.Rescued)] =
        [
            "Thanks, Wolf. Statistically, I was toast.",
            "Appreciated. I'll revise my opinion of you.",
        ],
        [(CrewMember.Pedro, CrewCue.RescueEscaped)] =
        [
            "Escaped. No help from you, I note.",
            "Shook him. I'll be filing a complaint.",
        ],
        [(CrewMember.Pedro, CrewCue.PullingOut)] =
        [
            "Systems failing! I'm pulling out!",
        ],
        [(CrewMember.Pedro, CrewCue.Assist)] =
        [
            "Allow me to improve your odds.",
            "Covering you. Try not to get in my way.",
        ],
        [(CrewMember.Pedro, CrewCue.PlayerCrashed)] =
        [
            "Wolf's going down! Nooo!",
            "That is not a survivable angle! WOLF!",
        ],

        // ---- Maive: arrogant, blunt ---------------------------------------------------------
        [(CrewMember.Maive, CrewCue.ChaseStart)] =
        [
            "Out of my way, old man. This one's mine!",
            "Ha! He's running. He won't get far.",
        ],
        [(CrewMember.Maive, CrewCue.ChaseGotIt)] =
        [
            "Too easy! Ooh-ooh!",
            "Scratch one. Did you see that, Wolf?",
        ],
        [(CrewMember.Maive, CrewCue.KillStolen)] =
        [
            "Hey! That was MY kill!",
            "Keep your paws off my targets, Wolf!",
        ],
        [(CrewMember.Maive, CrewCue.RescuePlea)] =
        [
            "Get this creep off me! Now, Wolf!",
            "Wolf! Stop sightseeing and shoot him!",
        ],
        [(CrewMember.Maive, CrewCue.RescueHit)] =
        [
            "Argh! He clipped me!",
            "That's coming out of your pay, Wolf!",
        ],
        [(CrewMember.Maive, CrewCue.Rescued)] =
        [
            "I had that myself, you know.",
            "Whatever. I was luring him in.",
        ],
        [(CrewMember.Maive, CrewCue.RescueEscaped)] =
        [
            "Ha! Lost him. No thanks to you!",
            "Shook him off myself. As usual.",
        ],
        [(CrewMember.Maive, CrewCue.PullingOut)] =
        [
            "I'm hit! I'm out! This is your fault, Wolf!",
        ],
        [(CrewMember.Maive, CrewCue.Assist)] =
        [
            "Watch and learn, old man!",
            "Need a hand? Ha! Course you do.",
        ],
        [(CrewMember.Maive, CrewCue.PlayerCrashed)] =
        [
            "WOLF! Nooo!",
            "Ooh! That's gotta hurt! Wolf?!",
        ],
    };

    /// <summary>Every (member, cue) pair that has lines.</summary>
    public static IEnumerable<(CrewMember Member, CrewCue Cue)> Keys => _lines.Keys;

    /// <summary>Cues every wingmate needs lines for.</summary>
    public static IReadOnlyList<CrewCue> WingmateCues { get; } =
    [
        CrewCue.ChaseStart, CrewCue.ChaseGotIt, CrewCue.KillStolen, CrewCue.RescuePlea, CrewCue.RescueHit,
        CrewCue.Rescued, CrewCue.RescueEscaped, CrewCue.PullingOut, CrewCue.Assist, CrewCue.PlayerCrashed,
    ];

    /// <summary>All the variants for a member and cue (empty if none).</summary>
    public static IReadOnlyList<string> Variants(CrewMember member, CrewCue cue) =>
        _lines.TryGetValue((member, cue), out string[]? lines) ? lines : [];

    /// <summary>Picks a variant at random, or null if the member has nothing to say for this cue.</summary>
    public static string? Pick(CrewMember member, CrewCue cue, Random random)
    {
        IReadOnlyList<string> lines = Variants(member, cue);
        return lines.Count == 0 ? null : lines[random.Next(lines.Count)];
    }
}
