# Changelog

All notable changes to this mod are documented in this file. The format is
loosely based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) —
entries describe what shipped per release, not every commit. The topmost
`## [x.y.z]` entry is the current published version.

## [1.1.1]

### Fixed

- **The Relucite Fishing Rod can fish in lava**, like the Galaxite and Solarite
  rods. The line used to come straight back.

## [1.1.0]

Works with Core Keeper 1.3.1. That update had stopped the mod from loading, so
none of its tools were in the game.

### Changed

- **Requires Core Keeper 1.3.1.** This version does not run on 1.3.0 any more;
  stay on 1.0.0 for a 1.3.0 game.

### Fixed

- **The mod loads again, with all its tools.** If you opened a world on 1.3.1
  while the mod was not loading, the game may have removed its tools from that
  world. They have to be crafted again.
- With the loot-tool setting off, a workbench whose recipe list is shorter than
  expected no longer logs an error for a hammer slot that would not have been
  written anyway.

## [1.0.0]

First release: every core tool in every material, from Wood to Relucite.

### Added

- **Twelve new tools.** Solarite and Relucite Shovel; Octarine, Galaxite,
  Solarite and Relucite Hoe; Relucite Pickaxe; Copper and Relucite Fishing Rod;
  Wood, Solarite and Relucite Sledge Hammer. All but the hammers are crafted at
  the workbench of their material, the Relucite ones at the Relucite Smithing
  Table; the hammers are craftable only with the loot-tool setting on. Each
  follows the vanilla tools of the same kind. Hoes reach up to 9×9, shovels up to 5×5.
- **The new hammers drop as loot**: the Wood Sledge Hammer from wooden crates and
  world chests, the Solarite and Relucite ones from chests of their tier.
- **Setting "Loot-only tools craftable"** under Options → Mod settings, off by
  default. Adds all nine sledge hammers, the Garden Trowel, the Hand Drill and the
  Scarlet Hand Drill to their workbenches after a restart. It is per player; a
  dedicated server cannot enforce it.
- **English and German** texts.

### Changed

- **Galaxite Sledge Hammer:** its recipe also takes 20 Coral Wood Plank, like the
  handle of every other hammer.
- **Galaxite Shovel:** reaches 4×4 instead of 3×3. Its in-game description still
  says 3x3.
