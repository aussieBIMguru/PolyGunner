using PolyGunner.Game.Audio;
using PolyGunner.Game.Crew;

namespace PolyGunner.Game.Dogfight;

/// <summary>A line said during a dogfight, with the cue that prompted it (a <see cref="CrewCue"/>, <see cref="AceCue"/> or <see cref="SquadDogfightCue"/>).</summary>
/// <param name="Speaker">Who said it.</param>
/// <param name="Cue">Why.</param>
/// <param name="Text">What they said.</param>
public sealed record DogfightLine(PilotId Speaker, Enum Cue, string Text);

/// <summary>
/// The radio during a dogfight. Opens with the squad's roll call and the rival aces announcing themselves, then reacts
/// to the fight: aces taunt now and then and when they hit the lead, complain when hurt and say their piece as they
/// go down; wingmates warn of bandits on the lead's six, cheer an overshoot, call for help, brag about kills, and
/// shout when the lead or one of their own goes down. Pure; update it after the <see cref="DogfightWorld"/>.
/// </summary>
public sealed class DogfightComms
{
    private const float TauntIntervalMin = 13f;
    private const float TauntIntervalMax = 21f;
    private const float FirstTauntDelay = 16f;
    private const float HitTauntCooldown = 7f;
    private const float HitTauntChance = 0.45f;
    private const float TailCalloutAfter = 1.2f;
    private const float TailCalloutCooldown = 12f;
    private const float TailReminderAfter = 6f;
    private const float OvershotCooldown = 8f;
    private const float RescuePleaCooldown = 18f;
    private const float RescueWindow = 12f;
    private const int OpeningAceIntros = 2;

    private readonly SquadSetup _squad;
    private readonly Random _random;
    private readonly Queue<(PilotId Speaker, Enum Cue)> _sequence = new();
    private readonly List<DogfightLine> _history = [];
    private readonly HashSet<Fighter> _hurt = [];
    private readonly HashSet<Fighter> _tailingPlayer = [];
    private readonly Dictionary<Fighter, float> _pleaCooldown = [];
    private readonly Dictionary<Fighter, (Fighter Ace, float At)> _pleas = [];
    private float _clock;
    private float _tauntTimer = FirstTauntDelay;
    private float _hitTauntCooldown;
    private float _tailedFor;
    private float _tailCalloutCooldown;
    private float _overshotCooldown;

    /// <summary>Creates the radio for a squad.</summary>
    public DogfightComms(SquadSetup squad, int seed = 5)
    {
        _squad = squad;
        _random = new Random(seed);
    }

    /// <summary>The radio the comms window shows.</summary>
    public CommsChannel Channel { get; } = new();

    /// <summary>Lines said so far (tests and logs).</summary>
    public IReadOnlyList<DogfightLine> History => _history;

    /// <summary>True while the scripted opening (roll call and ace introductions) is still being fed to the radio.</summary>
    public bool IsOpening => _sequence.Count > 0;

    /// <summary>True if <paramref name="speaker"/> has said a line for <paramref name="cue"/>.</summary>
    public bool Said(PilotId speaker, Enum cue) => _history.Any(l => l.Speaker == speaker && l.Cue.Equals(cue));

    private string LeadName => Roster.Profile(_squad.Lead).SpokenName;

