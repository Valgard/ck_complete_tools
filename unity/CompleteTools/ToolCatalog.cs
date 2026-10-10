using System.Collections.Generic;

namespace CompleteTools
{
    /// <summary>Whether an entry is always added or only when the loot-tools setting is on.</summary>
    public enum Gate
    {
        Always,
        LootToolsSetting,
    }

    /// <summary>Gap entries keep their vanilla index; Window entries move behind foreign entries.</summary>
    public enum Placement
    {
        Gap,
        Window,
    }

    /// <summary>
    /// One of the mod's new tools. Only the object name lives here, because it is all the runtime reads; the game
    /// values (kind, power, size, durability, recipe) are written into the prefabs by tools/set_prefab_values.py
    /// and live only there.
    /// </summary>
    public sealed class ToolDef
    {
        public string ObjectName { get; }

        public ToolDef(string objectName)
        {
            ObjectName = objectName;
        }
    }

    /// <summary>
    /// A slot on a workbench list; a null Item is a padding placeholder. For a Gap entry Index is the absolute slot
    /// on the vanilla list. For a Window entry it is the vanilla layout's slot, and only its offset from the
    /// station's first Window item counts: the planner re-bases it onto the list's current end.
    /// </summary>
    public sealed class SlotEntry
    {
        public int Index { get; }

        public string Item { get; }

        public bool IsVanilla { get; }

        public Gate Gate { get; }

        public Placement Placement { get; }

        public SlotEntry(int index, string item, bool isVanilla, Gate gate, Placement placement)
        {
            Index = index;
            Item = item;
            IsVanilla = isVanilla;
            Gate = gate;
            Placement = placement;
        }
    }

    /// <summary>
    /// The additions to one workbench; Station is the vanilla ObjectID name and ExpectedLength the vanilla list length.
    /// ExpectedLength and the padding rows (null Item) describe the vanilla layout for the reader and the harness:
    /// <see cref="SlotPlanner"/> ignores both and derives the padding from the list's current length.
    /// </summary>
    public sealed class StationPlan
    {
        public string Station { get; }

        public int ExpectedLength { get; }

        public IReadOnlyList<SlotEntry> Entries { get; }

        public StationPlan(string station, int expectedLength, IReadOnlyList<SlotEntry> entries)
        {
            Station = station;
            ExpectedLength = expectedLength;
            Entries = entries;
        }
    }

    /// <summary>A loot table addition; Table is the LootTableID name.</summary>
    public sealed class LootDrop
    {
        public string Table { get; }

        public string ObjectName { get; }

        public float Weight { get; }

        public LootDrop(string table, string objectName, float weight)
        {
            Table = table;
            ObjectName = objectName;
            Weight = weight;
        }
    }

    public static class ToolCatalog
    {
        private static SlotEntry New(int index, string name, Placement placement, Gate gate = Gate.Always) =>
            new SlotEntry(index, name, false, gate, placement);

        private static SlotEntry Vanilla(int index, string name, Placement placement, Gate gate = Gate.LootToolsSetting) =>
            new SlotEntry(index, name, true, gate, placement);

        private static SlotEntry[] Padding(int from, int to)
        {
            var padding = new SlotEntry[to - from + 1];
            for (int i = 0; i < padding.Length; i++)
                padding[i] = new SlotEntry(from + i, null, false, Gate.Always, Placement.Window);
            return padding;
        }

        private static SlotEntry[] Join(SlotEntry[] padding, params SlotEntry[] entries)
        {
            var all = new SlotEntry[padding.Length + entries.Length];
            padding.CopyTo(all, 0);
            entries.CopyTo(all, padding.Length);
            return all;
        }

        // Append new tools at the end and never reorder: FixedObjectIds probes collisions in this order.
        public static readonly IReadOnlyList<ToolDef> NewTools = new ToolDef[]
        {
            new ToolDef("WoodSledge"),
            new ToolDef("CopperFishingRod"),
            new ToolDef("OctarineHoe"),
            new ToolDef("GalaxiteHoe"),
            new ToolDef("SolariteHoe"),
            new ToolDef("ReluciteHoe"),
            new ToolDef("SolariteShovel"),
            new ToolDef("ReluciteShovel"),
            new ToolDef("ReluciteMiningPick"),
            new ToolDef("ReluciteFishingRod"),
            new ToolDef("SolariteSledge"),
            new ToolDef("ReluciteSledge"),
        };

        public static readonly IReadOnlyList<StationPlan> Stations = new StationPlan[]
        {
            new StationPlan("WoodenWorkBench", 17, Join(Padding(17, 17), New(18, "WoodSledge", Placement.Window, Gate.LootToolsSetting))),
            new StationPlan("CopperWorkbench", 18, new[] { New(18, "CopperFishingRod", Placement.Window), Vanilla(19, "CopperSledge", Placement.Window) }),
            new StationPlan("TinWorkbench", 18, new[] { Vanilla(18, "TinSledge", Placement.Window), Vanilla(19, "DrillTool", Placement.Window) }),
            new StationPlan("IronWorkBench", 18, new[] { Vanilla(18, "IronSledge", Placement.Window), Vanilla(19, "StoneSeeder", Placement.Window) }),
            new StationPlan(
                "ScarletWorkBench",
                18,
                new[] { Vanilla(18, "ScarletSledge", Placement.Window), Vanilla(19, "DrillToolScarlet", Placement.Window) }
            ),
            new StationPlan("OctarineWorkbench", 18, new[] { New(18, "OctarineHoe", Placement.Window), Vanilla(19, "OctarineSledge", Placement.Window) }),
            new StationPlan("GalaxiteWorkbench", 18, new[] { New(3, "GalaxiteHoe", Placement.Gap), Vanilla(4, "GalaxiteSledge", Placement.Gap) }),
            new StationPlan(
                "SolariteWorkbench",
                18,
                new[]
                {
                    New(2, "SolariteShovel", Placement.Gap),
                    New(3, "SolariteHoe", Placement.Gap),
                    New(4, "SolariteSledge", Placement.Gap, Gate.LootToolsSetting),
                }
            ),
            new StationPlan(
                "VoidAltarWorkbench",
                8,
                Join(
                    Padding(8, 11),
                    New(12, "ReluciteMiningPick", Placement.Window),
                    New(13, "ReluciteShovel", Placement.Window),
                    New(14, "ReluciteHoe", Placement.Window),
                    New(15, "ReluciteFishingRod", Placement.Window),
                    New(16, "ReluciteSledge", Placement.Window, Gate.LootToolsSetting)
                )
            ),
        };

        public static readonly IReadOnlyList<LootDrop> Loot = new LootDrop[]
        {
            new LootDrop("WoodenDestructible", "WoodSledge", 0.012f),
            new LootDrop("WorldChest", "WoodSledge", 0.01f),
            new LootDrop("SolariteChest", "SolariteSledge", 0.024f),
            new LootDrop("ReluciteChest", "ReluciteSledge", 0.04f),
        };
    }
}
