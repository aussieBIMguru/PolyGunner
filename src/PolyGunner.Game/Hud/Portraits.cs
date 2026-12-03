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
    /// <summary>Portrait width and height in pixels.</summary>
    public const int Size = 16;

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

    /// <summary>Wolf: grey, white snout, yellow eye, patch over the other.</summary>
    public static Portrait Wolf { get; } = new(
        [
            "..k..........k..",
            ".kgk........kgk.",
            ".kggk......kggk.",
            ".kgggkkkkkkgggk.",
            "kggggggggggggggk",
            "kgkggggggggggggk",
            "kggkkkgggggekggk",
            "kgggkggggggggggk",
            "kggggwwwwwwggggk",
            ".kggwwwkkwwwggk.",
            ".kggwwwwwwwwggk.",
            "..kgwkkkkkkwgk..",
            "..kgwwwwwwwwgk..",
            "...kgwwwwwwgk...",
            "....kkggggkk....",
            "..ccccccccccccc.",
        ],
        Colours(('k', 0x202028), ('g', 0x8A8E96), ('w', 0xE8E8E8), ('e', 0xF0C030), ('m', 0x7A1A20)),
        new Dictionary<int, string>
        {
            [11] = "..kgwkmmmmkwgk..",
            [12] = "..kgwwkmmkwwgk..",
        },
        new Dictionary<int, string>
        {
            [6] = "kggkkkgggggkkggk",
        });

    /// <summary>Lizzie: green chameleon with a blue crest and turret eyes on either side.</summary>
    public static Portrait Lizzie { get; } = new(
        [
            "......kkkk......",
            ".....kBBBBk.....",
            "....kBGGGGBk....",
            "...kGGGGGGGGk...",
            "..kGGBGGGGBGGk..",
            ".kkkGGGGGGGGkkk.",
            "kyykGGGGGGGGkyyk",
            "kykkGGGGGGGGkkyk",
            "kyykGGBBBBGGkyyk",
            ".kkkGGGGGGGGkkk.",
            "...kGGGGGGGGGk..",
            "...kGGGGGGGGGGk.",
            "...kkkkkkkkkkkk.",
            "....kGGGGGGGGk..",
            ".....kkkkkkkk...",
            "..cccccccccccc..",
        ],
        Colours(('k', 0x1E2A1E), ('G', 0x4FB850), ('B', 0x3878D8), ('y', 0xE8E060), ('m', 0x802030)),
        new Dictionary<int, string>
        {
            [12] = "...kkmmmmmmmmkk.",
            [13] = "....kGmmmmmmGk..",
        },
        new Dictionary<int, string>
        {
            [6] = "kGGkGGGGGGGGkGGk",
            [7] = "kkkkGGGGGGGGkkkk",
        });

    /// <summary>Pedro: big brown and pink boar with little tusks.</summary>
    public static Portrait Pedro { get; } = new(
        [
            "..kk........kk..",
            ".kbbk......kbbk.",
            ".kbbbkkkkkkbbbk.",
            "kbbbbbbbbbbbbbbk",
            "kbbbbbbbbbbbbbbk",
            "kbbwkbbbbbbwkbbk",
            "kbbbbbbbbbbbbbbk",
            "kbbbbppppppbbbbk",
            "kbbbpkppppkpbbbk",
            "kbbbpkppppkpbbbk",
            "kbbbbppppppbbbbk",
            "kbtbbbbbbbbbbtbk",
            "kbtbkkkkkkkkbtbk",
            ".kbbbbbbbbbbbbk.",
            "..kkbbbbbbbbkk..",
            "cccccccccccccccc",
        ],
        Colours(('k', 0x2A1A14), ('b', 0x8A5A3A), ('p', 0xE8A0A8), ('w', 0xF0F0F0), ('t', 0xF4F0D8), ('m', 0x701820)),
        new Dictionary<int, string>
        {
            [12] = "kbtbkmmmmmmkbtbk",
            [13] = ".kbbbkmmmmkbbbk.",
        },
        new Dictionary<int, string>
        {
            [5] = "kbbkkbbbbbbkkbbk",
        });

    /// <summary>Maive: brown ape with a darker face, heavy brow and a scowl.</summary>
    public static Portrait Maive { get; } = new(
        [
            "....kkkkkkkk....",
            "...kffffffffk...",
            "..kffffffffffk..",
            ".kffffffffffffk.",
            "kffssssssssssffk",
            "kfskkksssskkksfk",
            "kfssekssssekssfk",
            "kfssssssssssssfk",
            "kfssttttttttssfk",
            "kfsttkttttkttsfk",
            "kfsttttttttttsfk",
            "kfstkkkkkkkktsfk",
            ".kfsttttttttsfk.",
            "..kfssssssssfk..",
            "...kkffffffkk...",
            "..cccccccccccc..",
        ],
        Colours(('k', 0x1A120E), ('f', 0x7A4A2A), ('s', 0x4A3428), ('e', 0xF0B030), ('t', 0xA07858), ('m', 0x601818)),
        new Dictionary<int, string>
        {
            [11] = "kfstkmmmmmmktsfk",
            [12] = ".kfstkmmmmktsfk.",
        },
        new Dictionary<int, string>
        {
            [6] = "kfsskksssskkssfk",
        });

    /// <summary>The portrait for a crew member.</summary>
    public static Portrait For(CrewMember member) => member switch
    {
        CrewMember.Lizzie => Lizzie,
        CrewMember.Pedro => Pedro,
        CrewMember.Maive => Maive,
        _ => Wolf,
    };

    /// <summary>Every portrait (for tests).</summary>
    public static IEnumerable<Portrait> All => [Wolf, Lizzie, Pedro, Maive];

    /// <summary>Queues a portrait with its top-left at (x, y), each pixel <paramref name="scale"/> HUD pixels.</summary>
    public static void Draw(HudRenderer hud, Portrait portrait, float x, float y, int scale, bool mouthOpen, bool blinking)
    {
        for (int row = 0; row < Portrait.Size; row++)
        {
            string pixels = portrait.Row(row, mouthOpen, blinking);

            // Merge runs of the same colour into one rectangle.
            int column = 0;
            while (column < Portrait.Size)
            {
                char key = pixels[column];
                int start = column;
                while (column < Portrait.Size && pixels[column] == key)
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
