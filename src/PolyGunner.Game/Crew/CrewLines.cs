namespace PolyGunner.Game.Crew;

/// <summary>Moments the crew talk about.</summary>
public enum CrewCue
{
    /// <summary>Level start: Wolf calls for the wings to check in.</summary>
    Intro,

    /// <summary>A wingmate answers the roll call at the start of the level.</summary>
    CheckIn,

    /// <summary>Wolf wraps up the roll call (everyone has checked in).</summary>
    FormUp,

    /// <summary>A chaser has got on the player's tail: a wingmate warns them to brake.</summary>
    BogeyOnSix,

    /// <summary>The chaser is still on the player's tail: a wingmate nags them to brake.</summary>
    TailReminder,

    /// <summary>The player braked and the chaser flew past into their sights.</summary>
    Overshot,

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
            "Wolf here. All wings, check in.",
            "This is Wolf. Sound off, people.",
            "Wolf to all wings. Check in.",
        ],
        [(CrewMember.Wolf, CrewCue.FormUp)] =
        [
            "All wings, form up. Keep it tight and stay sharp.",
            "Here they come. Nobody gets left behind.",
            "Good. Weapons hot. Let's go to work.",
            "Copy all. Stay on my wing and watch your six.",
        ],
        [(CrewMember.Wolf, CrewCue.Respawned)] =
        [
            "Takes more than that. Back in formation.",
            "Still flying. Let's finish this.",
            "Shook it off. Eyes front.",
        ],

        // ---- Lizzie: cautious, motherly -------------------------------------------------------
        [(CrewMember.Lizzie, CrewCue.CheckIn)] =
        [
            "Lizzie here. Right behind you, dear.",
            "Lizzie checking in. Do be careful today, Wolf.",
            "Here! All green. Fly safe, everyone. Please.",
            "Lizzie, ready. I packed snacks for afterwards.",
            "Checking in. Has everyone had a proper breakfast?",
        ],
        [(CrewMember.Lizzie, CrewCue.BogeyOnSix)] =
        [
            "Wolf, bogey on your six! Hit the brakes, let him fly past!",
            "Behind you, dear! Slow down and he'll overshoot!",
            "One's sneaking up behind you! Ease off the throttle!",
        ],
        [(CrewMember.Lizzie, CrewCue.TailReminder)] =
        [
            "He's still on you, Wolf! Brake! Please!",
            "Slow down, dear! He can't stop in time!",
        ],
        [(CrewMember.Lizzie, CrewCue.Overshot)] =
        [
            "He overshot! He's right in front of you, Wolf!",
            "There he goes! Now get him, dear!",
        ],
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
        [(CrewMember.Pedro, CrewCue.CheckIn)] =
        [
            "Pedro. Systems nominal. Odds of success: acceptable.",
            "Pedro checking in. I've run the numbers. Don't ask.",
            "Present. Sensors calibrated, unlike some people's aim.",
            "Pedro online. Seventy-one percent chance of glory.",
            "Here. Try to stick to the plan this time, Wolf.",
        ],
        [(CrewMember.Pedro, CrewCue.BogeyOnSix)] =
        [
            "Bandit on your tail. Brake and he'll overshoot. Basic physics.",
            "Hostile on your six! Throttle back, make him pass!",
            "Contact behind you, Wolf. Slow down. Now.",
        ],
        [(CrewMember.Pedro, CrewCue.TailReminder)] =
        [
            "Wolf, he is STILL behind you. The brake. Use it.",
            "Throttle back! Why does nobody listen to me?",
        ],
        [(CrewMember.Pedro, CrewCue.Overshot)] =
        [
            "Textbook overshoot. Fire at will.",
            "He's in front of you now. Shoot him. Obviously.",
        ],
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
        [(CrewMember.Maive, CrewCue.CheckIn)] =
        [
            "Maive. Let's get this over with.",
            "Yeah, yeah, I'm here. Try not to slow me down.",
            "Maive here. Don't wait up, old man!",
            "I'll take the big ones. You lot can pick up the scraps.",
            "Ooh-ooh! Ready to show you how it's done!",
        ],
        [(CrewMember.Maive, CrewCue.BogeyOnSix)] =
        [
            "You've got one on your tail, old man! Brake, brake!",
            "Bogey behind you! Pull back and let him by, then smoke him!",
            "Wolf! Six o'clock! Slam the brakes!",
        ],
        [(CrewMember.Maive, CrewCue.TailReminder)] =
        [
            "Brake already! He's chewing your tail!",
            "Hit the brakes, Wolf! Are you deaf?",
        ],
        [(CrewMember.Maive, CrewCue.Overshot)] =
        [
            "Ha! Sucker flew right past you! Smoke him!",
            "He overshot! Light him up!",
        ],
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
        CrewCue.CheckIn, CrewCue.BogeyOnSix, CrewCue.TailReminder, CrewCue.Overshot,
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
