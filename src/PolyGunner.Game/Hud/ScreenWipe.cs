using System.Numerics;
using PolyGunner.Engine.Rendering;

namespace PolyGunner.Game.Hud;

/// <summary>
/// Cinematic transitions drawn over everything: black shutters that close in from the top and bottom
/// (with a slanted, amber-edged leading edge) and open again, plus letterbox bars. Used for the level
/// opening and to cut to black between a wreck and the respawn.
/// </summary>
public sealed class ScreenWipe
{
    private const int W = HudRenderer.CanvasWidth;
    private const int H = HudRenderer.CanvasHeight;
    private const int ColumnWidth = 8;
    private const float Slant = 0.35f;
    private const float LetterboxHeight = 22f;
    private const float LetterboxSeconds = 0.6f;

    private static readonly Vector4 _black = new(0f, 0f, 0f, 1f);
    private static readonly Vector4 _edge = new(1f, 0.6f, 0.15f, 1f);

    private float _from;
    private float _to;
    private float _duration;
    private float _elapsed;
    private float _letterboxTarget;

    /// <summary>How much of the screen is black, 0 (clear) to 1 (covered).</summary>
    public float Coverage { get; private set; }

    /// <summary>How far the letterbox bars are in, 0..1.</summary>
    public float Letterbox { get; private set; }

    /// <summary>True while the shutters are opening or closing.</summary>
    public bool IsMoving => _elapsed < _duration;

    /// <summary>True when the screen is fully black and not about to change.</summary>
    public bool IsCovered => Coverage >= 1f && !IsMoving;

    /// <summary>True when closing (or closed) - the next move should be a <see cref="Reveal"/>.</summary>
    public bool IsClosing => _to >= 1f;

    /// <summary>Cuts straight to black.</summary>
    public void SetCovered() => Snap(1f);

    /// <summary>Cuts straight to clear.</summary>
    public void SetClear() => Snap(0f);

    /// <summary>Closes the shutters over <paramref name="seconds"/>.</summary>
    public void Cover(float seconds) => Animate(1f, seconds);

    /// <summary>Opens the shutters over <paramref name="seconds"/>.</summary>
    public void Reveal(float seconds) => Animate(0f, seconds);

    /// <summary>Slides the letterbox bars in or out.</summary>
    public void ShowLetterbox(bool show) => _letterboxTarget = show ? 1f : 0f;

    /// <summary>Puts the letterbox bars fully in or out at once.</summary>
    public void SnapLetterbox(bool show)
    {
        _letterboxTarget = show ? 1f : 0f;
        Letterbox = _letterboxTarget;
    }

    /// <summary>Advances the transition.</summary>
    public void Update(float deltaSeconds)
    {
        if (_elapsed < _duration)
        {
            _elapsed = MathF.Min(_duration, _elapsed + deltaSeconds);
            float t = _elapsed / _duration;
            float eased = _to > _from ? t * t : 1f - ((1f - t) * (1f - t)); // accelerate shut, decelerate open
            Coverage = _from + ((_to - _from) * eased);
        }

        float step = deltaSeconds / LetterboxSeconds;
        Letterbox = Letterbox < _letterboxTarget
            ? MathF.Min(_letterboxTarget, Letterbox + step)
            : MathF.Max(_letterboxTarget, Letterbox - step);
    }

    /// <summary>Queues the bars and shutters. Draw last so they cover the rest of the HUD.</summary>
    public void Draw(HudRenderer hud)
    {
        if (Letterbox > 0f)
        {
            float eased = 1f - ((1f - Letterbox) * (1f - Letterbox));
            float bar = LetterboxHeight * eased;
            hud.Rect(0, 0, W, bar, _black);
            hud.Rect(0, H - bar, W, bar, _black);
        }

        if (Coverage <= 0f)
        {
            return;
        }

        if (Coverage >= 1f)
        {
            hud.Rect(0, 0, W, H, _black);
            return;
        }

        // Shutters in narrow columns; each column lags the one to its left, so the edge is a slant.
        int columns = W / ColumnWidth;
        for (int c = 0; c < columns; c++)
        {
            float lag = Slant * c / (columns - 1);
            float local = Math.Clamp((Coverage * (1f + Slant)) - lag, 0f, 1f);
            if (local <= 0f)
            {
                continue;
            }

            float half = local * (H / 2f);
            float x = c * ColumnWidth;
            hud.Rect(x, 0, ColumnWidth, half, _black);
            hud.Rect(x, H - half, ColumnWidth, half, _black);

            if (local < 1f)
            {
                hud.Rect(x, half - 1, ColumnWidth, 1, _edge);
                hud.Rect(x, H - half, ColumnWidth, 1, _edge);
            }
        }
    }

    private void Snap(float coverage)
    {
        Coverage = coverage;
        _from = coverage;
        _to = coverage;
        _duration = 0f;
        _elapsed = 0f;
    }

    private void Animate(float to, float seconds)
    {
        _from = Coverage;
        _to = to;
        _duration = MathF.Max(seconds, 1e-3f);
        _elapsed = 0f;
    }
}
