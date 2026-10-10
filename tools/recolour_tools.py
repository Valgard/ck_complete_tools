# /// script
# requires-python = ">=3.13"
# dependencies = ["pillow"]
# ///
"""Recolour vanilla tool sheets into Pixaki masters for the mod's new tools.

Each new tool's sprite sheet starts life as a palette swap of a vanilla sheet of
the same type: the held/swing animation draws its frames out of the item's
whole texture at fixed cell positions, so the layout has to stay the vanilla
one exactly, and only the colours change. This script does that swap and
writes the result as a Pixaki master plus its sprite definition, ready to be
touched up by hand and cut with the shared `utils/pixaki_to_sheet.py`.

    uv run tools/recolour_tools.py                     # write the masters (refuses to overwrite)
    uv run tools/recolour_tools.py --force             # overwrite them -- discards hand edits
    uv run tools/recolour_tools.py --cut               # cut every master into its sheet + verify
    uv run tools/recolour_tools.py --previews <dir>    # vanilla vs recolour contact sheets

`--cut` reads only the masters, so it is the step to re-run after editing one
in Pixaki; the recolour itself is for the first draft.

How a master is laid out, and why:

- One cel layer per grid cell (40x40), inside a group named after the tool.
  The cutter packs one sprite per layer, row by row in name order, with
  `cells` keeping each sprite at its full cell; with gutter 0 and the vanilla
  sheet width that reproduces the vanilla grid -- but only if every cell up to
  the last used one is a layer of its own. So an empty cell (the gap at the
  end of a shovel's middle row) is a layer too, carrying ONE marker pixel of
  alpha 1/255: a fully transparent drawing is not a drawing, and the cutter
  would close the gap and shift every later frame. The same marker separates a
  cell that happens to be identical to an earlier one, which the cutter would
  otherwise merge. The animation never samples a gap cell, and alpha 1/255 is
  below anything visible.
- Names sort into row-major order: used cells are `<tool>_<k>` (k counts used
  cells, as Unity's own slicing names them), a gap after used cell k is
  `<tool>_<k>_gapNN`. Rods have 69 frames, so their k is zero-padded.
- The vanilla source sheet sits underneath as a hidden layer named
  `Reference <vanilla file>`, excluded by name in the definition.
- The Galaxite Hoe carries a second group, `<tool>_emissive`, cut into the
  emissive sheet through its own definition.

How the palette maps are built (see MATERIALS and RECIPES below): every vanilla
tool sheet draws from one shared Core Keeper palette, so a recolour is a
colour-to-colour table. Up to Iron, Pugstorm's own sheets are exact palette
swaps of each other (identical alpha masks), so those tables are read off the
vanilla pairs. Above that the shapes differ per material, so the tables are
role ramps: each material's colours are grouped by role (head, accent, grip)
and ordered dark to light, and a source ramp maps onto a target ramp by
relative position. Every colour of a source sheet must be covered by its
recipe -- an uncovered colour stops the run instead of passing through.
"""

import argparse
import colorsys
import hashlib
import io
import json
import os
import re
import subprocess
import sys
import uuid
import zipfile
from pathlib import Path

from PIL import Image

REPO = Path(__file__).resolve().parent.parent
SOURCES = REPO / "sources"
SHEETS = REPO / "unity" / "CompleteTools" / "Art" / "Tools"
DEFAULT_VANILLA = Path.home() / "Projects/checkouts/CoreKeeperDecompile/Resources/Assets/Texture2D"
CELL = 40
MARKER = (0, 0, 0, 1)

# --------------------------------------------------------------------------
# Material ramps, dark -> light by relative luminance, read off vanilla sheets.
# --------------------------------------------------------------------------

