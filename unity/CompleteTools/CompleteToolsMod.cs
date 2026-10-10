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
            // One guard per step: a throw in one must not skip the others. Seeding above all runs for whatever
            // did get registered, or those objects get counter-assigned ids that differ between client and server.

            // Read on the first Update (WorkbenchInjector); EarlyInit also covers a read in the startup conversion.
            Step("Settings", () => Settings.Register(this));

            // Runtime data blocks are refused once ScriptableData has started loading.
            Step("ItemRegistration", () => ItemRegistration.RegisterAll(API.ModLoader.LoadedMods.FirstOrDefault(m => m.Handlers.Contains(this))));

            // Must precede the database conversion, which numbers every object it finds unmapped.
            Step("SeedAll", () => ObjectIdSeeder.SeedAll(ItemRegistration.RegisteredNames));

            // The pre-conversion database snapshot resolves recipe ingredients by name, so they must be mapped too.
            Step("SeedIngredients", () => ObjectIdSeeder.SeedIngredients(ItemRegistration.Prefabs));

            // CoreLib resolves the names to ObjectIDs at the loot table conversion, after the seeds above.
            Step("Loot", LootRegistration.RegisterAll);
        }

        private static void Step(string name, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogError($"[CompleteTools] {name}: {e}");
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
                // Runs every frame: a persistent fault (in ObjectIdVerifier.Poll before it is done) is logged once.
                FaultLog.Error("Update", e);
            }
        }
    }
}
