using System.Numerics;
using PolyGunner.Engine.Rendering;

namespace PolyGunner.Game.Hud;

/// <summary>How the logo looks on one frame: the animated parts of <see cref="TitleLogo.Draw"/>.</summary>
/// <param name="Flash">0..1: how far every letter is washed to white (the landing flash).</param>
/// <param name="Shine">Where the shine sweep is, along the logo's diagonal in pixels; null for no sweep.</param>
/// <param name="Glow">0..1: the strength of the soft halo round the outline (it pulses).</param>
public readonly record struct LogoLook(float Flash = 0f, float? Shine = null, float Glow = 0.5f);

/// <summary>
/// The title screen's art logo, drawn in the HUD layer as pixel runs: chunky angular glyphs with chamfered corners,
/// an italic lean, an eighties chrome gradient (steel blue up to white, a dark horizon line, then hot orange down to
/// gold), bevel highlights, a dark outline, a soft glow, a drop shadow and a shine that sweeps across.
/// </summary>
/// <remarks>
/// Only the letters of "POLYGUNNER" have art glyphs (<see cref="CanSetInArt"/>). Any other title (an exported game's)
/// is set in the same style from <see cref="PixelFont"/>'s glyphs, enlarged. The pixel layout is worked out once,
/// in the constructor; drawing only recolours it.
/// </remarks>
public sealed class TitleLogo
{
    /// <summary>Rows in an art glyph.</summary>
    public const int ArtGlyphHeight = 9;

    /// <summary>Canvas pixels per art glyph cell.</summary>
    public const int ArtCellScale = 3;

    /// <summary>The italic lean: one pixel to the right for every this many rows up.</summary>
    private const int ShearStep = 3;

    /// <summary>Room round the letters for the outline and the glow.</summary>
    private const int Pad = 2;

    /// <summary>Widest a fallback title may be before its cells shrink.</summary>
    private const int MaxFallbackWidth = 300;

    private const byte None = 0, GlowPixel = 1, OutlinePixel = 2, FillPixel = 3;
    private const byte TopEdge = 1, BottomEdge = 2;
    private const byte EmptyCell = 0, FullCell = 1, CutTopLeft = 2, CutTopRight = 3, CutBottomLeft = 4, CutBottomRight = 5;

    /// <summary>
    /// The art glyphs, top row first. '#' is a full cell and '.' an empty one; the digits are cells cut in half on the
    /// diagonal, named after the numeric keypad: the corner that's cut away ('7' top-left, '9' top-right, '1' bottom-left,
    /// '3' bottom-right). Cuts on the outer corners give the chamfers; runs of them make the diagonals.
    /// </summary>
    private static readonly Dictionary<char, string[]> _artGlyphs = new()
    {
        ['P'] = ["7#####9", "#######", "##...##", "##...##", "#######", "######3", "##.....", "##.....", "##....."],
        ['O'] = ["7#####9", "#######", "##...##", "##...##", "##...##", "##...##", "##...##", "#######", "1#####3"],
        ['L'] = ["7#.....", "##.....", "##.....", "##.....", "##.....", "##.....", "##.....", "#######", "1#####3"],
        ['Y'] = ["7#...#9", "##...##", "##...##", "1##.##3", ".1###3.", "..###..", "..###..", "..###..", "..###.."],
        ['G'] = ["7######", "#######", "##.....", "##.....", "##..###", "##..###", "##...##", "#######", "1#####3"],
        ['U'] = ["##...##", "##...##", "##...##", "##...##", "##...##", "##...##", "##...##", "#######", "1#####3"],
        ['N'] = ["7#9...#9", "###9..##", "##1#9.##", "##.1#9##", "##..1###", "##...1##", "##....##", "##....##", "1#....#3"],
        ['E'] = ["7######", "#######", "##.....", "####9..", "####3..", "##.....", "##.....", "#######", "1######"],
        ['R'] = ["7#####9", "#######", "##...##", "##...##", "#######", "######3", "##1#9..", "##.1#9.", "##..1##"],
    };

