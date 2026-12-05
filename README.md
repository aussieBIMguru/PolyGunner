# PolyGunner

A behind-the-ship polygonal rail shooter with a deliberately janky Super FX-style render pipeline, and a built-in game maker:
build levels, a galaxy map and briefings in the editor, then export a stand-alone game. C# / .NET 10 on Silk.NET, OpenGL 3.3
and OpenAL, with an ImGui editor.

Design: [`docs/BRIEF.md`](docs/BRIEF.md) (the game) and [`docs/EDITOR_BRIEF.md`](docs/EDITOR_BRIEF.md) (the editor).
Status and code map: [`docs/HANDOVER.md`](docs/HANDOVER.md). Judgement calls: [`docs/DECISIONS.md`](docs/DECISIONS.md).

## Build and run

Requirements: Visual Studio 2022 17.14+ or 2026 with the .NET 10 SDK, and a GPU with OpenGL 3.3.

1. Open `PolyGunner.sln`.
2. Set **PolyGunner** as the startup project and pick a launch profile: **Editor**, **Play Default** or **Test Range**.
3. F5.

Command line: `dotnet run --project src/PolyGunner [-- args]`. Tests: `dotnet test`.

| Arguments | Launches |
|---|---|
| *(none)* | The editor, on the last campaign you opened or `campaigns/Default` |
| `--play [folder]` | A campaign from the title screen |
| `--level <folder> <levelId> [--at d]` | One level on a loop, optionally from rail distance `d` |
| `--launch [folder]` | A campaign run straight from the hangar scramble into the first mission |
| `--export <campaign> <output> [title]` | Export a play-only game without opening the editor |
| `--write-default-campaign <folder>` | Regenerate the shipped campaign from code |

Campaign folders are looked up under `campaigns/` when they aren't a path. If startup fails, the error is written to
`crash.log` next to the executable.

## Editor quick start

1. Run with no arguments. The left panel lists the campaign: **Squad and ship**, **Galaxy map** and the levels.
2. Pick a level. Scroll the wheel to move along the rail, Ctrl+wheel to zoom, and click the ruler to move the cursor.
3. Pick an enemy or prop in the **Palette**, then click in the view to place it (snapped to 10 units; hold Alt for free).
   Drag items to move them; edit the selection in the **Inspector**.
4. Shape the rail in the plan inset (top right): drag points, double-click the line to add one, Del to remove it.
5. The Inspector's **Environment** tab sets the sky, ground and backdrop (start from a preset); the **Briefing** tab writes
   the pre-level briefing (Preview plays it).
6. **F5** play-tests from the cursor (Shift+F5 from the start); Esc comes back. **Play → Play campaign** runs it all.
7. On **Galaxy map**, add planets, belts, armadas and nebulae, put a node on each level, and link the routes.
8. **Squad and ship** picks the lead pilot, three wingmates, the ship class, lives and bombs.
9. The **Validation** panel lists problems; click one to jump to it. Ctrl+S saves (File → Save As for a new folder).
10. **File → Export Game...** writes a play-only copy (title and folder; errors block it). Send the folder to players:
    they need the .NET 10 runtime.

Ctrl+Z / Ctrl+Y undo and redo, Ctrl+D duplicates, Del deletes. The full table is in the handover.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Move | WASD / arrows | Left stick / D-pad |
| Fire (hold to charge) | Space / J | A |
| Smart bomb | K / X | B |
| Boost (hold) | Left Shift / L | Right trigger |
| Brake (hold) | Left Ctrl / ; | Left trigger |
| Bank left / right (double-tap: barrel roll) | Q / E | LB / RB |
| Start (pause; skip a briefing) | P / Enter | Start |

On the galaxy map, Left / Right choose a route and Fire flies it. In a briefing, Fire moves the text on.

The boost meter only works from full. A barrel roll deflects enemy shots. When a chaser sits on your tail, **brake** to make
it overshoot, or boost twice to lose it.

Rail levels end in a boss fight, each with its own theme: the Training Bot (shoot its core when it turns round; brake to let it pass when it gets behind you), the Pirate Station (shoot the generators and the hangar while they're open, then the exposed core), the Asteroid Harvester (weave through the rocks it spits, then shoot an arm while they flash), the Battlecruiser (a deck run, a trench run to its core, then escape) the Robo Warrior (dodge the katana slash lines, then shoot the glowing visor), the Ultra Tank (shoot each cone's core while it's raised, and the launcher under it), the Astro Spider (shoot the legs off one side to bring it down, then hit the core) and the Hydra (dodge the lunging heads and go over or under the tail; hit the weak point on its back when it runs). The boss bar flashes orange when the boss can be hurt.

Some levels are dark or stormy (rain, snow, ash). Shoot the lock to open a gate or hangar door; a shutter slides 75% toward
its arrow as you near it, and a shot flips the arrow. Flashing tanks on the ground drop smart bombs. Fang
Ambush is a free-flight 4-on-4 dogfight: it's won when all four of Kragg's aces are down. A wingmate shot down sits out
the next mission.

### Debug keys (dev builds only; an exported game has none)

| Key | Effect |
|---|---|
| F1 / F2 / F3 / F4 / F5 / F6 | Resolution / scene refresh rate / vertex snap / light bands / 15-bit colour / wireframe |
| F7 / F8 / F9 | God mode / cycle laser tier / enemy spawns on or off |
| F10 / F11 / F12 | Trigger a crew event / crash / music on or off |
| End | Clear the level now (on a boss level: skip to the victory outro) |
| Backspace | Restart the level |
| Esc | Quit (or back to the editor from a play-test) |

## Layout

```
src/
  PolyGunner/          exe: window, main loop, launch modes, ImGui host, the editor (Editor/)
  PolyGunner.Engine/   retro render target, flat + HUD renderers, FBOs, mesh builder, shaders, input, collision, audio
  PolyGunner.Game/     data (campaign JSON, validator, exporter), editing, flow, galaxy, briefing, flight, combat,
                       enemies, crew, world, meshes, HUD, scenes
tests/
  PolyGunner.Tests/    xUnit tests for everything pure
campaigns/
  Default/             the shipped campaign (JSON)
docs/
```

## Licence

MIT (see `LICENSE`). Dependencies: Silk.NET (MIT), ImGui.NET (MIT), xUnit (Apache 2.0, tests only).
