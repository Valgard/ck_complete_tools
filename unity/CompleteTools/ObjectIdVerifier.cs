using System.Linq;
using PugMod;
using UnityEngine;

namespace CompleteTools
{
    /// <summary>
    /// Once per process, after the database conversion: checks that the converted database really holds each
    /// registered tool under its fixed id, alone, and logs the ObjectID of every tool that passes.
    /// </summary>
    public static class ObjectIdVerifier
    {
        private const float NotReadyWarningSeconds = 120f;

        private static bool _done;
        private static bool _warnedNotReady;
        private static float _firstPoll = -1f;

        /// <summary>Call every frame from <c>IMod.Update</c>; does nothing once the check has run.</summary>
        public static void Poll()
        {
            if (_done)
                return;
            if (_firstPoll < 0f)
                _firstPoll = Time.realtimeSinceStartup;

            // ObjectIDLookup cannot serve as the readiness signal or the evidence: it holds our seeds from EarlyInit
            // on, and the conversion only TryAdds to it. ObjectProperties is assigned once the conversion is done
            // (a dedicated server converts after Init), and its "name" entries sit at the index the converter used.
            var properties = API.Authoring.ObjectProperties;
            if (properties == null)
            {
                if (!_warnedNotReady && Time.realtimeSinceStartup - _firstPoll > NotReadyWarningSeconds)
                {
                    _warnedNotReady = true;
                    Debug.LogWarning(
                        $"[CompleteTools] Object database not ready after {NotReadyWarningSeconds:0} s; ObjectIDs not verified yet, still waiting"
                    );
                }
                return;
            }
            _done = true;

            var lookup = ObjectIdSeeder.Lookup();
            var holders = lookup?.ToLookup(pair => pair.Value, pair => pair.Key);
            foreach (var name in ItemRegistration.RegisteredNames)
            {
                var id = API.Authoring.GetObjectID(name);
                if (id == ObjectID.None)
                {
                    Debug.LogError($"[CompleteTools] {name} has no ObjectID after the database conversion");
                    continue;
                }

                bool ok = true;
                if (FixedObjectIds.ByName.TryGetValue(name, out int fixedId) && (int)id != fixedId)
                {
                    ok = false;
                    Debug.LogError($"[CompleteTools] ObjectID {name} = {(int)id}, not its fixed {fixedId}; client and server may disagree");
                }

                if (!properties.TryGetPropertyString(id, "name", out string converted))
                {
                    ok = false;
                    Debug.LogError($"[CompleteTools] The converted database has no object under ObjectID {(int)id}; {name} was converted elsewhere");
                }
                else if (converted != name)
                {
                    ok = false;
                    Debug.LogError($"[CompleteTools] The converted database holds {converted} under ObjectID {(int)id}, not {name}");
                }

                if (!VerifyRecipe(name, id))
                    ok = false;

                // A collision is otherwise silent: the database merges duplicate ObjectIDs and their properties overwrite each other.
                if (holders != null)
                {
                    foreach (var other in holders[id].Where(n => n != name))
                    {
                        ok = false;
                        Debug.LogError($"[CompleteTools] ObjectID {(int)id} of {name} is also held by {other}; the two objects collide");
                    }
                }

                // Printed only for an id the converted database confirms, so the client and server logs can differ.
                if (ok)
                    Debug.Log($"[CompleteTools] ObjectID {name} = {(int)id}");
            }
        }

        // The managed snapshot is what other mods (Item Browser) read; it is built before the conversion.
        private static bool VerifyRecipe(string name, ObjectID id)
        {
            var info = PugDatabase.GetObjectInfo(id);
            if (info == null)
            {
                Debug.LogError($"[CompleteTools] {name} (ObjectID {(int)id}) is missing from the managed object database");
                return false;
            }
            if (info.requiredObjectsToCraft == null)
                return true;

            bool ok = true;
            foreach (var ingredient in info.requiredObjectsToCraft)
            {
                if (ingredient.objectID == ObjectID.None)
                {
                    ok = false;
                    Debug.LogError($"[CompleteTools] {name}: the managed database holds a recipe ingredient with ObjectID None");
                }
                else if (PugDatabase.GetObjectInfo(ingredient.objectID) == null)
                {
                    ok = false;
                    Debug.LogError($"[CompleteTools] {name}: recipe ingredient {ingredient.objectID} has no entry in the managed database");
                }
            }
            return ok;
        }
    }
}
