# PolyGunner

![PolyGunner title screen](docs/images/title.png)

**PolyGunner is a retro polygon rail shooter, and the full level and campaign editor it was built with.**

Play the 17-mission default campaign: chunky flat-shaded polygons, a deliberately wobbly low-resolution render, a squad
of wingmates on the radio, a branching galaxy map and a boss at the end of every rail. Then open the editor and make
your own. Every level, boss, briefing, wingmate, planet and route in the default campaign was made with the same
editor you get, and your campaign can be shared as a single file or exported as a stand-alone game with its own exe.

| | |
|---|---|
| ![Arborea](docs/images/arborea.png) | ![Neon Rain](docs/images/neon-rain.png) |
| ![The Magma Crab](docs/images/boss-magma-crab.png) | ![The Robo Warrior](docs/images/boss-robo-warrior.png) |
| ![The galaxy map](docs/images/galaxy-map.png) | ![Ignus](docs/images/ignus.png) |

## Not just a game: a campaign editor

![The level editor](docs/images/editor-level.png)

PolyGunner opens in its **editor**. Without writing any code you can:

- **Build levels** along a rail: shape the flight path, then place dozens of kinds of enemies, turrets, gates,
  shutters, mines and props on a timeline. You can also scatter whole zones of rocks, trees or towers procedurally.
- **Dress each world**: planet, space or nebula; sky gradients, ground patterns, night, rain, snow, ash, fog, clouds and
  backdrops, starting from presets.
- **Pick a boss** for each level (training bots, crabs, robo warriors, spiders, tanks, battlecruisers, hydras and
  more), name its pilot and write their taunts.
- **Write briefings and radio chatter**: a portrait and lines for each speaker, with a live preview.
- **Lay out the galaxy map**: planets, asteroid belts, armadas and nebulae, joined by one-way routes that branch.
- **Pick the squad**: the lead pilot, three wingmates, the ship class, lives and bombs. All the radio chatter follows
  whoever you choose.
- **Play-test instantly**: F5 flies the level from the cursor with your unsaved changes; Esc puts you back where you were.
- **Validate**: the editor lists every problem (an unreachable level, a line too long for its box and so on) and takes you to it.

When it's ready:

- **Save** it as a campaign folder of plain JSON (easy to keep in version control).
- **Share** it as one `.pgcampaign` file. Anyone with PolyGunner double-clicks it to open it in their editor, or
  right-clicks it and chooses **Play**.
- **Export** it as a stand-alone game: a folder with your game's own exe (named after your title) that starts at the
  title screen with the editor switched off. Zip it up and hand it to players; they don't need PolyGunner, .NET or
  anything else.

**[Read the editor guide](docs/EDITOR_GUIDE.md)** for a walkthrough of making, saving, sharing and exporting a campaign.

| | |
|---|---|
| ![The galaxy map editor](docs/images/editor-galaxy.png) | ![The briefing editor](docs/images/editor-briefing.png) |

## Install

Download `PolyGunner-Setup-1.0.0.exe` and run it. It installs for your user only, so no administrator rights are
needed, and it includes everything the game needs.

- **PolyGunner** (Start menu) plays the default campaign.
- **PolyGunner Editor** (Start menu) opens the editor.
- `.pgcampaign` files open in the editor (an option in setup, on by default).

Your own campaigns live in `Documents\PolyGunner\Campaigns`. The first time you open the editor it puts an editable copy
of the default campaign there, and shared campaigns you import land there too. Uninstalling or upgrading never touches
that folder.

Requires Windows 10 or 11 (64-bit) and a graphics card with OpenGL 3.3. A keyboard or an XInput gamepad works.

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

On the galaxy map, Left and Right choose a route and Fire flies it. In a briefing, Fire moves the text on.

Tips:

- The boost meter only works from full.
- A barrel roll deflects enemy shots.
- When a chaser sits on your tail, brake to make it overshoot, or boost twice to lose it.
- The boss bar flashes orange when the boss can be hurt.
- Shoot a lock to open its gate or hangar door.
- Flashing ground tanks drop smart bombs.
- A wingmate who's shot down sits out the next mission.

## Inspirations and acknowledgements

PolyGunner is a love letter to the early-1990s polygon rail shooters, above all **Starwing** (released as *Star Fox*
in North America; Nintendo and Argonaut Software, 1993) and its sequel **Lylat Wars** (*Star Fox 64*, 1997). From them
it takes its shape of game:

- a ship seen from behind, flying a rail through a hostile world;
- a squad of talking-animal wingmates who need rescuing;
- a branching galaxy map;
- barrel rolls, charged shots and smart bombs;
- all-range dogfights;
- a big, readable boss at the end of every level.

