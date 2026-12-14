using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Crew;

namespace PolyGunner.Game.Hud;

/// <summary>
/// A 16×16 pixel-art face for the comms window, defined in code like the pixel font. Each row is a string of
/// palette keys ('.' = transparent). Talking swaps in the open-mouth rows; blinking swaps in the closed-eye rows.
/// </summary>
/// <param name="Rows">Sixteen rows of sixteen palette keys.</param>
/// <param name="Palette">Colour for each key.</param>
/// <param name="MouthOpen">Rows replaced while the mouth is open.</param>
/// <param name="Blink">Rows replaced while the eyes are shut.</param>
public sealed record Portrait(
    string[] Rows,
    IReadOnlyDictionary<char, Vector4> Palette,
    IReadOnlyDictionary<int, string> MouthOpen,
    IReadOnlyDictionary<int, string> Blink)
{
    /// <summary>Crew portrait width and height in pixels (commanders are <see cref="CommanderSize"/>).</summary>
    public const int Size = 16;

    /// <summary>Commander portrait width and height in pixels.</summary>
    public const int CommanderSize = 32;

    /// <summary>Width in pixels (the length of a row).</summary>
    public int Width => Rows.Length > 0 ? Rows[0].Length : 0;

    /// <summary>Height in pixels (the number of rows).</summary>
    public int Height => Rows.Length;

    /// <summary>The row to draw, given mouth and eye state.</summary>
    public string Row(int row, bool mouthOpen, bool blinking)
    {
        if (mouthOpen && MouthOpen.TryGetValue(row, out string? open))
        {
            return open;
        }

        if (blinking && Blink.TryGetValue(row, out string? shut))
        {
            return shut;
        }

        return Rows[row];
    }
}

/// <summary>The crew's portraits.</summary>
public static class Portraits
{
    private static readonly Vector4 _suit = Engine.Rendering.Palette.Hex(0x3A5A9A);

