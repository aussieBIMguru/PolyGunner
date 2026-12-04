using PolyGunner.Engine.Audio;

namespace PolyGunner.Game.Audio;

/// <summary>How a track's bass line moves.</summary>
public enum BassStyle
{
    /// <summary>Pumping 8ths, jumping the octave on the off-beats (the action theme).</summary>
    Pump,

    /// <summary>Driving 16ths with accents on the beat.</summary>
    Drive,

    /// <summary>One long note per half bar: slow and spacious.</summary>
    Drone,
}

/// <summary>How a track's drums play.</summary>
public enum DrumStyle
{
    /// <summary>Kick on 1 and 3, snare on 2 and 4, 8th hats, a roll every 4th bar.</summary>
    Full,

    /// <summary>Half-time: kick on 1, snare on 3, sparse hats. Floaty.</summary>
    Half,

    /// <summary>Four-on-the-floor kick, snare on 2 and 4, 16th hats, rolls every 2nd bar.</summary>
    Heavy,

    /// <summary>No drums, just a soft tick on the beat.</summary>
    Soft,
}

/// <summary>
/// One music track as data: tempo, a chord per bar, a lead melody per bar and the arrangement styles. Built into a
/// looping <see cref="SfxPreset"/> by <see cref="MusicTracks"/>.
/// </summary>
/// <param name="Id">Id stored in level and galaxy files ("action").</param>
/// <param name="Name">Name in the editor's pickers.</param>
/// <param name="Description">One line for the editor's tooltip.</param>
/// <param name="Bpm">Tempo.</param>
/// <param name="Chords">Per bar: the bass root and four arpeggio notes.</param>
/// <param name="Lead">Per bar: "note:16ths" tokens; "R" rests.</param>
public sealed record MusicTrack(string Id, string Name, string Description, float Bpm,
    IReadOnlyList<(string Bass, string[] Arp)> Chords, IReadOnlyList<string> Lead)
{
    /// <summary>Bass style.</summary>
    public BassStyle Bass { get; init; } = BassStyle.Pump;

    /// <summary>Drum style.</summary>
    public DrumStyle Drums { get; init; } = DrumStyle.Full;

    /// <summary>Arpeggio note length in 16ths (1 = 16ths, 2 = 8ths).</summary>
    public int ArpStep { get; init; } = 1;

    /// <summary>Arpeggio level (0 for none).</summary>
    public float ArpVolume { get; init; } = 0.09f;

    /// <summary>A sustained triangle chord under everything (0 for none).</summary>
    public float PadVolume { get; init; }

    /// <summary>Lead square duty (0.125 thin, 0.5 hollow).</summary>
    public float LeadDuty { get; init; } = 0.25f;

    /// <summary>Lead level.</summary>
    public float LeadVolume { get; init; } = 0.3f;

    /// <summary>Overall level of the rendered preset.</summary>
    public float Volume { get; init; } = 0.7f;

    /// <summary>Bars in the loop.</summary>
    public int Bars => Chords.Count;

    /// <summary>Length of one 16th note.</summary>
    public float Step => 60f / Bpm / 4f;

    /// <summary>Loop length in seconds.</summary>
    public float LoopSeconds => Bars * 16 * Step;
}

/// <summary>
/// Music, written as note lists and rendered by the same chip synth as the sound effects: every note is a
/// <see cref="SynthVoice"/> with a delay. A track is one long preset that loops seamlessly (it is exactly a
/// whole number of bars long, and no note rings past the end).
/// </summary>
public static class MusicTracks
{
    /// <summary>The id that means "no music".</summary>
    public const string None = "none";

    /// <summary>The default level track.</summary>
    public const string Action = "action";

    /// <summary>The default galaxy-map track.</summary>
    public const string Map = "map";

    /// <summary>Tempo of <see cref="ActionTheme"/>.</summary>
    public const float ActionBpm = 150f;

    /// <summary>Bars in <see cref="ActionTheme"/>.</summary>
    public const int ActionBars = 16;

    /// <summary>Length of one 16th note at <see cref="ActionBpm"/>.</summary>
    public const float ActionStep = 60f / ActionBpm / 4f;

    /// <summary>Loop length of <see cref="ActionTheme"/> in seconds.</summary>
    public const float ActionLoopSeconds = ActionBars * 16 * ActionStep;