    /// <summary>
    /// The opening: the lead asks for a check-in, the aces' leader breaks in on the channel, the wingmates in the fight
    /// answer, the lead signs off, and one more ace has their say.
    /// </summary>
    public void Start(DogfightWorld world)
    {
        _sequence.Clear();
        List<Fighter> aces = [.. world.Aces];

        // The lead calls for a check-in and the Fang leader cuts in on the channel before anyone can answer.
        _sequence.Enqueue((_squad.Lead, CrewCue.Intro));
        if (aces.Count == 0 && world.BenchedAces.Count > 0)
        {
            // The Fangship: the aces are still aboard, but their leader gets a word in from the bridge.
            _sequence.Enqueue((world.BenchedAces[0].Pilot, AceCue.Intro));
            aces = [];
        }

        if (aces.Count > 0)
        {
            _sequence.Enqueue((aces[0].Pilot, AceCue.Intro));
        }

        foreach (Fighter wingmate in world.Wingmates.OrderBy(_ => _random.Next()))
        {
            _sequence.Enqueue((wingmate.Pilot, CrewCue.CheckIn));
        }

        _sequence.Enqueue((_squad.Lead, CrewCue.FormUp));
        foreach (Fighter ace in aces.Skip(1).OrderBy(_ => _random.Next()).Take(OpeningAceIntros - 1))
        {
            _sequence.Enqueue((ace.Pilot, AceCue.Intro));
        }
    }

    /// <summary>The lead calls the win.</summary>
    public void Victory() => SayLead(SquadDogfightCue.Victory, CommsPriority.Urgent);

    /// <summary>Advances the radio and reacts to this step's fight. Call after the world has updated.</summary>
    public void Update(float deltaSeconds, DogfightWorld world, SoundQueue sounds)
    {
        _clock += deltaSeconds;
        ContinueSequence(world);
        ReactToEvents(world);
        TauntNowAndThen(deltaSeconds, world);
        WatchPlayersTail(deltaSeconds, world);
        Channel.Update(deltaSeconds, sounds);
    }

    // ---- The opening --------------------------------------------------------------------------------

    /// <summary>Feeds the next scripted line once the one on air has finished typing and nothing else is waiting.</summary>
    private void ContinueSequence(DogfightWorld world)
    {
        if (_sequence.Count == 0 || Channel.QueuedCount > 0 || (Channel.Current is not null && !Channel.IsHolding))
        {
            return;
        }

        (PilotId speaker, Enum cue) = _sequence.Dequeue();
        Fighter? fighter = world.Fighters.FirstOrDefault(f => f.Pilot == speaker);
        if (fighter is not null && !fighter.IsFlying && !fighter.IsPlayer)
        {
            return; // shot down before they got a word in
        }

        switch (cue)
        {
            case AceCue ace:
                SayAce(speaker, ace, CommsPriority.Reaction);
                break;
            case CrewCue crew:
                SayCrew(speaker, crew, CommsPriority.Reaction);
                break;
        }
    }

    // ---- Reactions ----------------------------------------------------------------------------------

    private void ReactToEvents(DogfightWorld world)
    {
        foreach (DogfightEvent e in world.Events)
        {
            switch (e.Kind)
            {
                case DogfightEventKind.Downed or DogfightEventKind.Hit when e.Subject.IsDrone:
                    break; // drones have nothing to say

                case DogfightEventKind.AceJoined:
                    SayAce(e.Subject.Pilot, AceCue.Intro, CommsPriority.Urgent);
                    break;

                case DogfightEventKind.TurretDown when e.Subject.IsPlayer && _random.NextSingle() < 0.35f:
                    if (RandomAlive(world) is { } cheerer)
                    {
                        SayCrew(cheerer.Pilot, CrewCue.Assist, CommsPriority.Banter);
                    }

                    break;

                case DogfightEventKind.TractorLocked:
                    if (RandomAlive(world) is { } warner)
                    {
                        SayCrew(warner.Pilot, CrewCue.BogeyOnSix, CommsPriority.Critical);
                    }

                    break;

                case DogfightEventKind.Downed when e.Subject.IsPlayer:
                    if (RandomAlive(world) is { } shouter)
                    {
                        SayCrew(shouter.Pilot, CrewCue.PlayerCrashed, CommsPriority.Critical);
                    }

                    break;

                case DogfightEventKind.Respawned:
                    SayCrew(_squad.Lead, CrewCue.Respawned, CommsPriority.Reaction);
                    break;

                case DogfightEventKind.Downed when e.Subject.Side == FighterSide.Rivals:
                    OnAceDown(world, e.Subject, e.Other);
                    break;

                case DogfightEventKind.Downed:
                    SayCrew(e.Subject.Pilot, CrewCue.PullingOut, CommsPriority.Critical);
                    break;

                case DogfightEventKind.Hit when e.Subject.IsPlayer && e.Other is { Side: FighterSide.Rivals } shooter:
                    if (_hitTauntCooldown <= _clock && _random.NextSingle() < HitTauntChance)
                    {
                        SayAce(shooter.Pilot, AceCue.Taunt, CommsPriority.Reaction);
                        _hitTauntCooldown = _clock + HitTauntCooldown;
                    }

                    break;

                case DogfightEventKind.Hit when e.Subject.Side == FighterSide.Rivals:
                    if (e.Subject.Health * 2 <= e.Subject.MaxHealth && _hurt.Add(e.Subject) && _random.NextSingle() < 0.7f)
                    {
                        SayAce(e.Subject.Pilot, AceCue.Hurt, CommsPriority.Reaction);
                    }

                    break;

                case DogfightEventKind.Hit when e.Subject.Side == FighterSide.Squad && !e.Subject.IsPlayer:
                    MaybePlead(world, e.Subject);
                    break;
            }
        }
    }

