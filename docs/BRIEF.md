# PolyGunner — Project Brief

*Version 0.1 · 3 Dec 2026 · Owner: Gavin Nicholls*

## 1. Vision

PolyGunner is a behind-the-ship, on-rails space shooter in the spirit of the early-90s console polygon rail shooters. It goes after the same flat-shaded, low-poly, slightly janky pseudo-3D look, with fast dodge-and-shoot play, five-minute levels, a talkative anthropomorphic crew and big phased bosses.

### Pillars

1. **Jank is a feature.** Low-res render, flat shading, pop-in, choppy model updates, all deliberate and all toggleable.
2. **Readable dodging.** Enemy shots are big, bright and telegraphed. Deaths should feel fair.
3. **The crew is alive.** Wingmates chase, get chased, complain, thank you and can be lost for the rest of the run.
4. **Short, replayable levels.** About 5 minutes each, with checkpoint rings and a boss at the end.

## 2. Technical Stack

| Area | Decision |
|---|---|
| Runtime | .NET 10 (LTS), C#, Visual Studio |
| Windowing / GL / Input | **Silk.NET** (MIT): `Silk.NET.Windowing`, `Silk.NET.OpenGL`, `Silk.NET.Input` |
| Graphics API | OpenGL 3.3 Core |
| Audio | `Silk.NET.OpenAL` + OpenAL Soft native (LGPL, dynamically linked, so permissive use is OK). All sound is generated in code by our own synth. |
| Maths | `System.Numerics` (Vector3, Matrix4x4, Quaternion) |
| Models | Built in C# (vertex lists plus generator helpers). No external model files for now. |
| Text / UI | Bitmap font generated in code, drawn as quads. No UI library. |
| Data | Level scripts start as C# builders; move to JSON once the format settles |
| Tests | xUnit for simulation and logic (rail maths, spawns, damage, phase transitions) |
| Platform | Windows first. Silk.NET keeps Linux and macOS possible later. |

### Proposed solution layout

```
PolyGunner/
  PolyGunner.sln
  src/
    PolyGunner/              exe: bootstrap, game states, wiring
    PolyGunner.Engine/       rendering, retro pipeline, audio synth, input, maths helpers
    PolyGunner.Game/         entities, rail, enemies, boss, crew, levels, HUD
  tests/
    PolyGunner.Tests/
  docs/
    BRIEF.md
```

## 3. Retro Render Pipeline ("Faithful jank")

Each feature is a runtime toggle in the debug menu, so the jank can be tuned by feel.

- **Low-res framebuffer.** Render to a 320×240 (4:3) offscreen target, then nearest-neighbour upscale to the window with letterboxing. Presets: 256×224 (16-bit console), 320×240, native.
- **Flat shading.** Per-face normals using non-indexed vertices or GLSL `flat`. One directional light plus ambient, with lighting quantised to a few levels.
- **Limited palette.** Optional colour quantisation or dithering pass, around 15-bit colour.
- **Vertex snapping.** Round clip-space positions to the low-res pixel grid for that wobble.
- **Choppy model refresh.** The simulation and input run at a fixed 60 Hz. The 3D scene can redraw at 15, 20, 30 or 60 Hz while the HUD stays at 60. This is the key retro polygon feel.
- **Short draw distance and pop-in.** Objects appear abruptly at a cull distance, with optional distance-banded colour fade (no smooth fog).
- **Polygon budget meter (debug).** Shows the triangle count per frame against a target "retro polygon budget".
- **Effects.** Explosions as expanding flat-shaded shards, laser bolts as stretched quads, a screen flash on hit, a white-out for smart bombs.

## 4. Core Gameplay

### 4.1 Flight (rail plus screen box)
- The level advances along a **rail** (forward path and speed) defined per level. The camera follows behind the ship with slight lag.
- The player moves inside a **bounded box** around the rail: X/Y offset, with banking and pitch tilt for feel.
- **Boost / brake** share one meter that refills over time. Boosting speeds up the rail; braking slows it.
- **Barrel roll** (double-tap bank or a dedicated button) has a short window that deflects enemy shots.
- Terrain and structure collision does shield damage and knocks you back.

### 4.2 Weapons
- **Laser tiers:** single, twin, plasma. Upgraded by pickups. Crashing drops one tier.
- **Charge shot:** hold fire to charge, lock on to the target under the reticle, release for a homing blast.
- **Smart bombs:** start with 3, pickups add more. Fired as a projectile that detonates at range or on contact: it clears the screen of small enemies and does heavy damage to large units and bosses.
- **Reticle:** two projected reticles at near and far depth, so aiming reads clearly.

### 4.3 Health, lives, checkpoints
- **Shield gauge** drains on hit. Enemy drops give **partial (small ring)** or **full (large ring)** refills.
- At zero shield you **crash**: lose a life, respawn at the last checkpoint, and lose a laser tier. At zero lives it's game over.
- **Checkpoint rings:** a **midway ring** around 50% of the level and a **pre-boss ring** just before the boss arena. Flying through one saves the checkpoint and gives a small shield refill.
- Wingmates lost before a checkpoint stay lost.

