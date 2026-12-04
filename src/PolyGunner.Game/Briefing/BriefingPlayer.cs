using PolyGunner.Game.Audio;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;

namespace PolyGunner.Game.Briefing;

/// <summary>
/// Plays a level's briefing lines in order, the way the comms window does: a chirp, the typewriter with a garble
/// syllable every few letters, then a hold. Fire finishes a line that's still typing, or moves on from one that's
/// holding; Start skips the lot. Lines also move on by themselves after their hold time. Pure: sounds go to a
/// <see cref="SoundQueue"/> and the screen reads the state.
/// </summary>
public sealed class BriefingPlayer
{
    /// <summary>Seconds before the first line, while the planet starts to grow.</summary>
    public const float FirstLineDelay = 0.9f;

    /// <summary>Seconds of static before a line starts typing.</summary>
    public const float StaticSeconds = 0.15f;

    /// <summary>With no lines at all, the briefing ends this long after the planet arrives.</summary>
    public const float EmptyLinger = 1.5f;

    private readonly IReadOnlyList<BriefingLine> _lines;
    private readonly Func<string, BriefingSpeaker> _resolve;
    private readonly float _zoomSeconds;
    private float _hold;
    private int _lettersVoiced;

    /// <summary>Starts a briefing.</summary>
    /// <param name="lines">The lines, in order.</param>
    /// <param name="resolve">Who a line's speaker id is.</param>
    /// <param name="zoomSeconds">How long the planet takes to grow.</param>
    public BriefingPlayer(IReadOnlyList<BriefingLine> lines, Func<string, BriefingSpeaker> resolve, float zoomSeconds)
    {
        _lines = lines;
        _resolve = resolve;
        _zoomSeconds = MathF.Max(0.1f, zoomSeconds);
        Speaker = resolve(lines.FirstOrDefault(l => Commanders.TryGet(l.Speaker, out _))?.Speaker ?? Commanders.Hale.Id);
    }

    /// <summary>Seconds since the briefing started.</summary>
    public float Time { get; private set; }

    /// <summary>0..1: how far the planet has grown.</summary>
    public float ZoomProgress => Math.Clamp(Time / _zoomSeconds, 0f, 1f);

    /// <summary>The line playing (-1 before the first).</summary>
    public int Index { get; private set; } = -1;

    /// <summary>The line playing, if any.</summary>
    public BriefingLine? Current => Index >= 0 && Index < _lines.Count ? _lines[Index] : null;

    /// <summary>Who's on screen: the current speaker, or (before the first line) the first commander to speak.</summary>
    public BriefingSpeaker Speaker { get; private set; }

    /// <summary>Seconds since the current line started.</summary>
    public float LineTime { get; private set; }

    /// <summary>Characters of the current line typed so far.</summary>
    public int VisibleCharacters { get; private set; }

    /// <summary>True while the current line is typing (the portrait's mouth moves).</summary>
    public bool IsTalking => Current is { } line && LineTime >= StaticSeconds && VisibleCharacters < line.Text.Length;

    /// <summary>True once every line has played (or the player skipped).</summary>
    public bool IsDone { get; private set; }

    /// <summary>True if Start skipped the briefing.</summary>
    public bool WasSkipped { get; private set; }

    /// <summary>Advances time, the typewriter and the holds.</summary>
    public void Update(float deltaSeconds, SoundQueue sounds)
    {
        Time += deltaSeconds;
        if (IsDone)
        {
            return;
        }

        if (Index < 0)
        {
            if (_lines.Count == 0)
            {
                IsDone = Time >= _zoomSeconds + EmptyLinger;
            }
            else if (Time >= FirstLineDelay)
            {
                StartLine(0, sounds);
            }

            return;
        }

        BriefingLine line = _lines[Index];
        LineTime += deltaSeconds;
        if (LineTime < StaticSeconds)
        {
            return;
        }

        int typed = Math.Min(line.Text.Length, (int)((LineTime - StaticSeconds) * Speaker.CharactersPerSecond));
        Voice(line.Text, typed, sounds);
        if (VisibleCharacters < line.Text.Length)
        {
            return;
        }

        _hold += deltaSeconds;
        if (_hold >= MathF.Max(0.3f, line.Hold))
        {
            Next(sounds);
        }
    }

    /// <summary>Fire: start now, finish the typing, or move on to the next line.</summary>
    public void Advance(SoundQueue sounds)
    {
        if (IsDone)
        {
            return;
        }

        if (Index < 0)
        {
            if (_lines.Count == 0)
            {
                IsDone = true;
            }
            else
            {
                StartLine(0, sounds);
            }

            return;
        }

        BriefingLine line = _lines[Index];
        if (VisibleCharacters < line.Text.Length)
        {
            VisibleCharacters = line.Text.Length;
            LineTime = MathF.Max(LineTime, StaticSeconds);
            return;
        }

        Next(sounds);
    }

    /// <summary>Start: skip the rest of the briefing.</summary>
    public void Skip(SoundQueue sounds)
    {
        if (IsDone)
        {
            return;
        }

        IsDone = true;
        WasSkipped = true;
        sounds.Play(Sfx.CommsClose);
    }

    private void StartLine(int index, SoundQueue sounds)
    {
        Index = index;
        Speaker = _resolve(_lines[index].Speaker);
        LineTime = 0f;
        VisibleCharacters = 0;
        _hold = 0f;
        _lettersVoiced = 0;
        sounds.Play(Sfx.CommsOpen);
    }

    private void Next(SoundQueue sounds)
    {
        if (Index + 1 < _lines.Count)
        {
            StartLine(Index + 1, sounds);
            return;
        }

        IsDone = true;
        sounds.Play(Sfx.CommsClose);
    }

    private void Voice(string text, int typed, SoundQueue sounds)
    {
        for (int i = VisibleCharacters; i < typed; i++)
        {
            if (!char.IsLetter(text[i]))
            {
                continue;
            }

            if (_lettersVoiced % Math.Max(1, Speaker.CharactersPerSyllable) == 0)
            {
                sounds.Play(Speaker.Voice, 1f, CommsChannel.SyllablePitch(Speaker.PitchLow, Speaker.PitchHigh, text, i));
            }

            _lettersVoiced++;
        }

        VisibleCharacters = Math.Max(VisibleCharacters, typed);
    }
}
