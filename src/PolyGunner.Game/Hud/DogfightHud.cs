using System.Numerics;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Combat;
using PolyGunner.Game.Crew;
using PolyGunner.Game.Dogfight;

namespace PolyGunner.Game.Hud;

/// <summary>Where a fighter landed on the HUD canvas at the last scene redraw.</summary>
/// <param name="Fighter">Who.</param>
/// <param name="Screen">Canvas position (meaningful when <paramref name="OnScreen"/>).</param>
/// <param name="OnScreen">True if it's in front of the camera and inside the canvas.</param>
/// <param name="EdgeDirection">Unit canvas direction toward it from the centre, for an off-screen arrow.</param>
/// <param name="Distance">Distance from the camera.</param>
public readonly record struct DogfightMarker(Fighter Fighter, Vector2 Screen, bool OnScreen, Vector2 EdgeDirection, float Distance);

/// <summary>
/// The dogfight HUD, drawn over <see cref="FlightHud"/>: the gun reticle, brackets and names on the aces (arrows at the
/// screen edge for those out of view), name tags on wingmates, the rival roster top right (crossed out as they fall),
/// wingmate status top left, the laser tier, a warning when an ace is on the lead's tail, and the turn-around caption.
/// </summary>
public static class DogfightHud
{
    private const int W = HudRenderer.CanvasWidth;
    private const int H = HudRenderer.CanvasHeight;
    private const float EdgeInset = 16f;

    private static readonly Vector4 _reticle = new(0.45f, 1f, 0.45f, 0.9f);
    private static readonly Vector4 _reticleLocked = new(1f, 0.9f, 0.25f, 1f);
    private static readonly Vector4 _shadow = new(0f, 0f, 0f, 0.6f);
    private static readonly Vector4 _back = new(0f, 0f, 0f, 0.55f);
    private static readonly Vector4 _label = new(0.85f, 0.9f, 1f, 1f);
    private static readonly Vector4 _number = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 _hostile = new(1f, 0.3f, 0.25f, 1f);
    private static readonly Vector4 _down = new(0.45f, 0.2f, 0.2f, 1f);
    private static readonly Vector4 _pip = new(0.3f, 0.9f, 0.4f, 1f);
    private static readonly Vector4 _pipEmpty = new(0f, 0f, 0f, 0.5f);
    private static readonly Vector4 _single = new(0.45f, 1f, 0.45f, 1f);
    private static readonly Vector4 _twin = new(0.45f, 1f, 0.85f, 1f);
    private static readonly Vector4 _plasma = new(0.45f, 0.65f, 1f, 1f);
    private static readonly Vector4 _caption = new(1f, 0.85f, 0.3f, 1f);

    /// <summary>
    /// Places <paramref name="fighter"/> on the canvas with this redraw's camera matrices: its screen point if visible,
    /// and the direction toward it from the middle of the screen either way.
    /// </summary>
    public static DogfightMarker Mark(Fighter fighter, Vector3 cameraPosition, Matrix4x4 view, Matrix4x4 viewProjection)
    {
        Vector3 inView = Vector3.Transform(fighter.Position, view);
        var direction = new Vector2(inView.X, -inView.Y);
        direction = direction.LengthSquared() > 1e-6f ? Vector2.Normalize(direction) : new Vector2(0f, 1f);

        bool projected = ReticleScreen.TryProject(fighter.Position, viewProjection, out Vector2 screen);
        bool onScreen = projected && inView.Z < 0f && screen.X >= 0f && screen.X < W && screen.Y >= 0f && screen.Y < H;
        return new DogfightMarker(fighter, screen, onScreen, direction, Vector3.Distance(cameraPosition, fighter.Position));
    }

    /// <summary>Queues the dogfight HUD for one frame.</summary>
    /// <param name="hud">Target.</param>
    /// <param name="world">The fight.</param>
    /// <param name="markers">Where everyone was at the last redraw.</param>
    /// <param name="reticle">Near and far aim points on the canvas, or null when behind the camera.</param>
    /// <param name="time">Scene time (blinking).</param>
    public static void Draw(HudRenderer hud, DogfightWorld world, IReadOnlyList<DogfightMarker> markers, (Vector2 Near, Vector2 Far)? reticle, float time)
    {
        bool flying = world.Player.IsFlying && world.Status.IsFlying;
        if (flying && !world.IsTurningAround)
        {
            DrawReticle(hud, world, markers, reticle, time);
        }

        DrawMarkers(hud, markers, time);
        DrawRoster(hud, world);
        DrawWingmates(hud, world);
        DrawLaser(hud, world);

        if (flying)
        {
            DrawTailWarning(hud, world, time);
        }

        if (world.IsTurningAround && ((int)(time * 3f) & 1) == 0)
        {
            const string text = "TURNING BACK";
            PixelFont.Draw(hud, (W - PixelFont.Measure(text, 2)) / 2f, H - 44, text, _caption, 2, _shadow);
        }
    }

