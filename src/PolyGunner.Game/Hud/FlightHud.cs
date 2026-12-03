using System.Numerics;
using PolyGunner.Engine.Rendering;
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

    /// <summary>Queues the HUD for one frame.</summary>
    /// <param name="hud">Target renderer.</param>
    /// <param name="ship">Player state.</param>
    /// <param name="progress">Level progress 0..1.</param>
    /// <param name="hitFlash">Damage flash strength 0..1.</param>
    /// <param name="time">Scene time in seconds (for blinking).</param>
    public static void Draw(HudRenderer hud, PlayerShip ship, float progress, float hitFlash, float time)
    {
        bool blinkOn = ((int)(time * 12f) & 1) == 0;

        // Damage flash over everything underneath the gauges.
        if (hitFlash > 0f)
        {
            hud.Rect(0, 0, W, H, new Vector4(1f, 0.1f, 0.05f, 0.35f * hitFlash));
        }

        // ---- Shield ----------------------------------------------------------------------
        float shield = ship.ShieldFraction;
        Vector4 shieldColour = shield > 0.5f ? _shieldHigh : shield > 0.25f ? _shieldMid : _shieldLow;
        if (ship.IsInvulnerable && blinkOn)
        {
            shieldColour = _white;
        }

        hud.Gauge(10, H - 18, 84, 8, shield, shieldColour, _back, _border);

        for (int i = 0; i < Math.Min(ship.Crashes, 12); i++)
        {
            hud.Rect(10 + (i * 6), H - 25, 4, 4, _crashPip);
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
        hud.Rect(barX + (barWidth * 0.5f) - 1, barY - 2, 2, 7, _marker);
        hud.Rect(barX + (barWidth * 0.9f) - 1, barY - 2, 2, 7, _marker);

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
}
