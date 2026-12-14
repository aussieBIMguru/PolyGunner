using PolyGunner.Game.Crew;

namespace PolyGunner.Game.Flow;

/// <summary>
/// Puts a boss's pilot on the radio: an announcement as the fight starts, a taunt every so often and when the boss
/// lands a hit, a growl each time another chunk of its health goes, a line when it changes tack, and its dying words
/// when it's beaten (cutting in over anything else). Pure: it watches the fight and says lines on a
/// <see cref="CommsChannel"/>.
/// </summary>
public sealed class BossPilotDirector
{
    /// <summary>Least time between any two of the pilot's lines (the dying line ignores it).</summary>
    public const float LineCooldown = 5f;

    /// <summary>The share of the boss's health that has to go between "hurt" lines.</summary>
    public const float HurtStep = 0.15f;

    private const float TauntMin = 14f;
    private const float TauntMax = 20f;

    private readonly BossPilotData? _data;
    private readonly string _leadName;
    private readonly Random _random;
    private readonly Dictionary<BossPilotCue, int> _lastPick = [];
    private float _sinceLine = float.PositiveInfinity;
    private float _tauntTimer;
    private float _hurtMark = 1f;
    private bool _introduced;
    private bool _defeated;

    /// <summary>Creates the director for <paramref name="pilot"/> (null: a silent boss, and the director does nothing).</summary>
    public BossPilotDirector(PilotId? pilot, BossPilotData? data, string leadName = "Grizz", int seed = 5)
    {
        Pilot = pilot;
        _data = data;
        _leadName = leadName;
        _random = new Random(seed);
        _tauntTimer = TauntMin;
    }

    /// <summary>Who's talking, or null if the boss is silent.</summary>
    public PilotId? Pilot { get; }

    /// <summary>Lines said so far (tests).</summary>
    public int LinesSaid { get; private set; }

    /// <summary>Forgets the fight (a respawn before the boss, or a restart): the pilot will introduce themselves again.</summary>
    public void Reset()
    {
        _introduced = false;
        _defeated = false;
        _hurtMark = 1f;
        _tauntTimer = TauntMin;
        _sinceLine = float.PositiveInfinity;
    }

    /// <summary>
    /// Advances one step of a fight that's on.
    /// </summary>
    /// <param name="deltaSeconds">Step length.</param>
    /// <param name="comms">The radio.</param>
    /// <param name="fighting">True while the boss is up and fighting.</param>
    /// <param name="defeated">True once the boss has been beaten.</param>
    /// <param name="health">The boss's health, 0..1.</param>
    /// <param name="playerHitByBoss">True if the player took damage this step.</param>
    /// <param name="phaseCalled">True if the boss called out a change of phase this step.</param>
    public void Update(float deltaSeconds, CommsChannel comms, bool fighting, bool defeated, float health, bool playerHitByBoss, bool phaseCalled)
    {
        if (Pilot is not { } pilot)
        {
            return;
        }

        _sinceLine += deltaSeconds;

        if (defeated)
        {
            if (!_defeated && _introduced)
            {
                _defeated = true;
                Say(comms, pilot, BossPilotCue.Defeat, CommsPriority.Critical, force: true);
            }

            return;
        }

        if (!fighting)
        {
            return;
        }

        if (!_introduced)
        {
            _introduced = true;
            _hurtMark = health;
            Say(comms, pilot, BossPilotCue.Intro, CommsPriority.Urgent, force: true);
            return;
        }

        _tauntTimer -= deltaSeconds;

        if (phaseCalled && Say(comms, pilot, BossPilotCue.Phase, CommsPriority.Reaction))
        {
            return;
        }

        // The mark only moves once the growl is actually said, so a hit inside the cooldown is answered after it.
        if (health <= _hurtMark - HurtStep && Say(comms, pilot, BossPilotCue.Hurt, CommsPriority.Reaction))
        {
            _hurtMark = health;
            return;
        }

        if (playerHitByBoss && Say(comms, pilot, BossPilotCue.Struck, CommsPriority.Banter))
        {
            return;
        }

        if (_tauntTimer <= 0f && Say(comms, pilot, BossPilotCue.Taunt, CommsPriority.Banter))
        {
            _tauntTimer = TauntMin + (_random.NextSingle() * (TauntMax - TauntMin));
        }
    }

    private bool Say(CommsChannel comms, PilotId pilot, BossPilotCue cue, CommsPriority priority, bool force = false)
    {
        if (!force && _sinceLine < LineCooldown)
        {
            return false;
        }

        IReadOnlyList<string> lines = BossPilots.Lines(pilot, cue, _data);
        if (lines.Count == 0)
        {
            return false;
        }

        // Don't say the same line twice in a row.
        int pick = _random.Next(lines.Count);
        if (lines.Count > 1 && _lastPick.TryGetValue(cue, out int last) && last == pick)
        {
            pick = (pick + 1) % lines.Count;
        }

        _lastPick[cue] = pick;
        string text = CrewLines.Fill(lines[pick], _leadName);
        comms.Say(new CommsLine(pilot, CrewCueFor(cue), text, priority));
        _sinceLine = 0f;
        LinesSaid++;
        return true;
    }

    /// <summary>The crew cue a pilot line is filed under on the radio (the channel's lines carry a <see cref="CrewCue"/>).</summary>
    private static CrewCue CrewCueFor(BossPilotCue cue) => cue switch
    {
        BossPilotCue.Intro => CrewCue.Intro,
        BossPilotCue.Hurt or BossPilotCue.Phase => CrewCue.RescueHit,
        BossPilotCue.Defeat => CrewCue.PullingOut,
        _ => CrewCue.ChaseStart,
    };
}
