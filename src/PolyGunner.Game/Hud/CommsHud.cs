using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Crew;

namespace PolyGunner.Game.Hud;

/// <summary>Where an on-screen wingmate landed on the HUD canvas at the last scene redraw.</summary>
/// <param name="Member">Who.</param>
/// <param name="Screen">Canvas position.</param>
public readonly record struct CrewMarker(PilotId Member, Vector2 Screen);

/// <summary>
/// Crew HUD: the comms window (portrait, name, typewriter text) that slides in above the gauges,
/// wingmate status in the top-left corner, and name tags over wingmates on screen.
/// </summary>
public static class CommsHud
{
    private const int W = HudRenderer.CanvasWidth;
    private const int H = HudRenderer.CanvasHeight;

    // Low and to the right of the laser label, clear of the ship and just above the gauges.
    private const float WindowX = 66f;
    private const float WindowY = H - 57f;
    private const float WindowWidth = 240f;
    private const float WindowHeight = 36f;
    private const int PortraitScale = 2;
    private const float TextX = 38f;
    private const int TextRows = 3;

    /// <summary>Characters that fit on one row of the comms window.</summary>
    public const int CharactersPerRow = (int)((WindowWidth - TextX - 4f + 1f) / PixelFont.Advance);

    private static readonly Vector4 _windowBack = new(0.04f, 0.06f, 0.16f, 0.85f);
    private static readonly Vector4 _enemyWindowBack = new(0.2f, 0.03f, 0.04f, 0.85f);
    private static readonly Vector4 _portraitBack = new(0.12f, 0.18f, 0.32f, 1f);
    private static readonly Vector4 _text = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 _shadow = new(0f, 0f, 0f, 0.6f);
    private static readonly Vector4 _out = new(0.5f, 0.15f, 0.15f, 1f);
    private static readonly Vector4 _pip = new(0.3f, 0.9f, 0.4f, 1f);
    private static readonly Vector4 _pipEmpty = new(0f, 0f, 0f, 0.5f);
    private static readonly Vector4 _trouble = new(1f, 0.3f, 0.25f, 1f);

    /// <summary>Name colour for each crew member (window frame, name tag, status letter).</summary>
    public static Vector4 Colour(PilotId member) => Roster.Profile(member).MarkerColour;

    /// <summary>Queues the crew HUD for one frame.</summary>
    public static void Draw(HudRenderer hud, Squadron squadron, IReadOnlyList<CrewMarker> markers, float time)
    {
        DrawMarkers(hud, squadron, markers, time);
        DrawStatus(hud, squadron, time);
        DrawWindow(hud, squadron.Comms, time);
    }

    /// <summary>A name tag and brackets over each wingmate on screen; red and blinking if they need help.</summary>
    private static void DrawMarkers(HudRenderer hud, Squadron squadron, IReadOnlyList<CrewMarker> markers, float time)
    {
        bool blinkOn = ((int)(time * 6f) & 1) == 0;

        foreach (CrewMarker marker in markers)
        {
            bool inTrouble = squadron.InTrouble == marker.Member;
            if (inTrouble && !blinkOn)
            {
                continue;
            }

            Vector4 colour = inTrouble ? _trouble : Colour(marker.Member);
            float x = marker.Screen.X, y = marker.Screen.Y;

            // Corner ticks around the ship.
            hud.Rect(x - 7, y - 7, 3, 1, colour);
            hud.Rect(x - 7, y - 7, 1, 3, colour);
            hud.Rect(x + 4, y - 7, 3, 1, colour);
            hud.Rect(x + 6, y - 7, 1, 3, colour);
            hud.Rect(x - 7, y + 6, 3, 1, colour);
            hud.Rect(x - 7, y + 4, 1, 3, colour);
            hud.Rect(x + 4, y + 6, 3, 1, colour);
            hud.Rect(x + 6, y + 4, 1, 3, colour);

            string name = Roster.Profile(marker.Member).Name;
            PixelFont.Draw(hud, x - (PixelFont.Measure(name) / 2f), y - 14, name, colour, 1, _shadow);
        }
    }

