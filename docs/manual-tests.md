# Manual tests

The catalogue and the slot planner have an offline harness (`dotnet run
--project tests/catalog-harness`). Everything else — the items, the workbenches,
the vanilla corrections, loot, multiplayer — only shows in the running game, so
it is checked here after a build. The fifteen tests below are the release
acceptance list; the table under [Results](#results) records the last run.

## Setup

**Mod set.** Only Complete Tools and its three dependencies: CoreLib, Simple
Crafting Pool Extender and Mod Settings Menu. Test 13 adds Caveling Divining Rod,
and nothing else is added anywhere. Two mods in particular must be off:

- **Tool Resizer** overwrites the tile size of every shovel and hoe, so tests 5
  and 7 would measure it instead of this mod.
- **General Mod Config Menu** switches off config saving for every CoreLib config
  file but CoreLib's own, so the setting never reaches `config.cfg` and the
  setting-on tests silently run with the setting off.

No mod.io subscription of Complete Tools may be active beside the dev build: the
loader runs only one copy of a mod, and the log line `Loading mod with ID
<modId>` says which (a dev build has the fake id 9999983).

**Builds.** From the mod repo root (from a worktree the path is
`../../../utils/build.sh`):

~~~bash
direnv exec . ../utils/build.sh                                # normal build
MOD_DEV_FLAGS=TestFixtures direnv exec . ../utils/build.sh     # fixture build
~~~

`MOD_DEV_FLAGS` regenerates `unity/CompleteTools/Generated/DevFlags.generated.cs`
on every build, so the flag is on only in the build that sets it. The fixture
build multiplies every loot weight by 50 and changes nothing else; only test 11
needs it. **Rebuild normally afterwards**, or the fixture build stays installed.

**The setting.** Options → Mod settings → Complete Tools → *Loot-only tools
craftable*. It is read once per launch, before the workbenches are built, so a
change needs a restart. To get back to the default (off), delete
`mods/CompleteTools/config.cfg` in the player's data folder.

## Reading the log

Every line the mod writes starts with `[CompleteTools]`, so `grep
'\[CompleteTools\]' Player.log` shows all of them. On a dedicated server the
same lines are in `CoreKeeperServerLog.txt` (`utils/server.sh log`).

A healthy session prints these groups. On 1.3.0.6 they came in this order on the
client and the dedicated server alike; the lines within a group follow the game's
iteration order, so do not read a fixed order into them:

1. At load, twelve `Registered <name>` lines, one per new tool.
2. At startup, once per process, during the startup conversion: `GalaxiteShovel:
   size 3x3 -> 4x4` and `GalaxiteSledge: recipe gains 20 CoralPlank`.
3. `Mod initialized.`
4. Nine `<Station>: <n> slots written, the list has <m> entries` lines, one per
   workbench, in the first frame after every mod's `Init`. On vanilla lists:

   | Station | setting off | setting on |
   |---|---|---|
   | `WoodenWorkBench` | 0 / 17 | 2 / 19 |
   | `CopperWorkbench` | 1 / 19 | 2 / 20 |
   | `TinWorkbench` | 0 / 18 | 2 / 20 |
   | `IronWorkBench` | 0 / 18 | 2 / 20 |
   | `ScarletWorkBench` | 0 / 18 | 2 / 20 |
   | `OctarineWorkbench` | 1 / 19 | 2 / 20 |
   | `GalaxiteWorkbench` | 2 / 18 | 2 / 18 |
   | `SolariteWorkbench` | 3 / 18 | 3 / 18 |
   | `VoidAltarWorkbench` | 8 / 16 | 9 / 17 |

   (`n / m`. With the setting off a station whose only additions are loot tools
   writes nothing, and the Galaxite and Solarite counts include the empty slot
   written in place of the hammer.)
5. After the object database has been converted, once per process, twelve
   `ObjectID <name> = <id>` lines. A line is printed only for an id the converted
   database confirms, so a missing line (with its error) is the failure signal. The ids
   are fixed:

   | Name | id | Name | id |
   |---|---|---|---|
   | `WoodSledge` | 57218 | `SolariteShovel` | 54037 |
   | `CopperFishingRod` | 59331 | `ReluciteShovel` | 56775 |
   | `OctarineHoe` | 55524 | `ReluciteMiningPick` | 52045 |
   | `GalaxiteHoe` | 58438 | `ReluciteFishingRod` | 53007 |
   | `SolariteHoe` | 58170 | `SolariteSledge` | 58092 |
   | `ReluciteHoe` | 59368 | `ReluciteSledge` | 56866 |

CoreLib adds its own loot lines (test 10). Anything else from the mod is a
warning or an error, and each names what it skipped: a missing prefab
(`No prefab for <name>`), an ObjectID that is not the fixed one or collides with
another object, a recipe ingredient the database cannot resolve, a workbench slot
another mod already holds (`slot <i> is occupied by <item>, skipping <tool>`), a
station that would need a sixth window, a vanilla item the corrections could not
find, or an exception from a lifecycle method. Also watch for the game's own
`Missing title for crafting UI window`: if it appears, the window titles are
broken, and it repeats every frame while a workbench is open.

## The tests

### 1. Setting off: four workbenches look vanilla

Setting off, restart. Open the Wood, Tin, Iron and Scarlet workbenches.

Expected: three windows each, exactly the vanilla content; no empty fourth
window. No sledge hammer, Hand Drill, Scarlet Hand Drill or Garden Trowel at any
workbench.

### 2. Setting off: the added windows are titled

Same session. Open the Copper and Octarine workbenches and the Relucite Smithing
Table.

Expected: Copper window 4 holds the Copper Fishing Rod alone, Octarine window 4
the Octarine Hoe alone, Smithing Table window 3 the Relucite Pickaxe, Shovel,
Hoe and Fishing Rod. Each of these windows is titled *Tools* (*Werkzeuge* in
German). The Galaxite workbench shows the Galaxite Hoe in window 1, slot 4; the
Solarite workbench the Solarite Shovel and Hoe in window 1, slots 3–4. No
`Missing title` warning in the log.

### 3. Setting on: every loot tool in its slot

Turn the setting on, restart.

| Workbench | Window | Additions |
|---|---|---|
| Wood | 4 | Wood Sledge Hammer |
| Copper | 4 | Copper Fishing Rod, Copper Sledge Hammer |
| Tin | 4 | Tin Sledge Hammer, Hand Drill |
| Iron | 4 | Iron Sledge Hammer, Garden Trowel |
| Scarlet | 4 | Scarlet Sledge Hammer, Scarlet Hand Drill |
| Octarine | 4 | Octarine Hoe, Octarine Sledge Hammer |
| Galaxite | 1, slots 4–5 | Galaxite Hoe, Galaxite Sledge Hammer |
| Solarite | 1, slots 3–5 | Solarite Shovel, Solarite Hoe, Solarite Sledge Hammer |
| Relucite Smithing Table | 3 | Pickaxe, Shovel, Hoe, Fishing Rod, Sledge Hammer |

Expected: as in the table, every added window titled, no `Missing title` warning.

### 4. Craft each new tool

Same session. Craft each of the twelve once: Wood Sledge Hammer, Copper Fishing
Rod, Octarine Hoe, Galaxite Hoe, Solarite Shovel, Solarite Hoe, Solarite Sledge
Hammer, Relucite Pickaxe, Relucite Shovel, Relucite Hoe, Relucite Fishing Rod,
Relucite Sledge Hammer.

Expected: each craft takes the recipe's materials and yields that tool, with its
own icon and its English or German name and description.

### 5. Power values

Read each new tool's tooltip. The tooltip's mining value leaves out the +20 base
every player has, so it is 20 below the design figure; the other conditions are
shown as they are. Write the values down for test 6.

| Tool | Level | Tooltip | Durability |
|---|---|---|---|
| Wood Sledge Hammer | 1 | mining about +13 | 150 |
| Copper Fishing Rod | 3 | fishing 43–53 | – |
| Octarine Hoe | 11 | – | 250 |
| Galaxite Hoe | 14 | – | 250 |
| Solarite Hoe | 16 | – | 250 |
| Relucite Hoe | 18 | – | 250 |
| Solarite Shovel | 16 | digging 208–254 | 700 |
| Relucite Shovel | 18 | digging 228–278 | 750 |
| Relucite Pickaxe | 18 | mining 839–1025 | 800 |
| Relucite Fishing Rod | 18 | fishing 308–376 | – |
| Solarite Sledge Hammer | 16 | mining 534–653 | 650 |
| Relucite Sledge Hammer | 18 | mining 801–979 | 700 |

Expected: every value inside its range. A range is the random factor of
[0.9, 1.1] the game applies once per item type; the value is fixed per item
type, not per crafted item.

### 6. The same values after a restart

Quit, launch again, read the same tooltips.

Expected: every value identical to test 5. The random factor is seeded from the
item's name hash, and whether that hash is stable across launches is what this
test establishes. It says nothing about ObjectIDs; test 12 covers those.

### 7. Tile sizes

Hold each hoe and shovel and cycle the size with R.

Expected: the Octarine, Galaxite, Solarite and Relucite Hoe reach 6×6, 7×7, 8×8
and 9×9; the Solarite and Relucite Shovel 4×4 and 5×5; the vanilla Galaxite
Shovel now reaches 4×4. Each cycles back to 1×1 after its maximum. The Galaxite
Shovel's own description still says 3x3; that is expected.

### 8. The Galaxite Hoe glows

Hold the Galaxite Hoe in a dark place.

Expected: it casts light like the vanilla Galaxite tools.

### 9. The Galaxite Sledge Hammer recipe

Setting on (the hammer is offered only then). Open the Galaxite workbench.

Expected: the Galaxite Sledge Hammer's recipe lists its Galaxite Bars and 20
Coral Wood Plank; crafting it consumes both. Salvaging one returns bars and
planks, fewer the more worn it is. The log line `GalaxiteSledge: recipe gains 20
CoralPlank` is present.

### 10. CoreLib's loot lines

Any build, any setting. Search the log for CoreLib's `Adding new loot!`.

Expected: eight `<name> is <id>` lines from CoreLib — two per loot entry, one for
each list the drop is written to: four for `WoodSledge` (two tables), two each
for `SolariteSledge` and `ReluciteSledge`. Every id is the fixed one from the
table above, never `0` or `Empty`.

### 11. Loot drops

Four rows add a hammer to a vanilla loot table (`ToolCatalog.Loot`):

| Table | Hammer | Where the table is rolled |
|---|---|---|
| `WoodenDestructible` | Wood Sledge | breaking wooden destructibles (crates, barrels and the like) |
| `WorldChest` | Wood Sledge | opening ordinary world chests |
| `SolariteChest` | Solarite Sledge | opening Solarite-tier chests |
| `ReluciteChest` | Relucite Sledge | opening Relucite-tier chests |

The real weights are low on purpose, so a normal session will not show a drop.
Use the fixture build, which multiplies every one of them by 50 (see [Setup](#setup)).

- `Player.log` holds `Adding new loot!` and the eight lines of test 10.
- Each of the four rows yields its hammer at least once from its own source.
  Break or open that source repeatedly until it does.
- A normal build shows the same log lines and weights at their catalogue values.

Which world objects roll which table is read from the table names, not traced;
a row that never drops may mean its source is a different object.

### 12. Dedicated server

Install the build, then start the local server with `utils/server.sh start`
(it relinks the installed mods first); join it with the client.

1. Compare the twelve `ObjectID <name> = <id>` lines in the client's
   `Player.log` with those in the server log. Expected: identical, equal to
   the fixed ids, and no `[CompleteTools]` error line on either side.
2. Server setting on, client setting on: craft each of the twelve new tools.
   Expected: each arrives as that tool and stays. A wrong id shows as materials
   that vanish for a moment and come back — the server refused the craft.
3. Server setting off, client setting on: craft a hammer. Expected: the craft
   succeeds. This is documented behaviour, not a defect: the server does not
   check what a workbench offers.

The server reads its own `config.cfg`, never the client's, so it stays at the
default (off) unless its own file says otherwise.

### 13. Coexistence with Caveling Divining Rod

Add Caveling Divining Rod with its rod enabled; setting on, restart. Do not
toggle the rod in its settings during the test.

Expected: Iron Workbench window 4 holds the rod alone; window 5 holds the Iron
Sledge Hammer and the Garden Trowel. Both craft. The log line reads
`IronWorkBench: 7 slots written, the list has 26 entries`. With the setting off
the rod stays alone in window 4 and there is no window 5.

### 14. A whole session without complaints

After a session with the setting on and one with it off, each with a world
loaded, every workbench opened and a few tools used:

Expected: no warning or error from Complete Tools in either log, no
`CompileFailed`, no `Missing title for crafting UI window`.

### 15. The Relucite Fishing Rod in lava

At a lava lake in the Desert, and at any water:

1. Relucite rod, lava: the float stays in, and a catch comes up. The log has one
   `Lava fishing active for the Relucite Fishing Rod in <world>` line per world.
2. Relucite rod, water: works as before.
3. While the line is out, and after the catch, the slot, tooltip and rod in hand
   still show the Relucite rod.
4. Switch slots while the line is out in lava. To the Galaxite or Solarite rod:
   the line stays out, because the game ends fishing only for an item that is no
   rod. To a lower rod: the line comes back. To anything else: fishing ends. The
   rod in the first slot is still the Relucite one each time, and also after
   leaving and reloading the world.
5. Solarite rod, lava: still works. Copper rod, lava: the line still comes back.
6. Repeat step 1 on the dedicated server.

## Results

Record each run here: date, game build, client or server, which mods were
loaded, and per test PASS, FAIL or not run, with what was seen when it was not a
plain pass.

**Run of 2026-10-10**, game build 1.3.0.6, client and local dedicated server,
loaded: Complete Tools, CoreLib, Mod Settings Menu, Simple Crafting Pool
Extender; Caveling Divining Rod added for test 13. Test 11 ran on a
`TestFixtures` build the day before; everything else on the normal build.

| Test | Result | Notes |
|---|---|---|
| 1. Setting off: vanilla workbenches | PASS | |
| 2. Setting off: titled windows | PASS | |
| 3. Setting on: loot tools placed | PASS | |
| 4. Craft each new tool | PASS | |
| 5. Power values | PASS | |
| 6. Same values after a restart | PASS | |
| 7. Tile sizes | PASS | Tool Resizer off |
| 8. Galaxite Hoe glows | PASS | |
| 9. Galaxite Sledge Hammer recipe | PASS | |
| 10. CoreLib loot lines | PASS | |
| 11. Loot drops | PASS | fixture build, 2026-10-09 |
| 12. Dedicated server | PASS | the twelve `ObjectID` lines identical on client and server |
| 13. Caveling Divining Rod | PASS | Iron Workbench: rod alone in window 4, Iron Sledge Hammer and Garden Trowel in window 5, both titled "Werkzeuge"; client and server |
| 14. Whole session | PASS | no Complete Tools warning or error, no `CompileFailed`, no missing-title warning |

**Run of 2026-12-29**, test 15 only, game build 1.3.1.3, client and local
dedicated server, with the full everyday mod set (35 mods) rather than the set
above.

| Test | Result | Notes |
|---|---|---|
| 15. Relucite rod in lava | PASS | caught in lava in singleplayer and on the server; the log line appeared once per world; lower rods refused, Galaxite and Solarite unchanged; rod kept after slot switches and a reload |
