using System.Numerics;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Briefing;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Data;
using PolyGunner.Game.Galaxy;
using PolyGunner.Game.Hud;
using PolyGunner.Game.Meshes;
using Silk.NET.OpenGL;

namespace PolyGunner.Game.Scenes;

/// <summary>
/// The briefing before a level: a starfield, the level's planet (its galaxy body, live) growing from a dot while it
/// spins, the level name typed on at the top and the planet's name under it, the speaker's framed portrait on the
/// left, and the lines played through a comms-style window. Fire moves on; Start skips.
/// </summary>
public sealed class BriefingScene : IScene
{
    private const int W = HudRenderer.CanvasWidth;
    private const int H = HudRenderer.CanvasHeight;
    private const float TitleCharactersPerSecond = 20f;

    // Speaker panel, top left.
    private const float PanelX = 10f;
    private const float PanelY = 44f;
    private const float PanelSize = 68f;

    // Text window along the bottom.
    private const float WindowX = 10f;
    private const float WindowY = 172f;
    private const float WindowWidth = W - 20f;
    private const float WindowHeight = 48f;
    private const int TextRows = 3;
    private const int CharactersPerRow = (int)((WindowWidth - 12f) / PixelFont.Advance);

    // Where the planet sits on screen (normalised device coordinates).
    private static readonly Vector2 _planetScreen = new(0.3f, 0.2f);

    private static readonly Vector4 _shadow = new(0f, 0f, 0f, 0.7f);
    private static readonly Vector4 _windowBack = new(0.04f, 0.06f, 0.16f, 0.88f);
    private static readonly Vector4 _portraitBack = new(0.12f, 0.18f, 0.32f, 1f);

    private readonly LevelFile _level;
    private readonly BodyData _body;
    private readonly string _planetName;
    private readonly SoundBoard? _sounds;
    private readonly SoundQueue _queue = new();
    private readonly BriefingPlayer _player;
    private GalaxyRenderer? _renderer;

    /// <summary>Creates the briefing for <paramref name="level"/>.</summary>
    /// <param name="campaign">The campaign (for the level's galaxy body).</param>
    /// <param name="level">The level being briefed.</param>
    /// <param name="settings">The squad (who "Lead" is, and the pilots' looks).</param>
    /// <param name="sounds">Shared sound board (null: silent).</param>
    public BriefingScene(Campaign campaign, LevelFile level, CampaignSettings settings, SoundBoard? sounds)
    {
        _level = level;
        _sounds = sounds;
        _planetName = campaign.PlanetNameFor(level);

        // The level's own body, moved to the origin; a plain planet if the level isn't on the map.
        BodyData body = campaign.BodyForLevel(level.Id) ?? new PlanetBody { Id = "briefing", Name = _planetName };
        _body = body with { Position = new Vec3(0f, 0f, 0f) };
        _player = new BriefingPlayer(level.Briefing.Lines, id => BriefingSpeaker.Resolve(id, settings), level.Briefing.PlanetZoomSeconds);
    }

    /// <summary>True once the lines are done (or skipped).</summary>
    public bool IsDone => _player.IsDone;

    /// <summary>The player behind the screen (tests and smoke runs read it).</summary>
    public BriefingPlayer Player => _player;

    /// <inheritdoc />
    public Vector3 ClearColour => new(0f, 0f, 0.012f);

    /// <inheritdoc />
    public void Load(GL gl)
    {
        _renderer = new GalaxyRenderer(gl);
        _renderer.Build(new GalaxyFile { Bodies = [_body] });
    }

    /// <inheritdoc />
    public void Update(float deltaSeconds, InputState input)
    {
        if (input.WasPressed(GameAction.Pause))
        {
            _player.Skip(_queue);
        }
        else if (input.WasPressed(GameAction.Fire))
        {
            _player.Advance(_queue);
        }

        _player.Update(deltaSeconds, _queue);

        if (_sounds is not null)
        {
            _sounds.Flush(_queue);
        }
        else
        {
            _queue.Clear();
        }
    }

    /// <inheritdoc />
    public void Render(RenderContext context)
    {
        if (_renderer is null)
        {
            return;
        }

        float extent = GalaxyMeshes.Extent(_body);
        float distance = extent * 5.4f;
        var eye = new Vector3(0f, extent * 0.7f, distance);
        Matrix4x4 view = Matrix4x4.CreateLookAt(eye, Vector3.Zero, Vector3.UnitY);

        // Shift the picture so the planet sits right of centre, clear of the speaker panel.
        Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(45f * MathF.PI / 180f, context.Aspect, 0.2f, GalaxyRenderer.FarPlane) *
                               Matrix4x4.CreateTranslation(_planetScreen.X, _planetScreen.Y, 0f);

        FlatRenderer flat = context.Flat;
        flat.Begin(view, projection, eye, context.TargetSize, GalaxyRenderer.Lighting, context.Settings.LightLevels, context.Settings.VertexSnap);
        flat.SetFadeEnabled(false);
        _renderer.DrawStars(flat, Vector3.Zero, _player.Time);

        // Grows from a dot: slow to start, quick in the middle, settling into place.
        float t = _player.ZoomProgress;
        float grow = MathF.Max(0.012f, t * t * (3f - (2f * t)));
        _renderer.DrawBodies(flat, eye, _player.Time * 2f, Matrix4x4.CreateScale(grow));
    }

