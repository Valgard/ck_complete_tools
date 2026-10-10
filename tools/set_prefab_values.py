# /// script
# requires-python = ">=3.13"
# dependencies = ["pyyaml"]
# ///
"""Write every game value of the twelve tool prefabs from one table.

The prefabs' STRUCTURE -- which components each one carries -- is authored in
the Unity Editor (each was duplicated from the Relucite Pickaxe and given its
kind's components there). Their VALUES live here, because a table can be read,
reviewed and re-applied, and a hand-filled Inspector cannot:

    uv run tools/set_prefab_values.py            # write the values (idempotent)
    uv run tools/set_prefab_values.py --check    # verify only; exit 1 on any mismatch

Run it with the Unity Editor closed: the Editor overwrites a prefab it has open.

The edit is line-based and touches only the fields named below, so Unity's own
formatting survives (empty lists inline, filled lists one item per line). It
refuses a prefab whose component set does not match its kind rather than
adding or removing components: those are the Editor's job. Verification reads
the result back through the shared `utils/prefab_query.py` parser, never
through the regexes that wrote it.

Values that conversion ignores or recomputes -- `WeaponDamageAuthoring.damage`,
a condition's `value` -- are left as they are. `AreaLevelAuthoring.level` is NOT
one of them: conversion reads it as serialized and only the Editor's
OnValidate derives it, so it is written here as area base + rarity. Likewise
`DurabilityAuthoring.durability`/`maxDurability` are written as base x
multiplier, matching what OnValidate would store.
"""

# ruff: noqa: E501 -- the two tables below are one row per entry on purpose.

import argparse
import re
import sys
from pathlib import Path

import yaml

REPO = Path(__file__).resolve().parent.parent
PREFABS = REPO / "unity/CompleteTools/Prefabs"
SHEETS = REPO / "unity/CompleteTools/Art/Tools"

# --- Game data (decompile 1.3.0.5) ----------------------------------------------------

# AreaLevel enum value and its level base (LevelScaling.GetLevelFromAreaLevelAndRarity).
AREA = {
    "StartArea": (1, 1),
    "Slime": (0, 2),
    "Sea": (60, 10),
    "Desert": (62, 12),
    "Crystal": (70, 14),
    "Excavation": (85, 16),
}
RARITY = {"Common": 0, "Uncommon": 1, "Rare": 2}

# Per kind: ObjectType, tags, condition id (None = empty list), damage multiplier,
# durability base (DurabilityAuthoring.CalculateObjectDurability), iconOffset,
# MeleeWeaponAuthoring (baseHitColliderSize, attackFXType, arcAngle). Taken from
# the same-type vanilla prefabs; the iconOffset from the one each sheet was recoloured from.
SWING_TAGS = "1900000022000000"  # CanBeSalvaged (25) + CanBeUpgraded (34)
ROD_TAGS = "19000000"  # CanBeSalvaged only
# One row per kind/tool reads as a table; wrapping it would not.
# fmt: off
KIND = {
    "Shovel": {"type": 600, "tags": SWING_TAGS, "cond": 174, "dmg": 0.45, "base": 100, "offset": (0, -0.125), "melee": (1.5, 0, 1)},
    "Hoe": {"type": 601, "tags": SWING_TAGS, "cond": None, "dmg": 0.55, "base": 250, "offset": (0, -0.125), "melee": (1.5, 0, 1)},
    "MiningPick": {"type": 603, "tags": SWING_TAGS, "cond": 9, "dmg": 0.5, "base": 800, "offset": (0, -0.125), "melee": (1.5, 0, 1)},
    "FishingRod": {"type": 605, "tags": ROD_TAGS, "cond": 46, "dmg": None, "base": None, "offset": (0.125, -0.1875), "melee": None},
    "Sledge": {"type": 607, "tags": SWING_TAGS, "cond": 9, "dmg": 0.2, "base": 200, "offset": (0, -0.25), "melee": (1.4, 2, 4)},
}
# fmt: on

# Every vanilla sledge: CooldownAuthoring 0.7 s and the shared hammer sounds.
SLEDGE_COOLDOWN = 0.7
SLEDGE_SOUNDS = {"attackSoundId": 620738550, "impactSoundId": -1489610038}
# GalaxiteShovelEntity's GlowLightAuthoring.
GALAXITE_GLOW = ("{r: 0.2688679, g: 0.79738075, b: 1, a: 1}", 0.5)

