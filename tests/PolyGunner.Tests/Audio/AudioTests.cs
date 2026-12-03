using PolyGunner.Engine.Audio;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;

namespace PolyGunner.Tests.Audio;

public class SynthTests
{
    private static readonly SfxPreset _beep = new("beep",
    [
        new SynthVoice { Wave = Waveform.Square, Frequency = 440f, Attack = 0.01f, Decay = 0.02f, Sustain = 0.5f, Hold = 0.1f, Release = 0.07f },
    ]);

    [Fact]
    public void Render_LengthMatchesEnvelope()
    {
        short[] samples = Synth.Render(_beep, 10000);

        Assert.InRange(samples.Length, 1990, 2010); // 0.2 s
    }

    [Fact]
    public void Render_IsAudibleAndEndsSilent()
    {
        short[] samples = Synth.Render(_beep);

        Assert.True(samples.Max(s => Math.Abs((int)s)) > 5000);
        Assert.True(Math.Abs((int)samples[^1]) < 200);
    }

    [Fact]
    public void Render_IsDeterministic()
    {
        var noise = new SfxPreset("noise", [new SynthVoice { Wave = Waveform.Noise, Frequency = 3000f }]);

        Assert.Equal(Synth.Render(noise), Synth.Render(noise));
    }

    [Fact]
    public void Envelope_FollowsStages()
    {
        SynthVoice v = _beep.Voices[0];

        Assert.Equal(0.5f, Synth.Envelope(v, 0.005f), 3);   // halfway up the attack
        Assert.Equal(1f, Synth.Envelope(v, 0.01f), 3);      // peak
        Assert.Equal(0.5f, Synth.Envelope(v, 0.05f), 3);    // sustaining
        Assert.Equal(0f, Synth.Envelope(v, 0.5f), 3);       // finished
    }

    [Fact]
    public void Delay_KeepsStartSilent()
    {
        var delayed = new SfxPreset("late", [new SynthVoice { Delay = 0.1f }]);
        short[] samples = Synth.Render(delayed, 10000);

        Assert.All(samples.Take(900), s => Assert.Equal(0, s));
    }

    [Fact]
    public void EveryGameSound_HasAPreset_AndRendersAudibly()
    {
        foreach (Sfx sound in Enum.GetValues<Sfx>())
        {
            Assert.True(GameSounds.Presets.ContainsKey(sound), $"No preset for {sound}");

            short[] samples = Synth.Render(GameSounds.Presets[sound]);
            Assert.True(samples.Length > 100, $"{sound} is too short");
            Assert.True(samples.Max(s => Math.Abs((int)s)) > 2000, $"{sound} is too quiet");
            Assert.InRange(GameSounds.Presets[sound].DurationSeconds, 0.02f, 2f);
        }
    }

    [Fact]
    public void EngineLoop_IsExactlyOneSecond()
    {
        Assert.True(GameSounds.EngineLoop.Loop);
        Assert.Equal(1f, GameSounds.EngineLoop.DurationSeconds, 4);
    }
}

public class PixelFontTests
{
    [Fact]
    public void Measure_CountsGapsBetweenGlyphs()
    {
        Assert.Equal(0, PixelFont.Measure(""));
        Assert.Equal(3, PixelFont.Measure("A"));
        Assert.Equal(11, PixelFont.Measure("HIT"));
        Assert.Equal(22, PixelFont.Measure("HIT", 2));
    }

    [Fact]
    public void AllDigitsAndLetters_AreDefined()
    {
        foreach (char c in "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ")
        {
            bool any = false;
            for (int row = 0; row < PixelFont.GlyphHeight; row++)
            {
                for (int column = 0; column < PixelFont.GlyphWidth; column++)
                {
                    any |= PixelFont.IsSet(c, column, row);
                }
            }

            Assert.True(any, $"Glyph '{c}' is blank");
        }
    }

    [Fact]
    public void LowerCase_FallsBackToUpper()
    {
        Assert.Equal(PixelFont.IsSet('A', 1, 0), PixelFont.IsSet('a', 1, 0));
    }
}
