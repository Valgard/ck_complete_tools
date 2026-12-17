using System.Collections.Generic;
using CoreLib;
using CoreLib.Submodule.Entity;
using CoreLib.Submodule.EquipmentSlot;
using PugMod;
using UnityEngine;

namespace CompleteTools
{
    /// <summary>
    /// Puts the mod's tool prefabs into the object database: one runtime
    /// <see cref="EntityAuthoringDataBlock"/> per <see cref="ToolCatalog.NewTools"/> entry.
    /// Every entry ships a prefab; one that is not found is logged as an error and skipped.
    /// </summary>
    public static class ItemRegistration
    {
        private static readonly HashSet<string> Registered = new HashSet<string>();
        private static readonly List<ObjectAuthoring> RegisteredPrefabs = new List<ObjectAuthoring>();

        /// <summary>The prefabs that got a data block, for resolving their recipe ingredients.</summary>
        public static IEnumerable<ObjectAuthoring> Prefabs => RegisteredPrefabs;

        /// <summary>Whether <paramref name="objectName"/> got a data block, so a recipe may name it.</summary>
        public static bool IsRegistered(string objectName) => Registered.Contains(objectName);

        /// <summary>The object names that got a data block.</summary>
        public static IEnumerable<string> RegisteredNames => Registered;

        /// <summary>
        /// Call from <c>IMod.EarlyInit</c>: runtime data blocks are refused once ScriptableData has
        /// started loading.
        /// </summary>
        public static void RegisterAll(LoadedMod mod)
        {
            CoreLibMod.LoadSubmodule(typeof(EntityModule));

            // ModToolSizeAuthoring (the hoes' and shovels' tile size) is applied by this module's
            // ObjectAuthoringToObjectInfo postfix; without it every new tool works on 1x1.
            CoreLibMod.LoadSubmodule(typeof(EquipmentSlotModule));

            if (mod == null || mod.Assets == null)
            {
                Debug.LogError("[CompleteTools] Mod assets not available; no tool will exist in game");
                return;
            }

            // The loader's own asset list; a by-name AssetBundle.LoadAsset does not find item prefabs.
            var prefabs = new Dictionary<string, ObjectAuthoring>();
            foreach (var asset in mod.Assets)
            {
                if (asset is GameObject go && go.TryGetComponent(out ObjectAuthoring authoring) && !string.IsNullOrEmpty(authoring.objectName))
                    prefabs[authoring.objectName] = authoring;
            }

            foreach (var tool in ToolCatalog.NewTools)
            {
                if (!prefabs.TryGetValue(tool.ObjectName, out var authoring))
                {
                    // Every catalogue tool ships a prefab, so a missing one is a packaging defect, not a choice.
                    Debug.LogError($"[CompleteTools] No prefab for {tool.ObjectName}; it will not exist in game");
                    continue;
                }

                // A fixed address, not the random-GUID overload: the database bank sorts its blocks
                // by address before converting them, so a per-launch Guid.NewGuid() could let client
                // and dedicated server number the modded ObjectIDs differently. ObjectIdSeeder fixes
                // the ids outright; this keeps our own blocks from adding randomness should seeding fail.
                //
                // overloadExisting must be false: the overload without it makes the block a replacement for the one
                // at that address, and since 1.3.1 a replacement whose target does not exist is dropped without a
                // message (ScriptableData.Initialize). The tool then has no object at all.
                var block = API.DataBlocks.CreateRuntimeInstance<EntityAuthoringDataBlock>(
                    mod.ModId,
                    AddressFor(tool.ObjectName),
                    overloadExisting: false
                );
                block.prefab = authoring.gameObject;
                block.name = tool.ObjectName;
                authoring.authoringRef = block;
                Registered.Add(tool.ObjectName);
                RegisteredPrefabs.Add(authoring);
                Debug.Log($"[CompleteTools] Registered {tool.ObjectName}");
            }
        }

        /// <summary>
        /// A stable, non-empty address per object name: two FNV-1a 64-bit hashes of
        /// <c>"CompleteTools/" + objectName</c> with different offset bases.
        /// <c>string.GetHashCode</c> is not used because it is not guaranteed stable across runtimes or processes.
        /// </summary>
        private static DataBlockAddress AddressFor(string objectName)
        {
            string key = "CompleteTools/" + objectName;
            return new DataBlockAddress(Fnv1a(key, unchecked((long)14695981039346656037UL)), Fnv1a(key, 0x5bd1e9955bd1e995L));
        }

        private static long Fnv1a(string text, long offsetBasis)
        {
            const long prime = 0x100000001b3L;
            long hash = offsetBasis;
            foreach (char c in text)
            {
                hash ^= c;
                hash = unchecked(hash * prime);
            }
            return hash;
        }
    }
}
