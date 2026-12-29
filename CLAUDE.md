# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with
code in this repository.

## What this repo is

A Core Keeper mod that completes the material ladder of the five core tools —
twelve new shovels, hoes, a pickaxe, fishing rods and sledge hammers from Wood to
Relucite — corrects two vanilla items, adds the new hammers to loot, and has one
setting that makes the loot-only tools (all nine hammers, Garden Trowel, both
Hand Drills) craftable. Personal-use, non-commercial (Pugstorm EULA).

The parent `../CLAUDE.md` holds the mod-agnostic SDK guidance shared with the
sibling mods. Why the mod is built this way, and what was rejected: [`docs/adrs/001-runtime-tools-with-fixed-object-ids.md`](docs/adrs/001-runtime-tools-with-fixed-object-ids.md);
the in-game acceptance tests are `docs/manual-tests.md`.

## Build and test

```bash
source .envrc              # or direnv
../utils/build.sh          # from a worktree: ../../../utils/build.sh
MOD_DEV_FLAGS=TestFixtures ../utils/build.sh   # loot weights ×50, for the drop test only
dotnet run --project tests/catalog-harness     # offline: ToolCatalog, SlotPlanner, FixedObjectIds
```

The Unity Editor must be closed for a build. A fixture build stays installed
until the next normal build. The harness compiles `ToolCatalog.cs`,
`SlotPlanner.cs` and `FixedObjectIds.cs` directly, so those three must stay free
of game types.

This mod's fake mod.io id is **9999983**.

## Architecture

Runtime classes in the `CompleteTools` namespace, by when they run:

- **`ToolCatalog`** — pure data: the twelve tools' names (`NewTools`), every
  workbench's additions with index, gate and placement (`Stations`), and the loot
  rows (`Loot`). `NewTools` is **append-only**: `FixedObjectIds` resolves hash
  collisions in its order.
- **`FixedObjectIds`** — each tool's ObjectID, FNV-1a of the object name into
  50000–59999, linear probing on collision. Pure, harness-tested.
- **`SlotPlanner`** — pure: given a station's current list, returns the writes
  or a skip reason. Gap entries (Galaxite, Solarite) overwrite a vanilla
  placeholder at a fixed index and are skipped with an error if another mod holds
  it; window entries pad to the next six-slot boundary after the list's
  *current* end and follow there; a sixth window skips the station.
- **`CompleteToolsMod.EarlyInit`**, in this order: `Settings.Register` (Mod
  Settings Menu toggle), `ItemRegistration.RegisterAll` (one runtime
  `EntityAuthoringDataBlock` per prefab, fixed address; loads CoreLib's
  `EntityModule` and `EquipmentSlotModule`), `ObjectIdSeeder.SeedAll` and
  `SeedIngredients`, `LootRegistration.RegisterAll` (CoreLib
  `LootDropModule.AddNewDrop`, non-guaranteed; CoreLib appends each drop to the
  guaranteed list as well, where it is never reached).
- **`CompleteToolsMod.Update`**, first call: `WorkbenchInjector.ApplyAll` writes
  the planner's result into each station's `CraftingAuthoring.canCraftObjects`.
  Every call: `ObjectIdVerifier.Poll` until the database has converted, then once.
- **`VanillaTweaks`** — Harmony prefix on `PugDatabasePostConverter.PostConvert`
  (only for the object carrying `PugDatabaseAuthoring`): Galaxite Sledge Hammer
  +20 `CoralPlank`, Galaxite Shovel 4×4, both idempotent edits of the vanilla
  `ObjectInfo`. Nothing is written to disk.
- **`LavaFishingSwapSystem` / `LavaFishingRestoreSystem`** — two ECS systems
  around the game's player state update that let the Relucite Fishing Rod fish in
  lava; see below.
- **`WindowTitlePatch`** — postfix on `CraftingBuilding.GetCraftingUISettings`:
  returns a cached copy with the vanilla term `tools` for every window past the
  prefab's titles.

Tools: `tools/set_prefab_values.py` writes every game value of the twelve
prefabs from one table; `tools/recolour_tools.py` makes the sprite masters. Both
are below.

## Gotchas learned here

### ObjectIDs are pre-seeded, not left to the game

A craft sends the item's `ObjectID`, so client and server must agree on it. The
game numbers modded objects with a counter, in database order, and blocks are
ordered by data-block address. A fixed address for our own blocks is **not
enough**: CoreLib creates its workbench blocks (and Caveling Divining Rod its
rod) with a random address per process, and they land on either side of ours.
Measured: the Relucite Pickaxe got 32870 on the client and 32874 on a dedicated
server, the server refused the craft, and the client showed the materials
vanishing and coming back. Reported upstream as CoreLib issue #53.

The fix: `ObjectIdSeeder` writes each name's fixed id into
`ModAPIAuthoring.ObjectIDLookup` in `EarlyInit`. An id already in that lookup
becomes the object's preferred index and bypasses the counter; the conversion
only `TryAdd`s. The fixed address stays as a second line. Consequences:

- **Never rename an `objectName`** and never change the id derivation. The name
  is the identity in saves, the localisation keys (`Items/<name>`), the sprite
  pins and the id; a changed id breaks multiplayer between versions.
- **Verify against `API.Authoring.ObjectProperties`, not `GetObjectID`.**
  `GetObjectID` and `PugDatabase.GetObjectInfo` read the lookup we seeded, so
  they echo the seed whatever the conversion did. `ObjectProperties` is assigned
  only after the startup conversion in `ECSManager.Init` (1.3.0.5–1.3.0.6:
  `Pug.Other:2560`), and its `"name"` entries sit at the index the converter
  used. `ObjectIdVerifier` uses it, which makes its `ObjectID <name> = <id>`
  line evidence rather than an echo: the line is logged only for an id the
  converted database confirms.

### Recipe ingredients must be in the lookup too

`PugDatabase.UpdateEntityMonos` snapshots every block's managed `ObjectInfo`
before the conversion (1.3.0.5–1.3.0.6: `Pug.Other:2551`) and never refreshes
it. It resolves recipe ingredients by name through the lookup, which at that
moment holds only pre-seeded names (ours and any other mod's) and no vanilla
ones — vanilla names arrive during the conversion. So our items'
managed recipes carried `ObjectID.None` ingredients, and Item Browser threw a
`NullReferenceException` in `ObjectUtility.GetValue` on opening its Items tab.
Crafting itself was unaffected (the ECS side resolves at conversion). The bug
appeared only with fixed ids: unseeded items had no id yet at the snapshot and
were skipped. `ObjectIdSeeder.SeedIngredients` maps every vanilla ingredient name
to its enum value first, and the verifier checks the managed recipes.

### The injection runs on the first `Update`, not in `Init`

Caveling Divining Rod fills the first placeholder or appends at the Iron
Workbench in its own `Init`, and the loader's `Init` order between two
independent mods is not ours to choose. If the rod came second it landed inside
our window. The loader calls every mod's `Init` before any mod's `Update` in the
same frame (`PugMod.Loader:1216-1217`), and the world conversion follows later,
on the client at world entry and on a dedicated server from `SceneHandler` (a
startup conversion has already run by then). So the first `Update` sees every
foreign entry and is still early enough.

Residual, rod-side: switching the rod off live removes its entry with
`RemoveAll`, shifting our Iron window until a restart. The fix belongs in the
rod (write a placeholder instead).

### Trailing placeholders can open an empty window

With the setting off, an earlier version left placeholders at the end of the
Wood, Tin, Iron and Scarlet lists, and an empty fourth window appeared. The
cause is vanilla's range check in `SimpleCraftingUIContainer.ShowCraftingUI`: it
stops at the end of the whole buffer, not of the active category, so a last
range shorter than six slots is filled up with the next category's entries and
passes. The Wood workbench itself has no categories and shows no such window
(measured on 1.3.1.3, 2026-12-20); its list does where a higher workbench shows
it as a category. Mechanism: `../docs/ck/database-and-baking.md`, "How a station
window lays out the list". The planner therefore drops placeholder writes past
the list's end and past the last written item. Items never move; only trailing
padding goes.

### Every added window needs a title

A window without a title logs `Missing title for crafting UI window` every frame
(10733 lines in one session). The titles live on the graphical workbench prefab,
which is out of runtime reach, hence the postfix. It never mutates the returned
settings — they are shared by every building of that kind — and recomputes the
window count from the live recipe list, because another mod may have appended or
the planner trimmed.

### Lava fishing is a hardcoded list of two rods

`PlayerState.Fishing.UpdateState` allows lava only for `GalaxiteFishingRod` and
`SolariteFishingRod`, by ObjectID; nothing on a prefab can opt in. It runs in the
Burst-compiled job of `UpdatePlayerStateSystem`, which computes every player
state, so a Harmony patch would take all of that off Burst. Instead the mod uses
the game's own hook groups around that system: the rod's id in `EquippedObjectCD`
becomes the Solarite rod's at the end of `BeforeUpdateStateSystemGroup` and is
restored at the start of `AfterUpdateStateSystemGroup`. If a game update adds
another reader of that id to the fishing state, it will see a Solarite rod.

### Bare object names

The items are named like vanilla (`ReluciteMiningPick`, `SolariteSledge`), with
no mod prefix — as Caveling Divining Rod does. None of the twelve exists in the
vanilla `ObjectID` enum (checked on 1.3.0.6). If Pugstorm adds one, remove our
copy: save loading re-resolves items by name, so players' items carry over.
The sprite sheets were first cut under `CompleteTools_`-prefixed names; see below.

### The vanilla Galaxite Shovel still says 3x3

The only route to change a vanilla text is shipping a `Localization.csv`
override, and the loader merges that into the game-wide file, where it outlives
an uninstall while the shovel reverts to 3×3. Decided: leave the text, say so in
the descriptions.

### The setting is per process

Mod Settings Menu **v1** has no access level, so each process bakes its own
value and the server never checks a station's offer. Enforcing it would need a
check in the Burst-compiled `InventoryUpdateSystem.ProcessCraftingJob`. The value
is read once, by `WorkbenchInjector` on the first `Update`, and the world
conversion bakes the edited lists. `Init` would be early enough for that; it is
bound in `EarlyInit` because that also covers a read during the startup
conversion, which runs between `EarlyInit` and `Init`. The SDK here
may compile against Mod Settings Menu v2 sources, so the build cannot catch a
v2-only call: `Settings.cs` must use only API that the published v1 has, or the
mod fails with `CompileFailed` for every v1 user.

If a player reports the setting not sticking: General Mod Config Menu sets
`SaveOnConfigSet = false` on the CoreLib `ConfigFile`s that exist when one of
its passes runs — its menu's `Awake`, and `ConfigSyncSystem.OnCreate` again for
every new world — skipping files whose path starts with `CoreLib` (ours does
not), so nothing is written. Measured; disabling it fixed the save. Details:
`../docs/ck/persistence.md`.

## Prefabs, values and sprites

**Structure in the Editor, values by script.** The twelve prefabs under
`unity/CompleteTools/Prefabs/` got their component set in the Unity Editor, one
template per tool kind. Every game value comes from
`tools/set_prefab_values.py`:

```bash
uv run tools/set_prefab_values.py            # write (idempotent)
uv run tools/set_prefab_values.py --check    # verify only, exit 1 on mismatch
```

Run it with the Editor closed. It edits only the fields it names, refuses a
prefab whose component set does not match its kind, writes `AreaLevelAuthoring.level`
itself (the conversion reads it as serialized; only the Editor's `OnValidate`
derives it), and verifies through `utils/prefab_query.py`. Its table is the
only copy of the game values: `ToolCatalog.NewTools` carries just the object
names, because nothing at runtime reads more.

**Editing a prefab in the Inspector on macOS.** Fields of a component with a
data-block reference revert in the normal Inspector: its `DataBlockRefDrawer`
throws the `shlwapi.dll` `DllNotFoundException` before the edit is applied. The
**Debug** Inspector works.

**`SupportsCoreLib` on every prefab** references CoreLib's script by the GUID of
the `ck.modding.corelib` package (`0ae7684e…`). If the SDK's CoreLib is a source
clone whose `.meta` files were regenerated, the prefabs show a missing script
and refuse to save; restore the clone's `.meta` files rather than editing the
prefabs.

**Sprites.** Each tool's sheet `unity/CompleteTools/Art/Tools/<name>.png` is cut
from `sources/<name>.pixaki` by the shared `utils/pixaki_to_sheet.py`, against
`sources/<name>.json`; the Galaxite Hoe has a second, emissive sheet. The
masters started as palette swaps of a vanilla sheet of the same kind:

```bash
uv run tools/recolour_tools.py                    # write masters (refuses to overwrite)
uv run tools/recolour_tools.py --cut [<name> …]   # cut masters into sheets, verify
uv run tools/recolour_tools.py --previews <dir>   # vanilla vs recolour contact sheets
```

After a hand edit in Pixaki, only `--cut`; `--force` regenerates and discards
hand edits. The sheet GUID and every `internalID` are pinned in the `.json`.
They are derived from the old prefixed names (`LEGACY_PREFIX =
"CompleteTools_"`), so the rename of the items left every sprite reference
intact; do not "clean up" that constant. Empty grid cells carry one alpha-1/255
marker pixel, or the cutter would close the gap and shift every later frame.

## Dependencies

All three are `required: 1` in `unity/CompleteTools.asset`; the two that provide
C# types, CoreLib and ModSettingsMenu, are also in the runtime asmdef's
`references`:

- **CoreLib** — `EntityModule`, `EquipmentSlotModule` (applies
  `ModToolSizeAuthoring`; without it every new tool works on 1×1) and
  `LootDropModule`.
- **SimpleCraftingPoolExtender** — vanilla shows three windows per station; the
  added ones need the extender's ceiling of five.
- **ModSettingsMenu** — the setting.

`requiredOn: 3`: items, recipes and loot are needed on both sides.

## Not yet built

`docs/roadmap.md` holds the open points, each with what is settled and what is
still to decide — among them whether hand drills and the Garden Trowel get
material versions of their own, which the mod's rule of taking values from
vanilla neighbours cannot answer.

## Publishing

`../utils/upload.sh` publishes to mod.io and the Steam Workshop. The version and
changelog are the topmost `## [x.y.z]` entry of `CHANGELOG.md`; the mod.io
description is `modio-description.md`, the Workshop one `steam-description.txt`
(BBCode). Both descriptions must keep saying that the setting is per player and
that a dedicated server cannot enforce it.

## Conventions

- Documentation files are English; chat answers are German.
- Localisation values avoid U+2026 and U+2014 (the game's font); write `...` and
  `-`.
- The user prefers `git commit --amend` / `git reset --soft` over fix-up commits
  on a personal branch, and `git rebase` over `git merge`.
