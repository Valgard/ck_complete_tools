# Manual tests

The catalogue has an offline harness (`tests/catalog-harness`); loot drops show
only in the running game, so they are checked here after a build.

## Loot drops

Four table rows add a hammer to a vanilla loot table (`ToolCatalog.Loot`):

| Table | Hammer | Where the table is rolled |
|---|---|---|
| `WoodenDestructible` | Wood Sledge | breaking wooden destructibles (crates, barrels and the like) |
| `WorldChest` | Wood Sledge | opening ordinary world chests |
| `SolariteChest` | Solarite Sledge | opening Solarite-tier chests |
| `ReluciteChest` | Relucite Sledge | opening Relucite-tier chests |

The real weights are low on purpose, so a normal session will not show a drop.
Build the fixture variant, which multiplies every one of them by 50:

~~~bash
direnv exec . ../../../utils/build.sh                          # normal build
MOD_DEV_FLAGS=TestFixtures direnv exec . ../../../utils/build.sh   # fixture build
~~~

`MOD_DEV_FLAGS` regenerates `unity/CompleteTools/Generated/DevFlags.generated.cs`
on every build, so the flag is on only in the build that sets it. **Rebuild
normally after the drop test**: the fixture build stays installed otherwise.

Checks, with the fixture build:

- `Player.log` holds `Adding new loot!` and, from CoreLib, a `<name> is <id>`
  line per drop (two per drop, one for each of the table's lists); the ids are
  the fixed 5xxxx ones, never `0` or `Empty`.
- Each of the four rows yields its hammer at least once from its own source.
  Break or open that source repeatedly until it does.
- A normal build shows the same log lines and weights at their catalogue values.
