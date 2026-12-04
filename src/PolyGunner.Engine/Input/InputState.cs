using System.Numerics;
using Silk.NET.Input;

namespace PolyGunner.Engine.Input;

/// <summary>
/// Merges keyboard and gamepad into logical <see cref="GameAction"/>s and a movement axis.
/// </summary>
/// <remarks>
/// Two kinds of edge detection:
/// <list type="bullet">
/// <item><b>Gameplay actions</b>: call <see cref="Step"/> once before each fixed simulation step;
/// <see cref="WasPressed"/> is then true for exactly one step. Deterministic and tied to the sim.</item>
/// <item><b>Raw keys</b> (debug keys): presses are buffered from key events until consumed with
/// <see cref="ConsumePress"/> or cleared with <see cref="ClearPresses"/> after a frame that ran sim steps.</item>
/// </list>
/// </remarks>
public sealed class InputState : IDisposable
{
    /// <summary>Stick values below this magnitude are treated as zero.</summary>
    public const float StickDeadzone = 0.2f;

    private static readonly GameAction[] _allActions = Enum.GetValues<GameAction>();

    private readonly IInputContext _context;
    private readonly HashSet<Key> _pendingPresses = [];
    private readonly List<IKeyboard> _keyboards = [];

    private HashSet<GameAction> _held = [];
    private HashSet<GameAction> _previousHeld = [];

    /// <summary>Wraps an input context created from the game window.</summary>
    public InputState(IInputContext context, InputBindings? bindings = null)
    {
        _context = context;
        Bindings = bindings ?? InputBindings.CreateDefault();

        foreach (IKeyboard keyboard in _context.Keyboards)
        {
            Attach(keyboard);
        }

        _context.ConnectionChanged += OnConnectionChanged;
    }

    /// <summary>Active bindings. Mutate to rebind.</summary>
    public InputBindings Bindings { get; }

    // ---- Gameplay actions (per simulation step) ---------------------------------------

    /// <summary>Samples all bound inputs. Call once before each fixed simulation step.</summary>
    public void Step()
    {
        (_previousHeld, _held) = (_held, _previousHeld);
        _held.Clear();

        foreach (GameAction action in _allActions)
        {
            if (Poll(action))
            {
                _held.Add(action);
            }
        }
    }

    /// <summary>True while the action is held (as of the last <see cref="Step"/>).</summary>
    public bool IsHeld(GameAction action) => _held.Contains(action);

    /// <summary>True on the step the action went from released to held.</summary>
    public bool WasPressed(GameAction action) => _held.Contains(action) && !_previousHeld.Contains(action);

    /// <summary>
    /// Movement from WASD/arrows, the D-pad and the first connected gamepad's left stick.
    /// X is right-positive, Y is up-positive. Length is clamped to 1.
    /// </summary>
    public Vector2 Move
    {
        get
        {
            Vector2 move = Vector2.Zero;

            if (IsKeyDown(Key.Left) || IsKeyDown(Key.A)) move.X -= 1;
            if (IsKeyDown(Key.Right) || IsKeyDown(Key.D)) move.X += 1;
            if (IsKeyDown(Key.Up) || IsKeyDown(Key.W)) move.Y += 1;
            if (IsKeyDown(Key.Down) || IsKeyDown(Key.S)) move.Y -= 1;

            IGamepad? pad = FirstGamepad();
            if (pad is not null)
            {
                if (IsButtonDown(pad, ButtonName.DPadLeft)) move.X -= 1;
                if (IsButtonDown(pad, ButtonName.DPadRight)) move.X += 1;
                if (IsButtonDown(pad, ButtonName.DPadUp)) move.Y += 1;
                if (IsButtonDown(pad, ButtonName.DPadDown)) move.Y -= 1;

                if (pad.Thumbsticks.Count > 0)
                {
                    Thumbstick stick = pad.Thumbsticks[0];
                    // GLFW reports stick +Y as down; flip so up is positive.
                    var stickVector = new Vector2(stick.X, -stick.Y);
                    if (stickVector.Length() >= StickDeadzone)
                    {
                        move += stickVector;
                    }
                }
            }

            return move.LengthSquared() > 1f ? Vector2.Normalize(move) : move;
        }
    }

    // ---- Raw keys (debug) -----------------------------------------------------------------

    /// <summary>True while the key is held on any keyboard.</summary>
    public bool IsKeyDown(Key key) => _keyboards.Any(k => k.IsKeyPressed(key));

    /// <summary>True if the key was pressed and not yet consumed. Consumes it.</summary>
    public bool ConsumePress(Key key) => _pendingPresses.Remove(key);

    /// <summary>Discards unconsumed key presses. Call after a frame that ran simulation steps.</summary>
    public void ClearPresses() => _pendingPresses.Clear();

    // ---- Internals --------------------------------------------------------------------------

    private bool Poll(GameAction action)
    {
        if (Bindings.Keys.TryGetValue(action, out Key[]? keys) && keys.Any(IsKeyDown))
        {
            return true;
        }

        IGamepad? pad = FirstGamepad();
        if (pad is null)
        {
            return false;
        }

        if (Bindings.Buttons.TryGetValue(action, out ButtonName[]? buttons) &&
            buttons.Any(b => IsButtonDown(pad, b)))
        {
            return true;
        }

        if (Bindings.Triggers.TryGetValue(action, out GamepadTrigger[]? triggers))
        {
            foreach (GamepadTrigger trigger in triggers)
            {
                int index = (int)trigger;
                if (index < pad.Triggers.Count && pad.Triggers[index].Position > Bindings.TriggerThreshold)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private IGamepad? FirstGamepad() => _context.Gamepads.FirstOrDefault(g => g.IsConnected);

    private static bool IsButtonDown(IGamepad pad, ButtonName name) =>
        pad.Buttons.Any(b => b.Name == name && b.Pressed);

    private void OnConnectionChanged(IInputDevice device, bool connected)
    {
        if (device is not IKeyboard keyboard)
        {
            return;
        }

        if (connected)
        {
            Attach(keyboard);
        }
        else
        {
            keyboard.KeyDown -= OnKeyDown;
            _keyboards.Remove(keyboard);
        }
    }

    private void Attach(IKeyboard keyboard)
    {
        if (_keyboards.Contains(keyboard))
        {
            return;
        }

        keyboard.KeyDown += OnKeyDown;
        _keyboards.Add(keyboard);
    }

    private void OnKeyDown(IKeyboard keyboard, Key key, int scancode) => _pendingPresses.Add(key);

    /// <inheritdoc />
    public void Dispose()
    {
        _context.ConnectionChanged -= OnConnectionChanged;
        foreach (IKeyboard keyboard in _keyboards)
        {
            keyboard.KeyDown -= OnKeyDown;
        }

        _keyboards.Clear();
        _context.Dispose();
    }
}