    /// <summary>Grizz: an old brown bear with a greying muzzle, a scar over one eye and a broken tooth.</summary>
    public static Portrait Grizz { get; } = new(
        [
            "..kk........kk..",
            ".kddk......kddk.",
            ".kdbbkkkkkkbbdk.",
            "..kbbbbbbbbbbk..",
            ".kbbbbbbbbbbbbk.",
            "kbbbbbbbbbbsbbbk",
            "kbbbebbbbbbebbbk",
            "kbbbbbGGGGbbsbbk",
            "kbbbbGnnnnGbbbbk",
            "kbbbbGGnnGGbbbbk",
            ".kbbbGGGGGGbbbk.",
            ".kbbbGkkkkGbbbk.",
            "..kbbGGGGGGbbk..",
            "...kbbGGGGbbk...",
            "....kkkkkkkk....",
            "..cccccccccccc..",
        ],
        Colours(('k', 0x24160E), ('b', 0x7A4A28), ('d', 0x5A3418), ('G', 0xB0A490), ('n', 0x1A1010), ('e', 0xE0A020),
            ('s', 0xC88070), ('w', 0xF0ECE0), ('m', 0x601818)),
        new Dictionary<int, string>
        {
            [11] = ".kbbbGmwmmGbbbk.",
            [12] = "..kbbGmmmmGbbk..",
        },
        new Dictionary<int, string>
        {
            [6] = "kbbbkbbbbbbkbbbk",
        });
    /// <summary>Lizzie: a grey goose in a blue headscarf, with an orange bill.</summary>
    public static Portrait Lizzie { get; } = new(
        [
            "......kkkk......",
            "....kkBBBBkk....",
            "...kBBBBBBBBk...",
            "..kBBggggggBBk..",
            "..kBggggggggBk..",
            "..kggggggggggk..",
            "..kggeggggeggk..",
            "..kggggggggggk..",
            "..kgggkkkkgggk..",
            "..kggkooookggk..",
            "..kgkooooookgk..",
            "...kkoOOOOokk...",
            "....kkookkk.....",
            "....kGGGGGGk....",
            "...kGGGGGGGGk...",
            "..cccccccccccc..",
        ],
        Colours(('k', 0x1E1E24), ('g', 0xA8A8A8), ('G', 0xE0E0D8), ('o', 0xF08A20), ('O', 0xC06010), ('e', 0x101018),
            ('B', 0x3878D8), ('m', 0x802030)),
        new Dictionary<int, string>
        {
            [11] = "...kkommmmokk...",
            [12] = "....kkoOOokk....",
        },
        new Dictionary<int, string>
        {
            [6] = "..kggGggggGggk..",
        });
    /// <summary>Pedro: a grey raccoon with a black mask, ringed ears and a white muzzle.</summary>
    public static Portrait Pedro { get; } = new(
        [
            ".kk..........kk.",
            "kgwk........kwgk",
            "kgggkkkkkkkkgggk",
            ".kggggwwwwggggk.",
            "kggggwwwwwwggggk",
            "kwwddddwwddddwwk",
            "kwdddeddddedddwk",
            "kgddddwwwwddddgk",
            "kggdddwwwwdddggk",
            ".kgggwwnnwwgggk.",
            ".kggwwwnnwwwggk.",
            "..kgwwkkkkwwgk..",
            "...kgwwwwwwgk...",
            "....kkggggkk....",
            "...kggggggggk...",
            "cccccccccccccccc",
        ],
        Colours(('k', 0x1A1A1E), ('g', 0x8A8A90), ('d', 0x2A2A30), ('w', 0xE8E8E8), ('e', 0xF0E060), ('n', 0x101010),
            ('m', 0x701820)),
        new Dictionary<int, string>
        {
            [11] = "..kgwwkmmkwwgk..",
            [12] = "...kgwkmmkwgk...",
        },
        new Dictionary<int, string>
        {
            [6] = "kwddddddddddddwk",
        });
    /// <summary>Maive: a shaggy ginger highland bull, wide horns, a fringe over her glare and a gold nose ring.</summary>
    public static Portrait Maive { get; } = new(
        [
            "h..............h",
            "hh............hh",
            ".hhkkkkkkkkkkhh.",
            "..kFfFfFfFfFfk..",
            ".kFfFfFfFfFfFfk.",
            ".kfFfFfFfFfFfFk.",
            ".kffefFfFfFeffk.",
            ".kffffffffffffk.",
            ".kffffffffffffk.",
            "..kfnnnnnnnnfk..",
            "..kfnNnnnnNnfk..",
            "..kfnnnrrnnnfk..",
            "...kfnkkkknfk...",
            "....kffffffk....",
            "...kkFFFFFFkk...",
            "..cccccccccccc..",
        ],
        Colours(('k', 0x24140C), ('f', 0xC0682A), ('F', 0x8A4418), ('h', 0xE8DCC0), ('n', 0x5A3A2A), ('N', 0x101010),
            ('e', 0xF0B030), ('r', 0xE8C040), ('m', 0x601818)),
        new Dictionary<int, string>
        {
            [12] = "...kfnmmmmnfk...",
            [13] = "....kfmmmmfk....",
        },
        new Dictionary<int, string>
        {
            [6] = ".kffFfFfFfFfffk.",
        });
    /// <summary>Sable: grey-gold lynx with black ear tufts, a cream muzzle and a navy jacket.</summary>
    public static Portrait Sable { get; } = new(
        [
            ".k............k.",
            ".kk..........kk.",
            ".kgk........kgk.",
            ".kggkkkkkkkkggk.",
            "kggggggggggggggk",
            "kggggggggggggggk",
            "kggkekggggkekggk",
            "kggggggggggggggk",
            "kgggwwwwwwwwgggk",
            "kggwwwwkkwwwwggk",
            ".kgwwwwwwwwwwgk.",
            ".kgwwkkkkkkwwgk.",
            "..kgwwwwwwwwgk..",
            "...kkggggggkk...",
            "..nnnyynnyynnn..",
            ".nnnnnnnnnnnnnn.",
        ],
        Colours(('k', 0x18181C), ('g', 0xB8A070), ('w', 0xF0E6CC), ('e', 0x60C060), ('n', 0x1C2A5A), ('y', 0xE0B040), ('m', 0x601818)),
        new Dictionary<int, string>
        {
            [11] = ".kgwwkmmmmkwwgk.",
            [12] = "..kgwwkmmkwwgk..",
        },
        new Dictionary<int, string>
        {
            [6] = "kggkkkggggkkkggk",
        });

