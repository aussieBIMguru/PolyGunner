# PolyGunner: Round 4 brief, the Game Maker

*4 Dec 2026 · Owner: Gavin Nicholls · For: Claude Code, running unattended on Gavin's PC*

PolyGunner turns from a single test level into a **game maker**: a level editor, a galaxy map that links levels, briefing screens, a choice of pilots and ships, a save/load format, and export as a standalone game. Read `docs/HANDOVER.md` (how we work, code map, patterns) and `docs/BRIEF.md` (game design) first. This brief wins where they disagree. Branching paths and a story campaign are now **in scope** (BRIEF §13).

---

## 0. Working rules for this round

Gavin is **away for the whole round**. Get as far through the phases as you can, in order.

- **Don't stop to ask.** Every decision has a default below. If something new comes up, pick the option that's simplest to change later, note it in `docs/DECISIONS.md` (date, question, choice, why), and carry on.
- **Smoke runs are pre-approved** for this round (Gavin is away, so focus stealing doesn't matter). Launch the game or editor, send keys, take screenshots, and look at them to check UI and layout.
- **Each phase ends green:** `dotnet build` with 0 warnings, all tests passing, and a smoke run of anything visual. Never end a phase with a broken build. If a feature fights you for too long, stub it behind a clear `TODO(R4)`, note it in the handover, and move on.
- **Commit locally at the end of each phase** if git can be found (try `git`, then `C:\Program Files\Git\cmd\git.exe`). First do one baseline commit of the current uncommitted M0–R3 work, message `Baseline before R4`. Never push.
- Keep the existing patterns: pure, testable sim; rail-distance-keyed content; rail-space combat; `SoundQueue`; the 20 Hz scene and 60 Hz HUD split; Gavin's code style (XML docs, nullable, explicit types, no exceptions escaping user-facing paths). Use the Edit tool, never PowerShell `Set-Content`.
- New packages must be MIT, BSD or similarly permissive, and go into `Directory.Packages.props`.
- **No third-party IP.** All characters, ships, names and lines are the originals in §6. Don't add names or likenesses from existing franchises, even as placeholders or in comments.

## 1. Decisions (settled with Gavin)

| Topic | Decision |
|---|---|
| Editor technology | **In-engine, Dear ImGui** through `ImGui.NET` + `Silk.NET.OpenGL.Extensions.ImGui` (2.22.0, matching Silk). Same exe and renderer. |
| Save format | **A folder of JSON files** per campaign (§2), using `System.Text.Json` with source generation, camelCase, enums as strings, indented. |
| Export | **Copy the built game plus the campaign** to an output folder that boots straight to the title with the editor disabled. No SDK needed (§9). |
| Cast | **Original characters** (§6). Lizzie, Pedro and Maive keep their names and personalities. |
| Level editor view | **Isometric side view of the straightened rail**, scrolled along the level's length (§4). |
| Run state | Lives, lost wingmates, laser tier and bombs **carry across levels** within a run. A cleared level can't be replayed in that run. |
| Launch modes | One exe. `PolyGunner.exe` with no arguments opens the **editor** on the last campaign, or on `campaigns/Default` if there isn't one. `--play <folder>` plays a campaign. `--level <folder> <levelId> [--at <distance>]` play-tests one level. Add `launchSettings.json` profiles for "Editor", "Play Default" and "Test Range". |

## 2. Campaign data model and schema

```
campaigns/<CampaignId>/
  campaign.json        schemaVersion, id, title, settings, startNodeId
  galaxy.json          bodies[], nodes[], links[]
  levels/<levelId>.json
```

Put the model in a new folder, `PolyGunner.Game/Data/`, as plain records that the editor and runtime share:

- **CampaignFile:** `schemaVersion` (int, starts at 1), `id`, `title`, `settings` { `shipClass` (`Interceptor` | `Corsair`), `leadPilot` (PilotId), `wingmates` [3 PilotIds, all distinct and none equal to the lead], `startingLives` (default 3), `startingBombs` (default 3) }, `startNodeId`.
- **GalaxyFile:**
  - `bodies[]`: `{ id, kind, name, position (x,y,z), ...kind params }`. Kinds and parameters are in §7.
  - `nodes[]`: `{ id, bodyId?, position? (used when bodyId is null), levelId, iconOffset (x,y,z) }`.
  - `links[]`: `{ fromNodeId, toNodeId }`, directed.
- **LevelFile:**
  - `id`, `name` (for example "Test Range"), `planetName` (shown on the briefing; defaults to the linked body's name), `environment`: the ground, sky, backdrop and starfield described in §4a, plus `cullDistance` and `music`.
  - `rail` { `controlPoints[]` (x,y,z world), `baseSpeed` }. Length is computed from the control points.
  - `scatter` { `seed`, `density`, `kinds[]` } or null. This is the procedural prop field `PropField.GenerateTestCourse` makes today, now driven by parameters.
  - `placements`, all **in rail space** (`at` = rail distance, `x`/`y` = screen-box offset, so they stay valid when the rail is reshaped):
    - `props[]`: `{ kind: Pillar|Block|Arch|Post|Gate, at, x, y, yaw, scale }`. **Post** is a thin tall pillar. **Gate** is a free-standing frame you fly through, sized to the screen box.
    - `waves[]`: mirrors `Wave` (kind, at, count, offset, step, ahead, aheadStep, direction, bonus).
    - `tails[]`: `{ at, count }`. These are tail-chaser points, spawned as `Chaser` waves (negative ahead).
    - `crewEvents[]`: `{ at, kind: Intro|Chase|Rescue, who }`. Chase is a wingmate pursuing an enemy ahead; Rescue is a wingmate being pursued (the "pursuit point").
    - `assists[]`: `{ at, who? }`. A team-assist point: if that wingmate (or any wingmate, when `who` is null) is still alive, they swoop in and take out a target. The scripted version of today's random assist. Keep the random assists, but add a level flag `randomAssists` (default true).
    - `checkpoints`: `{ midway: at?, preBoss: at?, goal: at }`. `goal` is required and is where the level ends.
    - `bossZones[]`: `{ at, length, bossId: "placeholder" }`. A stub: the runtime shows a "BOSS ZONE" banner and a warning siren, then carries on. The real design comes later.
  - `briefing` { `lines[]`: `{ speaker: Hale|Kragg|<PilotId>, text (≤ 90 chars), hold (seconds) }`, `planetZoomSeconds` (default 3) }.

**Supporting pieces:**

- `CampaignStore`: `Load(folder)` returns `Result<Campaign, LoadError[]>` (never throws; reports file, path and message for each error). `Save` writes atomically (temp file, then replace) and keeps one `.bak`. A `Migrations` hook runs per `schemaVersion`.
- `CampaignValidator` returns a list of issues (Error or Warning) with a target reference, so the editor can jump to the problem. Rules include:
  - Every level has a goal, and midway < preBoss < goal ≤ rail length.
  - Every `who` is in the active roster.
  - The start node exists, and every node is reachable from it.
  - Every node's `levelId` resolves.
  - The galaxy has no cycles back into the start node (warning only).
  - Briefing lines are ≤ 90 characters.
- **Convert the test range into data:** ship `campaigns/Default/` containing the current test course as level `test-range` (rail, scatter, the 24 `TestCourseWaves`, the chasers and the crew cues as explicit placements, plus a midway, a pre-boss checkpoint and a goal), and a small galaxy with 4 levels on 2 branches (§7). From then on, `TestRangeScene` is built **from a `LevelFile`**. Keep the code builders only as the source for a test that checks the exported JSON matches them.

**Tests:** round-trip save/load equality, migration from v1, validator rules, rail-space placement surviving a rail edit, and the default campaign passing validation.

## 3. Phase plan (do these in order)

| # | Phase | Done when |
|---|---|---|
| P0 | Baseline | Baseline commit, everything builds, 157/157 tests pass |
| P1 | Data model | §2 complete; the test range runs from `campaigns/Default/levels/test-range.json` exactly as before |
| P2 | Level flow and tail chasers | §5: rings, checkpoints, goal, lives, level clear, scene manager. §5a: the reworked chaser. |
| P3 | Editor shell, level editor and environments | §4: you can edit the test range, save, reload, and play-test from the cursor. §4a: the environment system at runtime plus its editor panel, including a space level with no ground. |
| P4 | Pilots and ships | §6: data-driven roster, 4 new pilots, Corsair, settings panel |
| P5 | Galaxy map | §7: runtime map with branching progression, plus the galaxy editor |
| P6 | Briefings | §8: runtime briefing screen, plus the briefing designer |
| P7 | Export | §9: exported folder boots and plays through the default campaign |
| P8 | Docs | Update HANDOVER (status, code map, keys, things to tune), README controls, and DECISIONS |

## 4. Level editor (P3)

**Shell.** ImGui runs at native window resolution and is drawn over everything. The 3D views render through the existing `FlatRenderer`, into a native-res target by default, with a toolbar toggle to preview through the retro pipeline. The layout is a main menu (File: New, Open, Save, Save As, Export; Edit: Undo, Redo; View; Play) plus docked panels: **Campaign tree** (levels, galaxy, settings), **Viewport**, **Inspector**, **Palette** (placeable items) and **Validation**. Shortcuts: Ctrl+S, Ctrl+Z, Ctrl+Y, Del, Ctrl+D (duplicate), F5 (play from the cursor). Undo and redo use a command stack covering every edit. A dirty flag shows `*` in the title and prompts before losing changes.

**Viewport: isometric side view of the straightened rail.**
- The rail is unrolled: **rail distance runs left to right across the screen**, the screen box's X (lateral) recedes diagonally into depth, and Y is up. Use an orthographic camera at roughly 30° elevation and 35° yaw off the side-on view, so the screen box reads as a long translucent channel and items sit in it at their real lateral and height positions.
- Show a faint ground strip and the screen-box bounds as a wireframe tunnel.
- **Scrolling:** mouse wheel or middle-drag pans along the distance. Ctrl+wheel zooms. Default zoom shows about 400 rail units across the viewport, so a 5-minute level is a long, roomy strip. Add a horizontal **overview strip** along the bottom: the whole level at small scale, with coloured ticks per item type and a draggable window, much like a DAW's arrangement view.
- **Rulers:** distance ticks every 50 units, labelled every 250, with the approximate **time at base speed** (mm:ss) under each label.
- **Inset (top right): plan view of the real curved rail.** Drag its control points to reshape it, insert a point by double-clicking a segment, and delete with Del. The cursor's position is marked on the curve, and the main view stays straightened.
- **Inset (bottom right): front view of the screen box** at the cursor's distance. Drag selected items in X/Y there, for precise lane placement.
- **Placing items:** choose one in the Palette, then click in the viewport. The click sets `at`, and the item lands at x=0 and y at mid-box, adjustable with the handles or the front inset. Snap `at` to a 10-unit grid (hold Alt to place freely). Each item type has its own flat-shaded marker in the same low-poly style as the game:
  - Enemies use their actual meshes at a readable scale, with a coloured disc per wave. A count and formation preview draws every member using `Wave.Offset/Step/AheadStep`.
  - Tails: a yellow chevron pointing backwards.
  - Crew Chase and Rescue events: the wingmate's livery ship with a coloured banner (cyan for chase, red for rescue) and the wingmate's initial. The event's span is drawn as a bar of its expected length.
  - Assists: a green flag with the wingmate's initial, or "ANY".
  - Checkpoints: the ring mesh, with the midway and pre-boss rings in distinct colours. The goal is a chequered gate.
  - Boss zone: a red hatched band.
  - Props: their real meshes.
- **Selecting:** click, box-select, or Shift-click to add. Drag along the distance axis to move. The Inspector edits every field of the selection. Multi-select edits shared fields together.
- **Play-test:** F5 or "Play from here" starts the level at the cursor's distance, with the current unsaved data, crew and ship settings. Esc returns to the editor with the camera and selection restored.
- **Live stats** in a status bar: level length, duration at base speed, enemy count, and items per minute as a density hint.
- **Pilot's-eye preview:** a toggleable inset that renders the level through the retro pipeline from the player's position at the cursor's distance, so environment and placement changes can be judged as they'll look in play.

## 4a. Environments: ground, sky, backdrop and stars (P3)

Every level has an `environment` block. Build the runtime rendering and the editor's **Environment** tab together. The tab has a preset dropdown (which fills every field, all still editable) and live preview through the pilot's-eye inset.

**Presets:** Grassland Day, Dusk Canyon, Desert, Ocean, Ice Field, Lava World, Night City, Space, Deep Space Nebula, Asteroid Field. The test range becomes "Grassland Day", matching how it looks now.

**Ground** (`ground`):
- `mode`: `Planet` or `None`. **None means space:** no ground plane, no ground collision, and no ground scrapes. A crashing ship tumbles and explodes after about 1.5 s instead of bouncing.
- `pattern`: Checker, Stripes, Grid, Patchwork (field squares of varied shades), Rows (dunes or furrows), Water (banded, with a slow shimmer swap), Cracks (lava veins), Plates (metal panels), or Flat.
- `colours`: a scheme of 2–4 hex colours, chosen from named schemes (Grass, Sand, Ocean, Snow, Lava, Metal, Alien) or set one by one, plus `patternScale` and `seed`.
- The pattern keeps scrolling with rail distance the way the current ground does, so movement still reads.

**Sky** (`sky`): `mode` is `Gradient` (top and bottom colours), `Solid`, or `Off` (black, for space). Add `horizonHaze` (a colour band) and the distance colour fade already in the pipeline (`fadeColour`, `fadeStart`).

**Clouds** (`clouds`, or null for none):
- A layer of flat-shaded, low-poly cloud slabs that scroll past at a set height with parallax.
- Settings: `height`, `density`, `size` range, `colour`, `shadowColour`, `drift` (sideways speed), and `layer` (`Above`, `Below` or `Both`, relative to the flight box). A layer below the ship is good for a flying-above-the-clouds level.
- Clouds don't collide.

**Backdrop** (`backdrop[]`, which can be empty):
- Distant objects fixed to the sky dome, with tiny parallax so they feel very far away. Each has a `kind`, a direction (`azimuth` and `elevation` relative to the rail's start direction) and a `size`. Allow any mix, up to 6.
- **Sun:** colour, glow colour, and glow size. A flat disc with a stepped halo, never smooth. Allow two suns.
- **Moon:** colour, phase (0–1, drawn as a flat-shaded terminator), and crater seed.
- **Planet:** a distant galaxy-style planet, reusing the §7 body renderer with its parameters, rings included.
- **Nebula:** a large, distant cloud nebula made of layered dithered billboards, with colours A and B and a seed.

**Starfield** (`stars`, or null for none):
- Point or tiny-quad stars as particles in rail space, in 3 depth layers. They are recycled around the player and **stream past with rail speed**, the same way the ground does, which is the main cue for speed in space levels.
- Settings: `density`, `layers`, `colour` tint, `twinkle`, and `streak` (how far stars stretch into lines while boosting; none while braking).
- Stars can be used alongside a planet surface (for example a night level) or on their own.

**Validation:**
- Warn when a Turret is placed in a level whose ground mode is None (turrets need ground).
- Warn when a space level has no stars and no backdrop, since nothing would show movement.

**Tests:** preset round-trips; the starfield recycles particles and keeps a constant count; ground mode None disables ground collision and the crash bounce.

## 5. Level flow and run state (P2)

Pull this slice forward from M3.

- **Scene manager** in `PolyGunner` handles transitions with the existing `ScreenWipe`: Title (stub: name plus "PRESS START") → Galaxy map → Briefing → Level → Level clear → Galaxy map, and Game over → Title.
- **Rings and checkpoints:** fly-through rings at `midway` and `preBoss`. Passing one saves a checkpoint (rail distance, the state of the spawn and crew-event cursors, and which wingmates are alive) and gives a small shield top-up and a chime. The progress bar already has ring markers; drive them from the data.
- **Crash:** lose a life and respawn **at the last checkpoint** (or the level start), with spawns and events after that point reset and a laser tier lost. At zero lives, game over. Show lives on the HUD as ship icons.
- **Goal:** fly through the goal gate and the level-clear screen shows HITS, wingmate status and kills, and a bonus, then returns to the map, which marks the node as cleared.
- **RunState** (pure, tested): lives, bombs, laser tier, wingmates alive, cleared nodes, current node, and total hits.

## 5a. Tail chasers, reworked for later dogfights (P2)

**Braking them off must work clearly.** Today a full brake only guarantees the chaser ends up more than 5 units ahead, which can leave it hard to see or still awkwardly close. Rework it as follows:
- A brake while a chaser is tailing **pulls it well forward**: it overshoots to about 30–45 units ahead, sits in the middle of the reticle lane, and stays there long enough to shoot (at least 3 s), drifting slightly so it isn't a static target.
- Then it decelerates and drifts back to get behind you again, as now.
- Expose the numbers in a `TailTuning` record: overshoot distance, time in front, re-acquire delay, and give-up time.
- Update the test so a full brake leaves the chaser at least 25 units ahead and inside the reticle lane for at least 3 s.

**Veer off when hit, then come back.** When you land a hit on a chaser that doesn't kill it, it **veers off**: a hard break up or out to one side, a short spark trail, and evasive jinking until it leaves the lane. After a delay it **re-acquires**: it swings back round and settles behind you again, firing its warning blip and showing the chevrons. This repeats until it dies or gives up. Pursuers in crew rescue events get the same veer-off reaction.

**Build it as a reusable behaviour.**
- Put the logic in a pure `TailBehaviour` state machine: `Approach → Tailing → Overshot → VeerOff → Reacquire → (Tailing | Disengage)`.
- Inputs: player rail speed, brake and boost state, the hit event, and time. Output: the desired rail-space position and velocity, plus a "may fire" flag.
- Have `Chaser` (and the rescue Bandits) use it.
- Give each state transition a hook for a comms bark (null for now), so named rival pilots can taunt later.
- **Tests:** every state transition, and veer-off followed by re-acquire after a hit.

**Groundwork for the dogfight levels (design only, nothing more this round).** Later levels will be space dogfights against a rival squadron. They will use the same pseudo-3D rail and box with the space environment, and rival aces with more HP and their own comms lines who tail, get braked off, take hits, veer away and come back, all using `TailBehaviour`. This round, just add a `LevelFile.mode` field (`Rail` now; `Dogfight` reserved and refused by the validator with "not yet supported"), and add a short "Dogfight levels" section to `BRIEF.md` describing this intent.

## 6. Pilots and ships (P4)

**Make the roster data-driven.** Replace the `CrewMember` enum with a `PilotId` (string) and a `PilotProfile` record: name, species, personality summary, voice preset, typing speed, pitch range, livery, and portrait. Built-in pilots live in code in `Roster`. The campaign settings choose the lead and the three wingmates.

`CrewLines` needs every cue (CheckIn, FormUp, chase steal and brag, rescue plea and thanks, pulling out, BogeyOnSix, TailReminder, Overshot, crash reactions and so on) written **for every pilot, in character**, and lead-only cues written for every pilot too. Add a test that every pilot has at least two variants for every cue they can be asked for, and that every line is ≤ 90 characters.

| Pilot | Species and look (16×16 portrait plus livery) | Personality |
|---|---|---|
| **Grizz** | (existing) | (existing) |
| **Lizzie** | (existing) | (existing) |
| **Pedro** | (existing) | (existing) |
| **Maive** | (existing) | (existing) |
| **Sable** | Grey-gold lynx with black ear tufts and a cream muzzle; navy flight jacket. Livery: slate grey with a gold accent. | Alternate squad lead. Calm, decisive and quietly funny; trusts the squad and takes the blame. |
| **Rook** | Sleek dark-brown otter with a white chin and a scarf; red goggles pushed up. Livery: black with a red accent. | Hotshot ace. Cocky and competitive, keeps score out loud, and is secretly loyal. |
| **Brock** | Badger with a white face stripe and a grizzled muzzle; olive cap with an old squadron pin. Livery: olive with a white accent. | Veteran and founder of the squad. Steady mentor who gives tactical advice; dry and patient. |
| **Rivet** | Stocky beaver with big front teeth, welding goggles and an orange jumpsuit. Livery: orange with a teal accent. | Mechanic and engineer who builds and fixes the ships. Nervous flyer, brilliant with gadgets, chatters about damage reports. |

Give each new pilot a distinct garble voice preset in `GameSounds` (spread across pitch and timbre).

**Ship classes.** Add `ShipClass` with mesh and stats. The wingmates fly the same class as the lead, each in their own livery.

| Class | Silhouette | Default livery | Feel |
|---|---|---|---|
| **Interceptor** | The current fighter | Per pilot | The current tuning |
| **Corsair** | An original design: a long arrowhead fuselage, **forward-swept main wings**, twin tail booms with small canted fins, and a raised black canopy | Red and white, with a black canopy (pilot livery accents on the fins) | Slightly faster boost recharge, slightly lower shield, and a wider twin-laser spread. Keep the differences small and put them in `FlightTuning`/`WeaponTuning` per class. |

**Settings panel** (editor): ship class, lead pilot and three wingmate slots (combo boxes with validation), starting lives and starting bombs. A preview pane shows the chosen ship turning, with the four portraits beneath it.

## 7. Galaxy map (P5)

**Bodies** (all flat-shaded and low-poly, in the game's style):

| Kind | Parameters |
|---|---|
| **Planet** | radius, spin speed (degrees per second), axial tilt, primary/secondary/tertiary colours, surface pattern (Bands, Continents, Craters, Ice, Lava, Gas), pattern seed, poly detail (icosphere level 1–3), atmosphere glow colour or null, rings { inner, outer, tilt, colour, bands } or null, moons [ { radius, distance, speed, colour } ] |
| **AsteroidBelt** | shape (Ring, Arc, Line), radius or length, width, thickness, rock count, rock size range, colour, drift speed, seed |
| **Armada** | ship count, formation (Wedge, Line, Cluster), spread, hull colour, drift |
| **Nebula** | size (x,y,z), colour A and B, puff count, density, seed. Draw as layered flat-shaded billboards with dithered or additive alpha, so it suits the retro pipeline. |

**Runtime map screen.**
- A black background with a procedural starfield (3 depth layers, slight twinkle).
- A fixed three-quarter camera with a slow sway; bodies spin.
- Level nodes are icons at their bodies, with the level name shown on hover or selection. Links are dotted lines, drawn in four states:
  - **Locked:** dim.
  - **Available** (out of the current node): flashing and highlighted.
  - **Chosen:** bright.
  - **Cleared:** the node is closed off with a dim cross.
- **Choosing a route:** left and right (or the stick) cycle the available links; the chosen path flashes. Press Fire to commit: the small player ship (current class and livery) flies along the link to the next node, then a wipe into its briefing.
- The run starts at `startNodeId`. A node with no uncleared outgoing links ends the campaign (a "CAMPAIGN COMPLETE" stub screen).

**Galaxy editor** (same view, with a free orbit camera):
- Select bodies and drag them on the XZ plane; Alt-drag moves them in Y.
- The Inspector holds every parameter, with live preview.
- Nodes: add a node to the selected body or at a free position, assign its level (or "New level…"), and offset its icon. Link tool: click A, then B. Right-click a link to delete it. Mark the start node.
- The Validation panel shows reachability.

**Default galaxy:** 4 levels on 2 branches. Test Range (start) leads to either Cinder Reach (a lava planet) or the Veil Nebula, and both lead to Ironhold Belt (asteroid belt with an armada). The other three levels can be short variations of the test range made with the editor's data API, which also exercises it. Give each a different environment so the system is shown off: Cinder Reach uses Lava World with two suns, the Veil Nebula uses Deep Space Nebula (no ground, stars streaming past, a distant nebula backdrop), and Ironhold Belt uses Asteroid Field with a moon backdrop.

## 8. Briefings (P6)

**Runtime briefing screen** (after the map and before the level):
1. Black with a starfield. The **commander panel** on the left shows a 32×32 portrait at 2× in a framed window, with their name beneath.
2. The **level's planet** (its galaxy body, rendered live) grows from a dot into the middle over `planetZoomSeconds` while spinning.
3. The **level name** appears top-centre and the **planet name** under the planet, in the pixel font, typed on.
4. The lines play in order through the comms machinery (typewriter, garble voice, comms chirps). The speaker's portrait swaps in when a pilot speaks.
5. Fire advances a line; Start skips the briefing. Then a wipe into the level, which still opens on its title card.

**Commanders** (original, built-in, each with a voice preset and a 32×32 portrait with mouth-open and blink rows):

| Commander | Look | Role |
|---|---|---|
| **Admiral Hale** | Old walrus with big white tusks and whiskers, a navy greatcoat with gold epaulettes and a peaked cap | The squad's commander. Gruff and warm; briefs the mission. |
| **Warlord Kragg** | Komodo dragon in black and crimson plate armour, with a tall spiked collar and one cybernetic eye | The villain. Breaks in with taunts and threats. |

**Briefing designer** (an Inspector tab per level): a list of lines with speaker, text (live character count, red past 90) and hold time; reorder, add and delete lines; set the zoom duration; and a **Preview** button that plays the briefing in the viewport.

## 9. Export (P7)

File → Export Game… asks for an output folder and a game title, then:
- copies the running build's output directory (excluding `*.pdb`, editor-only data and tests),
- copies the campaign into `campaign/`,
- writes `game.json` { `title`, `campaignPath`: "campaign", `editorEnabled`: false },
- and offers to open the folder.

At startup the exe reads `game.json` if it's there: with the editor disabled it goes to the Title and play-only mode, and the window title uses the game's title. Run validation before exporting and block on errors.

**Test:** export the default campaign to a temp folder, launch the exported exe, and smoke-run the title → map → briefing → level path.

## 10. Out of scope (this round)

Boss design and fights beyond the boss-zone stub, dogfight levels themselves (only the hooks in §5a), all-range mode, save slots and persistent progress between sessions, custom portrait or mesh authoring in the editor (portraits and meshes stay in code), music authoring, and online sharing.

## 11. Handover checklist (P8)

- HANDOVER: a status table per phase (done, stubbed, untested), an updated code map, new keys and editor shortcuts, things to tune by feel, and known issues.
- README: the launch modes, editor quick start, and controls.
- DECISIONS.md: every judgement call made during the round.
- A short list of the screenshots you took and what each shows.
