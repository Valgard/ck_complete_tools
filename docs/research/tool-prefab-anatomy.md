# Tool prefab anatomy — what a Core Keeper tool item is made of, and how to edit a vanilla one (1.3)

Research for Complete Tools, Task 2. Build: `1.3.0.5-cb48`. Decompile citations are
`<Assembly>:<line>` into
`~/Projects/checkouts/CoreKeeperDecompile-1.3.0.5-cb48/<Assembly>.decompiled.cs`, the
checkout of that build (the unversioned `CoreKeeperDecompile` symlink follows the newest
build, where some lines have moved); asset citations are paths under
`CoreKeeperDecompile-1.3.0.5-cb48/Resources/Assets/`. Script fileIDs were resolved
through `Resources/script_lookup.tsv`. Only static analysis was done: nothing here was
run in game. Every statement marked **inferred** is a conclusion drawn from the code,
and nobody has measured it.

## (a) Components of the five vanilla tool prefabs

The tool prefabs are all flat. Each is one GameObject with a Transform, no child
objects, no SpriteRenderer and no graphical prefab: `prefabInfo.graphicalRef` is zero in
every one of them. The root component is `EntityMonoBehaviourData` (fileID 1814889704),
which holds the whole `ObjectInfo`.

| Component | Shovel (Galaxite) | Pickaxe (Galaxite) | Sledge (Galaxite) | Fishing rod (Solarite) | Hoe (Scarlet) |
|---|---|---|---|---|---|
| `EntityMonoBehaviourData` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `GivesConditionsWhenEquippedAuthoring` | ✓ id 174 (digging) ×1.1 | ✓ id 9 (mining) ×0.83 | ✓ id 9 ×0.65 | ✓ id 46 (fishing) ×0.95 | ✓ empty list |
| `WeaponDamageAuthoring` | ✓ ×0.45 | ✓ ×0.5 | ✓ ×0.2, `cooldown` → CooldownAuthoring | – | ✓ ×0.55 |
| `AreaLevelAuthoring` | Desert(62) → 14 | Desert → 14 | Desert → 14 | Crystal(70) → 16 | Nature(40) → 9 |
| `MeleeWeaponAuthoring` | ✓ hit 1.5, arc 1 | ✓ hit 1.5, arc 1 | ✓ hit 1.4, arc 4 (270°), attackFX 2 | – | ✓ hit 1.5, arc 1 |
| `DurabilityAuthoring` | 650 (×6.5) | 800 (×1) | 600 (×3) | – | 250 (×1) |
| `GlowLightAuthoring` | ✓ cyan 0.5 | ✓ cyan 0.5 | ✓ blue 1.0 | – | – |
| `ResizableTileSizeAuthoring` | ✓ | – | – | – | ✓ |
| `CooldownAuthoring` | – | – | ✓ 0.7 s | – | – |
| `SecondaryUseAuthoring` (windup) | – | – | ✓ windup 0.7, move ×0.5 | – | – |
| `CustomAttackSoundAuthoring` | – | – | ✓ attack/impact sound ids | – | – |

Sources: `GameObject/GalaxiteShovelEntity.prefab:51-230`, `GalaxiteMiningPickEntity.prefab:50-216`,
`GalaxiteSledgeEntity.prefab:53-285`, `SolariteFishingRodEntity.prefab:46-136`,
`ScarletHoeEntity.prefab:50-210`.

The ObjectInfo fields the mod sets, as they appear on the vanilla prefabs:

- `objectType`: Shovel 600, Hoe 601, MiningPick 603, FishingRod 605, Sledge 607
  (`Pug.Base:4878-4885`).
- `rarity`: 2 = Rare (Scarlet hoe 1 = Uncommon). The enum runs Poor −1 … Legendary 4
  (`Pug.Base:4852`).