    private static readonly Dictionary<string, Lazy<SfxPreset>> _presets;

    static MusicTracks()
    {
        All =
        [
            ActionTrack(),
            FurnaceTrack(),
            DriftTrack(),
            SiegeTrack(),
            StarlanesTrack(),
        ];
        _presets = All.ToDictionary(t => t.Id, t => new Lazy<SfxPreset>(() => Build(t)), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Every track, in picker order.</summary>
    public static IReadOnlyList<MusicTrack> All { get; }

    /// <summary>
    /// The level theme: 150 BPM in A minor, 16 bars (25.6 s). Driving octave bass, kick and snare, a 16th-note
    /// arpeggio and a heroic square-wave lead. Bars 1–8 run Am–F–C–G; bars 9–16 climb F–G–Am–E and turn around.
    /// </summary>
    public static SfxPreset ActionTheme => _presets[Action].Value;

    /// <summary>The track with this id, or null (unknown, or "none").</summary>
    public static MusicTrack? Find(string? id) => All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>True for a known track id or "none".</summary>
    public static bool IsKnown(string? id) => string.Equals(id, None, StringComparison.OrdinalIgnoreCase) || Find(id) is not null;

    /// <summary>The rendered preset for a track id, or null for "none" and unknown ids.</summary>
    public static SfxPreset? Preset(string? id) => id is not null && _presets.TryGetValue(id, out Lazy<SfxPreset>? preset) ? preset.Value : null;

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

    // ---- The tracks -------------------------------------------------------------------------------

    private static readonly string[] _am = ["A3", "C4", "E4", "A4"];
    private static readonly string[] _f = ["F3", "A3", "C4", "F4"];
    private static readonly string[] _c = ["G3", "C4", "E4", "G4"];
    private static readonly string[] _g = ["G3", "B3", "D4", "G4"];
    private static readonly string[] _e = ["G#3", "B3", "E4", "G#4"];

    /// <summary>"Strike Wing": the original level theme (see <see cref="ActionTheme"/>).</summary>
    private static MusicTrack ActionTrack() => new(
        Action, "Strike Wing", "150 BPM, A minor. The heroic level theme.", ActionBpm,
        [
            ("A1", _am), ("A1", _am), ("F1", _f), ("F1", _f), ("C2", _c), ("C2", _c), ("G1", _g), ("G1", _g),
            ("F1", _f), ("F1", _f), ("G1", _g), ("G1", _g), ("A1", _am), ("A1", _am), ("E1", _e), ("E1", _e),
        ],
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
        ]);

    /// <summary>"Furnace": 138 BPM in E minor with a flat second (Em–F), driving 16th bass and heavy drums. Lava worlds.</summary>
    private static MusicTrack FurnaceTrack()
    {
        string[] em = ["E3", "G3", "B3", "E4"];
        string[] f = ["F3", "A3", "C4", "F4"];
        string[] d = ["D3", "F#3", "A3", "D4"];
        string[] c = ["C3", "E3", "G3", "C4"];
        string[] b = ["B2", "D#3", "F#3", "B3"];
        return new MusicTrack(
            "inferno", "Furnace", "138 BPM, E minor with a flat second. Heavy and hot; lava and industry.", 138f,
            [
                ("E1", em), ("F1", f), ("E1", em), ("D1", d),
                ("E1", em), ("F1", f), ("C2", c), ("B1", b),
            ],
            [
                "E5:2 E5:2 G5:2 E5:2 F5:4 E5:4",
                "F5:2 F5:2 A5:2 F5:2 G5:4 F5:4",
                "E5:2 G5:2 B5:4 A5:2 G5:2 F5:4",
                "D5:4 F#5:4 A5:6 R:2",
                "B5:2 B5:2 C6:2 B5:2 A5:4 G5:4",
                "A5:2 A5:2 C6:4 B5:4 A5:4",
                "G5:4 E5:4 C5:4 E5:4",
                "D#5:6 F#5:2 B5:6 R:2",
            ])
        {
            Bass = BassStyle.Drive,
            Drums = DrumStyle.Heavy,
            ArpStep = 2,
            ArpVolume = 0.07f,
            LeadDuty = 0.125f,
            LeadVolume = 0.28f,
        };
    }

    /// <summary>"Drift": 96 BPM in D minor, half-time drums, a pad and a slow lead. Nebulae and deep space.</summary>
    private static MusicTrack DriftTrack()
    {
        string[] dm = ["D4", "F4", "A4", "D5"];
        string[] bb = ["D4", "F4", "Bb4", "D5"];
        string[] f = ["C4", "F4", "A4", "C5"];
        string[] c = ["C4", "E4", "G4", "C5"];
        string[] gm = ["D4", "G4", "Bb4", "D5"];
        string[] a = ["C#4", "E4", "A4", "C#5"];
        return new MusicTrack(
            "nebula", "Drift", "96 BPM, D minor. Floating pad and slow lead; nebulae and deep space.", 96f,
            [
                ("D2", dm), ("Bb1", bb), ("F1", f), ("C2", c),
                ("D2", dm), ("Bb1", bb), ("G1", gm), ("A1", a),
            ],
            [
                "A4:8 D5:4 F5:4",
                "F5:12 E5:4",
                "C5:8 A4:4 C5:4",
                "E5:12 G5:4",
                "A5:8 F5:4 D5:4",
                "D5:8 F5:4 Bb5:4",
                "A5:6 G5:2 F5:4 D5:4",
                "E5:8 C#5:4 R:4",
            ])
        {
            Bass = BassStyle.Drone,
            Drums = DrumStyle.Half,
            ArpStep = 2,
            ArpVolume = 0.06f,
            PadVolume = 0.08f,
            LeadDuty = 0.5f,
            LeadVolume = 0.22f,
            Volume = 0.75f,
        };
    }

    /// <summary>"Siege": 164 BPM in C minor (Cm–Ab–Bb–G), urgent and chromatic. Armadas and boss fights.</summary>
    private static MusicTrack SiegeTrack()
    {
        string[] cm = ["C4", "Eb4", "G4", "C5"];
        string[] ab = ["C4", "Eb4", "Ab4", "C5"];
        string[] bb = ["D4", "F4", "Bb4", "D5"];
        string[] g = ["B3", "D4", "G4", "B4"];
        string[] fm = ["C4", "F4", "Ab4", "C5"];
        return new MusicTrack(
            "siege", "Siege", "164 BPM, C minor. Urgent and chromatic; armadas and bosses.", 164f,
            [
                ("C2", cm), ("C2", cm), ("Ab1", ab), ("Bb1", bb),
                ("C2", cm), ("F1", fm), ("Ab1", ab), ("G1", g),
            ],
            [
                "C5:2 Eb5:2 G5:2 C6:2 B5:4 G5:4",
                "Ab5:4 G5:4 Eb5:4 D5:4",
                "C5:2 Eb5:2 Ab5:4 G5:4 Eb5:4",
                "F5:4 Bb5:4 D6:4 Bb5:4",
                "C6:4 B5:2 C6:2 G5:4 Eb5:4",
                "F5:4 Ab5:4 C6:4 Ab5:4",
                "Eb6:4 D6:4 C6:4 Ab5:4",
                "G5:4 B5:4 D6:4 R:4",
            ])
        {
            Bass = BassStyle.Drive,
            Drums = DrumStyle.Full,
            ArpVolume = 0.08f,
            LeadDuty = 0.25f,
            LeadVolume = 0.3f,
        };
    }

    /// <summary>"Starlanes": 100 BPM in C major (C–Am–F–G), soft drums and a pad. The galaxy map.</summary>
    private static MusicTrack StarlanesTrack()
    {
        string[] c = ["C4", "E4", "G4", "C5"];
        string[] am = ["C4", "E4", "A4", "C5"];
        string[] f = ["C4", "F4", "A4", "C5"];
        string[] g = ["B3", "D4", "G4", "B4"];
        string[] em = ["B3", "E4", "G4", "B4"];
        return new MusicTrack(
            Map, "Starlanes", "100 BPM, C major. Calm and hopeful; the galaxy map and briefings.", 100f,
            [
                ("C2", c), ("A1", am), ("F1", f), ("G1", g),
                ("C2", c), ("E1", em), ("F1", f), ("G1", g),
            ],
            [
                "E5:4 G5:4 C6:8",
                "B5:4 A5:4 E5:8",
                "F5:4 A5:4 C6:4 A5:4",
                "G5:8 D5:4 R:4",
                "E5:4 G5:4 C6:4 E6:4",
                "D6:4 B5:4 G5:8",
                "A5:4 C6:4 F6:4 E6:4",
                "D6:8 B5:4 R:4",
            ])
        {
            Bass = BassStyle.Drone,
            Drums = DrumStyle.Soft,
            ArpStep = 1,
            ArpVolume = 0.06f,
            PadVolume = 0.07f,
            LeadDuty = 0.5f,
            LeadVolume = 0.2f,
            Volume = 0.7f,
        };
    }

    // ---- The builder ------------------------------------------------------------------------------

    private static SfxPreset Build(MusicTrack track)
    {
        float step = track.Step;
        float loop = track.LoopSeconds;
        var voices = new List<SynthVoice>
        {
            // A silent voice exactly one loop long fixes the preset's length.
            new() { Wave = Waveform.Sine, Frequency = 1f, Volume = 0f, Attack = 0f, Decay = 0f, Sustain = 0f, Hold = loop, Release = 0f },
        };

        for (int bar = 0; bar < track.Bars; bar++)
        {
            float barStart = bar * 16 * step;
            (string bassNote, string[] arp) = track.Chords[bar];

            AddBass(voices, track.Bass, Midi(bassNote), barStart, step);

            if (track.ArpVolume > 0f)
            {
                int[] pattern = [0, 1, 2, 3, 2, 1, 2, 3, 0, 1, 2, 3, 2, 3, 2, 1];
                int arpStep = Math.Max(1, track.ArpStep);
                for (int i = 0; i < 16; i += arpStep)
                {
                    voices.Add(Note(Waveform.Square, Midi(arp[pattern[i]]) + 12, barStart + (i * step), arpStep * step,
                        volume: track.ArpVolume, lowpass: 3200f, decay: 0.05f, sustain: 0.25f, duty: 0.125f));
                }
            }

            if (track.PadVolume > 0f)
            {
                foreach (string note in arp.Take(3))
                {
                    voices.Add(Note(Waveform.Triangle, Midi(note), barStart, 16 * step, volume: track.PadVolume, lowpass: 0f, decay: 0.4f, sustain: 0.8f, vibrato: true));
                }
            }

            AddDrums(voices, track.Drums, barStart, step, bar);
            AddLead(voices, track, track.Lead[bar], barStart, step);
        }

        return new SfxPreset("music-" + track.Id, voices) { Volume = track.Volume, Loop = true };
    }

    private static void AddBass(List<SynthVoice> voices, BassStyle style, int root, float barStart, float step)
    {
        switch (style)
        {
            case BassStyle.Pump:
                for (int i = 0; i < 8; i++)
                {
                    int midi = i is 2 or 6 ? root + 12 : root;
                    voices.Add(Note(Waveform.Saw, midi, barStart + (i * 2 * step), 2 * step, volume: 0.5f, lowpass: 900f, decay: 0.08f, sustain: 0.55f));
                    voices.Add(Note(Waveform.Square, midi + 12, barStart + (i * 2 * step), 2 * step, volume: 0.15f, lowpass: 700f, decay: 0.06f, sustain: 0.4f, duty: 0.3f));
                }

                break;

            case BassStyle.Drive:
                for (int i = 0; i < 16; i++)
                {
                    float volume = i % 4 == 0 ? 0.5f : 0.34f;
                    int midi = i % 8 == 7 ? root + 12 : root;
                    voices.Add(Note(Waveform.Saw, midi, barStart + (i * step), step, volume: volume, lowpass: 1100f, decay: 0.05f, sustain: 0.4f));
                }

                break;

            case BassStyle.Drone:
                for (int half = 0; half < 2; half++)
                {
                    voices.Add(Note(Waveform.Triangle, root + 12, barStart + (half * 8 * step), 8 * step, volume: 0.55f, lowpass: 0f, decay: 0.3f, sustain: 0.7f));
                    voices.Add(Note(Waveform.Saw, root, barStart + (half * 8 * step), 8 * step, volume: 0.18f, lowpass: 500f, decay: 0.3f, sustain: 0.6f));
                }

                break;
        }
    }

    private static void AddLead(List<SynthVoice> voices, MusicTrack track, string bar, float barStart, float step)
    {
        float time = barStart;
        foreach (string token in bar.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = token.Split(':');
            float length = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) * step;
            if (parts[0] != "R")
            {
                int midi = Midi(parts[0]);
                voices.Add(Note(Waveform.Square, midi, time, length, volume: track.LeadVolume, lowpass: 4500f, decay: 0.1f, sustain: 0.7f, duty: track.LeadDuty, vibrato: length > 3 * step));
                voices.Add(Note(Waveform.Triangle, midi - 12, time, length, volume: track.LeadVolume * 0.6f, lowpass: 0f, decay: 0.1f, sustain: 0.7f));
            }

            time += length;
        }
    }