    /// <summary>Rook: dark-brown otter with a white chin, red goggles pushed up and a scarf.</summary>
    public static Portrait Rook { get; } = new(
        [
            "................",
            "....kkkkkkkk....",
            "...kRRRkkRRRk...",
            "..kbRrRbbRrRbk..",
            ".kbbbbbbbbbbbbk.",
            "kbbbbbbbbbbbbbbk",
            "kbbekbbbbbbkebbk",
            "kbbbbbbbbbbbbbbk",
            "kbbbwwwkkwwwbbbk",
            "kbbwwwwwwwwwwbbk",
            ".kbwwkkkkkkwwbk.",
            ".kbwwwwwwwwwwbk.",
            "..kbwwwwwwwwbk..",
            "...kkbbbbbbkk...",
            "..ssssssssssss..",
            ".ccssccccccccccc",
        ],
        Colours(('k', 0x140E0A), ('b', 0x5A3A22), ('w', 0xF0F0F0), ('e', 0xD0D0E0), ('R', 0xD02020), ('r', 0xFF8080), ('s', 0xE0D0A0), ('m', 0x601818)),
        new Dictionary<int, string>
        {
            [10] = ".kbwwkmmmmkwwbk.",
            [11] = ".kbwwwkmmkwwwbk.",
        },
        new Dictionary<int, string>
        {
            [6] = "kbbkkbbbbbbkkbbk",
        });

    /// <summary>Brock: badger with a white face stripe, a grizzled muzzle and an olive cap with a squadron pin.</summary>
    public static Portrait Brock { get; } = new(
        [
            "....oooooooo....",
            "...oooooYooooo..",
            "..oooooooooooooo",
            ".kkkkkkkkkkkkk..",
            "kwwddddwwddddwwk",
            "kwwddddwwddddwwk",
            "kwwdeddwwddedwwk",
            "kwwddddwwddddwwk",
            "kwwwddwwwwddwwwk",
            ".kwwwwwkkwwwwwk.",
            ".kwgwgwwwwgwgwk.",
            "..kwgkkkkkkgwk..",
            "..kwwgwwwwgwwk..",
            "...kkwwwwwwkk...",
            "..cccccccccccc..",
            ".cccccccccccccc.",
        ],
        Colours(('o', 0x5A6A2A), ('Y', 0xE0C040), ('k', 0x101010), ('d', 0x2A2A2E), ('w', 0xF0F0EC), ('e', 0xE8E8E8), ('g', 0x9A9A9A), ('m', 0x601818)),
        new Dictionary<int, string>
        {
            [11] = "..kwgkmmmmkgwk..",
            [12] = "..kwwgkmmkgwwk..",
        },
        new Dictionary<int, string>
        {
            [6] = "kwwddddwwddddwwk",
        });

    /// <summary>Rivet: stocky beaver with big front teeth, welding goggles and an orange jumpsuit.</summary>
    public static Portrait Rivet { get; } = new(
        [
            "....kkkkkkkk....",
            "...kGGGkkGGGk...",
            "..kbGgGbbGgGbk..",
            ".kbbbbbbbbbbbbk.",
            "kbbbbbbbbbbbbbbk",
            "kbbekbbbbbbkebbk",
            "kbbbbbbbbbbbbbbk",
            "kbbbllllllllbbbk",
            "kbblllkkkklllbbk",
            ".kbllllllllllbk.",
            ".kblllkkkklllbk.",
            "..kblllwwlllbk..",
            "...kblwwwwlbk...",
            "....kkbbbbkk....",
            "..oooooooooooo..",
            ".ooootoooootooo.",
        ],
        Colours(('k', 0x1A100A), ('G', 0x1E4A3A), ('g', 0x60C0A0), ('b', 0x8A5A30), ('l', 0xC8A070), ('e', 0xF0F0F0), ('w', 0xFFF8E0), ('o', 0xE87A20), ('t', 0x20B0A8), ('m', 0x601818)),
        new Dictionary<int, string>
        {
            [10] = ".kbllkmmmmkllbk.",
        },
        new Dictionary<int, string>
        {
            [5] = "kbbkkbbbbbbkkbbk",
        });