    private static void DrawReticle(HudRenderer hud, DogfightWorld world, IReadOnlyList<DogfightMarker> markers, (Vector2 Near, Vector2 Far)? reticle, float time)
    {
        if (reticle is not { } points)
        {
            return;
        }

        // Yellow when an ace sits under the far reticle.
        bool locked = markers.Any(m => m.OnScreen && m.Fighter.Side == FighterSide.Rivals && m.Fighter.IsFlying &&
                                       Vector2.Distance(m.Screen, points.Far) < 10f);
        bool blinkOn = ((int)(time * 10f) & 1) == 0;
        Vector4 colour = locked || (world.Gun.IsCharged && blinkOn) ? _reticleLocked : _reticle;

        Brackets(hud, points.Near, 9, 4, colour);
        hud.Frame(points.Far.X - 5, points.Far.Y - 5, 10, 10, 1, colour);
        hud.Rect(points.Far.X - 1, points.Far.Y - 1, 2, 2, colour);

        if (world.Gun.IsCharging)
        {
            hud.Gauge(points.Near.X - 12, points.Near.Y + 12, 24, 4, world.Gun.Charge, world.Gun.IsCharged ? _reticleLocked : _reticle, _back, _reticle);
        }
    }

    /// <summary>Aces get red brackets, a name and health pips (or an arrow at the edge); wingmates get a name tag.</summary>
    private static void DrawMarkers(HudRenderer hud, IReadOnlyList<DogfightMarker> markers, float time)
    {
        foreach (DogfightMarker marker in markers)
        {
            Fighter fighter = marker.Fighter;
            if (!fighter.IsFlying || fighter.IsPlayer)
            {
                continue;
            }

            bool rival = fighter.Side == FighterSide.Rivals;
            PilotProfile profile = Roster.Profile(fighter.Pilot);
            Vector4 colour = rival ? _hostile : profile.MarkerColour;

            if (!marker.OnScreen)
            {
                if (rival)
                {
                    Vector4 trim = profile.Livery.Accent with { W = 1f };
                    EdgeArrow(hud, marker.EdgeDirection, trim);
                }

                continue;
            }

            float x = marker.Screen.X, y = marker.Screen.Y;
            if (rival)
            {
                // Brackets shrink with distance, but never below a readable size.
                int half = (int)Math.Clamp(500f / MathF.Max(marker.Distance, 1f), 5f, 14f);
                bool flash = fighter.HitFlash > 0f && ((int)(time * 20f) & 1) == 0;
                Brackets(hud, new Vector2(x, y), half, 3, flash ? _number : colour);
                PixelFont.Draw(hud, x - (PixelFont.Measure(profile.Name) / 2f), y - half - 8, profile.Name, colour, 1, _shadow);
                HealthPips(hud, x, y + half + 2, fighter);
            }
            else
            {
                PixelFont.Draw(hud, x - (PixelFont.Measure(profile.Name) / 2f), y - 12, profile.Name, colour, 1, _shadow);
            }
        }
    }

    /// <summary>A small health bar under an ace.</summary>
    private static void HealthPips(HudRenderer hud, float x, float y, Fighter fighter)
    {
        const float width = 16f;
        float fraction = fighter.Health / (float)fighter.MaxHealth;
        hud.Rect(x - (width / 2f), y, width, 2, _pipEmpty);
        hud.Rect(x - (width / 2f), y, width * fraction, 2, fraction > 0.5f ? _pip : _hostile);
    }

