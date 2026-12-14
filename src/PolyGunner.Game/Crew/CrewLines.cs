namespace PolyGunner.Game.Crew;

/// <summary>Moments the crew talk about.</summary>
public enum CrewCue
{
    /// <summary>Level start: the lead calls for the wings to check in.</summary>
    Intro,

    /// <summary>A wingmate answers the roll call at the start of the level.</summary>
    CheckIn,

    /// <summary>The lead wraps up the roll call (everyone has checked in).</summary>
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

    /// <summary>The player is back after a crash (the lead speaks).</summary>
    Respawned,

    /// <summary>The level is won: the lead calls the wings to form up and report.</summary>
    Victory,

    /// <summary>Everyone's reported: the lead takes the squad home at full boost.</summary>
    HeadHome,

    /// <summary>A wingmate reports in at the end of the level, unhurt.</summary>
    StatusGood,

    /// <summary>A wingmate reports in at the end of the level, damaged.</summary>
    StatusDamaged,
}

/// <summary>
/// What the crew say: for each pilot and cue, a few variants to pick from. Every pilot has lines for every cue,
/// both as lead and as wingmate, so any squad works. <c>{lead}</c> stands for the lead pilot's name. Written in
/// plain text; the comms window shows it in capitals. Keep lines to 90 characters so they fit in three rows.
/// </summary>
public static class CrewLines
{
    /// <summary>Stands for the lead pilot's name in a line.</summary>
    public const string LeadToken = "{lead}";

    /// <summary>The longest a line may be once <see cref="LeadToken"/> is filled in.</summary>
    public const int MaxLength = 90;

