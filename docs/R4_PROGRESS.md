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

## P2 Level flow + tail chasers: next
