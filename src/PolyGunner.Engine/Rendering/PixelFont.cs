using System.Numerics;

namespace PolyGunner.Engine.Rendering;

/// <summary>
/// A tiny 3x5 bitmap font defined in code, drawn as HUD rectangles. Covers digits, A-Z and a few
/// symbols; lower case is drawn as upper case and unknown characters as blanks.
/// </summary>
/// <remarks>A stopgap for HUD labels and counters until the shell gets its full font.</remarks>
public static class PixelFont
{
    /// <summary>Glyph width in font pixels.</summary>
    public const int GlyphWidth = 3;

    /// <summary>Glyph height in font pixels.</summary>
    public const int GlyphHeight = 5;

    /// <summary>Horizontal advance per character in font pixels (glyph plus one pixel gap).</summary>
    public const int Advance = GlyphWidth + 1;

    // Each glyph is five rows, top to bottom, of three pixels ('#' = on).
    private static readonly Dictionary<char, string[]> _glyphs = new()
    {
        ['0'] = ["###", "#.#", "#.#", "#.#", "###"],
        ['1'] = [".#.", "##.", ".#.", ".#.", "###"],
        ['2'] = ["##.", "..#", ".#.", "#..", "###"],
        ['3'] = ["##.", "..#", ".#.", "..#", "##."],
        ['4'] = ["#.#", "#.#", "###", "..#", "..#"],
        ['5'] = ["###", "#..", "##.", "..#", "##."],
        ['6'] = [".##", "#..", "###", "#.#", "###"],
        ['7'] = ["###", "..#", ".#.", ".#.", ".#."],
        ['8'] = ["###", "#.#", "###", "#.#", "###"],
        ['9'] = ["###", "#.#", "###", "..#", "##."],
        ['A'] = [".#.", "#.#", "###", "#.#", "#.#"],
        ['B'] = ["##.", "#.#", "##.", "#.#", "##."],
        ['C'] = [".##", "#..", "#..", "#..", ".##"],
        ['D'] = ["##.", "#.#", "#.#", "#.#", "##."],
        ['E'] = ["###", "#..", "##.", "#..", "###"],
        ['F'] = ["###", "#..", "##.", "#..", "#.."],
        ['G'] = [".##", "#..", "#.#", "#.#", ".##"],
        ['H'] = ["#.#", "#.#", "###", "#.#", "#.#"],
        ['I'] = ["###", ".#.", ".#.", ".#.", "###"],
        ['J'] = ["..#", "..#", "..#", "#.#", ".#."],
        ['K'] = ["#.#", "#.#", "##.", "#.#", "#.#"],
        ['L'] = ["#..", "#..", "#..", "#..", "###"],
        ['M'] = ["#.#", "###", "#.#", "#.#", "#.#"],
        ['N'] = ["##.", "#.#", "#.#", "#.#", "#.#"],
        ['O'] = [".#.", "#.#", "#.#", "#.#", ".#."],
        ['P'] = ["##.", "#.#", "##.", "#..", "#.."],
        ['Q'] = [".#.", "#.#", "#.#", "##.", ".##"],
        ['R'] = ["##.", "#.#", "##.", "#.#", "#.#"],
        ['S'] = [".##", "#..", ".#.", "..#", "##."],
        ['T'] = ["###", ".#.", ".#.", ".#.", ".#."],
        ['U'] = ["#.#", "#.#", "#.#", "#.#", "###"],
        ['V'] = ["#.#", "#.#", "#.#", "#.#", ".#."],
        ['W'] = ["#.#", "#.#", "#.#", "###", "#.#"],
        ['X'] = ["#.#", "#.#", ".#.", "#.#", "#.#"],
        ['Y'] = ["#.#", "#.#", ".#.", ".#.", ".#."],
        ['Z'] = ["###", "..#", ".#.", "#..", "###"],
        ['-'] = ["...", "...", "###", "...", "..."],
        ['+'] = ["...", ".#.", "###", ".#.", "..."],
        ['.'] = ["...", "...", "...", "...", ".#."],
        [':'] = ["...", ".#.", "...", ".#.", "..."],
        ['!'] = [".#.", ".#.", ".#.", "...", ".#."],
        ['/'] = ["..#", "..#", ".#.", "#..", "#.."],
        [','] = ["...", "...", "...", ".#.", "#.."],
        ['\''] = [".#.", ".#.", "...", "...", "..."],
        ['?'] = ["##.", "..#", ".#.", "...", ".#."],
        ['x'] = ["...", "#.#", ".#.", "#.#", "..."],
        ['>'] = ["#..", ".#.", "..#", ".#.", "#.."],
        ['<'] = ["..#", ".#.", "#..", ".#.", "..#"],
    };