    private static void AddDrums(List<SynthVoice> voices, DrumStyle style, float barStart, float step, int bar)
    {
        switch (style)
        {
            case DrumStyle.Full:
                Kicks(voices, barStart, step, [0, 7, 8]);
                Snares(voices, barStart, step, bar % 4 == 3 ? [4, 12, 13, 14, 15] : [4, 12]);
                for (int i = 0; i < 16; i += 2)
                {
                    Hat(voices, barStart, step, i, open: i == 14 && bar % 4 != 3, volume: i % 4 == 2 ? 0.18f : 0.11f);
                }

                break;

            case DrumStyle.Heavy:
                Kicks(voices, barStart, step, [0, 4, 8, 10, 12]);
                Snares(voices, barStart, step, bar % 2 == 1 ? [4, 12, 14, 15] : [4, 12]);
                for (int i = 0; i < 16; i++)
                {
                    Hat(voices, barStart, step, i, open: false, volume: i % 2 == 0 ? 0.13f : 0.07f);
                }

                break;

            case DrumStyle.Half:
                Kicks(voices, barStart, step, [0, 10]);
                Snares(voices, barStart, step, [8]);
                for (int i = 0; i < 16; i += 4)
                {
                    Hat(voices, barStart, step, i + 2, open: i == 12, volume: 0.09f);
                }

                break;

            case DrumStyle.Soft:
                for (int i = 0; i < 16; i += 4)
                {
                    Hat(voices, barStart, step, i, open: false, volume: i == 0 ? 0.1f : 0.06f);
                }

                break;
        }
    }

