# Complete Tools — Roadmap

Points that are **deliberately cut to stand alone**, not a shopping list for a
release. The useful question is "which point next?", never "what goes into
version X" — a version collects whatever happened to be finished by then.

Each entry records what is already settled and what still has to be decided, so
picking one up does not mean re-deriving the groundwork.

## Hand drills and the Garden Trowel in more materials

A player asked on the Core Keeper Discord whether the mod will get hand drills
too (`#modding-chat`, 2026-10-10). The mod completes the material ladder of the
five core tools, and the hand drills and the Garden Trowel are the tools left
out of that.

**Settled: not the full ladder.** The game gives these two kinds only a few
materials — the Hand Drill, the Scarlet Hand Drill and the Garden Trowel, all
loot only — while the five core tools run from Wood to Relucite. If anything is
added here, it is a few selected material versions that fit the game, not one
per material. That is also what the reply on Discord said (2026-10-22), so it is
the public position.

**Settled: the existing method does not carry over.** Every new core tool takes
its values from vanilla neighbours of the same kind, following ADR 001's driver
"no values invented where the game already has a rule". For hand drills and the
trowel there is no such ladder to read a rule off, so new versions need a
balance model of their own. Until then, the loot-tools setting is what the mod
offers: it makes the three vanilla tools craftable at the Tin, Iron and Scarlet
workbenches (`docs/manual-tests.md`, setting on).

**To decide.** Whether to add any at all. If so, which materials, and from what
the values come — the vanilla hand drills' own step from Tin to Scarlet is the
only data there is. Whether the game's Laser Drill (`LaserDrillTool`) belongs to
the same line. Whether new versions are crafted or, like their vanilla siblings,
loot. And whether the Garden Trowel follows the same answer or gets its own.
