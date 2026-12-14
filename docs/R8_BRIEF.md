# Round 8 brief: boss pilots, fog zones, eight new levels and their bosses

*Written 14 Dec 2026 from Gavin's brief, with the answers to the clarifying questions. This is the spec and the work
plan; `docs/HANDOVER.md` records what was actually built.*

## Decisions taken before starting

| Question | Answer |
|---|---|
| Where do the new levels go? | **Expand the graph.** All nine existing levels stay; the eight new ones become new nodes and branches. |
| Who is the "big bad"? | **Warlord Kragg** himself, piloting the **Fang Claw** at the end of **Fang Blockade**, the new campaign finale. |
| Which bosses get pilots? | **Optional, data-driven.** A pilot is a data block any boss can carry. Gorrak (Silverback), Kragg (Fang Claw) and the Fang aces (Fangship) ship with one; others can be given one in JSON or the editor. |
| How do fog zones work? | **Rail-segment zones** that blend in and out, using the existing banded distance fade (the retro look). |
| How is Fangship built? | **Dogfight mode plus a station** in the middle of the arena. Turrets make up its health bar; aces and drones join in waves; a tractor beam you boost away from. |
| Fang Blockade reactors | **Shoot the core, then an escape run.** If you don't kill it, you ram it at the end of the room and take a heavy hit. |
| Lunar's combiner | **5 parts, then a merge.** Legs, then arms, then torso. Each beaten part is disabled; once all are down they form the giant robot, whose weak points are its joints. |
| Delivery | Write the spec, then build the shared systems, then build every level. Done in one go while Gavin is away; smoke runs allowed. |

## Campaign route (11 stops per run)

```
Test Range
  -> Cinder Reach | Veil Nebula | ARBOREA
  -> Ironhold Belt
  -> Fang Ambush
  -> Tidecrest Sea | BRINE NEBULA
  -> FANGSHIP                  (dogfight + station)
  -> Neon Rain | Frostfang Moon | TERRA NOVA
  -> LUNAR | IGNUS
  -> Ashfall Crater            (no longer "the last run")
  -> DARK SPACE
  -> FANG BLOCKADE             (finale: Kragg in the Fang Claw)
```