MATERIALS = {
    # hoe/shovel/pickaxe/sledge_scarlet
    "scarlet": {
        "head": ["#5e2a28", "#91210b", "#b43221", "#c76369", "#de8e9a", "#ecc1bf"],
        "accent": ["#2a4e4a", "#47677e", "#677fae", "#a1aedd", "#d7dcfb", "#ffffff"],
        "grip": ["#39341f", "#645d53", "#8f7b77", "#a69298", "#c0bacf"],
    },
    # shovel/pickaxe/sledge_octarine; the handle is drawn in the blue accent ramp
    "octarine": {
        "head": [
            "#4e3c6d",
            "#723e8a",
            "#954d94",
            "#a555a4",
            "#c76369",
            "#e88b69",
            "#de8e9a",
            "#fca895",
            "#ecc1bf",
        ],
        "accent": ["#142b5c", "#143eab", "#165dd9", "#1885d8", "#19bdc6"],
    },
    # pickaxe_solarite, fishing_rod_solarite
    "solarite": {
        "head": ["#824223", "#da7910", "#e2a12c", "#e0c961", "#e8d8a2", "#f2df3a", "#f7eec7"],
        "accent": [
            "#165dd9",
            "#47677e",
            "#39728b",
            "#1885d8",
            "#677fae",
            "#0fa2b8",
            "#599dbb",
            "#19bdc6",
            "#a1aedd",
        ],
        "shine": ["#4ad8ae", "#94f7dd", "#ffffff"],
        "grip": ["#915b26"],
    },
    # Relucite has no vanilla tool. Ramps from the Relucite bar, ore, key,
    # chest (all three views) and ore boulder: violet body, gold/orange trim.
    "relucite": {
        "head": ["#2b215f", "#5722c2", "#4e3c6d", "#723e8a", "#8539d1", "#a555a4", "#ee62a6"],
        "trim": ["#562e29", "#824223", "#c76b23", "#e2a12c", "#e0c961", "#e9d9a2"],
        "shine": ["#a555a4", "#ee62a6", "#f186b9"],
        "rim": ["#c76b23", "#e2a12c", "#e9d9a2"],  # the light end of "trim"
        "body": [
            "#5722c2",
            "#723e8a",
            "#8539d1",
            "#a555a4",
            "#ee62a6",
        ],  # "head" without its darkest
    },
    # Galaxite: near-black blade with a glowing rim; the glow ramp is the part of
    # the vanilla Galaxite palette its emissive sheets keep.
    "galaxite": {
        "blade": ["#0b1917", "#232930", "#383447", "#484454"],
        "glow": ["#142b5c", "#143eab", "#165dd9", "#1885d8", "#19bdc6"],
    },
}

# Exact swaps read off identical-mask vanilla pairs (majority colour per pixel).
# tin -> copper: hoe/shovel/pickaxe/sledge_tin vs their copper sheets.
TIN_TO_COPPER = {
    "#a69298": "#e88b69",
    "#8f7b77": "#c16436",  # 68 %; 30 % #8a5f35 (sledge only)
    "#c0bacf": "#fca895",
    "#645d53": "#824223",
    "#d7dcfb": "#ecc1bf",  # vanilla: #fca895 (95 %) -- kept distinct from #c0bacf, see report
    "#474747": "#39341f",
    "#ffffff": "#ecc1bf",
}
# copper -> wood: hoe/shovel/pickaxe copper vs wood.
COPPER_TO_WOOD = {
    "#e88b69": "#b58047",
    "#c16436": "#915b26",
    "#fca895": "#d29a7c",
    "#824223": "#614822",  # 57 %; 43 % #39341f
    "#5e2a28": "#614822",
    "#8a5f35": "#614822",  # sledge-only copper tone, no wood sheet to read it off
    "#ecc1bf": "#e5a69f",  # sledge-only highlight; #e5a69f is wood's rare highlight
}
# The gem on a rod's tip is coloured per material (wood red, tin green, iron
# blue, scarlet pink, octarine cyan, galaxite grey). Copper gets purple, a hue
# no lower rod uses; its tones come from the shared palette.
ROD_GEM_TIN_TO_COPPER = {
    "#0a6d27": "#723e8a",
    "#0f5630": "#4e3c6d",
    "#073c31": "#4e3c6d",
    "#5ca537": "#d7dcfb",
    "#239029": "#a1aedd",
}

# Colours shared by every material's sheet of a type (handles, outlines, rod
# line): passed through unchanged when a recipe lists them under "keep".
WOOD_HANDLE = ["#39341f", "#614822", "#915b26", "#b58047"]