- `tags`: `1900000022000000`, which is little-endian int32s 25 and 34, i.e.
  **CanBeSalvaged + CanBeUpgraded**. The fishing rod carries only `19000000`,
  CanBeSalvaged (`Pug.Base:4915`).
- `initialAmount` **equals the durability** (650, 800, 600, 250). An item's durability
  is its amount: `ObjectDataCD.amount = initialAmount` at conversion (EMBD
  `Pug.ECS.Conversion:5836`, ObjectAuthoring `:3583`). The fishing rod has no durability
  and `initialAmount: 1`.
- `sellValue: -1`, `variationIsDynamic: 1`, `isStackable: 0`, `craftingTime: 1`.
- `prefabTileSize`: shovel 3×3, hoe 5×5, all others 1×1.
- `iconOffset`: per item, for example shovel (0, −0.1875), pickaxe (0, −0.125), sledge
  (0, −0.25), rod (0.125, −0.1875).
- `icon`, `smallIcon`, `additionalSprites`: see (b).

**Fields that conversion recomputes, so the serialized number has no effect:**
- `WeaponDamageAuthoring.damage` and `GivesConditionsWhenEquipped….value` are
  recalculated from level by `LevelToDamage` and `LevelToEquipmentConditionValues`,
  seeded by `objectID + 1` on EMBD and by `objectName.GetHashCode()` on ObjectAuthoring
  (`Pug.ECS.Conversion:7584-7598`, `:5620-5633`). The multipliers are the inputs that
  matter.
- `AreaLevelAuthoring.level` is the opposite case. **Conversion uses the serialized
  `level` as it is** (`AreaLevelConverter`, `Pug.ECS.Conversion:5800-5809`), and only
  the Editor's `OnValidate` recomputes it from `areaLevel` plus rarity. On an
  ObjectAuthoring prefab that rarity is `ObjectAuthoring.rarity`
  (`Pug.ECS.Authoring:171-202`). Set rarity first, then touch areaLevel, and check that
  the saved `level` matches the spec.
- `DurabilityAuthoring.durability` and `maxDurability` are both set by `OnValidate` to
  base × `durabilityMultiplier`, where base is Hoe 250, Shovel 100, Sledge 200 and
  MiningPick 800 (`Pug.ECS.Authoring:1678-1730`). The converter reads only
  `maxDurability`, `repairMultiplier` and `reinforceCostMultiplier`
  (`Pug.ECS.Conversion:5869-5879`).

**Every one of these authoring components works on an `ObjectAuthoring` prefab.** Their
`entityMono` fields are typed `EntityMonoBehaviourData` (`Pug.ECS.Authoring:167`,
`:5723`, `:1652`), so on a modded prefab they stay null. The converters never read them:
`WeaponDamageConverter` and `GivesConditionsWhenEquippedConverter` explicitly fall back
to `ObjectAuthoring` (citations above), and `AreaLevelConverter`, `DurabilityConverter`
and `ResizableConverter` read only their own fields. `WeaponDamageAuthoring.level` and
`.cooldown`, however, are typed references to the sibling components, so wire them in
the Editor exactly as vanilla does.

### What a modded item prefab carries instead (`caveling-divining-rod`)

`caveling-divining-rod/unity/CavelingDiviningRod/Prefabs/CavelingDiviningRod.prefab`
carries `ObjectAuthoring` (objectName, initialAmount, variation, objectType, tags,
rarity, salvageMultiplier, additionalSprites) and `InventoryItemAuthoring` (sellValue,
icon, iconOffset, smallIcon, isStackable, requiredObjectsToCraft by **objectName**,
craftingTime). It also carries CoreLib's `SupportsCoreLib` marker (script GUID
`0ae7684e…`,
`CoreKeeperModSDK/Library/PackageCache/ck.modding.corelib@…/CoreLib/Entity/Scripts/Component/SupportsCoreLib.cs.meta`),
which Complete Tools does not need without CoreLib.

