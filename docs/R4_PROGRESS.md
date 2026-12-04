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

## P3 Editor + environments: next
