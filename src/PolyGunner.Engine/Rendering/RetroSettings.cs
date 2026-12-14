namespace PolyGunner.Engine.Rendering;

/// <summary>
/// A low-res render target size plus the aspect ratio it is displayed at.
/// Display aspect can differ from Width/Height (16-bit consoles drew 256x224 with non-square pixels onto a 4:3 TV).
/// </summary>
/// <param name="Name">Label for debug output.</param>
/// <param name="Width">Target width in pixels, or 0 for native window size.</param>
/// <param name="Height">Target height in pixels, or 0 for native window size.</param>
/// <param name="DisplayAspect">Width/height the image is shown at on screen.</param>
public readonly record struct RetroResolution(string Name, int Width, int Height, float DisplayAspect)
{
    /// <summary>Render at the window's own framebuffer size (no pixelation).</summary>
    public static RetroResolution Native { get; } = new("Native", 0, 0, 0f);

    /// <summary>True when this preset follows the window size.</summary>
    public bool IsNative => Width <= 0 || Height <= 0;
}

/// <summary>
/// Runtime-tweakable "jank" settings for the retro pipeline. All of these are cycled from
/// debug keys so the feel can be tuned while playing.
/// </summary>
public sealed class RetroSettings
{
    /// <summary>Available resolution presets.</summary>
    public static IReadOnlyList<RetroResolution> ResolutionPresets { get; } =
    [
        new("16-bit 256x224", 256, 224, 4f / 3f),
        new("320x240", 320, 240, 4f / 3f),
        RetroResolution.Native,
    ];

    /// <summary>Available 3D scene refresh rates in Hz.</summary>
    public static IReadOnlyList<int> SceneRefreshRates { get; } = [15, 20, 30, 60];

    /// <summary>Available lighting quantisation levels (0 = smooth).</summary>
    public static IReadOnlyList<int> LightLevelOptions { get; } = [0, 3, 4, 8];

    private int _resolutionIndex = 1;
    private int _refreshIndex = 1;
    private int _lightLevelIndex = 2;

    /// <summary>Active resolution preset.</summary>
    public RetroResolution Resolution => ResolutionPresets[_resolutionIndex];

    /// <summary>How often the 3D scene is redrawn (Hz). The HUD and presentation still run every frame.</summary>
    public int SceneRefreshHz => SceneRefreshRates[_refreshIndex];

    /// <summary>Number of lighting bands (0 = smooth lighting).</summary>
    public int LightLevels => LightLevelOptions[_lightLevelIndex];

    /// <summary>Snap vertices to the low-res pixel grid for that wobbly-polygon look.</summary>
    public bool VertexSnap { get; set; } = true;

    /// <summary>Quantise final output to 15-bit colour (5 bits per channel), as on 16-bit consoles.</summary>
    public bool Quantise15Bit { get; set; } = true;

    /// <summary>Draw polygons as wireframe (debug).</summary>
    public bool Wireframe { get; set; }

    /// <summary>Distance beyond which props are not drawn, so they pop in. Scenes read this.</summary>
    public float PopInDistance { get; set; } = 140f;

    public void CycleResolution() => _resolutionIndex = (_resolutionIndex + 1) % ResolutionPresets.Count;

    public void CycleSceneRefresh() => _refreshIndex = (_refreshIndex + 1) % SceneRefreshRates.Count;

    public void CycleLightLevels() => _lightLevelIndex = (_lightLevelIndex + 1) % LightLevelOptions.Count;

    /// <summary>One-line summary for the window title / debug overlay.</summary>
    public string Describe() =>
        $"{Resolution.Name} | scene {SceneRefreshHz}Hz | snap {OnOff(VertexSnap)} | " +
        $"light {(LightLevels == 0 ? "smooth" : LightLevels.ToString())} | 15-bit {OnOff(Quantise15Bit)}" +
        (Wireframe ? " | wireframe" : string.Empty);

    private static string OnOff(bool value) => value ? "on" : "off";
}
