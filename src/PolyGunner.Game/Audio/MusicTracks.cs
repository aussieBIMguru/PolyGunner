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

    /// <summary>Relentless 16ths jumping root / octave on every note, accented on the beat.</summary>
    Octave,

    /// <summary>A galloping 8th-16th-16th on every beat, rising to the fifth and the octave in the second half.</summary>
    Gallop,

    /// <summary>Two detuned low saws grinding 16ths against the flat second and the octave. Industrial.</summary>
    Grind,

    /// <summary>
    /// Hammering 16ths accented in a 3-3-3-3-4 pattern, with a flat-second and octave kick at the end of the bar.
    /// </summary>
    Hammer,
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

    /// <summary>
    /// Boss fight: four-on-the-floor with kick pickups, 16th hats, a crash every 4 bars and a tom fill every 4th bar.
    /// </summary>
    Boss,

    /// <summary>Syncopated robotic kicks, 16th hats with chip blips, and a rising snare roll every 4th bar.</summary>
    Machine,

    /// <summary>Heavy broken kicks, metallic clanks on the off-beats and low tom fills every 4th bar.</summary>
    Industrial,

    /// <summary>Taiko-style big drums and rim clicks, a crash every 4 bars and a drum run every 4th bar.</summary>
    Taiko,

    /// <summary>
    /// Builds over every 8 bars: a pounding four-on-the-floor with 8th hats for 4 bars, then broken kicks, 16th hats
    /// and a snare roll into the next phrase. A crash every 4 bars.
    /// </summary>
    Surge,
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

    /// <summary>The arpeggio's 16 chord-note indices (0–3) per bar; null for the standard up-and-down pattern.</summary>
    public int[]? ArpPattern { get; init; }

    /// <summary>16th positions in every bar where a short saw chord stab hits (null for none).</summary>
    public int[]? Stabs { get; init; }

    /// <summary>Level of each note of a chord stab.</summary>
    public float StabVolume { get; init; } = 0.06f;

    /// <summary>A second melody line, per bar in the same "note:16ths" form as <see cref="Lead"/> (null for none).</summary>
    public IReadOnlyList<string>? Harmony { get; init; }

    /// <summary>Harmony level.</summary>
    public float HarmonyVolume { get; init; } = 0.16f;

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

    /// <summary>"Black Flag": the Pirate Station boss theme.</summary>
    public const string BossPirate = "boss-pirate";

    /// <summary>"Live Fire": the Training Bot boss theme.</summary>
    public const string BossTrainer = "boss-trainer";

    /// <summary>"Grinder": the Asteroid Harvester boss theme.</summary>
    public const string BossHarvester = "boss-harvester";

    /// <summary>"Trench Run": the Battlecruiser boss theme.</summary>
    public const string BossCruiser = "boss-cruiser";

    /// <summary>"Steel Ronin": the Robo Warrior boss theme (the campaign finale).</summary>
    public const string BossWarrior = "boss-warrior";

    /// <summary>"Silk Trap": the Astro Spider boss theme.</summary>
    public const string BossSpider = "boss-spider";

    /// <summary>"Iron Treads": the Ultra Tank boss theme.</summary>
    public const string BossTank = "boss-tank";

    /// <summary>"Three Heads": the Hydra boss theme.</summary>
    public const string BossHydra = "boss-hydra";

    /// <summary>"Canopy Crash": the Silverback boss theme.</summary>
    public const string BossSilverback = "boss-silverback";

    /// <summary>"Abyss": the deep-dark boss theme (the squid, the Phantom).</summary>
    public const string BossAbyss = "boss-abyss";

    /// <summary>"Colossus": the giant-machine boss theme (the Terraformer, the Combiner).</summary>
    public const string BossColossus = "boss-colossus";

    /// <summary>"Warlord": the Fang Claw boss theme (the campaign finale).</summary>
    public const string BossFang = "boss-fang";

    /// <summary>"Dreadnought": the armada level track.</summary>
    public const string Armada = "armada";

    /// <summary>"Frontier": the frozen-frontier level track.</summary>
    public const string Frontier = "frontier";

    /// <summary>"Last Stand": the final-mission level track.</summary>
    public const string LastStand = "last-stand";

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
            DreadnoughtTrack(),
            FrontierTrack(),
            LastStandTrack(),
            BlackFlagTrack(),
            LiveFireTrack(),
            GrinderTrack(),
            TrenchRunTrack(),
            SteelRoninTrack(),
            SilkTrapTrack(),
            IronTreadsTrack(),
            ThreeHeadsTrack(),
            CanopyCrashTrack(),
            AbyssTrack(),
            ColossusTrack(),
            WarlordTrack(),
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

    /// <summary>
    /// The boss theme written for a boss id ("pirate-station" → "boss-pirate"), or null if that boss has none.
    /// Case-insensitive.
    /// </summary>
    public static string? BossThemeFor(string bossId) => bossId?.ToLowerInvariant() switch
    {
        "pirate-station" => BossPirate,
        "training-bot" => BossTrainer,
        "asteroid-harvester" => BossHarvester,
        "battlecruiser" => BossCruiser,
        "robo-warrior" => BossWarrior,
        "astro-spider" => BossSpider,
        "ultra-tank" => BossTank,
        "hydra" => BossHydra,
        "silverback" => BossSilverback,
        "squid" or "phantom" => BossAbyss,
        "lava-crab" => BossHarvester,
        "terraformer" or "combiner" => BossColossus,
        "fang-claw" => BossFang,
        _ => null,
    };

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

    /// <summary>
    /// "Dreadnought": 156 BPM in E minor, 16 bars. A galloping bass and a driving arpeggio ostinato under a bold lead
    /// that leaps by fifths and octaves. A: Em–C–D; B: lifts to G–D, climbs Am–C–D and lands on E major (the heroic
    /// picardy lift) before dropping back to E minor. Flying through an enemy armada.
    /// </summary>
    private static MusicTrack DreadnoughtTrack()
    {
        string[] em = ["E3", "G3", "B3", "E4"];
        string[] c = ["E3", "G3", "C4", "E4"];
        string[] d = ["D3", "F#3", "A3", "D4"];
        string[] g = ["D3", "G3", "B3", "D4"];
        string[] am = ["E3", "A3", "C4", "E4"];
        string[] e = ["E3", "G#3", "B3", "E4"];
        return new MusicTrack(
            Armada, "Dreadnought", "156 BPM, E minor with heroic major lifts. Big-sky and tense; flying through an armada.", 156f,
            [
                ("E2", em), ("E2", em), ("C2", c), ("D2", d), ("E2", em), ("E2", em), ("C2", c), ("D2", d),
                ("G1", g), ("D2", d), ("E2", em), ("C2", c), ("A1", am), ("C2", c), ("D2", d), ("E2", e),
            ],
            [
                "E5:3 B5:3 E6:2 D6:4 B5:4",
                "G5:2 A5:2 B5:4 E5:8",
                "E5:3 G5:3 C6:2 E6:6 D6:2",
                "C6:2 B5:2 A5:4 F#5:2 A5:2 D6:4",
                "E6:3 D6:3 B5:2 G5:4 B5:4",
                "E5:2 G5:2 B5:2 E6:2 G6:8",
                "G6:3 E6:3 C6:2 G5:4 E6:4",
                "F#6:4 E6:2 D6:2 A5:4 R:4",
                "B5:6 D6:2 G6:4 D6:4",
                "A5:6 D6:2 F#6:4 A6:4",
                "G6:4 F#6:2 E6:2 B5:8",
                "C6:3 E6:3 G6:2 E6:4 C6:4",
                "A5:2 C6:2 E6:4 A6:6 G6:2",
                "E6:4 G6:4 C7:6 B6:2",
                "A6:3 F#6:3 D6:2 A6:3 F#6:3 D6:2",
                "B5:2 E6:2 G#6:4 B6:6 R:2",
            ])
        {
            Bass = BassStyle.Gallop,
            Drums = DrumStyle.Heavy,
            ArpStep = 1,
            ArpVolume = 0.07f,
            ArpPattern = [0, 2, 3, 2, 0, 2, 3, 2, 0, 2, 3, 2, 1, 2, 3, 1],
            PadVolume = 0.04f,
            Stabs = [0, 6, 10],
            StabVolume = 0.045f,
            LeadDuty = 0.25f,
            LeadVolume = 0.28f,
            Harmony =
            [
                "R:16", "R:16", "R:16", "R:16", "R:16", "R:16", "R:16", "R:16",
                "G5:6 B5:2 D6:4 B5:4",
                "F#5:6 A5:2 D6:4 F#6:4",
                "E6:4 D6:2 B5:2 G5:8",
                "G5:3 C6:3 E6:2 C6:4 G5:4",
                "E5:2 A5:2 C6:4 E6:6 E6:2",
                "C6:4 E6:4 G6:6 G6:2",
                "F#6:3 D6:3 A5:2 F#6:3 D6:3 A5:2",
                "G#5:2 B5:2 E6:4 G#6:6 R:2",
            ],
            HarmonyVolume = 0.13f,
        };
    }

    /// <summary>
    /// "Frontier": 144 BPM in B minor, 16 bars. Pumping octave bass, full drums, a pad and an icy 16th arpeggio that
    /// keeps ringing on its top note, under an adventurous lead. A: Bm–G–D–A (hopeful); B: Em–G–A, then Bm–G–A and an
    /// F# major turn that pulls back home. A frozen moon at the edge of known space.
    /// </summary>
    private static MusicTrack FrontierTrack()
    {
        string[] bm = ["B3", "D4", "F#4", "B4"];
        string[] g = ["B3", "D4", "G4", "B4"];
        string[] d = ["A3", "D4", "F#4", "A4"];
        string[] a = ["A3", "C#4", "E4", "A4"];
        string[] em = ["B3", "E4", "G4", "B4"];
        string[] fs = ["A#3", "C#4", "F#4", "A#4"];
        return new MusicTrack(
            Frontier, "Frontier", "144 BPM, B minor. Adventurous, urgent and hopeful; a frozen frontier.", 144f,
            [
                ("B1", bm), ("B1", bm), ("G1", g), ("G1", g), ("D2", d), ("D2", d), ("A1", a), ("A1", a),
                ("E2", em), ("E2", em), ("G1", g), ("A1", a), ("B1", bm), ("G1", g), ("A1", a), ("F#1", fs),
            ],
            [
                "B4:2 D5:2 F#5:4 B5:6 A5:2",
                "F#5:4 E5:2 D5:2 E5:4 F#5:4",
                "G5:2 B5:2 D6:4 B5:4 G5:4",
                "B5:4 A5:2 G5:2 D5:8",
                "F#5:2 A5:2 D6:4 F#6:6 E6:2",
                "D6:4 C#6:2 B5:2 A5:8",
                "C#6:3 E6:3 A6:2 G6:4 E6:4",
                "C#6:4 B5:2 A5:2 E5:4 R:4",
                "E5:2 G5:2 B5:2 E6:2 D6:4 B5:4",
                "G5:4 B5:4 E6:8",
                "D6:3 B5:3 G5:2 D6:2 G6:2 F#6:4",
                "E6:4 C#6:2 A5:2 E6:4 A6:4",
                "B6:6 A6:2 F#6:4 D6:4",
                "G6:4 F#6:2 E6:2 D6:4 B5:4",
                "C#6:2 E6:2 A6:4 G6:2 F#6:2 E6:4",
                "A#5:2 C#6:2 F#6:4 E6:2 C#6:2 A#5:4",
            ])
        {
            Bass = BassStyle.Pump,
            Drums = DrumStyle.Full,
            ArpStep = 1,
            ArpVolume = 0.07f,
            ArpPattern = [0, 3, 1, 3, 2, 3, 1, 3, 0, 3, 1, 3, 2, 3, 1, 3],
            PadVolume = 0.04f,
            LeadDuty = 0.25f,
            LeadVolume = 0.28f,
        };
    }

    /// <summary>
    /// "Last Stand": 176 BPM in F minor, 24 bars in three 8-bar sections that each build (the surge drums thin out,
    /// then pile back in with a roll). Hammering 3-3-3-3-4 bass. A: the bass sinks chromatically F–E–Eb–D–Db–C under a
    /// diminished chord and a C7b9; B: it climbs F–G–Ab–Bb–B–C–Db; C: a desperate climax over Fm–Db–Bbm–C with a harmony
    /// line, ending on the dominant. The final mission.
    /// </summary>
    private static MusicTrack LastStandTrack()
    {
        string[] fm = ["F3", "Ab3", "C4", "F4"];
        string[] fmE = ["E3", "Ab3", "C4", "F4"];
        string[] fmEb = ["Eb3", "Ab3", "C4", "F4"];
        string[] ddim = ["D3", "F3", "Ab3", "B3"];
        string[] db = ["Db3", "F3", "Ab3", "Db4"];
        string[] c = ["E3", "G3", "C4", "E4"];
        string[] c7b9 = ["E3", "G3", "Bb3", "Db4"];
        string[] gHalfDim = ["G3", "Bb3", "Db4", "F4"];
        string[] ab = ["Eb3", "Ab3", "C4", "Eb4"];
        string[] bbm = ["F3", "Bb3", "Db4", "F4"];
        return new MusicTrack(
            LastStand, "Last Stand", "176 BPM, F minor. Relentless, dark and rising; do or die in the final mission.", 176f,
            [
                ("F2", fm), ("E2", fmE), ("Eb2", fmEb), ("D2", ddim), ("Db2", db), ("Db2", db), ("C2", c), ("C2", c7b9),
                ("F1", fm), ("G1", gHalfDim), ("Ab1", ab), ("Bb1", bbm), ("B1", ddim), ("C2", c), ("Db2", db), ("C2", c7b9),
                ("F1", fm), ("Db2", db), ("Bb1", bbm), ("C2", c), ("F1", fm), ("Db2", db), ("E2", c7b9), ("C2", c),
            ],
            [
                "C5:2 C5:2 C5:2 Db5:2 C5:4 Ab4:4",
                "C5:2 C5:2 C5:2 Db5:2 E5:4 F5:4",
                "Eb5:2 Eb5:2 Eb5:2 F5:2 Eb5:4 C5:4",
                "D5:2 F5:2 Ab5:2 B5:2 Ab5:4 F5:4",
                "Db5:3 F5:3 Ab5:2 Db6:6 C6:2",
                "Bb5:4 Ab5:2 F5:2 Ab5:8",
                "G5:2 C6:2 E6:2 G6:2 F6:4 E6:4",
                "Db6:2 Bb5:2 G5:2 E5:2 Db5:2 E5:2 G5:2 Bb5:2",
                "F5:4 Ab5:4 C6:6 Db6:2",
                "Db6:4 Bb5:2 G5:2 F5:4 G5:4",
                "Ab5:4 C6:4 Eb6:6 F6:2",
                "F6:4 Db6:2 Bb5:2 F5:4 Bb5:4",
                "B5:2 D6:2 F6:2 Ab6:2 B6:4 Ab6:4",
                "G6:3 E6:3 C6:2 E6:4 G6:4",
                "Ab6:3 F6:3 Db6:2 F6:4 Ab6:4",
                "G6:2 Bb6:2 G6:2 E6:2 Db6:2 C6:2 Bb5:2 G5:2",
                "C6:2 F6:2 Ab6:4 G6:4 F6:4",
                "Ab6:6 G6:2 F6:4 Db6:4",
                "Bb5:2 Db6:2 F6:4 Bb6:6 Ab6:2",
                "G6:4 E6:2 C6:2 E6:2 F6:2 G6:4",
                "Ab6:6 G6:2 F6:4 C6:4",
                "Db6:2 F6:2 Ab6:2 Db7:2 C7:4 Ab6:4",
                "G6:2 E6:2 Db6:2 Bb5:2 G5:2 Bb5:2 Db6:2 E6:2",
                "G5:2 R:2 G5:2 R:2 E5:2 F5:2 G5:2 Bb5:2",
            ])
        {
            Bass = BassStyle.Hammer,
            Drums = DrumStyle.Surge,
            ArpStep = 1,
            ArpVolume = 0.06f,
            PadVolume = 0.04f,
            LeadDuty = 0.25f,
            LeadVolume = 0.27f,
            Harmony =
            [
                "R:16", "R:16", "R:16", "R:16", "R:16", "R:16", "R:16", "R:16",
                "R:16", "R:16", "R:16", "R:16", "R:16", "R:16", "R:16", "R:16",
                "Ab5:2 C6:2 F6:4 Eb6:4 C6:4",
                "F6:6 Eb6:2 Db6:4 Ab5:4",
                "F5:2 Bb5:2 Db6:4 F6:6 F6:2",
                "E6:4 C6:2 G5:2 C6:2 Db6:2 E6:4",
                "F6:6 Eb6:2 C6:4 Ab5:4",
                "Ab5:2 Db6:2 F6:2 Ab6:2 Ab6:4 F6:4",
                "E6:2 Db6:2 Bb5:2 G5:2 E5:2 G5:2 Bb5:2 Db6:2",
                "E5:2 R:2 E5:2 R:2 C5:2 Db5:2 E5:2 G5:2",
            ],
            HarmonyVolume = 0.13f,
        };
    }

    // ---- Boss themes -----------------------------------------------------------------------------

    /// <summary>
    /// "Black Flag": 168 BPM in D minor, 20 bars. Swaggering dotted shanty lead with a harmony line, galloping bass,
    /// chord stabs and boss drums. A: Dm–Bb–C–Dm / Gm–A; B: Gm–Dm–Bb–C with a chromatic climb on A; then a flat-second
    /// (Eb) turn. The Pirate Station.
    /// </summary>
    private static MusicTrack BlackFlagTrack()
    {
        string[] dm = ["D3", "F3", "A3", "D4"];
        string[] bb = ["D3", "F3", "Bb3", "D4"];
        string[] c = ["E3", "G3", "C4", "E4"];
        string[] gm = ["D3", "G3", "Bb3", "D4"];
        string[] a = ["C#3", "E3", "A3", "C#4"];
        string[] eb = ["Eb3", "G3", "Bb3", "Eb4"];
        return new MusicTrack(
            BossPirate, "Black Flag", "168 BPM, D minor. Swaggering pirate bravado; the Pirate Station boss.", 168f,
            [
                ("D2", dm), ("D2", dm), ("Bb1", bb), ("C2", c), ("D2", dm), ("G1", gm), ("A1", a), ("A1", a),
                ("G1", gm), ("G1", gm), ("D2", dm), ("D2", dm), ("Bb1", bb), ("C2", c), ("A1", a), ("A1", a),
                ("D2", dm), ("Eb2", eb), ("D2", dm), ("A1", a),
            ],
            [
                "D5:3 D5:3 A4:2 D5:2 E5:2 F5:4",
                "E5:3 D5:3 C#5:2 D5:8",
                "F5:3 F5:3 D5:2 F5:2 G5:2 A5:4",
                "G5:3 F5:3 E5:2 C5:8",
                "A5:3 A5:3 F5:2 D6:6 C6:2",
                "Bb5:3 A5:3 G5:2 D5:6 G5:2",
                "A5:3 G5:3 F5:2 E5:4 C#5:4",
                "E5:2 F5:2 G5:2 A5:2 Bb5:2 A5:2 G5:2 E5:2",
                "D6:4 Bb5:2 G5:2 D6:4 C6:2 Bb5:2",
                "A5:3 Bb5:3 A5:2 G5:8",
                "F5:4 D5:2 F5:2 A5:4 G5:2 F5:2",
                "E5:3 F5:3 E5:2 D5:8",
                "D5:2 F5:2 Bb5:4 A5:2 Bb5:2 D6:4",
                "C6:2 Bb5:2 A5:2 G5:2 E5:4 G5:4",
                "A4:2 Bb4:2 B4:2 C5:2 C#5:2 D5:2 D#5:2 E5:2",
                "A5:4 R:2 A5:2 A5:2 R:2 C#6:4",
                "D6:6 C6:2 A5:4 F5:4",
                "Eb6:6 D6:2 Bb5:4 G5:4",
                "F5:3 E5:3 D5:2 A5:3 G5:3 F5:2",
                "E5:2 F5:2 E5:2 D5:2 C#5:4 R:4",
            ])
        {
            Bass = BassStyle.Gallop,
            Drums = DrumStyle.Boss,
            ArpStep = 2,
            ArpVolume = 0.06f,
            Stabs = [0, 6, 12],
            StabVolume = 0.055f,
            LeadDuty = 0.25f,
            LeadVolume = 0.28f,
            Harmony =
            [
                "R:16",
                "R:16",
                "R:16",
                "R:16",
                "F5:3 F5:3 D5:2 A5:6 A5:2",
                "G5:3 F5:3 D5:2 Bb4:6 D5:2",
                "E5:3 E5:3 D5:2 C#5:4 A4:4",
                "R:16",
                "R:16",
                "R:16",
                "R:16",
                "R:16",
                "Bb4:2 D5:2 F5:4 F5:2 F5:2 Bb5:4",
                "G5:2 G5:2 F5:2 E5:2 C5:4 E5:4",
                "R:16",
                "R:16",
                "A5:6 A5:2 F5:4 D5:4",
                "Bb5:6 Bb5:2 G5:4 Eb5:4",
                "D5:3 C#5:3 A4:2 F5:3 E5:3 D5:2",
                "C#5:2 D5:2 C#5:2 A4:2 A4:4 R:4",
            ],
            HarmonyVolume = 0.15f,
        };
    }

    /// <summary>
    /// "Live Fire": 172 BPM in E minor, 16 bars. Staccato blip lead over a robotic crossing 16th arpeggio, octave bass
    /// and machine drums. A: Em–C–D–B; B: Am–Em with a chromatic climb, then a diminished run. The Training Bot.
    /// </summary>
    private static MusicTrack LiveFireTrack()
    {
        string[] em = ["E3", "G3", "B3", "E4"];
        string[] c = ["E3", "G3", "C4", "E4"];
        string[] d = ["D3", "F#3", "A3", "D4"];
        string[] b = ["D#3", "F#3", "B3", "D#4"];
        string[] am = ["E3", "A3", "C4", "E4"];
        string[] dim = ["D#3", "F#3", "A3", "C4"];
        return new MusicTrack(
            BossTrainer, "Live Fire", "172 BPM, E minor. Mechanical and sequenced, playful but tense; the Training Bot boss.", 172f,
            [
                ("E2", em), ("E2", em), ("C2", c), ("D2", d), ("E2", em), ("E2", em), ("C2", c), ("B1", b),
                ("A1", am), ("A1", am), ("E2", em), ("E2", em), ("C2", c), ("D2", d), ("D#2", dim), ("B1", b),
            ],
            [
                "E5:1 R:1 E5:1 R:1 G5:1 R:1 E5:1 R:1 B5:2 A5:2 G5:2 F#5:2",
                "E5:1 R:1 E5:1 R:1 G5:1 R:1 E5:1 R:1 D6:4 B5:4",
                "C6:1 R:1 C6:1 R:1 B5:1 R:1 G5:1 R:1 E5:2 G5:2 C6:2 E6:2",
                "D6:2 C6:2 B5:2 A5:2 F#5:4 D5:4",
                "B5:1 R:1 B5:1 R:1 A5:1 R:1 G5:1 R:1 F#5:2 G5:2 A5:2 B5:2",
                "E6:2 R:2 B5:2 R:2 G5:2 R:2 E5:2 R:2",
                "G5:2 C6:2 E6:2 C6:2 G5:2 C6:2 E6:2 G6:2",
                "F#6:4 D#6:4 B5:4 R:4",
                "A5:1 A5:1 R:2 C6:1 C6:1 R:2 E6:2 D6:2 C6:2 B5:2",
                "A5:1 A5:1 R:2 C6:1 C6:1 R:2 A5:8",
                "G5:1 G5:1 R:2 B5:1 B5:1 R:2 E6:2 D6:2 B5:2 G5:2",
                "F#5:2 G5:2 A5:2 B5:2 C6:2 C#6:2 D6:2 D#6:2",
                "E6:4 R:2 E6:2 D6:2 C6:2 G5:4",
                "F#6:4 R:2 F#6:2 E6:2 D6:2 A5:4",
                "A5:1 R:1 C6:1 R:1 D#6:1 R:1 F#6:1 R:1 D#6:1 R:1 C6:1 R:1 A5:1 R:1 F#5:1 R:1",
                "D#5:2 F#5:2 B5:2 D#6:2 F#6:4 R:4",
            ])
        {
            Bass = BassStyle.Octave,
            Drums = DrumStyle.Machine,
            ArpStep = 1,
            ArpVolume = 0.09f,
            ArpPattern = [0, 2, 1, 3, 0, 2, 1, 3, 0, 2, 1, 3, 2, 3, 1, 0],
            LeadDuty = 0.125f,
            LeadVolume = 0.28f,
        };
    }

    /// <summary>
    /// "Grinder": 166 BPM in C# minor (phrygian), 20 bars. Two detuned saws grind 16ths against the flat second,
    /// under a pad, metallic industrial drums and a dark lead that ends hammering up a diminished chord. A: C#m–D–A–G#;
    /// B: F#m–D–C#m–A–G (the tritone). The Asteroid Harvester.
    /// </summary>
    private static MusicTrack GrinderTrack()
    {
        string[] csm = ["C#3", "E3", "G#3", "C#4"];
        string[] d = ["D3", "F#3", "A3", "D4"];
        string[] a = ["C#3", "E3", "A3", "C#4"];
        string[] gs = ["C3", "D#3", "G#3", "C4"];
        string[] fsm = ["C#3", "F#3", "A3", "C#4"];
        string[] g = ["D3", "G3", "B3", "D4"];
        string[] dim = ["D#3", "F#3", "A3", "D#4"];
        return new MusicTrack(
            BossHarvester, "Grinder", "166 BPM, C# phrygian. Industrial, grinding and ominous; the Asteroid Harvester boss.", 166f,
            [
                ("C#2", csm), ("C#2", csm), ("D2", d), ("C#2", csm), ("C#2", csm), ("C#2", csm), ("A1", a), ("G#1", gs),
                ("F#1", fsm), ("F#1", fsm), ("D2", d), ("D2", d), ("C#2", csm), ("C#2", csm), ("A1", a), ("G1", g),
                ("C#2", csm), ("D2", d), ("D#2", dim), ("G#1", gs),
            ],
            [
                "C#5:6 D5:2 C#5:4 G#4:4",
                "E5:6 D5:2 C#5:8",
                "D5:6 E5:2 F#5:4 A5:4",
                "G#5:8 G5:4 E5:4",
                "C#6:6 B5:2 G#5:4 E5:4",
                "D6:6 C#6:2 G#5:8",
                "A5:4 G#5:4 E5:4 C#5:4",
                "C5:4 D#5:4 G#5:6 R:2",
                "F#5:2 F#5:2 A5:2 F#5:2 C#6:4 A5:4",
                "G#5:2 A5:2 G#5:2 F#5:2 C#5:8",
                "D5:2 F#5:2 A5:2 D6:2 C#6:4 A5:4",
                "F#5:4 E5:4 D5:4 C#5:4",
                "E5:2 E5:2 G#5:2 E5:2 C#6:6 R:2",
                "D6:2 C#6:2 B5:2 G#5:2 E5:8",
                "A5:2 C#6:2 E6:4 D6:4 C#6:4",
                "D6:4 B5:4 G5:4 F5:4",
                "C#6:4 R:2 C#6:2 R:2 C#6:2 C#6:4",
                "D6:4 R:2 D6:2 R:2 D6:2 D6:4",
                "D#6:4 R:2 D#6:2 R:2 F#6:2 A6:4",
                "G#6:4 F#6:2 E6:2 D#6:2 C6:2 G#5:4",
            ])
        {
            Bass = BassStyle.Grind,
            Drums = DrumStyle.Industrial,
            ArpStep = 2,
            ArpVolume = 0.05f,
            PadVolume = 0.05f,
            LeadDuty = 0.5f,
            LeadVolume = 0.26f,
        };
    }

    /// <summary>
    /// "Trench Run": 180 BPM in G minor, 24 bars. Opens on a ticking countdown lead that climbs Gm–Eb–F–D, breaks into a
    /// heroic theme over Gm–Eb–Bb–F, then a soaring climax and a chromatic turnaround. Relentless 16th bass, stabs and
    /// boss drums all the way. The Battlecruiser.
    /// </summary>
    private static MusicTrack TrenchRunTrack()
    {
        string[] gm = ["D3", "G3", "Bb3", "D4"];
        string[] eb = ["Eb3", "G3", "Bb3", "Eb4"];
        string[] f = ["F3", "A3", "C4", "F4"];
        string[] d = ["D3", "F#3", "A3", "D4"];
        string[] bb = ["D3", "F3", "Bb3", "D4"];
        return new MusicTrack(
            BossCruiser, "Trench Run", "180 BPM, G minor. Epic and relentless: a countdown into a heroic charge; the Battlecruiser boss.", 180f,
            [
                ("G1", gm), ("G1", gm), ("Eb2", eb), ("Eb2", eb), ("F2", f), ("F2", f), ("D2", d), ("D2", d),
                ("G1", gm), ("Eb2", eb), ("Bb1", bb), ("F2", f), ("G1", gm), ("Eb2", eb), ("F2", f), ("D2", d),
                ("Eb2", eb), ("F2", f), ("G1", gm), ("G1", gm), ("Eb2", eb), ("F2", f), ("D2", d), ("D2", d),
            ],
            [
                "D5:2 D5:2 D5:2 D5:2 D5:2 D5:2 G5:4",
                "D5:2 D5:2 D5:2 D5:2 F5:4 G5:4",
                "Eb5:2 Eb5:2 Eb5:2 Eb5:2 Eb5:2 Eb5:2 Bb5:4",
                "Eb5:2 Eb5:2 Eb5:2 Eb5:2 G5:4 Bb5:4",
                "F5:2 F5:2 F5:2 F5:2 F5:2 F5:2 C6:4",
                "F5:2 F5:2 F5:2 F5:2 A5:4 C6:4",
                "F#5:2 F#5:2 G5:2 G5:2 A5:2 A5:2 Bb5:2 B5:2",
                "C6:2 C#6:2 D6:4 R:2 D6:2 R:2 D6:2",
                "G5:4 Bb5:2 D6:2 G6:6 F6:2",
                "Eb6:4 D6:2 C6:2 Bb5:4 G5:4",
                "F5:4 Bb5:2 D6:2 F6:6 Eb6:2",
                "D6:4 C6:2 Bb5:2 A5:4 F5:4",
                "G5:4 Bb5:2 D6:2 G6:4 A6:4",
                "Bb6:6 A6:2 G6:4 Eb6:4",
                "F6:4 Eb6:2 D6:2 C6:4 A5:4",
                "F#5:2 A5:2 D6:2 F#6:2 A6:4 F#6:4",
                "G6:6 F6:2 Eb6:4 Bb5:4",
                "A6:6 G6:2 F6:4 C6:4",
                "Bb6:4 A6:2 G6:2 D6:4 Bb5:4",
                "G5:2 A5:2 Bb5:2 C6:2 D6:2 Eb6:2 F6:2 F#6:2",
                "G6:4 R:2 G6:2 F6:2 Eb6:2 D6:4",
                "A6:4 R:2 A6:2 G6:2 F6:2 C6:4",
                "D6:1 Eb6:1 E6:1 F6:1 F#6:4 A6:4 F#6:4",
                "D6:2 R:2 D6:2 R:2 F#5:2 G5:2 A5:2 C6:2",
            ])
        {
            Bass = BassStyle.Drive,
            Drums = DrumStyle.Boss,
            ArpStep = 1,
            ArpVolume = 0.07f,
            Stabs = [0, 3, 6, 10],
            StabVolume = 0.05f,
            LeadDuty = 0.25f,
            LeadVolume = 0.27f,
        };
    }

    /// <summary>
    /// "Silk Trap": 168 BPM in D minor with a flat second (Dm–Eb), 16 bars. Grinding detuned bass and robotic
    /// syncopated drums under a skittering lead that keeps snapping back to the root. The Astro Spider.
    /// </summary>
    private static MusicTrack SilkTrapTrack()
    {
        string[] dm = ["D3", "F3", "A3", "D4"];
        string[] eb = ["Eb3", "G3", "Bb3", "Eb4"];
        string[] c = ["C3", "E3", "G3", "C4"];
        string[] bb = ["D3", "F3", "Bb3", "D4"];
        string[] a = ["E3", "A3", "C#4", "E4"];
        string[] gm = ["D3", "G3", "Bb3", "D4"];
        return new MusicTrack(
            BossSpider, "Silk Trap", "168 BPM, D minor with a flat second. Creepy, skittering and mechanical; the Astro Spider boss.", 168f,
            [
                ("D2", dm), ("Eb2", eb), ("D2", dm), ("C2", c), ("Bb1", bb), ("Bb1", bb), ("A1", a), ("A1", a),
                ("D2", dm), ("D2", dm), ("Eb2", eb), ("D2", dm), ("Bb1", bb), ("G1", gm), ("A1", a), ("A1", a),
            ],
            [
                "D5:2 F5:2 A5:2 D6:2 C#6:2 D6:2 A5:4",
                "Eb6:4 D6:2 A5:2 F5:4 E5:4",
                "D5:2 F5:2 A5:2 D6:2 Eb6:2 D6:2 A5:4",
                "C6:4 Bb5:2 A5:2 G5:4 E5:4",
                "F5:3 A5:3 D6:2 F6:6 E6:2",
                "D6:4 C6:2 A5:2 Bb5:8",
                "A5:2 R:2 A5:2 R:2 C#6:2 E6:2 G6:4",
                "F6:2 E6:2 D6:2 C#6:2 A5:8",
                "D6:1 E6:1 F6:1 A6:1 D6:4 R:2 D6:2 Eb6:4",
                "D6:4 A5:2 F5:2 D5:8",
                "Eb6:2 D6:2 Bb5:2 G5:2 Bb5:4 Eb6:4",
                "D6:6 C6:2 A5:8",
                "Bb5:2 D6:2 F6:2 Bb6:2 A6:4 F6:4",
                "G6:4 F6:2 D6:2 Bb5:4 G5:4",
                "A5:2 C#6:2 E6:2 A6:2 G6:2 F6:2 E6:2 C#6:2",
                "D6:2 R:2 A5:2 R:2 F5:2 E5:2 C#5:2 A4:2",
            ])
        {
            Bass = BassStyle.Grind,
            Drums = DrumStyle.Machine,
            ArpStep = 1,
            ArpVolume = 0.07f,
            ArpPattern = [0, 2, 1, 3, 0, 2, 1, 3, 3, 1, 2, 0, 3, 1, 2, 0],
            LeadDuty = 0.125f,
            LeadVolume = 0.27f,
        };
    }

    /// <summary>
    /// "Iron Treads": 132 BPM in E minor, 16 bars. Slow and crushing: a galloping bass, industrial clanks and a
    /// marching lead that stomps up the chord. The Ultra Tank.
    /// </summary>
    private static MusicTrack IronTreadsTrack()
    {
        string[] em = ["E3", "G3", "B3", "E4"];
        string[] c = ["C3", "E3", "G3", "C4"];
        string[] d = ["D3", "F#3", "A3", "D4"];
        string[] b = ["B2", "D#3", "F#3", "B3"];
        string[] am = ["A3", "C4", "E4", "A4"];
        return new MusicTrack(
            BossTank, "Iron Treads", "132 BPM, E minor. Heavy, grinding and unstoppable; the Ultra Tank boss.", 132f,
            [
                ("E1", em), ("E1", em), ("C2", c), ("D2", d), ("E1", em), ("E1", em), ("C2", c), ("B1", b),
                ("A1", am), ("A1", am), ("E1", em), ("E1", em), ("C2", c), ("D2", d), ("B1", b), ("B1", b),
            ],
            [
                "E5:4 R:2 E5:2 G5:4 B5:4",
                "A5:2 G5:2 F#5:4 E5:8",
                "C6:4 R:2 C6:2 B5:4 G5:4",
                "A5:4 F#5:4 D5:8",
                "E5:2 E5:2 G5:2 B5:2 E6:6 D6:2",
                "B5:4 G5:2 E5:2 B4:8",
                "C6:4 E6:4 G6:4 E6:4",
                "F#6:4 D#6:4 B5:8",
                "A5:6 C6:2 E6:4 A6:4",
                "G6:4 E6:4 C6:8",
                "B5:6 G5:2 E5:4 B5:4",
                "E6:8 D6:4 B5:4",
                "C6:2 E6:2 G6:2 C6:2 E6:4 G6:4",
                "F#6:2 A6:2 D6:2 F#6:2 A6:8",
                "B6:4 A6:2 F#6:2 D#6:4 B5:4",
                "B5:2 R:2 B5:2 R:2 D#6:2 F#6:2 A6:2 B6:2",
            ])
        {
            Bass = BassStyle.Gallop,
            Drums = DrumStyle.Industrial,
            ArpStep = 2,
            ArpVolume = 0.05f,
            PadVolume = 0.04f,
            Stabs = [0, 6, 12],
            StabVolume = 0.06f,
            LeadDuty = 0.5f,
            LeadVolume = 0.28f,
        };
    }

    /// <summary>"Canopy Crash": 168 BPM in D minor, 8 bars. Galloping bass and taiko drums; Silverback.</summary>
    private static MusicTrack CanopyCrashTrack()
    {
        string[] dm = ["D3", "F3", "A3", "D4"];
        string[] bb = ["D3", "F3", "Bb3", "D4"];
        string[] c = ["C3", "E3", "G3", "C4"];
        string[] a = ["C#3", "E3", "A3", "C#4"];
        return new MusicTrack(
            BossSilverback, "Canopy Crash", "168 BPM, D minor. Thumping and primal; the Silverback boss.", 168f,
            [("D2", dm), ("D2", dm), ("Bb1", bb), ("C2", c), ("D2", dm), ("D2", dm), ("Bb1", bb), ("A1", a)],
            [
                "D5:2 R:2 D5:2 F5:2 A5:4 G5:4",
                "F5:2 E5:2 D5:4 A4:8",
                "Bb4:2 D5:2 F5:2 Bb5:2 A5:4 F5:4",
                "G5:4 E5:4 C5:8",
                "D6:2 R:2 D6:2 C6:2 A5:4 F5:4",
                "G5:2 A5:2 F5:2 E5:2 D5:8",
                "Bb5:4 A5:2 G5:2 F5:4 D5:4",
                "C#5:2 E5:2 A5:2 C#6:2 E6:4 A5:4",
            ])
        {
            Bass = BassStyle.Gallop,
            Drums = DrumStyle.Taiko,
            Stabs = [0, 6, 10],
            StabVolume = 0.05f,
            LeadDuty = 0.25f,
            LeadVolume = 0.28f,
        };
    }

    /// <summary>"Abyss": 132 BPM in E minor, 8 bars. Droning bass, half-time drums, a slow pad; the squid and the Phantom.</summary>
    private static MusicTrack AbyssTrack()
    {
        string[] em = ["E3", "G3", "B3", "E4"];
        string[] c = ["E3", "G3", "C4", "E4"];
        string[] am = ["C3", "E3", "A3", "C4"];
        string[] b = ["D#3", "F#3", "B3", "D#4"];
        return new MusicTrack(
            BossAbyss, "Abyss", "132 BPM, E minor. Cold and looming; the squid and the Phantom.", 132f,
            [("E2", em), ("E2", em), ("C2", c), ("B1", b), ("E2", em), ("E2", em), ("A1", am), ("B1", b)],
            [
                "E5:6 G5:2 B5:8",
                "A5:4 G5:4 F#5:8",
                "E5:4 G5:4 C6:6 B5:2",
                "B5:8 D#5:8",
                "E6:6 D6:2 B5:8",
                "C6:4 B5:4 G5:8",
                "A5:4 C6:4 E6:4 C6:4",
                "B5:4 A5:2 F#5:2 D#5:8",
            ])
        {
            Bass = BassStyle.Drone,
            Drums = DrumStyle.Half,
            ArpStep = 2,
            ArpVolume = 0.07f,
            PadVolume = 0.06f,
            LeadDuty = 0.125f,
            LeadVolume = 0.26f,
        };
    }

    /// <summary>"Colossus": 160 BPM in G minor, 8 bars. Driving bass, machine drums; the Terraformer and the Combiner.</summary>
    private static MusicTrack ColossusTrack()
    {
        string[] gm = ["G3", "Bb3", "D4", "G4"];
        string[] eb = ["G3", "Bb3", "Eb4", "G4"];
        string[] f = ["F3", "A3", "C4", "F4"];
        string[] d = ["F#3", "A3", "D4", "F#4"];
        return new MusicTrack(
            BossColossus, "Colossus", "160 BPM, G minor. Huge and mechanical; the Terraformer and the Combiner.", 160f,
            [("G1", gm), ("G1", gm), ("Eb2", eb), ("F2", f), ("G1", gm), ("G1", gm), ("Eb2", eb), ("D2", d)],
            [
                "G5:4 D5:4 G5:2 A5:2 Bb5:4",
                "A5:2 G5:2 F5:4 D5:8",
                "Eb5:4 G5:4 Bb5:4 Eb6:4",
                "D6:4 C6:4 A5:8",
                "G6:4 F6:2 D6:2 Bb5:4 G5:4",
                "A5:2 Bb5:2 C6:2 D6:2 G5:8",
                "Eb6:2 D6:2 C6:2 Bb5:2 C6:4 Eb6:4",
                "D6:2 A5:2 F#5:2 A5:2 D6:8",
            ])
        {
            Bass = BassStyle.Drive,
            Drums = DrumStyle.Machine,
            Stabs = [0, 4, 10],
            StabVolume = 0.05f,
            LeadDuty = 0.25f,
            LeadVolume = 0.28f,
        };
    }

    /// <summary>"Warlord": 182 BPM in F# minor, 8 bars. Hammering bass, surging drums and stabs; the Fang Claw and the finale.</summary>
    private static MusicTrack WarlordTrack()
    {
        string[] fsm = ["F#3", "A3", "C#4", "F#4"];
        string[] d = ["D3", "F#3", "A3", "D4"];
        string[] e = ["E3", "G#3", "B3", "E4"];
        string[] cs = ["C#3", "F3", "G#3", "C#4"];
        return new MusicTrack(
            BossFang, "Warlord", "182 BPM, F# minor. Furious and final; the Fang Claw.", 182f,
            [("F#1", fsm), ("F#1", fsm), ("D2", d), ("E2", e), ("F#1", fsm), ("F#1", fsm), ("D2", d), ("C#2", cs)],
            [
                "F#5:2 F#5:2 A5:2 C#6:2 F#6:4 E6:4",
                "C#6:2 A5:2 F#5:4 C#5:8",
                "D6:2 F#6:2 A6:2 F#6:2 D6:4 A5:4",
                "B5:2 G#5:2 E5:4 G#5:4 B5:4",
                "F#6:3 E6:3 C#6:2 A5:4 C#6:4",
                "F#6:4 G#6:2 A6:2 F#6:8",
                "A6:2 F#6:2 D6:2 A5:2 B5:4 D6:4",
                "C#6:2 F5:2 G#5:2 C#6:2 F6:4 G#6:4",
            ])
        {
            Bass = BassStyle.Hammer,
            Drums = DrumStyle.Surge,
            Stabs = [0, 3, 6, 10],
            StabVolume = 0.05f,
            LeadDuty = 0.25f,
            LeadVolume = 0.28f,
        };
    }

    /// <summary>
    /// "Three Heads": 176 BPM in C minor, 16 bars. Octave bass, boss drums and stabs, the lead answering itself in
    /// a harmony line a third up, like heads snapping in turn. The Hydra.
    /// </summary>
    private static MusicTrack ThreeHeadsTrack()
    {
        string[] cm = ["C3", "Eb3", "G3", "C4"];
        string[] ab = ["Eb3", "Ab3", "C4", "Eb4"];
        string[] bb = ["D3", "F3", "Bb3", "D4"];
        string[] g = ["D3", "G3", "B3", "D4"];
        string[] fm = ["C3", "F3", "Ab3", "C4"];
        return new MusicTrack(
            BossHydra, "Three Heads", "176 BPM, C minor. Savage and lunging; the Hydra boss.", 176f,
            [
                ("C2", cm), ("C2", cm), ("Ab1", ab), ("Bb1", bb), ("C2", cm), ("C2", cm), ("Ab1", ab), ("G1", g),
                ("F1", fm), ("F1", fm), ("C2", cm), ("C2", cm), ("Ab1", ab), ("Bb1", bb), ("G1", g), ("G1", g),
            ],
            [
                "C5:2 Eb5:2 G5:2 C6:2 Bb5:4 G5:4",
                "Ab5:4 G5:2 Eb5:2 C5:8",
                "Ab5:2 C6:2 Eb6:2 Ab6:2 G6:4 Eb6:4",
                "F6:4 D6:4 Bb5:8",
                "C6:3 G5:3 C6:2 Eb6:6 D6:2",
                "C6:4 Bb5:2 G5:2 Eb5:8",
                "Ab5:2 Bb5:2 C6:2 Eb6:2 F6:4 Eb6:4",
                "D6:2 B5:2 G5:2 B5:2 D6:2 F6:2 G6:4",
                "Ab6:6 G6:2 F6:4 C6:4",
                "Ab5:2 C6:2 F6:2 Ab6:2 G6:8",
                "G6:4 Eb6:2 C6:2 G5:4 C6:4",
                "Eb6:2 D6:2 C6:2 Bb5:2 C6:8",
                "Eb6:4 Ab6:4 C7:4 Ab6:4",
                "Bb6:4 F6:4 D6:8",
                "B5:2 D6:2 G6:2 B6:2 Ab6:2 G6:2 F6:2 D6:2",
                "G6:2 R:2 G6:2 R:2 B5:2 D6:2 F6:2 G6:2",
            ])
        {
            Bass = BassStyle.Octave,
            Drums = DrumStyle.Boss,
            ArpStep = 1,
            ArpVolume = 0.06f,
            Stabs = [0, 3, 8, 11],
            StabVolume = 0.05f,
            Harmony =
            [
                "R:8 Eb5:4 Bb4:4", "C5:4 Bb4:2 G4:2 Eb4:8", "R:8 Bb5:4 G5:4", "Ab5:4 F5:4 D5:8",
                "R:8 G5:6 F5:2", "Eb5:4 D5:2 Bb4:2 G4:8", "R:8 Ab5:4 G5:4", "F5:2 D5:2 B4:2 D5:2 F5:2 Ab5:2 B5:4",
                "C6:6 Bb5:2 Ab5:4 F5:4", "R:8 Bb5:8", "Bb5:4 G5:2 Eb5:2 Eb5:4 G5:4", "G5:2 F5:2 Eb5:2 D5:2 Eb5:8",
                "C6:4 Eb6:4 Ab6:4 Eb6:4", "F6:4 D6:4 Bb5:8", "R:8 F6:2 Eb6:2 D6:2 B5:2", "B5:2 R:2 B5:2 R:2 G5:2 B5:2 D6:2 B5:2",
            ],
            HarmonyVolume = 0.13f,
            LeadDuty = 0.25f,
            LeadVolume = 0.27f,
        };
    }

    /// <summary>
    /// "Steel Ronin": 184 BPM in A minor, 24 bars, the lead in the hirajoshi scale (A B C E F) with fast 16th runs.
    /// Octave bass, taiko drums and stabs. A: Am–F–E5; B: F–E5–Dm with a harmonic-minor climb; C: the theme an octave
    /// up. The Robo Warrior and the campaign finale.
    /// </summary>
    private static MusicTrack SteelRoninTrack()
    {
        string[] am = ["A3", "C4", "E4", "A4"];
        string[] f = ["F3", "A3", "C4", "F4"];
        string[] e5 = ["E3", "B3", "E4", "B4"];
        string[] fmaj7 = ["F3", "A3", "C4", "E4"];
        string[] dm = ["D3", "F3", "A3", "D4"];
        string[] e = ["E3", "G#3", "B3", "E4"];
        return new MusicTrack(
            BossWarrior, "Steel Ronin", "184 BPM, A hirajoshi. Martial, fierce and fast; the Robo Warrior finale.", 184f,
            [
                ("A1", am), ("A1", am), ("F1", f), ("E2", e5), ("A1", am), ("A1", am), ("F1", fmaj7), ("E2", e5),
                ("F1", f), ("F1", f), ("E2", e5), ("E2", e5), ("D2", dm), ("D2", dm), ("E2", e5), ("E2", e),
                ("A1", am), ("F1", f), ("E2", e5), ("A1", am), ("F1", f), ("F1", fmaj7), ("E2", e5), ("E2", e),
            ],
            [
                "A5:2 B5:2 C6:2 E6:2 A6:4 F6:2 E6:2",
                "C6:3 B5:3 A5:2 E5:8",
                "F5:2 A5:2 C6:2 F6:2 E6:4 C6:4",
                "B5:3 C6:3 B5:2 E5:4 F5:2 E5:2",
                "A5:1 B5:1 C6:1 E6:1 A6:4 R:2 A6:2 F6:2 E6:2",
                "C6:4 E6:2 C6:2 B5:4 A5:4",
                "F6:4 E6:2 C6:2 A5:4 F5:4",
                "E5:2 F5:2 A5:2 B5:2 C6:2 B5:2 F5:2 E5:2",
                "A6:6 F6:2 E6:4 C6:4",
                "F6:2 E6:2 C6:2 A5:2 C6:8",
                "B5:6 C6:2 B5:4 F5:4",
                "E5:1 F5:1 A5:1 B5:1 C6:1 E6:1 F6:1 A6:1 B6:8",
                "A6:4 F6:2 D6:2 A5:4 F5:4",
                "D6:2 F6:2 A6:2 D6:2 C6:4 A5:4",
                "B5:2 R:2 B5:2 R:2 B5:2 C6:2 B5:2 A5:2",
                "G#5:2 A5:2 B5:2 C6:2 D6:2 E6:2 F6:2 G#6:2",
                "A6:6 E6:2 C6:4 A5:4",
                "F6:4 E6:2 C6:2 F6:4 A6:4",
                "B6:6 A6:2 F6:4 E6:4",
                "C6:2 B5:2 A5:2 E5:2 A5:8",
                "F5:2 A5:2 C6:2 E6:2 F6:2 E6:2 C6:2 A5:2",
                "E6:4 F6:2 E6:2 C6:4 A5:4",
                "B5:2 B5:2 C6:2 B5:2 F6:2 E6:2 C6:2 B5:2",
                "E6:2 R:2 E6:2 R:2 G#5:2 B5:2 D6:2 E6:2",
            ])
        {
            Bass = BassStyle.Octave,
            Drums = DrumStyle.Taiko,
            ArpStep = 2,
            ArpVolume = 0.06f,
            Stabs = [0, 10],
            StabVolume = 0.05f,
            LeadDuty = 0.25f,
            LeadVolume = 0.27f,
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
                int[] pattern = track.ArpPattern ?? [0, 1, 2, 3, 2, 1, 2, 3, 0, 1, 2, 3, 2, 3, 2, 1];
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

            if (track.Stabs is { } stabs)
            {
                foreach (int i in stabs)
                {
                    foreach (string note in arp.Skip(1))
                    {
                        voices.Add(Note(Waveform.Saw, Midi(note) + 12, barStart + (i * step), 2 * step,
                            volume: track.StabVolume, lowpass: 2600f, decay: 0.08f, sustain: 0.3f));
                    }
                }
            }

            AddDrums(voices, track.Drums, barStart, step, bar);
            AddLead(voices, track, track.Lead[bar], barStart, step);
            if (track.Harmony is { } harmony)
            {
                AddLine(voices, harmony[bar], barStart, step, track.HarmonyVolume, duty: 0.5f, withOctave: false);
            }
        }

        // Drum fills and stabs late in the last bar are trimmed so nothing rings past the loop point.
        List<SynthVoice> fitted = [.. voices.Select(v => FitTo(v, loop))];
        return new SfxPreset("music-" + track.Id, fitted) { Volume = track.Volume, Loop = true };
    }

    /// <summary>Shortens <paramref name="voice"/> (hold first, then decay) so it is silent by <paramref name="end"/>.</summary>
    private static SynthVoice FitTo(SynthVoice voice, float end)
    {
        float over = voice.EndSeconds - end;
        if (over <= 0f)
        {
            return voice;
        }

        float hold = MathF.Max(0f, voice.Hold - over);
        over -= voice.Hold - hold;
        float decay = MathF.Max(0f, voice.Decay - over);
        return voice with { Hold = hold, Decay = decay };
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

            case BassStyle.Octave:
                for (int i = 0; i < 16; i++)
                {
                    float volume = i % 4 == 0 ? 0.48f : 0.32f;
                    int midi = i % 2 == 1 ? root + 12 : root;
                    voices.Add(Note(Waveform.Saw, midi, barStart + (i * step), step, volume: volume, lowpass: 1200f, decay: 0.04f, sustain: 0.4f));
                }

                break;

            case BassStyle.Gallop:
                int[] beatOffsets = [0, 0, 7, 12];
                for (int beat = 0; beat < 4; beat++)
                {
                    int midi = root + beatOffsets[beat];
                    float beatStart = barStart + (beat * 4 * step);
                    (int At, int Length, float Volume)[] hits = [(0, 2, 0.5f), (2, 1, 0.36f), (3, 1, 0.4f)];
                    foreach ((int at, int length, float volume) in hits)
                    {
                        voices.Add(Note(Waveform.Saw, midi, beatStart + (at * step), length * step, volume: volume, lowpass: 950f, decay: 0.05f, sustain: 0.5f));
                        voices.Add(Note(Waveform.Square, midi + 12, beatStart + (at * step), length * step, volume: volume * 0.3f, lowpass: 700f, decay: 0.05f, sustain: 0.4f, duty: 0.3f));
                    }
                }

                break;

            case BassStyle.Grind:
                int[] offsets = [0, 0, 12, 0, 1, 0, 0, 12, 0, 0, 12, 0, 1, 0, 13, 12];
                for (int i = 0; i < 16; i++)
                {
                    float volume = i % 4 == 0 ? 0.4f : 0.28f;
                    int midi = root + offsets[i];
                    float start = barStart + (i * step);
                    voices.Add(Note(Waveform.Saw, midi, start, step, volume: volume, lowpass: 700f, decay: 0.05f, sustain: 0.5f));
                    voices.Add(Note(Waveform.Saw, midi, start, step, volume: volume * 0.8f, lowpass: 700f, decay: 0.05f, sustain: 0.5f, cents: 16f));
                    voices.Add(Note(Waveform.Square, midi, start, step, volume: volume * 0.3f, lowpass: 450f, decay: 0.04f, sustain: 0.4f, duty: 0.125f));
                }

                break;

            case BassStyle.Hammer:
                int[] hammer = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 12];
                for (int i = 0; i < 16; i++)
                {
                    bool accent = i is 0 or 3 or 6 or 9 or 12 or 14;
                    float volume = accent ? 0.5f : 0.28f;
                    int midi = root + hammer[i];
                    float start = barStart + (i * step);
                    voices.Add(Note(Waveform.Saw, midi, start, step, volume: volume, lowpass: 1000f, decay: 0.04f, sustain: 0.4f));
                    if (accent)
                    {
                        voices.Add(Note(Waveform.Square, midi + 12, start, step, volume: volume * 0.3f, lowpass: 700f, decay: 0.04f, sustain: 0.4f, duty: 0.3f));
                    }
                }

                break;
        }
    }

    private static void AddLead(List<SynthVoice> voices, MusicTrack track, string bar, float barStart, float step) =>
        AddLine(voices, bar, barStart, step, track.LeadVolume, track.LeadDuty, withOctave: true);

    /// <summary>
    /// One bar of a melody line in "note:16ths" tokens: a square voice, optionally doubled by a triangle an octave down.
    /// </summary>
    private static void AddLine(List<SynthVoice> voices, string bar, float barStart, float step, float volume, float duty, bool withOctave)
    {
        float time = barStart;
        foreach (string token in bar.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = token.Split(':');
            float length = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) * step;
            if (parts[0] != "R")
            {
                int midi = Midi(parts[0]);
                voices.Add(Note(Waveform.Square, midi, time, length, volume: volume, lowpass: 4500f, decay: 0.1f, sustain: 0.7f, duty: duty, vibrato: length > 3 * step));
                if (withOctave)
                {
                    voices.Add(Note(Waveform.Triangle, midi - 12, time, length, volume: volume * 0.6f, lowpass: 0f, decay: 0.1f, sustain: 0.7f));
                }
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

            case DrumStyle.Boss:
            {
                bool fill = bar % 4 == 3;
                if (bar % 4 == 0)
                {
                    Crash(voices, barStart);
                }

                Kicks(voices, barStart, step, fill ? [0, 4, 8] : [0, 4, 7, 8, 12, 14]);
                Snares(voices, barStart, step, fill ? [4, 12, 14] : [4, 12]);
                for (int i = 0; i < (fill ? 8 : 16); i++)
                {
                    Hat(voices, barStart, step, i, open: i is 6 && !fill, volume: i % 2 == 0 ? 0.12f : 0.07f);
                }

                if (fill)
                {
                    // High, mid and low toms tumbling down into the next phrase.
                    float[] toms = [330f, 330f, 290f, 290f, 220f, 220f, 165f, 165f];
                    for (int i = 0; i < toms.Length; i++)
                    {
                        Tom(voices, barStart + ((8 + i) * step), toms[i], volume: 0.5f + (i * 0.03f), decay: 0.1f);
                    }
                }

                break;
            }

            case DrumStyle.Machine:
            {
                bool fill = bar % 4 == 3;
                if (bar % 8 == 0)
                {
                    Crash(voices, barStart);
                }

                Kicks(voices, barStart, step, fill ? [0, 3, 6] : [0, 3, 6, 8, 11, 14]);
                Snares(voices, barStart, step, fill ? [4] : [4, 12]);
                for (int i = 0; i < 16; i++)
                {
                    Hat(voices, barStart, step, i, open: false, volume: i % 4 == 2 ? 0.13f : 0.06f);
                }

                int[] blips = [2, 10];
                foreach (int i in blips)
                {
                    voices.Add(Note(Waveform.Square, 96 + (bar % 2 == 0 ? 0 : 7), barStart + (i * step), step, volume: 0.06f, lowpass: 0f, decay: 0.02f, sustain: 0.2f, duty: 0.25f));
                }

                if (fill)
                {
                    Roll(voices, barStart, step, from: 8, to: 15);
                }

                break;
            }

            case DrumStyle.Industrial:
            {
                bool fill = bar % 4 == 3;
                if (bar % 4 == 0)
                {
                    Crash(voices, barStart);
                }

                Kicks(voices, barStart, step, fill ? [0, 3, 8] : [0, 3, 8, 11]);
                Snares(voices, barStart, step, fill ? [4] : [4, 12]);
                for (int i = 0; i < 16; i += 2)
                {
                    Hat(voices, barStart, step, i, open: false, volume: 0.07f);
                }

                int[] clanks = [2, 6, 10, 14];
                foreach (int i in clanks)
                {
                    Clank(voices, barStart + (i * step), volume: i == 14 ? 0.16f : 0.12f);
                }

                if (fill)
                {
                    float[] toms = [196f, 175f, 147f, 131f, 110f, 98f, 82f, 73f];
                    for (int i = 0; i < toms.Length; i++)
                    {
                        Tom(voices, barStart + ((8 + i) * step), toms[i], volume: 0.6f, decay: 0.1f);
                    }
                }

                break;
            }

            case DrumStyle.Taiko:
            {
                bool fill = bar % 4 == 3;
                if (bar % 4 == 0)
                {
                    Crash(voices, barStart);
                }

                Kicks(voices, barStart, step, [0, 8]);
                Snares(voices, barStart, step, [4, 12]);
                int[] drums = fill ? [0, 3, 6] : [0, 3, 6, 10, 11];
                foreach (int i in drums)
                {
                    Tom(voices, barStart + (i * step), 98f, volume: 0.6f, decay: 0.16f);
                }

                int[] rims = [2, 7, 10, 15];
                foreach (int i in rims)
                {
                    Clank(voices, barStart + (i * step), volume: 0.07f);
                }

                for (int i = 0; i < 16; i += 2)
                {
                    Hat(voices, barStart, step, i, open: false, volume: 0.09f);
                }

                if (fill)
                {
                    // A rising run across the drums.
                    float[] run = [98f, 110f, 131f, 147f, 165f, 196f, 220f];
                    for (int i = 0; i < run.Length; i++)
                    {
                        Tom(voices, barStart + ((9 + i) * step), run[i], volume: 0.5f + (i * 0.04f), decay: 0.09f);
                    }
                }

                break;
            }

            case DrumStyle.Surge:
            {
                int phase = bar % 8;
                bool driving = phase >= 4;
                if (phase is 0 or 4)
                {
                    Crash(voices, barStart);
                }

                Kicks(voices, barStart, step, driving ? [0, 3, 6, 9, 12, 14] : [0, 4, 8, 12]);
                Snares(voices, barStart, step, phase switch
                {
                    3 => [4, 12, 13, 14, 15],
                    7 => [4],
                    _ => [4, 12],
                });
                for (int i = 0; i < 16; i += driving ? 1 : 2)
                {
                    Hat(voices, barStart, step, i, open: !driving && i == 14 && phase != 3, volume: i % 4 == 2 ? 0.14f : driving ? 0.07f : 0.1f);
                }

                if (phase == 7)
                {
                    Roll(voices, barStart, step, from: 8, to: 15);
                }

                break;
            }
        }
    }

    /// <summary>A long noise crash at the top of a phrase.</summary>
    private static void Crash(List<SynthVoice> voices, float at) =>
        voices.Add(new SynthVoice { Wave = Waveform.Noise, Frequency = 9000f, Delay = at, Attack = 0.002f, Decay = 0.5f, Sustain = 0f, Hold = 0f, Release = 0.05f, Volume = 0.2f, Lowpass = 9000f });

    /// <summary>A pitched tom: a triangle thump that drops in pitch.</summary>
    private static void Tom(List<SynthVoice> voices, float at, float frequency, float volume, float decay) =>
        voices.Add(new SynthVoice { Wave = Waveform.Triangle, Frequency = frequency, Sweep = 0.55f, Delay = at, Attack = 0.001f, Decay = decay, Sustain = 0f, Hold = 0f, Release = 0.01f, Volume = volume });

    /// <summary>A metallic clank (a short pitched square over a burst of noise): industrial off-beats and rim clicks.</summary>
    private static void Clank(List<SynthVoice> voices, float at, float volume)
    {
        voices.Add(new SynthVoice { Wave = Waveform.Square, Frequency = 1400f, Sweep = 0.7f, Duty = 0.3f, Delay = at, Attack = 0.001f, Decay = 0.05f, Sustain = 0f, Hold = 0f, Release = 0.005f, Volume = volume, Lowpass = 5000f });
        voices.Add(new SynthVoice { Wave = Waveform.Noise, Frequency = 7000f, Delay = at, Attack = 0.001f, Decay = 0.04f, Sustain = 0f, Hold = 0f, Release = 0.005f, Volume = volume * 1.2f, Lowpass = 7000f });
    }

    /// <summary>A snare roll on every 16th from <paramref name="from"/> to <paramref name="to"/>, growing louder.</summary>
    private static void Roll(List<SynthVoice> voices, float barStart, float step, int from, int to)
    {
        for (int i = from; i <= to; i++)
        {
            float volume = 0.25f + (0.35f * (i - from) / Math.Max(1, to - from));
            float decay = MathF.Min(0.07f, step - 0.01f);
            voices.Add(new SynthVoice { Wave = Waveform.Noise, Frequency = 6000f, Delay = barStart + (i * step), Attack = 0.001f, Decay = decay, Sustain = 0.15f, Hold = 0f, Release = 0.005f, Volume = volume, Lowpass = 5000f });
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
    private static SynthVoice Note(Waveform wave, int midi, float start, float length, float volume, float lowpass, float decay, float sustain, float duty = 0.5f, bool vibrato = false, float cents = 0f)
    {
        const float attack = 0.004f;
        float release = MathF.Min(0.04f, length * 0.25f);
        decay = MathF.Min(decay, length - attack - release);
        float hold = MathF.Max(0f, length - attack - decay - release - 0.002f);

        return new SynthVoice
        {
            Wave = wave,
            Frequency = MidiToHz(midi) * MathF.Pow(2f, cents / 1200f),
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