    private static void Kicks(List<SynthVoice> voices, float barStart, float step, int[] at)
    {
        foreach (int i in at)
        {
            voices.Add(new SynthVoice { Wave = Waveform.Sine, Frequency = 150f, Sweep = 0.3f, Delay = barStart + (i * step), Attack = 0.002f, Decay = 0.12f, Sustain = 0f, Hold = 0f, Release = 0.02f, Volume = 0.9f });
        }
    }

    /// <summary>Snares; hits after the 12th 16th are a roll, quieter then building.</summary>
    private static void Snares(List<SynthVoice> voices, float barStart, float step, int[] at)
    {
        foreach (int i in at)
        {
            float volume = i <= 12 ? 0.55f : 0.35f + ((i - 12) * 0.06f);

            // Roll hits stop within their 16th, so the last one can't ring past the loop at fast tempos.
            float decay = i <= 12 ? 0.09f : MathF.Min(0.09f, step - 0.01f);
            voices.Add(new SynthVoice { Wave = Waveform.Noise, Frequency = 6000f, Delay = barStart + (i * step), Attack = 0.001f, Decay = decay, Sustain = 0.15f, Hold = 0f, Release = 0.005f, Volume = volume, Lowpass = 5000f });
            voices.Add(new SynthVoice { Wave = Waveform.Triangle, Frequency = 210f, Sweep = 0.6f, Delay = barStart + (i * step), Attack = 0.001f, Decay = 0.07f, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = volume * 0.7f });
        }
    }

    private static void Hat(List<SynthVoice> voices, float barStart, float step, int i, bool open, float volume) =>
        voices.Add(new SynthVoice { Wave = Waveform.Noise, Frequency = 11000f, Delay = barStart + (i * step), Attack = 0.001f, Decay = open ? 0.12f : 0.03f, Sustain = 0f, Hold = 0f, Release = 0.005f, Volume = volume });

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
