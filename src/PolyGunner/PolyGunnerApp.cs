using System.Numerics;
using ImGuiNET;
using PolyGunner.Engine.Audio;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Scenes;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.OpenGL.Extensions.ImGui;
using Silk.NET.Windowing;

namespace PolyGunner;

/// <summary>
/// Owns the window and main loop: fixed-step simulation, throttled low-res scene redraws,
/// and per-frame presentation. Also handles the global debug keys.
/// </summary>
/// <remarks>
/// Debug keys: F1 resolution, F2 scene refresh rate, F3 vertex snap, F4 light bands,
/// F5 15-bit colour, F6 wireframe, Esc quit. Scenes handle their own debug keys (F7+).
/// </remarks>
public sealed class PolyGunnerApp : IDisposable
{
    private const int SimulationRate = 60;
    private const double TitleRefreshSeconds = 0.5;

    private readonly IWindow _window;
    private readonly FixedTimestep _timestep = new(SimulationRate);
    private readonly SceneRefreshClock _sceneClock = new();
    private readonly RetroSettings _settings = new();

    private GL? _gl;
    private InputState? _input;
    private RetroTarget? _target;
    private FlatRenderer? _flat;
    private HudRenderer? _hud;
    private AudioPlayer? _audio;
    private IScene? _scene;
    private ImGuiController? _gui;
    private bool _quitRequested;

    private double _titleTimer;
    private int _framesSinceTitle;
    private int _sceneRedrawsSinceTitle;
    private int _lastTriangleCount;

    private readonly Func<AudioPlayer?, IScene> _createScene;

