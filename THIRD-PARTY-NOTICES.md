# Third-party notices

PolyGunner is © 2026 Gavin Nicholls and released under the MIT License (see `LICENSE`). It's built on the open-source
components below. The full licence text of each is in the `licenses/` folder beside the game (and in the repository).
Every game exported with PolyGunner's editor carries this file and that folder too.

## Shipped with the game

| Component | What it does here | Licence | Licence text |
| --- | --- | --- | --- |
| [.NET runtime](https://github.com/dotnet/runtime) | Runs the game (the installer includes it, so no separate install is needed) | MIT | `licenses/dotnet-runtime-LICENSE.txt`, plus its own notices in `licenses/dotnet-runtime-THIRD-PARTY-NOTICES.txt` |
| [Silk.NET](https://github.com/dotnet/Silk.NET) 2.22 | Window, input, and the OpenGL and OpenAL bindings | MIT | `licenses/Silk.NET-LICENSE.txt` |
| [GLFW](https://www.glfw.org/) 3.4 (`glfw3.dll`) | Window and input, under Silk.NET | zlib/libpng | `licenses/GLFW-LICENSE.txt` |
| [Dear ImGui](https://github.com/ocornut/imgui) | The editor's interface | MIT | `licenses/DearImGui-LICENSE.txt` |
| [cimgui](https://github.com/cimgui/cimgui) (`cimgui.dll`) | The C interface to Dear ImGui | MIT | `licenses/cimgui-LICENSE.txt` |
| [ImGui.NET](https://github.com/ImGuiNET/ImGui.NET) 1.90 | The .NET bindings to Dear ImGui | MIT | `licenses/ImGui.NET-LICENSE.txt` |
| [OpenAL Soft](https://openal-soft.org/) 1.23.1 (`soft_oal.dll`) | Sound output | GNU LGPL (Library GPL v2 or later) | `licenses/OpenAL-Soft-COPYING.txt` |

**OpenAL Soft** is used unmodified, as a separate library (`soft_oal.dll`) that the game loads at run time. You're free
to replace it with another build of OpenAL Soft. Its source code is at <https://github.com/kcat/openal-soft> (release
1.23.1).

## Used to make the game, not shipped

| Tool | Used for | Licence |
| --- | --- | --- |
| [eSpeak NG](https://github.com/espeak-ng/espeak-ng) | The source speech for the five ship-computer voice clips, which `tools/voicegen` then turns into the robot voice. eSpeak NG itself isn't part of the game; its licence covers the program, not the speech it produces. | GPL-3.0 |
| [Inno Setup](https://jrsoftware.org/isinfo.php) | Building the Windows installer | Inno Setup licence |
| [xUnit](https://xunit.net/) | The test suite | Apache-2.0 |

## Everything else is PolyGunner's own

All of the following were written for PolyGunner and are covered by its MIT licence:

- the 3D models (built in code from boxes and polygons);
- the pixel font and the character portraits;
- the music (sequenced and synthesised in code);
- the sound effects and character voices (synthesised in code);
- the icon;
- the levels and the default campaign.

PolyGunner contains no code, art, audio, characters or names from any other game.
