using PolyGunner.Engine.Audio;
using PolyGunner.Engine.Core;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using PolyGunner.Game.Scenes;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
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

    /// <summary>Runs the main loop until the window closes.</summary>
    public void Run() => _window.Run();

    private void OnLoad()
    {
        _gl = GL.GetApi(_window);
        _input = new InputState(_window.CreateInput());
        _target = new RetroTarget(_gl);
        _flat = new FlatRenderer(_gl);
        _hud = new HudRenderer(_gl);

        _audio = AudioPlayer.Create();
        _scene = _createScene(_audio);
        _scene.Load(_gl);

        Console.WriteLine($"OpenGL {_gl.GetStringS(StringName.Version)} on {_gl.GetStringS(StringName.Renderer)}");
        Console.WriteLine("F1 res | F2 scene Hz | F3 snap | F4 light bands | F5 15-bit | F6 wireframe | F7 god mode | F8 laser tier | F9 spawns | F10 crew event | F11 crash | F12 music | Backspace restart | Esc quit");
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

        UpdateTitle(deltaSeconds);
    }

    private void HandleDebugKeys(InputState input)
    {
        bool changed = false;

        if (input.ConsumePress(Key.Escape))
        {
            // Don't Close() here: it raises Closing synchronously, which disposes everything
            // the rest of this frame would still use. OnRender closes once keys are handled.
            _quitRequested = true;
            return;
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
        _window.Title = $"PolyGunner — {_settings.Describe()} | {fps:0} fps, scene {sceneFps:0} | {_lastTriangleCount} tris";

        _titleTimer = 0;
        _framesSinceTitle = 0;
        _sceneRedrawsSinceTitle = 0;
    }

    private void OnFramebufferResize(Vector2D<int> size) => _sceneClock.ForceRefresh();

    private void OnClosing()
    {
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
