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
        private bool stationsInjected;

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

                // The pre-conversion database snapshot resolves recipe ingredients by name, so they must be mapped too.
                ObjectIdSeeder.SeedIngredients(ItemRegistration.Prefabs);

                // CoreLib resolves the names to ObjectIDs at the loot table conversion, after the seeds above.
                LootRegistration.RegisterAll();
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
                if (!stationsInjected)
                {
                    stationsInjected = true;
                    // Not in Init: another mod's Init may still fill a placeholder or append to the same
                    // station list (caveling-divining-rod does at the Iron Workbench), and the loader's Init
                    // order is not ours to choose. It calls every mod's Init before any mod's Update in the
                    // same frame (PugMod.Loader:1216-1217), so the first Update sees all of them. The world
                    // conversion follows later (StartEcs on world entry on a client, from SceneHandler on a
                    // dedicated server, DedicatedServer Pug.Other:378883, :378888); a startup conversion
                    // (ECSManager.Init) has already run by then, which is why the PostConvert prefix is idempotent.
                    WorkbenchInjector.ApplyAll(Settings.LootToolsCraftable);
                }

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
