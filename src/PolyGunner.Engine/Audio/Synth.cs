namespace PolyGunner.Engine.Audio;

/// <summary>
/// Renders <see cref="SfxPreset"/>s to 16-bit mono PCM. Pure and deterministic (noise uses a fixed seed),
/// so presets can be rendered once at load and unit tested without an audio device.
/// </summary>
public static class Synth
{
    /// <summary>Default output rate. Low on purpose: it suits the chip sound and keeps buffers small.</summary>
    public const int DefaultSampleRate = 22050;

    /// <summary>Renders a preset to mono samples.</summary>
    /// <param name="preset">Sound to render.</param>
    /// <param name="sampleRate">Samples per second.</param>
    public static short[] Render(SfxPreset preset, int sampleRate = DefaultSampleRate)
    {
        int length = Math.Max(1, (int)MathF.Ceiling(preset.DurationSeconds * sampleRate));
        float[] mix = new float[length];

        for (int i = 0; i < preset.Voices.Count; i++)
        {
            RenderVoice(preset.Voices[i], mix, sampleRate, seed: 0x5EED + (i * 7919));
        }

        return ToPcm(mix, preset.Volume, preset.BitDepth);
    }

    /// <summary>Envelope level (0..1) of <paramref name="voice"/> at <paramref name="time"/> seconds from the sound's start.</summary>
    public static float Envelope(SynthVoice voice, float time)
    {
        float t = time - voice.Delay;
        if (t < 0f)
        {
            return 0f;
        }

        if (t < voice.Attack)
        {
            return t / voice.Attack;
        }

        t -= voice.Attack;
        if (t < voice.Decay)
        {
            return 1f - ((1f - voice.Sustain) * (t / voice.Decay));
        }

        t -= voice.Decay;
        if (t < voice.Hold)
        {
            return voice.Sustain;
        }

        t -= voice.Hold;
        if (t < voice.Release)
        {
            return voice.Sustain * (1f - (t / voice.Release));
        }

        return 0f;
    }

    private static void RenderVoice(SynthVoice voice, float[] mix, int sampleRate, int seed)
    {
        int start = (int)(voice.Delay * sampleRate);
        int end = Math.Min(mix.Length, (int)MathF.Ceiling(voice.EndSeconds * sampleRate));
        float envelopeSeconds = MathF.Max(voice.EnvelopeSeconds, 1e-4f);
        float lowpass = voice.Lowpass > 0f ? 1f - MathF.Exp(-MathF.Tau * voice.Lowpass / sampleRate) : 1f;

        uint noiseState = (uint)seed | 1u;
        float noiseValue = 0f;
        float phase = 0f;
        float filtered = 0f;

        for (int i = start; i < end; i++)
        {
            float time = i / (float)sampleRate;
            float local = time - voice.Delay;

            float frequency = voice.Frequency * MathF.Pow(voice.Sweep, local / envelopeSeconds);
            if (voice.VibratoRate > 0f)
            {
                frequency *= 1f + (voice.VibratoDepth * MathF.Sin(MathF.Tau * voice.VibratoRate * local));
            }

            float previousPhase = phase;
            phase += frequency / sampleRate;
            phase -= MathF.Floor(phase);

            float sample;
            switch (voice.Wave)
            {
                case Waveform.Square:
                    sample = phase < voice.Duty ? 1f : -1f;
                    break;
                case Waveform.Triangle:
                    sample = phase < 0.5f ? (4f * phase) - 1f : 3f - (4f * phase);
                    break;
                case Waveform.Saw:
                    sample = (2f * phase) - 1f;
                    break;
                case Waveform.Sine:
                    sample = MathF.Sin(MathF.Tau * phase);
                    break;
                default:
                    // New random level each time the phase wraps: noise "pitched" by the frequency.
                    if (phase < previousPhase || i == start)
                    {
                        noiseState ^= noiseState << 13;
                        noiseState ^= noiseState >> 17;
                        noiseState ^= noiseState << 5;
                        noiseValue = ((noiseState >> 8) / 8388608f) - 1f;
                    }

                    sample = noiseValue;
                    break;
            }

            filtered += (sample - filtered) * lowpass;
            mix[i] += filtered * voice.Volume * Envelope(voice, time);
        }
    }

    private static short[] ToPcm(float[] mix, float volume, int bitDepth)
    {
        int bits = Math.Clamp(bitDepth, 2, 16);
        float levels = (1 << (bits - 1)) - 1;

        var pcm = new short[mix.Length];
        for (int i = 0; i < mix.Length; i++)
        {
            // Soft clip so stacked layers saturate gently instead of wrapping.
            float value = MathF.Tanh(mix[i] * volume);
            if (bits < 16)
            {
                value = MathF.Round(value * levels) / levels;
            }

            pcm[i] = (short)Math.Clamp(value * short.MaxValue, short.MinValue, short.MaxValue);
        }

        return pcm;
    }
}