    /// <summary>The portrait for a pilot (the lead's for an unknown id).</summary>
    public static Portrait For(PilotId pilot) => Roster.Profile(pilot).Portrait;

    /// <summary>Every portrait (for tests).</summary>
    public static IEnumerable<Portrait> All => [Grizz, Lizzie, Pedro, Maive, Sable, Rook, Brock, Rivet];

    /// <summary>Queues a portrait with its top-left at (x, y), each pixel <paramref name="scale"/> HUD pixels.</summary>
    public static void Draw(HudRenderer hud, Portrait portrait, float x, float y, int scale, bool mouthOpen, bool blinking)
    {
        for (int row = 0; row < portrait.Height; row++)
        {
            string pixels = portrait.Row(row, mouthOpen, blinking);

            // Merge runs of the same colour into one rectangle.
            int column = 0;
            while (column < pixels.Length)
            {
                char key = pixels[column];
                int start = column;
                while (column < pixels.Length && pixels[column] == key)
                {
                    column++;
                }

                if (key != '.' && portrait.Palette.TryGetValue(key, out Vector4 colour))
                {
                    hud.Rect(x + (start * scale), y + (row * scale), (column - start) * scale, scale, colour);
                }
            }
        }
    }

    /// <summary>
    /// Admiral Hale: an old walrus with big white tusks and whiskers, a navy greatcoat with gold epaulettes and a
    /// peaked cap. 32×32.
    /// </summary>
    public static Portrait Hale { get; } = new(
        [
            "..........kkkkkkkkkkkk..........",
            "........kkNNNNNNNNNNNNkk........",
            ".......kNNNNNNNNNNNNNNNNk.......",
            "......kNNNNNNNNggNNNNNNNNk......",
            "......kNNNNNNNggggNNNNNNNk......",
            "......knnnnnnnnggnnnnnnnnk......",
            ".....kggggggggggggggggggggk.....",
            "....khhhhhhhhhhhhhhhhhhhhhhk....",
            "...khhhhhhhhhhhhhhhhhhhhhhhhk...",
            "....kkbbbbbbbbbbbbbbbbbbbbkk....",
            "....kbbbbbbbbbbbbbbbbbbbbbbk....",
            "...kbbbbbbbbbbbbbbbbbbbbbbbbk...",
            "...kbbbbbekbbbbbbbbbbkebbbbbk...",
            "...kbbbbbbbbbbbbbbbbbbbbbbbbk...",
            "..kbbbbbbllllllllllllllbbbbbbk..",
            "..kbbbbbllllllrrrrllllllbbbbbk..",
            "..kbbbbllllllllrrllllllllbbbbk..",
            ".kbbbbblwlllwllllllwlllwlbbbbbk.",
            ".kbbbbbllllllllllllllllllbbbbbk.",
            ".kbbbbbbllllllkkkkllllllbbbbbbk.",
            ".kbbbbbbbwwbllllllllbwwbbbbbbbk.",
            "..kkbbbbbwwbbbbbbbbbbwwbbbbbkk..",
            "...kknnnnwwkbbbbbbbbkwwnnnnkk...",
            "..kgggnnnwwknnnnnnnnkwwnnngggk..",
            ".kggggnnnwwnnnnggnnnnwwnnnggggk.",
            ".kgggnnnnkwnnnnnnnnnnwknnnngggk.",
            "knnnnnnnnnnnnnnggnnnnnnnnnnnnnnk",
            "knnnnnnnnnnnnnnNNnnnnnnnnnnnnnnk",
            "knnnnnnnnnnnnnnggnnnnnnnnnnnnnnk",
            "knnnnnnnnnnnnnnNNnnnnnnnnnnnnnnk",
            "knnnnnnnnnnnnnnggnnnnnnnnnnnnnnk",
            "knnnnnnnnnnnnnnnnnnnnnnnnnnnnnnk",
        ],
        Colours(('k', 0x1A1A22), ('N', 0x2E4482), ('n', 0x1E2E5A), ('g', 0xE8C040), ('h', 0x15151C), ('b', 0x8A5A3A),
            ('l', 0xB07A50), ('r', 0x4A2A1A), ('w', 0xF0F0E8), ('e', 0x101010), ('m', 0x6A1A1A)),
        new Dictionary<int, string>
        {
            [19] = ".kbbbbbbllllllkmmkllllllbbbbbbk.",
            [20] = ".kbbbbbbbwwbllkmmkllbwwbbbbbbbk.",
        },
        new Dictionary<int, string>
        {
            [12] = "...kbbbbbkkbbbbbbbbbbkkbbbbbk...",
        });

