# PolyGunner: Handover

*Updated 3 Dec 2026, after M2 and an early slice of M5 (crew). Read this together with `docs/BRIEF.md`, which has the full design.*

## Where things stand

| Milestone | Status |
|---|---|
| **M0 Skeleton** | ✅ Builds and runs. The look was tuned by eye and is now the default: 320×240, 20 Hz scene redraw, vertex snap on, 3 light bands, 15-bit colour. |
| **M1 Flight** | ✅ Builds, and 50 tests pass. |
| **M2 Combat** | ✅ Written; it builds with 0 warnings and **95/95 tests pass**. A smoke run confirmed that OpenAL opens, enemies, explosions, reticles and HUD text render, and nothing throws. **Not yet play-tested by hand**, so feel and balance are untuned. |
| Audio (early slice of M6) | ✅ The synth, OpenAL player and SFX presets for everything in M1–M2, plus an engine hum that follows speed. Music and the remaining SFX are still M6. |
| Crew (early slice of M5) | ✅ Wingmates Lizzie, Pedro and Maive: chase, rescue and assist events, comms window with pixel-art portraits, typewriter text and garble voices, hidden health and permanent loss, and the crash sequence (tumble, bounce, explode, respawn in place). **124/124 tests pass.** Smoke-tested on screen (chase, rescue, crash), but not played by hand. |
| M3–M7 | See the brief, section 12 |

Repo: `C:\Users\Gavin\Documents\GitHub\PolyGunner` (git, `main`). Nothing has been committed since the initial clone. `git` is not on PATH in the Claude Code shell.

## How we work

- **Claude Code runs on Gavin's PC** and has the .NET SDK (11.0.100, targeting net10.0) and network access, so it can `dotnet build`, `dotnet test` and launch `PolyGunner.exe` for smoke runs and window screenshots.
- If a newly added package "doesn't exist" at compile time even though restore succeeded, delete that project's `obj` folder. The asset cache goes stale.
- Don't rewrite files with Windows PowerShell `Get-Content`/`Set-Content`: it reads UTF-8 as ANSI (which mangles the `—` in the window title) and adds a BOM. Use the Edit tool.
- Smoke runs can send keys to the game (`keybd_event` after `SetForegroundWindow`) and screenshot it, but that steals focus from whatever Gavin is doing. Ask before running them.
- Esc quits through a flag that `OnRender` handles after the debug keys. Calling `_window.Close()` mid-frame disposes everything under the running frame. `Program.cs` guards Run and Dispose separately, so `crash.log` gets the real exception rather than Silk's "Reset inside of the render loop".
- **Gavin's code style:** readable and well organised, XML doc comments, nullable reference types, explicit types unless `new()` makes the type obvious, LINQ where the cost is fine, and no exceptions escaping in user-facing paths.

## Tech stack (confirmed working)

- .NET 10 with **central package management** (`Directory.Packages.props`): Silk.NET **2.22.0** (Windowing, OpenGL, Input, **OpenAL**), **Silk.NET.OpenAL.Soft.Native 1.23.1** and xUnit 2.9.2.
- **OpenAL** through `ALContext.GetApi(soft: true)` / `AL.GetApi(soft: true)`, `BufferData(buffer, BufferFormat.Mono16, short[], rate)`, and `SetSourceProperty` with `SourceInteger.Buffer`, `SourceFloat.Gain`/`Pitch` and `SourceBoolean.Looping`.
- **OpenGL 3.3 Core** through Silk.NET. These API forms compiled without problems:
  - `GL.GetApi(window)` and `window.CreateInput()`
  - `BufferData` called with a `fixed` pointer and an `nuint` size
  - `VertexAttribPointer(..., (void*)offset)`
  - `TexImage2D(..., InternalFormat.Rgba8, ..., (void*)0)`
  - `PolygonMode(GLEnum.FrontAndBack, GLEnum.Line)`, and `CullFace` / `FrontFace` with `GLEnum`
  - `GetStringS(StringName.Version)`
- **Maths:** System.Numerics matrices are uploaded *untransposed*. In GLSL, write `uMVP * vec4(...)`, and compose in C# as `model * view * projection`.
- **Coordinates:** right-handed, +Y up, forward is **-Z**. A right bank is a **negative** roll.

## Code map