    /// <summary>The chrome gradient, top to bottom: (position 0..1, colour).</summary>
    private static readonly (float At, Vector3 Colour)[] _chrome =
    [
        (0.00f, new Vector3(0.30f, 0.50f, 0.92f)),
        (0.44f, new Vector3(0.96f, 0.98f, 1.00f)),
        (0.47f, new Vector3(0.12f, 0.08f, 0.26f)),
        (0.53f, new Vector3(0.12f, 0.08f, 0.26f)),
        (0.56f, new Vector3(0.78f, 0.28f, 0.08f)),
        (1.00f, new Vector3(1.00f, 0.86f, 0.46f)),
    ];

    private static readonly Vector4 _outline = new(0.03f, 0.02f, 0.10f, 1f);
    private static readonly Vector4 _shadow = new(0f, 0f, 0.02f, 0.55f);
    private static readonly Vector3 _glow = new(0.30f, 0.75f, 1f);

    private readonly byte[,] _kind;
    private readonly byte[,] _edge;
    private readonly int _letterHeight;
    private Vector4[] _row = [];

    /// <summary>Lays out <paramref name="text"/> (upper-cased): in art glyphs if it can, otherwise in enlarged pixel-font glyphs.</summary>
    public TitleLogo(string text)
    {
        Text = text.ToUpperInvariant();
        IsArt = CanSetInArt(Text);
        (byte[,] cells, int scale) = IsArt ? ArtCells(Text) : FallbackCells(Text);

        int rows = cells.GetLength(0), columns = cells.GetLength(1);
        _letterHeight = rows * scale;
        int shearMax = Math.Max(0, (_letterHeight - 1) / ShearStep);
        Width = columns == 0 ? 0 : (columns * scale) + shearMax + (2 * Pad);
        Height = columns == 0 ? 0 : _letterHeight + (2 * Pad);
        _kind = new byte[Height, Width];
        _edge = new byte[Height, Width];

        Rasterise(cells, scale);
        Surround();
    }

    /// <summary>The text shown (upper case).</summary>
    public string Text { get; }

    /// <summary>True when the text is set in the art glyphs; false for the enlarged pixel-font fallback.</summary>
    public bool IsArt { get; }

    /// <summary>Width in canvas pixels, outline and glow included.</summary>
    public int Width { get; }

    /// <summary>Height in canvas pixels, outline and glow included (the shadow hangs a little below).</summary>
    public int Height { get; }

    /// <summary>The letters that have art glyphs.</summary>
    public static IReadOnlyCollection<char> ArtLetters => _artGlyphs.Keys;

    /// <summary>True if every character of <paramref name="text"/> has an art glyph (spaces count).</summary>
    public static bool CanSetInArt(string text) =>
        text.Length > 0 && text.All(c => c == ' ' || _artGlyphs.ContainsKey(char.ToUpperInvariant(c)));

    /// <summary>The rows of an art glyph, or null if <paramref name="c"/> has none.</summary>
    public static IReadOnlyList<string>? ArtGlyph(char c) => _artGlyphs.TryGetValue(char.ToUpperInvariant(c), out string[]? rows) ? rows : null;