    /// <summary>
    /// Warlord Kragg: a komodo dragon in black and crimson plate armour with a tall spiked collar and one cybernetic
    /// red eye (which never blinks). 32×32.
    /// </summary>
    public static Portrait Kragg { get; } = new(
        [
            "................................",
            "......kkkk............kkkk......",
            ".....kgeepk..........kxRRxk.....",
            "....kgggggggggggggggggxxxxgk....",
            "...kgggggggggggggggggggxxxggk...",
            "...kgGgggGgggggggggGgggGxxggk...",
            "...kggggggggggggggggggggggggk...",
            "....kggggggggggggggggggggggk....",
            "....kggkggggggggggggggggkggk....",
            "....kggggggggggggggggggggggk....",
            "....kyyyyyyyyyyyyyyyyyyyyyyk....",
            "....kkkkkkkkkkkkkkkkkkkkkkkk....",
            "....kyyyyyyyyyyyyyyyyyyyyyyk....",
            "....kyyyyyyyyyyyyyyyyyyyyyyk....",
            ".....kyyyyyyyyyyyyyyyyyyyyk.....",
            "..s...kkyyyyyyyyyyyyyyyykk...s..",
            ".sss..kakkkkkkkkkkkkkkkkak..sss.",
            ".sasskk" + "aarrrrrrrrrrrrrraa" + "kkssas.",
            "ksaaaak" + "aarrrrrrrrrrrrrraa" + "kaaaask",
            "kaaaaaa" + "akrrrrrrrrrrrrrrka" + "aaaaaak",
            "kaarraa" + "aakrrrrrrrrrrrrkaa" + "aarraak",
            "karrrra" + "aaakrrrrrrrrrrkaaa" + "arrrrak",
            "karrrra" + "aaaakrrrrrrrrkaaaa" + "arrrrak",
            "kaarraa" + "aaaaakrrrrrrkaaaaa" + "aarraak",
            "kaaaaaa" + "aaaaaakrrrrkaaaaaa" + "aaaaaak",
            "kaaaaaa" + "aaaaaaakrrkaaaaaaa" + "aaaaaak",
            "kaaaaaa" + "aaaaaaaarraaaaaaaa" + "aaaaaak",
            "kaaaaaaaaaaaaaaaaaaaaaaaaaaaaaak",
            "kaaaaaaaaaaaaaaaaaaaaaaaaaaaaaak",
            "kaaaaaaaaaaaaaaaaaaaaaaaaaaaaaak",
            "kaaaaaaaaaaaaaaaaaaaaaaaaaaaaaak",
            "kaaaaaaaaaaaaaaaaaaaaaaaaaaaaaak",
        ],
        Colours(('k', 0x101014), ('G', 0x5A4A36), ('g', 0x7A6A4E), ('y', 0xB0A27A), ('e', 0xE8D040), ('p', 0x101010), ('f', 0xE8C040),
            ('x', 0x8A8E96), ('R', 0xFF2020), ('t', 0xF0F0E0), ('a', 0x26262C), ('r', 0x9A1A24), ('s', 0xB0B0B8),
            ('m', 0x5A1010)),
        new Dictionary<int, string>
        {
            [11] = "....kmmmmmmmmmmmmmmmmmmmmmmk....",
            [12] = "....kmmmmmmmmmmffmmmmmmmmmmk....",
            [13] = "....kyyyyyyyyyfyyfyyyyyyyyyk....",
        },
        new Dictionary<int, string>
        {
            [2] = ".....kgGGGk..........kxRRxk.....",
        });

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