    /// <inheritdoc />
    public void RenderHud(HudRenderer hud)
    {
        float time = _player.Time;

        // ---- Level name, typed on, top centre; the planet's name under the planet --------------------
        string title = _level.Name.ToUpperInvariant();
        int titleShown = Math.Clamp((int)((time - 0.2f) * TitleCharactersPerSecond), 0, title.Length);
        PixelFont.Draw(hud, MathF.Floor((W - PixelFont.Measure(title, 2)) / 2f), 12, title[..titleShown], MenuLine.Gold, 2, _shadow);

        string planet = _planetName.ToUpperInvariant();
        int planetShown = Math.Clamp((int)((time - (_level.Briefing.PlanetZoomSeconds * 0.6f)) * TitleCharactersPerSecond), 0, planet.Length);
        float planetX = ((_planetScreen.X + 1f) * 0.5f * W) - (PixelFont.Measure(planet) / 2f);
        PixelFont.Draw(hud, MathF.Floor(planetX), 158, planet[..planetShown], MenuLine.Blue, 1, _shadow);

        DrawSpeakerPanel(hud, time);
        DrawWindow(hud);

        if (((int)(time * 2f) & 1) == 0)
        {
            const string prompt = "FIRE  NEXT    START  SKIP";
            PixelFont.DrawRight(hud, W - 10, H - 9, prompt, MenuLine.Grey, 1, _shadow);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _renderer?.Dispose();
        _renderer = null;
    }

    private void DrawSpeakerPanel(HudRenderer hud, float time)
    {
        BriefingSpeaker speaker = _player.Speaker;
        hud.Rect(PanelX, PanelY, PanelSize, PanelSize, _windowBack);
        hud.Frame(PanelX, PanelY, PanelSize, PanelSize, 1, speaker.Colour);

        // 64×64 inside: a commander's 32×32 face at 2×, a pilot's 16×16 at 4×.
        float px = PanelX + 2f, py = PanelY + 2f;
        const int inner = (int)PanelSize - 4;
        hud.Rect(px, py, inner, inner, _portraitBack);
        if (_player.Current is not null && _player.LineTime < BriefingPlayer.StaticSeconds)
        {
            DrawStatic(hud, px, py, inner, time);
        }
        else
        {
            int scale = Math.Max(1, inner / Math.Max(1, speaker.Portrait.Width));
            bool mouthOpen = _player.IsTalking && ((int)(time * 12f) & 1) == 0;
            bool blinking = (time % 3.4f) < 0.12f;
            Portraits.Draw(hud, speaker.Portrait, px, py, scale, mouthOpen, blinking);
        }

        float nameX = PanelX + (PanelSize / 2f) - (PixelFont.Measure(speaker.Name) / 2f);
        PixelFont.Draw(hud, MathF.Max(2f, MathF.Floor(nameX)), PanelY + PanelSize + 4f, speaker.Name, speaker.Colour, 1, _shadow);
    }

    private void DrawWindow(HudRenderer hud)
    {
        if (_player.Current is not { } line)
        {
            return;
        }

        BriefingSpeaker speaker = _player.Speaker;
        hud.Rect(WindowX, WindowY, WindowWidth, WindowHeight, _windowBack);
        hud.Frame(WindowX, WindowY, WindowWidth, WindowHeight, 1, speaker.Colour);
        PixelFont.Draw(hud, WindowX + 6, WindowY + 5, speaker.Name, speaker.Colour, 1, _shadow);

        List<string> rows = PixelFont.Wrap(line.Text.ToUpperInvariant(), CharactersPerRow);
        int remaining = _player.VisibleCharacters;
        float rowY = WindowY + 16;
        for (int i = 0; i < rows.Count && i < TextRows && remaining > 0; i++)
        {
            string shown = rows[i].Length <= remaining ? rows[i] : rows[i][..remaining];
            remaining -= rows[i].Length + 1;
            PixelFont.Draw(hud, WindowX + 6, rowY, shown, MenuLine.White, 1, _shadow);
            rowY += 9;
        }
    }

    /// <summary>A burst of grey snow in the portrait box as a line opens.</summary>
    private static void DrawStatic(HudRenderer hud, float x, float y, int size, float time)
    {
        int frame = (int)(time * 30f);
        const int cell = 4;
        for (int row = 0; row < size / cell; row++)
        {
            for (int column = 0; column < size / cell; column++)
            {
                uint hash = (uint)((row * 73856093) ^ (column * 19349663) ^ (frame * 83492791));
                hash ^= hash >> 13;
                hash *= 0x5bd1e995;
                float grey = (hash & 0xFF) / 255f;
                hud.Rect(x + (column * cell), y + (row * cell), cell, cell, new Vector4(grey, grey, grey * 1.1f, 1f));
            }
        }
    }
}
