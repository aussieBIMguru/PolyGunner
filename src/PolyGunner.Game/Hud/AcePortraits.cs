using System.Numerics;

namespace PolyGunner.Game.Hud;

/// <summary>
/// The rival aces' 16×16 comms faces, in the same string format as <see cref="Portraits"/>. They wear Fang Squadron's
/// dark red flight suits rather than the squad's blue.
/// </summary>
public static class AcePortraits
{
    private static readonly Vector4 _suit = Engine.Rendering.Palette.Hex(0x7A1E22);

    /// <summary>Vex: a green viper with purple scales, slit yellow eyes and a forked tongue.</summary>
    public static Portrait Vex { get; } = new(
        [
            "................",
            ".....kkkkkk.....",
            "....kggggggk....",
            "...kgpggggpgk...",
            "..kggggggggggk..",
            "..kgykggggkygk..",
            "..kggggggggggk..",
            "..kdgggppgggdk..",
            "...kdggggggdk...",
            "...kddggggddk...",
            "....kddkkddk....",
            ".....kddddk.....",
            "......kddk......",
            ".....kccccck....",
            "...kccccccccck..",
            ".kcccccccccccck.",
        ],
        Colours(('k', 0x10140C), ('g', 0x4E9A3A), ('d', 0x2E5A24), ('p', 0x7A3AA0), ('y', 0xF0D020), ('r', 0xD02040), ('m', 0x401018)),
        new Dictionary<int, string>
        {
            [10] = "....kdmmmmdk....",
            [11] = ".....kmrrmk.....",
        },
        new Dictionary<int, string>
        {
            [5] = "..kgkkggggkkgk..",
        });

    /// <summary>Gnash: a spotted hyena with mad red eyes and a permanent toothy grin.</summary>
    public static Portrait Gnash { get; } = new(
        [
            ".kk..........kk.",
            ".ksk........ksk.",
            ".kssk......kssk.",
            "..kstkkkkkktsk..",
            "..kttttssttttk..",
            ".ktsttttttttstk.",
            ".ktteekttkeettk.",
            ".kttttttttttttk.",
            "..kttssnnssttk..",
            "..kssssssssssk..",
            "..kmwwwwwwwwmk..",
            "...kssssssssk...",
            "....kssssssk....",
            ".....kkkkkk.....",
            "...kcccccccck...",
            ".kcccccccccccck.",
        ],
        Colours(('k', 0x201810), ('t', 0xC8A060), ('s', 0x6A4A28), ('w', 0xF0F0E0), ('e', 0xE04020), ('n', 0x101010), ('m', 0x5A1010)),
        new Dictionary<int, string>
        {
            [10] = "..kwwwwwwwwwwk..",
            [11] = "...kmmmmmmmmk...",
        },
        new Dictionary<int, string>
        {
            [6] = ".kttkkkttkkkttk.",
        });

    /// <summary>Talon: a brown hawk with a cream face and a hooked yellow beak.</summary>
    public static Portrait Talon { get; } = new(
        [
            "......kkkk......",
            "....kkbbbbkk....",
            "...kbbbbbbbbk...",
            "..kbbbbbbbbbbk..",
            "..kbbllbbllbbk..",
            "..kbekbbbbekbk..",
            "..kbllbyybllbk..",
            "..kbllyyyyllbk..",
            "...kbbyyyobbk...",
            "...kbbbyoobbk...",
            "....kbllllbk....",
            ".....kbllbk.....",
            "......kbbk......",
            ".....kcccck.....",
            "...kccccccccck..",
            ".kcccccccccccck.",
        ],
        Colours(('k', 0x1A1008), ('b', 0x6A4020), ('l', 0xE8D8B0), ('y', 0xF0B020), ('o', 0xA06010), ('e', 0xFFE040), ('m', 0x501010)),
        new Dictionary<int, string>
        {
            [9] = "...kbbbmmobbk...",
            [10] = "....kbommobk....",
        },
        new Dictionary<int, string>
        {
            [5] = "..kbkkbbbbkkbk..",
        });

    /// <summary>Krunch: a grey rhino with a big ivory horn and tiny eyes.</summary>
    public static Portrait Krunch { get; } = new(
        [
            ".kk..........kk.",
            ".kgk........kgk.",
            ".kggkkkkkkkkggk.",
            "..kggggggggggk..",
            "..kgdggggggdgk..",
            "..kgekggggkegk..",
            "..kgggghhggggk..",
            "..kggghhhhgggk..",
            "...kgghhhhggk...",
            "...kggghhgggk...",
            "...kdggggggdk...",
            "...kddkkkkddk...",
            "....kddddddk....",
            ".....kkkkkk.....",
            "...kcccccccck...",
            ".kcccccccccccck.",
        ],
        Colours(('k', 0x18181C), ('g', 0x8A8A90), ('d', 0x505058), ('h', 0xE8E0C8), ('e', 0x101010), ('m', 0x401818)),
        new Dictionary<int, string>
        {
            [11] = "...kdmmmmmmdk...",
            [12] = "....kdmmmmdk....",
        },
        new Dictionary<int, string>
        {
            [5] = "..kgkkggggkkgk..",
        });

    /// <summary>Every ace portrait (for tests).</summary>
    public static IEnumerable<Portrait> All => [Vex, Gnash, Talon, Krunch];

    private static Dictionary<char, Vector4> Colours(params (char Key, int Hex)[] entries)
    {
        var palette = new Dictionary<char, Vector4> { ['c'] = _suit };
        foreach ((char key, int hex) in entries)
        {
            palette[key] = Engine.Rendering.Palette.Hex(hex);
        }

        return palette;
    }
}