`ObjectAuthoring.ObjectInfo` is **not a stored field**. Every access builds a fresh
`ObjectInfo` from the components (`Pug.ECS.Authoring:2962`,
`ObjectAuthoringToObjectInfo` `:2983-3052`):

- `additionalSprites` comes from ObjectAuthoring (`:3007`).
- `icon`, `iconOffset`, `smallIcon` and `isStackable`, together with the recipe
  (resolved name → ObjectID via `API.Authoring.GetObjectID`), come from
  `InventoryItemAuthoring` (`:3020-3040`).
- **`prefabTileSize` comes only from a `PlaceableObjectAuthoring`** (`:3012-3019`).
  Without one, the size stays at the default. A tool needs 1×1 or 2×2…9×9.

So a modded tool prefab is `ObjectAuthoring` + `InventoryItemAuthoring` + the same
authoring set as its vanilla neighbour (table above), plus some way to set its size.
Three routes exist to that size:

1. **A postfix on `ObjectAuthoring.ObjectAuthoringToObjectInfo`.** It sets
   `__result.prefabTileSize` for the mod's own items. CoreLib does exactly this for
   modded tools: `ModToolSizeAuthoring { Vector2Int prefabTileSize }` plus
   `[HarmonyPatch(typeof(ObjectAuthoring), "ObjectAuthoringToObjectInfo")]` postfix
   (`mod.io/5289/mods/3177992_8237090/Scripts/EquipmentSlot/Scripts/Component/ModToolSizeAuthoring.cs:7-10`,
   `…/Patch/ObjectAuthoring_Patch.cs:9-17`). Because it patches the source, both the
   baked bank and the managed `PugDatabase.objectsByType` copy (`Pug.Other:325825`)
   receive the size. The method is private, so the patch names it by string. No
   `AccessTools` call is involved, so the patch is sandbox-clean. **Recommended.** One
   caveat: CoreLib applies its patch manually (`EquipmentSlotModule.cs:253`). For loader
   auto-discovery, Complete Tools' own patch class needs a class-level `[HarmonyPatch]`.
2. **`PlaceableObjectAuthoring` on the tool.** It does set the size, but its converter
   also adds `BlocksFlora` and the `PlaceableObject/placeableObject` property
   (`Pug.ECS.Conversion:2975-2983`). That property gates `PlacementHandler.Activate`
   (`Pug.Other:306473`) and the attack/placement checks (`Pug.Other:313983`, `:79762`,
   `:430006`), which would make the tool count as a placeable object. **Not
   recommended.** The side effects are unmeasured.
3. A post-conversion rewrite of the bank blob, as in Tool Resizer. See (c).

## (b) The sprites one tool needs

**The answer is one sprite sheet per tool, plus an optional emissive sheet of the same
layout. The held and swing graphics are drawn per item from that same sheet. They are
not shared per tool type.**

How the game draws it:

- A shovel, hoe, pickaxe or sledge in hand goes through
  `ActivateCarryableItemSpriteAndSkin`. Pickaxe and sledge reach it via
  `SlotPool_MeleeWeapon` (`Pug.Other:312094-312098`), shovel and hoe via their own slots
  (`:312106-312109`), and all four land in the swing branch (`Pug.Other:311636-311665`).
  That method sets `sprite = additionalSprites.Count > 0 ? additionalSprites[0] : icon`,
  then calls `skin.SetSkin(sprite.texture)`, and then
  `SetSpriteRendererEmissive(additionalSprites[1].texture)` when a second entry exists
  (`Pug.Other:311744-311753`).
- `SpriteSheetSkin` (`Pug.Other:377264`) puts that **whole texture** into the shader's
  `_ReplacementTex` / `_UseReplacementTex`. The player's shared swing animation then
  draws its frames out of the item's texture at the template's cell positions. The
  animation (timing, poses) is shared per tool type. The pixels in every frame are per
  item.
- A fishing rod goes through `FishingRodSlot`, which uses `icon` and skins it with
  `icon.texture` (`Pug.Other:311701-311705`). It sets no emissive texture.