### 4.4 Level structure
- Target length **about 5 minutes** at normal speed.
- Each level is a timeline keyed by **rail distance**: spawn waves, terrain pieces, scripted crew events, rings and boss trigger.
- Each level has an environment preset: sky gradient, ground colour and pattern, fog and cull distance, prop set, music track.

## 5. Enemies

The initial set for the test level. All are low-poly and colour-coded by threat.

| Enemy | Behaviour | Drops |
|---|---|---|
| **Dart** | Small fighter that flies in formation across the screen. Fodder. | Occasionally a small shield |
| **Weaver** | Sine-wave strafer that fires a single aimed shot | Small shield |
| **Turret** | Ground-mounted, tracks the player, fires slow bright bolts | — |
| **Spinner** | Approaches head-on, spinning, and bursts into a radial spread when shot or at close range | — |
| **Gunship** | Mid-size, takes several hits, fires 3-shot bursts, can be charge-shot | Laser upgrade or bomb |
| **Ring carrier** | Rare. Flees across the screen and drops a full shield ring if killed | Full shield |

Enemy shots are slow enough to dodge, glow brightly and have clear silhouettes.

## 6. Test Boss: "Bulwark" (placeholder name)

A large capital ship that rises over the horizon at the end of the planet-surface level.

- **Health bar** at the top of the screen with the boss name.
- **Phase 1 (100–66%): Escort.** Hangar bays open and launch Dart waves. Broadside turrets (destructible) fire bursts. The **weak point** (reactor core) is exposed and **flashing** for a few seconds after each launch, then the armour closes.
- **Phase 2 (66–33%): Barrage.** Turrets are gone or ignored. The boss rolls and sweeps beam-style lines of shots, and Spinners are released. The weak point opens during the sweep cooldown.
- **Phase 3 (33–0%): Desperation.** Faster pattern cycling, Gunship escorts, a ramming lunge to dodge. The weak point flashes more often but for shorter windows.
- **Damage model:** hull hits do chip damage (about 10%). Weak-point hits do full damage. Smart bombs do heavy damage only while the weak point is open.
- **Death:** a chain of explosions, the hull breaks into flat-shaded chunks, a screen flash, then the level-clear tally.

## 7. Crew

| Role | Species | Name | Look | Personality | Voice |
|---|---|---|---|---|---|
| Player / lead | Brown bear | **Grizz** (callsign) | Old and greying at the muzzle, a scar over one eye, a broken tooth | Gruff, grizzled veteran in his later years. Ruthless leader, takes reckless risks, extremely talented pilot. | Gruff |
| Wingmate | Goose | **Lizzie** | Grey, orange bill, blue headscarf | Cautious, the mother of the bunch. Mild when you steal a kill, very grateful for a save. | Thin, snide |
| Wingmate | Raccoon | **Pedro** | Grey with a black mask, ringed ears and a white muzzle | The brains: analytical. Snide if you take his kill, thankful for a save. | Deep |
| Wingmate | Highland bull | **Maive** | Shaggy ginger fringe, wide horns, gold nose ring | Arrogant, blunt, doesn't take orders. Annoyed when you steal kills; on a save, "I had that myself". | Low, huffing |

About every eighth of a level, a wingmate either **chases** a target running from them (it comes over your shoulder, and you get a chance to hit it before they do) or **crosses the screen** being chased and shot at (shoot the pursuers and they're saved; every 3–4 seconds you don't, they take a hit). They also fly in and help you now and then. When you crash, one of them reacts ("NOOO!") as the ship bounces along the ground and blows up.

### Wingmate behaviour
- Wingmates fly AI paths ahead of or around the player and occasionally appear on screen.
- **Chase event:** a wingmate pursues an enemy ahead. If the player kills that enemy first, the wingmate makes an annoyed comm ("Hey! That one was mine!").
- **Rescue event:** a wingmate is chased by 1–3 enemies, with a comm plea and an on-screen marker. Each wingmate has hidden health; each event that isn't rescued in time drains it. At zero they comm out ("I'm hit! Pulling out!") and are **gone for the rest of the run**.
- Rescued wingmates thank you, and sometimes reward you (point a pickup at the player, for example).
- The level-clear screen shows each wingmate's status and kill count.

### Comms
- A low-poly **portrait** window slides in at the bottom of the screen with the name, a typewriter text line and **synthesised garble voice**: syllable blips with per-character pitch, timbre and speed.
- **Comms-in / comms-out** static chirps.
- A priority queue prevents overlap: rescue pleas beat banter.
- Lines come from a data table (event → list of variants per character) so they're easy to extend.

## 8. Audio (procedural synth)

- A small **chip-style synth** in `PolyGunner.Engine`: oscillators (square, pulse width, triangle, saw, noise), ADSR, pitch sweeps, simple filter, mixer, streamed to OpenAL.
- **SFX are defined as parameter presets:** laser, charge-up, charge release, bomb launch and detonation, explosion sizes, hit, shield pickup, ring pass, barrel-roll deflect "ting", comms in/out, garble voice, alarm, boss warning.
- **Music:** a small tracker-style sequencer (patterns, channels, tempo) that plays upbeat tracks defined in code or text. Tracks needed: star map, level, boss, level clear, game over.
- The structure leaves room to swap in recorded music or SFX files later.

