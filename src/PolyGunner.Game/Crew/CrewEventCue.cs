namespace PolyGunner.Game.Crew;

/// <summary>Scripted crew moments.</summary>
public enum CrewEventKind
{
    /// <summary>The lead's opening call and the wingmates' check-ins. No ships, just comms.</summary>
    Intro,

    /// <summary>A bandit breaks past over the player's shoulder with a wingmate chasing it. Shoot it first, or let them have it.</summary>
    Chase,

    /// <summary>A wingmate crosses the screen with bandits on its tail. Shoot them off before it gets hurt.</summary>
    Rescue,

    /// <summary>A wingmate swoops in and shoots something for the player (unscripted; the squadron picks the moment).</summary>
    Assist,
}

/// <summary>A crew event placed along the level.</summary>
/// <param name="At">Rail distance where it starts.</param>
/// <param name="Kind">What happens.</param>
/// <param name="Who">Which wingmate it's written for: a squad slot ("Wingmate 1", see <see cref="SquadSetup.Slots"/>) or a
/// named pilot (another steps in if they're out or not in the squad).</param>
/// <param name="Anyone">For a scripted assist: any wingmate still flying will do.</param>
public readonly record struct CrewEventCue(float At, CrewEventKind Kind, PilotId Who = default, bool Anyone = false);

/// <summary>
/// Crew events for the test course: the lead's intro, then a chase or rescue about every eighth of the level, written
/// for squad slots so they suit whoever is flying.
/// </summary>
public static class TestCourseCrewEvents
{
    /// <summary>Builds the cue list for a rail of the given length.</summary>
    public static IReadOnlyList<CrewEventCue> Create(float railLength)
    {
        (CrewEventKind Kind, PilotId Who)[] plan =
        [
            (CrewEventKind.Chase, SquadSetup.WingmateSlot(2)),
            (CrewEventKind.Rescue, SquadSetup.WingmateSlot(0)),
            (CrewEventKind.Chase, SquadSetup.WingmateSlot(1)),
            (CrewEventKind.Rescue, SquadSetup.WingmateSlot(2)),
            (CrewEventKind.Chase, SquadSetup.WingmateSlot(0)),
            (CrewEventKind.Rescue, SquadSetup.WingmateSlot(1)),
            (CrewEventKind.Chase, SquadSetup.WingmateSlot(2)),
            (CrewEventKind.Rescue, SquadSetup.WingmateSlot(0)),
        ];

        // The roll call starts once the opening wipe has cleared (about two seconds in).
        var cues = new List<CrewEventCue> { new(80f, CrewEventKind.Intro, SquadSetup.LeadSlot) };
        for (int i = 0; i < plan.Length; i++)
        {
            float at = railLength * (i + 0.55f) / (plan.Length + 0.5f);
            cues.Add(new CrewEventCue(at, plan[i].Kind, plan[i].Who));
        }

        return cues;
    }
}