    /// <summary>An ace is going down: their last words, then the squad's reaction to who got them.</summary>
    private void OnAceDown(DogfightWorld world, Fighter ace, Fighter? killer)
    {
        SayAce(ace.Pilot, AceCue.Defeat, CommsPriority.Urgent);
        _tailingPlayer.Remove(ace);

        if (killer is null || world.AllAcesDown)
        {
            return;
        }

        if (!killer.IsPlayer)
        {
            SayCrew(killer.Pilot, _random.Next(2) == 0 ? CrewCue.Assist : CrewCue.ChaseGotIt, CommsPriority.Reaction);
            return;
        }

        // The lead got it: thanks from a wingmate it was chasing, or a grumble from one who had it lined up.
        Fighter? rescued = _pleas
            .Where(p => p.Value.Ace == ace && _clock - p.Value.At <= RescueWindow && p.Key.IsFlying)
            .Select(p => p.Key)
            .FirstOrDefault();
        if (rescued is not null)
        {
            SayCrew(rescued.Pilot, CrewCue.Rescued, CommsPriority.Reaction);
            _pleas.Remove(rescued);
            return;
        }

        Fighter? robbed = world.Wingmates.FirstOrDefault(w =>
            w.IsFlying && world.BrainOf(w)?.Target == ace && DogfightGeometry.IsInFront(w, ace, 160f, 0.8f));
        if (robbed is not null && _random.NextSingle() < 0.5f)
        {
            SayCrew(robbed.Pilot, CrewCue.KillStolen, CommsPriority.Reaction);
        }
    }

    /// <summary>A wingmate taking hits with an ace on its tail, and past half its hull, calls for help.</summary>
    private void MaybePlead(DogfightWorld world, Fighter wingmate)
    {
        if (wingmate.Health * 2 > wingmate.MaxHealth || _pleaCooldown.GetValueOrDefault(wingmate) > _clock)
        {
            return;
        }

        Fighter? chaser = world.OnTailOf(wingmate).FirstOrDefault();
        if (chaser is null)
        {
            return;
        }

        SayCrew(wingmate.Pilot, CrewCue.RescuePlea, CommsPriority.Urgent);
        _pleaCooldown[wingmate] = _clock + RescuePleaCooldown;
        _pleas[wingmate] = (chaser, _clock);
    }

    /// <summary>Now and then an ace still in the fight goads the lead.</summary>
    private void TauntNowAndThen(float deltaSeconds, DogfightWorld world)
    {
        _tauntTimer -= deltaSeconds;
        if (_tauntTimer > 0f)
        {
            return;
        }

        _tauntTimer = TauntIntervalMin + (_random.NextSingle() * (TauntIntervalMax - TauntIntervalMin));
        List<Fighter> aces = [.. world.Aces.Where(a => a.IsFlying)];
        if (aces.Count > 0 && world.Player.IsFlying)
        {
            SayAce(aces[_random.Next(aces.Count)].Pilot, AceCue.Taunt, CommsPriority.Banter);
        }
    }

