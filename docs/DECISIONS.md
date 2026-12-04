# PolyGunner: Decisions log (Round 4)

Judgement calls made while Gavin was away. Each entry: date, question, choice, why. Everything here was chosen to be easy to change later.

| Date | Question | Choice | Why |
|---|---|---|---|
| 2026-12-04 | `git` isn't on PATH or in `C:\Program Files\Git`. | Use the copy bundled with GitHub Desktop (`%LOCALAPPDATA%\GitHubDesktop\app-3.7.1\resources\app\git\cmd\git.exe`). Commits are local only, on `develop`. | It was the only git on the machine. |
| 2026-12-04 | What do the dogfight levels look like? (Gavin, mid-round) | Free-flight in a bounded 3D space volume, not railed; arena edge turns you round in a short cutscene; your 4 ships versus a rival squadron, all with their own AI, crossfire hits anyone. Recorded in BRIEF.md §12a. Still not built this round: only `LevelFile.mode` and `TailBehaviour`. | Gavin's clarification overrides the editor brief's "same rail and box" wording. `TailBehaviour` works on relative positions so it can carry over. |
| 2026-12-04 | Polymorphic JSON for galaxy bodies and backdrop items? | `kind` discriminator with STJ `[JsonPolymorphic]` (out-of-order metadata allowed). Planet parameters are nested in a `planet` object so backdrop planets reuse the same record. | Matches the brief's `{ id, kind, ... }` shape and keeps one planet renderer. |
| 2026-12-04 | Tail points are `{ at, count }` in the brief, but the test range's chasers have lane offsets. | `tails[]` also carry optional `offset` and `step` (box offsets). Distance behind is fixed (45, then 6 per extra chaser). | Needed for the test range to run exactly as before. |
| 2026-12-04 | What does a prop's `scale` mean? | It multiplies a standard size per kind (`LevelBuilder.DefaultSize`), so (1,1,1) is always a sensible prop. Ground props stand on the ground raised by `y`; in a level with no ground they sit at box height `y`. Gates are centred on box offset (x, y). `yaw` is degrees off square-to-the-rail. | Easy to place by hand; the scatter keeps its own absolute sizes. |
| 2026-12-04 | Where does the editor read and save campaigns? | A dev checkout uses the repo's own `campaigns/` (found by walking up to `PolyGunner.sln`); otherwise `campaigns/` beside the exe. The build also copies `campaigns/**/*.json` to the output. | Edits land in source control rather than `bin/`. |
| 2026-12-04 | How is `campaigns/Default` produced? | Written from `DefaultCampaign.Create()` by `PolyGunner --write-default-campaign <folder>`. A test checks the shipped JSON still equals the builders. | One source of truth for the default content. |
| 2026-12-04 | The brief says the distance fade is "already in the pipeline". | It isn't yet; `fadeColour`/`fadeStart` are in the schema and get rendered in P3. | Noting the gap. |
| 2026-12-04 | Round-trip test equality. | Compare the serialised JSON text of every file, not object equality. | Records with lists don't compare structurally; JSON text is exactly what matters. |
| 2026-12-04 | M0–R3 was already committed ("Updates"), so the baseline commit had little to hold. | `Baseline before R4` holds only the new brief. | Nothing else was uncommitted. |
