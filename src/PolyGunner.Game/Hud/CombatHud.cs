using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Flight;

namespace PolyGunner.Game.Hud;

/// <summary>Where the two reticles landed on the HUD canvas at the last scene redraw.</summary>
/// <param name="Near">Near reticle centre in canvas pixels.</param>
/// <param name="Far">Far reticle centre in canvas pixels.</param>
/// <param name="Visible">False if either point was behind the camera.</param>
public readonly record struct ReticleScreen(Vector2 Near, Vector2 Far, bool Visible)
{
    /// <summary>
    /// Projects world points to the 320x240 HUD canvas with <paramref name="viewProjection"/>.
    /// Returns false for points behind the camera.
    /// </summary>
    public static bool TryProject(Vector3 world, Matrix4x4 viewProjection, out Vector2 canvas)
    {
        Vector4 clip = Vector4.Transform(new Vector4(world, 1f), viewProjection);
        if (clip.W <= 0.01f)
        {
            canvas = default;
            return false;
        }

        float x = clip.X / clip.W, y = clip.Y / clip.W;
        canvas = new Vector2((x + 1f) * 0.5f * HudRenderer.CanvasWidth, (1f - y) * 0.5f * HudRenderer.CanvasHeight);
        return true;
    }
}

/// <summary>
/// Combat HUD: two reticles (Starwing-style near and far), charge gauge, hit counter and laser tier.
/// Drawn on top of <see cref="FlightHud"/>.
/// </summary>
public static class CombatHud
{
    private const int W = HudRenderer.CanvasWidth;
    private const int H = HudRenderer.CanvasHeight;

    private static readonly Vector4 _reticle = new(0.45f, 1f, 0.45f, 0.9f);
    private static readonly Vector4 _reticleCharged = new(1f, 0.9f, 0.25f, 1f);
    private static readonly Vector4 _shadow = new(0f, 0f, 0f, 0.6f);
    private static readonly Vector4 _back = new(0f, 0f, 0f, 0.55f);
    private static readonly Vector4 _label = new(0.85f, 0.9f, 1f, 1f);
    private static readonly Vector4 _number = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 _single = new(0.45f, 1f, 0.45f, 1f);
    private static readonly Vector4 _twin = new(0.45f, 1f, 0.85f, 1f);
    private static readonly Vector4 _hyper = new(0.45f, 0.65f, 1f, 1f);

    /// <summary>Queues the combat HUD for one frame.</summary>
    public static void Draw(HudRenderer hud, ReticleScreen reticles, CombatWorld combat, PlayerShip ship, float time)
    {
        bool blinkOn = ((int)(time * 10f) & 1) == 0;
        PlayerGun gun = combat.Gun;

        // ---- Reticles ------------------------------------------------------------------
        if (reticles.Visible)
        {
            Vector4 colour = gun.IsCharged && blinkOn ? _reticleCharged : _reticle;
            Brackets(hud, reticles.Near, 9, 4, colour);
            hud.Frame(reticles.Far.X - 5, reticles.Far.Y - 5, 10, 10, 1, colour);
            hud.Rect(reticles.Far.X - 1, reticles.Far.Y - 1, 2, 2, colour);

            if (gun.IsCharging)
            {
                hud.Gauge(reticles.Near.X - 12, reticles.Near.Y + 12, 24, 4, gun.Charge,
                    gun.IsCharged ? _reticleCharged : _reticle, _back, _reticle);
            }
        }

        // ---- Hit counter (top right) ---------------------------------------------------
        PixelFont.DrawRight(hud, W - 10, 6, "HITS", _label, 1, _shadow);
        PixelFont.DrawRight(hud, W - 10, 13, combat.Hits.ToString("000"), _number, 2, _shadow);

        // ---- Laser tier (bottom left, above the shield gauge) ------------------------------
        Vector4 tierColour = ship.LaserTier switch
        {
            LaserTier.Twin => _twin,
            LaserTier.Hyper => _hyper,
            _ => _single,
        };

        PixelFont.Draw(hud, 10, H - 34, "LASER", _label, 1, _shadow);
        PixelFont.Draw(hud, 10 + PixelFont.Measure("LASER ") , H - 34, ship.LaserTier.Label(), tierColour, 1, _shadow);
    }

    /// <summary>Four corner brackets around <paramref name="centre"/>.</summary>
    private static void Brackets(HudRenderer hud, Vector2 centre, int half, int arm, Vector4 colour)
    {
        float left = centre.X - half, right = centre.X + half - 1;
        float top = centre.Y - half, bottom = centre.Y + half - 1;

        hud.Rect(left, top, arm, 1, colour);
        hud.Rect(left, top, 1, arm, colour);
        hud.Rect(right - arm + 1, top, arm, 1, colour);
        hud.Rect(right, top, 1, arm, colour);
        hud.Rect(left, bottom, arm, 1, colour);
        hud.Rect(left, bottom - arm + 1, 1, arm, colour);
        hud.Rect(right - arm + 1, bottom, arm, 1, colour);
        hud.Rect(right, bottom - arm + 1, 1, arm, colour);
    }
}
