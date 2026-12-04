using PolyGunner.Game.Audio;

namespace PolyGunner.Game.Crew;

/// <summary>How much a line matters. Higher priorities jump the queue; <see cref="Critical"/> cuts in.</summary>
public enum CommsPriority
{
    /// <summary>Chatter that can be dropped if the channel is busy.</summary>
    Banter,

    /// <summary>Responses to what just happened (got it, thanks, stolen kill).</summary>
    Reaction,

    /// <summary>Calls for help and damage reports.</summary>
    Urgent,

    /// <summary>Interrupts whatever is playing (the player going down, a wingmate lost).</summary>
    Critical,
}

/// <summary>One line of radio chatter.</summary>
/// <param name="Speaker">Who is talking.</param>
/// <param name="Cue">What prompted it.</param>
/// <param name="Text">What they say.</param>
/// <param name="Priority">How it queues.</param>
public sealed record CommsLine(PilotId Speaker, CrewCue Cue, string Text, CommsPriority Priority);

/// <summary>
/// The radio: plays one line at a time in the comms window. A line slides in, types out with a garble-voice
/// syllable every few letters, holds so it can be read, then slides out. Lines that arrive while the channel
/// is busy queue by priority and are dropped if they wait too long to still make sense.
/// Pure simulation: sounds go to a <see cref="SoundQueue"/>, the HUD reads the state.
/// </summary>
public sealed class CommsChannel
{
    /// <summary>Time for the window to slide in or out.</summary>
    public const float SlideSeconds = 0.2f;

    /// <summary>How long a finished line stays up.</summary>
    public const float HoldSeconds = 1.6f;

    private const int MaxQueued = 4;
    private const int MaxHistory = 32;

    private readonly List<(CommsLine Line, float QueuedAt)> _queue = [];
    private readonly List<CommsLine> _history = [];
    private float _clock;
    private float _closeTime;
    private int _lettersVoiced;
    private bool _openChirpDue;

    /// <summary>The line on air, or null when the window is closed.</summary>
    public CommsLine? Current { get; private set; }

    /// <summary>Seconds since <see cref="Current"/> started (including the slide-in).</summary>
    public float LineTime { get; private set; }

    /// <summary>How far the window is open, 0..1 (eases in and out).</summary>
    public float Openness { get; private set; }

    /// <summary>Characters of <see cref="Current"/> typed so far.</summary>
    public int VisibleCharacters { get; private set; }

    /// <summary>True while the current line is still typing (the portrait's mouth moves).</summary>
    public bool IsTalking => Current is not null && VisibleCharacters < Current.Text.Length && LineTime >= SlideSeconds;

    /// <summary>True once the current line has finished typing and is holding before it closes.</summary>
    public bool IsHolding => Current is not null && VisibleCharacters >= Current.Text.Length;

    /// <summary>Lines accepted onto the channel, oldest first (the last few dozen). Handy for tests and logs.</summary>
    public IReadOnlyList<CommsLine> History => _history;

    /// <summary>Lines waiting their turn.</summary>
    public int QueuedCount => _queue.Count;

    /// <summary>Puts a line on the radio: plays it now, cuts in (critical), or queues it.</summary>
    public void Say(CommsLine line)
    {
        Record(line);

        if (Current is null)
        {
            Start(line, windowAlreadyOpen: Openness > 0.5f);
            return;
        }

        if (line.Priority == CommsPriority.Critical && Current.Priority < CommsPriority.Critical)
        {
            Start(line, windowAlreadyOpen: true);
            return;
        }

        // Insert after everything of equal or higher priority.
        int index = _queue.FindIndex(q => q.Line.Priority < line.Priority);
        _queue.Insert(index < 0 ? _queue.Count : index, (line, _clock));

        if (_queue.Count > MaxQueued)
        {
            _queue.RemoveAt(_queue.Count - 1); // the lowest-priority, newest line goes
        }
    }

