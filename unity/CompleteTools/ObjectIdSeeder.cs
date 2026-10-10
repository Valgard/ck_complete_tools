using System;
using System.Collections.Generic;
using PugMod;
using UnityEngine;

namespace CompleteTools
{
    /// <summary>Puts each registered tool's <see cref="FixedObjectIds"/> value into the game's name-to-ObjectID lookup.</summary>
    public static class ObjectIdSeeder
    {
        /// <summary>The game's lookup, or null (logged) if the authoring API is not the expected type.</summary>
        public static Dictionary<string, ObjectID> Lookup()
        {
            var lookup = (API.Authoring as ModAPIAuthoring)?.ObjectIDLookup;
            if (lookup == null)
                Debug.LogError("[CompleteTools] API.Authoring is not a ModAPIAuthoring; ObjectIDs cannot be fixed and may differ between client and server");
            return lookup;
        }

        /// <summary>Call from <c>IMod.EarlyInit</c>, after the data blocks are registered and before the database conversion.</summary>
        public static void SeedAll(IEnumerable<string> registeredNames)
        {
            // The conversion counter numbers modded objects in database order, which other mods' random-address
            // blocks reshuffle per process, so client and server would disagree. An id already in this lookup
            // becomes the object's preferred index and bypasses the counter.
            var lookup = Lookup();
            if (lookup == null)
                return;

            foreach (var name in registeredNames)
            {
                if (!FixedObjectIds.ByName.TryGetValue(name, out int fixedId))
                {
                    Debug.LogError($"[CompleteTools] {name} has no fixed ObjectID; it is not in the catalogue");
                    continue;
                }
                var id = (ObjectID)fixedId;

                if (lookup.TryGetValue(name, out var existing))
                {
                    if (existing != id)
                        Debug.LogError(
                            $"[CompleteTools] {name} is already mapped to ObjectID {(int)existing}, not its fixed {fixedId}; client and server may disagree"
                        );
                    continue;
                }

                // Only other mods' seeds are in the lookup this early; ObjectIdVerifier catches counter-assigned clashes.
                // On a clash the id is NOT seeded. Seeding it would merge both objects in the database and break the
                // other mod's item as well, in every game. Left to the counter, our item keeps working and risks a
                // client/server mismatch only, which ObjectIdVerifier then reports.
                string holder = null;
                foreach (var pair in lookup)
                {
                    if (pair.Value == id)
                    {
                        holder = pair.Key;
                        break;
                    }
                }
                if (holder != null)
                {
                    Debug.LogError(
                        $"[CompleteTools] ObjectID {fixedId} for {name} is already seeded for {holder}; not seeding it, so the game numbers it and client and server may disagree"
                    );
                    continue;
                }

                lookup[name] = id;
            }
        }

        /// <summary>
        /// Maps each vanilla ingredient name of the prefabs' recipes to its ObjectID. The game snapshots every block
        /// prefab's ObjectInfo into the managed database before the conversion has added the vanilla names to the
        /// lookup, and resolves ingredients by name there, so an unmapped one is stored as ObjectID.None. The value
        /// seeded is the one the converter would add later, so it cannot conflict. Call after <see cref="SeedAll"/>.
        /// </summary>
        public static void SeedIngredients(IEnumerable<ObjectAuthoring> prefabs)
        {
            var lookup = Lookup();
            if (lookup == null)
                return;

            foreach (var prefab in prefabs)
            {
                var item = prefab.GetComponent<InventoryItemAuthoring>();
                if (item == null || item.requiredObjectsToCraft == null)
                    continue;

                foreach (var ingredient in item.requiredObjectsToCraft)
                {
                    string name = ingredient.objectName;
                    if (string.IsNullOrEmpty(name))
                    {
                        Debug.LogError($"[CompleteTools] {prefab.objectName}: a recipe ingredient has no object name; its recipe would be unresolved");
                        continue;
                    }
                    if (lookup.ContainsKey(name))
                        continue;
                    if (Enum.TryParse(name, out ObjectID id) && id != ObjectID.None)
                        lookup.Add(name, id);
                    else
                        Debug.LogError($"[CompleteTools] {prefab.objectName}: ingredient {name} is not a known ObjectID; its recipe would be unresolved");
                }
            }
        }
    }
}
