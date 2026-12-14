# PolyGunner: Handover

*Updated 15 Dec 2026 (release 1.0.0 below); first written after Round 4 ("the Game Maker", `docs/EDITOR_BRIEF.md`). Read it with `docs/BRIEF.md` (the game's
design), `docs/EDITOR_BRIEF.md` (the editor's) and `docs/DECISIONS.md` (every judgement call made while you were away).
`docs/R4_PROGRESS.md` is the phase-by-phase log.*

## Release 1.0.0: icon, installer, sharing, docs (15 Dec 2026)

- **Version 1.0.0** (`Directory.Build.props`). Release builds are WinExe (no console); Debug keeps the console.
- **Icon:** `tools/icon/make-icon.ps1` draws it (fighter over a checker floor under a reticle) into `src/PolyGunner/Assets/`:
  - `PolyGunner.ico` is the exe, installer and file-association icon;
  - `window-icon-*.rgba` are embedded and set on the window by `PolyGunnerApp.SetWindowIcon`.

  `make-installer-art.ps1` draws the wizard bitmaps in `installer/`.
- **Installed layout:** `CampaignLocator` has two roots.
  - `ShippedCampaignsRoot`: the repo's `campaigns/` in a dev checkout, else `<exe>/campaigns`, which is read-only once installed.
  - `CampaignsRoot`, which the editor opens and saves in: the repo in a dev checkout, else `Documents\PolyGunner\Campaigns`.
  - `EditableDefaultFolder()` copies Default there on the editor's first run.
- **Sharing:** `CampaignPackage` (`.pgcampaign` = zip of the campaign JSON).
  - In the editor: **File > Share campaign...** and **Import campaign...**.
  - `PolyGunner.exe file.pgcampaign` imports the file and opens it in the editor; `--play file.pgcampaign` plays it from the file.
- **Export** names the exe after the game (`GameExporter.ExeNameFor`). Builds and exports carry LICENSE, THIRD-PARTY-NOTICES.md and `licenses/`.
- **Release:** `publish.bat` / `build/publish.ps1` runs the tests, publishes self-contained to `artifacts/app`, and compiles `installer/PolyGunner.iss` into `artifacts/PolyGunner-Setup-1.0.0.exe` (with a SHA-256 file). The installer:
  - installs per user, with no admin;
  - adds Start menu **PolyGunner** (`--play`) and **PolyGunner Editor**;
  - registers `.pgcampaign` with Open (editor) and Play verbs.
- **Docs:**
  - `README.md` is rewritten: editor-first, with influences and a non-affiliation statement.
  - `docs/EDITOR_GUIDE.md` is new.
  - `docs/images/` holds the screenshots for both.
- **Screenshots without stealing focus:**
  - `POLYGUNNER_EDITOR_SHOW` opens the editor on a view, e.g. `page=galaxy`, `level=ignus;tab=briefing`, `dialog=share` (or export, import, saveas, open).
  - Captures use `PrintWindow` on the game's window, and keys are posted to it with `PostMessage`. Nothing touches the foreground window or the real keyboard.
- **Tests:** 689.
## The squad is whoever the player picks (14 Dec 2026)

- **The level title strap** reads "<LEAD> SQUADRON - ALL WINGS" with the lead's name. It was hard-coded "GRIZZ SQUADRON".
- **Crew events and assists** can be written for a **squad slot** instead of a pilot: `"Lead"`, or `"Wingmate 1"` to `"Wingmate 3"` (`SquadSetup.Slots`). `Squadron` hands each cue to whoever flies that slot (`SquadSetup.Resolve`).
- **The shipped campaign** writes all its crew events for slots, so its chases and rescues suit any squad. The old "isn't one of the wingmates" warnings are gone.
- **Named pilots still work**, with a stand-in as before.
- **Editor:** the Who choice lists the three slots first, then the named pilots. The viewport draws the ship of whoever fills the slot, tagged with the slot number.
- **Tests:** 677.
## Release clean-up: names, characters, voice and story (14 Dec 2026)

**Why:** a check for anything too close to Star Fox or Starwing (or anyone else's IP) before release.

**What changed:**
- **The Grizz squad** (formerly Wolf, a grey wolf with an eye patch, leading a chameleon, a boar and an ape) matched Star Fox 64's Star Wolf team. It's now:
  - **Grizz**, an old brown bear (greying muzzle, scar, broken tooth). His lines are unchanged except "Ready to hunt", which is now "Ready to maul something".
  - **Lizzie**, a grey goose in a blue headscarf.
  - **Pedro**, a raccoon.
  - **Maive**, a shaggy highland bull with a nose ring. She has a new low, huffing voice, and her ape calls are gone.
  - Old campaigns that say `"Wolf"` still load as Grizz.
  - Portraits: `docs/screenshots/r8/ip-portraits.png`.
- **Kong / Kongbot** (Donkey Kong, King Kong) are now **Gorrak / SILVERBACK**. The boss id is `silverback`.
- **Aquas Nebula** (a Star Fox 64 planet) is now the **Brine Nebula** (`brine-nebula`).
- **Hyper lasers** (Star Fox 64's name) are now **Plasma lasers**, in code (`LaserTier.Plasma`) and on the HUD.
- **Kragg** is a cyborg komodo dragon, not a crocodile, to keep clear of King K. Rool. The portrait is recoloured and talks with a forked tongue.
- **"Smash" lines** for Krunch and Gorrak are now "crush" and "stomp", to keep clear of "Hulk smash".
- **Trademarks:** "Super FX", "SNES" and "Starwing" are gone from the code, README and docs. The resolution preset is now "16-bit 256x224".
- **Ship computer voice:** regenerated with **eSpeak NG** (GPL program; its output is ours to ship). Microsoft's David voice is gone from the pipeline, because voicegen mixed 20% of the source voice into every clip. `tools/voicegen` is updated. **They need a listen.**

**Story sweep:**
- **Test Range** sets the stakes (Kragg's Fangs raiding the frontier).
- **Veil** names Kragg's supply route.
- **Tidecrest** is no longer "his last card" or "one last time": it's the fleet's rearguard.
- **Brine Nebula** says the Fangs' carrier lies beyond it.
- **Fangship** talks about vents, not guns, and explains that the Fang aces survived the belt and are aboard.
- Talon, Gnash, Krunch and Vex are **named in the briefings** where they pilot bosses: Terra Nova, Lunar, Ignus and Dark Space.
- **Ashfall** is no longer "This is it": it's Kragg's last weapon, and the Hydra's fall leads on to his flagship.
- A **campaign epilogue** (`campaign.json` `epilogue`, editable in the editor's Campaign settings) shows on the CAMPAIGN COMPLETE screen. It reads "Kragg has fallen. The Fangs are scattered, and the frontier is free. Well flown, squad."
- Stale "finale" comments on Tidecrest and the Robo Warrior are fixed.
- **Tests:** 675 (new: the epilogue fits the screen, only the finale talks like the last mission, old "Wolf" saves still load).

**Still open:**
- Listen to the new voice clips.
## After Round 8: second round of feedback (14 Dec 2026)

**Crab claws couldn't be hit.**
- **Cause:** a claw's hit sphere sat on the shoulder it pivots on, while the pincer you aim at is drawn about 9 units up and out along the arm.
- **Fix:** enemies now have a `HitCentre`, and `WeakPoint.HitOffset` puts it where the part is drawn, turning with the part. Shots, charge splash and the plain-laser test all use it.
- The crab's claws meet shots at the pincer (sphere 3.8, was 2.8).

**Squid** is a bit tougher: eye 80 (was 60), tentacles 10 (were 8).

**Fang Claw's missile launchers** are easier to spot:
- They were on the flank facing *away* from you broadside on, so only their tips showed. They're now on the near flank.
- They're chunky pods with yellow hazard bands, a beacon and glowing orange tube mouths.
- Hit sphere 3.4 (was 2.4).

**Fangship fights:** at most 4 rival ships in the air at once, aces and drones together (`DogfightWorld.MaxRivalsFlying`). An ace whose turn comes waits in the bay for a free slot; drones never take a slot an ace is waiting for.

**Combiner** parts doubled: limbs 28 (were 14), torso 48 (was 24). Joints are unchanged at 16.

**Phantom:**
- **The nova works like the Fang Claw's warp beam:** it fixes on where you are (ring marker), the core opens 1.3 s before, and a thin beam lances down through the ring. The core stays open 1.6 s after.
- The flash is softer (0.3, was 0.55).
- **The black holes and the nova never overlap.** The nova waits until every hole has gone past.
- Holes close in faster (16 u/s, was 11) so that wait isn't long.

**Galaxy map** re-laid as clean columns:
- One column per campaign tier, 34 apart (× 1.15 spread).
- Branches fanned out about 35–40 apart in depth.
- The decorative armada and Thule are moved out of the way.

**Tests:** 672 (new: the claw's pincer hit point, black holes pass before the nova, never more than 4 rivals).

**Seen on screen:** the launchers, the nova following the holes, and the map's start view.

**Not seen on screen:** the crab claws taking laser fire in game (only the tests check it), and the map mid-campaign.

## After Round 8: your play-test feedback (14 Dec 2026, done while you were away)

`dotnet build` 0 warnings, **669/669 tests**. Smoke-run and screenshotted (`docs/screenshots/r8/fb-*.png`). Committed locally on `develop`, not pushed.

**Bosses only took charged shots (fixed for every boss).**
- **Cause:** a bolt hit the first enemy sphere in the list it crossed. A boss's armoured body is listed before its weak points and its sphere surrounds them, so plain lasers glanced off the hull even when they passed through an open weak point. Charged shots only worked because their splash reached the weak point.
- **Fix:** `CombatWorld.StruckBy` picks the nearest thing on the bolt's path that can be hurt; armour stops it only if nothing open is in the way. If a bolt is about to meet armour with an open part just beyond it inside that armour's sphere, it flies on to the part.
- **New test:** `TheBoss_FallsToPlainLasers` fights all seven Round 8 bosses with nothing but aimed single lasers. Against the old code, 6 of the 7 can't be beaten.

**Telegraphs are quiet now** (`TelegraphStyle`). Warnings are a thin dashed line, four corner marks or a thin ring, in darker red, mostly dim with a short blink. Each warning gets one of three styles:
- **Marker** (the default): the warning vanishes when it strikes, because the thrown tree, nautiloid or rock *is* the strike.
- **Beam**: used for real beams and blasts (the Combiner's eye beams, the warp beam, the nova).
- **Hidden**: no warning at all where the thing coming at you is warning enough (ice slab, water column, vines).

**No more half-screen red barriers.** A test checks that no boss uses a half-screen strike.
- **Magma crab:** the throwing claw flings a burning rock at where you are (a 3.8 ring to dodge, not half the screen).
  - The raised claw stays open about 4.1 s (was 2.4); a lone claw stays open 3.6 s after a throw.
  - The head stays open 6.5 s (was 4.5).
- **Lava waves:** keep their rolling wave, without the red overlay. Go over them.
- **Terraformer:** the ice wall is now a slab at your height (climb or dive) and the water wall a column where you are (slip sideways).
- **Combiner:** the stomp shockwaves are plasma rings instead.
- **Fang Claw:** the warp beam is aimed at you with a ring marker, then a thin beam fires from the drive. The core stays open 1.2 s after.

**Phantom:**
- **Black holes** now drop from its hull and come at you: they close in at 11 u/s, drifting toward where you were (bending slowly after you). Keep moving.
- **The nova actually fires.** The core opens 1.3 s before it goes off and stays open 1.6 s after. The blast bursts through the marked ring, the screen flashes, the dark lifts, and its light falls on everything (`BossEnemy.ScreenFlash`).

**Silverback** has treetops under him: the canopy floor (no tall trees) carries on 9000 past the goal under any boss fight in a canopy level (`ZoneScatter.CanopyFloor`).

**Jump mines** moved from Arborea to Lunar, half buried in moon dust (a grey mound with a blinking light). They kick up sparks when they jump. Arborea gets lurkers, darts and a helicopter in their place.

**Reactors:**
- They take 12 hits (were 40).
- Each station has one shoot gate on the way in (was two), so the run at the reactor is clear.
- A test checks the clear run allows 1.5× the hits needed at five taps a second.

**Fangship:**
- **No turrets.** The station's weak spots are ten reactor **vents** (armoured collars round glowing slats), 10 hits each, and they never fire.
  - Renamed throughout (`StationVent`, `VentDown`, "VENT DOWN n/10").
- The threats are the aces as they launch, drones (2 per wave, every 30 s, at most 4) and the tractor beam (every 34 s).

**Combiner giant** rebuilt as a hero mecha:
- A broad white V-chest with gold plates round a glowing core.
- A helmet with a gold V-fin and visor.
- Big red pauldrons with spikes, armoured forearms and heavy fists.
- Swept wings with jets.
- A waist skirt, gold knee guards and heavy blue boots.
- The joints sit where they did.

**Galaxy map:**
- The default galaxy is spread out 1.4× (`DefaultCampaign.GalaxySpread`; bodies keep their size).
- The camera eases in to frame just where you are and the routes on offer, or, while you fly, just that leg.
- Routes and nodes that aren't options now are drawn very faint.

**New debug key:** Insert, in a level, knocks 12 off everything that's open to fire (handy for reaching a boss's later stages).

**Not seen on screen:**
- The reactor run.
- The Terraformer's new slab and column.
- The Fang Claw's new beam.
- The galaxy map mid-campaign (only at the start).

**To check by feel:**
- Whether the quiet markers are now too quiet (the crab's ring is very faint).
- The black holes' speed.
- The nova flash's strength.
- The Combiner giant is small at its fighting distance.

## Round 8: eight new levels, seven bosses with pilots, fog, the Fangship, the Fang Blockade finale (14 Dec 2026, done while Gavin was away)

`dotnet build` 0 warnings, **656/656 tests**. Smoke runs done (you OK'd launching and screenshots this round); see "Seen on
screen". Every number is a first guess. Committed locally on `develop` in phases (`c119df5` … the docs commit), not pushed.

**Your answers to the brief's questions** (all the recommended option):
1. The new levels expand the galaxy graph (nothing replaced): 17 nodes.
2. Kragg flies the Fang Claw in the Fang Blockade, which is now the finale.
3. Boss pilots are optional and data-driven: Gorrak, the Fangs and Kragg have one now; any boss can be given one in JSON or the editor.
4. Fog is per rail stretch (fog zones) and blends in and out.
5. The Fangship is a dogfight round a station.
6. The Fang Blockade flies into stations, shoots the reactor and escapes.
7. Lunar's Combiner fights as five parts, then merges into a giant.

**Galaxy** (`DefaultCampaign.cs`, `DefaultCampaignRound8.cs`):
- Test Range → Cinder / Veil / **Arborea** → Ironhold → Fang → Tidecrest / **Brine Nebula** → **Fangship**.
- Fangship → Neon Rain / Frostfang / **Terra Nova** → **Lunar** / **Ignus** → Ashfall.
- Ashfall → **Dark Space** → **Fang Blockade** (the last stop; Ashfall's lead line now points at Kragg's flagship).

**Systems** (`Data/FogZone.cs`, `Enemies/Round8Hazards.cs`, `Crew/BossPilots.cs`, `Flow/BossPilotDirector.cs`):
- **Fog zones** (`environment.fogZones`): `at`, `length`, `ramp`, `colour`, `visibility`, `darken`. Inside one, everything fades into the colour by `visibility` units, in the level's hard bands. Bosses can bring their own fog (`BossEnemy.FogOverride`): the squid's murk and ink, the Phantom's dark.
- **Telegraphs:** a blinking outline slides in from ahead, then fills and strikes. They're shared by thrown trees, nautiloids, tentacles, lava waves and beams. Shots pass through.
- **Black holes:** they pull the ship in, and touching the horizon hurts and throws you out. They can't be destroyed.
- **Boss pilots** (`bossPilot`: `pilot`, `lines` per cue): they announce, taunt, react to landing hits, growl as health falls, call phase changes and give dying words.
  - Default pilots: Silverback → Gorrak, Terraformer → Talon, Combiner → Gnash, Lava Crab → Krunch, Phantom → Vex, Fang Claw → Kragg.
  - The squid has no pilot.
  - A level can choose another pilot, Nobody, or override any line.

**New enemies and hazards** (`Enemies/Round8Enemies.cs`):

| Kind | Level |
|---|---|
| Canopy lurker, jump mine | Arborea |
| Fish ship, space whale (harmless, eats shots), space shark | Brine Nebula |
| Comets | Lunar |
| Fire rings, lava waves, firebirds, lava leapers | Ignus |
| Black holes, derelicts | Dark Space |
| Station reactors and drones | Fang Blockade |

**Bosses** (one class each in `Enemies/`):

| Boss | Level | How it plays |
|---|---|---|
| **Silverback** | Arborea | Leaps about the treetops, fires its fists, hurls trees along telegraphed lines, then opens its two shoulder launchers (the weak points). Losing one restarts its round; the second time, finish it. |
| **Abyssal Squid** | Brine Nebula | Nautiloids strike the four screen quarters in turn, then its eye opens. Tentacle lashes along marked lines (shoot a tentacle to sever it), ink that thickens the murk, and fish ship schools. |
| **Terraformer** | Terra Nova | A ring round a core that reshapes the world four times (ice, magma, ocean, grassland), each with its own attacks. The core opens after each round. |
| **Combiner** | Lunar | Legs, then arms, then torso fight in waves. Beaten parts drift back dark; when all five are down they lock into a giant whose shoulder and hip joints open in pairs. |
| **Magma Crab** | Ignus | Half sunk in lava. One claw lashes its half of the screen while the other is raised and open. Then the head comes up after each spout. Lava waves throughout. |
| **Phantom** | Dark Space | Invisible except where shots light it up. Opens black holes and charges a nova laser; its core glows while charging, and the core moves each quarter. |
| **Fang Claw** | Fang Blockade | Kragg's flagship turns each face in turn. Nose: three turrets open while firing. Broadside: two launchers and drones. Stern: a half-screen warp beam with the drive core open. |

**The Fangship** (`Dogfight/FangStation.cs`; level `dogfightGoal: Station`): a dogfight round a spinning station (hub plus ring).
- **Health:** its 10 guns are its health bar; each one fired upon goes down after 12 hits.
- **Aces:** they start aboard and launch from the bay as guns fall (after 2, 4, 6 and 8).
- **Drones:** waves of 3 every 25 s, at most 6 flying.
- **Tractor beam:** every 30 s it charges for 1.6 s, then locks on and reels you in.
  - **BOOST AWAY!** shows a 1.2 s grace bar. Boost inside it and you break free.
  - If you don't, you're slammed into the hull for 30 damage.
- **Win:** destroy the last gun.
- **Hull:** bumping it hurts like the ground and bounces you off, up or down out of the ring's plane.

**The Fang Blockade:**
- A straight rail with three enclosed stations (`Station` prop) at 14%, 43% and 70%.
- In each station, a reactor's spinning cage throws plasma rings. Kill the core and the station starts to blow, so get out down the escape run.
- If you reach the reactor while it's still standing, you ram it: it blows and takes a big bite out of your shield.
- No tail chasers inside stations. Armada and derelict zones between them.

**Editor:**
- In Dogfight mode the Inspector has a **Dogfight goal** setting.
- The boss section has a **Pilot** combo (the boss's own / Nobody / any pilot) and per-cue line overrides.
- A **Fog zones** header lets you add, edit and remove zones.
- Tall trees and stations have meshes in the viewport.

**Validator:**
- Errors: unknown pilot, pilot line over 90 characters, bad fog numbers.
- Warnings: unknown cue, dogfight goal on a non-dogfight level, a station past the goal, a station on a rail bending more than 15°, tail chasers inside a station.

**Smoke-run fixes:**
- The squid and the Phantom were hidden inside their own fog (they sit 70–80 ahead, but their fog shut out everything past 50–78). Their fog now reaches 100–130, and the level fog zones were thinned to 80–100 to match.
- Terra Nova's snow fog is a greyer white so the HUD stays readable.
- The **SHIELD LOW** warning now drops below a boss bar instead of printing over the boss's name (this affected every boss).
- Flying into the Fangship's hull now glances you off. It used to ping-pong you between the hub and the ring until you died.
- The tractor beam is half as wide.
- The tractor lock no longer triggers a misleading "bandit on your six" call.

**Seen on screen** (`docs/screenshots/r8/`):
- Arborea's canopy and tall trees; Silverback landing and throwing a tree, with Gorrak on the radio.
- The squid with its eye open and the nautiloid quarter telegraphs.
- The Fangship with the beam locked, BOOST AWAY! and drones launching.
- The Terraformer in its ice world with Talon.
- Lunar's surface; the Combiner's legs, with Gnash.
- Ignus's lava; the Magma Crab with a claw open, with Krunch.
- Dark Space; the Phantom lit up, with Vex.
- The Blockade: a station tunnel, the reactor core, the reactor blowing.
- The Fang Claw, with Kragg.

**Not seen:**
- A boss beaten by hand (the tests do that for all seven).
- The Combiner merging.
- The Terraformer's later worlds.
- An escape run all the way out.
- The Fangship's aces launching.
- The new boss themes being heard.

**Assumptions to check:**
- All the numbers.
- Fog thickness: it's easy to make fog that hides what you need to see.
- Whether the Phantom is too hard to find.
- How much the reactor ram hurts.
- The tractor beam's 1.2 s grace window.
- The Fang Claw looks small at its fighting distance.

## After Round 7: rebalancing, the hangar scramble, three tense tracks, the bioweapon finale (5 Dec 2026)

`dotnet build` 0 warnings, **591/591 tests**. Not watched in-game yet (you were running the game, so no smoke runs that would steal focus): run `--launch` to see the scramble.

**Rebalancing**
- **Rocks and skyscrapers in the path** (`ZoneScatter.Boulders` / `Skyscrapers`) are smaller (7.5–10.5 wide) and sit 4.5–7 off-centre, so one side always has more than half the box clear. In-path rocks come every fourth row (was third). Side rocks and towers keep their inner face outside the box. Hills sit 6 further out, so only their low base reaches in (go over).
- **Dino:** its jaw stays open about 3.5 s per attack (a longer roar, then panting after the lava stream). The mouth takes 5 hits (was 8) and is bigger. It attacks every 3.5 s.
- **Battlecruiser deck run:** guns on every other section for the first third, one per section to 70%, two per section only for the last stretch to the trench.
- **Wingmates** who make it home are fully repaired for the next mission (`RunState.ClearLevel`). The clear screen says REPAIRED. Shot-down ones still sit one out.
- **Chased wingmates** are safe for 2.5 s. In the rescue event the bandits hold fire until then (`RescueEvent.GraceSeconds`). In the dogfight, hits on a squad wingmate don't land until a rival has sat on its tail for `DogfightTuning.ChaseGraceSeconds`.
- **Test Range** ends at 78% of the old goal (`DefaultCampaign.ShortenToGoal`); waves past the new goal are dropped.
- **Training Bot:** 54 core hits (was 36), a 4.5 s window (was 5), drops every 1.3 s, 12-ball rings. Every 3.8 s it hurls a crate back at you (`ThrownCrate`: 2 hits to smash, 14 damage if it hits); from half health it throws two, aimed either side of you.

**Hangar scramble** (`Scenes/LaunchScene.cs`, meshes `Meshes/HangarBayMeshes.cs`). Before the first mission of a run, after the briefing:
- A klaxon sounds and "SCRAMBLE!" flashes. The squad lifts off the deck of the carrier's launch bay and taxis in formation, the lead at the back. The camera circles them while the blast doors part.
- At 7.2 s the camera swings in behind the lead. The wingmates boost out 0.6 s apart, then the lead boosts last and the camera chases it out of the mouth into a white flash.
- The level opens out of that flash (`LevelSessionOptions.LaunchArrival`) on a boost, with the three wingmates streaking ahead and climbing away. The roll call follows.
- Radio lines run in the comms window. Fire skips to the flash.
- It's on by default: campaign setting `launchSequence`, Squad and ship page → "Hangar launch before the first mission". `--launch [folder]` jumps straight to it.

**Music** (`Audio/MusicTracks.cs`, new bass and drum styles `Hammer` and `Surge`):
- **Dreadnought** (`armada`, 156 BPM, E minor with heroic major lifts): now Ironhold Belt, the armada level.
- **Frontier** (`frontier`, 144 BPM, B minor): Frostfang Moon.
- **Last Stand** (`last-stand`, 176 BPM, F minor; three 8-bar sections that each build): Ashfall Crater, the finale.
- Nobody has listened to them yet.

**Story:** Ashfall Crater is now the Fangs' final bioweapon. Hale's briefing says the Hydra was bred in the caldera and every colony falls if it gets off-world, and Kragg gloats. The lead closes with "No second chances."

## Round 7: obstacles, night and weather, smart bombs, a ship voice, six enemies, three bosses (5 Dec 2026, done while Gavin was away)

`dotnet build` 0 warnings, **566/566 tests**. Smoke runs done (you OK'd them for this round): each new level and each new
boss was watched in-game; see "Seen on screen". Every number is a first guess. Committed locally on `develop` (not pushed).

**Obstacles you shoot or time** (`Enemies/Obstacles.cs`, meshes `Meshes/ObstacleMeshes.cs`). They are enemies with solid
boxes (`Enemy.Solids`), placed as props in the editor and turned into waves by `LevelBuilder.ObstacleWave`, spawned 260
ahead (`Obstacles.SpawnAhead`) so they're standing before they come into view. Walls reach 3.6× the opening out, past the box.

| Placement kind | What it does |
|---|---|
| `ShootGate` | Two doors across the path; 4 hits on the red lock in the middle and they slide into the walls for good. |
| `CycleGate` | Orange doors; one hit on the lock (on the lintel, it never breaks) starts them opening 2.2 s / shut 1.5 s. Time your way through. |
| `HangarDoor` | A hangar tunnel (scenery) with a slatted door across its near mouth; 6 hits on its lock roll it up into the roof. |
| `Shutter` | A wall with a big glowing arrow (`variant` 0 up, 1 down, 2 left, 3 right). 55 ahead it slides 75% that way, so you dip under, climb over or swing round what's left. Shoot it before then to flip the arrow. |
| `LavaPlume` | A vent that bubbles, spurts a warning, then blasts a 30-high lava column for a moment every 4.2 s (`variant` shifts its timing). Touching the column hurts (18); shots go through. A `LavaPlumes` scatter zone lays rows of 2–3 vents out of step. |

**Big scenery** (`Meshes/LandmarkMeshes.cs`, `World/PropField.cs`): `Boulder` (craggy rock), `Hill` (wide mound, round or
over), `Skyscraper` (wider than a pillar, rows of windows: dark glass by day, most lit warm at night) and `Hangar` (a tunnel
over the rail). Scatter kinds `Boulders` (rocks either side, one in the path every third row, the odd hill) and
`Skyscrapers` (a city either side, one in the path every fourth row). Scattered landmarks are cleared out of the path within
45 of any gate, shutter or hangar so a rock never blocks an opening. Long props widen the prop field's collision and draw
range (`PropField.MaxReach`).

**Night** (`EnvironmentData.Darkness`, 0–1): dims the sun (`LightBrightness`) and the sky (`EffectiveSky()`). In a dark level
the shader takes up to 24 point lights (`flat.frag.glsl`; nearest the camera win): a glow ahead of the ship, every shot,
lava blob and fireball, and lights enemies carry (`Enemy.Light` / `LightOffset`: eyes, cores, engines, weak points); any
other enemy gets dim running lights so nothing is a black hole. Glow surfaces are full-bright already.

**Weather** (`EnvironmentData.Weather`: Rain / Snow / Ash, intensity, wind, lightning; `World/WeatherRenderer.cs`): one
particle block tiled round the camera, sliding down and with the wind. Rain is thin slanted streaks, snow and ash are
flakes (ash has glowing embers). Lightning (rain only) flashes the scene and the screen, then thunder rolls a moment later.
New presets: **Storm City** (night, rain, lightning), **Snow Moon** (night, snow), **Ash Wastes** (dark, ash).

**Smart bombs** (bomb key, K / X / pad B): the run's bombs (`RunState.Bombs`, campaign setting `startingBombs`, 3) as red
gems over the boost gauge. A bomb flashes the screen white, wipes out every enemy shot, does 12 damage to every enemy from
40 behind to 220 ahead (5 to bosses and tough parts, only where they can be hurt; scenery obstacles untouched) and sets off a
ring of blasts. **Bomb tanks** (`BombTank`) flash red and white on the ground, take 5 hits, never shoot, and always drop a bomb.

**Ship computer voice** (`Audio/Voice/*.wav`, embedded; `Audio/VoiceClips.cs`): TWIN LASERS ACTIVATED / PLASMA LASERS
ACTIVATED on a laser upgrade, CRITICAL DAMAGE LEVELS on dropping to the last shield bar (at most every 10 s; the siren
ducks under it), CHECKPOINT ACTIVATED at the midway ring, BOSS APPROACHING as the fight starts. Made with Windows' built-in
TTS voice put through a vocoder, ring modulator and bit crusher (`tools/voicegen`, see its README to remake or add lines).
If a clip is missing, a synth chirp stands in.

**New enemies** (`Enemies/Round7*.cs`, meshes `Meshes/Round7EnemyMeshes.cs`):

| Enemy | How it plays |
|---|---|
| **Stealth ship** | Keeps pace 40–60 ahead, cloaked (invisible, shots pass through) while it darts to a new spot; shimmers in, solid for 1.8 s firing 3 aimed bolts, shimmers out. 6 hits. |
| **Missile tank** | On the ground, in formation, keeping pace; a homing missile every 3.4 s. Armoured all over. After every 2 launches it turns round and raises a mast: the weak point (4 hits) is open for 2.5 s, never before the first two launches. |
| **Butterfly** | Flutters and weaves about 50 ahead, dodges when fired at, throws 8-ball plasma rings. 5 hits. |
| **Missile asteroid** | An armoured rock drifting and rolling in the path, with a missile pod riding round it. Shoot the pod (3 hits) and the rock crumbles. |
| **Helicopter** | Hovers ahead with its wide rotor level with you, then winds up and lunges rotor-first: go over or under the disc (or well to the side). 10 hits. |
| **Dino** | Hops along the ground keeping pace; roars, opens its jaws and sweeps a stream of 6 lava blobs across you. Armoured; its mouth (8 hits) is only open around each attack. |

Lava is a new enemy shot (`ProjectileKind.EnemyLava`): a molten glob on a ballistic arc that falls under gravity
(`EnemyContext.FireLava` / `FireLavaAtPlayer`).

**New bosses** (each with its own theme: Silk Trap, Iron Treads, Three Heads):

| Boss | Level | How it plays |
|---|---|---|
| **Ultra Tank** (`UltraTank.cs`) | Neon Rain | 33 wide on conveyor tracks, keeping pace low enough to fly over. Three launchers on the deck, each with a cone ship on top. Cones rise, aim (warning glow), then fire streams of laser bolts at where you were; while up, a cone's mid-band (16 hits) and its launcher (12 hits, firing missile pairs) can be hurt. Kill a cone and its launcher stays exposed for good, firing missiles and plasma fans. All six parts down wins. |
| **Astro Spider** (`AstroSpider.cs`) | Frostfang Moon | Blue with black tops, eight legs, scuttling in twitchy dashes, bolts from its eyes and missile salvos. Legs (12 hits) splay at half and break off at none. Leave one side on a single leg and it falls: the core opens for 10 s and a third of its health can be taken, then it regrows its legs and stands. From cycle 2 it spits sweeping lava streams. Three falls wins. |
| **Hydra** (`Hydra.cs`) | Ashfall Crater | Gunmetal three-headed beast with molten seams. Hops, skitters, bolts off ahead now and then. Attack cycle: head lunges (one, then two, then three heads; 5 hits on a rearing head staggers it), lava streams from a head, a slow tail sweep across the screen at your height (go over or under it), and twice per ten attacks it turns and runs with its back weak point open (45 health; each third knocked off ends the run and enrages it). |

**Three new levels after Tidecrest** (branching again: Tidecrest → Neon Rain or Frostfang Moon → Ashfall Crater, the new
last stop), each with a Hale / lead briefing:

- **Neon Rain** (Storm City): skyscrapers, shoot gates, shutters (all four arrows) and cycling gates; stealth ships, helicopters, butterflies, missile tanks. Ultra Tank.
- **Frostfang Moon** (Snow Moon): boulders and hills, plain hangars and hangar doors, a shutter and gates; missile asteroids, missile tanks, butterflies. Astro Spider.
- **Ashfall Crater** (Ash Wastes): two lava-plume fields, hills, a shutter, a hangar door; dinos, helicopters, missile asteroids. Hydra.

All three have bomb tanks. The old levels are unchanged except that their JSON now carries the new fields.

**Editor:** every new prop kind is in the palette with its mesh (a shutter shows its arrow). The Inspector shows a shutter's
**Arrow** and a lava vent's **Timing**, and the Environment tab has **Night and weather** (Darkness slider, weather on/off,
kind, intensity, wind, lightning). Validation: bad shutter arrows, darkness or intensity out of range (errors); ground
scenery or vents in a level without ground, obstacles within 260 of the start (warnings).

**Also fixed:** centred HUD text (the boss name and objective line, banners, title card) was landing on half pixels and
tearing; `PixelFont.Draw` now snaps to whole canvas pixels. It was the same on the old bosses.

**Seen on screen** (`docs/screenshots/r7/`): Neon Rain's city at night with lit windows and rain, a shoot gate's opening;
Frostfang's boulders in the snow; an Ashfall lava column; the Ultra Tank with its three cones up on the deck; the Astro
Spider standing; the Hydra's tail sweeping across. **Not seen:** a boss beaten by hand (the tests do that), a smart bomb
going off, a lightning flash, the voice lines being heard (the clips decode and load; nobody listened), any shutter
mid-slide.

**Assumptions to check:** all the numbers; the voice's sound (remake it with `tools/voicegen` if it's too harsh or too
soft); the Spider falling when one side is down to one leg; the Hydra's tail height being locked to yours when it starts;
darkness 0.5–0.7 being dark enough; how often lightning strikes (every 7–16 s).

## Round 6: four new bosses, boss themes, the Tidecrest finale, a title screen (5 Dec 2026, done while Gavin was away)

`dotnet build` 0 warnings, **462/462 tests**. Smoke runs were done this time (you OK'd them):
the Training Bot, Asteroid Harvester and Battlecruiser were watched in-game; see "Seen on screen" below. Every number is
still a first guess.

**Bosses** (all `BossEnemy` subclasses in `Enemies/`; `Flow/BossFight.cs` creates them by id; meshes in
`Meshes/BossMeshes.cs`). The boss bar now flashes orange whenever the boss can be hurt (`IsVulnerableNow`), and a line
under it shows the boss's objective (a countdown or "ARMS LEFT n"). Bosses call out their own banners (`Callout`).

| Boss | Level | How it plays |
|---|---|---|
| **Training Bot** (`TrainingBot.cs`) | Test Range | White and orange robot with a painted bullseye on its back, running 70 ahead on jet legs. For 9 s it drops hurdles (solid barriers), crates or plasma mines in turn and throws 10-ball plasma rings. Then it turns to face you for 5 s with its chest core flashing: **the only time it can be hurt** (36 hits). Then it charges down a locked lane (dodge), ends up 16 behind you firing at your back ("BRAKE TO LET IT PASS"); brake and it overtakes and runs ahead again (it gives up after 14 s). |
| **Asteroid Harvester** (`AsteroidHarvester.cs`) | Ironhold Belt | Diamond hull with a glowing grinder core and four laser arms, 95 ahead. Lasers for 7 s; then it pulls three big rocks into its core and spits a 3-wave cluster back (big rocks can't be shot: weave through the gaps). Then the arms' vents flash, it spins slowly, and the arms can be shot (14 hits each) for 9 s. **Taking an arm out ends the window**; lose every arm and it's done (so four cycles). |
| **Battlecruiser** (`Battlecruiser.cs`) | Veil Nebula | A ship so big it becomes the ground. **Deck run** (2,400 units, about a minute, "TRENCH n"): you fly low over the deck, among towers, gantries and deck guns, with waves of Darts, Weavers, Kamikazes, Gunships and chasers. **Dive**: the hull rises round you and you're in the trench. **Trench** (2,000, "CORE n"): beams, pillars and bulkheads with one gap, wall guns, roofed stretches, a chaser now and then. **Core**: the reactor fills an opening in a bulkhead; shoot it (30 hits) or fly straight into it (no harm done). **Escape** (1,400, "ESCAPE n"): red alarm lights, explosions along the walls, wreckage dropping into your path. Out the far end, the hull sinks away and blows. If you die in the trench you restart at the trench, not the deck. |
| **Robo Warrior** (`RoboWarrior.cs`) | Tidecrest Sea | 24-unit crimson-and-black samurai mech with a crested helmet and a katana. **4 katana swings**: wind-up, then a slash sends a glowing blade-line through where you are, at the angle of the swing (diagonals, flat, vertical); dodge off the line. Then **missiles** in growing salvos while the **visor glows** (the weak point, 48 hits). Every quarter of health taken it goes back to 4 swings; in the 3rd and 4th missile phases it also fires plasma rings. |

The Pirate Station moved to **Cinder Reach**; its behaviour is unchanged.

**Safe once you've won.** The moment a boss dies, or a no-boss level's goal is reached, the ship becomes untouchable (no
damage, knockback, scenery collisions or crash) and every wingmate invulnerable; anything still flying is cleared away. If
the ship was already going down, it's pulled back into level flight with a full shield and the life it cost is given back.
The same happens for End (debug clear). This fixes crashing out during the closing dialogue, seen on both kinds of level. Winning the dogfight makes you untouchable and your wingmates unhittable too.

**Boss themes** (`Audio/MusicTracks.cs`): five new high-tempo tracks, one per boss: Black Flag (Pirate Station, 168 BPM),
Live Fire (Training Bot, 172), Grinder (Harvester, 166), Trench Run (Battlecruiser, 180) and Steel Ronin (Robo Warrior,
184, hirajoshi scale with taiko). The level's music cross-fades to the theme when the fight starts and back if you die
before it. **Per-level override:** `LevelFile.bossMusic` (null = the boss's own theme); in the editor, the Level tab's Boss
section has "Own boss music" with a track picker (and a Play button). Themes are rendered at level load so the switch
doesn't hitch. Nobody has listened to them yet.

**Tidecrest Sea** (`tidecrest-sea`): an ocean level after Fang Ambush, now the campaign's last stop, ending with the Robo
Warrior. It's a blue Continents planet ("Tidecrest") on the map, uses the action theme, and has a Hale / Kragg / lead briefing.

**Aiming past the box edge** (asked at the end of the round): held against an edge of the flight box and still pushing outward, the nose keeps turning that way over about a third of a second (`PlayerShip.EdgeAim`; `FlightTuning.EdgeAimPitch` 0.4 and `EdgeAimYaw` 0.45 on top of the normal limits). Pitch goes up to 0.75 rad instead of 0.35, and yaw up to 0.6 instead of 0.15. The shots and reticles follow, so you can hit the Robo Warrior's head or guns off to the side of the Battlecruiser. Let go or move off the edge and it eases back. Before, the movement that sets the nose's angle was zeroed at the edge, so the aim flattened out exactly when you needed it.

**Laser balance** (asked at the end of the round): the single laser is unchanged (1 a shot). The twin laser is now 0.75 a bolt, so **1.5× a single shot** (it was 2×). The plasma laser is 1 a bolt, so **2×** (it was 4×). Part points carry over between hits on the same target (`Enemy.TakeDamage(float)`, and the same on dogfight fighters). The numbers are `WeaponTuning.LaserDamage`, `TwinDamage` and `HyperDamage`.

**Fang Squadron scrambles** (asked at the end of the round): the aces used to fly in formation head-on into the squad and get shredded in the crossfire. They now break formation the moment the fight starts, one climbing, one diving and two peeling off hard left and right, all on boost, for about 2.6 s (`DogfightTuning.AceScrambleSeconds`). Then they turn back to fight.

**Title screen** (`Scenes/TitleScene.cs`, `Hud/TitleLogo.cs`, `Meshes/TitleMeshes.cs`): a chrome-and-fire italic
"POLYGUNNER" logo that slides in, flashes and gets a laser underline; a star vortex swirling toward the camera over
glowing spiral arms; Corsairs and Interceptors dogfighting Bandits and Chasers across it (bolts, kills, warp-ins); a
blinking PRESS START. `--play` opens on it.

**Data:** `LevelFile.bossMusic` is new (optional, no schema bump). `BossCatalog` lists the four new ids. Your uncommitted
campaign edits from 4 Dec (lead Sable with Rook, Brock and Rivet; the Veil line given to the lead; Cinder's turret wave at
4910) are now built into `DefaultCampaign`, so the regenerated JSON keeps them.

**Seen on screen** (`docs/screenshots/r6/`): the Training Bot running with a hurdle down and plasma rings out, then turned with its core flashing; the Harvester pulling in rocks, then spinning with its arms open; the Battlecruiser's deck run (towers, deck guns, fighters), the trench mouth, the trench (lit walls, beams, bulkheads) through to the escape; the Robo Warrior's slash lines and its guard pose over the sea; the title screen and the map with Tidecrest. Fixes made from these: the bot is 1.5× bigger, the Warrior stands 75 ahead (it was lost in the sea haze at 100), bulkheads and beams carry their hazard stripes on both faces, and the "bogey on your six" warning moves below the boss bar. **Not seen:** a full kill of any boss by hand (the tests do that), the core blowing up on screen, or the outro after the new bosses.

**Assumptions to check:** each boss's numbers (health, timings, distances); the Battlecruiser's whole run (about 2.5
minutes of fight) and the core being rammable with no harm; the Harvester needing an arm per cycle (four cycles); the
Warrior's slash lines being dodgeable at full speed; the Training Bot giving up and returning after 14 s if you never brake.

## Round 5: new enemies, scatter zones, bosses, the dogfight (4 Dec 2026, done while Gavin was away)

All on `develop` in three commits plus a merge: `eea61d5` (enemies, zones, boss, outro, crew bench, hit rate),
`7188fce` (merge of `feature/dogfight`) and `8540475` (Fang Ambush in the default campaign). `dotnet build` 0 warnings,
**405/405 tests**. **Nothing in this round has been seen on screen or played**: no smoke runs were done, as you were at
the desk. All of it needs a look, and every number is a first guess.

**New enemies** (`Enemies/HeavyEnemies.cs`, `Flyers.cs`, `Robot.cs`; meshes in `Meshes/HeavyEnemyMeshes.cs`; all placeable in the editor palette):

| Kind | What it does |
|---|---|
| PlasmaBaller | Stationary octagonal drum. As you approach it charges (it glows) and throws 3 volleys of 3 slow plasma balls. 6 hits. |
| Turret | Now half height. Once you've flown past, it turns and fires two more pairs at your back (8–55 units behind). 3 hits. |
| MissileLauncher | Ground pod, like the turret; launches a slow homing torpedo (shootable, 1 hit) every few seconds, behind too. |
| Splitter | Three-pod ship that holds station 48 ahead, level with you (6 hits); shot down, it breaks into 3 shards that fan out and fire. |
| Robot | 7-unit bipedal walker that strides across the screen (it needs ground) carrying 3 crates; they drop, land and become solid obstacles. 16 hits. |
| Kamikaze | Trails you. Shot down, its burning wreck lunges straight at you (can't be shot off course; barrel-roll or dodge). |
| PlasmaBomb | Floating mine; within 30 units it goes off in a 12-ball plasma ring. |
| Phoenix | Flapping bird-ship that weaves ahead; now and then it brakes hard so you fly into it. |

**Obstacles and scatter zones.** `LevelFile.Scatter` is gone; a level now has `placements.scatterZones`, each either the whole
level or a stretch (`at`, `length`), with a seed, density and kinds: Pillar, Block, Arch (as before), **RiseTower** (rows of
three towers that sink and shoot up in turn, so one is always down), **CrossBar** (bars sliding across or up and down the
screen), **Asteroids** (tumbling rocks, works in space) and **Armada** (capital ships either side of the route; they're
spawned as `CapitalShip` waves, not props). Place a zone from the palette ("Scatter zone"); the Level tab has "Add
whole-level zone". Zones are bands in the level view and the overview strip.

**Capital ships** (`Enemies/CapitalShip.cs`): built from a seed (3 hull shapes, size, part layout), blinking running lights,
armoured hull you can crash into. On the face toward the path: 3–5 lit windows, 2–3 turrets and maybe a missile
launcher. Shoot out every window and it sinks away smoking with its guns switched off.

**Bosses.** Each level has `boss`: `"none"` (the level ends at the goal) or `"pirate-station"`. **The goal gate is gone.** On a
boss level the rail runs on 24,000 units past the goal (`LevelBuilder.BossArenaLength`), nothing is scattered there,
reaching the goal starts the fight, and it carries on until the boss is dead. The **Pirate Station** (`Enemies/PirateStation.cs`,
`Flow/BossFight.cs`) holds station 80 ahead: two generator boxes on the left take turns opening (4.5 s) to show their cores,
the hangar on the right opens every 11 s and launches 3 Weavers, and it fires missiles. Destroy all three parts and the core
is exposed: it fires plasma fans and faster missiles until it dies. Wingmates chip in every 14 s or so. Its health bar at the
top shows "PIRATE STATION". Test Range and Ironhold Belt have it; Cinder Reach and Veil Nebula don't.

**Victory outro** (`Crew/VictoryOutro.cs`). The boss blows apart. The squad forms up on you (downed pilots excepted), the
lead calls the win, each wingmate reports their status ("good" or "damaged" lines, new for all 8 pilots), the lead says
"head home", and everyone boosts off while the camera holds still. Then the level-clear screen. End (debug) jumps straight here.

**Crew bench and debrief.** A wingmate shot down sits out the next mission, then comes back at full health. Damage short of
that carries over as before. The level-clear screen adds **HIT RATE nn% (hits/shots)** and a line per wingmate: OK, DAMAGED,
DOWN – OUT NEXT MISSION, or RESTED – BACK NEXT MISSION.

**The dogfight** (`Dogfight/`, `Scenes/DogfightScene.cs`, built on a separate branch and merged): `mode: Dogfight` levels now
play as free flight inside a cylinder arena (turn-around at the edges) against **Fang Squadron**, Kragg's four aces (Vex
the viper, Gnash the hyena, Talon the hawk, Krunch the rhino; portraits and voices in `Crew/EnemyAces.cs`,
`Hud/AcePortraits.cs`). It's 4 against 4: your wingmates fight too, everyone can tail and be tailed, and the aces taunt
the lead now and then (and after a hit), complain when hurt, and give a defeat line as they go down. The level is cleared
when all four aces are down. The new level **Fang Ambush** comes after Ironhold Belt and is now the campaign's last stop.

**Data:** schema version **2**. Old files migrate on load: a level-wide `scatter` becomes a whole-level zone; `bossZones`
are removed and a level that had any gets `boss: "pirate-station"`, otherwise `"none"`. Checkpoints now hold midway,
pre-boss and goal only. The validator errors on an unknown boss or a zero-length zone, warns when a boss level has no
pre-boss checkpoint, and warns when ground enemies (Turret, MissileLauncher, Robot) are placed in a level with no ground.

**Assumptions to check:** that "loops until beaten" means the boss keeps going (no timer) rather than the level looping; the
boss's numbers (40 core hits, 12 per generator, 16 for the hangar); the Weaver as the hangar's fighter; "takes a few shots" as 6
for the baller; a downed crewmate missing exactly one mission; the dogfight going last in the campaign; Kragg's
aces as the dogfight's enemy crew.

## Round 4: where things stand

Every phase ends green: `dotnet build` with 0 warnings, **336/336 tests** (after the music work), and a smoke run of anything visual. Each phase is
a local commit on `develop`; nothing has been pushed.

| Phase | Status | Smoke-tested on screen |
|---|---|---|
| **P0 Baseline** | ✅ Commit `Baseline before R4` (157 tests). | – |
| **P1 Data model** | ✅ Campaign / level / galaxy JSON (`campaigns/Default`), loader with migrations, validator, level builder. | Test Range plays from JSON. |
| **P2 Level flow, tail chasers** | ✅ Title → map → briefing → level → clear → map; lives, checkpoints, goal, game over; `TailBehaviour` chasers. | Title, rings, boss warning, goal, clear, game over. |
| **P3 Editor, environments** | ✅ ImGui editor (level view, inspector, palette, validation, undo, play-test) and sky / ground / backdrop environments. | Placement, F5 play-test, undo/redo, environments. |
| **P4 Pilots and ships** | ✅ 8 pilots (lead + 3 wingmates chosen per campaign), Corsair ship class, lines for every pilot. | Squad page, Sable leading in a Corsair. |
| **P5 Galaxy map** | ✅ 3D map (planets, belts, armadas, nebulae), route choice, ship flight; galaxy editor page. | Map, route switch, flight, galaxy editing. |
| **P6 Briefings** | ✅ Commanders Hale and Kragg, planet zoom, typed lines; editor Briefing tab with preview. | Runtime briefing, editor preview. |
| **P7 Export** | ✅ File → Export Game, `game.json` play-only startup, `--export`. | Exported exe: title → map → briefing → level. |
| **P8 Docs** | ✅ This file, README, DECISIONS. | – |
| Dogfight levels | Built in Round 5 (see above). | – |

**None of it has been played by hand.** Feel, balance and the new pilots' lines all want a real session.

Repo: `C:\Users\Gavin\Documents\GitHub\PolyGunner`, branch `develop`. `git` isn't on PATH in the Claude Code shell; use
GitHub Desktop's (`%LOCALAPPDATA%\GitHubDesktop\app-3.7.1\resources\app\git\cmd\git.exe`).

## Launch modes

| Command | What it does |
|---|---|
| `PolyGunner` (no arguments) | Opens the editor on the last campaign saved or opened, or `campaigns/Default`. |
| `PolyGunner --play [folder]` | Plays a campaign from the title screen. |
| `PolyGunner --level <folder> <levelId> [--at d]` | Plays one level on a loop, optionally from rail distance `d`. |
| `PolyGunner --export <campaign> <output> [title]` | Exports a play-only game (as File → Export Game does). |
| `PolyGunner --write-default-campaign <folder>` | Regenerates the shipped campaign from `DefaultCampaign`. **Run this after changing the builders**: a test checks the JSON matches. |
| An exported game | `game.json` beside the exe with `editorEnabled: false`: plays `campaign/` from its own title, no debug keys, window titled with the game's name. |

`Properties/launchSettings.json` has Editor, Play Default and Test Range profiles.

## Keys and shortcuts

**Flying:** see the README. **App debug keys** (dev builds, game scenes): F1 resolution, F2 scene Hz, F3 vertex snap,
F4 light bands, F5 15-bit, F6 wireframe. **Level debug keys:** F7 god mode, F8 laser tier, F9 spawns, F10 crew event,
F11 crash, F12 music, **End clears the level** (goes straight to the clear screen and the map), Backspace restarts. Esc
quits, or returns to the editor from a play-test or preview. None of these exist in an exported game except Esc.

**Galaxy map:** Left / Right choose a route, Fire or Start flies it.
**Briefing:** Fire types out the line, then moves on; Start (P / Enter) skips the briefing.

**Editor:**

| Where | Input | Does |
|---|---|---|
| Anywhere | Ctrl+S / Ctrl+Z / Ctrl+Shift+Z or Ctrl+Y / Ctrl+D / Del | Save / undo / redo / duplicate / delete selection (or the selected rail point, node or body) |
| Anywhere | F5 / Shift+F5 | Play-test from the cursor / from the start. Esc comes back. |
| Level view | Wheel / Shift+wheel / Ctrl+wheel | Pan along the rail / pan up and down / zoom |
| Level view | Middle-drag | Pan |
| Level view | Click or drag on the ruler | Move the cursor |
| Level view | Click / Shift+click / drag in space | Select / toggle / box select |
| Level view | Drag an item | Move it, snapped to 10 units; hold Alt for free |
| Level view | Palette item, then click | Place it (Alt: unsnapped); right-click drops the tool |
| Plan inset | Drag a point / double-click the line / Del | Move / add / remove a rail control point |
| Front inset | Drag | Move the selection in X/Y |
| Galaxy page | Left-click / drag / Alt-drag | Select (nodes before bodies) / move on the plane / move up and down |
| Galaxy page | Right-drag / middle-drag / wheel | Orbit / pan / zoom |
| Galaxy page | Link tool, click two nodes / right-click a route | Add a route / delete it. Esc cancels the tool. |

## Round 4 code map (new and changed)

```
src/PolyGunner/
  Program.cs              launch modes, game.json, --export, crash.log
  PolyGunnerApp.cs        hosts ImGui for IGuiScene; GameTitle (exported game: plain title, no debug keys)
  Editor/                 EditorScene (+ .Export.cs), LevelViewport, InspectorPanel, SquadPanel, GalaxyView,
                          BriefingPanel, Widgets, EditorMeshes, EditorPreferencesStore
src/PolyGunner.Engine/    RenderTexture (FBO), IGuiScene
src/PolyGunner.Game/
  Data/       DataTypes, LevelFile, EnvironmentData (+ presets), CampaignFile (galaxy, bodies, Campaign), CampaignJson
              (source-generated; GameManifest, EditorPreferences), CampaignStore (+ Migrations), CampaignValidator,
              LevelBuilder (file → runtime), DefaultCampaign (code builders), CampaignLocator, GameExporter
  Editing/    Placements, EditorDocument (snapshot undo, gestures, selection), LevelEditing, GalaxyEditing, StraightView
  Flow/       RunState (lives, bombs, laser, wingmate health, position, routes travelled), LevelProgress, GameFlow
  Galaxy/     GalaxyLayout (anchors, states, route arc), RouteChooser, GalaxyRenderer (stars, bodies)
  Briefing/   BriefingPlayer (pure)
  Crew/       Pilots (PilotId, PilotProfile, Roster, SquadSetup), Commanders (BriefingSpeaker, Hale, Kragg), CrewLines
              (every cue for every pilot), CommsChannel, Squadron, CrewEvents
  Enemies/    TailBehaviour (chaser state machine), Chaser, Bandit (VeersWhenHit)
  Flight/     ShipClasses (per-class tuning)
  Meshes/     ShipMeshes (Interceptor + Corsair), GroundMeshes, SkyMeshes, PlanetMeshes, GalaxyMeshes
  World/      EnvironmentRenderer
  Scenes/     LevelScene (was TestRangeScene; LevelSessionOptions), MenuScreen, GalaxyMapScene, BriefingScene
tests/PolyGunner.Tests/   + Data (campaign, store, validator, builder, export), Editing, Flow, Galaxy, Briefing, Pilots
```

## Things to tune by feel

- Tail chasers: overshoot distance and how long they sit behind (`TailBehaviour`); whether veer-off on a hit is too forgiving.
- Corsair vs Interceptor (`ShipClasses`): fly both and push the difference if it doesn't read.
- Lives and bombs per campaign (Squad page); the shield top-up at checkpoint rings.
- Galaxy map: camera sway, ship scale (2.4), route flight time (`RouteChooser.FlightSeconds = 1.8`).
- Briefing: zoom time (per level, default in the Briefing tab), typing speeds and pitch ranges for Hale and Kragg
  (`Commanders`), the 32×32 portraits.
- Environment presets: fog bands, cloud density, star counts.
- The new pilots' garble voices (`GameSounds` Voice* presets) and their lines (`CrewLines`).

## Known issues and gaps

- HUD life icons are still the Interceptor silhouette when flying a Corsair.
- Round 5 (enemies, zones, boss, outro, dogfight) is untested on screen. The editor has no dogfight-specific view: a
  dogfight level shows its placeholder rail, and the scene ignores it.
- The dogfight doesn't count shots, so its clear screen has no hit rate.
- There's only one boss so far (`BossCatalog.All`); a second needs an entry there and a case in `BossFight.Start`.
- The export is framework-dependent: the player needs the .NET 10 runtime. A self-contained publish is a later step.
- Export uses a text field for the folder (ImGui.NET has no file dialog).
- No in-game options screen; the music on/off is still F12 (debug).
- Commanders only speak in briefings; they have no in-level comms lines.
- The title, level-clear and game-over screens have no music.

## Screenshots (`docs/screenshots/r4/`, from the smoke runs; 768×576 previews of the 1280×960 window)

| File | Shows |
|---|---|
| `p2-title.png` | The title screen (P2 menu page). |
| `p2-ring.png`, `p2-boss.png` | A checkpoint ring ahead; the boss-zone warning banner (boss zones were replaced in Round 5). |
| `p2-clear.png`, `p2-gameover.png` | Level clear tally; game over. |
| `p3-env-*.png` | The four default levels' environments: Test Range (grass, sky), Cinder Reach (lava, sunset), Ironhold Belt and Veil Nebula (space). |
| `editor-level.png` | The editor on Cinder Reach: straight rail view, plan inset, pilot's eye, front inset, overview strip, Level tab. |
| `editor-placing.png` | Placing a Dart from the palette, with its inspector. |
| `editor-squad.png` | Squad and ship page: ship class dropdown, lead and wingmates, portraits, turning ship preview. |
| `editor-galaxy.png` | Galaxy map page: bodies, nodes, routes, START marker, planet inspector with a moon. |
| `editor-briefing.png` | Briefing tab: zoom time, three lines with speaker, text, count and hold. |
| `editor-export.png` | File → Export Game dialog with its default title and folder. |
| `map-start.png` | The galaxy map at the start of a run. |
| `map-routes.png` | After clearing Test Range: the two routes out (highlighted gold, available green). |
| `briefing.png` | A briefing: Admiral Hale, the planet growing, typed text. |
| `exported-title.png`, `exported-briefing.png` | An exported game ("Star Run") at its title and first briefing. |

## Music (done after P8, as asked mid-round)

Five chip-synth tracks in `Audio/MusicTracks` (written as note lists, one builder): **Strike Wing** `action` (the original
theme), **Furnace** `inferno` (lava), **Drift** `nebula` (deep space), **Siege** `siege` (armadas, bosses) and
**Starlanes** `map` (the galaxy map and briefings). Choose them in the editor: **Environment tab → Music** for a level, and
**Galaxy page → Palette → Map music** for the map; both have Play / Stop to audition. None of them has been listened to by
a person yet. Furnace (13.9 s) and Siege (11.7 s) are short loops and may want a B section; levels are balanced to within
about 20% RMS of the action theme.

## Earlier rounds

The sections below are the handover as it stood before Round 4. The code map in them predates the data-driven levels.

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
  Core/        FixedTimestep, SceneRefreshClock (the choppy retro redraw), IScene (Load/Update/Render/RenderHud)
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
  Meshes/      ShipMeshes.PlayerFighter(Livery) (Grizz + a livery per wingmate), TerrainMeshes (box lists shared by mesh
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

- **Lasers:** tap to fire, with a tap during the cooldown buffered. Single fires from the nose. Twin and Plasma fire from the wingtips and follow the bank, and Plasma is fatter, blue and does 2 damage. Tier is `PlayerShip.LaserTier`; a crash drops one tier. Aim follows the ship's yaw and pitch at 60% (`WeaponTuning.AimFromAttitude`). Swept collision means fast bolts can't skip past targets. Player shots stop on the ground and on props.
- **Charge shot (placeholder):** hold for 0.3 s to start charging, full after 0.9 s more; a glowing ball grows at the nose and the reticles blink. Releasing when full fires a big bolt (8 damage plus splash). Lock-on and homing are still M3.
- **Barrel roll deflect:** while rolling, enemy bolts within an extra 2.2 units are knocked back out as cyan player shots that hurt enemies ("ting" sound).
- **Enemies:** Dart (1 HP, formation sweep, pulls up if close), Weaver (2 HP, steered sine weave, one aimed shot, then peels off), Turret (3 HP, on the ground, tracks the player, fires every 2.2 s at 25–130 range), Spinner (1 HP, homes head-on and spins, bursts into 8 shots near the player *or when shot*, so kill it far away), Gunship (10 HP, holds station 65 ahead, sways, fans 3-shot bursts, leaves after 14 s). Each has a white hit-flash twin mesh.
- **Ramming** an enemy costs 10 shield and deals it 2 damage, which counts as a kill on a Dart.
- **Drops:** Dart has a 10% chance of a small ring, Weaver 35% of a small ring, Gunship always drops a laser upgrade (a large ring instead if already at Plasma). **Formation bonus:** shoot down a whole wave and its `Bonus` drops from the last member. Small ring +25 shield, large ring full.
- **Explosions:** tumbling shards (hot glow and dark debris) that keep the enemy's momentum and fall, plus a swelling fireball; small sparks on hits. Big explosions shake the camera.
- **HUD:** near brackets and far box reticles, a charge gauge, `HITS 000` top right, and `LASER <TIER>` above the shield.
- **Sounds:** lasers (one per tier), charge-up, charge-ready, charge shot, enemy shot, enemy hit, small and large explosions, player hit, prop or ground bump, crash, deflect, barrel roll, **boost, brake, boost recharged**, shield pickup, laser upgrade, and an engine drone whose pitch follows speed.
- **Debug keys:** F7 god mode, F8 cycle laser tier, F9 toggle enemy spawns, Backspace restart.

## Crew slice: what was built

- **The squad:** Grizz (the player), Lizzie, Pedro, Maive. See the brief, section 7, for looks and personalities. Each wingmate flies the squad's fighter in their own colours (green/blue, pink/brown, tan/orange).
- **Chase** (scripted): a red-winged Bandit breaks past over your shoulder with a wingmate behind it. It jinks about 32 units ahead. The wingmate's shots go deliberately wide until 5.5 s (your window), then land, with a forced kill at 7.5 s as a backstop. Shoot it first and you get the hit, and the wingmate reacts to the steal; otherwise they brag and it counts as *their* kill (`Wingmate.Kills`).
- **Rescue** (scripted): the wingmate crosses the screen and back, about 32 units ahead and creeping forward, with 1–2 Bandits trailing it and firing. Every 3–4 s they aren't cleared, the wingmate takes a hit (hidden health 4). At 0 they say a "pulling out" line, fall away trailing fire, and are **gone for the run** (Backspace or a lap brings them back). Clearing the pursuers gets a thank-you, with a 50% chance of a small shield ring ahead of you. After 13 s the bandits break off and the wingmate complains.
- **Assist** (unscripted): every 30–45 s (first after 25 s), if nothing else is running, a wingmate swoops in from behind and shoots a Dart, Weaver or Turret 35–110 ahead. Spinners are left alone because they burst.
- **Kill credit:** wingmate shots are `ProjectileOwner.Ally`. `Enemy.LastHitByPlayer` decides who gets the kill. Wingmate kills don't add to HITS, don't drop pickups and break the formation bonus.
- **Schedule:** `TestCourseCrewEvents` puts Grizz's intro at 40 units, then 8 events spread evenly (alternating chase and rescue, rotating wingmates). An event that's due waits for the current one, and is skipped if it's more than 1200 units late. If the named wingmate is out, another steps in.
- **Comms:** one line at a time. It slides in with a radio chirp and a moment of static, types out with a garble syllable every 2–3 letters (pitched per letter, rising before "?"), holds for 1.6 s, then plays the next queued line or slides out. Priority order is Banter < Reaction < Urgent < Critical, and Critical cuts in. Queued lines expire (3 s for banter, 5 s for reactions, 8 s for urgent). All lines live in `CrewLines`; keep them under about 90 characters (3 rows of 49). The window sits bottom-centre between the LASER label and the gauges.
- **Portraits:** 16×16 pixel art defined as strings in `Portraits` (like the font), drawn at 2× with mouth-open and blink rows. The brief said "low-poly portrait"; pixel art was quicker and reads well, and swapping it later is self-contained.
- **HUD:** wingmate initials and health pips top-left (crossed out when lost, blinking red when in trouble), and name tags with corner ticks over wingmates on screen.
- **Crash sequence:** at 0 shield the ship pops up, tumbles nose-down with a fire trail, bounces twice on the ground (`RailSpace.GroundY`) and explodes. Two seconds later it respawns in place with full shield and 2.5 s of invulnerability. A wingmate cries out (Critical); Grizz answers on respawn. While not flying, the ship can't shoot, be hit, ram or collect pickups, and the camera holds its height, drops back and watches the wreck. Lives and checkpoints are still M3.
- **Sounds:** ally laser, ally hit, comms open and close, and a garble voice for each of the four.
- **Debug keys:** F10 triggers chase → rescue → assist in turn (replacing whatever is running), F11 crashes the ship, F12 toggles music.

## Round 3: roll call, smarter enemies, tail chasers, sirens, music, wipes (3 Dec 2026)

Builds with 0 warnings; **157/157 tests pass**. Not smoke-run on screen yet.

- **Roll call:** the Intro cue (now at 80 units, after the opening wipe) has Grizz ask the wings to check in. Each wingmate still flying answers in a random order with an in-character `CheckIn` line, then Grizz signs off (`FormUp`). `Squadron` feeds these to the radio one at a time as the line on air finishes typing (`CommsChannel.IsHolding`), so they never go stale in the queue.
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

- Grizz's proper name (he's "GRIZZ" on the comms for now), the ship name and the boss name (working name "Bulwark"). Wingmates are settled: Lizzie, Pedro, Maive.
- Scoring: a hit counter only, or points and medals?
- Difficulty modes.
- 4:3 only, or a widescreen low-res option?