    /// <summary>Creates the window (not shown until <see cref="Run"/>).</summary>
    /// <param name="createScene">Builds the scene to run once the GL context and audio exist.</param>
    public PolyGunnerApp(Func<AudioPlayer?, IScene> createScene)
    {
        _createScene = createScene;
        WindowOptions options = WindowOptions.Default with
        {
            Title = "PolyGunner",
            Size = new Vector2D<int>(1280, 960),
            API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3)),
            VSync = true,
        };

        _window = Window.Create(options);
        _window.Load += OnLoad;
        _window.Render += OnRender;
        _window.FramebufferResize += OnFramebufferResize;
        _window.Closing += OnClosing;
    }

    /// <summary>
    /// An exported game's title: when set, the window shows just this (no frame stats) and the debug keys are off.
    /// </summary>
    public string? GameTitle { get; init; }

    /// <summary>The PolyGunner icon on the window and taskbar (raw RGBA images embedded by tools/icon/make-icon.ps1).</summary>
    private void SetWindowIcon()
    {
        var images = new List<Silk.NET.Core.RawImage>();
        foreach (int size in (int[])[32, 48, 64, 128])
        {
            using Stream? stream = typeof(PolyGunnerApp).Assembly.GetManifestResourceStream($"PolyGunner.Assets.window-icon-{size}.rgba");
            if (stream is null || stream.Length != size * size * 4)
            {
                continue;
            }

            var pixels = new byte[size * size * 4];
            stream.ReadExactly(pixels);
            images.Add(new Silk.NET.Core.RawImage(size, size, pixels));
        }

        if (images.Count > 0)
        {
            _window.SetWindowIcon([.. images]);
        }
    }

    /// <summary>Runs the main loop until the window closes.</summary>
    public void Run()
    {
        if (GameTitle is not null)
        {
            _window.Title = GameTitle;
        }

        _window.Run();
    }

    private void OnLoad()
    {
        SetWindowIcon();
        _gl = GL.GetApi(_window);
        IInputContext inputContext = _window.CreateInput();
        _input = new InputState(inputContext);
        _target = new RetroTarget(_gl);
        _flat = new FlatRenderer(_gl);
        _hud = new HudRenderer(_gl);

        _audio = AudioPlayer.Create();
        _scene = _createScene(_audio);
        if (_scene is IGuiScene)
        {
            _gui = new ImGuiController(_gl, _window, inputContext, null, ConfigureGui);
        }

        _scene.Load(_gl);

        Console.WriteLine($"OpenGL {_gl.GetStringS(StringName.Version)} on {_gl.GetStringS(StringName.Renderer)}");
        if (GameTitle is null)
        {
            Console.WriteLine("F1 res | F2 scene Hz | F3 snap | F4 light bands | F5 15-bit | F6 wireframe | F7 god mode | F8 laser tier | F9 spawns | F10 crew event | F11 crash | F12 music | End clear level | Backspace restart | Esc quit");
        }
    }

    private void OnRender(double deltaSeconds)
    {
        if (_gl is null || _input is null || _target is null || _flat is null || _hud is null || _scene is null)
        {
            return;
        }

        HandleDebugKeys(_input);
        if (_quitRequested)
        {
            // Closing disposes every resource below, so nothing else may run this frame.
            _window.Close();
            return;
        }

        // ---- Simulation: fixed 60 Hz steps ---------------------------------------
        int steps = _timestep.Advance(deltaSeconds);
        for (int i = 0; i < steps; i++)
        {
            _input.Step(); // sample gameplay actions once per step for clean press edges
            _scene.Update((float)_timestep.StepSeconds, _input);
        }

        if (steps > 0)
        {
            _input.ClearPresses();
        }

        // ---- Resolve the low-res target size ---------------------------------------
        Vector2D<int> windowSize = _window.FramebufferSize;
        if (windowSize.X <= 0 || windowSize.Y <= 0)
        {
            return; // minimised
        }

        RetroResolution resolution = _settings.Resolution;
        int targetWidth = resolution.IsNative ? windowSize.X : resolution.Width;
        int targetHeight = resolution.IsNative ? windowSize.Y : resolution.Height;
        float displayAspect = resolution.IsNative ? (float)windowSize.X / windowSize.Y : resolution.DisplayAspect;

        if (_target.EnsureSize(targetWidth, targetHeight))
        {
            _sceneClock.ForceRefresh();
        }

        // ---- Scene redraw: throttled to the retro refresh rate -----------------------
        if (_sceneClock.Tick(deltaSeconds, _settings.SceneRefreshHz))
        {
            _target.BeginScene(_scene.ClearColour);

            if (_settings.Wireframe)
            {
                _gl.PolygonMode(GLEnum.FrontAndBack, GLEnum.Line);
            }

            var context = new RenderContext(_gl, _flat, _settings, _target.Size, displayAspect);
            _scene.Render(context);
            _lastTriangleCount = _flat.TrianglesThisFrame;

            _gl.PolygonMode(GLEnum.FrontAndBack, GLEnum.Fill);
            _target.EndScene();
            _sceneRedrawsSinceTitle++;
        }

        // ---- Present + HUD every frame ------------------------------------------------
        ViewportRect viewport = _target.Present(windowSize.X, windowSize.Y, displayAspect, _settings.Quantise15Bit);
        _scene.RenderHud(_hud);
        _hud.Flush(viewport);

        // ---- Tool GUI over everything (editor) -------------------------------------------
        if (_gui is not null && _scene is IGuiScene guiScene)
        {
            // ImGui 1.90 derives io.KeyCtrl/Shift/Alt from Mod key events, which the Silk controller doesn't send:
            // feed them here, before the controller starts the frame.
            ImGuiIOPtr io = ImGui.GetIO();
            io.AddKeyEvent(ImGuiKey.ModCtrl, _input.IsKeyDown(Key.ControlLeft) || _input.IsKeyDown(Key.ControlRight));
            io.AddKeyEvent(ImGuiKey.ModShift, _input.IsKeyDown(Key.ShiftLeft) || _input.IsKeyDown(Key.ShiftRight));
            io.AddKeyEvent(ImGuiKey.ModAlt, _input.IsKeyDown(Key.AltLeft) || _input.IsKeyDown(Key.AltRight));
            _gui.Update((float)deltaSeconds);
            if (guiScene.ShowsGui)
            {
                var context = new RenderContext(_gl, _flat, _settings, new Vector2(windowSize.X, windowSize.Y), (float)windowSize.X / windowSize.Y);
                guiScene.DrawGui(context, (float)deltaSeconds);
                _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                _gl.Viewport(0, 0, (uint)windowSize.X, (uint)windowSize.Y);
            }

            _gui.Render();

            // Leave GL as the scene passes expect it.
            _gl.Disable(EnableCap.ScissorTest);
            _gl.Disable(EnableCap.Blend);

            if (guiScene.WantsQuit)
            {
                _quitRequested = true;
            }
        }

        UpdateTitle(deltaSeconds);
    }

    /// <summary>Editor GUI setup: no ini file in the working folder, keyboard navigation on.</summary>
    private static void ConfigureGui()
    {
        ImGuiIOPtr io = ImGui.GetIO();
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;
        unsafe
        {
            io.NativePtr->IniFilename = null;
        }

        ImGui.StyleColorsDark();
        ImGuiStylePtr style = ImGui.GetStyle();
        style.WindowRounding = 0f;
        style.FrameRounding = 2f;
        style.ScrollbarRounding = 0f;
        style.WindowBorderSize = 1f;
    }

    private void HandleDebugKeys(InputState input)
    {
        bool changed = false;

        if (input.ConsumePress(Key.Escape))
        {
            if (_scene is IGuiScene gui && gui.HandleEscape())
            {
                return;
            }

            // Don't Close() here: it raises Closing synchronously, which disposes everything
            // the rest of this frame would still use. OnRender closes once keys are handled.
            _quitRequested = true;
            return;
        }

        if (_scene is IGuiScene { AllowsDebugKeys: false } || GameTitle is not null)
        {
            return; // the editor uses the function keys itself; an exported game has no debug keys
        }

        if (input.ConsumePress(Key.F1)) { _settings.CycleResolution(); changed = true; }
        if (input.ConsumePress(Key.F2)) { _settings.CycleSceneRefresh(); changed = true; }
        if (input.ConsumePress(Key.F3)) { _settings.VertexSnap = !_settings.VertexSnap; changed = true; }
        if (input.ConsumePress(Key.F4)) { _settings.CycleLightLevels(); changed = true; }
        if (input.ConsumePress(Key.F5)) { _settings.Quantise15Bit = !_settings.Quantise15Bit; changed = true; }
        if (input.ConsumePress(Key.F6)) { _settings.Wireframe = !_settings.Wireframe; changed = true; }

        if (changed)
        {
            _sceneClock.ForceRefresh();
            _titleTimer = TitleRefreshSeconds; // update the title immediately
            Console.WriteLine(_settings.Describe());
        }
    }

    private void UpdateTitle(double deltaSeconds)
    {
        _titleTimer += deltaSeconds;
        _framesSinceTitle++;

        if (_titleTimer < TitleRefreshSeconds)
        {
            return;
        }

        double fps = _framesSinceTitle / _titleTimer;
        double sceneFps = _sceneRedrawsSinceTitle / _titleTimer;
        _window.Title = GameTitle is not null ? GameTitle : _scene is IGuiScene { ShowsGui: true } gui
            ? $"{gui.WindowTitle} | {fps:0} fps"
            : $"PolyGunner — {_settings.Describe()} | {fps:0} fps, scene {sceneFps:0} | {_lastTriangleCount} tris";

        _titleTimer = 0;
        _framesSinceTitle = 0;
        _sceneRedrawsSinceTitle = 0;
    }

    private void OnFramebufferResize(Vector2D<int> size) => _sceneClock.ForceRefresh();

    private void OnClosing()
    {
        if (!_quitRequested && _scene is IGuiScene gui && !gui.ConfirmClose())
        {
            _window.IsClosing = false; // the scene is asking about unsaved changes first
            return;
        }

        _gui?.Dispose();
        _gui = null;
        _scene?.Dispose();
        _audio?.Dispose();
        _hud?.Dispose();
        _flat?.Dispose();
        _target?.Dispose();
        _input?.Dispose();
        _gl?.Dispose();

        _scene = null;
        _audio = null;
        _hud = null;
        _flat = null;
        _target = null;
        _input = null;
        _gl = null;
    }

    /// <inheritdoc />
    public void Dispose() => _window.Dispose();
}
