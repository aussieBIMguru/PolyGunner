using PolyGunner.Engine.Audio;

namespace PolyGunner.Game.Audio;

/// <summary>
/// Music, written as note lists and rendered by the same chip synth as the sound effects: every note is a
/// <see cref="SynthVoice"/> with a delay. A track is one long preset that loops seamlessly (it is exactly a
/// whole number of bars long, and no note rings past the end).
/// </summary>
public static class MusicTracks
{
    private static readonly Lazy<SfxPreset> _actionTheme = new(BuildActionTheme);

    /// <summary>
    /// The level theme: 150 BPM in A minor, 16 bars (25.6 s). Driving octave bass, kick and snare, a 16th-note
    /// arpeggio and a heroic square-wave lead. Bars 1–8 run Am–F–C–G; bars 9–16 climb F–G–Am–E and turn around.
    /// </summary>
    public static SfxPreset ActionTheme => _actionTheme.Value;

    /// <summary>Tempo of <see cref="ActionTheme"/>.</summary>
    public const float ActionBpm = 150f;

    /// <summary>Bars in <see cref="ActionTheme"/>.</summary>
    public const int ActionBars = 16;

    /// <summary>Length of one 16th note at <see cref="ActionBpm"/>.</summary>
    public const float ActionStep = 60f / ActionBpm / 4f;

    /// <summary>Loop length of <see cref="ActionTheme"/> in seconds.</summary>
    public const float ActionLoopSeconds = ActionBars * 16 * ActionStep;

    /// <summary>Frequency of a note name such as "A4", "C#5" or "Bb3" (A4 = 440 Hz).</summary>
    public static float Frequency(string note) => MidiToHz(Midi(note));

    /// <summary>MIDI number of a note name such as "A4", "C#5" or "Bb3".</summary>
    public static int Midi(string note)
    {
        int semitone = char.ToUpperInvariant(note[0]) switch
        {
            'C' => 0,
            'D' => 2,
            'E' => 4,
            'F' => 5,
            'G' => 7,
            'A' => 9,
            'B' => 11,
            _ => throw new ArgumentException($"Bad note name '{note}'.", nameof(note)),
        };

        int index = 1;
        if (note[index] == '#')
        {
            semitone++;
            index++;
        }
        else if (note[index] == 'b')
        {
            semitone--;
            index++;
        }

        int octave = int.Parse(note[index..], System.Globalization.CultureInfo.InvariantCulture);
        return ((octave + 1) * 12) + semitone;
    }

    private static float MidiToHz(int midi) => 440f * MathF.Pow(2f, (midi - 69) / 12f);

    // ---- The action theme ------------------------------------------------------------------------

    private static SfxPreset BuildActionTheme()
    {
        const float step = ActionStep;
        var voices = new List<SynthVoice>();

        // A silent voice exactly one loop long fixes the preset's length.
        voices.Add(new SynthVoice { Wave = Waveform.Sine, Frequency = 1f, Volume = 0f, Attack = 0f, Decay = 0f, Sustain = 0f, Hold = ActionLoopSeconds, Release = 0f });

        // Chord per bar: root note for the bass, triad for the arpeggio.
        (string Bass, string[] Arp)[] chords =
        [
            ("A1", ["A3", "C4", "E4", "A4"]), ("A1", ["A3", "C4", "E4", "A4"]),
            ("F1", ["F3", "A3", "C4", "F4"]), ("F1", ["F3", "A3", "C4", "F4"]),
            ("C2", ["G3", "C4", "E4", "G4"]), ("C2", ["G3", "C4", "E4", "G4"]),
            ("G1", ["G3", "B3", "D4", "G4"]), ("G1", ["G3", "B3", "D4", "G4"]),
            ("F1", ["F3", "A3", "C4", "F4"]), ("F1", ["F3", "A3", "C4", "F4"]),
            ("G1", ["G3", "B3", "D4", "G4"]), ("G1", ["G3", "B3", "D4", "G4"]),
            ("A1", ["A3", "C4", "E4", "A4"]), ("A1", ["A3", "C4", "E4", "A4"]),
            ("E1", ["G#3", "B3", "E4", "G#4"]), ("E1", ["G#3", "B3", "E4", "G#4"]),
        ];

        // Lead melody, one bar per entry: note:length-in-16ths ("R" rests).
        string[] lead =
        [
            "A4:3 C5:3 E5:2 A5:6 G5:2",
            "E5:4 D5:2 C5:2 D5:4 E5:4",
            "F5:3 E5:3 C5:2 A4:6 C5:2",
            "D5:4 C5:2 A4:2 C5:8",
            "E5:3 G5:3 C6:2 B5:4 G5:4",
            "E5:4 G5:2 E5:2 C5:8",
            "D5:3 G5:3 B5:2 D6:4 B5:4",
            "A5:4 G5:4 F5:4 E5:4",
            "A5:6 G5:2 F5:4 E5:4",
            "F5:4 G5:4 A5:8",
            "B5:6 A5:2 G5:4 D5:4",
            "G5:4 A5:4 B5:8",
            "C6:6 B5:2 A5:4 E5:4",
            "A5:4 C6:4 E6:8",
            "D6:4 C6:4 B5:4 G#5:4",
            "E5:4 G#5:4 B5:4 R:4",
        ];

        for (int bar = 0; bar < ActionBars; bar++)
        {
            float barStart = bar * 16 * step;
            (string bassNote, string[] arp) = chords[bar];

            // ---- Bass: pumping 8ths, jumping the octave on the off-beats ------------------------
            int bassMidi = Midi(bassNote);
            for (int i = 0; i < 8; i++)
            {
                int midi = i is 2 or 6 ? bassMidi + 12 : bassMidi;
                voices.Add(Note(Waveform.Saw, midi, barStart + (i * 2 * step), 2 * step, volume: 0.5f, lowpass: 900f, decay: 0.08f, sustain: 0.55f));
                voices.Add(Note(Waveform.Square, midi + 12, barStart + (i * 2 * step), 2 * step, volume: 0.15f, lowpass: 700f, decay: 0.06f, sustain: 0.4f, duty: 0.3f));
            }

            // ---- Arpeggio: 16ths up and down the chord ----------------------------------------
            int[] pattern = [0, 1, 2, 3, 2, 1, 2, 3, 0, 1, 2, 3, 2, 3, 2, 1];
            for (int i = 0; i < 16; i++)
            {
                voices.Add(Note(Waveform.Square, Midi(arp[pattern[i]]) + 12, barStart + (i * step), step, volume: 0.09f, lowpass: 3200f, decay: 0.05f, sustain: 0.25f, duty: 0.125f));
            }

            // ---- Drums ----------------------------------------------------------------------
            AddDrums(voices, barStart, step, fill: bar % 4 == 3);

            // ---- Lead ----------------------------------------------------------------------
            float time = barStart;
            foreach (string token in lead[bar].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = token.Split(':');
                float length = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) * step;
                if (parts[0] != "R")
                {
                    int midi = Midi(parts[0]);
                    voices.Add(Note(Waveform.Square, midi, time, length, volume: 0.3f, lowpass: 4500f, decay: 0.1f, sustain: 0.7f, duty: 0.25f, vibrato: length > 3 * step));
                    voices.Add(Note(Waveform.Triangle, midi - 12, time, length, volume: 0.18f, lowpass: 0f, decay: 0.1f, sustain: 0.7f));
                }

                time += length;
            }
        }