Every vanilla sheet has the same layout within its type. This was checked over all of
the vanilla sheets (`Texture2D/*.png`):

| Type | Sheet | Grid | Cells in use | icon / smallIcon |
|---|---|---|---|---|
| Shovel, Hoe | 120×120 | 3×3 × 40 px | 8 (`###/##./###`) | both = cell (0, 80), the top-left |
| Pickaxe, Sledge | 120×120 | 3×3 × 40 px | 7 (`###/##./##.`) | both = cell (0, 80) |
| Fishing rod | 400×400 | 10×10 × 40 px | 69 | icon = (0, 360), smallIcon = (40, 360), a separate small drawing |

The cells hold the icon pose, a motion-smear frame, an impact frame and the held/swing
poses (looked at on `shovel_galaxite.png`). The rod sheet holds the cast, wait and reel
animation.

What the vanilla prefabs reference:

- **Galaxite shovel / pickaxe / sledge:** `icon` = `smallIcon` = `additionalSprites[0]`
  = `<tool>_galaxite_0`, the top-left sub-sprite of `<tool>_galaxite.png`.
  `additionalSprites[1]` = the emissive sprite, whose texture is
  `<tool>_galaxite_emissive.png` (`Sprite/shovel_galaxite_0.asset:10-30`,
  `Sprite/shovel_galaxite_emissive.asset`).
- **Scarlet hoe:** `icon` = `smallIcon` = `hoe_scarlet_0`, with `additionalSprites: []`,
  so the held graphic falls back to `icon`.
- **Solarite fishing rod:** `icon` = `fishing_rod_solarite_0`, `smallIcon` =
  `fishing_rod_solarite_1`, and `additionalSprites[0]` =
  `fishing_rod_sinker_solarite_0`, a 16×16 sprite in a packed atlas. **No code in
  1.3.0.5 reads a fishing rod's `additionalSprites`.** The only readers are the swing
  path and the mount overlay (`Pug.Other:282713`, `:311748`), and the sink renderer
  `PlayerController.fishingRodSink` only gets its position set (`Pug.Other:308545`,
  `:310623`). So the sinker sprite looks like dead data. The line colour is a
  per-ObjectID override list on the player prefab that covers only Galaxite (55) and
  Solarite (56) (`GameObject/Player.prefab:3776-3808`, read at
  `Pug.Other:310585-310590`). **A new rod draws the default line colour** unless a patch
  adds an entry.

Import settings, from `Texture2D/shovel_galaxite.png.meta`: Sprite Mode **Multiple**
(`spriteMode: 2`), 16 PPU, Point filter, no mipmaps, Full Rect, pivot centre, and each
sub-sprite 40×40.

**Sprite count per new tool:**

| Tool | Sheets | Frames to draw |
|---|---|---|
| Shovel, Hoe | 1 (+1 emissive, optional) | 8 |
| Pickaxe, Sledge | 1 (+1 emissive, optional) | 7 |
| Fishing rod | 1 (the small icon is a cell of it) | 69 |

For the twelve tools: four hoes ×8, two shovels ×8, one pickaxe ×7, three sledges ×7 and
two rods ×69 come to **214 frames in 12 sheets**. Emissive sheets would add more.
Vanilla gives emissive sheets only to Galaxite tools and the legendary pickaxe. Most
frames are the same tool rotated, so recolouring the same-type vanilla sheet of a nearby
material is the cheap path. Vanilla sheets exist for these: shovel up to Galaxite, hoe
up to Scarlet, pickaxe up to Solarite, sledge up to Galaxite, rod up to Solarite.