# --- The twelve tools (values: the spec that ADR 001's More Information recovers) -----

# objectName: kind, area, rarity, power multiplier, size, durability, repair, recipe
# fmt: off
TOOLS = {
    "WoodSledge": ("Sledge", "StartArea", "Common", 0.6, 1, 150, 0.1, [("Wood", 5)]),
    "CopperFishingRod": ("FishingRod", "Slime", "Uncommon", 0.8, 1, None, None, [("Wood", 5), ("CopperBar", 3)]),
    "OctarineHoe": ("Hoe", "Sea", "Uncommon", None, 6, 250, 0.3, [("CoralWood", 10), ("OctarineBar", 10)]),
    "GalaxiteHoe": ("Hoe", "Desert", "Rare", None, 7, 250, 0.3, [("CoralPlank", 18), ("GalaxiteBar", 18)]),
    "SolariteHoe": ("Hoe", "Crystal", "Rare", None, 8, 250, 0.3, [("SolariteBar", 18), ("GleamWood", 18)]),
    "ReluciteHoe": ("Hoe", "Excavation", "Rare", None, 9, 250, 0.3, [("ReluciteBar", 20), ("GleamWoodPlank", 18)]),
    "SolariteShovel": ("Shovel", "Crystal", "Rare", 1.1, 4, 700, 0.3, [("SolariteBar", 18), ("GleamWood", 18)]),
    "ReluciteShovel": ("Shovel", "Excavation", "Rare", 1.1, 5, 750, 0.3, [("ReluciteBar", 20), ("GleamWoodPlank", 18)]),
    "ReluciteMiningPick": ("MiningPick", "Excavation", "Rare", 0.89, 1, 800, 0.3, [("ReluciteBar", 22), ("GleamWoodPlank", 20)]),
    "ReluciteFishingRod": ("FishingRod", "Excavation", "Rare", 0.95, 1, None, None, [("ReluciteBar", 19), ("GleamWoodPlank", 17)]),
    "SolariteSledge": ("Sledge", "Crystal", "Rare", 0.7, 1, 650, 0.3, [("SolariteBar", 21), ("GleamWood", 20)]),
    "ReluciteSledge": ("Sledge", "Excavation", "Rare", 0.85, 1, 700, 0.3, [("ReluciteBar", 23), ("GleamWoodPlank", 20)]),
}
# fmt: on
GLOWING = {"GalaxiteHoe"}
EMISSIVE = {"GalaxiteHoe"}

# --- Components, by m_Script ----------------------------------------------------------

GAME = "3392f4c23e1d8662d749dabb2361ee02"
SCRIPTS = {
    (318086258, GAME): "ObjectAuthoring",
    (244469479, GAME): "InventoryItemAuthoring",
    (11500000, "0ae7684ea6f84c868d0b30fa9ecd2b58"): "SupportsCoreLib",
    (1462739941, GAME): "AreaLevelAuthoring",
    (-1465117922, GAME): "GivesConditionsWhenEquippedAuthoring",
    (-963874711, GAME): "WeaponDamageAuthoring",
    (-155993072, GAME): "MeleeWeaponAuthoring",
    (-955471450, GAME): "DurabilityAuthoring",
    (-1293511809, GAME): "ResizableTileSizeAuthoring",
    (11500000, "925cf9ecd69b4c81809f227010e3c81f"): "ModToolSizeAuthoring",
    (782416644, GAME): "GlowLightAuthoring",
    (-1263341004, GAME): "CooldownAuthoring",
    (-1754845523, GAME): "SecondaryUseAuthoring",
    (1600091730, GAME): "CustomAttackSoundAuthoring",
}
BASE_COMPONENTS = {
    "ObjectAuthoring",
    "InventoryItemAuthoring",
    "SupportsCoreLib",
    "AreaLevelAuthoring",
    "GivesConditionsWhenEquippedAuthoring",
}
SWING_COMPONENTS = {"WeaponDamageAuthoring", "MeleeWeaponAuthoring", "DurabilityAuthoring"}
SIZE_COMPONENTS = {"ResizableTileSizeAuthoring", "ModToolSizeAuthoring"}
SLEDGE_COMPONENTS = {"CooldownAuthoring", "SecondaryUseAuthoring", "CustomAttackSoundAuthoring"}


