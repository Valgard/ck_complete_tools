using System.Collections.Generic;

namespace CompleteTools
{
    /// <summary>What sits in one slot of a workbench list. A placeholder is objectID None with an empty moddedObjectID.</summary>
    public readonly struct SlotState
    {
        public bool IsPlaceholder { get; }

        public string Occupant { get; }

        public SlotState(bool isPlaceholder, string occupant)
        {
            IsPlaceholder = isPlaceholder;
            Occupant = occupant;
        }
    }

    /// <summary>One slot to write. A null Item writes a placeholder; an Index at or beyond the current length appends.</summary>
    public sealed class SlotWrite
    {
        public int Index { get; }

        public string Item { get; }

        public bool IsVanilla { get; }

        public SlotWrite(int index, string item, bool isVanilla)
        {
            Index = index;
            Item = item;
            IsVanilla = isVanilla;
        }
    }

    public sealed class PlanResult
    {
        public IReadOnlyList<SlotWrite> Writes { get; }

        public IReadOnlyList<string> Errors { get; }

        public bool StationSkipped { get; }

        public PlanResult(IReadOnlyList<SlotWrite> writes, IReadOnlyList<string> errors, bool stationSkipped)
        {
            Writes = writes;
            Errors = errors;
            StationSkipped = stationSkipped;
        }
    }

    /// <summary>Decides which slots of a workbench list to write, without touching the game.</summary>
    public static class SlotPlanner
    {
        /// <summary>The pool extender's ceiling on windows per station.</summary>
        public const int MaxWindows = 5;

        /// <summary>
        /// Recipe slots per crafting window: the stride of <c>SimpleCraftingUIContainer.ShowCraftingUI</c>
        /// (Pug.Other:339027, :339040 on 1.3.0.6).
        /// </summary>
        public const int WindowSize = 6;

        private static int RoundUpToWindow(int count) => (count + WindowSize - 1) / WindowSize * WindowSize;

        public static PlanResult Plan(StationPlan plan, IReadOnlyList<SlotState> current, bool lootToolsOn)
        {
            var writes = new List<SlotWrite>();
            var errors = new List<string>();

            // Where the vanilla plan's first real item sits; Window entries keep their spacing relative to it.
            int firstItem = int.MaxValue;
            foreach (var entry in plan.Entries)
            {
                if (entry.Placement == Placement.Window && entry.Item != null && entry.Index < firstItem)
                    firstItem = entry.Index;
            }

            int boundary = RoundUpToWindow(current.Count);
            bool paddingWritten = false;

            foreach (var entry in plan.Entries)
            {
                string item = entry.Gate == Gate.LootToolsSetting && !lootToolsOn ? null : entry.Item;

                if (entry.Placement == Placement.Gap)
                {
                    if (entry.Index >= current.Count)
                    {
                        // Gated off: nothing would be written here anyway, so a slot past the end is no error.
                        if (entry.Item != null && item == null)
                            continue;
                        errors.Add(plan.Station + ": slot " + entry.Index + " does not exist, the list has " + current.Count + " entries");
                    }
                    else if (!current[entry.Index].IsPlaceholder)
                    {
                        // Gated off: nothing would be written here anyway, so another mod's item in the slot is no error.
                        if (entry.Item != null && item == null)
                            continue;
                        errors.Add(
                            plan.Station
                                + ": slot "
                                + entry.Index
                                + " is occupied by "
                                + current[entry.Index].Occupant
                                + ", skipping "
                                + (entry.Item ?? "padding")
                        );
                    }
                    else
                        writes.Add(new SlotWrite(entry.Index, item, entry.IsVanilla));
                    continue;
                }

                // Padding is recomputed from the current length, not taken from the vanilla plan.
                if (entry.Item == null)
                    continue;

                if (!paddingWritten)
                {
                    for (int i = current.Count; i < boundary; i++)
                        writes.Add(new SlotWrite(i, null, false));
                    paddingWritten = true;
                }

                writes.Add(new SlotWrite(boundary + (entry.Index - firstItem), item, entry.IsVanilla));
            }

            // A window of placeholders still shows as an empty window in game (setting off: Wood, Tin, Iron,
            // Scarlet), so placeholders past the list's current end and past the last written item are
            // dropped. Items keep their indices; only trailing padding goes.
            int keepUpTo = current.Count - 1;
            foreach (var write in writes)
            {
                if (write.Item != null && write.Index > keepUpTo)
                    keepUpTo = write.Index;
            }
            writes.RemoveAll(w => w.Item == null && w.Index > keepUpTo);

            int last = -1;
            foreach (var write in writes)
            {
                if (write.Index > last)
                    last = write.Index;
            }

            if (last >= MaxWindows * WindowSize)
            {
                int windows = last / WindowSize + 1;
                return new PlanResult(
                    new SlotWrite[0],
                    new[] { plan.Station + ": would need " + windows + " windows, the limit is " + MaxWindows + ", skipping the station" },
                    true
                );
            }

            return new PlanResult(writes, errors, false);
        }
    }
}