def _ramp_map(src, dst):
    """Map each colour of ramp `src` onto ramp `dst` by relative position."""
    if len(src) == 1:
        return {src[0]: dst[len(dst) // 2]}
    return {c: dst[round(i * (len(dst) - 1) / (len(src) - 1))] for i, c in enumerate(src)}


def recipe_map(recipe):
    """Build the colour table of a recipe: explicit tables, then ramps, then overrides."""
    table = {}
    for t in recipe.get("tables", []):
        table.update(t)
    for (src_mat, src_role), dst in recipe.get("ramps", []):
        src = MATERIALS[src_mat][src_role]
        if dst == "keep":
            table.update({c: c for c in src})
        else:
            dst_mat, dst_role = dst
            table.update(_ramp_map(src, MATERIALS[dst_mat][dst_role]))
    table.update({c: c for c in recipe.get("keep", [])})
    table.update(recipe.get("overrides", {}))
    return table


RECIPES = {
    "tin->copper rod": {
        "tables": [TIN_TO_COPPER, ROD_GEM_TIN_TO_COPPER],
        "keep": ["#a1aedd"],  # rod line highlight, the same on every rod
    },
    "copper->wood": {"tables": [COPPER_TO_WOOD], "keep": [*WOOD_HANDLE, "#0b1917"]},
    "scarlet->octarine": {
        "ramps": [
            (("scarlet", "head"), ("octarine", "head")),
            (("scarlet", "accent"), ("octarine", "accent")),
            (("scarlet", "grip"), ("octarine", "accent")),  # octarine handles are blue
        ],
    },
    "scarlet->galaxite": {
        "ramps": [(("scarlet", "accent"), "keep"), (("scarlet", "grip"), "keep")],
        # The vanilla Galaxite look -- black blade, rainbow rim -- is structure,
        # not a palette: the dark reds become the blade, the two light reds the
        # outer band become the glowing rim. The rainbow itself is hand work.
        "overrides": {
            "#5e2a28": "#0b1917",
            "#91210b": "#0b1917",
            "#b43221": "#232930",
            "#c76369": "#165dd9",
            "#de8e9a": "#19bdc6",
            "#ecc1bf": "#d7dcfb",
        },
    },
    "scarlet->solarite": {
        "ramps": [
            (("scarlet", "head"), ("solarite", "head")),
            (("scarlet", "accent"), ("solarite", "shine")),
            (("scarlet", "grip"), ("solarite", "accent")),
        ],
    },
    "scarlet->relucite": {
        "ramps": [
            (("scarlet", "head"), ("relucite", "head")),
            (("scarlet", "accent"), ("relucite", "trim")),
            (("scarlet", "grip"), ("relucite", "trim")),
        ],
    },
    "octarine->solarite": {
        "ramps": [
            (("octarine", "head"), ("solarite", "head")),
            (("octarine", "accent"), ("solarite", "accent")),
        ],
    },
    "octarine->relucite": {
        "ramps": [
            (("octarine", "head"), ("relucite", "head")),
            (("octarine", "accent"), ("relucite", "trim")),
        ],
    },
    # A Solarite pickaxe head is gold with a cyan edge, so the chest-derived
    # recipe below would make the Relucite pickaxe orange and pink. Relucite
    # items are violet with a gold rim, so here the head becomes violet and
    # the edge and the blue fittings become the gold trim.
    "solarite->relucite pick": {
        "ramps": [
            (("solarite", "head"), ("relucite", "head")),
            (("solarite", "accent"), ("relucite", "trim")),
            (("solarite", "shine"), ("relucite", "rim")),
            (("solarite", "grip"), "keep"),
        ],
    },
    # Chest pairs (chestSolarite* vs chestRelucite*, same masks) put Solarite's
    # gold onto Relucite's orange-gold and Solarite's blues onto its violets.
    # The rod's body is Solarite's mid blue; onto the full violet ramp it would
    # land on the near-black end, so it takes the ramp without it.
    "solarite->relucite rod": {
        "ramps": [
            (("solarite", "head"), ("relucite", "trim")),
            (("solarite", "accent"), ("relucite", "body")),
            (("solarite", "shine"), ("relucite", "shine")),
            (("solarite", "grip"), "keep"),
        ],
    },
}

# objectName -> (vanilla source sheet, recipe). Order = ToolCatalog.NewTools.
TOOLS = {
    "WoodSledge": ("sledge_copper", "copper->wood"),
    "CopperFishingRod": ("fishing_rod_tin", "tin->copper rod"),
    "OctarineHoe": ("hoe_scarlet", "scarlet->octarine"),
    "GalaxiteHoe": ("hoe_scarlet", "scarlet->galaxite"),
    "SolariteHoe": ("hoe_scarlet", "scarlet->solarite"),
    "ReluciteHoe": ("hoe_scarlet", "scarlet->relucite"),
    "SolariteShovel": ("shovel_octarine", "octarine->solarite"),
    "ReluciteShovel": ("shovel_octarine", "octarine->relucite"),
    "ReluciteMiningPick": ("pickaxe_solarite", "solarite->relucite pick"),
    "ReluciteFishingRod": ("fishing_rod_solarite", "solarite->relucite rod"),
    "SolariteSledge": ("sledge_octarine", "octarine->solarite"),
    "ReluciteSledge": ("sledge_octarine", "octarine->relucite"),
}

# Tools whose sheet also gets an emissive sheet, and the vanilla pairs that
# say which colours glow.
EMISSIVE = {"GalaxiteHoe": ["shovel_galaxite", "pickaxe_galaxite", "sledge_galaxite"]}

# Sheets a prefab already references: the GUID and every internalID it may use
# stay as they are.
PINNED = {
    "ReluciteMiningPick": {
        "guid": "bf16c9a96b8d24f8f8d17f17faa9aa04",
        "internalIds": {
            "ReluciteMiningPick_0": 1642283765,
            "ReluciteMiningPick_1": -238441992,
            "ReluciteMiningPick_2": 1181717465,
            "ReluciteMiningPick_3": 218663755,
            "ReluciteMiningPick_4": 755347954,
            "ReluciteMiningPick_5": -1334028261,
            "ReluciteMiningPick_6": -69356257,
        },
    },
}
META_TEMPLATE = SHEETS / "ReluciteMiningPick.png.meta"


def pixels(img):
    """Every pixel of an image, without Pillow's getdata deprecation warning."""
    return img.get_flattened_data() if hasattr(img, "get_flattened_data") else img.getdata()


def hexof(p):
    """`#rrggbb` of a pixel tuple."""
    return "#{:02x}{:02x}{:02x}".format(*p[:3])


def rgb(h):
    """(r, g, b) of a `#rrggbb` string."""
    return tuple(int(h[i : i + 2], 16) for i in (1, 3, 5))


# --------------------------------------------------------------------------
# Recolour
# --------------------------------------------------------------------------


def recolour(img, table, label):
    """Apply a colour table to every opaque pixel; an unmapped colour stops the run."""
    out = img.copy()
    px = out.load()
    missing = set()
    for y in range(out.height):
        for x in range(out.width):
            p = px[x, y]
            if p[3] == 0:
                # Vanilla sheets keep stray RGB under alpha 0. The cutter
                # composites onto zeros, so two frames that differ only there
                # are one sprite to it -- and must be one to the marker check.
                px[x, y] = (0, 0, 0, 0)
                continue
            h = hexof(p)
            if h not in table:
                missing.add(h)
                continue
            px[x, y] = (*rgb(table[h]), p[3])
    if missing:
        raise SystemExit(f"{label}: colours with no mapping: {sorted(missing)}")
    return out


def emissive_colours(vanilla, pairs):
    """Colours that a Galaxite sheet's emissive twin keeps in most of their pixels."""
    kept, seen = {}, {}
    for name in pairs:
        base = Image.open(vanilla / f"{name}.png").convert("RGBA")
        emis = Image.open(vanilla / f"{name}_emissive.png").convert("RGBA")
        bp, ep = base.load(), emis.load()
        for y in range(base.height):
            for x in range(base.width):
                if bp[x, y][3] == 0:
                    continue
                h = hexof(bp[x, y])
                seen[h] = seen.get(h, 0) + 1
                if ep[x, y][3] != 0:
                    kept[h] = kept.get(h, 0) + 1
    return {h for h in seen if kept.get(h, 0) * 2 > seen[h]}


def emissive_of(img, glow):
    """Keep only the pixels whose colour is in `glow`: the emissive sheet of `img`."""
    out = Image.new("RGBA", img.size, (0, 0, 0, 0))
    src, dst = img.load(), out.load()
    for y in range(img.height):
        for x in range(img.width):
            if src[x, y][3] and hexof(src[x, y]) in glow:
                dst[x, y] = src[x, y]
    return out


# --------------------------------------------------------------------------
# Cells and names
# --------------------------------------------------------------------------


def used_cells(img):
    """Row-major grid indices of the 40x40 cells that hold any opaque pixel."""
    cols = img.width // CELL
    return [
        r * cols + c
        for r in range(img.height // CELL)
        for c in range(cols)
        if img.crop((c * CELL, r * CELL, (c + 1) * CELL, (r + 1) * CELL)).getbbox()
    ]


def cell_names(prefix, used):
    """{grid index: sprite name} for every cell up to the last used one."""
    width = 2 if len(used) > 10 else 1
    names, k, gap = {}, -1, 0
    for idx in range(max(used) + 1):
        if idx in used:
            k += 1
            gap = 0
            names[idx] = f"{prefix}_{k:0{width}d}"
        else:
            gap += 1
            names[idx] = f"{prefix}_{k:0{width}d}_gap{gap:02d}"
    return names


def cell_images(img, names):
    """Crop each named cell; give empty or duplicate cells a unique marker pixel."""
    cols = img.width // CELL
    seen, cells, marked = set(), {}, {}
    for idx, name in names.items():
        r, c = divmod(idx, cols)
        cell = img.crop((c * CELL, r * CELL, (c + 1) * CELL, (r + 1) * CELL))
        spot = 0
        while cell.getbbox() is None or cell.tobytes() in seen:
            px = cell.load()
            while px[spot % CELL, spot // CELL][3] != 0:
                spot += 1
            px[spot % CELL, spot // CELL] = MARKER
            marked[name] = marked.get(name, 0) + 1
        seen.add(cell.tobytes())
        cells[idx] = cell
    return cells, marked


# --------------------------------------------------------------------------
# Pixaki writer (the payload described in docs/pixaki-format.md of the parent repo)
# --------------------------------------------------------------------------

NS = uuid.UUID("6b1d2c62-5a0e-4c5e-9d43-3e7c1f0b9a11")


def uid(*parts):
    """Deterministic upper-case UUID, so a re-run writes byte-identical masters."""
    return str(uuid.uuid5(NS, "/".join(parts))).upper()


def hsb(h):
    """A `#rrggbb` colour in the hue/saturation/brightness form Pixaki stores."""
    r, g, b = (v / 255 for v in rgb(h))
    hh, s, v = colorsys.rgb_to_hsv(r, g, b)
    return {"hue": hh, "saturation": s, "brightness": v, "alpha": 1}


def cel_layer(tool, name, img, x0, y0, visible=True):
    """Return (layer dict, cel dict, drawing id, trimmed drawing) for one image at (x0, y0)."""
    bbox = img.getbbox()
    drawing = img.crop(bbox)
    did = uid(tool, name, "cel")
    layer = {
        "type": "cel",
        "name": name,
        "identifier": uid(tool, name, "layer"),
        "opacity": 1,
        "isVisible": visible,
        "isAlphaLocked": False,
        "blendMode": "normal",
        "clips": [
            {
                "itemIdentifier": did,
                "identifier": uid(tool, name, "clip"),
                "range": {"start": 0, "end": 1},
            }
        ],
    }
    cel = {
        "type": "drawing",
        "identifier": did,
        "frame": [[x0 + bbox[0], y0 + bbox[1]], [drawing.width, drawing.height]],
        "containerSize": None,
        "requiresTrim": False,
        "opacity": 1,
        "isVisible": True,
    }
    return layer, cel, did, drawing


def group(tool, name, children, visible=True):
    """A Pixaki group layer holding `children`."""
    return {
        "type": "group",
        "name": name,
        "identifier": uid(tool, name, "group"),
        "opacity": 1,
        "isVisible": visible,
        "isExpanded": False,
        "blendMode": "passThrough",
        "group": {"identifier": uid(tool, name, "group-inner"), "layers": children},
    }


def png_bytes(img):
    """Encode an image as PNG bytes."""
    buf = io.BytesIO()
    img.save(buf, "PNG", optimize=True)
    return buf.getvalue()


def write_pixaki(path, tool, size, reference, groups, palette):
    """groups: list of (group name, visible, {sprite name: (cell image, x, y)})."""
    layers, cels, drawings = [], [], {}
    ref_layer, ref_cel, ref_id, ref_img = cel_layer(
        tool, reference[0], reference[1], 0, 0, visible=False
    )
    layers.append(ref_layer)
    cels.append(ref_cel)
    drawings[ref_id] = ref_img
    preview = Image.new("RGBA", size, (0, 0, 0, 0))
    clip_ids = [ref_layer["clips"][0]["identifier"]]
    for gname, gvisible, cells in groups:
        children = []
        for name in sorted(cells):
            img, x, y = cells[name]
            layer, cel, did, drawing = cel_layer(tool, name, img, x, y)
            children.append(layer)
            cels.append(cel)
            drawings[did] = drawing
            clip_ids.append(layer["clips"][0]["identifier"])
            if gvisible:
                preview.alpha_composite(img, (x, y))
        layers.append(group(tool, gname, children, gvisible))
    sprite_id = uid(tool, "sprite")
    doc = {
        "sprites": [
            {
                "identifier": sprite_id,
                "size": list(size),
                "duration": 1,
                "layers": layers,
                "cels": cels,
                "referenceImages": [],
                "timelineSelection": {"layer": {"indexes": [len(layers) - 1]}, "frame": 0},
                "canvasConfiguration": {"previewZoomLevel": 1},
                "symmetrySettings": {
                    "reflectionType": 0,
                    "isEnabled": False,
                    "position": [0, 0],
                    "isLocked": False,
                },
            }
        ],
        "primarySpriteIdentifier": sprite_id,
        "selectedSpriteIdentifier": sprite_id,
        "palette": {
            "identifier": uid(tool, "palette"),
            "name": tool,
            "colors": [hsb(h) for h in palette],
        },
        "selectedColor": hsb(palette[0])
        if palette
        else {"hue": 0, "saturation": 0, "brightness": 0, "alpha": 1},
        "isIndexed": False,
        "animationSpeed": 12,
        "onionSkinSettings": {
            "isEnabled": False,
            "opacity": 0.5,
            "loop": True,
            "keyframesBefore": 1,
            "keyframesAfter": 1,
            "tintMode": 0,
        },
        "gridSettings": {
            "size": [CELL, CELL],
            "showGrid": True,
            "color": {"hue": 0.5013071895424837, "brightness": 1, "saturation": 1, "alpha": 0.5},
        },
        "brushIdentifier": "co.rizer.pixaki.brush.round",
        "eraserIdentifier": "co.rizer.pixaki.brush.round",
        "brushOptions": {
            "opacity": 1,
            "size": 1,
            "selectedPatternIndex": 0,
            "patternAlignment": 0,
            "usePixelPerfectSmoothing": False,
        },
        "eraserOptions": {
            "opacity": 1,
            "size": 1,
            "selectedPatternIndex": 0,
            "patternAlignment": 0,
            "usePixelPerfectSmoothing": False,
        },
    }
    keyframe = ("-".join(c[:7] for c in clip_ids))[:251] + ".png"
    stamp = (2026, 10, 8, 0, 0, 0)

    def add(z, name, data):
        info = zipfile.ZipInfo(name, stamp)
        info.compress_type = zipfile.ZIP_STORED
        z.writestr(info, data)

    with zipfile.ZipFile(path, "w", zipfile.ZIP_STORED) as z:
        for d in (
            "cache/",
            "cache/keyframes/",
            "images/",
            "images/drawings/",
            "images/references/",
            "images/selections/",
        ):
            add(z, d, b"")
        add(z, "metadata.json", json.dumps({"size": list(size), "duration": 1}))
        add(z, "document.json", json.dumps(doc, indent=1))
        add(z, "images/preview.png", png_bytes(preview))
        add(z, "cache/keyframes/" + keyframe, png_bytes(preview))
        for did in sorted(drawings):
            add(z, f"images/drawings/{did}.png", png_bytes(drawings[did]))


# --------------------------------------------------------------------------
# Sprite definitions
# --------------------------------------------------------------------------


# The sheets were first cut under names that carried this prefix, and their GUIDs and
# internalIDs were derived from those names. Keeping the derivation on the old names
# keeps every sheet's identity stable across the rename of the items.
LEGACY_PREFIX = "CompleteTools_"


def internal_id(name):
    """Same hash as pixaki_to_sheet.internal_id, so a pin equals the unpinned value."""
    return int.from_bytes(hashlib.sha1(name.encode("utf-8")).digest()[:4], "little", signed=True)


def definition(sheet, width, names, exclude):
    """The sprite definition for one sheet: grid cut, pinned GUID, every internalID pinned."""
    pinned = PINNED.get(sheet, {})
    pins = dict(pinned.get("internalIds", {}))
    for name in sorted(names):
        pins.setdefault(name, internal_id(LEGACY_PREFIX + name))
    return {
        "exclude": exclude,
        "cells": {"grid": CELL, "boxes": [[CELL, 0]]},
        "sheetWidth": width,
        "gutter": 0,
        "guid": pinned.get("guid")
        or hashlib.md5(f"CompleteTools sheet {LEGACY_PREFIX}{sheet}".encode()).hexdigest(),
        "internalIds": dict(sorted(pins.items())),
    }


def write_json(path, data):
    """Write `data` as indented JSON with a trailing newline."""
    path.write_text(json.dumps(data, indent=2) + "\n")


# --------------------------------------------------------------------------
# Commands
# --------------------------------------------------------------------------


def sheets_of(tool):
    """[(sheet name, definition path)] for a tool: the main sheet, then any emissive one."""
    out = [(tool, SOURCES / f"{tool}.json")]
    if tool in EMISSIVE:
        out.append((f"{tool}_emissive", SOURCES / f"{tool}_emissive.json"))
    return out


def generate(vanilla, force, previews):
    """Recolour every tool and write its master and definition(s)."""
    SOURCES.mkdir(exist_ok=True)
    report = {}
    for tool, (source, recipe) in TOOLS.items():
        master = SOURCES / f"{tool}.pixaki"
        if master.exists() and not force:
            raise SystemExit(
                f"{master} exists -- it may hold hand edits; pass --force to overwrite"
            )
        src = Image.open(vanilla / f"{source}.png").convert("RGBA")
        table = recipe_map(RECIPES[recipe])
        out = recolour(src, table, f"{tool} ({source}, {recipe})")
        used = used_cells(src)
        if used_cells(out) != used:
            raise SystemExit(f"{tool}: recolour changed which cells are used")
        cols = src.width // CELL
        reference = f"Reference {source}"
        sheets = [(tool, out)]
        if tool in EMISSIVE:
            sheets.append(
                (f"{tool}_emissive", emissive_of(out, emissive_colours(vanilla, EMISSIVE[tool])))
            )
        groups, marked_all = [], {}
        for i, (sheet, img) in enumerate(sheets):
            names = cell_names(sheet, used)
            cells, marked = cell_images(img, names)
            marked_all[sheet] = marked
            placed = {
                names[idx]: (cells[idx], (idx % cols) * CELL, (idx // cols) * CELL) for idx in names
            }
            groups.append((sheet, i == 0, placed))
            others = [g for g, _ in sheets if g != sheet]
            write_json(
                SOURCES / f"{sheet}.json",
                definition(sheet, src.width, names.values(), [reference, *others]),
            )
        palette = sorted({hexof(p) for p in pixels(out) if p[3]})
        write_pixaki(master, tool, src.size, (reference, src), groups, palette)
        used_map = {h: table[h] for h in sorted({hexof(p) for p in pixels(src) if p[3]})}
        report[tool] = {"source": source, "recipe": recipe, "map": used_map, "markers": marked_all}
        print(f"{tool}: {source} via {recipe}, {len(used)} frames, markers {marked_all}")
        if previews:
            write_preview(previews, tool, src, [img for _, img in sheets])
    if previews:
        (previews / "recolour-maps.json").write_text(json.dumps(report, indent=1))


def write_preview(directory, tool, src, outs, scale=4):
    """Vanilla source and recolour(s) side by side, nearest-neighbour scaled."""
    directory.mkdir(parents=True, exist_ok=True)
    panels = [src, *outs]
    w = sum(p.width for p in panels) + 8 * (len(panels) - 1)
    canvas = Image.new("RGBA", (w, src.height), (58, 58, 68, 255))
    x = 0
    for p in panels:
        canvas.alpha_composite(p, (x, 0))
        x += p.width + 8
    canvas.resize((canvas.width * scale, canvas.height * scale), Image.NEAREST).save(
        directory / f"{tool}.png"
    )


def parent_utils():
    """The workspace root above this repository that holds `utils/pixaki_to_sheet.py`."""
    d = REPO
    while d != d.parent:
        if (d / "utils" / "pixaki_to_sheet.py").exists():
            return d
        d = d.parent
    raise SystemExit("utils/pixaki_to_sheet.py not found above this repository")


def flatten_group(master, group_name):
    """Composite a master's named group the way it is laid out on the canvas."""
    with zipfile.ZipFile(master) as z:
        doc = json.loads(z.read("document.json"))
        sp = doc["sprites"][0]
        frames = {c["identifier"]: c["frame"] for c in sp["cels"]}
        canvas = Image.new("RGBA", tuple(sp["size"]), (0, 0, 0, 0))
        for top in sp["layers"]:
            if top.get("name") != group_name:
                continue
            for layer in top["group"]["layers"]:
                if not layer.get("isVisible", True):
                    continue
                for clip in layer["clips"]:
                    (x, y), _ = frames[clip["itemIdentifier"]]
                    img = Image.open(
                        io.BytesIO(z.read(f"images/drawings/{clip['itemIdentifier']}.png"))
                    ).convert("RGBA")
                    canvas.alpha_composite(img, (x, y))
        return canvas


SPRITE_RE = re.compile(
    r"name: (\S+)\n      rect:\n.*?x: (\d+)\n.*?y: (\d+)\n.*?width: (\d+)\n.*?height: (\d+)", re.S
)


def cut(only):
    """Cut every master (or those named) with the shared cutter, then verify each sheet."""
    root = parent_utils()
    failures = []
    for tool in TOOLS:
        if only and tool not in only:
            continue
        master = SOURCES / f"{tool}.pixaki"
        for sheet, defn in sheets_of(tool):
            out = SHEETS / f"{sheet}.png"
            template = (
                out.with_suffix(".png.meta")
                if out.with_suffix(".png.meta").exists()
                else META_TEMPLATE
            )
            cmd = [
                "uv",
                "run",
                "--frozen",
                "--project",
                str(root),
                str(root / "utils" / "pixaki_to_sheet.py"),
                str(master),
                str(out),
                "--meta-template",
                str(template),
                "--config",
                str(defn),
            ]
            # `uv run` of this script exports its own VIRTUAL_ENV; the cutter runs in the parent's.
            env = {k: v for k, v in os.environ.items() if k != "VIRTUAL_ENV"}
            subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL, env=env)
            failures += verify(master, sheet, out, json.loads(defn.read_text()))
    if failures:
        raise SystemExit("verification failed:\n  " + "\n  ".join(failures))
    print("all sheets cut and verified")


def verify(master, sheet, png, defn):
    """The cut sheet must be the master's group, pixel for pixel, in the vanilla grid."""
    problems = []
    expected = flatten_group(master, sheet)
    got = Image.open(png).convert("RGBA")
    if got.size != expected.size:
        return [f"{sheet}: sheet is {got.size}, master canvas is {expected.size}"]
    if got.tobytes() != expected.tobytes():
        problems.append(f"{sheet}: sheet pixels differ from the master's '{sheet}' group")
    meta = png.with_suffix(".png.meta").read_text()
    if f"guid: {defn['guid']}" not in meta:
        problems.append(f"{sheet}: meta guid is not the pinned {defn['guid']}")
    cols = got.width // CELL
    rows = got.height // CELL
    with zipfile.ZipFile(master) as z:
        doc = json.loads(z.read("document.json"))
    order = []
    for top in doc["sprites"][0]["layers"]:
        if top.get("name") == sheet:
            order = sorted(layer["name"] for layer in top["group"]["layers"])
    for name, x, y, w, h in SPRITE_RE.findall(meta):
        idx = order.index(name)
        r, c = divmod(idx, cols)
        want = (c * CELL, (rows - 1 - r) * CELL, CELL, CELL)
        if (int(x), int(y), int(w), int(h)) != want:
            problems.append(f"{sheet}: {name} at {(x, y, w, h)}, expected {want}")
        pin = defn["internalIds"].get(name)
        if pin is not None and f"{name}: {pin}\n" not in meta:
            problems.append(f"{sheet}: {name} lost its pinned internalID {pin}")
    if len(SPRITE_RE.findall(meta)) != len(order):
        problems.append(
            f"{sheet}: meta has {len(SPRITE_RE.findall(meta))} sprites, "
            f"master has {len(order)} cells"
        )
    return problems


def main():
    """CLI entry point."""
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument(
        "--vanilla", type=Path, default=Path(os.environ.get("CK_VANILLA_TEXTURES", DEFAULT_VANILLA))
    )
    ap.add_argument(
        "--force", action="store_true", help="overwrite existing masters (discards hand edits)"
    )
    ap.add_argument("--previews", type=Path, help="write vanilla-vs-recolour contact sheets here")
    ap.add_argument(
        "--cut",
        action="store_true",
        help="cut every master into its sheet and verify, nothing else",
    )
    ap.add_argument("tools", nargs="*", help="with --cut: only these objectNames")
    a = ap.parse_args()
    if a.tools and not a.cut:
        ap.error("tool names are only accepted with --cut")
    unknown = sorted(set(a.tools) - TOOLS.keys())
    if unknown:
        # A typo would otherwise cut nothing and still report every sheet verified.
        ap.error(f"unknown tools: {', '.join(unknown)}")
    if a.cut:
        cut(set(a.tools))
    else:
        generate(a.vanilla, a.force, a.previews)


if __name__ == "__main__":
    sys.exit(main())
