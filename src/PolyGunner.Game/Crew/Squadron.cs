using PolyGunner.Game.Combat;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Crew;

/// <summary>
/// The crew: the three wingmates, the comms channel and the crew events. Runs the scripted chases and
/// rescues from the level's cue list, sends a wingmate in to help now and then, and has the crew react
/// when the player goes down. Pure simulation; update it after the ship and combat each step.
/// </summary>
public sealed class Squadron
{
    private const float FirstAssistDelay = 25f;
    private const float AssistIntervalMin = 30f;
    private const float AssistIntervalMax = 45f;
    private const float AssistRetry = 1.5f;

    /// <summary>A cue that can't start this far past its distance (an event overran it) is skipped.</summary>
    private const float CueLateLimit = 1200f;

    private readonly List<CrewEventCue> _cues;
    private readonly List<Wingmate> _wingmates;
    private readonly Random _random;
    private int _nextCue;
    private float _assistTimer = FirstAssistDelay;

    /// <summary>Creates the squad with a cue list for the level.</summary>
    public Squadron(IEnumerable<CrewEventCue> cues, int seed = 7)
    {
        _cues = cues.OrderBy(c => c.At).ToList();
        _wingmates = Roster.Wingmates.Select(m => new Wingmate(m)).ToList();
        _random = new Random(seed);
    }

    public IReadOnlyList<Wingmate> Wingmates => _wingmates;

    public IReadOnlyList<CrewEventCue> Cues => _cues;

    /// <summary>The radio.</summary>
    public CommsChannel Comms { get; } = new();

    /// <summary>The event in progress, if any.</summary>
    public CrewEvent? ActiveEvent { get; private set; }

    /// <summary>When false, scripted events and assists are paused (debug).</summary>
    public bool EventsEnabled { get; set; } = true;

    /// <summary>When false, wingmates never drop in to help on their own.</summary>
    public bool AssistsEnabled { get; set; } = true;

    /// <summary>The wingmate who needs help right now, if any (the HUD marks them).</summary>
    public CrewMember? InTrouble => ActiveEvent is { WingmateInTrouble: true } e ? e.Wingmate.Member : null;

    /// <summary>A wingmate by name.</summary>
    public Wingmate Get(CrewMember member) => _wingmates.First(w => w.Member == member);

    /// <summary>Advances the crew one step. Call after the ship and combat have updated.</summary>
    public void Update(float deltaSeconds, PlayerShip ship, CombatWorld combat)
    {
        ReactToShip(ship);

        if (EventsEnabled)
        {
            StartDueCues(ship, combat);
            UpdateAssists(deltaSeconds, ship, combat);
        }

        if (ActiveEvent is { } active)
        {
            active.Update(deltaSeconds, ship, combat);
            if (active.IsFinished)
            {
                ActiveEvent = null;
            }
        }

        foreach (Wingmate wingmate in _wingmates)
        {
            wingmate.Update(deltaSeconds);
        }

        Comms.Update(deltaSeconds, combat.Sounds);
    }

    /// <summary>
    /// Starts an event now (debug keys, tests). Ends any event in progress first. Returns false if no
    /// wingmate is left to take part, or an assist has no target.
    /// </summary>
    public bool Trigger(CrewEventKind kind, PlayerShip ship, CombatWorld combat, CrewMember? who = null)
    {
        ActiveEvent?.Abort();
        ActiveEvent = null;
        return StartEvent(kind, who ?? Roster.Wingmates[_random.Next(Roster.Wingmates.Count)], ship, combat);
    }

    /// <summary>Puts a line from <paramref name="member"/> on the radio, if they have one for <paramref name="cue"/>.</summary>
    public void Say(CrewMember member, CrewCue cue, CommsPriority priority)
    {
        if (CrewLines.Pick(member, cue, _random) is { } text)
        {
            Comms.Say(new CommsLine(member, cue, text, priority));
        }
    }

