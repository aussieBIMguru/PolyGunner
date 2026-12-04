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

## P4 Pilots and ships: done
- `Crew/Pilots.cs` (was CrewMember.cs): `PilotId` (record struct, 8 built-ins), `PilotProfile` (name, species, personality,
  voice, typing speed, pitch range, livery, portrait, marker colour), `Roster` (All, Profile, TryParse), `SquadSetup`
  (lead, 3 wingmates, ship class; `From(CampaignSettings)` repairs bad files).
- New pilots Sable, Rook, Brock, Rivet: portraits, liveries, garble voices (`Sfx.VoiceSable` etc.).
- `CrewLines`: every cue for every pilot, as lead and as wingmate, at least two variants each; `{lead}` token.
- Squadron takes the squad (lead does Intro/FormUp/Respawned); LevelScene builds the squad from `RunState.Settings`
  (ship class mesh and tuning, lead livery, wingmate liveries).
- `ShipMeshes.Corsair` (forward-swept wings, twin booms, canted fins, raised black canopy; red/white with pilot fin accent),
  `ShipMeshes.ForClass`, `Flight/ShipClasses` (per-class FlightTuning/WeaponTuning).
- Validator: intro `who` ignored; out-of-squad crew/assist pilots are warnings; briefing speaker "Lead".
- Editor: "Squad and ship" page (`SquadPanel`): class, lead, 3 wingmate slots with clash highlighting, lives, bombs,
  turning ship preview and portraits.
- 286 tests pass. Smoke: squad page, Corsair + Sable lead preview, play-test with Sable's roll call in a Corsair.
- Known: HUD life icons are still the Interceptor silhouette.

## P5 Galaxy map: done
- `Meshes/GalaxyMeshes` (belt rocks, capital-ship armada, Bayer-dithered nebula, `Extent`), `Galaxy/GalaxyRenderer`
  (3-shell twinkling starfield, spinning planets with rings/atmosphere/moons, turning belts, bobbing armadas),
  `Galaxy/GalaxyLayout` (anchors, icon positions, bounds, link/node states, route arc), `Galaxy/RouteChooser`.
- `Scenes/GalaxyMapScene`: three-quarter swaying camera, HUD icons and dotted routes in four states, names, lead's ship
  hovering and flying the route. GameFlow uses it (AfterMap → briefing or campaign complete). `RunState.Travelled`.
- Debug: End in a level clears it (all F keys taken). Smoke script: arrows/End/Home now sent as extended keys; `drag:` step.
- `Editing/GalaxyEditing` (add/delete body, add/delete node, link/unlink, node on/off body, unique ids).
- Editor "Galaxy map" page: `GalaxyView` (orbit camera, select, XZ drag / Alt-Y drag, link tool, right-click unlink,
  START marker, names), Inspector for nodes (level incl. "New level...", body, offset, start, routes) and every body kind
  (planet incl. radius and moons), Palette with add/delete/link/frame. Validation galaxy issues jump to the node.
- Default galaxy: Thule moved clear of Cinder Reach; Ironhold rocks larger.
- 302 tests. Smoke: map at start, End-clear, route switch, flight, galaxy editor drag + undo.

## P6 Briefings: done
- `Crew/Commanders.cs` (`BriefingSpeaker`, Hale and Kragg, `Resolve` for commanders, "Lead" and pilots), 32×32 portraits
  `Portraits.Hale` and `Kragg`, voices `Sfx.VoiceHale` and `VoiceKragg`. `Portrait.Width/Height`, `CommanderSize`.
- `Briefing/BriefingPlayer.cs` (pure), `Scenes/BriefingScene.cs` (starfield, the body growing via
  `GalaxyRenderer.DrawBodies(world)`, typed level and planet names, speaker panel with static, text window, prompts).
- GameFlow: map → `BriefingScene` → level; `GameFlow.ForBriefing` for the editor preview.
- Editor: Inspector "Briefing" tab (`BriefingPanel`): speaker combo, multiline text with count (red past 90), hold,
  up/down/delete, add, zoom time, planet name override, Preview.
- 310 tests. Smoke: runtime briefing (Hale portrait, planet zoom, typed lines, Fire advances), editor tab and preview round trip.

## P7 Export: done
- `Data/GameExporter.cs` (validate, copy build minus pdb/xml/dev files/campaigns, save campaign to `campaign/`, write
  `game.json`; refuses non-empty non-export folders and folders inside the build; `ReadManifest`, `IsSkipped`).
- Editor: File → Export Game... modal (`EditorScene.Export.cs`): title, folder, problems list, Open folder.
- Program: `game.json` with the editor off → play-only campaign from the title, window and title screen use the game's
  title, no debug keys (`PolyGunnerApp.GameTitle`, `GameFlow.ReleaseMode`/`GameTitle`, `LevelSessionOptions.DebugKeys`).
  `--export <campaign> <output> [title]` tooling.
- 316 tests. Smoke: exported the default campaign to the scratchpad, launched the exported exe: "STAR RUN" title → map →
  briefing → level; End ignored. Editor modal opens with defaults.

## P8 Docs: done
- HANDOVER: R4 status table, launch modes, keys and editor shortcuts, code map, things to tune, known issues, screenshot
  list (`docs/screenshots/r4/`), queue. README: launch modes, editor quick start, controls, debug keys, layout.

## Music (queued after P8): done
- `Audio/MusicTracks`: `MusicTrack` data (chords, lead, Bass/Drum styles, arp, pad, lead duty) and one builder; tracks
  Strike Wing `action` (unchanged), Furnace `inferno`, Drift `nebula`, Siege `siege`, Starlanes `map`. `Find`, `IsKnown`,
  `Preset`.
- `AudioPlayer.SetLoopSound`; `SoundBoard.SelectTrack` (lazy render, switch, restart/fade), `UpdateCalmMusic`,
  `StartMusic(trackId)`. LevelScene plays `environment.music`; GameFlow plays `galaxy.music` on the map and briefings.
- `GalaxyFile.Music`; validator warnings for unknown ids; `ApplyPreset` keeps the music; default campaign has a track per world.
- Editor `MusicPicker` (dropdown + Play/Stop audition): Environment tab Music, Galaxy palette Map music.
- 336 tests. Smoke: both pickers, audition and dropdown, campaign flow through map → briefing → level → map.
