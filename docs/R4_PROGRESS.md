# Round 4 progress log

Working notes for the unattended round, so work survives context compaction. Newest at the bottom of each phase.

Git: `C:\Users\Gavin\AppData\Local\GitHubDesktop\app-3.7.1\resources\app\git\cmd\git.exe` (branch `develop`, never push).

## P0 Baseline: done
- 0 warnings, 157/157 tests, commit `Baseline before R4`.

## P1 Data model: done
- `PolyGunner.Game/Data/`: DataTypes (Vec2/Vec3, HexColour, Result), LevelFile, EnvironmentData + EnvironmentPresets,
  CampaignFile (+ galaxy, bodies, Campaign aggregate), CampaignJson (source-gen context, GameManifest, EditorPreferences),
  CampaignStore (+ Migrations, LoadError), CampaignValidator, LevelBuilder (LevelFile → LevelRuntime), LevelEditing
  (editor data API), DefaultCampaign (code builders → campaign), CampaignLocator.
- `campaigns/Default/` written via `PolyGunner --write-default-campaign campaigns\Default` (regenerate after changing DefaultCampaign).
- TestRangeScene takes a LevelFile; space levels: no ground draw/collision, CrashMaxSeconds 1.5, CombatWorld.HasGround.
- New PropKind Post, Gate (TerrainMeshes.GateBoxes). PropField.Scatter generalised.
- Smoke script: scratchpad `smoke.ps1` (-Arguments, -Steps wait/key/hold/click/move/shot, -TitlePrefix). Shots in scratchpad\shots.
- 212 tests pass.

## P2 Level flow + tail chasers: done
- Tail chasers: `Enemies/TailBehaviour.cs` (pure state machine Approach → Tailing → Overshot → VeerOff/Reacquire → Disengage),
  Chaser uses it; a hit makes it veer off. Bandit gets `VeersWhenHit` (rescue pursuers).
- `Flow/RunState.cs` (lives, bombs, laser, wingmate health, map position, LevelResult/bonus),
  `Flow/LevelProgress.cs` (rings, goal, boss zones), `Flow/GameFlow.cs` (scene manager with ScreenWipe:
  Title → Map stub → Briefing stub → Level → Level clear → Map; Game over → Title; Campaign complete → Title;
  `ForLevel` replays one level).
- `Scenes/TestRangeScene.cs` renamed `LevelScene.cs`: LevelSessionOptions (Run, StartDistance, Playtest, shared Sounds),
  Outcome/IsFinished/Result, checkpoint rings (midway blue, pre-boss red) and a chequered goal gate, lives
  (HUD ship icons), respawn at the last checkpoint with wingmate health as it was there, kills and hits kept,
  shield top-up + `Sfx.RingPass`, boss-zone banner + `Sfx.BossWarning` siren (x3), game over after 2.5 s of wreck.
- `Scenes/MenuScreen.cs`: generic text/menu page used by all stand-in screens. PixelFont gained `<` `>`.
- Scripted assists from `placements.assists` (`CrewEventCue.Anyone`, lapse after 300 units with nothing to shoot).
- Launch: no args = play default campaign (editor from P3), `--play [folder]`, `--level <folder> <id> [--at d]`.
  `Properties/launchSettings.json`: Editor, Play Default, Test Range.
- 233 tests pass. Smoke: title, map, briefing, level, checkpoint banner, ring, boss warning, goal, level clear, lives, game over.

## P3 Editor + environments: done
- Environment runtime: `World/EnvironmentRenderer` (sky dome, backdrop sun/moon/planet/nebula, patterned ground patch,
  clouds, parallax stars with boost streaks, banded distance fade in the flat shader). Meshes in `Meshes/GroundMeshes`,
  `SkyMeshes`, `PlanetMeshes` (the last is reused by the galaxy map in P5).
- Pure editing layer `PolyGunner.Game/Editing/`: `Placements` (typed refs to every placeable item), `EditorDocument`
  (snapshot undo/redo with gesture coalescing, dirty flag, selection, commands, level add/duplicate/delete, save),
  `StraightView` (oblique straightened-rail projection, rulers, mm:ss).
- Engine: `RenderTexture` (FBO), `IGuiScene`. The app hosts Silk's ImGuiController when the scene is an IGuiScene.
- Editor `src/PolyGunner/Editor/`: `EditorScene` (menus, fixed layout, shortcuts, unsaved-changes / Save As / Open / New level
  modals, validation with click-to-jump, status bar, F5 / Shift+F5 / campaign play-test), `LevelViewport` (3D straight view
  into an FBO, box tunnel, markers, rulers, cursor, pick / box select / drag / palette placement with a 10-unit snap (Alt: free),
  overview strip, plan inset with control-point editing, front inset for X/Y, pilot's-eye preview), `InspectorPanel`
  (per-kind fields, multi-select, Level tab, Environment tab with presets), `Widgets` (undoable ImGui fields), `EditorMeshes`,
  `EditorPreferencesStore`.
- No args opens the editor.
- 280 tests pass. Smoke: editor shell, overview navigation, palette placement, F5 play-test and Esc back, Ctrl+Z / Ctrl+Y,
  space level Environment tab, pilot's-eye preview.

## Queued after P8 (Gavin, mid-round)
- About 4 more music tracks.
- A music selector on the world (galaxy map) screen and on the level itself (the level's `environment.music` already exists in
  the Environment tab as free text; make it a dropdown of the tracks).

## P4 Pilots and ships: next