    /// <summary>True if the pixel at (<paramref name="x"/>, <paramref name="y"/>) is part of a letter (tests use it).</summary>
    public bool IsLetterPixel(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && _kind[y, x] == FillPixel;

    /// <summary>The shine position that puts the sweep just before the logo's left edge (0) or past its right edge (1).</summary>
    public float ShineAt(float progress) => -Height + (progress * (Width + (2f * Height)));

    /// <summary>Queues the logo with its top-left corner (glow included) at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public void Draw(HudRenderer hud, float x, float y, LogoLook look)
    {
        if (Width == 0)
        {
            return;
        }

        x = MathF.Round(x);
        y = MathF.Round(y);
        if (_row.Length < Width)
        {
            _row = new Vector4[Width];
        }

        // The shadow first: the outlined shape, down and to the right.
        for (int row = 0; row < Height; row++)
        {
            for (int column = 0; column < Width; column++)
            {
                _row[column] = _kind[row, column] >= OutlinePixel ? _shadow : default;
            }

            EmitRuns(hud, x + 3f, y + row + 3f);
        }

        float glowAlpha = 0.15f + (0.35f * Math.Clamp(look.Glow, 0f, 1f));
        var glow = new Vector4(_glow, glowAlpha);
        for (int row = 0; row < Height; row++)
        {
            Vector3 chrome = Chrome((row - Pad) / (float)Math.Max(1, _letterHeight - 1));
            for (int column = 0; column < Width; column++)
            {
                _row[column] = _kind[row, column] switch
                {
                    FillPixel => new Vector4(Letter(chrome, row, column, look), 1f),
                    OutlinePixel => _outline,
                    GlowPixel => glow,
                    _ => default,
                };
            }

            EmitRuns(hud, x, y + row);
        }
    }

    /// <summary>The chrome gradient at <paramref name="t"/> (0 top of the letters, 1 bottom).</summary>
    public static Vector3 Chrome(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        for (int i = 1; i < _chrome.Length; i++)
        {
            if (t <= _chrome[i].At)
            {
                (float a, Vector3 from) = _chrome[i - 1];
                (float b, Vector3 to) = _chrome[i];
                return Vector3.Lerp(from, to, (t - a) / MathF.Max(1e-4f, b - a));
            }
        }

        return _chrome[^1].Colour;
    }

    /// <summary>One letter pixel: chrome, bevel, then the shine and the flash on top.</summary>
    private Vector3 Letter(Vector3 chrome, int row, int column, LogoLook look)
    {
        Vector3 colour = _edge[row, column] switch
        {
            TopEdge => Vector3.Lerp(chrome, Vector3.One, 0.55f),
            BottomEdge => chrome * 0.55f,
            _ => chrome,
        };

        if (look.Shine is { } shine)
        {
            // A band leaning harder than the italics, so it reads as light glancing off the face.
            float distance = MathF.Abs(column + (Height - row) - shine);
            float amount = distance < 2.5f ? 0.9f : distance < 5f ? 0.45f : 0f;
            colour = Vector3.Lerp(colour, Vector3.One, amount);
        }

        return Vector3.Lerp(colour, Vector3.One, Math.Clamp(look.Flash, 0f, 1f));
    }

    /// <summary>Queues the current row buffer as one rectangle per run of equal colour.</summary>
    private void EmitRuns(HudRenderer hud, float x, float y)
    {
        int column = 0;
        while (column < Width)
        {
            Vector4 colour = _row[column];
            int start = column;
            while (column < Width && _row[column] == colour)
            {
                column++;
            }

            if (colour.W > 0f)
            {
                hud.Rect(x + start, y, column - start, 1f, colour);
            }
        }
    }

    // ---- Layout -----------------------------------------------------------------------------------

    /// <summary>The cell grid for text set in art glyphs: one empty column between letters, four for a space.</summary>
    private static (byte[,] Cells, int Scale) ArtCells(string text)
    {
        var columns = new List<char[]>();
        foreach (char c in text)
        {
            if (columns.Count > 0)
            {
                columns.Add(EmptyColumn(ArtGlyphHeight));
            }

            if (!_artGlyphs.TryGetValue(c, out string[]? rows))
            {
                for (int i = 0; i < 3; i++)
                {
                    columns.Add(EmptyColumn(ArtGlyphHeight));
                }

                continue;
            }

            for (int column = 0; column < rows[0].Length; column++)
            {
                columns.Add([.. rows.Select(r => r[column])]);
            }
        }

        return (ToCells(columns, ArtGlyphHeight), ArtCellScale);
    }

    /// <summary>The cell grid for any other text: <see cref="PixelFont"/>'s glyphs, as big as fits the screen.</summary>
    private static (byte[,] Cells, int Scale) FallbackCells(string text)
    {
        var columns = new List<char[]>();
        foreach (char c in text)
        {
            if (columns.Count > 0)
            {
                columns.Add(EmptyColumn(PixelFont.GlyphHeight));
            }

            for (int column = 0; column < PixelFont.GlyphWidth; column++)
            {
                columns.Add([.. Enumerable.Range(0, PixelFont.GlyphHeight).Select(row => PixelFont.IsSet(c, column, row) ? '#' : '.')]);
            }
        }

        int scale = columns.Count == 0 ? 1 : Math.Clamp(MaxFallbackWidth / columns.Count, 2, 5);
        return (ToCells(columns, PixelFont.GlyphHeight), scale);
    }

    private static char[] EmptyColumn(int height) => [.. Enumerable.Repeat('.', height)];

    private static byte[,] ToCells(List<char[]> columns, int height)
    {
        var cells = new byte[height, columns.Count];
        for (int column = 0; column < columns.Count; column++)
        {
            for (int row = 0; row < height; row++)
            {
                cells[row, column] = columns[column][row] switch
                {
                    '#' => FullCell,
                    '7' => CutTopLeft,
                    '9' => CutTopRight,
                    '1' => CutBottomLeft,
                    '3' => CutBottomRight,
                    _ => EmptyCell,
                };
            }
        }

        return cells;
    }

    /// <summary>Fills the letter pixels: each cell row by row, cut cells as 45° stair steps, the whole lot leaning right.</summary>
    private void Rasterise(byte[,] cells, int scale)
    {
        int rows = cells.GetLength(0), columns = cells.GetLength(1);
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                byte cell = cells[row, column];
                if (cell == EmptyCell)
                {
                    continue;
                }

                for (int sub = 0; sub < scale; sub++)
                {
                    // How much of this pixel row the cell covers (the cut is the diagonal of the square).
                    (int from, int width) = cell switch
                    {
                        CutTopLeft => (scale - 1 - sub, sub + 1),  // grows to the left going down
                        CutTopRight => (0, sub + 1),
                        CutBottomLeft => (sub, scale - sub),       // shrinks to the right going down
                        CutBottomRight => (0, scale - sub),
                        _ => (0, scale),
                    };

                    int y = (row * scale) + sub;
                    int shear = (_letterHeight - 1 - y) / ShearStep;
                    for (int i = 0; i < width; i++)
                    {
                        _kind[y + Pad, (column * scale) + from + i + shear + Pad] = FillPixel;
                    }
                }
            }
        }
    }

    /// <summary>Marks the bevel edges, then rings the letters with the outline and, outside that, the glow.</summary>
    private void Surround()
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (_kind[y, x] == FillPixel)
                {
                    if (!IsLetterPixel(x, y - 1))
                    {
                        _edge[y, x] = TopEdge;
                    }
                    else if (!IsLetterPixel(x, y + 1))
                    {
                        _edge[y, x] = BottomEdge;
                    }

                    continue;
                }

                int nearest = NearestLetter(x, y);
                _kind[y, x] = nearest switch
                {
                    1 => OutlinePixel,
                    2 => GlowPixel,
                    _ => None,
                };
            }
        }
    }

    /// <summary>The chessboard distance to the nearest letter pixel, up to the pad (beyond it: int.MaxValue).</summary>
    private int NearestLetter(int x, int y)
    {
        for (int reach = 1; reach <= Pad; reach++)
        {
            for (int dy = -reach; dy <= reach; dy++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if (IsLetterPixel(x + dx, y + dy))
                    {
                        return reach;
                    }
                }
            }
        }

        return int.MaxValue;
    }
}
