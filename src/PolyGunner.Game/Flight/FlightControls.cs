using System.Numerics;
using PolyGunner.Engine.Input;

namespace PolyGunner.Game.Flight;

/// <summary>
/// One simulation step's worth of flight input as plain data, so the ship logic can be unit tested
/// without a window or devices.
/// </summary>
public readonly record struct FlightControls(
    Vector2 Move,
    bool Boost,
    bool Brake,
    bool BankLeftHeld,
    bool BankRightHeld,
    bool BankLeftPressed,
    bool BankRightPressed)
{
    /// <summary>No input.</summary>
    public static FlightControls None => default;

    /// <summary>Reads flight controls from the live input state (after <see cref="InputState.Step"/>).</summary>
    public static FlightControls From(InputState input) => new(
        input.Move,
        input.IsHeld(GameAction.Boost),
        input.IsHeld(GameAction.Brake),
        input.IsHeld(GameAction.BankLeft),
        input.IsHeld(GameAction.BankRight),
        input.WasPressed(GameAction.BankLeft),
        input.WasPressed(GameAction.BankRight));
}
