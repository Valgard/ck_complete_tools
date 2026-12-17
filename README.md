# Complete Tools

A Core Keeper mod that gives the five core tools — shovel, hoe, pickaxe, fishing
rod and sledge hammer — a version in every material from Wood to Relucite, and
lets you opt into crafting the tools the game otherwise only hands out as loot.

## Features

- **Twelve new tools** fill the gaps in the material ladder:

  | Tool | New materials | Workbench |
  |---|---|---|
  | Shovel | Solarite, Relucite | Solarite Workbench, Relucite Smithing Table |
  | Hoe | Octarine, Galaxite, Solarite, Relucite | the workbench of each material |
  | Pickaxe | Relucite | Relucite Smithing Table |
  | Fishing rod | Copper, Relucite | Copper Workbench, Relucite Smithing Table |
  | Sledge hammer | Wood, Solarite, Relucite | loot; craftable with the setting on |

  Each follows its vanilla neighbours: level and power grow with the material,
  hoes grow their area one step per tier up to 9×9, shovels one step every other
  tier up to 5×5, and the recipes use the handle material of their tier. The Relucite
  Pickaxe breaks the common walls of Breaker's Reach; the Relucite Fishing Rod
  reaches its water without other gear.
- **Loot-only tools craftable — optional, off by default.** One setting under
  Options → Mod settings adds all nine sledge hammers, the Garden Trowel, the
  Hand Drill and the Scarlet Hand Drill to their workbenches. It needs a restart.
- **The new hammers drop as loot** whether or not the setting is on: the Wood
  Sledge Hammer from wooden destructibles and world chests, the Solarite and
  Relucite ones from chests of their tier.
- **English and German**, following the in-game language.

## Changes to vanilla items

Always on, and undone when the mod is removed:

- **Galaxite Sledge Hammer** — its recipe gains 20 Coral Wood Plank, the handle
  every other hammer already has. Sell value and salvage follow the recipe.
- **Galaxite Shovel** — reaches 4×4 instead of 3×3, so shovel sizes rise
  steadily from tier to tier. Its in-game description still says 3x3: the text
  belongs to the game, and replacing it would outlive the mod.

## Requirements

- Core Keeper 1.3.1 (verified on 1.3.1.3); version 1.0.0 is the last for 1.3.0
- [CoreLib](https://mod.io/g/corekeeper/m/corelib) — item registration, loot and tool sizes
- *Simple Crafting Pool Extender* — the extra workbench windows
- *Mod Settings Menu* — the setting

## Installation

Subscribe in-game through the **Mods** menu or on mod.io and restart the game.
The three dependencies are installed with it.

## The setting and multiplayer

The setting is per player: each game reads its own. In single-player it does
exactly what it says. In multiplayer, hosted or dedicated, the host cannot
forbid it — the server checks a craft's materials, not what the workbench
offers, so a guest with the setting on can craft hammers in a world whose host
has it off.

Everything else works on dedicated servers. The mod must be installed on both
sides. Every new item has a fixed ID that does not depend on which other item mods
are installed, so client and server agree on what a craft produces.

## Compatibility

- **Tool Resizer** and **PlacementPlus** set tool sizes themselves and override
  the sizes listed here. Harmless.
- **Caveling Divining Rod** and other mods that add to the same workbenches keep
  their own place; this mod's window goes after theirs.
- A mod that fills one of the empty slots in the first window of the Galaxite or
  Solarite workbench before this mod does keeps it; the tool meant for that slot
  is left out and the log says so.
- **General Mod Config Menu** turns off saving for the config files of other
  mods. If the setting does not stick, that is the cause.

## Known limitations

- The new fishing rods draw the default fishing line, like most vanilla rods;
  the game colours the line only for the Galaxite and Solarite rods.
- Switching Caveling Divining Rod off in its settings during a session shifts
  the Iron Workbench window until the next restart.

## Localisation

English and German. Translations are welcome — the texts are in
`localization/localization.yaml`.

## Development

`CLAUDE.md` holds the architecture, the build and the gotchas;
`docs/manual-tests.md` the in-game acceptance tests; [`docs/adrs/001-runtime-tools-with-fixed-object-ids.md`](docs/adrs/001-runtime-tools-with-fixed-object-ids.md)
the design decisions and the alternatives rejected.

Build and install a dev build from the repo root with `../utils/build.sh`; the
offline harness for the catalogue and the slot planner runs with
`dotnet run --project tests/catalog-harness`.

**Item identity.** Each new item's object name is its bare material and kind
(`ReluciteMiningPick`, `SolariteSledge`, …) — the identity in saves, the
localisation keys, the sprite sheets and the ObjectID. The ObjectIDs are fixed
per name in the range 50000–59999 (`FixedObjectIds.cs`) instead of being
numbered by the game, because that numbering can differ between client and
dedicated server when other mods are installed. Never rename an item or change
how its id is derived: saves, multiplayer between versions and the sprites all
depend on it.

## License

Personal-use, non-commercial — Pugstorm Core Keeper EULA. Built against the
official `CoreKeeperModSDK`.
