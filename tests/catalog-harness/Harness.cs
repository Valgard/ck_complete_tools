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

        private static StationPlan Station(string name) => ToolCatalog.Stations.First(s => s.Station == name);

        private static List<SlotState> Slots(int count, params int[] placeholders)
        {
            var list = new List<SlotState>();
            for (int i = 0; i < count; i++)
                list.Add(placeholders.Contains(i) ? new SlotState(true, null) : new SlotState(false, "Vanilla" + i));
            return list;
        }

        // A trailing * marks a vanilla item: WorkbenchInjector resolves those through the ObjectID enum and every other
        // name as a registered modded item, so a lost or inverted IsVanilla would empty the slot in game.
        private static string Writes(PlanResult r) =>
            string.Join(",", r.Writes.Select(w => w.Index + ":" + (w.Item == null ? "-" : w.Item + (w.IsVanilla ? "*" : ""))));

        private static void CheckSlotPlanner()
        {
            var wood = SlotPlanner.Plan(Station("WoodenWorkBench"), Slots(17), true);
            Check("VanillaList_WritesAllEntries", wood.Errors.Count == 0 && !wood.StationSkipped && Writes(wood) == "17:-,18:WoodSledge");
            // The setting never moves an item: every write with it off is also a write with it on, at the same index.
            bool itemsStay = true;
            foreach (var s in ToolCatalog.Stations)
            {
                for (int n = 8; n <= 29; n++)
                {
                    var on = SlotPlanner.Plan(s, Slots(n, 2, 3, 4, 5), true).Writes.ToDictionary(w => w.Index);
                    foreach (var w in SlotPlanner.Plan(s, Slots(n, 2, 3, 4, 5), false).Writes)
                    {
                        if (!on.TryGetValue(w.Index, out var match) || (w.Item != null && w.Item != match.Item))
                            itemsStay = false;
                    }
                }
            }
            Check("SettingOff_ItemsKeepTheirIndices", itemsStay);
            // A window of placeholders shows as an empty window in game, so nothing gated-off may extend the list.
            Check(
                "SettingOff_NoWriteBeyondVanillaLength",
                new[] { "WoodenWorkBench", "TinWorkbench", "IronWorkBench", "ScarletWorkBench" }.All(n =>
                    SlotPlanner.Plan(Station(n), Slots(Station(n).ExpectedLength), false).Writes.Count == 0
                )
            );
            Check(
                "SettingOff_KeepsWindowItem",
                Writes(SlotPlanner.Plan(Station("CopperWorkbench"), Slots(18), false)) == "18:CopperFishingRod"
                    && Writes(SlotPlanner.Plan(Station("OctarineWorkbench"), Slots(18), false)) == "18:OctarineHoe"
                    && Writes(SlotPlanner.Plan(Station("VoidAltarWorkbench"), Slots(8), false))
                        == "8:-,9:-,10:-,11:-,12:ReluciteMiningPick,13:ReluciteShovel,14:ReluciteHoe,15:ReluciteFishingRod"
            );
            Check(
                "SettingOn_WritesEveryWindowEntry",
                Writes(SlotPlanner.Plan(Station("TinWorkbench"), Slots(18), true)) == "18:TinSledge*,19:DrillTool*"
                    && Writes(SlotPlanner.Plan(Station("CopperWorkbench"), Slots(18), true)) == "18:CopperFishingRod,19:CopperSledge*"
                    && Writes(SlotPlanner.Plan(Station("VoidAltarWorkbench"), Slots(8), true))
                        == "8:-,9:-,10:-,11:-,12:ReluciteMiningPick,13:ReluciteShovel,14:ReluciteHoe,15:ReluciteFishingRod,16:ReluciteSledge"
            );
            var vanillaSledge = SlotPlanner.Plan(Station("SolariteWorkbench"), Slots(18, 2, 3, 4), false);
            Check("SettingOff_KeepsUngatedItems", Writes(vanillaSledge) == "2:SolariteShovel,3:SolariteHoe,4:-");
            var gal = SlotPlanner.Plan(Station("GalaxiteWorkbench"), Slots(18, 3, 4, 5), true);
            Check("GapStation_OverwritesExistingNone", gal.Errors.Count == 0 && Writes(gal) == "3:GalaxiteHoe,4:GalaxiteSledge*");
            var sol = SlotPlanner.Plan(Station("SolariteWorkbench"), Slots(18, 2, 4), true);
            Check(
                "GapOccupied_SkipsThatEntryOnly",
                !sol.StationSkipped
                    && Writes(sol) == "2:SolariteShovel,4:SolariteSledge"
                    && sol.Errors.Count == 1
                    && sol.Errors[0].Contains("3")
                    && sol.Errors[0].Contains("Vanilla3")
            );
            // Gated off, the sledge slot is not written, so another mod holding it is not an error.
            var solOff = SlotPlanner.Plan(Station("SolariteWorkbench"), Slots(18, 2, 3), false);
            Check("GapOccupied_GatedOffIsSilent", solOff.Errors.Count == 0 && Writes(solOff) == "2:SolariteShovel,3:SolariteHoe");
            // A list shorter than a gap index (a game update that shrank it): those entries are reported, not indexed.
            var shortGap = SlotPlanner.Plan(Station("SolariteWorkbench"), Slots(3, 2), true);
            Check(
                "GapBeyondListEnd_ReportedNotWritten",
                !shortGap.StationSkipped
                    && Writes(shortGap) == "2:SolariteShovel"
                    && shortGap.Errors.Count == 2
                    && shortGap.Errors[0].Contains("slot 3 does not exist")
                    && shortGap.Errors[1].Contains("slot 4 does not exist")
            );
            // Gated off, the sledge slot past the end would not be written anyway: only the active entry is reported.
            var shortGapOff = SlotPlanner.Plan(Station("SolariteWorkbench"), Slots(3, 2), false);
            Check(
                "GapBeyondListEnd_GatedOffIsSilent",
                Writes(shortGapOff) == "2:SolariteShovel" && shortGapOff.Errors.Count == 1 && shortGapOff.Errors[0].Contains("slot 3 does not exist")
            );
            var longer = SlotPlanner.Plan(Station("IronWorkBench"), Slots(19), true);
            Check(
                "LongerList_AppendsAfterForeignEntries",
                longer.Errors.Count == 0 && Writes(longer) == "19:-,20:-,21:-,22:-,23:-,24:IronSledge*,25:StoneSeeder*"
            );
            // caveling-divining-rod's InjectCraftableObject: first placeholder, else append. The vanilla Iron list has
            // no placeholder, so the rod lands at 18; ours runs after every mod's Init and must open window 5.
            var iron = Slots(18);
            int free = iron.FindIndex(s => s.IsPlaceholder);
            var rod = new SlotState(false, "CavelingDiviningRod");
            if (free > -1)
                iron[free] = rod;
            else
                iron.Add(rod);
            var withRod = SlotPlanner.Plan(Station("IronWorkBench"), iron, true);
            var withRodOff = SlotPlanner.Plan(Station("IronWorkBench"), iron, false);
            Check(
                "DiviningRodFirst_KeepsItsOwnWindow",
                iron.IndexOf(rod) == 18
                    && withRod.Errors.Count == 0
                    && Writes(withRod) == "19:-,20:-,21:-,22:-,23:-,24:IronSledge*,25:StoneSeeder*"
                    && withRodOff.Writes.Count == 0
            );
            var shorter = SlotPlanner.Plan(Station("IronWorkBench"), Slots(17), true);
            Check("ShorterList_StillAlignsWindow", shorter.Errors.Count == 0 && Writes(shorter) == "17:-,18:IronSledge*,19:StoneSeeder*");
            var sixth = SlotPlanner.Plan(Station("CopperWorkbench"), Slots(30), true);
            Check("SixthWindow_SkipsStation", sixth.StationSkipped && sixth.Writes.Count == 0 && sixth.Errors.Count == 1 && sixth.Errors[0].Contains("6"));
            bool onBoundary = true;
            foreach (var s in ToolCatalog.Stations.Where(s => s.Entries.Any(e => e.Placement == Placement.Window)))
            {
                for (int n = 8; n <= 29; n++)
                {
                    var r = SlotPlanner.Plan(s, Slots(n), true);
                    if (r.StationSkipped)
                        continue;
                    var first = r.Writes.First(w => w.Item != null);
                    if (first.Index % 6 != 0)
                        onBoundary = false;
                }
            }
            Check("WindowAlwaysStartsOnBoundary", onBoundary);
        }

        // Pinned: a changed value renumbers an item, and a client and server on different versions then disagree.
        private static readonly Dictionary<string, int> ExpectedIds = new Dictionary<string, int>
        {
            ["WoodSledge"] = 57218,
            ["CopperFishingRod"] = 59331,
            ["OctarineHoe"] = 55524,
            ["GalaxiteHoe"] = 58438,
            ["SolariteHoe"] = 58170,
            ["ReluciteHoe"] = 59368,
            ["SolariteShovel"] = 54037,
            ["ReluciteShovel"] = 56775,
            ["ReluciteMiningPick"] = 52045,
            ["ReluciteFishingRod"] = 53007,
            ["SolariteSledge"] = 58092,
            ["ReluciteSledge"] = 56866,
        };

        private static void CheckFixedObjectIds()
        {
            var ids = FixedObjectIds.ByName;
            var names = ToolCatalog.NewTools.Select(t => t.ObjectName).ToList();
            Check(
                "FixedIds_EveryNameInRange",
                names.All(n => ids.ContainsKey(n))
                    && ids.Count == names.Count
                    && ids.Values.All(id => id >= FixedObjectIds.RangeStart && id < FixedObjectIds.RangeStart + FixedObjectIds.RangeSize)
            );
            Check("FixedIds_AllDistinct", ids.Values.Distinct().Count() == ids.Count);
            Check(
                "FixedIds_RangeClearOfCounterAndSmall",
                // The counter starts at 32768; the property table is dense up to the highest id, so stay far from millions.
                FixedObjectIds.RangeStart
                    > 32768 + 10000
                    && FixedObjectIds.RangeStart + FixedObjectIds.RangeSize <= 100000
            );
            Check("FixedIds_Pinned", ExpectedIds.Count == ids.Count && ExpectedIds.All(e => ids.TryGetValue(e.Key, out int id) && id == e.Value));
            var probed = FixedObjectIds.Assign(new[] { "A", "A", "B" });
            int slotA = FixedObjectIds.RangeStart + (int)(FixedObjectIds.Fnv1a32("A") % FixedObjectIds.RangeSize);
            Check("FixedIds_DuplicateNameKeepsFirst", probed.Count == 2 && probed["A"] == slotA);
            Check("FixedIds_CollisionProbesToNextSlot", CollisionProbes());
        }

        // Finds two names that hash to the same slot and checks the second moves one slot up.
        private static bool CollisionProbes()
        {
            var bySlot = new Dictionary<uint, string>();
            for (int i = 0; ; i++)
            {
                string name = "probe" + i;
                uint slot = FixedObjectIds.Fnv1a32(name) % FixedObjectIds.RangeSize;
                if (!bySlot.TryGetValue(slot, out string first))
                {
                    bySlot[slot] = name;
                    continue;
                }
                var ids = FixedObjectIds.Assign(new[] { first, name });
                int expectedSecond = FixedObjectIds.RangeStart + (int)((slot + 1) % FixedObjectIds.RangeSize);
                return ids[first] == FixedObjectIds.RangeStart + (int)slot && ids[name] == expectedSecond;
            }
        }

        private static int Main()
        {
            var tools = ToolCatalog.NewTools;
            Check("TwelveNewTools", tools.Count == 12);
            Check("NamesUnique", tools.Select(t => t.ObjectName).Distinct().Count() == tools.Count);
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
            Check(
                "EveryNewToolPlacedOnce",
                tools.All(t => AllEntries().Count(e => e.Item == t.ObjectName && !e.IsVanilla) == 1)
                    && AllEntries().Where(e => !e.IsVanilla && e.Item != null).All(e => tools.Any(t => t.ObjectName == e.Item))
            );
            var loot = ToolCatalog.Loot;
            Check(
                "LootWeights",
                loot.Count == 4
                    && loot.Any(l => l.Table == "WoodenDestructible" && l.ObjectName == "WoodSledge" && l.Weight == 0.012f)
                    && loot.Any(l => l.Table == "WorldChest" && l.ObjectName == "WoodSledge" && l.Weight == 0.01f)
                    && loot.Any(l => l.Table == "SolariteChest" && l.ObjectName == "SolariteSledge" && l.Weight == 0.024f)
                    && loot.Any(l => l.Table == "ReluciteChest" && l.ObjectName == "ReluciteSledge" && l.Weight == 0.04f)
            );
            CheckSlotPlanner();
            CheckFixedObjectIds();
            return failures == 0 ? 0 : 1;
        }
    }
}