    /// <summary>New run: everyone back to full health and the cue list rewound to <paramref name="distance"/>.</summary>
    public void Reset(float distance = 0f)
    {
        ActiveEvent?.Abort();
        ActiveEvent = null;
        foreach (Wingmate wingmate in _wingmates)
        {
            wingmate.Reset();
        }

        Comms.Clear();
        _nextCue = _cues.FindIndex(c => c.At >= distance);
        if (_nextCue < 0)
        {
            _nextCue = _cues.Count;
        }

        _assistTimer = FirstAssistDelay;
    }

    // ---- Reactions -------------------------------------------------------------------------------

    private void ReactToShip(PlayerShip ship)
    {
        if (ship.Events.HasFlag(ShipEvents.Crashed))
        {
            // Someone shouts as the ship goes down; whoever is on screen gets first say.
            Wingmate? speaker = ActiveEvent is { Wingmate.IsOut: false } e ? e.Wingmate : RandomAlive();
            if (speaker is not null)
            {
                Say(speaker.Member, CrewCue.PlayerCrashed, CommsPriority.Critical);
            }
        }

        if (ship.Events.HasFlag(ShipEvents.Respawned))
        {
            Say(CrewMember.Wolf, CrewCue.Respawned, CommsPriority.Reaction);
        }
    }

    // ---- Scripted cues ---------------------------------------------------------------------------

    private void StartDueCues(PlayerShip ship, CombatWorld combat)
    {
        while (_nextCue < _cues.Count && ship.RailDistance >= _cues[_nextCue].At)
        {
            CrewEventCue cue = _cues[_nextCue];

            if (cue.Kind == CrewEventKind.Intro)
            {
                Say(CrewMember.Wolf, CrewCue.Intro, CommsPriority.Reaction);
                _nextCue++;
                continue;
            }

            // Wait for the current event to finish (and for the player to be flying), unless it's far too late.
            if (ship.RailDistance - cue.At > CueLateLimit)
            {
                _nextCue++;
                continue;
            }

            if (ActiveEvent is not null || !ship.IsFlying)
            {
                return;
            }

            StartEvent(cue.Kind, cue.Who, ship, combat);
            _nextCue++;
        }
    }

    // ---- Assists ---------------------------------------------------------------------------------

    private void UpdateAssists(float deltaSeconds, PlayerShip ship, CombatWorld combat)
    {
        if (!AssistsEnabled || ActiveEvent is not null || !ship.IsFlying)
        {
            return;
        }

        _assistTimer -= deltaSeconds;
        if (_assistTimer > 0f)
        {
            return;
        }

        if (AssistEvent.ChooseTarget(combat.Enemies, ship) is null || RandomAlive() is not { } wingmate)
        {
            _assistTimer = AssistRetry;
            return;
        }

        StartEvent(CrewEventKind.Assist, wingmate.Member, ship, combat);
        _assistTimer = AssistIntervalMin + (_random.NextSingle() * (AssistIntervalMax - AssistIntervalMin));
    }

    // ---- Helpers ---------------------------------------------------------------------------------

    private bool StartEvent(CrewEventKind kind, CrewMember preferred, PlayerShip ship, CombatWorld combat)
    {
        Wingmate? wingmate = _wingmates.FirstOrDefault(w => w.Member == preferred && !w.IsOut) ?? RandomAlive();
        if (wingmate is null)
        {
            return false;
        }

        switch (kind)
        {
            case CrewEventKind.Chase:
                ActiveEvent = new ChaseEvent(this, wingmate, ship, combat, _random);
                return true;

            case CrewEventKind.Rescue:
                ActiveEvent = new RescueEvent(this, wingmate, ship, combat, _random);
                return true;

            case CrewEventKind.Assist:
                if (AssistEvent.ChooseTarget(combat.Enemies, ship) is not { } target)
                {
                    return false;
                }

                ActiveEvent = new AssistEvent(this, wingmate, ship, target, _random);
                return true;

            default:
                Say(CrewMember.Wolf, CrewCue.Intro, CommsPriority.Reaction);
                return true;
        }
    }

    private Wingmate? RandomAlive()
    {
        List<Wingmate> alive = _wingmates.Where(w => !w.IsOut).ToList();
        return alive.Count == 0 ? null : alive[_random.Next(alive.Count)];
    }
}
