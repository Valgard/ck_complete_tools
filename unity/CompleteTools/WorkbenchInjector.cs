using System;
using System.Collections.Generic;
using UnityEngine;

namespace CompleteTools
{
    /// <summary>
    /// Applies <see cref="SlotPlanner"/> to each station's <c>CraftingAuthoring.canCraftObjects</c>.
    /// Call from <c>IMod.Init</c>, after the data blocks have loaded and before conversion.
    /// </summary>
    public static class WorkbenchInjector
    {
        public static void ApplyAll(bool lootToolsOn)
        {
            foreach (var plan in ToolCatalog.Stations)
            {
                // Tracer bullet: only the Relucite Smithing Table for now. Task 9 removes this filter.
                if (plan.Station != "VoidAltarWorkbench")
                    continue;

                try
                {
                    Apply(plan, lootToolsOn);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[CompleteTools] {plan.Station}: {e}");
                }
            }
        }

        private static void Apply(StationPlan plan, bool lootToolsOn)
        {
            if (!Enum.TryParse(plan.Station, out ObjectID station))
            {
                Debug.LogError($"[CompleteTools] {plan.Station}: no such ObjectID, skipping the station");
                return;
            }

            var authoring = GetAuthoringPrefab(station);
            if (authoring == null)
            {
                Debug.LogError($"[CompleteTools] {plan.Station}: no authoring prefab, skipping the station");
                return;
            }
            if (!authoring.TryGetComponent(out CraftingAuthoring crafting))
            {
                Debug.LogError($"[CompleteTools] {plan.Station}: prefab '{authoring.name}' has no CraftingAuthoring, skipping the station");
                return;
            }

            var list = crafting.canCraftObjects;
            var current = new List<SlotState>(list.Count);
            foreach (var slot in list)
            {
                bool placeholder = slot.objectID == ObjectID.None && string.IsNullOrEmpty(slot.moddedObjectID);
                current.Add(new SlotState(placeholder, slot.objectID != ObjectID.None ? slot.objectID.ToString() : slot.moddedObjectID));
            }

            var result = SlotPlanner.Plan(plan, current, lootToolsOn);
            // Each error already starts with the station name.
            foreach (var error in result.Errors)
                Debug.LogError($"[CompleteTools] {error}");
            if (result.StationSkipped)
                return;

            foreach (var write in result.Writes)
            {
                var craftable = ToCraftable(plan.Station, write);
                while (list.Count < write.Index)
                    list.Add(default);
                if (write.Index < list.Count)
                    list[write.Index] = craftable;
                else
                    list.Add(craftable);
            }
            Debug.Log($"[CompleteTools] {plan.Station}: {result.Writes.Count} slots written, the list has {list.Count} entries");
        }

        /// <summary>The entry for one write; an item that cannot be resolved becomes a placeholder, so the layout holds.</summary>
        private static CraftingAuthoring.CraftableObject ToCraftable(string station, SlotWrite write)
        {
            if (write.Item == null)
                return default;

            if (write.IsVanilla)
            {
                if (Enum.TryParse(write.Item, out ObjectID id))
                    return new CraftingAuthoring.CraftableObject { objectID = id, amount = 1 };
                Debug.LogError($"[CompleteTools] {station}: no such ObjectID {write.Item}, leaving slot {write.Index} empty");
                return default;
            }

            if (!ItemRegistration.IsRegistered(write.Item))
            {
                Debug.LogWarning($"[CompleteTools] {station}: {write.Item} is not registered, leaving slot {write.Index} empty");
                return default;
            }

            return new CraftingAuthoring.CraftableObject
            {
                objectID = ObjectID.None,
                moddedObjectID = write.Item,
                amount = 1,
            };
        }

        /// <summary>
        /// The authoring GameObject of a vanilla object. Since 1.3 the data block's own prefab is the
        /// authoring object (as in <c>caveling-divining-rod</c>'s <c>GetAuthoringPrefab</c>).
        /// </summary>
        private static GameObject GetAuthoringPrefab(ObjectID objectID)
        {
            var blocks = ScriptableData.GetDataBlocks<EntityAuthoringDataBlock>();
            if (blocks == null)
                return null;
            foreach (var block in blocks)
            {
                if (block == null || block.prefab == null)
                    continue;
                var info = block.prefab.GetComponent<IEntityMonoBehaviourData>()?.ObjectInfo;
                if (info != null && info.objectID == objectID)
                    return block.prefab;
            }
            return null;
        }
    }
}
