using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Audio;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Hud;

/// <summary>
/// In-flight HUD: shield gauge (bottom left), boost meter (bottom right), level progress (top),
/// hit flash, and debug markers. Text arrives with the bitmap font in a later milestone.
/// </summary>
public static class FlightHud
{
    private const int W = HudRenderer.CanvasWidth;
    private const int H = HudRenderer.CanvasHeight;

    private static readonly Vector4 _back = new(0f, 0f, 0f, 0.55f);
    private static readonly Vector4 _border = new(1f, 1f, 1f, 0.9f);
    private static readonly Vector4 _white = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 _shieldHigh = new(0.3f, 0.9f, 0.4f, 1f);
    private static readonly Vector4 _shieldMid = new(1f, 0.85f, 0.2f, 1f);
    private static readonly Vector4 _shieldLow = new(1f, 0.25f, 0.2f, 1f);
    private static readonly Vector4 _boostReady = new(0.3f, 0.6f, 1f, 1f);
    private static readonly Vector4 _boosting = new(0.5f, 0.9f, 1f, 1f);
    private static readonly Vector4 _braking = new(1f, 0.6f, 0.2f, 1f);
    private static readonly Vector4 _recharging = new(0.2f, 0.3f, 0.6f, 1f);
    private static readonly Vector4 _marker = new(1f, 0.85f, 0.2f, 1f);
    private static readonly Vector4 _crashPip = new(1f, 0.25f, 0.2f, 1f);
    private static readonly Vector4 _deflect = new(0.4f, 1f, 1f, 0.9f);
    private static readonly Vector4 _divider = new(0f, 0f, 0f, 0.8f);
    private static readonly Vector4 _shadow = new(0f, 0f, 0f, 0.6f);
    private static readonly Vector4 _preBossMarker = new(1f, 0.4f, 0.3f, 1f);
    private static readonly Vector4 _lifeBody = new(0.85f, 0.88f, 0.95f, 1f);
    private static readonly Vector4 _lifeWing = new(0.3f, 0.55f, 1f, 1f);

    private static readonly Vector4 _bombBody = new(1f, 0.3f, 0.2f, 1f);
    private static readonly Vector4 _bombShine = new(1f, 0.85f, 0.75f, 1f);

    /// <summary>Smart bombs as little red gems after a "B", with a count beyond five.</summary>
    private static void DrawBombs(HudRenderer hud, int bombs, float x, float y)
    {
        PixelFont.Draw(hud, x, y, "B", bombs > 0 ? _bombShine : new Vector4(0.6f, 0.6f, 0.6f, 0.8f), 1, _shadow);
        int icons = Math.Min(bombs, 5);
        for (int i = 0; i < icons; i++)
        {
            float cx = x + 10f + (i * 9f);
            hud.Rect(cx + 2, y, 2, 6, _bombBody);
            hud.Rect(cx, y + 2, 6, 2, _bombBody);
            hud.Rect(cx + 1, y + 1, 4, 4, _bombBody);
            hud.Rect(cx + 2, y + 1, 1, 1, _bombShine);
        }

        if (bombs > 5)
        {
            PixelFont.Draw(hud, x + 10f + (5 * 9f), y, $"X{bombs}", _white, 1, _shadow);
        }
    }

    /// <summary>Lives as little fighters: a body, swept wings, and a count beyond five.</summary>
    private static void DrawLives(HudRenderer hud, int lives, float x, float y)
    {
        int icons = Math.Min(lives, 5);
        for (int i = 0; i < icons; i++)
        {
            float cx = x + 4f + (i * 11f);
            hud.Rect(cx - 1, y, 2, 7, _lifeBody);          // fuselage
            hud.Rect(cx - 4, y + 4, 8, 2, _lifeWing);       // wings
            hud.Rect(cx - 5, y + 5, 2, 2, _lifeWing);       // wingtips
            hud.Rect(cx + 3, y + 5, 2, 2, _lifeWing);
        }

        if (lives > 5)
        {
            PixelFont.Draw(hud, x + 4f + (5 * 11f), y + 1, $"X{lives}", _white, 1, _shadow);
        }
    }