    private static readonly Dictionary<(PilotId, CrewCue), string[]> _lines = new()
    {
        // ================================================================================================
        // Grizz: reckless, ruthless, superb pilot
        // ================================================================================================
        [(PilotId.Grizz, CrewCue.Intro)] = ["Grizz here. All wings, check in.", "This is Grizz. Sound off, people.", "Grizz to all wings. Check in."],
        [(PilotId.Grizz, CrewCue.FormUp)] =
        [
            "All wings, form up. Keep it tight and stay sharp.",
            "Here they come. Nobody gets left behind.",
            "Good. Weapons hot. Let's go to work.",
            "Copy all. Stay on my wing and watch your six.",
        ],
        [(PilotId.Grizz, CrewCue.Respawned)] = ["Takes more than that. Back in formation.", "Still flying. Let's finish this.", "Shook it off. Eyes front."],
        [(PilotId.Grizz, CrewCue.CheckIn)] = ["Grizz. Ready to maul something.", "Grizz here. Point me at something.", "Grizz checking in. Try to keep up, {lead}."],
        [(PilotId.Grizz, CrewCue.BogeyOnSix)] = ["{lead}, bandit on your six! Brake and let him pass!", "Behind you! Kill the throttle, he'll overshoot."],
        [(PilotId.Grizz, CrewCue.TailReminder)] = ["He's still on you! Brake, {lead}!", "Throttle back now or he'll take you apart!"],
        [(PilotId.Grizz, CrewCue.Overshot)] = ["He blew past you. Finish him.", "Now he's in front. Don't waste it."],
        [(PilotId.Grizz, CrewCue.ChaseStart)] = ["Runner. He's mine.", "One's breaking past. I've got him."],
        [(PilotId.Grizz, CrewCue.ChaseGotIt)] = ["Got him. Next.", "Splash one. Too slow."],
        [(PilotId.Grizz, CrewCue.KillStolen)] = ["That was my kill, {lead}.", "Fine. Take it. I'll find another."],
        [(PilotId.Grizz, CrewCue.RescuePlea)] = ["{lead}, he's on my tail. Get him off.", "Can't shake this one. A hand, {lead}."],
        [(PilotId.Grizz, CrewCue.RescueHit)] = ["Taking hits! Move it!", "He's chewing me up, {lead}!"],
        [(PilotId.Grizz, CrewCue.Rescued)] = ["Thanks. I owe you one.", "Good shooting. I won't forget it."],
        [(PilotId.Grizz, CrewCue.RescueEscaped)] = ["Lost him myself. Where were you?", "Shook him. No help needed, apparently."],
        [(PilotId.Grizz, CrewCue.PullingOut)] = ["I'm hit bad. Pulling out. Finish it, {lead}.", "Can't stay up. I'm out. Make them pay."],
        [(PilotId.Grizz, CrewCue.Assist)] = ["Duck, {lead}.", "Got him. You're welcome."],
        [(PilotId.Grizz, CrewCue.PlayerCrashed)] = ["{lead}! Pull up!", "{lead}'s going down!"],

        // ================================================================================================
        // Lizzie: cautious, motherly
        // ================================================================================================
        [(PilotId.Lizzie, CrewCue.Intro)] = ["Lizzie here. Check in, everyone, and fly safe!", "All wings, check in, please. Helmets on."],
        [(PilotId.Lizzie, CrewCue.FormUp)] = ["Lovely. Stay close and look after each other.", "Everyone's here. Let's do this carefully."],
        [(PilotId.Lizzie, CrewCue.Respawned)] = ["Oof. I'm all right! Back in formation.", "Still in one piece. Mostly. Carry on!"],
        [(PilotId.Lizzie, CrewCue.CheckIn)] =
        [
            "Lizzie here. Right behind you, dear.",
            "Lizzie checking in. Do be careful today, {lead}.",
            "Here! All green. Fly safe, everyone. Please.",
            "Lizzie, ready. I packed snacks for afterwards.",
            "Checking in. Has everyone had a proper breakfast?",
        ],
        [(PilotId.Lizzie, CrewCue.BogeyOnSix)] =
        [
            "{lead}, bogey on your six! Hit the brakes, let him fly past!",
            "Behind you, dear! Slow down and he'll overshoot!",
            "One's sneaking up behind you! Ease off the throttle!",
        ],
        [(PilotId.Lizzie, CrewCue.TailReminder)] = ["He's still on you, {lead}! Brake! Please!", "Slow down, dear! He can't stop in time!"],
        [(PilotId.Lizzie, CrewCue.Overshot)] = ["He overshot! He's right in front of you, {lead}!", "There he goes! Now get him, dear!"],
        [(PilotId.Lizzie, CrewCue.ChaseStart)] = ["One's making a run for it, {lead}. I'm on him.", "Bandit breaking past you! Stay with me, I've got him."],
        [(PilotId.Lizzie, CrewCue.ChaseGotIt)] = ["Got him. Nice and tidy.", "Splash one. Everyone all right?"],
        [(PilotId.Lizzie, CrewCue.KillStolen)] = ["Oh! Well, that works too, dear.", "Fine, you have that one. Just be careful."],
        [(PilotId.Lizzie, CrewCue.RescuePlea)] = ["{lead}, he's on my tail! Please, get him off!", "I can't shake him! Help me, {lead}!"],
        [(PilotId.Lizzie, CrewCue.RescueHit)] = ["Ow! He's chewing up my wing!", "I'm hit! Hurry, please!"],
        [(PilotId.Lizzie, CrewCue.Rescued)] = ["Oh, thank you, {lead}! I owe you one.", "Bless you! I thought I was done for."],
        [(PilotId.Lizzie, CrewCue.RescueEscaped)] = ["Lost him... no thanks to you, dear.", "Made it. Barely. Watch my back next time."],
        [(PilotId.Lizzie, CrewCue.PullingOut)] = ["I'm hit bad! Pulling out. Sorry, {lead}!", "I can't hold it together. Heading home. Be safe, dear!"],
        [(PilotId.Lizzie, CrewCue.Assist)] = ["Let me get that one for you, dear.", "Careful, {lead}! I've got him."],
        [(PilotId.Lizzie, CrewCue.PlayerCrashed)] = ["{lead}! NOOO!", "NOOOO! {lead}, pull up!"],

        // ================================================================================================
        // Pedro: the brains, snide
        // ================================================================================================
        [(PilotId.Pedro, CrewCue.Intro)] = ["Pedro here. All wings, report in. Concisely.", "This is Pedro. Check in. I'm timing you."],
        [(PilotId.Pedro, CrewCue.FormUp)] = ["All present. Proceed exactly as planned.", "Good. Formation tight, margins small, no heroics."],
        [(PilotId.Pedro, CrewCue.Respawned)] = ["A minor setback. Statistically expected.", "Systems restored. Resuming the plan."],
        [(PilotId.Pedro, CrewCue.CheckIn)] =
        [
            "Pedro. Systems nominal. Odds of success: acceptable.",
            "Pedro checking in. I've run the numbers. Don't ask.",
            "Present. Sensors calibrated, unlike some people's aim.",
            "Pedro online. Seventy-one percent chance of glory.",
            "Here. Try to stick to the plan this time, {lead}.",
        ],
        [(PilotId.Pedro, CrewCue.BogeyOnSix)] =
        [
            "Bandit on your tail. Brake and he'll overshoot. Basic physics.",
            "Hostile on your six! Throttle back, make him pass!",
            "Contact behind you, {lead}. Slow down. Now.",
        ],
        [(PilotId.Pedro, CrewCue.TailReminder)] = ["{lead}, he is STILL behind you. The brake. Use it.", "Throttle back! Why does nobody listen to me?"],
        [(PilotId.Pedro, CrewCue.Overshot)] = ["Textbook overshoot. Fire at will.", "He's in front of you now. Shoot him. Obviously."],
        [(PilotId.Pedro, CrewCue.ChaseStart)] = ["Target fleeing past you. Plotting an intercept.", "This one's mine. I've done the maths."],
        [(PilotId.Pedro, CrewCue.ChaseGotIt)] = ["Target eliminated. As predicted.", "Got him. Ninety-four percent efficiency."],
        [(PilotId.Pedro, CrewCue.KillStolen)] = ["Oh, by all means, take the easy one.", "I had a perfect firing solution, you know."],
        [(PilotId.Pedro, CrewCue.RescuePlea)] = ["Hostile on my six! Assistance required!", "My odds aren't good, {lead}. Get him off me!"],
        [(PilotId.Pedro, CrewCue.RescueHit)] = ["Hull integrity dropping! Hurry!", "I'm taking damage here!"],
        [(PilotId.Pedro, CrewCue.Rescued)] = ["Thanks, {lead}. Statistically, I was toast.", "Appreciated. I'll revise my opinion of you."],
        [(PilotId.Pedro, CrewCue.RescueEscaped)] = ["Escaped. No help from you, I note.", "Shook him. I'll be filing a complaint."],
        [(PilotId.Pedro, CrewCue.PullingOut)] = ["Systems failing! I'm pulling out!", "Critical damage. Withdrawing. The maths is final."],
        [(PilotId.Pedro, CrewCue.Assist)] = ["Allow me to improve your odds.", "Covering you. Try not to get in my way."],
        [(PilotId.Pedro, CrewCue.PlayerCrashed)] = ["{lead}'s going down! Nooo!", "That is not a survivable angle! {lead}!"],

        // ================================================================================================
        // Maive: arrogant, blunt
        // ================================================================================================
        [(PilotId.Maive, CrewCue.Intro)] = ["Maive here. Check in, and make it quick!", "Listen up, you lot! Sound off!"],
        [(PilotId.Maive, CrewCue.FormUp)] = ["Right. Follow me and try to keep up!", "Stay out of my way and we'll get along fine."],
        [(PilotId.Maive, CrewCue.Respawned)] = ["Didn't hurt. Not even a bit.", "That never happened. Moving on!"],
        [(PilotId.Maive, CrewCue.CheckIn)] =
        [
            "Maive. Let's get this over with.",
            "Yeah, yeah, I'm here. Try not to slow me down.",
            "Maive here. Don't wait up, {lead}!",
            "I'll take the big ones. You lot can pick up the scraps.",
            "Ooh-ooh! Ready to show you how it's done!",
        ],
        [(PilotId.Maive, CrewCue.BogeyOnSix)] =
        [
            "You've got one on your tail, {lead}! Brake, brake!",
            "Bogey behind you! Pull back and let him by, then smoke him!",
            "{lead}! Six o'clock! Slam the brakes!",
        ],
        [(PilotId.Maive, CrewCue.TailReminder)] = ["Brake already! He's chewing your tail!", "Hit the brakes, {lead}! Are you deaf?"],
        [(PilotId.Maive, CrewCue.Overshot)] = ["Ha! Sucker flew right past you! Smoke him!", "He overshot! Light him up!"],
        [(PilotId.Maive, CrewCue.ChaseStart)] = ["Out of my way, {lead}. This one's mine!", "Ha! He's running. He won't get far."],
        [(PilotId.Maive, CrewCue.ChaseGotIt)] = ["Too easy! Ooh-ooh!", "Scratch one. Did you see that, {lead}?"],
        [(PilotId.Maive, CrewCue.KillStolen)] = ["Hey! That was MY kill!", "Keep your paws off my targets, {lead}!"],
        [(PilotId.Maive, CrewCue.RescuePlea)] = ["Get this creep off me! Now, {lead}!", "{lead}! Stop sightseeing and shoot him!"],
        [(PilotId.Maive, CrewCue.RescueHit)] = ["Argh! He clipped me!", "That's coming out of your pay, {lead}!"],
        [(PilotId.Maive, CrewCue.Rescued)] = ["I had that myself, you know.", "Whatever. I was luring him in."],
        [(PilotId.Maive, CrewCue.RescueEscaped)] = ["Ha! Lost him. No thanks to you!", "Shook him off myself. As usual."],
        [(PilotId.Maive, CrewCue.PullingOut)] = ["I'm hit! I'm out! This is your fault, {lead}!", "Fine! I'm out! Don't you dare lose without me!"],
        [(PilotId.Maive, CrewCue.Assist)] = ["Watch and learn, {lead}!", "Need a hand? Ha! Course you do."],
        [(PilotId.Maive, CrewCue.PlayerCrashed)] = ["{lead}! Nooo!", "Ooh! That's gotta hurt! {lead}?!"],

        // ================================================================================================
        // Sable: alternate lead; calm, decisive, quietly funny, takes the blame
        // ================================================================================================
        [(PilotId.Sable, CrewCue.Intro)] = ["Sable here. All wings, check in.", "This is Sable. Sound off when you're ready."],
        [(PilotId.Sable, CrewCue.FormUp)] = ["Good. Keep it clean. If it goes wrong, that's on me.", "Everyone home tonight. That's the only order."],
        [(PilotId.Sable, CrewCue.Respawned)] = ["My fault. Back in formation.", "Well, that was undignified. Carrying on."],
        [(PilotId.Sable, CrewCue.CheckIn)] = ["Sable. On your wing, {lead}.", "Sable checking in. Quiet day, hopefully.", "Here. I'll watch your back."],
        [(PilotId.Sable, CrewCue.BogeyOnSix)] = ["{lead}, one behind you. Ease off and let him pass.", "Bogey on your six. Brake now. Calmly."],
        [(PilotId.Sable, CrewCue.TailReminder)] = ["Still there, {lead}. Brake.", "He's patient. Be more patient. Brake."],
        [(PilotId.Sable, CrewCue.Overshot)] = ["He's overshot. Your shot.", "Right in front of you. Take it."],
        [(PilotId.Sable, CrewCue.ChaseStart)] = ["Runner breaking past. I'll handle him.", "I've got this one. Stay on course."],
        [(PilotId.Sable, CrewCue.ChaseGotIt)] = ["He's down. Nice and quiet.", "Got him. Back to it."],
        [(PilotId.Sable, CrewCue.KillStolen)] = ["Fair enough. Yours.", "Good shot. I'll pretend I let you."],
        [(PilotId.Sable, CrewCue.RescuePlea)] = ["{lead}, I've picked up a tail. Could use you.", "Can't shake him. A little help, {lead}."],
        [(PilotId.Sable, CrewCue.RescueHit)] = ["Hit. Still flying. Hurry.", "He's getting lucky. Don't let him keep it up."],
        [(PilotId.Sable, CrewCue.Rescued)] = ["Thank you. I owe you a drink.", "Clean work. I'm grateful."],
        [(PilotId.Sable, CrewCue.RescueEscaped)] = ["Lost him. We'll talk about that later.", "Shook him. Next time, maybe come along?"],
        [(PilotId.Sable, CrewCue.PullingOut)] = ["Too much damage. Pulling out. My mistake.", "I'm done for today. Keep them safe, {lead}."],
        [(PilotId.Sable, CrewCue.Assist)] = ["Got one for you, {lead}.", "Covering you. Carry on."],
        [(PilotId.Sable, CrewCue.PlayerCrashed)] = ["{lead}! Get out of there!", "{lead}'s hit! Pull up!"],

        // ================================================================================================
        // Rook: hotshot ace; cocky, keeps score out loud, secretly loyal
        // ================================================================================================
        [(PilotId.Rook, CrewCue.Intro)] = ["Rook here. Check in, and someone start the scoreboard.", "Rook to the wings. Sound off, I'm warming up."],
        [(PilotId.Rook, CrewCue.FormUp)] = ["Okay. Try to keep the score respectable.", "Follow the ace. Watch and learn."],
        [(PilotId.Rook, CrewCue.Respawned)] = ["Didn't count. Starting a new streak.", "Okay, okay. Back in the game."],
        [(PilotId.Rook, CrewCue.CheckIn)] = ["Rook. Scoreboard's open, {lead}.", "Rook here. Bet I get more than you.", "Present. Goggles on, ego intact."],
        [(PilotId.Rook, CrewCue.BogeyOnSix)] = ["{lead}! One on your tail! Brake, brake!", "Six o'clock, {lead}! Kill the throttle!"],
        [(PilotId.Rook, CrewCue.TailReminder)] = ["He's still on you! Brakes, {lead}!", "Seriously, BRAKE! I'm not losing a teammate today!"],
        [(PilotId.Rook, CrewCue.Overshot)] = ["Ha! He flew right past. Free points!", "Overshot! Take him, he's yours."],
        [(PilotId.Rook, CrewCue.ChaseStart)] = ["Runner! That's a point for Rook.", "Mine! Don't even think about it."],
        [(PilotId.Rook, CrewCue.ChaseGotIt)] = ["Got him! That's another one for me.", "Splash! Somebody write that down."],
        [(PilotId.Rook, CrewCue.KillStolen)] = ["Hey! That was my point!", "Unbelievable. I'm counting that one anyway."],
        [(PilotId.Rook, CrewCue.RescuePlea)] = ["{lead}! Bandit on me! Little help?", "Okay, I can't shake him. Don't tell anyone."],
        [(PilotId.Rook, CrewCue.RescueHit)] = ["Ow! My paint job!", "He's tagging me! Hurry up!"],
        [(PilotId.Rook, CrewCue.Rescued)] = ["Thanks. That doesn't count as your point.", "Okay, that was cool. Just this once."],
        [(PilotId.Rook, CrewCue.RescueEscaped)] = ["Lost him. Still the best pilot here.", "Shook him myself. As expected."],
        [(PilotId.Rook, CrewCue.PullingOut)] = ["I'm hit! Pulling out! Don't let my score go to waste!", "Can't stay up. Win this one for me, {lead}."],
        [(PilotId.Rook, CrewCue.Assist)] = ["Point for Rook! You're welcome, {lead}.", "Watch the master, {lead}!"],
        [(PilotId.Rook, CrewCue.PlayerCrashed)] = ["{lead}! No! Pull up!", "{lead}'s going down! NO!"],

        // ================================================================================================
        // Brock: veteran founder; steady mentor, tactical, dry and patient
        // ================================================================================================
        [(PilotId.Brock, CrewCue.Intro)] = ["Brock here. All wings, check in. Take your time. Not too much.", "This is Brock. Sound off, kids."],
        [(PilotId.Brock, CrewCue.FormUp)] = ["Good. Short bursts, check your six, and stay together.", "Right. Fly like I taught you."],
        [(PilotId.Brock, CrewCue.Respawned)] = ["Been shot down worse. Back to work.", "Old ship, old pilot. Still here."],
        [(PilotId.Brock, CrewCue.CheckIn)] = ["Brock. Been doing this longer than you've been alive.", "Brock here. Steady now, {lead}.", "Checking in. Remember: short bursts."],
        [(PilotId.Brock, CrewCue.BogeyOnSix)] = ["{lead}, bandit on your six. Brake and let him overshoot.", "Behind you. Ease off, he'll slide right past."],
        [(PilotId.Brock, CrewCue.TailReminder)] = ["He's still on you. Brakes, {lead}. Trust me.", "Throttle back. He can't stop as fast as you."],
        [(PilotId.Brock, CrewCue.Overshot)] = ["There. He's overshot. Take your shot.", "Textbook. Now finish him."],
        [(PilotId.Brock, CrewCue.ChaseStart)] = ["Runner. I'll take him. Watch how it's done.", "One's breaking past. Leave him to me."],
        [(PilotId.Brock, CrewCue.ChaseGotIt)] = ["Got him. Patience does it.", "He's down. Lead the target, every time."],
        [(PilotId.Brock, CrewCue.KillStolen)] = ["Hm. Good shot. Don't make a habit of it.", "Fine. You learned that from me anyway."],
        [(PilotId.Brock, CrewCue.RescuePlea)] = ["{lead}, I've a bandit on me. Come and clear him.", "Can't shake this one. Your turn to help me."],
        [(PilotId.Brock, CrewCue.RescueHit)] = ["He's hitting me. Get a move on.", "Taking damage, {lead}. Steady, but quick."],
        [(PilotId.Brock, CrewCue.Rescued)] = ["Good flying. Thank you.", "Well done. You were listening after all."],
        [(PilotId.Brock, CrewCue.RescueEscaped)] = ["Lost him. Next time, come when I call.", "Shook him off. Remember that for next time."],
        [(PilotId.Brock, CrewCue.PullingOut)] = ["Too much damage. I'm heading home. Fly smart.", "That's me done. Stay together without me."],
        [(PilotId.Brock, CrewCue.Assist)] = ["Got that one for you. Keep your head up.", "Covering you, {lead}. Watch your left."],
        [(PilotId.Brock, CrewCue.PlayerCrashed)] = ["{lead}! Pull up! Pull up!", "{lead}'s down! No!"],

        // ================================================================================================
        // Rivet: mechanic; nervous flyer, brilliant with gadgets, chatters about damage
        // ================================================================================================
        [(PilotId.Rivet, CrewCue.Intro)] = ["R-Rivet here. Everyone check in? Please?", "Rivet to all wings. Check in. Did everyone tighten their bolts?"],
        [(PilotId.Rivet, CrewCue.FormUp)] = ["Okay. Okay! Stay close. Nobody scratch the paint.", "Everyone's here. I fixed your ships, so please bring them back."],
        [(PilotId.Rivet, CrewCue.Respawned)] = ["I'm okay! Hull's at sixty percent. Ish.", "Rebooted. Everything's fine. Mostly fine."],
        [(PilotId.Rivet, CrewCue.CheckIn)] =
        [
            "Rivet here! Engines tuned, shields tested. Twice.",
            "R-Rivet checking in. I hate this part.",
            "Here! I recalibrated your lasers, {lead}. You're welcome.",
        ],
        [(PilotId.Rivet, CrewCue.BogeyOnSix)] = ["{lead}! Something's behind you! Brake! Brake!", "Bandit on your six! Throttle back! I checked your brakes, they work!"],
        [(PilotId.Rivet, CrewCue.TailReminder)] = ["He's still there! Please brake, {lead}!", "Brakes, {lead}! I installed them for a reason!"],
        [(PilotId.Rivet, CrewCue.Overshot)] = ["He went past you! Shoot him! Shoot him!", "Overshot! He's in front, {lead}!"],
        [(PilotId.Rivet, CrewCue.ChaseStart)] = ["One's getting away! I'll... I'll get him!", "Runner! Okay. Okay. I've got him."],
        [(PilotId.Rivet, CrewCue.ChaseGotIt)] = ["I got him! I actually got him!", "Target down! Ha! The new gun sight works!"],
        [(PilotId.Rivet, CrewCue.KillStolen)] = ["Oh. You got him. That's fine. Really.", "Good shot! I was about to. Probably."],
        [(PilotId.Rivet, CrewCue.RescuePlea)] = ["{lead}! He's on me! Get him off! Please!", "Bandit on my tail! My shields weren't built for this!"],
        [(PilotId.Rivet, CrewCue.RescueHit)] = ["Hull breach! Small one! Getting bigger!", "I'm hit! The left stabiliser's gone wobbly!"],
        [(PilotId.Rivet, CrewCue.Rescued)] = ["Thank you! I'll tune up your ship for free!", "You saved me! I'll name a wrench after you!"],
        [(PilotId.Rivet, CrewCue.RescueEscaped)] = ["I lost him! By myself! Don't do that again!", "Made it. My heart's going faster than my engine."],
        [(PilotId.Rivet, CrewCue.PullingOut)] = ["Damage critical! I'm pulling out! Sorry!", "Too many warning lights! Heading back to fix it!"],
        [(PilotId.Rivet, CrewCue.Assist)] = ["Got one! The targeting upgrade works!", "I'll cover you, {lead}! Hold still! Not that still!"],
        [(PilotId.Rivet, CrewCue.PlayerCrashed)] = ["{lead}! No no no! Pull up!", "{lead}'s going down! I just fixed that ship!"],

        // ================================================================================================
        // End of a level: the lead calls the wings in, each reports, and the lead takes them home
        // ================================================================================================
        [(PilotId.Grizz, CrewCue.Victory)] = ["That's it. All wings, form on me and report.", "Target's down. Form up and sound off."],
        [(PilotId.Grizz, CrewCue.HeadHome)] = ["Good hunting. Hit the burners, we're going home.", "Done here. Full boost, follow me."],
        [(PilotId.Grizz, CrewCue.StatusGood)] = ["Grizz. Not a scratch. Too easy.", "Grizz here. Fine. Hungry for more."],
        [(PilotId.Grizz, CrewCue.StatusDamaged)] = ["Grizz. Took some hits. Still flying.", "Grizz. Bit chewed up. Doesn't matter."],

        [(PilotId.Lizzie, CrewCue.Victory)] = ["We did it! Everyone form up and tell me you're all right.", "It's over! Form up, dears, and report in."],
        [(PilotId.Lizzie, CrewCue.HeadHome)] = ["Lovely work, everyone. Let's go home and put the kettle on.", "Boost together now. Home we go!"],
        [(PilotId.Lizzie, CrewCue.StatusGood)] = ["Lizzie here, all in one piece. Is everyone else?", "Lizzie. Right as rain, dear."],
        [(PilotId.Lizzie, CrewCue.StatusDamaged)] = ["Lizzie. A bit singed, but I'll be fine. Don't fuss.", "Lizzie here. Scuffed, but flying."],

        [(PilotId.Pedro, CrewCue.Victory)] = ["Target eliminated, as predicted. Form up and report.", "Objective complete. Form up. Status reports, please."],
        [(PilotId.Pedro, CrewCue.HeadHome)] = ["Efficient. Mostly. Boost on my mark. Mark.", "Mission complete. Full burn for home."],
        [(PilotId.Pedro, CrewCue.StatusGood)] = ["Pedro. Undamaged, naturally.", "Pedro. Systems nominal. Unlike some of you."],
        [(PilotId.Pedro, CrewCue.StatusDamaged)] = ["Pedro. Damage within tolerances. Barely.", "Pedro. Hull compromised. I blame the plan."],

        [(PilotId.Maive, CrewCue.Victory)] = ["Ha! Flattened it! Form up and tell me how great I was!", "Done! Get over here, you lot, and report!"],
        [(PilotId.Maive, CrewCue.HeadHome)] = ["Right, home! Last one back buys the drinks!", "Full boost! Try to keep up!"],
        [(PilotId.Maive, CrewCue.StatusGood)] = ["Maive. Perfect, obviously.", "Maive here. Not a mark on me. Ha!"],
        [(PilotId.Maive, CrewCue.StatusDamaged)] = ["Maive. Got scratched. Somebody's paying for that.", "Maive. Dented. It's fine! Don't look at it!"],

        [(PilotId.Sable, CrewCue.Victory)] = ["That's done. All wings, form up and report.", "Nicely flown. Form up, status reports."],
        [(PilotId.Sable, CrewCue.HeadHome)] = ["Everyone home. Boost, and stay together.", "That's the job. Let's go home."],
        [(PilotId.Sable, CrewCue.StatusGood)] = ["Sable. All green.", "Sable here. Fine. Good work, {lead}."],
        [(PilotId.Sable, CrewCue.StatusDamaged)] = ["Sable. Took a few. My fault. Still flying.", "Sable. Damaged, but I'll make it home."],

        [(PilotId.Rook, CrewCue.Victory)] = ["And that's how it's done! Form up, scores in!", "Down it goes! Form up and report, team!"],
        [(PilotId.Rook, CrewCue.HeadHome)] = ["Victory lap! Full boost!", "Scoreboard's closed. Burners on, let's go!"],
        [(PilotId.Rook, CrewCue.StatusGood)] = ["Rook. Flawless. Again.", "Rook here. Clean sheet. Write it down."],
        [(PilotId.Rook, CrewCue.StatusDamaged)] = ["Rook. Took a couple. Still counts as a win.", "Rook. Bit banged up. Don't tell anyone."],

        [(PilotId.Brock, CrewCue.Victory)] = ["Good. It's down. Form up and report in.", "That'll do. Wings, form on me, status."],
        [(PilotId.Brock, CrewCue.HeadHome)] = ["Well flown, all of you. Boost for home.", "Job's done. Let's go home before anything else turns up."],
        [(PilotId.Brock, CrewCue.StatusGood)] = ["Brock. Fine. Old ship's still got it.", "Brock here. All good."],
        [(PilotId.Brock, CrewCue.StatusDamaged)] = ["Brock. Took some hits. Been worse.", "Brock. Damaged but steady."],

        [(PilotId.Rivet, CrewCue.Victory)] = ["It's down! It's really down! Form up, everyone report!", "We won! Okay! Form up, tell me what's broken!"],
        [(PilotId.Rivet, CrewCue.HeadHome)] = ["Boost for home! Gently! Please!", "Okay, full burn! I'll check the engines after!"],
        [(PilotId.Rivet, CrewCue.StatusGood)] = ["Rivet. All systems green! I checked twice.", "Rivet here. Nothing's on fire!"],
        [(PilotId.Rivet, CrewCue.StatusDamaged)] = ["Rivet. Hull at forty percent. I can fix it. Probably.", "Rivet. Something's rattling. Lots of things."],
    };