Map bodies: Arborea (jungle planet), Brine (green nebula), Fangship (armada body), Terra Nova (ice planet), Lunar
(Selene, a cratered moon), Ignus (lava planet), Dark Space (a black nebula), Fang Blockade (reuses the unused "Kragg's
Armada" body). The bodies for Neon, Frostfang and Ashfall move east to make room.

---

## Systems

### S1 Boss pilots (`Crew/BossPilots.cs`, `Flow/BossPilotDirector.cs`)

- **Data:** `LevelFile.bossPilot` is optional:
  ```json
  "bossPilot": { "pilot": "Gorrak", "lines": { "Intro": ["..."], "Taunt": [...], "Hurt": [...], "Struck": [...], "Phase": [...], "Defeat": [...] } }
  ```
  - `null` means use the boss's built-in pilot (`BossPilots.DefaultFor(bossId)`), if it has one.
  - `pilot: "none"` silences it.
  - A cue with no lines falls back to the built-in lines.
- **Cues:**
  - `Intro`: as the fight starts.
  - `Taunt`: every 14–20 s, and when the boss lands a hit on the player.
  - `Hurt`: when the player knocks off another 15% of its health.
  - `Phase`: when the boss calls out a phase change.
  - `Defeat`: its dying line, at Critical priority, so it cuts in.
  - The fight's own WARNING banners still show.
- **Speakers:**
  - New pilot profiles that aren't selectable for the squad:
    - Gorrak: a silverback gorilla, voiced by a deep Brock-style voice.
    - Kragg: the existing komodo dragon portrait and voice.
  - `Roster.Profile` knows them, so the comms window shows them on the hostile red window.
- **Runtime:** a pure `BossPilotDirector` watches `BossFight` (started, health, callouts, player hits, defeat) and
  says lines on the squad's comms channel, with a cooldown.
- **Editor:** the Level tab's Boss section gets a "Pilot" combo (Default / None / Gorrak / Kragg / Vex...) and a text
  box per cue.
- **Validator:** warns about an unknown pilot id and errors on a line over 90 characters.
- **Fang aces** in Fangship use the existing `AceLines` plus new cues for joining the fight.

### S2 Fog zones (`Data/FogZone.cs`, `World/FogField.cs`)

- **Data:** `EnvironmentData.fogZones`, each zone `{ at, length, ramp, colour, visibility, darken }`. Visibility is
  the distance at which things are fully fogged.
- **Runtime:** `FogField.At(distance)` blends the level's own fade toward the strongest zone, by ramp.
  - The scene uses the result for the distance fade colour and range, and for the draw limit (cull = visibility).
  - It also sets the clear colour.
  - When a zone is more than half in, the sky dome and backdrop fade too, so a dense bank swallows the sky.
- **Bosses** can push a fog override (Squid's murk, Phantom's darkness) through `BossEnemy.FogOverride`.
- **Editor:** the Environment tab has a list of fog zones (add/remove, at, length, ramp, colour, visibility). The
  zones show as bands in the overview strip.

### S3 Telegraphed strikes (`Enemies/Telegraph.cs`)

A shared hazard. It warns first (a blinking glow outline), then strikes.

- **Shapes:** `Line` (a thrown tree's path, at an angle across the screen), `Half` (left/right/top/bottom), `Quadrant`,
  `Disc` (a comet's landing spot) and `Ring`.
- **Strike:** it deals contact damage while active if the player is inside the shape at the strike depth.
- **Used by:**
  - Gorrak's tree throw
  - Nautiloid quadrant strikes
  - Lunar comets and lava waves
  - Phantom's nova laser (a disc in the middle of the screen)
  - Fang Claw's warp beam (screen halves)

### S4 Pull hazards (`EnemyContext.PullPlayer`)

Enemies can tug the player's box offset each step (summed by `CombatWorld` and applied through
`PlayerShip.Nudge`).

- **Black hole:** pulls within 26 units. The event horizon does 20 damage and spits you out.
- **Space whale:** a solid, harmless body you steer round.
- **Dogfight tractor beam:** pulls in world space in `DogfightWorld`.

### S5 Enclosed stations (`Data/StationZone`, `World/StationTunnel`)

- **Data:** `placements.stations`, each `{ at, length, seed, gates }`.
- **Builder:**
  - Puts tunnel sections (floor, walls and roof, lit strips, ribs) around the flight box.
  - Lays out the station's gates and shutters (existing obstacles, sized to the tunnel) and turret and launcher waves.
  - Ends in a **reactor** room.
  - Removes tail chasers inside.
- **Reactor** (`Enemies/Reactor.cs`):
  - 24 hits.
  - Killing it starts a **meltdown**: "GET OUT!" with a countdown, alarms, the tunnel exploding behind the player, and
    debris falling ahead.
  - Not killed by the far wall: the ship rams it, which kills it and does 30 damage.
- **Collision:** walls and roof are solid props (prop collision as hangars).

### S6 Boss-driven environment (`BossEnemy.EnvironmentOverride`)

The Terraformer swaps between four environments mid-fight: ice, magma, water and green.

- The scene rebuilds the environment renderer behind a white flash.
- Each override carries its own ground colours, sky, weather and fog.

### S7 Darkness and reveal

- The Phantom is drawn only while `Visible` is set: its cloak, plus a brief shimmer when hit.
- Player shots light it: point lights already exist in dark levels; it sets `Light` while lit.

---

## Levels and bosses

Every level:
- has a Hale / lead / villain briefing
- reuses existing music tracks unless it says otherwise
- ends with its boss's own theme from the existing set

### L1 Arborea: over the jungle canopy, the **Silverback**

- **Look:** a `Jungle` environment preset.
  - Deep green patchwork ground with green haze.
  - `Canopy` scatter: a dense floor of crowns just under the flight box.
  - `TallTree` props: trunks with crowns that rise through the box and must be flown round.
- **Enemies:**
  - **Canopy Lurker:** rises out of the treetops ahead (leaves burst), then either flies at you or hovers and shoots.
    3 hits.
  - **Jump Mine:** a glinting marker that shimmers in the canopy (the rough indicator). When you near it, it leaps up to
    your height and bursts into a plasma ring. Shoot the marker to clear it.
- **Silverback** (grey/red gorilla mech, Gorrak piloting):
  - **Leap:** jumps about the screen between canopy perches.
  - **Fist rocket:** fires a fist at you on a chain, which then retracts. You can't hurt it.
  - **Tree throw:** uproots a tree. A `Line` telegraph shows the throw path across the screen, then the trunk flies
    along it.
  - **Barrage:** faces you, chest open, and fires missiles from two shoulder launchers. **The launchers are the weak
    points**, and only exposed in this phase.
  - **Two-launcher rule:** destroying one launcher early ends the phase and starts it again. Health is the two
    launchers; both must go down, so you face the barrage at least twice.
  - **Pilot:** Gorrak.

### L2 Brine Nebula: an ocean in space, the **Squid**

- **Look:** a green nebula with no ground. Murky fog zones cover most of the level (visibility 70–110), with clear
  gaps.
- **Enemies:**
  - **Fish ships:** schools of 4–6 small darting fighters that swerve together. 1 hit each.
  - **Space whale:** harmless, huge and solid. It drifts across a third of the screen; steer round it.
  - **Space shark:** lurks far ahead (a faint silhouette in the fog) for 3 s. Then it bares its jaws (a red glow) and
    charges straight down your current line. Move off it; once past, it's gone. 8 hits to kill early.
- **Squid** (a robot squid in the fog):
  - Cloaked by the fog: it sets the fog to visibility 60.
  - **Tentacle lash:** a tentacle sweeps across the screen. Dodge over or under.
  - **Nautiloid barrage:** four quadrant `Quadrant` telegraphs light up one after another, and nautiloid missiles hit
    each in turn. The safe quadrant changes.
  - **Ink:** a burst that briefly blacks out the view around you.
  - **Weak point:** its eye, open after each barrage. Three cycles; the third adds plasma rings.

### L3 Fangship: dogfight around a station, with the **Fang aces**

- **Arena:** Dogfight mode.
  - The **Fang Station** (a hub, ring and spikes) stands at the arena centre. It's solid: crashing into it does damage.
  - **10 turrets** on its surface fire at you within 160 units. The health bar is the turret total, shown as
    "STATION n TURRETS".
- **Reinforcements:**
  - **Fang aces** join one at a time as turrets fall (after 2, 4, 6 and 8 are down), each announcing themselves.
  - **Drones** (2-hit fighters) launch from the hangar every 25 s.
- **Tractor beam:** every 30 s or so the station locks on.
  - A blue cone, with the warning "TRACTOR BEAM - BOOST AWAY!".
  - The ship is pulled toward the hub. You get 1.2 s of grace to turn, then boost away from it to break free.
  - Reaching the hub does 30 damage and throws you out.
- **Win:** every turret destroyed. The station blows; any aces left retreat.
- **Squad:** your wingmates fly as in Fang Ambush.

### L4 Lunar: the comet moon, the **Combiner**

- **Look:** a grey cratered moon at night with an earthrise backdrop.
  - Boulders and craters (hills).
  - **Comet strikes:** a falling streak with a `Disc` telegraph on the ground ahead and a projected trail. Impact
    craters do blast damage.
- **Enemies:** a gauntlet of earlier enemies, including the stealth ship, missile tank, helicopter, splitter, robot,
  missile asteroid and butterfly.
- **Combiner** (5 vehicle parts, then the giant):
  1. **Legs:** two tread-tanks that ram and fire shells.
  2. **Arms:** two jets that strafe and fire missiles.
  3. **Torso:** a heavy gunship that fires plasma rings and lasers.
  - Each part has its own health. When beaten it is *disabled* and flies off to the assembly point.
  - **Merge:** a short cutscene in which the parts assemble ahead into the giant robot.
  - **Giant robot:**
    - **Joints:** shoulders, hips and a chest core. Each joint is a weak point open between attacks.
    - **Attacks:** a fist slam (a `Disc` telegraph), eye beams (a `Line`) and a comet call-down.
    - **Win:** chest core down.

### L5 Terra Nova: snow and gates, the **Terraformer**

- **Look:** a snowy planet by day. Snow weather, boulders and hills.
  - Neon Rain-style **gate walls** (shoot gates, cycle gates and shutters).
  - **Snowstorm** fog zones at three points.
- **Enemies:** typical enemies, including darts, weavers, turrets, missile tanks, butterflies, helicopters and bomb
  tanks.
- **Terraformer** (a huge drilling platform on legs) goes through 4 phases, each changing the whole environment:
  1. **Ice:** ice-spike walls rise (shutter-like) and it fires frost shards. Spawns phoenix-style ice birds.
  2. **Magma:** lava ground, lava plumes erupt under you, lava streams. Spawns dinos.
  3. **Water:** ocean ground and water spouts. A tidal wave (`Half` telegraph) runs across.
  4. **Green:** grass ground, vines whip (`Line`) and seed pods burst. Spawns butterflies.
  - **Weak point:** its core vents open after each phase's attack round. A quarter of its health each phase.

### L6 Dark Space: black fog, the **Phantom**

- **Look:** space, Darkness 0.9, and black fog zones.
  - Asteroids and **derelict ships**: drifting hulks to fly round.
  - **Black holes:** they pull you in if you get close. Touching the horizon hurts.
- **Phantom:** cloaks and blacks out the lights.
  - **Revealed:** while cloaked it's invisible, but every player shot near it lights it up briefly. Hits still land.
  - **Black holes:** it generates black holes across the screen.
  - **Weak point:** exposes its core for a window. Four phases, each with more black holes.
  - **Nova laser:** a charging glow in the dark at screen centre (`Disc` telegraph with a charging effect), then a big
    beam down the middle. Get to the edges.

### L7 Ignus: molten planet, the **Lava Crab**

- **Look:** lava ground with **red haze** fog zones.
  - **Lava plumes** (existing).
  - **Fire rings:** rings of fire ahead. Thread the hole, because the burning rim hurts.
  - **Lava waves:** a wall of lava runs along the ground covering the left or right half of the screen (`Half`
    telegraph). Climb over it or switch sides.
- **Enemies:**
  - **Firebirds:** burning phoenix variants that leap out of the lava.
  - **Lava leapers:** ships that burst out of the lava, arc up and dive.
  - Dinos.
- **Lava Crab** (half sunk in lava):
  - **Lava spout:** lava streams.
  - **Claw lash:** one claw sweeps across the screen. **The other claw is vulnerable** during the lash.
  - **Single claw:** once one claw is destroyed, the remaining claw is vulnerable after each lash.
  - **Head:** with both claws gone, the head is exposed.
  - **Lava waves:** it sends them down one half of the screen.

### L8 Fang Blockade: the finale, the **Fang Claw** piloted by Kragg

- **Approach:** an armada (capital ships, fighters, chasers in the open stretches).
- **Three stations** (S5), each an enclosed tunnel run with no tail chasers.
  1. Shoot gates and turrets.
  2. Cycle gates, shutters and crossbars.
  3. All of these, plus missile launchers.
  - Each ends in a reactor and the escape run.
- **Fang Claw** (Kragg):
  1. **Turret assault:** faces you and closes in, opening turrets one cluster at a time. Each turret is vulnerable
     *while firing*.
  2. **Broadside:** turns side-on and fires missile launchers, which are the weak points.
  3. **Warp beam:** turns around. A warp beam covers half the screen at a time (`Half` telegraph, alternating). The
     engine core (the weak point) opens while it fires.
  - Kragg taunts throughout. His dying line ends the campaign.

---

## Work order

1. The spec (this file).
2. Systems S1–S7 with tests.
3. Levels with bosses, each a commit:
   Arborea/Silverback, Brine/Squid, Ignus/Crab, Dark Space/Phantom, Terra Nova/Terraformer, Lunar/Combiner, Fang
   Blockade/Fang Claw, then Fangship (dogfight).
4. Campaign graph, briefings, editor palette and validator, regenerate `campaigns/Default`.
5. Smoke runs and screenshots (`docs/screenshots/r8/`), the handover, DECISIONS.

Every number is a first guess, as in earlier rounds.
