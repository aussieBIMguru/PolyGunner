using PolyGunner.Engine.Rendering;

namespace PolyGunner.Engine.Core;

/// <summary>
/// A scene with a native-resolution tool UI drawn over everything (the editor). The host runs an immediate-mode GUI
/// frame around <see cref="DrawGui"/>; the scene itself has no GUI library types in its interface.
/// </summary>
public interface IGuiScene : IScene
{
    /// <summary>True when the GUI should be drawn this frame (false while play-testing, when the game fills the window).</summary>
    bool ShowsGui { get; }

    /// <summary>True when the host's retro debug keys (F1–F6) should work, i.e. while play-testing.</summary>
    bool AllowsDebugKeys { get; }

    /// <summary>The window title the scene wants (the host appends frame stats).</summary>
    string WindowTitle { get; }

    /// <summary>True once the scene wants the program to close (File, Quit).</summary>
    bool WantsQuit { get; }

    /// <summary>Builds this frame's GUI. Offscreen previews may be rendered here with <paramref name="context"/>.</summary>
    /// <param name="context">GL and renderers (its target size is the window's).</param>
    /// <param name="deltaSeconds">Frame time.</param>
    void DrawGui(RenderContext context, float deltaSeconds);

    /// <summary>Esc was pressed. Return true if the scene used it (so the host doesn't quit).</summary>
    bool HandleEscape();

    /// <summary>The window is closing. Return false to keep it open (e.g. to ask about unsaved changes).</summary>
    bool ConfirmClose();
}