def expected_components(name):
    """The component set a tool's prefab must carry, from its kind and table row."""
    kind, _, _, _, size, *_ = TOOLS[name]
    want = set(BASE_COMPONENTS)
    if kind != "FishingRod":
        want |= SWING_COMPONENTS
    if size > 1:
        want |= SIZE_COMPONENTS
    if kind == "Sledge":
        want |= SLEDGE_COMPONENTS
    if name in GLOWING:
        want.add("GlowLightAuthoring")
    return want


# --- Derived values -------------------------------------------------------------------


def num(v):
    """A number as Unity serialises it: integral floats without a fraction."""
    if isinstance(v, float) and v.is_integer():
        return str(int(v))
    return repr(v) if isinstance(v, float) else str(v)


def sheet_sprites(sheet):
    """(guid, {(x, y): internalID}) of a sprite sheet, read from its .png.meta."""
    meta = yaml.safe_load((SHEETS / f"{sheet}.png.meta").read_text())
    sprites = meta["TextureImporter"]["spriteSheet"]["sprites"]
    cells = {(int(s["rect"]["x"]), int(s["rect"]["y"])): int(s["internalID"]) for s in sprites}
    return meta["guid"], cells


def sprite_ref(sheet, cell):
    """The `{fileID, guid, type: 3}` reference to one cell of a sheet."""
    guid, cells = sheet_sprites(sheet)
    if cell not in cells:
        sys.exit(f"{sheet}: no sprite at cell {cell}")
    return f"{{fileID: {cells[cell]}, guid: {guid}, type: 3}}"


def values(name):
    """Every field this script owns, per component: {component: {field: value-or-block}}."""
    kind, area, rarity, power, size, durability, repair, recipe = TOOLS[name]
    k = KIND[kind]
    area_value, area_base = AREA[area]
    level = area_base + RARITY[rarity]

    if kind == "FishingRod":
        # The vanilla rod sheet keeps a separate small drawing beside the icon.
        icon, small = sprite_ref(name, (0, 360)), sprite_ref(name, (40, 360))
        # Vanilla rods list a sinker sprite here that no 1.3 code reads; we have none.
        additional = []
    else:
        icon = small = sprite_ref(name, (0, 80))
        additional = [icon]
        if name in EMISSIVE:
            additional.append(sprite_ref(f"{name}_emissive", (0, 80)))

    v = {
        "ObjectAuthoring": {
            "objectName": name,
            "initialAmount": durability if durability else 1,  # durability IS the amount
            "variation": 0,
            "variationIsDynamic": 1,
            "objectType": k["type"],
            "tags": k["tags"],
            "rarity": RARITY[rarity],
            "additionalSprites": ("list", additional),
        },
        "InventoryItemAuthoring": {
            "sellValue": -1,
            "icon": icon,
            "iconOffset": f"{{x: {num(k['offset'][0])}, y: {num(k['offset'][1])}}}",
            "smallIcon": small,
            "isStackable": 0,
            "requiredObjectsToCraft": (
                "list",
                [[f"objectName: {o}", f"amount: {a}"] for o, a in recipe],
            ),
            "craftingTime": 1,
        },
        "AreaLevelAuthoring": {"areaLevel": area_value, "level": level},
        "GivesConditionsWhenEquippedAuthoring": {
            "givesConditionsWhenHeldInHand": 1,
            "givesConditionsWhenEquipped": ("conditions", k["cond"], power),
        },
    }
    if kind != "FishingRod":
        hit, fx, arc = k["melee"]
        v["WeaponDamageAuthoring"] = {"damageMultiplier": k["dmg"]}
        v["MeleeWeaponAuthoring"] = {
            "baseHitColliderSize": hit,
            "attackFXType": fx,
            "arcAngle": arc,
        }
        v["DurabilityAuthoring"] = {
            "durability": durability,
            "durabilityMultiplier": durability / k["base"],
            "maxDurability": durability,
            "repairMultiplier": repair,
            "reinforceCostMultiplier": 1,
        }
    if size > 1:
        v["ResizableTileSizeAuthoring"] = {"StartOnSmallestSize": 0}
        v["ModToolSizeAuthoring"] = {"prefabTileSize": f"{{x: {size}, y: {size}}}"}
    if kind == "Sledge":
        v["CooldownAuthoring"] = {"sharedCooldownIdentifier": 0, "cooldown": SLEDGE_COOLDOWN}
        v["SecondaryUseAuthoring"] = {
            "windupTiers": 1,
            "windupTime": 0.7,
            "movementSpeedMultiplier": 0.5,
        }
        v["CustomAttackSoundAuthoring"] = {
            key: ("nested", sid) for key, sid in SLEDGE_SOUNDS.items()
        }
    if name in GLOWING:
        v["GlowLightAuthoring"] = {"color": GALAXITE_GLOW[0], "intensity": GALAXITE_GLOW[1]}
    return v


