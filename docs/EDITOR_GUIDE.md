# The PolyGunner editor: a guide

PolyGunner isn't only a game. It's the editor the game was made with. Everything in the default campaign was built
here: the levels, bosses, briefings, squad, galaxy map and ending. You can change any of it, or start from nothing and
make a campaign of your own, then share it or export it as a stand-alone game.

This guide walks through the basics. Every picture is the real editor, opened on the default campaign.

- [Opening the editor](#opening-the-editor)
- [The layout](#the-layout)
- [Building a level](#building-a-level)
- [The world: environment](#the-world-environment)
- [Briefings](#briefings)
- [The squad and ship](#the-squad-and-ship)
- [The galaxy map](#the-galaxy-map)
- [Play-testing and validation](#play-testing-and-validation)
- [Saving](#saving)
- [Sharing a campaign](#sharing-a-campaign)
- [Exporting a stand-alone game](#exporting-a-stand-alone-game)
- [Keys and mouse](#keys-and-mouse)

## Opening the editor

Start **PolyGunner Editor** from the Start menu.

- **The first time**, it opens an editable copy of the default campaign in `Documents\PolyGunner\Campaigns\Default`.
  Change it as much as you like: the original that shipped with the game is never touched, and **PolyGunner** on the
  Start menu still plays it.
- **After that**, it opens the campaign you last saved or opened.

## The layout

![The editor, showing a level](images/editor-level.png)

| Panel | What it's for |
|---|---|
| **Campaign** (top left) | The campaign's pages: **Squad and ship**, **Galaxy map**, and every level. Click one to edit it. **New** adds a level. |
| **Palette** (bottom left) | What you can put on the current page: enemies and props for a level; bodies, nodes and the link tool for the galaxy map. |
| **Viewport** (centre) | The level seen from the side, along its rail, with a ruler of distance and time along the top. The insets show the rail from above (**Rail (plan)**), the pilot's view at the cursor (**Pilot's eye**) and the flight box from in front (**Box**). The strip along the bottom is an overview of the whole level; click it to jump. |
| **Inspector** (right) | The settings of whatever is selected, or of the level itself when nothing is: name, mode, speed, checkpoints, boss, and the **Environment** and **Briefing** tabs. |
| **Validation** (bottom) | Problems that would spoil the campaign. Click one to go to it. |
| Status bar | Length, duration, enemy count and density, cursor position, selection. |

The **File**, **Edit**, **View** and **Play** menus are along the top.

## Building a level

A level is a **rail**, the path the player's ship flies along, with things placed along it.

1. **Pick or add a level.** Click it under **Levels**, or press **New** under the list and give it a name.
2. **Shape the rail** in the **Rail (plan)** inset. Drag a control point to bend the path, double-click the line to add
   a point, and press **Del** to remove the selected one. **New weaving rail...** in the Inspector makes a fresh winding
   rail for you.
3. **Move along it.** Use the mouse wheel to pan along the rail and Ctrl+wheel to zoom. Click the ruler to move the
   **cursor** (the orange line); the **Pilot's eye** inset shows what the player sees from there.
4. **Place things.** Pick an enemy or prop in the **Palette**, then click in the viewport. Items snap to 10 units; hold
   **Alt** to place them freely. Right-click drops the tool.
5. **Edit them.** Click to select, Shift+click to add to the selection, or drag a box around several. Drag to move.
   The Inspector shows the selection's settings (health, pattern, timing and so on). Ctrl+D duplicates; Del deletes.
6. **Scatter zones** fill stretches of the level with rocks, trees, towers or buildings, with no placing by hand. Add
   one from the palette or with **Add whole-level zone**, then choose what it puts down in its Inspector.
7. **Set the goal and checkpoints** in the Inspector: where the level ends, and the midway and pre-boss restart points.
8. **Choose the boss**: pick it from **Boss**, and optionally name a **Pilot** for it and write their **Pilot lines**.
   They're the taunts heard during the fight.

A level's **Mode** can be **Rail** (on the rail, ending in a boss) or **Dogfight** (free flight in an arena, won by
shooting down a set number of aces).

## The world: environment

![The Environment tab](images/editor-environment.png)

The Inspector's **Environment** tab sets how the level looks:

- the kind of place (planet surface, space or nebula);
- the ground: pattern, colours and scale;
- the sky gradient;
- night and weather (rain, snow, ash);
- fog, clouds and a backdrop.

The quickest start is a **preset**, such as *Storm City (night, rain)* in the picture. Pick one, then adjust from there.
You can also choose the level's music.

## Briefings

![The Briefing tab](images/editor-briefing.png)

The **Briefing** tab writes the scene before the level: lines spoken by the admiral, your lead pilot, a wingmate, or a
named speaker with a portrait. For each line you set:

- who speaks it;
- the text;
- how long it holds.

**Preview briefing** plays it exactly as the player will see it, and **Esc** returns to the editor.

Speaker choices such as **Lead** and **Wingmate 1** follow whichever pilots the squad has, so if you change the squad
the briefing still makes sense.

## The squad and ship

![The Squad and ship page](images/editor-squad.png)

**Squad and ship** sets:

- the campaign's **title** and its **epilogue** (the text shown when the campaign is won);
- the **ship class**;
- the **lead pilot** and three **wingmates**, from the roster of pilots;
- the starting **lives** and **bombs**;
- whether the campaign opens with a hangar launch.

The radio chatter in every level follows the squad you choose.

## The galaxy map

![The galaxy map page](images/editor-galaxy.png)

The galaxy map is how the player moves between levels.

1. **Add bodies** from the Palette: planets, asteroid belts, armadas and nebulae. Select one to set its look in the
   Inspector.
2. **Add a node** for each level. With a body selected, **Add node on selected body** pins the node to it; otherwise
   **Add node (free)** places one on its own. Set which level each node starts in the Inspector.
3. **Link routes** with the **Link tool**: click one node, then another. Routes are one-way; right-click a route to
   delete it. A node with two routes out gives the player a choice.
4. Move things by dragging (Alt+drag moves them up and down). Use right-drag to orbit, middle-drag to pan and the wheel
   to zoom. **Frame all** brings everything into view.

The map also has its own music, set in the Palette.

## Play-testing and validation

- **F5** flies the current level from the cursor, with your unsaved changes. **Shift+F5** flies it from the start.
  **Esc** comes back with your view and selection as they were.
- **Play → Play campaign** runs the whole campaign from the title screen.
- The **Validation** panel lists anything that would break or spoil the campaign. Examples are a galaxy node no
  route reaches, a checkpoint off the end of the rail, or a line that's too long for the briefing box. Click a problem to go to it.
  "No problems found" means you're good to go. Errors block exporting.

## Saving

- **File → Save** (Ctrl+S) saves to the campaign's folder.
- **File → Save as...** saves a copy under a new folder name in `Documents\PolyGunner\Campaigns`. Use it for a new
  campaign, or to branch off a copy of one you're changing.
- **File → Open...** lists your campaigns. **File → New campaign** starts an empty one.

A campaign is a folder of plain JSON files:

- `campaign.json`: the title, squad and epilogue;
- `galaxy.json`: the map;
- `levels/*.json`: one file per level.

That makes it easy to back up, compare, or keep in version control. The editor keeps a `.bak` of each file it
replaces. Ctrl+Z and Ctrl+Y undo and redo.

## Sharing a campaign

![Share campaign](images/editor-share.png)

**File → Share campaign...** saves the whole campaign as **one `.pgcampaign` file**: the galaxy map, every level and
every briefing. It goes to `Documents\PolyGunner\Shared` unless you choose somewhere else. Send that file to anyone
with PolyGunner.

To **open a shared campaign**:

- **Double-click** the `.pgcampaign` file. It's imported into your campaigns and opens in the editor.
- **Right-click → Play in PolyGunner** to play it without importing it.
- Or use **File → Import campaign...** in the editor:

  ![Import campaign](images/editor-import.png)

  It lists the `.pgcampaign` files in `Documents\PolyGunner\Shared` and in your Downloads folder, or you can paste
  any path.

An import never overwrites one of your campaigns. If the name is taken, the new one is called *Name (2)*. A file that
isn't a valid campaign is refused, with nothing left behind.

## Exporting a stand-alone game

![Export game](images/editor-export.png)

**File → Export Game...** turns the campaign into a game anyone can play, even without PolyGunner:

- Give it a **title** and an **output folder** (an empty folder, or an earlier export to update).
- The export holds the game engine and your campaign. The exe is named after your title (for example
  `Brine Run.exe`).
- It starts at your campaign's title screen, with the editor and the debug keys switched off.
- It includes everything it needs to run (including .NET), along with PolyGunner's licence and third-party notices.
  Keep those files in the folder.

Zip the folder and share it. The export copies the campaign as it is at that moment, saved or not, and an export is
blocked while the Validation panel shows errors.

## Keys and mouse

| Where | Input | Does |
|---|---|---|
| Anywhere | Ctrl+S / Ctrl+Z / Ctrl+Y (or Ctrl+Shift+Z) / Ctrl+D / Del | Save / undo / redo / duplicate / delete the selection (or the selected rail point, node or body) |
| Anywhere | F5 / Shift+F5 | Play-test from the cursor / from the start; Esc comes back |
| Level view | Wheel / Shift+wheel / Ctrl+wheel | Pan along the rail / pan up and down / zoom |
| Level view | Middle-drag | Pan |
| Level view | Click or drag on the ruler | Move the cursor |
| Level view | Click / Shift+click / drag in space | Select / add to the selection / box select |
| Level view | Drag an item | Move it, snapped to 10 units; hold Alt for free |
| Level view | Palette item, then click | Place it (Alt: unsnapped); right-click drops the tool |
| Rail (plan) inset | Drag a point / double-click the line / Del | Move / add / remove a rail control point |
| Box inset | Drag | Move the selection across the flight box |
| Galaxy page | Click / drag / Alt+drag | Select / move across the map / move up and down |
| Galaxy page | Right-drag / middle-drag / wheel | Orbit / pan / zoom |
| Galaxy page | Link tool, then click two nodes / right-click a route | Add a route / delete it; Esc cancels the tool |