Its look comes from the same era: flat-shaded geometry at a low resolution, with a few deliberate imperfections of that
hardware (vertex wobble, banded lighting and a reduced colour depth) simulated on a modern GPU.

PolyGunner is an independent, non-commercial project. It isn't affiliated with, endorsed by or connected to Nintendo,
Argonaut or anyone else; *Starwing*, *Star Fox* and *Lylat Wars* are trademarks of their owners and are named here only
to acknowledge an influence. PolyGunner contains none of those games' code, graphics, sound, music, levels, characters,
names or story:

- Its pilots, enemies, bosses, worlds and plot are its own.
- Every model is built in code from simple shapes.
- Every portrait is drawn pixel by pixel in code.
- Every sound, voice and piece of music is synthesised in code.

The aim is to capture how those games *felt* to play, not to copy what they were.

The open-source components PolyGunner is built on are listed, with their licences, in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Build from source

Requirements:

- Visual Studio 2022 17.14 or later (or 2026) with the .NET 10 SDK;
- a GPU with OpenGL 3.3.

To run it:

1. Open `PolyGunner.sln`.
2. Set **PolyGunner** as the startup project and pick a launch profile: **Editor**, **Play Default** or **Test Range**.
3. Press F5.

From the command line: `dotnet run --project src/PolyGunner [-- args]`. To run the tests: `dotnet test`.

In a development checkout the editor saves straight into the repo's `campaigns/` folder.

| Arguments | Launches |
|---|---|
| *(none)* | The editor, on the last campaign you opened, or the default campaign |
| `<file.pgcampaign>` | Imports a shared campaign and opens it in the editor |
| `--play [folder or file.pgcampaign]` | A campaign from the title screen (the default campaign if none is given) |
| `--level <folder> <levelId> [--at d]` | One level on a loop, optionally from rail distance `d` |
| `--launch [folder]` | A campaign straight from the hangar scramble into the first mission |
| `--export <campaign> <output> [title]` | Exports a play-only game without opening the editor |
| `--write-default-campaign <folder>` | Regenerates the shipped campaign from code |

If startup fails, the error goes to `crash.log` next to the exe, or to `%LocalAppData%\PolyGunner` if that folder
can't be written to.

### Making a release

Double-click `publish.bat`, or run `powershell -ExecutionPolicy Bypass -File build\publish.ps1`. It:

1. runs the tests;
2. publishes a self-contained win-x64 build to `artifacts\app\`;
3. compiles `installer\PolyGunner.iss` with [Inno Setup 6](https://jrsoftware.org/isinfo.php) into
   `artifacts\PolyGunner-Setup-<version>.exe`, with a SHA-256 file beside it.

The version comes from `Directory.Build.props`. The icon and the installer artwork are drawn by
`tools\icon\make-icon.ps1` and `tools\icon\make-installer-art.ps1`.

### Debug keys (development builds only; an exported game has none)

| Key | Effect |
|---|---|
| F1 / F2 / F3 / F4 / F5 / F6 | Resolution / scene refresh rate / vertex snap / light bands / 15-bit colour / wireframe |
| F7 / F8 / F9 | God mode / cycle laser tier / enemy spawns on or off |
| F10 / F11 / F12 | Trigger a crew event / crash / music on or off |
| End | Clear the level now (on a boss level: skip to the victory outro) |
| Backspace | Restart the level |
| Esc | Quit (or back to the editor from a play-test) |

### Layout

```
src/
  PolyGunner/          exe: window, main loop, launch modes, ImGui host, the editor (Editor/)
  PolyGunner.Engine/   retro render target, flat + HUD renderers, FBOs, mesh builder, shaders, input, collision, audio
  PolyGunner.Game/     data (campaign JSON, packages, validator, exporter), editing, flow, galaxy, briefing, flight,
                       combat, enemies, crew, world, meshes, HUD, scenes
tests/
  PolyGunner.Tests/    xUnit tests for everything pure
campaigns/
  Default/             the shipped campaign (JSON)
installer/             Inno Setup script and wizard artwork
build/                 the release script
tools/                 icon and voice generators
docs/                  editor guide, design briefs, handover notes, images
licenses/              licence texts of the third-party components
```

Design notes: [`docs/BRIEF.md`](docs/BRIEF.md) (the game), [`docs/EDITOR_BRIEF.md`](docs/EDITOR_BRIEF.md) (the
editor), [`docs/HANDOVER.md`](docs/HANDOVER.md) (status and code map) and [`docs/DECISIONS.md`](docs/DECISIONS.md)
(judgement calls).

## Licence

PolyGunner is released under the [MIT License](LICENSE): use it, change it, share it and sell what you make with it,
as long as the copyright notice comes along. Campaigns you make in the editor are yours, under any licence you like.
Third-party components keep their own licences; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