# --- Line-based editing ---------------------------------------------------------------

DOC = re.compile(r"^--- !u!(-?\d+) &(-?\d+).*$", re.M)
SCRIPT = re.compile(r"^  m_Script: \{fileID: (-?\d+), guid: ([0-9a-f]+), type: 3\}$", re.M)


def split_docs(text):
    """[(classID, fileID, chunk)] with every chunk starting at its `--- !u!` header."""
    starts = [m.start() for m in DOC.finditer(text)]
    head = text[: starts[0]]
    docs = []
    for i, s in enumerate(starts):
        chunk = text[s : starts[i + 1] if i + 1 < len(starts) else len(text)]
        m = DOC.match(chunk)
        docs.append((m.group(1), m.group(2), chunk))
    return head, docs


def component_of(chunk):
    """The component name of a MonoBehaviour document, by its m_Script."""
    m = SCRIPT.search(chunk)
    if not m:
        return None
    key = (int(m.group(1)), m.group(2))
    if key not in SCRIPTS:
        sys.exit(f"unknown m_Script {key}")
    return SCRIPTS[key]


def field_span(lines, key):
    """(start, end) line indices of a top-level field and its nested lines."""
    hits = [i for i, ln in enumerate(lines) if re.match(rf"^  {re.escape(key)}:( |$)", ln)]
    if len(hits) != 1:
        raise KeyError(f"field {key!r} found {len(hits)} times")
    start = end = hits[0]
    while end + 1 < len(lines) and (
        lines[end + 1].startswith("  - ") or lines[end + 1].startswith("    ")
    ):
        end += 1
    return start, end


def render(key, value):
    """The lines of one field, in Unity's style."""
    if isinstance(value, tuple) and value[0] == "list":
        items = value[1]
        if not items:
            return [f"  {key}: []"]
        out = [f"  {key}:"]
        for item in items:
            parts = item if isinstance(item, list) else [item]
            out.append(f"  - {parts[0]}")
            out.extend(f"    {p}" for p in parts[1:])
        return out
    if isinstance(value, tuple) and value[0] == "conditions":
        _, cond, power = value
        if cond is None:
            return [f"  {key}: []"]
        return [
            f"  {key}:",
            f"  - id: {cond}",
            f"    valueMultiplier: {num(power)}",
            "    value: {VALUE}",
        ]
    if isinstance(value, tuple) and value[0] == "nested":
        return [f"  {key}:", f"    value: {value[1]}"]
    text = num(value) if isinstance(value, (int, float)) else str(value)
    return [f"  {key}: {text}"]


def apply_fields(chunk, fields):
    """Replace each named field of one document with its rendered lines."""
    lines = chunk.split("\n")
    for key, value in fields.items():
        start, end = field_span(lines, key)
        new = render(key, value)
        if "    value: {VALUE}" in new:
            # A condition's value is recomputed at conversion; keep whatever is there.
            old = re.search(r"^    value: (.*)$", "\n".join(lines[start : end + 1]), re.M)
            new[new.index("    value: {VALUE}")] = f"    value: {old.group(1) if old else 0}"
        lines[start : end + 1] = new
    return "\n".join(lines)