    /// <summary>Top-left: each wingmate's initial and health pips; a dim, crossed-out initial once they're out.</summary>
    private static void DrawStatus(HudRenderer hud, Squadron squadron, float time)
    {
        bool blinkOn = ((int)(time * 6f) & 1) == 0;
        float x = 8f;
        const float y = 14f;

        foreach (Wingmate wingmate in squadron.Wingmates)
        {
            string initial = Roster.Profile(wingmate.Member).Name[..1];

            if (wingmate.IsOut)
            {
                PixelFont.Draw(hud, x, y, initial, _out, 1, _shadow);
                hud.Rect(x - 1, y + 2, 5, 1, _trouble);
            }
            else
            {
                bool inTrouble = squadron.InTrouble == wingmate.Member;
                Vector4 colour = inTrouble && blinkOn ? _trouble : Colour(wingmate.Member);
                PixelFont.Draw(hud, x, y, initial, colour, 1, _shadow);

                for (int i = 0; i < Wingmate.MaxHealth; i++)
                {
                    hud.Rect(x + 5 + (i * 3), y + 1, 2, 3, i < wingmate.Health ? _pip : _pipEmpty);
                }
            }

            x += 22f;
        }
    }

    /// <summary>
    /// The comms window: slides in from the left, portrait on the left, name and typed text beside it. A rival ace's
    /// line comes in on a dark red window. Public for scenes with their own crew (dogfights).
    /// </summary>
    public static void DrawWindow(HudRenderer hud, CommsChannel comms, float time)
    {
        if (comms.Openness <= 0f)
        {
            return;
        }

        // Ease out on the way in, so it snaps into place.
        float open = 1f - ((1f - comms.Openness) * (1f - comms.Openness));
        float x = WindowX - ((1f - open) * (WindowX + WindowWidth + 4f));
        float y = WindowY;

        CommsLine? line = comms.Current;
        Vector4 frame = line is null ? _text : Colour(line.Speaker);

        hud.Rect(x, y, WindowWidth, WindowHeight, BossPilots.IsHostile(line?.Speaker) ? _enemyWindowBack : _windowBack);
        hud.Frame(x, y, WindowWidth, WindowHeight, 1, frame);

        // ---- Portrait (with a burst of static as the channel opens) -----------------------------
        float px = x + 2, py = y + 2;
        hud.Rect(px, py, Portrait.Size * PortraitScale, Portrait.Size * PortraitScale, _portraitBack);

        if (line is null)
        {
            return;
        }

        if (comms.LineTime < CommsChannel.SlideSeconds + 0.1f)
        {
            DrawStatic(hud, px, py, time);
        }
        else
        {
            bool mouthOpen = comms.IsTalking && ((int)(time * 12f) & 1) == 0;
            bool blinking = (time % 3.1f) < 0.12f;
            // Commander-sized faces (32×32, Kragg's) fit the box at 1×.
            Portrait portrait = Portraits.For(line.Speaker);
            Portraits.Draw(hud, portrait, px, py, portrait.Height > Portrait.Size ? 1 : PortraitScale, mouthOpen, blinking);
        }

        // ---- Name and text ---------------------------------------------------------------------
        PixelFont.Draw(hud, x + TextX, y + 3, Roster.Profile(line.Speaker).Name, frame, 1, _shadow);

        List<string> rows = PixelFont.Wrap(line.Text.ToUpperInvariant(), CharactersPerRow);
        int remaining = comms.VisibleCharacters;
        int firstRow = Math.Max(0, rows.Count - TextRows);
        float rowY = y + 12;

        for (int i = 0; i < rows.Count && remaining > 0; i++)
        {
            string shown = rows[i].Length <= remaining ? rows[i] : rows[i][..remaining];
            remaining -= rows[i].Length + 1; // the space eaten by the line break

            if (i >= firstRow)
            {
                PixelFont.Draw(hud, x + TextX, rowY, shown, _text, 1, _shadow);
                rowY += 8;
            }
        }
    }

    /// <summary>A few frames of grey snow in the portrait box.</summary>
    private static void DrawStatic(HudRenderer hud, float x, float y, float time)
    {
        int frame = (int)(time * 30f);
        const int cell = 4;
        int cells = Portrait.Size * PortraitScale / cell;

        for (int row = 0; row < cells; row++)
        {
            for (int column = 0; column < cells; column++)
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