**Can a modded ObjectAuthoring prefab carry these graphics? Yes.** `icon`, `smallIcon`
and `iconOffset` sit on `InventoryItemAuthoring`, `additionalSprites` sits on
`ObjectAuthoring`, and both are copied into the ObjectInfo (`Pug.ECS.Authoring:3007`,
`:3026-3028`), which the held-item code reads through `PugDatabase.GetObjectInfo`
(`Pug.Other:311634`). The condition that matters: **the referenced sprite has to be a
sub-sprite of the full sheet texture.** The held graphic uses `sprite.texture`, not the
sprite's rect. `caveling-divining-rod`'s icon is a single-sprite 1:1 PNG, which works
for an inventory icon and would give a wrong swing graphic. **Inferred:** if the build
packed the sprite into a sprite atlas, `sprite.texture` would become the atlas and break
the skin. Nothing indicates that ModBuilder atlases anything, but this has not been
checked.

## (c) Editing a vanilla item's `requiredObjectsToCraft` and `prefabTileSize`

**Verdict: Harmony-prefix `PugDatabasePostConverter.PostConvert` and mutate the vanilla
authoring `ObjectInfo` there. This works on client, host and dedicated server. A direct
edit from `Init` works on client and host but is unreliable on a dedicated server, and
an edit from `EarlyInit` is impossible because the vanilla blocks are not loaded yet.
The post-conversion blob rewrite is a fallback the mod does not need.**

What the code shows:

1. The bank is built in `PugDatabasePostConverter.PostConvert`. It reads
   `ScriptableData.GetDataBlocks<EntityAuthoringDataBlock>()` (`Pug.Other:3718`) and
   takes `prefab.GetComponent<IEntityMonoBehaviourData>().ObjectInfo` from each block
   (`:3740`). It copies `prefabTileSize` (`:3785`) and `requiredObjectsToCraft` element
   by element (`:3792-3797`) into the blob. For vanilla, `ObjectInfo` is the persistent
   serialized field (`EntityMonoBehaviourData.ObjectInfo => objectInfo`,
   `Pug.ECS.Authoring:1809`, `:1817`), so a mutation sticks. The managed
   `PugDatabase.objectsByType` stores **the same instance** (`Pug.Other:325775-325825`),
   so recipe UI, sell value and salvage see the change too.
2. At runtime, size is read from the blob: `GetCurrentSize` →
   `entityObjectInfo.prefabTileSize`, and through
   `EquipmentSlot.GetTileSizeFromVariation` for prefabs that have `ResizableTileSizeCD`
   (`Pug.Other:306420-306449`). `ResizableTileSizeCD` itself stores only
   `StartOnSmallestSize` (`Pug.ECS.Conversion:2263-2271`). No per-entity copy of the
   size needs changing.
3. Conversion runs in `ECSManager.StartEcs` → `ConvertAuthoringDataRoutine`, server
   world first and then client world (`Pug.Other:2762-2850`). It runs on **entering a
   world**: `SceneHandler` (`Pug.Other:383130`) and `RadicalJoinGameMenu` (`:351545`).
   **Correction:** it also runs once at startup. `ECSManager.Init` configures the
   post-converters and converts `serverAuthoringPrefab` (`Pug.Other:2550-2554`), between
   `EarlyInit` and `Init`, and the 1.3.0.6 client and server logs both show `PostConvert`
   firing there. So `PostConvert` runs once at startup and then once per world load,
   which is why the prefix below has to be idempotent.
4. `IMod.Init` runs on the loader's first `Update` (`PugMod.Loader:1214-1216`, dispatch
   `:842-862`). On a client that is long before any world is entered, so an `Init`-time
   edit of the vanilla prefab is in time. `caveling-divining-rod` relies on exactly that
   for `CraftingAuthoring.canCraftObjects`. On a **dedicated server, `Init` runs after
   `StartEcs`**, according to repo `CLAUDE.md` § "Burst-compiled systems" and the
   `reference_ck_burstdisabler_dedicated_server` memory. That ordering was measured
   there, not re-traced here. (Corrected 2026-12-18: that is the 1.2 order. Since
   1.3 the dedicated server's `StartEcs` runs the loader's update before it
   converts its world, so `Init` comes first there too; see the core_keeper
   handbook, database-and-baking.)