## 9. Input

- **Primary:** Xbox-style gamepad through Silk.NET.Input.
- **Secondary:** full keyboard layout. Bindings are remappable and saved to a JSON settings file.

| Action | Gamepad | Keyboard (default) |
|---|---|---|
| Move | Left stick / D-pad | Arrow keys / WASD |
| Fire / charge (hold) | A | Space / J |
| Smart bomb | B | K |
| Boost | RT | L |
| Brake | LT | ; |
| Bank left / right (double-tap to roll) | LB / RB | Q / E |
| Invert Y | option | option |
| Pause | Start | Esc |

## 10. HUD and Screens

- **HUD:** shield gauge, lives, bomb count, boost meter, laser tier, hit counter, boss bar (in the boss fight), comms window, wingmate status icons.
- **Screens:** title, **star map** (stub: a node graph with one playable node and locked placeholders, route lines, environment preview), briefing card, in-level, pause, level clear (hits, wingmates, bonus), game over or continue.

## 11. Debug Tools (in the first build)

- Free-fly camera, wireframe toggle, render-pipeline toggles (section 3), triangle-budget meter.
- God mode, infinite bombs, set laser tier.
- Skip to midway ring, pre-boss ring or boss. Set boss phase.
- Trigger crew events on demand. Show colliders. Pause and frame-step.
- FPS and simulation-tick overlay.

## 12. Milestones

| # | Milestone | Done when |
|---|---|---|
| **M0** | Skeleton | Solution builds; Silk.NET window; GL 3.3 context; fixed-timestep loop; low-res FBO upscale; a flat-shaded spinning ship |
| **M1** | Flight | Rail camera, screen-box movement, banking, boost and brake, barrel roll, ground plane with props, pop-in |
| **M2** | Combat | Lasers and tiers, reticles, enemies (Dart, Weaver, Turret, Spinner, Gunship), shots, collision, explosions, shield, pickups |
| **M3** | Level flow | Distance-keyed level script, rings, crash and respawn, lives, smart bombs, charge shot, HUD |
| **M4** | Boss | Bulwark with 3 phases, hangar launches, flashing weak point, health bar, death sequence, level-clear screen |
| **M5** | Crew | Wingmate AI, chase and rescue events, comms system with portraits and garble voice, permanent loss |
| **M6** | Audio | Synth SFX for everything, sequencer with level and boss tracks |
| **M7** | Shell | Title, star-map stub, pause, game over, settings and rebinding, debug menu complete |

## 12a. Dogfight levels (design intent, not built yet)

Added in Round 4 as groundwork only. `LevelFile.mode` is `Rail` today; `Dogfight` is reserved, and the validator refuses it with "not yet supported".

- **Free flight, not rails.** A dogfight level is a bounded 3D volume of space (the space environment: stars, backdrop, no ground). The player and every other ship actually fly around in it, with full yaw, pitch and speed control, not a screen box on a rail.
- **Arena edge.** Reaching the boundary triggers a short cutscene that turns the ship round (a loop or U-turn the player doesn't steer), then control returns, pointing back into the fight.
- **Squad versus squad.** The player's four ships (lead plus three wingmates) against a rival squadron. Which side is "good" depends on who you're flying as. Rival aces have more HP, names, portraits and their own comms lines (taunts, reactions, retreats).
- **Everyone fights everyone.** Enemy craft dogfight the player *and* the wingmates; the wingmates fight back on their own. Shots hit whoever they reach, so ships can hit each other in the crossfire. The aim is to take the rivals out before they take your squad out.
- **Positioning matters.** Enemies come up behind you, and you can manoeuvre behind or around them in turn. Braking to force an overshoot, breaking off when hit and coming back round all carry over from the rail game.
- **Shared AI.** `TailBehaviour` (Round 4, §5a of the editor brief) is the seed of the dogfight AI. It's written against relative positions and speeds rather than the rail, so the same states (approach, tail, overshoot, veer off, re-acquire, disengage) can drive free-flight pursuers later. Each state change has a bark hook for rival taunts.
- Still to design: the free-flight camera and controls, arena size and edge cutscene, the radar or off-screen indicators, win/lose conditions, and how wingmates pick targets.

## 13. Out of Scope (for now)

All-range or free-roam modes, branching paths, multiplayer, recorded voice, external model files, story campaign beyond the stub, save slots, achievements.

## 14. Open Questions

- Grizz's proper name, the boss name, and the ship name. (Wingmates are decided: Lizzie, Pedro, Maive.)
- Game name and logo treatment beyond "PolyGunner".
- Scoring system: hit counter only, or points and medals per level?
- Difficulty modes?
- Target window and aspect: 4:3 letterboxed only, or a widescreen variant of the low-res target?
- Whether Linux and macOS builds matter early.