        return new SfxPreset("music-action", voices) { Volume = 0.7f, Loop = true };
    }

    /// <summary>Kick on 1 and 3 (with a pickup before 3), snare on 2 and 4, 8th hats; a snare roll to end every 4th bar.</summary>
    private static void AddDrums(List<SynthVoice> voices, float barStart, float step, bool fill)
    {
        foreach (int i in new[] { 0, 7, 8 })
        {
            voices.Add(new SynthVoice { Wave = Waveform.Sine, Frequency = 150f, Sweep = 0.3f, Delay = barStart + (i * step), Attack = 0.002f, Decay = 0.12f, Sustain = 0f, Hold = 0f, Release = 0.02f, Volume = 0.9f });
        }

        int[] snares = fill ? [4, 12, 13, 14, 15] : [4, 12];
        foreach (int i in snares)
        {
            float volume = i <= 12 ? 0.55f : 0.35f + ((i - 12) * 0.06f);
            voices.Add(new SynthVoice { Wave = Waveform.Noise, Frequency = 6000f, Delay = barStart + (i * step), Attack = 0.001f, Decay = 0.09f, Sustain = 0.15f, Hold = 0f, Release = 0.005f, Volume = volume, Lowpass = 5000f });
            voices.Add(new SynthVoice { Wave = Waveform.Triangle, Frequency = 210f, Sweep = 0.6f, Delay = barStart + (i * step), Attack = 0.001f, Decay = 0.07f, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = volume * 0.7f });
        }

        for (int i = 0; i < 16; i += 2)
        {
            bool open = i == 14 && !fill;
            voices.Add(new SynthVoice { Wave = Waveform.Noise, Frequency = 11000f, Delay = barStart + (i * step), Attack = 0.001f, Decay = open ? 0.12f : 0.03f, Sustain = 0f, Hold = 0f, Release = 0.005f, Volume = i % 4 == 2 ? 0.18f : 0.11f });
        }
    }

    /// <summary>
    /// One note: starts at <paramref name="start"/> and is fully silent by the end of <paramref name="length"/>,
    /// so notes never spill across the loop point.
    /// </summary>
    private static SynthVoice Note(Waveform wave, int midi, float start, float length, float volume, float lowpass, float decay, float sustain, float duty = 0.5f, bool vibrato = false)
    {
        const float attack = 0.004f;
        float release = MathF.Min(0.04f, length * 0.25f);
        decay = MathF.Min(decay, length - attack - release);
        float hold = MathF.Max(0f, length - attack - decay - release - 0.002f);

        return new SynthVoice
        {
            Wave = wave,
            Frequency = MidiToHz(midi),
            Duty = duty,
            Delay = start,
            Attack = attack,
            Decay = decay,
            Sustain = sustain,
            Hold = hold,
            Release = release,
            Volume = volume,
            Lowpass = lowpass,
            VibratoRate = vibrato ? 6f : 0f,
            VibratoDepth = vibrato ? 0.012f : 0f,
        };
    }
}