    /// <summary>Queues the HUD for one frame.</summary>
    /// <param name="hud">Target renderer.</param>
    /// <param name="ship">Player state.</param>
    /// <param name="progress">Level progress 0..1.</param>
    /// <param name="hitFlash">Damage flash strength 0..1.</param>
    /// <param name="time">Scene time in seconds (for blinking).</param>
    /// <param name="alarm">Low-shield siren level (the gauge and screen edge pulse with it).</param>
    /// <param name="rings">Midway and pre-boss ring positions as fractions of the level (null where there is none).</param>
    /// <param name="lives">Lives left (drawn as ship icons), or -1 to hide them.</param>
    /// <param name="bombs">Smart bombs in hand (red pips over the boost gauge), or -1 to hide them.</param>
    /// <param name="shieldWarningY">Where the low-shield warning goes (lower when a boss bar fills the top).</param>
    public static void Draw(HudRenderer hud, PlayerShip ship, float progress, float hitFlash, float time, AlarmLevel alarm = AlarmLevel.None,
        (float? Midway, float? PreBoss) rings = default, int lives = -1, int bombs = -1, float shieldWarningY = 18f)
    {
        bool blinkOn = ((int)(time * 12f) & 1) == 0;
        if (bombs >= 0)
        {
            DrawBombs(hud, bombs, W - 94f, H - 30f);
        }

        // Damage flash over everything underneath the gauges.
        if (hitFlash > 0f)
        {
            hud.Rect(0, 0, W, H, new Vector4(1f, 0.1f, 0.05f, 0.35f * hitFlash));
        }

        DrawShieldWarning(hud, alarm, time, shieldWarningY);

        // ---- Shield: a gauge split into bars ---------------------------------------------------
        int bars = ship.ShieldBarsLeft;
        Vector4 shieldColour = bars >= 3 ? _shieldHigh : bars == 2 ? _shieldMid : _shieldLow;
        if (ship.IsInvulnerable && blinkOn)
        {
            shieldColour = _white;
        }
        else if (alarm == AlarmLevel.Critical && ((int)(time * 8f) & 1) == 1)
        {
            shieldColour = _white;
        }

        const float gaugeX = 10f, gaugeY = H - 18, gaugeWidth = 84f;
        hud.Gauge(gaugeX, gaugeY, gaugeWidth, 8, ship.ShieldFraction, shieldColour, _back, _border);

        int segments = ship.Tuning.ShieldBars;
        for (int i = 1; i < segments; i++)
        {
            float x = gaugeX + 1f + ((gaugeWidth - 2f) * i / segments);
            hud.Rect(x, gaugeY + 1, 1, 6, _divider);
        }

        if (lives >= 0)
        {
            DrawLives(hud, lives, gaugeX - 2f, H - 46f); // above the LASER label
        }
        else
        {
            for (int i = 0; i < Math.Min(ship.Crashes, 12); i++)
            {
                hud.Rect(10 + (i * 6), H - 25, 4, 4, _crashPip);
            }
        }

        // ---- Boost / brake -------------------------------------------------------------
        Vector4 boostColour = ship.BoostMode switch
        {
            BoostMode.Boost => _boosting,
            BoostMode.Brake => _braking,
            _ => ship.Boost.IsRecharging ? _recharging : _boostReady,
        };

        hud.Gauge(W - 94, H - 18, 84, 8, ship.Boost.Value, boostColour, _back, _border);

        // ---- Level progress, with placeholder ring markers at the midway and pre-boss points
        const float barX = 80f, barY = 8f, barWidth = 160f;
        hud.Rect(barX, barY, barWidth, 3, _back);
        hud.Rect(barX, barY, barWidth * Math.Clamp(progress, 0f, 1f), 3, new Vector4(1f, 1f, 1f, 0.7f));
        if (rings.Midway is { } midway)
        {
            hud.Rect(barX + (barWidth * Math.Clamp(midway, 0f, 1f)) - 1, barY - 2, 2, 7, _marker);
        }

        if (rings.PreBoss is { } preBoss)
        {
            hud.Rect(barX + (barWidth * Math.Clamp(preBoss, 0f, 1f)) - 1, barY - 2, 2, 7, _preBossMarker);
        }

        // ---- Barrel-roll deflect indicator: brackets either side of centre ----------------
        if (ship.IsDeflecting)
        {
            hud.Rect((W / 2) - 40, (H / 2) - 12, 3, 24, _deflect);
            hud.Rect((W / 2) + 37, (H / 2) - 12, 3, 24, _deflect);
        }

        // ---- Debug ---------------------------------------------------------------------
        if (ship.GodMode)
        {
            hud.Rect(4, 4, 6, 6, _marker);
        }
    }

    /// <summary>
    /// Low shield: a blinking "SHIELD LOW" under the progress bar on two bars; on the last bar a faster
    /// "SHIELD CRITICAL" and the screen edges pulse red in time with the siren.
    /// </summary>
    private static void DrawShieldWarning(HudRenderer hud, AlarmLevel alarm, float time, float y)
    {
        if (alarm == AlarmLevel.None)
        {
            return;
        }

        bool critical = alarm == AlarmLevel.Critical;
        float period = critical ? ShieldAlarm.CriticalInterval : ShieldAlarm.LowInterval;
        float phase = (time % period) / period;

        if (critical)
        {
            float pulse = 0.45f * (1f - phase);
            var edge = new Vector4(1f, 0.05f, 0.05f, pulse);
            hud.Rect(0, 0, W, 4, edge);
            hud.Rect(0, H - 4, W, 4, edge);
            hud.Rect(0, 4, 4, H - 8, edge);
            hud.Rect(W - 4, 4, 4, H - 8, edge);
        }

        if (phase < 0.6f)
        {
            string text = critical ? "SHIELD CRITICAL" : "SHIELD LOW";
            Vector4 colour = critical ? _shieldLow : _shieldMid;
            PixelFont.Draw(hud, (W - PixelFont.Measure(text)) / 2f, y, text, colour, 1, _shadow);
        }
    }
}
