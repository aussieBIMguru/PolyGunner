using Silk.NET.Input;

namespace PolyGunner.Engine.Input;

/// <summary>Which trigger on a gamepad.</summary>
public enum GamepadTrigger
{
    Left = 0,
    Right = 1,
}

/// <summary>
/// Maps each <see cref="GameAction"/> to keyboard keys, gamepad buttons and gamepad triggers.
/// Any bound input being held means the action is held. Designed to be serialised to settings later.
/// </summary>
public sealed class InputBindings
{
    /// <summary>Trigger travel (0..1) beyond which a trigger counts as pressed.</summary>
    public float TriggerThreshold { get; set; } = 0.5f;

    public Dictionary<GameAction, Key[]> Keys { get; } = new();

    public Dictionary<GameAction, ButtonName[]> Buttons { get; } = new();

    public Dictionary<GameAction, GamepadTrigger[]> Triggers { get; } = new();

    /// <summary>The default layout from the brief, plus Shift/Ctrl as friendlier boost/brake keys.</summary>
    public static InputBindings CreateDefault()
    {
        var bindings = new InputBindings();

        bindings.Keys[GameAction.Fire] = [Key.Space, Key.J];
        bindings.Keys[GameAction.Bomb] = [Key.K, Key.X];
        bindings.Keys[GameAction.Boost] = [Key.L, Key.ShiftLeft];
        bindings.Keys[GameAction.Brake] = [Key.Semicolon, Key.ControlLeft];
        bindings.Keys[GameAction.BankLeft] = [Key.Q];
        bindings.Keys[GameAction.BankRight] = [Key.E];
        bindings.Keys[GameAction.Pause] = [Key.P, Key.Enter];

        bindings.Buttons[GameAction.Fire] = [ButtonName.A];
        bindings.Buttons[GameAction.Bomb] = [ButtonName.B];
        bindings.Buttons[GameAction.BankLeft] = [ButtonName.LeftBumper];
        bindings.Buttons[GameAction.BankRight] = [ButtonName.RightBumper];
        bindings.Buttons[GameAction.Pause] = [ButtonName.Start];

        bindings.Triggers[GameAction.Boost] = [GamepadTrigger.Right];
        bindings.Triggers[GameAction.Brake] = [GamepadTrigger.Left];

        return bindings;
    }
}
