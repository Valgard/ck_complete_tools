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

    /// <summary>One of the mod's new tools. Kind is Shovel, Hoe, MiningPick, FishingRod or Sledge; Size is the edge length.</summary>
    public sealed class ToolDef
    {
        public string ObjectName { get; }

        public string Kind { get; }

        public string Material { get; }

        public float PowerMultiplier { get; }

        public int Size { get; }

        public bool Resizable { get; }

        public ToolDef(string objectName, string kind, string material, float powerMultiplier, int size, bool resizable)
        {
            ObjectName = objectName;
            Kind = kind;
            Material = material;
            PowerMultiplier = powerMultiplier;
            Size = size;
            Resizable = resizable;
        }
    }

    /// <summary>A slot on a workbench list. Index is the slot on the vanilla list; a null Item is a padding placeholder.</summary>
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

    /// <summary>The additions to one workbench; Station is the vanilla ObjectID name and ExpectedLength the vanilla list length.</summary>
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
        private static ToolDef Tool(string name, string kind, string material, float power, int size) =>
            new ToolDef("CompleteTools_" + name, kind, material, power, size, size > 1);

        private static SlotEntry New(int index, string name, Placement placement, Gate gate = Gate.Always) =>
            new SlotEntry(index, "CompleteTools_" + name, false, gate, placement);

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
            Tool("WoodSledge", "Sledge", "Wood", 0.6f, 1),
            Tool("CopperFishingRod", "FishingRod", "Copper", 0.8f, 1),
            Tool("OctarineHoe", "Hoe", "Octarine", 0f, 6),
            Tool("GalaxiteHoe", "Hoe", "Galaxite", 0f, 7),
            Tool("SolariteHoe", "Hoe", "Solarite", 0f, 8),
            Tool("ReluciteHoe", "Hoe", "Relucite", 0f, 9),
            Tool("SolariteShovel", "Shovel", "Solarite", 1.1f, 4),
            Tool("ReluciteShovel", "Shovel", "Relucite", 1.1f, 5),
            Tool("ReluciteMiningPick", "MiningPick", "Relucite", 0.89f, 1),
            Tool("ReluciteFishingRod", "FishingRod", "Relucite", 0.95f, 1),
            Tool("SolariteSledge", "Sledge", "Solarite", 0.7f, 1),
            Tool("ReluciteSledge", "Sledge", "Relucite", 0.85f, 1),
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
            new LootDrop("WoodenDestructible", "CompleteTools_WoodSledge", 0.012f),
            new LootDrop("WorldChest", "CompleteTools_WoodSledge", 0.01f),
            new LootDrop("SolariteChest", "CompleteTools_SolariteSledge", 0.024f),
            new LootDrop("ReluciteChest", "CompleteTools_ReluciteSledge", 0.04f),
        };
    }
}
