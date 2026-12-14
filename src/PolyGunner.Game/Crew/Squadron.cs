using PolyGunner.Game.Combat;
using PolyGunner.Game.Enemies;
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

    /// <summary>A scripted assist with nothing to shoot lapses this far past its point.</summary>
    private const float AssistLateLimit = 300f;

    /// <summary>Gap before the crew warn about another chaser on the player's tail.</summary>
    private const float TailCalloutCooldown = 10f;

    /// <summary>How long a chaser can sit on the player's tail before someone nags them to brake.</summary>
    private const float TailReminderAfter = 6f;

    private const float OvershotCalloutCooldown = 6f;

    private readonly List<CrewEventCue> _cues;
    private readonly List<Wingmate> _wingmates;
    private readonly Random _random;
    private readonly Queue<(PilotId Member, CrewCue Cue)> _rollCall = new();
    private int _nextCue;
    private float _assistTimer = FirstAssistDelay;
    private float _tailCalloutTimer;
    private float _overshotCalloutTimer;
    private float _tailedFor;

    /// <summary>Creates the squad with a cue list for the level.</summary>
    /// <param name="cues">The level's crew cues.</param>
    /// <param name="seed">Random seed.</param>
    /// <param name="squad">Who is flying (the default squad if null).</param>
    public Squadron(IEnumerable<CrewEventCue> cues, int seed = 7, SquadSetup? squad = null)
    {
        Squad = squad ?? SquadSetup.Default;
        // Cues written for a squad slot ("Wingmate 2") go to whoever is flying it.
        _cues = cues.Select(c => c with { Who = Squad.Resolve(c.Who) }).OrderBy(c => c.At).ToList();
        _wingmates = Squad.Wingmates.Select(m => new Wingmate(m)).ToList();
        _random = new Random(seed);
    }

    /// <summary>Who is flying.</summary>
    public SquadSetup Squad { get; }

    /// <summary>The player's pilot.</summary>
    public PilotId Lead => Squad.Lead;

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
    public PilotId? InTrouble => ActiveEvent is { WingmateInTrouble: true } e ? e.Wingmate.Member : null;

    /// <summary>A wingmate by name.</summary>
    public Wingmate Get(PilotId member) => _wingmates.First(w => w.Member == member);

    /// <summary>Advances the crew one step. Call after the ship and combat have updated.</summary>
    public void Update(float deltaSeconds, PlayerShip ship, CombatWorld combat)
    {
        ReactToShip(ship);
        ContinueRollCall();
        CallOutChasers(deltaSeconds, ship, combat);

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
    public bool Trigger(CrewEventKind kind, PlayerShip ship, CombatWorld combat, PilotId? who = null)
    {
        ActiveEvent?.Abort();
        ActiveEvent = null;
        return StartEvent(kind, who ?? Squad.Wingmates[_random.Next(Squad.Wingmates.Count)], ship, combat);
    }

    /// <summary>
    /// The fighting's over: ends any event in progress and stops scripted events and assists, so the squad is free
    /// to form up.
    /// </summary>
    public void StandDown()
    {
        ActiveEvent?.Abort();
        ActiveEvent = null;
        EventsEnabled = false;
        _rollCall.Clear();
    }

    /// <summary>
    /// Queues lines to go out one after another, each once the one before has been read (like the roll call).
    /// Lines from wingmates who are out are skipped.
    /// </summary>
    public void QueueLines(IEnumerable<(PilotId Member, CrewCue Cue)> lines)
    {
        _rollCall.Clear();
        foreach ((PilotId member, CrewCue cue) in lines)
        {
            _rollCall.Enqueue((member, cue));
        }
    }

    /// <summary>Sends a wingmate to help if nobody is busy and there's something to shoot. Returns true if one went.</summary>
    public bool TryAssist(PlayerShip ship, CombatWorld combat)
    {
        if (ActiveEvent is not null || !ship.IsFlying || RandomAlive() is not { } wingmate)
        {
            return false;
        }

        return StartEvent(CrewEventKind.Assist, wingmate.Member, ship, combat);
    }

    /// <summary>Puts a line from <paramref name="member"/> on the radio, if they have one for <paramref name="cue"/>.</summary>
    public void Say(PilotId member, CrewCue cue, CommsPriority priority)
    {
        if (CrewLines.Pick(member, cue, _random, Roster.Profile(Lead).SpokenName) is { } text)
        {
            Comms.Say(new CommsLine(member, cue, text, priority));
        }
    }

    /// <summary>
    /// Rewinds the cue list to <paramref name="distance"/> and restores the wingmates: to the given health
    /// (a checkpoint or the run so far), or to full health when <paramref name="health"/> is null.
    /// Kills are kept when restoring from a checkpoint.
    /// </summary>
    public void Reset(float distance = 0f, IReadOnlyDictionary<PilotId, int>? health = null)
    {
        ActiveEvent?.Abort();
        ActiveEvent = null;
        foreach (Wingmate wingmate in _wingmates)
        {
            if (health is not null && health.TryGetValue(wingmate.Member, out int hp))
            {
                int kills = wingmate.Kills;
                wingmate.Restore(hp);
                wingmate.Kills = kills;
            }
            else
            {
                wingmate.Reset();
            }
        }

        Comms.Clear();
        _rollCall.Clear();
        _tailCalloutTimer = 0f;
        _overshotCalloutTimer = 0f;
        _tailedFor = 0f;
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
            Say(Lead, CrewCue.Respawned, CommsPriority.Reaction);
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
                StartRollCall();
                _nextCue++;
                continue;
            }

            if (cue.Kind == CrewEventKind.Assist)
            {
                // A scripted assist waits briefly for something to shoot, then lapses.
                if (ship.RailDistance - cue.At > AssistLateLimit || (cue.Anyone || !Squad.Wingmates.Contains(cue.Who) ? RandomAlive() is null : Get(cue.Who).IsOut))
                {
                    _nextCue++;
                    continue;
                }

                if (ActiveEvent is not null || !ship.IsFlying || AssistEvent.ChooseTarget(combat.Enemies, ship) is null)
                {
                    return;
                }

                StartEvent(CrewEventKind.Assist, cue.Anyone ? RandomAlive()!.Member : cue.Who, ship, combat);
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

    private bool StartEvent(CrewEventKind kind, PilotId preferred, PlayerShip ship, CombatWorld combat)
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
                StartRollCall();
                return true;
        }
    }

    // ---- Roll call ------------------------------------------------------------------------------

    /// <summary>True while the start-of-level check-ins are still going.</summary>
    public bool IsRollCallActive => _rollCall.Count > 0;

    /// <summary>
    /// The lead asks the wings to check in; each wingmate still flying answers in a random order, in character,
    /// then the lead signs off. The lines are fed to the radio one at a time (see <see cref="ContinueRollCall"/>)
    /// so they never go stale in the queue, and anything urgent still gets through in between.
    /// </summary>
    private void StartRollCall()
    {
        _rollCall.Clear();
        Say(Lead, CrewCue.Intro, CommsPriority.Reaction);

        foreach (Wingmate wingmate in _wingmates.Where(w => !w.IsOut).OrderBy(_ => _random.Next()))
        {
            _rollCall.Enqueue((wingmate.Member, CrewCue.CheckIn));
        }

        _rollCall.Enqueue((Lead, CrewCue.FormUp));
    }

    /// <summary>Queues the next check-in once the line on air has finished typing and nothing else is waiting.</summary>
    private void ContinueRollCall()
    {
        if (_rollCall.Count == 0 || Comms.QueuedCount > 0 || (Comms.Current is not null && !Comms.IsHolding))
        {
            return;
        }

        (PilotId member, CrewCue cue) = _rollCall.Dequeue();
        if (member == Lead || !Get(member).IsOut)
        {
            Say(member, cue, CommsPriority.Reaction);
        }
    }

    // ---- Chasers on the player's tail -------------------------------------------------------------

    /// <summary>
    /// A wingmate shouts when a chaser gets on the player's tail and tells them to brake, nags if it stays
    /// there, and cheers when the player makes it overshoot.
    /// </summary>
    private void CallOutChasers(float deltaSeconds, PlayerShip ship, CombatWorld combat)
    {
        _tailCalloutTimer -= deltaSeconds;
        _overshotCalloutTimer -= deltaSeconds;

        if (!ship.IsFlying)
        {
            _tailedFor = 0f;
            return;
        }

        ChaserEvents events = combat.LastStep.Chasers;
        if (events.HasFlag(ChaserEvents.OnTail) && _tailCalloutTimer <= 0f && RandomAlive() is { } warner)
        {
            Say(warner.Member, CrewCue.BogeyOnSix, CommsPriority.Urgent);
            _tailCalloutTimer = TailCalloutCooldown;
            _tailedFor = 0f;
        }

        if (events.HasFlag(ChaserEvents.Overshot) && _overshotCalloutTimer <= 0f && RandomAlive() is { } cheerer)
        {
            Say(cheerer.Member, CrewCue.Overshot, CommsPriority.Reaction);
            _overshotCalloutTimer = OvershotCalloutCooldown;
        }

        bool tailed = combat.ChasersBehind.Any(c => c.State == TailState.Tailing);
        _tailedFor = tailed ? _tailedFor + deltaSeconds : 0f;
        if (_tailedFor > TailReminderAfter && RandomAlive() is { } nagger)
        {
            Say(nagger.Member, CrewCue.TailReminder, CommsPriority.Urgent);
            _tailedFor = -4f; // and again ten seconds later if they still haven't braked
        }
    }

    private Wingmate? RandomAlive()
    {
        List<Wingmate> alive = _wingmates.Where(w => !w.IsOut).ToList();
        return alive.Count == 0 ? null : alive[_random.Next(alive.Count)];
    }
}