    /// <summary>Advances the typewriter, voice, slide and queue.</summary>
    public void Update(float deltaSeconds, SoundQueue sounds)
    {
        _clock += deltaSeconds;
        DropStaleLines();

        if (_openChirpDue)
        {
            _openChirpDue = false;
            sounds.Play(Sfx.CommsOpen);
        }

        if (Current is null)
        {
            Openness = MathF.Max(0f, Openness - (deltaSeconds / SlideSeconds));
            return;
        }

        LineTime += deltaSeconds;
        PilotProfile profile = Roster.Profile(Current.Speaker);

        if (LineTime < SlideSeconds)
        {
            Openness = MathF.Min(1f, Openness + (deltaSeconds / SlideSeconds));
            return;
        }

        Openness = 1f;

        // ---- Typewriter and voice --------------------------------------------------------------
        int typed = Math.Min(Current.Text.Length, (int)((LineTime - SlideSeconds) * profile.CharactersPerSecond));
        for (int i = VisibleCharacters; i < typed; i++)
        {
            char c = Current.Text[i];
            if (!char.IsLetter(c))
            {
                continue;
            }

            if (_lettersVoiced % profile.CharactersPerSyllable == 0)
            {
                sounds.Play(profile.Voice, 1f, SyllablePitch(profile.PitchLow, profile.PitchHigh, Current.Text, i));
            }

            _lettersVoiced++;
        }

        VisibleCharacters = typed;
        if (typed < Current.Text.Length)
        {
            return;
        }

        // ---- Hold, then the next line or close ---------------------------------------------------
        _closeTime += deltaSeconds;
        if (_closeTime < HoldSeconds)
        {
            return;
        }

        if (_queue.Count > 0)
        {
            CommsLine next = _queue[0].Line;
            _queue.RemoveAt(0);
            Start(next, windowAlreadyOpen: true);
            return;
        }

        Current = null;
        sounds.Play(Sfx.CommsClose);
    }

    /// <summary>Clears the channel at once (restart).</summary>
    public void Clear()
    {
        _queue.Clear();
        _history.Clear();
        Current = null;
        Openness = 0f;
        VisibleCharacters = 0;
        LineTime = 0f;
        _openChirpDue = false;
    }

    /// <summary>
    /// Syllable pitch: steady per letter (so a word sounds the same each time), a lift on question marks
    /// and exclamations near the end of a sentence, and a slow fall across the line like speech.
    /// </summary>
    internal static float SyllablePitch(float pitchLow, float pitchHigh, string text, int index)
    {
        char c = char.ToUpperInvariant(text[index]);
        float t = ((c * 7) % 11) / 10f;
        float pitch = pitchLow + ((pitchHigh - pitchLow) * t);

        float fall = 1f - (0.08f * index / Math.Max(1, text.Length));
        int sentenceEnd = text.IndexOfAny(['?', '!'], index);
        bool rising = sentenceEnd >= 0 && sentenceEnd - index <= 3 && text[sentenceEnd] == '?';
        bool shouting = sentenceEnd >= 0 && sentenceEnd - index <= 3 && text[sentenceEnd] == '!';

        return pitch * fall * (rising ? 1.25f : shouting ? 1.1f : 1f);
    }

    private void Start(CommsLine line, bool windowAlreadyOpen)
    {
        Current = line;
        LineTime = windowAlreadyOpen ? SlideSeconds : 0f;
        Openness = windowAlreadyOpen ? 1f : Openness;
        VisibleCharacters = 0;
        _lettersVoiced = 0;
        _closeTime = 0f;
        _openChirpDue = true;
    }

    /// <summary>Lines that waited too long would answer something that's no longer happening.</summary>
    private void DropStaleLines()
    {
        _queue.RemoveAll(q => _clock - q.QueuedAt > MaxWait(q.Line.Priority));
    }

    private static float MaxWait(CommsPriority priority) => priority switch
    {
        CommsPriority.Banter => 3f,
        CommsPriority.Reaction => 5f,
        _ => 8f,
    };

    private void Record(CommsLine line)
    {
        _history.Add(line);
        if (_history.Count > MaxHistory)
        {
            _history.RemoveAt(0);
        }
    }
}
