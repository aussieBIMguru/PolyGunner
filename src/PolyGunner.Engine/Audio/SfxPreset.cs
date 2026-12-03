namespace PolyGunner.Engine.Audio;

/// <summary>Oscillator shapes for the chip synth.</summary>
public enum Waveform
{
    /// <summary>Pulse wave; <see cref="SynthVoice.Duty"/> sets the width (0.5 = square).</summary>
    Square,

    Triangle,

    Saw,

    Sine,

    /// <summary>Sample-and-hold noise; <see cref="SynthVoice.Frequency"/> sets how often it changes (pitch of the hiss).</summary>
    Noise,
}

/// <summary>
/// One oscillator with an envelope, pitch sweep, vibrato and a low-pass filter.
/// A sound effect layers one or more of these.
/// </summary>
/// <remarks>
/// Envelope: silence for <see cref="Delay"/>, rise over <see cref="Attack"/>, fall to <see cref="Sustain"/> over
/// <see cref="Decay"/>, stay for <see cref="Hold"/>, then fade out over <see cref="Release"/>.
/// The pitch sweeps exponentially from <see cref="Frequency"/> to <see cref="Frequency"/> × <see cref="Sweep"/>
/// across the whole envelope.
/// </remarks>
public sealed record SynthVoice
{
    public Waveform Wave { get; init; } = Waveform.Square;

    /// <summary>Starting pitch in Hz.</summary>
    public float Frequency { get; init; } = 440f;

    /// <summary>End pitch as a multiple of the start (1 = no sweep, 0.25 = two octaves down).</summary>
    public float Sweep { get; init; } = 1f;

    /// <summary>Pulse width for <see cref="Waveform.Square"/> (0..1).</summary>
    public float Duty { get; init; } = 0.5f;

    /// <summary>Peak level of this layer (0..1).</summary>
    public float Volume { get; init; } = 1f;

    public float Delay { get; init; }

    public float Attack { get; init; } = 0.002f;

    public float Decay { get; init; } = 0.05f;

    /// <summary>Level held after the decay, as a fraction of the peak.</summary>
    public float Sustain { get; init; } = 0.6f;

    public float Hold { get; init; } = 0.05f;

    public float Release { get; init; } = 0.08f;

    /// <summary>Vibrato rate in Hz (0 = off).</summary>
    public float VibratoRate { get; init; }

    /// <summary>Vibrato depth as a fraction of the pitch (0.05 = ±5%).</summary>
    public float VibratoDepth { get; init; }

    /// <summary>One-pole low-pass cutoff in Hz (0 = off). Softens harsh square and noise layers.</summary>
    public float Lowpass { get; init; }

    /// <summary>Envelope length in seconds, not counting <see cref="Delay"/>.</summary>
    public float EnvelopeSeconds => Attack + Decay + Hold + Release;

    /// <summary>When this layer falls silent, from the start of the sound.</summary>
    public float EndSeconds => Delay + EnvelopeSeconds;
}

/// <summary>A named sound effect made of layered <see cref="SynthVoice"/>s.</summary>
/// <param name="Name">Name for debugging.</param>
/// <param name="Voices">Layers, mixed together.</param>
public sealed record SfxPreset(string Name, IReadOnlyList<SynthVoice> Voices)
{
    /// <summary>Overall level after mixing.</summary>
    public float Volume { get; init; } = 0.8f;

    /// <summary>
    /// Bits kept per sample for a crunchy chip sound (16 = clean). Applied after mixing.
    /// </summary>
    public int BitDepth { get; init; } = 16;

    /// <summary>
    /// True if the sound is meant to loop seamlessly. Loops should use a flat envelope
    /// (no attack or release) and pitches that fit a whole number of cycles in the length.
    /// </summary>
    public bool Loop { get; init; }

    /// <summary>Total length in seconds: when the last layer ends.</summary>
    public float DurationSeconds => Voices.Count == 0 ? 0f : Voices.Max(v => v.EndSeconds);
}