    /// <summary>
    /// An ace settles on the lead's six: a wingmate warns them, nags if it stays there, and cheers if the lead makes it
    /// overshoot into their sights.
    /// </summary>
    private void WatchPlayersTail(float deltaSeconds, DogfightWorld world)
    {
        Fighter player = world.Player;
        if (!player.IsFlying || world.IsTurningAround)
        {
            _tailedFor = 0f;
            _tailingPlayer.Clear();
            return;
        }

        List<Fighter> onTail = [.. world.Aces.Where(a => DogfightGeometry.IsOnTail(a, player, world.Tuning.TailRange))];

        // Overshoot: an ace that was on the lead's tail is now in front of the nose.
        foreach (Fighter ace in _tailingPlayer.ToList())
        {
            if (!ace.IsFlying)
            {
                _tailingPlayer.Remove(ace);
            }
            else if (DogfightGeometry.IsInFront(player, ace, 110f, 0.75f))
            {
                _tailingPlayer.Remove(ace);
                if (_overshotCooldown <= _clock && RandomAlive(world) is { } cheerer)
                {
                    SayCrew(cheerer.Pilot, CrewCue.Overshot, CommsPriority.Reaction);
                    _overshotCooldown = _clock + OvershotCooldown;
                }
            }
        }

        foreach (Fighter ace in onTail)
        {
            _tailingPlayer.Add(ace);
        }

        if (onTail.Count == 0)
        {
            _tailedFor = 0f;
            return;
        }

        float before = _tailedFor;
        _tailedFor += deltaSeconds;
        if (before < TailCalloutAfter && _tailedFor >= TailCalloutAfter && _tailCalloutCooldown <= _clock && RandomAlive(world) is { } warner)
        {
            SayCrew(warner.Pilot, CrewCue.BogeyOnSix, CommsPriority.Urgent);
            _tailCalloutCooldown = _clock + TailCalloutCooldown;
        }

        if (_tailedFor >= TailCalloutAfter + TailReminderAfter && RandomAlive(world) is { } nagger)
        {
            SayCrew(nagger.Pilot, CrewCue.TailReminder, CommsPriority.Urgent);
            _tailedFor = TailCalloutAfter; // and again a while later if it's still there
        }
    }

    // ---- Saying things ------------------------------------------------------------------------------

    private void SayCrew(PilotId speaker, CrewCue cue, CommsPriority priority)
    {
        if (CrewLines.Pick(speaker, cue, _random, LeadName) is { } text)
        {
            Say(speaker, cue, cue, text, priority);
        }
    }

    private void SayAce(PilotId ace, AceCue cue, CommsPriority priority)
    {
        if (AceLines.Pick(ace, cue, _random, LeadName) is { } text)
        {
            Say(ace, cue, AceLines.CommsCue(cue), text, priority);
        }
    }

    private void SayLead(SquadDogfightCue cue, CommsPriority priority)
    {
        if (DogfightSquadLines.Pick(_squad.Lead, cue, _random) is { } text)
        {
            Say(_squad.Lead, cue, CrewCue.FormUp, text, priority);
        }
    }

    private void Say(PilotId speaker, Enum cue, CrewCue filedAs, string text, CommsPriority priority)
    {
        _history.Add(new DogfightLine(speaker, cue, text));
        Channel.Say(new CommsLine(speaker, filedAs, text, priority));
    }

    private Fighter? RandomAlive(DogfightWorld world)
    {
        List<Fighter> alive = [.. world.Wingmates.Where(w => w.IsFlying)];
        return alive.Count == 0 ? null : alive[_random.Next(alive.Count)];
    }
}
