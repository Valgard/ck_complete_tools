using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CompleteTools
{
    /// <summary>
    /// The two always-on corrections to vanilla items: the Galaxite Sledge Hammer's recipe gains
    /// 20 Coral Wood Plank, and the Galaxite Shovel reaches 4x4.
    ///
    /// Both edit the vanilla <c>ObjectInfo</c> right before <c>PugDatabasePostConverter.PostConvert</c>
    /// copies it into the database blob (<c>prefabTileSize</c> at Pug.Other:3785, the recipe at
    /// :3791-3797). For a vanilla prefab <c>ObjectInfo</c> is the serialized field itself
    /// (<c>EntityMonoBehaviourData</c>, Pug.ECS.Authoring:1817), so the edit also reaches the managed
    /// <c>PugDatabase</c>, which holds the same instance. Salvage reads the recipe from the blob
    /// (Pug.Other:429884-429890), and the size cycle reads only <c>prefabTileSize</c> from the blob
    /// (Pug.Other:342330-342352); <c>ResizableTileSizeCD</c> carries nothing but StartOnSmallestSize.
    ///
    /// PostConvert runs once per converted world, on client and dedicated server alike, against
    /// the same persistent prefab, so both edits are absolute and idempotent. Nothing is written to
    /// disk: removing the mod reverts both.
    /// </summary>
    public static class VanillaTweaks
    {
        private const int PlankAmount = 20;

        private static bool reportedMissing;

        public static void Apply()
        {
            var blocks = ScriptableData.GetDataBlocks<EntityAuthoringDataBlock>();
            // Vanilla returns without building the database in this case (Pug.Other:3720), so there is nothing to edit.
            if (blocks == null || blocks.Count == 0)
                return;

            bool sledgeFound = false;
            bool shovelFound = false;
            foreach (var block in blocks)
            {
                if (block == null || block.prefab == null)
                    continue;
                var info = block.prefab.GetComponent<IEntityMonoBehaviourData>()?.ObjectInfo;
                if (info == null)
                    continue;

                if (info.objectID == ObjectID.GalaxiteSledge)
                {
                    sledgeFound = true;
                    AddPlanks(info);
                }
                else if (info.objectID == ObjectID.GalaxiteShovel)
                {
                    shovelFound = true;
                    WidenShovel(info);
                }
            }

            if (reportedMissing)
                return;
            if (!sledgeFound)
                Debug.LogError("[CompleteTools] GalaxiteSledge: no vanilla prefab found, its recipe stays unchanged");
            if (!shovelFound)
                Debug.LogError("[CompleteTools] GalaxiteShovel: no vanilla prefab found, its size stays unchanged");
            reportedMissing = !sledgeFound || !shovelFound;
        }

        private static void AddPlanks(ObjectInfo info)
        {
            if (info.requiredObjectsToCraft == null)
                info.requiredObjectsToCraft = new List<CraftingObject>();
            foreach (var material in info.requiredObjectsToCraft)
            {
                if (material != null && material.objectID == ObjectID.CoralPlank)
                    return;
            }
            info.requiredObjectsToCraft.Add(new CraftingObject { objectID = ObjectID.CoralPlank, amount = PlankAmount });
            Debug.Log($"[CompleteTools] GalaxiteSledge: recipe gains {PlankAmount} CoralPlank");
        }

        private static void WidenShovel(ObjectInfo info)
        {
            var size = new Vector2Int(4, 4);
            if (info.prefabTileSize == size)
                return;
            var old = info.prefabTileSize;
            info.prefabTileSize = size;
            Debug.Log($"[CompleteTools] GalaxiteShovel: size {old.x}x{old.y} -> {size.x}x{size.y}");
        }
    }

    /// <summary>
    /// Runs <see cref="VanillaTweaks.Apply"/> just before the database blob is built. Managed code, no
    /// Burst involved. PostConvert is called for every converted object; only the one carrying
    /// <c>PugDatabaseAuthoring</c> builds the database (Pug.Other:3711), so the same guard comes first.
    /// </summary>
    [HarmonyPatch(typeof(PugDatabasePostConverter), nameof(PugDatabasePostConverter.PostConvert))]
    internal static class VanillaTweaksPatch
    {
        [HarmonyPrefix]
        private static void Prefix(GameObject authoring)
        {
            if (authoring == null || !authoring.TryGetComponent<PugDatabaseAuthoring>(out _))
                return;
            // A throw here would abort the database build itself.
            try
            {
                VanillaTweaks.Apply();
            }
            catch (Exception e)
            {
                Debug.LogError($"[CompleteTools] VanillaTweaks: {e}");
            }
        }
    }
}