```
src/PolyGunner/            App: window, 60 Hz fixed-step loop, throttled scene redraw, present + HUD every frame, F1–F6 debug keys
src/PolyGunner.Engine/
  Audio/       SfxPreset + SynthVoice (oscillator, ADSR, sweep, vibrato, low-pass), Synth.Render (pure → 16-bit PCM, 22 kHz),
               AudioPlayer (OpenAL Soft: 24 one-shot voices with oldest-steal, looping voices; silent fallback, never throws)
  Core/        FixedTimestep, SceneRefreshClock (the choppy Super FX redraw), IScene (Load/Update/Render/RenderHud)
  Input/       GameAction enum, InputBindings (keys, pad buttons, triggers), InputState
               (Step() runs before each sim step; WasPressed/IsHeld for gameplay; ConsumePress for debug keys)
  Physics/     Box3, CollisionHit, Collision.SphereVsAabb / SphereVsYawedBox / SegmentVsSphere (swept, for fast shots)
  Rendering/   RetroTarget (low-res framebuffer, nearest-neighbour upscale, letterbox, 15-bit), FlatRenderer (flat shading,
               light bands, vertex snap), MeshBuilder (non-indexed flat faces; AddTriangleFacing fixes winding),
               Mesh, ShaderProgram (embedded GLSL in Rendering/Shaders/*.glsl), Camera, Palette (alpha channel = lit factor;
               Glow() = full-bright), HudRenderer (320×240 virtual canvas, Rect/Frame/Gauge, drawn every frame), RetroSettings,
               PixelFont (3×5 code-defined font: digits, A–Z, a few symbols), MeshData.Recoloured (hit-flash twins)
src/PolyGunner.Game/
  Audio/       Sfx enum + SoundQueue (the sim requests sounds; the scene drains them), GameSounds (every preset + EngineLoop),
               SoundBoard (loads presets, caps repeats per step, bends the engine hum with speed)
  Combat/      RailSpace (see below), CombatWorld (spawning, gun, enemies, collisions, kills, drops, pickups; pure),
               PlayerGun (tap to fire with buffering, hold to charge, release a charge shot), LaserTier, WeaponTuning (all
               combat numbers), Projectile + ProjectilePool, ExplosionField (shards + fireballs), Pickup
  Crew/        CrewMember + Roster (profiles: name, voice, typing speed, pitch range), CrewLines (cue → variants per member),
               CommsChannel (priority queue, typewriter, voice syllables, slide in/out; pure), Wingmate (rail-space ship,
               hidden health), CrewEvents (ChaseEvent, RescueEvent, AssistEvent), Squadron (cues, assists, crash reactions),
               CrewEventCue + TestCourseCrewEvents (intro + 8 events)
  Enemies/     Enemy base + EnemyContext (FireAtPlayer / FireRelative / FireAbsolute), EnemyTypes (Dart, Weaver, Turret, Spinner,
               Gunship), Bandit (puppet fighter steered by crew events), DummyEnemy (tests), SpawnScript + Wave + WaveGroup
               (formation bonus), TestCourseWaves (24 waves)
  Flight/      RailPath (Catmull-Rom with an arc-length table; RailFrame: ToWorld/ToBox/ToMatrix), PlayerShip (pure sim:
               box offset, banking, BarrelRoll, BoostMeter, shield, ApplyHit, ShipState + crash sequence, ShipEvents),
               FlightTuning (all the feel numbers), FlightControls (plain input struct, easy to test),
               ChaseCamera (lag, lean, boost FOV, shake; holds height and watches the wreck during a crash)
  World/       PropField (props sorted by rail distance: Range() for drawing and pop-in, TryCollide()), Prop, PropKind, Hash
  Meshes/      ShipMeshes.PlayerFighter(Livery) (Wolf + a livery per wingmate), TerrainMeshes (box lists shared by mesh
               and collision), EnemyMeshes (5 enemies + Bandit), EffectMeshes (octahedron for bolts/fireballs/upgrade, shard, ring)
  Hud/         FlightHud (shield, boost, progress bar with ring markers, hit flash, deflect brackets),
               CombatHud (near/far reticles, charge gauge, HITS counter, laser tier) + ReticleScreen.TryProject,
               CommsHud (comms window, wingmate status top-left, name tags over wingmates), Portraits (16×16 pixel art in code)
  Scenes/      TestRangeScene (the course plus combat and crew; prop collision with face-on escape rules; flight sounds on
               state edges; crash effects)
tests/PolyGunner.Tests/    Timing, meshes, letterbox, collision, flight + crash, rail, props, combat (gun, lasers, shots, deflect,
                           ram, enemies, drops, bonus, spawn script), crew (chase, rescue, assist, cues, comms, lines,
                           portraits, wrap), synth and presets, pixel font
```