    /// <summary>Every (pilot, cue) pair that has lines.</summary>
    public static IEnumerable<(PilotId Member, CrewCue Cue)> Keys => _lines.Keys;

    /// <summary>Cues every pilot needs lines for when flying as a wingmate.</summary>
    public static IReadOnlyList<CrewCue> WingmateCues { get; } =
    [
        CrewCue.ChaseStart, CrewCue.ChaseGotIt, CrewCue.KillStolen, CrewCue.RescuePlea, CrewCue.RescueHit,
        CrewCue.Rescued, CrewCue.RescueEscaped, CrewCue.PullingOut, CrewCue.Assist, CrewCue.PlayerCrashed,
        CrewCue.CheckIn, CrewCue.BogeyOnSix, CrewCue.TailReminder, CrewCue.Overshot,
        CrewCue.StatusGood, CrewCue.StatusDamaged,
    ];

    /// <summary>Cues every pilot needs lines for when leading.</summary>
    public static IReadOnlyList<CrewCue> LeadCues { get; } = [CrewCue.Intro, CrewCue.FormUp, CrewCue.Respawned, CrewCue.Victory, CrewCue.HeadHome];

    /// <summary>All the variants for a pilot and cue, with <see cref="LeadToken"/> unfilled (empty if none).</summary>
    public static IReadOnlyList<string> Variants(PilotId member, CrewCue cue) =>
        _lines.TryGetValue((member, cue), out string[]? lines) ? lines : [];

    /// <summary>Fills in the lead's name.</summary>
    public static string Fill(string line, string leadName) => line.Replace(LeadToken, leadName, StringComparison.Ordinal);

    /// <summary>Picks a variant at random with the lead's name filled in, or null if the pilot has nothing for this cue.</summary>
    public static string? Pick(PilotId member, CrewCue cue, Random random, string leadName = "Grizz")
    {
        IReadOnlyList<string> lines = Variants(member, cue);
        return lines.Count == 0 ? null : Fill(lines[random.Next(lines.Count)], leadName);
    }
}
