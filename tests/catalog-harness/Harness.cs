using System;
using System.Collections.Generic;
using System.Linq;
using CompleteTools;

namespace CompleteTools.Tests
{
    internal static class Harness
    {
        private static int failures;

        private static void Check(string name, bool ok)
        {
            Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
            if (!ok)
                failures++;
        }

        private static IEnumerable<SlotEntry> AllEntries() => ToolCatalog.Stations.SelectMany(s => s.Entries);

        private static bool GateIsLootTool(string item) =>
            item != null && (item.EndsWith("Sledge") || item == "DrillTool" || item == "DrillToolScarlet" || item == "StoneSeeder");

        private static bool WindowsFollowSpec(StationPlan s)
        {
            var padding = s.Entries.Where(e => e.Item == null).Select(e => e.Index).OrderBy(i => i).ToList();
            var items = s.Entries.Where(e => e.Item != null).Select(e => e.Index).ToList();
            int boundary = (s.ExpectedLength + 5) / 6 * 6;
            var expectedPadding = Enumerable.Range(s.ExpectedLength, boundary - s.ExpectedLength).ToList();
            return padding.SequenceEqual(expectedPadding)
                && items.All(i => i >= boundary)
                && s.Entries.All(e => e.Placement == Placement.Window)
                && s.Entries.Where(e => e.Item == null).All(e => e.Gate == Gate.Always);
        }

        private static int Main()
        {
            var tools = ToolCatalog.NewTools;
            Check("TwelveNewTools", tools.Count == 12);
            Check(
                "NamesUniqueAndPrefixed",
                tools.Select(t => t.ObjectName).Distinct().Count() == tools.Count && tools.All(t => t.ObjectName.StartsWith("CompleteTools_"))
            );
            Check("NoDuplicateIndexPerStation", ToolCatalog.Stations.All(s => s.Entries.Select(e => e.Index).Distinct().Count() == s.Entries.Count));
            Check("IndicesFitFourWindows", AllEntries().All(e => e.Index >= 0 && e.Index < 24));
            Check(
                "PlacementMatchesSpec",
                ToolCatalog.Stations.Count == 9
                    && ToolCatalog.Stations.All(s =>
                        s.Station == "GalaxiteWorkbench" || s.Station == "SolariteWorkbench"
                            ? s.Entries.All(e => e.Placement == Placement.Gap)
                            : WindowsFollowSpec(s)
                    )
            );
            Check("GateOnlyOnLootTools", AllEntries().Where(e => e.Gate == Gate.LootToolsSetting).All(e => GateIsLootTool(e.Item)));
            var relSledge = tools.FirstOrDefault(t => t.ObjectName == "CompleteTools_ReluciteSledge");
            var relPick = tools.FirstOrDefault(t => t.ObjectName == "CompleteTools_ReluciteMiningPick");
            Check("ReluciteHammerBelowPickaxe", relSledge != null && relPick != null && relSledge.PowerMultiplier == 0.85f && relPick.PowerMultiplier == 0.89f);
            Check("ResizableAboveOneByOne", tools.All(t => (t.Size > 1) == t.Resizable));
            Check(
                "EveryNewToolPlacedOnce",
                tools.All(t => AllEntries().Count(e => e.Item == t.ObjectName && !e.IsVanilla) == 1)
                    && AllEntries().Where(e => !e.IsVanilla && e.Item != null).All(e => tools.Any(t => t.ObjectName == e.Item))
            );
            var loot = ToolCatalog.Loot;
            Check(
                "LootWeights",
                loot.Count == 4
                    && loot.Any(l => l.Table == "WoodenDestructible" && l.ObjectName == "CompleteTools_WoodSledge" && l.Weight == 0.012f)
                    && loot.Any(l => l.Table == "WorldChest" && l.ObjectName == "CompleteTools_WoodSledge" && l.Weight == 0.01f)
                    && loot.Any(l => l.Table == "SolariteChest" && l.ObjectName == "CompleteTools_SolariteSledge" && l.Weight == 0.024f)
                    && loot.Any(l => l.Table == "ReluciteChest" && l.ObjectName == "CompleteTools_ReluciteSledge" && l.Weight == 0.04f)
            );
            return failures == 0 ? 0 : 1;
        }
    }
}
