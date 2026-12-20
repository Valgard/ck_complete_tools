# Add the missing tools as runtime items under fixed ObjectIDs

- Status: accepted
- Date: 2026-10-10

## Context and Problem Statement

Vanilla Core Keeper gives the five core tools — shovel, hoe, pickaxe, fishing
rod, sledge hammer — a variant in most materials from Wood to Relucite, but not
in all: twelve combinations are missing, and all six vanilla sledge hammers are
loot only, as are the Garden Trowel and both Hand Drills. Complete Tools fills
the twelve gaps and lets a player opt into crafting the loot-only tools.

That raises more questions than "add twelve items". New items need values that
read as if Pugstorm had made them; they have to appear at workbenches that
other mods also write to; a craft has to produce the same item on a client and
a dedicated server; and an opt-in that the game bakes into its database has to
reach the bake. The hardest of these turned out to be the item identity.

## Decision Drivers

- A craft sends the item's `ObjectID`, not a slot, and the server checks only
  materials and station conditions. Client and server must therefore agree on
  every new item's id, or the server refuses the craft or makes something else.
- Coexist with mods that touch the same workbenches (Caveling Divining Rod,
  CoreLib's own workbenches) and with mods that add items of their own.
- Sandbox-clean (`skipSafetyChecks: false`), and no log spam: the loader shows
  only the first exception any mod throws, and a missing window title logs
  every frame.
- No values invented where the game already has a rule.

## Considered Options

For the identity — the decision everything else rests on:

1. **Fixed data-block address only.** The game numbers modded objects with a
   counter in database order, and blocks are ordered by address, so a fixed
   address per item was expected to give a fixed number.
2. **Addresses chosen to sort first**, so that our blocks are numbered before
   every foreign one.
3. **Pre-seeded ObjectIDs.** Write a fixed id per object name into
   `ModAPIAuthoring.ObjectIDLookup` before the conversion; an id found there
   becomes the object's preferred index and bypasses the counter.

## Decision Outcome

Chosen: **pre-seeded ObjectIDs (3)**, with the fixed address kept as a second
line. Option 1 failed when measured: CoreLib creates its workbench blocks, and
Caveling Divining Rod its rod, with a random address per process, so they land
on either side of ours and shift the counter. The Relucite Pickaxe got 32870 on
the client and 32874 on a dedicated server; the server refused the craft, and
the client showed the materials vanish and come back. The CoreLib side is
reported upstream as CoreLib issue #53. Option 2 only narrows the same
dependency — the numbering would still be a function of every other installed
mod's addresses and would not survive a second mod using the same trick.

Each id is FNV-1a of the object name into 50000–59999, with linear probing on a
collision, so the catalogue of new tools is append-only. Verification reads
`API.Authoring.ObjectProperties`, which the conversion fills, never
`GetObjectID`, which reads the very lookup we seeded and would echo the seed
whatever happened. Recipe ingredients are seeded too: the managed `ObjectInfo`
is snapshotted before the conversion and resolves ingredient names through the
same lookup, which at that moment holds only our names — without vanilla's,
Item Browser crashed on our recipes.

The remaining decisions follow from the drivers:

- **Twelve runtime `EntityAuthoringDataBlock`s with prefabs of their own**,
  registered in `EarlyInit`, rather than authored data-block assets — the
  runtime path was proven in this workspace, the asset path was not.
- **Values from neighbours.** Type traits (swing, reach, power and damage
  multipliers, attack sounds) come from the vanilla tool of the same type, tier
  traits (light, repair cost) from the vanilla item of the same material; level
  only through area and rarity, which the game recomputes from anyway. Sounds
  count as type traits because vanilla gives no shovel or hoe a sound of its
  own and every hammer the same one. Four power multipliers depart on purpose,
  each to land on a threshold:
  - Copper Fishing Rod ×0.8 — stays below the Larva Hive water, so the Tin rod
    keeps its role.
  - Solarite Sledge Hammer ×0.7 — breaks its own tier's walls, as every vanilla
    hammer does, without reaching further.
  - Relucite Sledge Hammer ×0.85 — always breaks Excavation Rock, stays below
    the pickaxe.
  - Relucite Pickaxe ×0.89 — always breaks both common Excavation walls, never
    a City wall, whatever its random factor.
- **Workbench placement by a pure planner.** The setting changes what a slot
  holds, never where it is, so a slot's index is the same in both layouts. At
  Galaxite and Solarite the tools fill vanilla's existing gaps, each written
  only over a true placeholder and skipped with an error if another mod holds
  it. Everywhere else they form a window of their own after the list's *current*
  end, padded to the next six-slot boundary; a station that would need a sixth
  window is skipped. Trailing placeholders are not written, because a last range
  they leave short of six slots can open an empty window. The injection runs on
  the first `Update`, after every mod's `Init`: Caveling Divining Rod appends in
  its own `Init`, and the loader's order between independent mods is not ours to
  choose. Added windows get vanilla's `tools` title through a postfix on
  `CraftingBuilding.GetCraftingUISettings`, because titles live on a graphical
  prefab out of runtime reach.
- **The setting is per player.** A Mod Settings Menu v1 toggle, bound in
  `EarlyInit` and read once by the workbench injection on the first `Update`,
  applied only after a restart. v1 has no access level, and code against the
  unpublished v2 API would fail to compile for every v1 user. Enforcing it on a
  server would need a check in `InventoryUpdateSystem.ProcessCraftingJob`, which
  is Burst-compiled and handles every inventory change; un-Bursting it is
  process-wide and its cost unmeasured, so it is not done.
- **Vanilla corrections in a `PugDatabasePostConverter.PostConvert` prefix**:
  the Galaxite Sledge Hammer gains a Coral Wood Plank handle like every other
  hammer, the Galaxite Shovel goes from 3×3 to 4×4 so shovel sizes rise
  regularly. Both edits are idempotent and nothing is written to disk. The
  shovel's vanilla text still says 3×3: the only route to change it is a
  `Localization.csv` override, which the loader merges into the game-wide file,
  where it would outlive an uninstall that reverts the shovel.
- **Loot through CoreLib's `LootDropModule`, random list only.** An entry
  appended to a table's guaranteed list after load is never reached. Weights
  are solved with the game's own chance formula.
- **Bare object names** (`ReluciteMiningPick`, `SolariteSledge`), like vanilla
  and like Caveling Divining Rod. None exists in vanilla's `ObjectID` enum; if
  Pugstorm adds one, removing our copy lets save loading carry players' items
  over by name.

### Consequences

- **An object name is permanent.** It is the identity in saves, the
  localisation key, the sprite pins and, through the hash, the ObjectID. A
  renamed object or a changed derivation breaks multiplayer between versions
  and orphans saved items.
- Ids come from a range the counter does not reach today; a mod set large
  enough to count into 50000 could collide, which the verifier logs as an
  error.
- A player with the setting on can craft hammers on a server whose setting is
  off. Both descriptions say so.
- A foreign mod that fills a Galaxite or Solarite gap first costs that one
  entry, with a log line. If Caveling Divining Rod is switched off live, it
  removes its entry and shifts our Iron window until a restart; the fix belongs
  in the rod.
- The mod depends on CoreLib, Simple Crafting Pool Extender (a fourth window
  per station) and Mod Settings Menu, and is `requiredOn: 3`.

### Confirmation

The in-game acceptance run of 2026-10-10 on Core Keeper 1.3.0.6, client and
local dedicated server, passed all fourteen tests in `docs/manual-tests.md`:
among them the twelve `ObjectID` lines identical on client and server and every
new tool crafted on both, the setting-off workbenches looking vanilla, every
added window titled, and Caveling Divining Rod's entry and ours side by side.
The planner, the catalogue and the id derivation are checked offline by
`tests/catalog-harness`.

## Pros and Cons of the Options

### 1. Fixed data-block address only

- Good, because it needs nothing beyond the registration call.
- Bad, because it does not work while any installed mod uses random addresses
  — measured, see above.

### 2. Addresses chosen to sort first

- Good, because it would survive today's random-address blocks.
- Bad, because the ids still depend on every other mod's addresses and break
  as soon as a second mod does the same.

### 3. Pre-seeded ObjectIDs

- Good, because the id depends only on the object name — not on the mod set or
  the process.
- Good, because it is sandbox-clean: the lookup is public, and CoreLib reaches
  it the same way.
- Bad, because it writes into a game dictionary whose preferred-index path is
  an implementation detail, and it freezes every object name for good.

## More Information

The design this record distils, with every number, recipe, slot index and loot
weight, was deleted in the commit that added this record. To read it:

~~~bash
git show "$(git rev-list -1 HEAD -- docs/specs/2026-10-08-complete-tools-design.md)^:docs/specs/2026-10-08-complete-tools-design.md"
~~~

The working detail — mechanisms with their decompile citations, the prefab and
sprite tooling — is in `CLAUDE.md`; the values themselves live in
`tools/set_prefab_values.py` and `unity/CompleteTools/ToolCatalog.cs`.