def write(name):
    """Write one prefab's values; refuse a component set that does not match its kind."""
    path = PREFABS / f"{name}.prefab"
    text = path.read_text()
    head, docs = split_docs(text)
    want = values(name)
    present = {}
    out = [head]
    for cid, fid, chunk in docs:
        comp = component_of(chunk) if cid == "114" else None
        if comp:
            present[comp] = fid
            if comp in want:
                chunk = apply_fields(chunk, want[comp])
        out.append(chunk)
    expected = expected_components(name)
    if set(present) != expected:
        sys.exit(f"{name}: components {sorted(present)} != expected {sorted(expected)}")
    new = "".join(out)
    # WeaponDamageAuthoring's typed references must point at this prefab's own components.
    if "WeaponDamageAuthoring" in present:
        wd = next(
            c for cid, fid, c in split_docs(new)[1] if fid == present["WeaponDamageAuthoring"]
        )
        cooldown = present.get("CooldownAuthoring", "0")
        wd_new = re.sub(
            r"^  level: \{fileID: -?\d+\}$",
            f"  level: {{fileID: {present['AreaLevelAuthoring']}}}",
            wd,
            flags=re.M,
        )
        wd_new = re.sub(
            r"^  cooldown: \{fileID: -?\d+\}$",
            f"  cooldown: {{fileID: {cooldown}}}",
            wd_new,
            flags=re.M,
        )
        new = new.replace(wd, wd_new)
    if new != text:
        path.write_text(new)
        print(f"{name}: written")
    else:
        print(f"{name}: unchanged")


# --- Verification through the shared parser -------------------------------------------


def prefab_query():
    """Import the shared utils/prefab_query.py from the nearest ancestor that has it."""
    for parent in REPO.parents:
        candidate = parent / "utils/prefab_query.py"
        if candidate.exists():
            sys.path.insert(0, str(candidate.parent))
            import prefab_query as pq

            return pq
    sys.exit("utils/prefab_query.py not found above the repo")


def parse_value(key, value):
    """What `value` must read back as through a YAML parser."""
    lines = render(key, value)
    lines = [ln.replace("{VALUE}", "0") for ln in lines]
    return yaml.safe_load("\n".join(ln[2:] for ln in lines))[key]


def check(name, pq):
    """Read one prefab back through prefab_query and compare every owned field."""
    objs = pq.load(str(PREFABS / f"{name}.prefab"))
    problems = []
    by_comp = {}
    for fid, (cid, body) in objs.items():
        if cid == "114":
            mb = body["MonoBehaviour"]
            s = mb["m_Script"]
            by_comp[SCRIPTS[(s["fileID"], s["guid"])]] = (fid, mb)
        if cid == "1" and body["GameObject"]["m_Name"] != name:
            problems.append(f"GameObject m_Name {body['GameObject']['m_Name']!r}")
    if set(by_comp) != expected_components(name):
        problems.append(f"components {sorted(by_comp)}")
    for comp, fields in values(name).items():
        _, mb = by_comp.get(comp, (None, {}))
        for key, value in fields.items():
            want = parse_value(key, value)
            got = mb.get(key)
            if key == "givesConditionsWhenEquipped" and got:
                got = [{**c, "value": 0} for c in got]
            if got != want:
                problems.append(f"{comp}.{key}: {got!r} != {want!r}")
    if "WeaponDamageAuthoring" in by_comp:
        wd = by_comp["WeaponDamageAuthoring"][1]
        if str(wd["level"]["fileID"]) != by_comp["AreaLevelAuthoring"][0]:
            problems.append("WeaponDamageAuthoring.level does not point at the AreaLevelAuthoring")
        want_cd = by_comp["CooldownAuthoring"][0] if "CooldownAuthoring" in by_comp else "0"
        if str(wd["cooldown"]["fileID"]) != want_cd:
            problems.append(
                "WeaponDamageAuthoring.cooldown does not point at the CooldownAuthoring"
            )
    print(f"{name}: {'OK' if not problems else 'MISMATCH'}")
    for p in problems:
        print(f"  - {p}")
    return not problems


def main():
    """Write (unless --check), then verify all twelve prefabs."""
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--check", action="store_true", help="verify only; exit 1 on any mismatch")
    args = ap.parse_args()
    if not args.check:
        for name in TOOLS:
            write(name)
    pq = prefab_query()
    results = [check(name, pq) for name in TOOLS]  # report every prefab, not just the first
    ok = all(results)
    # ADR 001: the Relucite Sledge Hammer always breaks Excavation Rock but stays below the pickaxe.
    sledge, pick = TOOLS["ReluciteSledge"][3], TOOLS["ReluciteMiningPick"][3]
    if not sledge < pick:
        print(f"INVARIANT VIOLATED: Relucite Sledge Hammer multiplier {sledge} must stay below the Relucite Pickaxe's {pick}")
        ok = False
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
