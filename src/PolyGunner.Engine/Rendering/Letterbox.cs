namespace PolyGunner.Engine.Rendering;

/// <summary>A viewport rectangle in window framebuffer pixels (origin bottom-left, as GL expects).</summary>
public readonly record struct ViewportRect(int X, int Y, int Width, int Height);

/// <summary>Fits a fixed display aspect inside a window, adding black bars as needed.</summary>
public static class Letterbox
{
    /// <summary>
    /// Returns the largest rectangle of <paramref name="aspect"/> that fits centred in the window.
    /// </summary>
    /// <param name="windowWidth">Window framebuffer width.</param>
    /// <param name="windowHeight">Window framebuffer height.</param>
    /// <param name="aspect">Desired width/height. Zero or negative fills the window.</param>
    public static ViewportRect Fit(int windowWidth, int windowHeight, float aspect)
    {
        if (windowWidth <= 0 || windowHeight <= 0)
        {
            return new ViewportRect(0, 0, 0, 0);
        }

        if (aspect <= 0f)
        {
            return new ViewportRect(0, 0, windowWidth, windowHeight);
        }

        float windowAspect = (float)windowWidth / windowHeight;

        if (windowAspect > aspect)
        {
            // Window is wider: bars left and right.
            int width = (int)MathF.Round(windowHeight * aspect);
            return new ViewportRect((windowWidth - width) / 2, 0, width, windowHeight);
        }

        // Window is taller: bars top and bottom.
        int height = (int)MathF.Round(windowWidth / aspect);
        return new ViewportRect(0, (windowHeight - height) / 2, windowWidth, height);
    }
}