    /// <summary>Width in HUD pixels of <paramref name="text"/> at <paramref name="scale"/>.</summary>
    public static int Measure(string text, int scale = 1) =>
        text.Length == 0 ? 0 : ((text.Length * Advance) - 1) * scale;

    /// <summary>True if <paramref name="c"/> has a glyph (spaces count as drawable).</summary>
    public static bool CanDraw(char c) => c == ' ' || TryGetGlyph(c, out _);

    /// <summary>
    /// Splits <paramref name="text"/> into lines of at most <paramref name="maxCharacters"/>, breaking at spaces
    /// (a single word longer than a line is split).
    /// </summary>
    public static List<string> Wrap(string text, int maxCharacters)
    {
        var lines = new List<string>();
        var line = new System.Text.StringBuilder();

        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string remaining = word;
            while (remaining.Length > maxCharacters)
            {
                if (line.Length > 0)
                {
                    lines.Add(line.ToString());
                    line.Clear();
                }

                lines.Add(remaining[..maxCharacters]);
                remaining = remaining[maxCharacters..];
            }

            int needed = line.Length == 0 ? remaining.Length : line.Length + 1 + remaining.Length;
            if (needed > maxCharacters)
            {
                lines.Add(line.ToString());
                line.Clear();
            }

            if (line.Length > 0)
            {
                line.Append(' ');
            }

            line.Append(remaining);
        }

        if (line.Length > 0)
        {
            lines.Add(line.ToString());
        }

        return lines;
    }

    /// <summary>True if the font has a pixel set at (<paramref name="column"/>, <paramref name="row"/>) for <paramref name="c"/>.</summary>
    public static bool IsSet(char c, int column, int row) =>
        TryGetGlyph(c, out string[] rows) &&
        row is >= 0 and < GlyphHeight &&
        column is >= 0 and < GlyphWidth &&
        rows[row][column] == '#';

    /// <summary>Queues <paramref name="text"/> with its top-left corner at (x, y).</summary>
    /// <param name="hud">Target HUD.</param>
    /// <param name="x">Left edge in canvas pixels.</param>
    /// <param name="y">Top edge in canvas pixels.</param>
    /// <param name="text">Text to draw.</param>
    /// <param name="colour">Fill colour.</param>
    /// <param name="scale">Whole-number pixel scale.</param>
    /// <param name="shadow">Optional drop shadow, one font pixel down and right.</param>
    public static void Draw(HudRenderer hud, float x, float y, string text, Vector4 colour, int scale = 1, Vector4? shadow = null)
    {
        // Whole canvas pixels only: centred text can land on a half pixel, which tears glyphs apart when scaled up.
        x = MathF.Floor(x);
        y = MathF.Floor(y);
        if (shadow is { } shadowColour)
        {
            DrawRaw(hud, x + scale, y + scale, text, shadowColour, scale);
        }

        DrawRaw(hud, x, y, text, colour, scale);
    }

    /// <summary>Queues <paramref name="text"/> right-aligned so it ends at <paramref name="right"/>.</summary>
    public static void DrawRight(HudRenderer hud, float right, float y, string text, Vector4 colour, int scale = 1, Vector4? shadow = null) =>
        Draw(hud, right - Measure(text, scale), y, text, colour, scale, shadow);

    private static void DrawRaw(HudRenderer hud, float x, float y, string text, Vector4 colour, int scale)
    {
        float penX = x;
        foreach (char c in text)
        {
            if (TryGetGlyph(c, out string[] rows))
            {
                for (int row = 0; row < GlyphHeight; row++)
                {
                    // Merge runs of set pixels in a row into one rectangle.
                    int column = 0;
                    while (column < GlyphWidth)
                    {
                        if (rows[row][column] != '#')
                        {
                            column++;
                            continue;
                        }

                        int runStart = column;
                        while (column < GlyphWidth && rows[row][column] == '#')
                        {
                            column++;
                        }

                        hud.Rect(penX + (runStart * scale), y + (row * scale), (column - runStart) * scale, scale, colour);
                    }
                }
            }

            penX += Advance * scale;
        }
    }

    private static bool TryGetGlyph(char c, out string[] rows)
    {
        if (_glyphs.TryGetValue(c, out string[]? found) || _glyphs.TryGetValue(char.ToUpperInvariant(c), out found))
        {
            rows = found;
            return true;
        }

        rows = [];
        return false;
    }
}