5. `EarlyInit` is too early. Runtime data blocks are refused once
   `ScriptableData.isLoading || isLoaded` (`PugMod.Loader:2286-2289`), which means
   ScriptableData has not loaded during `EarlyInit`, and `GetDataBlocks` is a plain
   dictionary lookup that returns null when no list exists (`ScriptableData:1426-1440`).
   **Inferred:** `GetDataBlocks<EntityAuthoringDataBlock>()` returns null or nothing in
   `EarlyInit`, so the vanilla prefabs cannot be reached there.

The approach that follows from this is a
`[HarmonyPatch(typeof(PugDatabasePostConverter), "PostConvert")]` prefix that:

- returns early unless `authoring` has `PugDatabaseAuthoring` (the same guard the
  original uses, `Pug.Other:3711`);
- finds `ObjectID.GalaxiteSledge` (65) and `ObjectID.GalaxiteShovel` (38) among the
  blocks' `IEntityMonoBehaviourData.ObjectInfo` (`Pug.Base:2181`, `:2197`);
- sets `prefabTileSize = new Vector2Int(4, 4)` on the shovel;
- appends `new CraftingObject { objectID = ObjectID.CoralPlank /*1031*/, amount = 20 }`
  to the sledge, **only if no CoralPlank entry exists yet** (`Pug.Base:2426`;
  `CraftingObject` is the global class, `Pug.Base:4709`). Today the sledge recipe is
  `GalaxiteBar ×21` only (`GalaxiteSledgeEntity.prefab:99-101`).

These are absolute edits, so they are idempotent across the repeated conversions. That
property is required, because the `ObjectInfo` persists across world loads
(`docs/ck/database-and-baking.md`, "Idempotency is your problem"). `PostConvert` is
managed code, so no BurstDisabler is needed. Nothing persists outside the running
process, so uninstalling reverts both edits by itself.

**The fallback** is Tool Resizer's `ToolResizeSystem`
(`mod.io/5289/mods/6041499_8257715/Scripts/ToolResizer.cs:41-100`). It is an `ISystem`
that, once the `DatabaseBankCD` singleton exists, writes `prefabTileSize` into the blob
by `ref`. It reaches only the bank and leaves the managed `ObjectInfo` alone, so the
managed `PugDatabase.GetObjectInfo` size readers (`Pug.Other:265137-265182`, `:284212`)
would keep 3×3. It also cannot change a recipe's length. **Interaction:** with Tool
Resizer installed, its system overwrites every shovel and hoe in the blob with 9×9 after
conversion, Complete Tools' items included.

## Concerns for the plan

- **The handbook contradicts itself on ordering.** `docs/ck/database-and-baking.md` § "a
  config value the bake reads must be bound in EarlyInit" says "EarlyInit → conversion →
  Init". `docs/ck/mod-anatomy.md` (lifecycle table) says "Init: the game database is not
  baked yet". The code fits mod-anatomy for a client and the database-and-baking order
  for a dedicated server, because conversion happens at world entry (`Pug.Other:2762`).
  Both chapters need correcting.
- **The art effort is dominated by the two fishing rods**: 69 frames each, against 7 or
  8 for every other tool.
- **New rods get the default line colour**, because the gradient overrides are keyed by
  vanilla ObjectID on `Player.prefab`.
- **Modded tool size needs the `ObjectAuthoringToObjectInfo` postfix**, or CoreLib's
  `ModToolSizeAuthoring`, which would mean taking a CoreLib dependency.
  `PlaceableObjectAuthoring` is the obvious choice and probably the wrong one.
- Two **inferences need an in-game check**: that `GetDataBlocks` is empty in
  `EarlyInit`, and that an `ObjectAuthoring` sheet sprite skins the swing animation
  correctly when it comes out of a mod bundle.
