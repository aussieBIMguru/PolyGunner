using System.Numerics;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.Scenes;

/// <summary>One line of text on a <see cref="MenuScreen"/>.</summary>
/// <param name="Text">What it says (wrapped to the screen).</param>
/// <param name="Colour">Text colour.</param>
/// <param name="Scale">Pixel scale (1 or 2).</param>
public readonly record struct MenuLine(string Text, Vector4 Colour, int Scale = 1)
{
    public static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    public static readonly Vector4 Grey = new(0.65f, 0.7f, 0.8f, 1f);
    public static readonly Vector4 Gold = new(1f, 0.85f, 0.3f, 1f);
    public static readonly Vector4 Red = new(1f, 0.35f, 0.3f, 1f);
    public static readonly Vector4 Green = new(0.45f, 1f, 0.5f, 1f);
    public static readonly Vector4 Blue = new(0.5f, 0.75f, 1f, 1f);

    /// <summary>A blank spacer.</summary>
    public static MenuLine Gap => new(string.Empty, White);
}

/// <summary>
/// A simple full-screen text page: a title, some lines, and either a list of options to pick from (up/down, fire)
/// or a blinking prompt. Used for the title, level clear, game over and the stand-in map and briefing screens.
/// </summary>
public sealed class MenuScreen : IScene
{
    private const int W = HudRenderer.CanvasWidth;
    private const int H = HudRenderer.CanvasHeight;
    private const float InputDelay = 0.35f;
    private const int WrapCharacters = 48;

    private static readonly Vector4 _shadow = new(0f, 0f, 0f, 0.7f);
    private static readonly Vector4 _stripe = new(1f, 1f, 1f, 0.05f);

    private readonly string _title;
    private readonly IReadOnlyList<MenuLine> _lines;
    private readonly IReadOnlyList<string> _options;
    private readonly SoundBoard? _sounds;
    private readonly SoundQueue _queue = new();
    private float _time;
    private int _lastMoveDirection;

    /// <summary>Creates the page.</summary>
    /// <param name="title">Big heading.</param>
    /// <param name="lines">Body text.</param>
    /// <param name="options">Choices; empty for a "press fire" page.</param>
    /// <param name="sounds">Shared sound board for the menu blips (null: silent).</param>
    /// <param name="prompt">The blinking prompt when there are no options.</param>
    public MenuScreen(string title, IReadOnlyList<MenuLine> lines, IReadOnlyList<string>? options = null,
        SoundBoard? sounds = null, string prompt = "PRESS FIRE")
    {
        _title = title;
        _lines = lines;
        _options = options ?? [];
        _sounds = sounds;
        Prompt = prompt;
    }

    /// <summary>The blinking prompt shown when there are no options.</summary>
    public string Prompt { get; }

    /// <summary>True once the player has confirmed.</summary>
    public bool IsDone { get; private set; }

    /// <summary>The option highlighted (and chosen, once <see cref="IsDone"/>).</summary>
    public int Choice { get; private set; }

    /// <summary>True if the player backed out (bomb button) instead of confirming.</summary>
    public bool IsCancelled { get; private set; }

    /// <summary>When true, the bomb button backs out.</summary>
    public bool AllowCancel { get; init; }

    /// <inheritdoc />
    public Vector3 ClearColour { get; init; } = new(0.03f, 0.04f, 0.09f);

    /// <inheritdoc />
    public void Load(GL gl)
    {
    }

    /// <inheritdoc />
    public void Update(float deltaSeconds, InputState input)
    {
        _time += deltaSeconds;
        if (IsDone || _time < InputDelay)
        {
            Flush();
            return;
        }

        if (_options.Count > 1)
        {
            float y = input.Move.Y;
            int direction = y > 0.5f ? -1 : y < -0.5f ? 1 : 0;
            if (direction != 0 && direction != _lastMoveDirection)
            {
                Choice = (Choice + direction + _options.Count) % _options.Count;
                _queue.Play(Sfx.MenuMove);
            }

            _lastMoveDirection = direction;
        }

        if (input.WasPressed(GameAction.Fire) || input.WasPressed(GameAction.Pause))
        {
            IsDone = true;
            _queue.Play(Sfx.MenuSelect);
        }
        else if (AllowCancel && input.WasPressed(GameAction.Bomb))
        {
            IsDone = true;
            IsCancelled = true;
            _queue.Play(Sfx.MenuMove);
        }

        Flush();
    }

    /// <inheritdoc />
    public void Render(RenderContext context)
    {
    }

    /// <inheritdoc />
    public void RenderHud(HudRenderer hud)
    {
        // Slow scrolling stripes so the page isn't dead flat.
        float offset = (_time * 6f) % 16f;
        for (float y = -16f + offset; y < H; y += 16f)
        {
            hud.Rect(0, y, W, 6, _stripe);
        }

        float titleX = Centre(_title, 2);
        PixelFont.Draw(hud, titleX, 28, _title, MenuLine.Gold, 2, _shadow);

        float lineY = 56f;
        foreach (MenuLine line in _lines)
        {
            if (line.Text.Length == 0)
            {
                lineY += 6f;
                continue;
            }

            foreach (string wrapped in PixelFont.Wrap(line.Text, WrapCharacters / line.Scale))
            {
                float x = Centre(wrapped, line.Scale);
                PixelFont.Draw(hud, x, lineY, wrapped, line.Colour, line.Scale, _shadow);
                lineY += 9f * line.Scale;
            }
        }

        if (_options.Count > 0)
        {
            float optionY = MathF.Max(lineY + 12f, H - 24f - (_options.Count * 11f));
            for (int i = 0; i < _options.Count; i++)
            {
                bool selected = i == Choice;
                string text = selected ? $"> {_options[i]} <" : _options[i];
                float x = Centre(text, 1);
                PixelFont.Draw(hud, x, optionY + (i * 11f), text, selected ? MenuLine.White : MenuLine.Grey, 1, _shadow);
            }
        }
        else if (((int)(_time * 2.5f) & 1) == 0)
        {
            float x = Centre(Prompt, 1);
            PixelFont.Draw(hud, x, H - 30, Prompt, MenuLine.White, 1, _shadow);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }

    /// <summary>Left edge that centres <paramref name="text"/>, on a whole pixel so the glyphs stay crisp.</summary>
    private static float Centre(string text, int scale) => MathF.Floor((W - PixelFont.Measure(text, scale)) / 2f);

    private void Flush()
    {
        if (_sounds is not null)
        {
            _sounds.Flush(_queue);
        }
        else
        {
            _queue.Clear();
        }
    }
}
