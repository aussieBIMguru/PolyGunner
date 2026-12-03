using System.Numerics;
using PolyGunner.Engine.Input;
using PolyGunner.Engine.Rendering;
using Silk.NET.OpenGL;

namespace PolyGunner.Engine.Core;

/// <summary>
/// A self-contained game state (test level, star map, title screen...).
/// The host calls <see cref="Load"/> once, <see cref="Update"/> at a fixed rate,
/// <see cref="Render"/> whenever the retro scene clock says to redraw, and
/// <see cref="RenderHud"/> every presented frame.
/// </summary>
public interface IScene : IDisposable
{
    /// <summary>Colour the low-res scene target is cleared to (usually the sky).</summary>
    Vector3 ClearColour { get; }

    /// <summary>Creates GPU resources. Called once with a current GL context.</summary>
    void Load(GL gl);

    /// <summary>Advances the simulation by one fixed step.</summary>
    /// <param name="deltaSeconds">Fixed step length in seconds.</param>
    /// <param name="input">
    /// Input, already <see cref="InputState.Step"/>ped for this step. Use <see cref="InputState.WasPressed"/>
    /// for gameplay one-shots and <see cref="InputState.ConsumePress"/> for debug keys.
    /// </param>
    void Update(float deltaSeconds, InputState input);

    /// <summary>Draws the 3D scene into the bound low-res target.</summary>
    void Render(RenderContext context);

    /// <summary>Queues HUD shapes. Called every presented frame at full frame rate.</summary>
    void RenderHud(HudRenderer hud);
}
