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

                // Must precede the database conversion, which numbers every object it finds unmapped.
                ObjectIdSeeder.SeedAll(ItemRegistration.RegisteredNames);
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

        public void Update()
        {
            try
            {
                // Modded ObjectIDs must match between client and server (crafting sends the ObjectID).
                ObjectIdVerifier.Poll();
            }
            catch (Exception e)
            {
                Debug.LogError($"[CompleteTools] Update: {e}");
            }
        }
    }
}
