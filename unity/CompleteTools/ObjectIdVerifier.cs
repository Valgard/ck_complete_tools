using System.Linq;
using Pug.Properties;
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
            // on, and the conversion only TryAdds to it. ObjectProperties is assigned by the startup conversion in
            // ECSManager.Init (Pug.Other:2560 on 1.3.0.6), and its "name" entries sit at the index the converter
            // used. On 1.3.0.6 that conversion runs before IMod.Init on client and dedicated server alike, so the
            // first poll finds it; polling keeps the check correct on a build that orders it otherwise.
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

            try
            {
                VerifyAll(properties);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[CompleteTools] ObjectID verification aborted; the result is unknown for every tool not logged above: {e}");
            }
        }

        private static void VerifyAll(PropertyLookup.Enum<ObjectID> properties)
        {
            var lookup = ObjectIdSeeder.Lookup();
            var holders = lookup?.ToLookup(pair => pair.Value, pair => pair.Key);
            if (holders == null)
                Debug.LogError("[CompleteTools] ObjectID collision check skipped: the game's ObjectIDLookup is unavailable");

            foreach (var name in ItemRegistration.RegisteredNames)
            {
                try
                {
                    Verify(name, properties, holders);
                }
                catch (System.Exception e)
                {
                    // Without this, the tool's missing ObjectID line would read as a failed check rather than none.
                    Debug.LogError($"[CompleteTools] {name}: ObjectID verification threw; the result is unknown: {e}");
                }
            }
        }

        private static void Verify(string name, PropertyLookup.Enum<ObjectID> properties, ILookup<ObjectID, string> holders)
        {
            var id = API.Authoring.GetObjectID(name);
            if (id == ObjectID.None)
            {
                Debug.LogError($"[CompleteTools] {name} has no ObjectID after the database conversion");
                return;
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
            else if (ok)
            {
                ok = false;
                Debug.LogWarning($"[CompleteTools] {name}: ObjectID {(int)id} not confirmed, the collision check could not run");
            }

            // Printed only for an id the converted database confirms and no other name holds, so the client and
            // server logs can differ.
            if (ok)
                Debug.Log($"[CompleteTools] ObjectID {name} = {(int)id}");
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