    /// <summary>Top right: kills, then each ace's name, crossed out once they're down.</summary>
    private static void DrawRoster(HudRenderer hud, DogfightWorld world)
    {
        PixelFont.DrawRight(hud, W - 10, 6, "KILLS", _label, 1, _shadow);
        PixelFont.DrawRight(hud, W - 10, 13, world.PlayerKills.ToString("000"), _number, 2, _shadow);

        float y = 30f;
        foreach (Fighter ace in world.Aces)
        {
            PilotProfile profile = Roster.Profile(ace.Pilot);
            float width = PixelFont.Measure(profile.Name);
            float x = W - 10 - width;

            if (ace.IsFlying)
            {
                hud.Rect(x - 6, y + 1, 3, 3, profile.Livery.Accent with { W = 1f });
                PixelFont.Draw(hud, x, y, profile.Name, _hostile, 1, _shadow);
            }
            else
            {
                PixelFont.Draw(hud, x, y, profile.Name, _down, 1, _shadow);
                hud.Rect(x - 1, y + 2, width + 2, 1, _hostile);
            }

            y += 8f;
        }
    }

    /// <summary>Top left: each wingmate's initial and hull pips; crossed out once they're down or benched.</summary>
    private static void DrawWingmates(HudRenderer hud, DogfightWorld world)
    {
        float x = 8f;
        const float y = 14f;
        int perHealth = Math.Max(1, world.Tuning.WingmateHullPerHealth);

        foreach (PilotId pilot in world.Setup.Squad.Wingmates)
        {
            PilotProfile profile = Roster.Profile(pilot);
            string initial = profile.Name[..1];
            Fighter? fighter = world.Wingmates.FirstOrDefault(w => w.Pilot == pilot);

            if (fighter is null || !fighter.IsFlying)
            {
                PixelFont.Draw(hud, x, y, initial, _down, 1, _shadow);
                hud.Rect(x - 1, y + 2, 5, 1, _hostile);
            }
            else
            {
                PixelFont.Draw(hud, x, y, initial, profile.MarkerColour, 1, _shadow);
                int pips = (int)MathF.Ceiling(fighter.Health / (float)perHealth);
                for (int i = 0; i < Wingmate.MaxHealth; i++)
                {
                    hud.Rect(x + 5 + (i * 3), y + 1, 2, 3, i < pips ? _pip : _pipEmpty);
                }
            }

            x += 22f;
        }
    }

    private static void DrawLaser(HudRenderer hud, DogfightWorld world)
    {
        LaserTier tier = world.Status.LaserTier;
        Vector4 colour = tier switch
        {
            LaserTier.Twin => _twin,
            LaserTier.Plasma => _plasma,
            _ => _single,
        };

        PixelFont.Draw(hud, 10, H - 34, "LASER", _label, 1, _shadow);
        PixelFont.Draw(hud, 10 + PixelFont.Measure("LASER "), H - 34, tier.Label(), colour, 1, _shadow);
    }

    /// <summary>An ace sitting on the lead's six: a blinking warning at the top of the screen.</summary>
    private static void DrawTailWarning(HudRenderer hud, DogfightWorld world, float time)
    {
        bool tailed = world.Aces.Any(a => DogfightGeometry.IsOnTail(a, world.Player, world.Tuning.TailRange));
        if (tailed && ((int)(time * 4f) & 1) == 0)
        {
            const string text = "BANDIT ON YOUR SIX - BREAK!";
            PixelFont.Draw(hud, (W - PixelFont.Measure(text)) / 2f, 28, text, _hostile, 1, _shadow);
        }
    }

    /// <summary>A small arrowhead at the screen edge pointing toward something out of view.</summary>
    private static void EdgeArrow(HudRenderer hud, Vector2 direction, Vector4 colour)
    {
        var centre = new Vector2(W / 2f, H / 2f);
        float halfWidth = (W / 2f) - EdgeInset, halfHeight = (H / 2f) - EdgeInset;
        float scale = MathF.Min(halfWidth / MathF.Max(MathF.Abs(direction.X), 1e-3f), halfHeight / MathF.Max(MathF.Abs(direction.Y), 1e-3f));
        Vector2 tip = centre + (direction * scale);
        Vector2 side = new(-direction.Y, direction.X);

        // A filled triangle, pixel by pixel, widening from the tip back toward the middle of the screen.
        for (int step = 0; step < 6; step++)
        {
            Vector2 row = tip - (direction * step);
            int half = step / 2;
            for (int k = -half; k <= half; k++)
            {
                Vector2 pixel = row + (side * k);
                hud.Rect(MathF.Floor(pixel.X), MathF.Floor(pixel.Y), 2, 2, colour);
            }
        }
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
