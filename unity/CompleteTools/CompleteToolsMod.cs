using System;
using System.Linq;
using PugMod;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CompleteTools
{
    /// <summary>
    /// Mod bootstrap. The Pugstorm mod loader instantiates this class on game
    /// start and calls the IMod lifecycle methods. Harmony patch classes are
    /// auto-discovered by the loader — there is no PatchAll() call.
    /// </summary>
    public sealed class CompleteToolsMod : IMod
    {
        // Every body is wrapped: the loader reports only the first exception any mod throws.
        public void EarlyInit()
        {
            try
            {
                // Bake-time setting: must be bound before the database conversion.
                Settings.Register(this);

                // Runtime data blocks are refused once ScriptableData has started loading.
                ItemRegistration.RegisterAll(API.ModLoader.LoadedMods.FirstOrDefault(m => m.Handlers.Contains(this)));
            }
            catch (Exception e)
            {
                Debug.LogError($"[CompleteTools] EarlyInit: {e}");
            }
        }

        public void Init()
        {
            try
            {
                WorkbenchInjector.ApplyAll(Settings.LootToolsCraftable);
                Debug.Log("[CompleteTools] Mod initialized.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[CompleteTools] Init: {e}");
            }
        }

        public void ModObjectLoaded(Object obj)
        {
            try { }
            catch (Exception e)
            {
                Debug.LogError($"[CompleteTools] ModObjectLoaded: {e}");
            }
        }

        public void Shutdown()
        {
            try { }
            catch (Exception e)
            {
                Debug.LogError($"[CompleteTools] Shutdown: {e}");
            }
        }

        // Modded ObjectIDs must match between client and server (crafting sends the ObjectID), so log them once for comparison.
        // They exist only after the database conversion fills ObjectIDLookup, which is after Init/ModObjectLoaded, so poll from Update.
        private bool _idsLogged;
        private float _firstIdCheck = -1f;

        private void LogResolvedIds()
        {
            if (_idsLogged)
                return;
            if (_firstIdCheck < 0f)
                _firstIdCheck = Time.realtimeSinceStartup;

            var ids = ItemRegistration.RegisteredNames.ToDictionary(n => n, n => API.Authoring.GetObjectID(n));
            bool allResolved = ids.Values.All(id => id != ObjectID.None);
            // Give up waiting after a minute so an unresolvable item is reported instead of never logged.
            if (!allResolved && Time.realtimeSinceStartup - _firstIdCheck < 60f)
                return;

            _idsLogged = true;
            foreach (var pair in ids)
            {
                Debug.Log(
                    pair.Value == ObjectID.None
                        ? $"[CompleteTools] ObjectID {pair.Key} = None (unresolved)"
                        : $"[CompleteTools] ObjectID {pair.Key} = {(int)pair.Value}"
                );
            }
        }

        public void Update()
        {
            try
            {
                LogResolvedIds();
            }
            catch (Exception e)
            {
                Debug.LogError($"[CompleteTools] Update: {e}");
            }
        }
    }
}
