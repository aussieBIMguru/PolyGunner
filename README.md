# PolyGunner

A Starwing-inspired, behind-the-ship polygonal rail shooter, built in C# / .NET 10 on Silk.NET + OpenGL 3.3, with a deliberately janky Super FX-style render pipeline.

See [`docs/BRIEF.md`](docs/BRIEF.md) for the full design brief and milestones.

## Status

- **M0: Skeleton** ✔ Window, fixed-timestep loop, low-res upscale, flat-shaded fighter.
- **M1: Flight** ✔ ~5 minute weaving rail, screen-box movement with banking, boost/brake meter, barrel roll,
  chase camera, towers/blocks/arches with pop-in and collision, shield + knockback, HUD gauges.

## Build & run

Requirements: Visual Studio 2022 17.14+ or 2026 with the .NET 10 SDK, and a GPU with OpenGL 3.3.

1. Open `PolyGunner.sln`.
2. Set **PolyGunner** as the startup project.
3. F5.

Command line: `dotnet run --project src/PolyGunner`. Tests: `dotnet test`.

If startup fails, the error is written to `crash.log` next to the executable.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Move | WASD / arrows | Left stick / D-pad |
| Boost (hold) | Left Shift / L | Right trigger |
| Brake (hold) | Left Ctrl / ; | Left trigger |
| Bank left / right (hold; double-tap = barrel roll) | Q / E | LB / RB |
| Fire *(M2)* | Space / J | A |
| Smart bomb *(M3)* | K / X | B |

The boost meter only works from full: let go or run it dry and it must refill completely.
Barrel rolls open a shot-deflect window (shown by cyan brackets) that matters once enemies shoot back in M2.

### Debug keys

| Key | Effect |
|---|---|
| F1 | Cycle resolution (SNES 256x224, 320x240, native) |
| F2 | Cycle 3D scene refresh (15 / 20 / 30 / 60 Hz) |
| F3 | Vertex snapping on/off |
| F4 | Cycle light bands (smooth / 3 / 4 / 8) |
| F5 | 15-bit colour on/off |
| F6 | Wireframe on/off |
| F7 | God mode (yellow square, top left) |
| Backspace | Restart the course |
| Esc | Quit |

The window title shows the active settings, frame rate, scene redraw rate and triangle count.

### HUD

Bottom left: shield (red pips above it count crashes). Bottom right: boost meter.
Top: course progress with markers where the midway and pre-boss rings will go.

## Layout

```
src/
  PolyGunner/          exe: window, main loop, debug keys
  PolyGunner.Engine/   retro render target, flat + HUD renderers, mesh builder, shaders, input actions, collision, timing
  PolyGunner.Game/     flight (rail, ship, camera), world (props), HUD, meshes, scenes
tests/
  PolyGunner.Tests/    xUnit tests for timing, meshes, letterboxing, collision, flight logic, rail, props
docs/
  BRIEF.md
```

## Licence

MIT (see `LICENSE`). Dependencies: Silk.NET (MIT), xUnit (Apache 2.0, tests only).