**Key patterns to keep:**
- Gameplay logic stays pure and testable (it takes plain structs, with no GL or devices). Scenes connect it to rendering.
- Anything placed along the rail is stored by **rail distance** and queried with binary-search ranges.
- The 3D scene redraws at 20 Hz while the HUD draws every frame. Reticle screen positions are projected at scene redraw, so they line up with the 20 Hz picture.
- **Combat runs in rail space** (`RailSpace`): X right and Y up in the screen box, Z = rail distance. Enemies, shots, pickups and debris all live there, so motion reads the same on curves, and lasers follow the gentle bends, which keeps them on the reticles. This deliberately differs from the plan's "world-space projectiles". Convert with `RailSpace.ToWorld` only to draw, and to test player shots against the ground and props.
- **Enemy shot speeds are relative to the player** (`EnemyContext.FireRelative` adds the player's rail speed), so closing speed stays readable whatever the scroll speed.
- The simulation requests sounds through `SoundQueue`. It never touches audio devices.

## M2: what was built

- **Lasers:** tap to fire, with a tap during the cooldown buffered. Single fires from the nose. Twin and Hyper fire from the wingtips and follow the bank, and Hyper is fatter, blue and does 2 damage. Tier is `PlayerShip.LaserTier`; a crash drops one tier. Aim follows the ship's yaw and pitch at 60% (`WeaponTuning.AimFromAttitude`). Swept collision means fast bolts can't skip past targets. Player shots stop on the ground and on props.
- **Charge shot (placeholder):** hold for 0.3 s to start charging, full after 0.9 s more; a glowing ball grows at the nose and the reticles blink. Releasing when full fires a big bolt (8 damage plus splash). Lock-on and homing are still M3.
- **Barrel roll deflect:** while rolling, enemy bolts within an extra 2.2 units are knocked back out as cyan player shots that hurt enemies ("ting" sound).
- **Enemies:** Dart (1 HP, formation sweep, pulls up if close), Weaver (2 HP, steered sine weave, one aimed shot, then peels off), Turret (3 HP, on the ground, tracks the player, fires every 2.2 s at 25–130 range), Spinner (1 HP, homes head-on and spins, bursts into 8 shots near the player *or when shot*, so kill it far away), Gunship (10 HP, holds station 65 ahead, sways, fans 3-shot bursts, leaves after 14 s). Each has a white hit-flash twin mesh.
- **Ramming** an enemy costs 10 shield and deals it 2 damage, which counts as a kill on a Dart.
- **Drops:** Dart has a 10% chance of a small ring, Weaver 35% of a small ring, Gunship always drops a laser upgrade (a large ring instead if already at Hyper). **Formation bonus:** shoot down a whole wave and its `Bonus` drops from the last member. Small ring +25 shield, large ring full.
- **Explosions:** tumbling shards (hot glow and dark debris) that keep the enemy's momentum and fall, plus a swelling fireball; small sparks on hits. Big explosions shake the camera.
- **HUD:** near brackets and far box reticles, a charge gauge, `HITS 000` top right, and `LASER <TIER>` above the shield.
- **Sounds:** lasers (one per tier), charge-up, charge-ready, charge shot, enemy shot, enemy hit, small and large explosions, player hit, prop or ground bump, crash, deflect, barrel roll, **boost, brake, boost recharged**, shield pickup, laser upgrade, and an engine drone whose pitch follows speed.
- **Debug keys:** F7 god mode, F8 cycle laser tier, F9 toggle enemy spawns, Backspace restart.

## Crew slice: what was built

- **The squad:** Wolf (the player), Lizzie, Pedro, Maive. See the brief, section 7, for looks and personalities. Each wingmate flies the squad's fighter in their own colours (green/blue, pink/brown, tan/orange).
- **Chase** (scripted): a red-winged Bandit breaks past over your shoulder with a wingmate behind it. It jinks about 32 units ahead. The wingmate's shots go deliberately wide until 5.5 s (your window), then land, with a forced kill at 7.5 s as a backstop. Shoot it first and you get the hit, and the wingmate reacts to the steal; otherwise they brag and it counts as *their* kill (`Wingmate.Kills`).
- **Rescue** (scripted): the wingmate crosses the screen and back, about 32 units ahead and creeping forward, with 1–2 Bandits trailing it and firing. Every 3–4 s they aren't cleared, the wingmate takes a hit (hidden health 4). At 0 they say a "pulling out" line, fall away trailing fire, and are **gone for the run** (Backspace or a lap brings them back). Clearing the pursuers gets a thank-you, with a 50% chance of a small shield ring ahead of you. After 13 s the bandits break off and the wingmate complains.
- **Assist** (unscripted): every 30–45 s (first after 25 s), if nothing else is running, a wingmate swoops in from behind and shoots a Dart, Weaver or Turret 35–110 ahead. Spinners are left alone because they burst.
- **Kill credit:** wingmate shots are `ProjectileOwner.Ally`. `Enemy.LastHitByPlayer` decides who gets the kill. Wingmate kills don't add to HITS, don't drop pickups and break the formation bonus.
- **Schedule:** `TestCourseCrewEvents` puts Wolf's intro at 40 units, then 8 events spread evenly (alternating chase and rescue, rotating wingmates). An event that's due waits for the current one, and is skipped if it's more than 1200 units late. If the named wingmate is out, another steps in.
- **Comms:** one line at a time. It slides in with a radio chirp and a moment of static, types out with a garble syllable every 2–3 letters (pitched per letter, rising before "?"), holds for 1.6 s, then plays the next queued line or slides out. Priority order is Banter < Reaction < Urgent < Critical, and Critical cuts in. Queued lines expire (3 s for banter, 5 s for reactions, 8 s for urgent). All lines live in `CrewLines`; keep them under about 90 characters (3 rows of 49). The window sits bottom-centre between the LASER label and the gauges.
- **Portraits:** 16×16 pixel art defined as strings in `Portraits` (like the font), drawn at 2× with mouth-open and blink rows. The brief said "low-poly portrait"; pixel art was quicker and reads well, and swapping it later is self-contained.
- **HUD:** wingmate initials and health pips top-left (crossed out when lost, blinking red when in trouble), and name tags with corner ticks over wingmates on screen.
- **Crash sequence:** at 0 shield the ship pops up, tumbles nose-down with a fire trail, bounces twice on the ground (`RailSpace.GroundY`) and explodes. Two seconds later it respawns in place with full shield and 2.5 s of invulnerability. A wingmate cries out (Critical); Wolf answers on respawn. While not flying, the ship can't shoot, be hit, ram or collect pickups, and the camera holds its height, drops back and watches the wreck. Lives and checkpoints are still M3.
- **Sounds:** ally laser, ally hit, comms open and close, and a garble voice for each of the four.
- **Debug keys:** F10 triggers chase → rescue → assist in turn (replacing whatever is running), F11 crashes the ship, F12 toggles music.

## Round 3: roll call, smarter enemies, tail chasers, sirens, music, wipes (3 Dec 2026)

Builds with 0 warnings; **157/157 tests pass**. Not smoke-run on screen yet.

- **Roll call:** the Intro cue (now at 80 units, after the opening wipe) has Wolf ask the wings to check in. Each wingmate still flying answers in a random order with an in-character `CheckIn` line, then Wolf signs off (`FormUp`). `Squadron` feeds these to the radio one at a time as the line on air finishes typing (`CommsChannel.IsHolding`), so they never go stale in the queue.
- **Smarter enemies:** `EnemyContext` now knows the player's box velocity, aim line and whether they're firing. `FireAtPlayer(lead:)` aims part-way ahead of the player's drift. `Enemy.UpdateEvasion` makes an enemy in the line of fire jink away, with a cooldown, so a held trigger isn't a free kill. Darts track the player's height, and every second Dart in a wave fires one leading shot as it crosses your lane. Weavers slide their weave toward you, dodge, and fire two shots. Turrets fire pairs, the second one leading. Spinners home harder. Gunships strafe across your lane, dodge, lead their bursts, and fire faster below half health.
- **Chaser** (`Enemies/Chaser.cs`, yellow-trimmed Bandit airframe, 3 HP): it spawns behind you, settles about 14 units back (out of sight behind the camera) and fires slow bolts forward after a 0.6 s warning (blip sound plus a yellow chevron). It matches speed sluggishly (4 u/s²), so **braking** makes it overshoot into view. It then weaves in front and drifts back to get behind you again. **Boosting** twice loses it. It gives up after 22 s. HUD: "BOGEY ON YOUR SIX - BRAKE!" plus chevrons along the bottom edge placed by its side. Crew: a wingmate shouts `BogeyOnSix` ("brake, let him fly past"), nags with `TailReminder` after 6 s, and cheers `Overshot`. Waves at 1700, 4300, 7500 (pair) and 10500 (pair).
- **Shield bars and sirens:** the shield gauge is drawn as 5 bars (`FlightTuning.ShieldBars`). `ShieldAlarm`: on 2 bars, a two-tone warning every 1.2 s and a blinking "SHIELD LOW"; on the last bar, a rising whoop every 0.55 s, "SHIELD CRITICAL", a flashing gauge and pulsing red screen edges.
- **Music:** `MusicTracks.ActionTheme` is a 16-bar loop at 150 BPM in A minor (Am–F–C–G, then F–G–Am–E), written as note lists and rendered by the chip synth: octave bass, drums with fills, 16th arpeggio and a square lead. It starts from the top with a fade-in on every level start and restart, and ducks while crashing. `AudioPlayer.RestartLoop` was added for this. F12 toggles the music.
- **Cinematic transitions:** `Hud/ScreenWipe` draws black shutters with a slanted, amber-edged leading edge, plus letterbox bars. The level opens on black with a "TEST RANGE" title card, then the shutters open, and the letterbox clears at 3.8 s. In a crash the letterbox slides in, the shutters close just before the respawn, and open again on it, with the camera snapped while the screen is black.
- **Sound:** lasers are about 60% louder (preset volumes). Flying into props plays a new `Impact` crunch (5-bit, with a metal shriek and grinding debris) with sparks and a bigger shake. Ground scrapes and wreck bounces use a grittier `Bump`. New: `AlarmLow`, `AlarmCritical`, `TailAlert` and `TailLock`.

Things to tune by feel: chaser overshoot distance (`Chaser.TailAcceleration`; tests guarantee more than 5 units ahead after a full brake), dodge strength and cooldowns per enemy, music level (`SoundBoard.MusicVolume`), and whether the siren is too much.

## Next: play-test M2 and the crew, then M3

Fly a few laps and tune by feel. Every number is in `WeaponTuning`, the enemy type constants, `TestCourseWaves` and `GameSounds`. Things to watch:
- Are enemy bolts slow enough at `EnemyShotSpeed = 32`? Is the Spinner burst fair?
- Darts are small at range; they may need scaling up.
- Is the engine hum too loud or annoying? (`SoundBoard.EngineVolume`)
- The turret yaw sign was worked out on paper and hasn't been checked by eye. Its barrel should point at the ship.
- Enemies always face the player, so a Weaver or Gunship flying away shows its front.
- The charge-up sound keeps playing if you release early.
- Crew: is 5.5 s the right window to steal a chase kill? Are the rescue hits (every 3–4 s, 4 health) too harsh? Are the garble voices distinct enough? (`GameSounds` Voice* presets, `Roster` pitch ranges)
- Bandit shots aimed at a wingmate can hit you if you're in the way. That's intended, but watch it. There's no friendly fire yet.
- Wingmates and bandits are drawn at the same scale as your ship and can read small; scale them up if needed.

M3 (from the brief): the distance-keyed level script, rings, crash and respawn with lives, smart bombs, the charge shot with lock-on, and the full HUD.

## Open decisions (from the brief)

- Wolf's proper name (he's "WOLF" on the comms for now), the ship name and the boss name (working name "Bulwark"). Wingmates are settled: Lizzie, Pedro, Maive.
- Scoring: a hit counter only, or points and medals?
- Difficulty modes.
- 4:3 only, or a widescreen low-res option?
