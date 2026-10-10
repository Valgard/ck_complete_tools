using CoreLib;
using CoreLib.Submodule.LootDrop;

namespace CompleteTools
{
    /// <summary>Adds the loot-only hammers to the vanilla loot tables named by <see cref="ToolCatalog.Loot"/>.</summary>
    public static class LootRegistration
    {
        // Dev-flag build only: makes a drop likely enough to see within one play session.
        private const float FixtureWeightFactor = 50f;

        /// <summary>
        /// Call from <c>IMod.EarlyInit</c>, after <see cref="ItemRegistration.RegisterAll"/>: only registered tools
        /// get a drop. CoreLib applies the edit at the loot table conversion and resolves each
        /// name to an ObjectID then, so <see cref="ObjectIdSeeder.SeedAll"/> having run first is not required for
        /// correctness but keeps the logged ids the fixed ones.
        /// </summary>
        public static void RegisterAll()
        {
            CoreLibMod.LoadSubmodule(typeof(LootDropModule));

            float factor = DevFlags.Is("TestFixtures") ? FixtureWeightFactor : 1f;
            foreach (var drop in ToolCatalog.Loot)
            {
                // CoreLib resolves an unknown name to ObjectID.None and adds that entry anyway, which rolls into
                // nothing and dilutes the table's real drops. Call after ItemRegistration.RegisterAll.
                if (!ItemRegistration.IsRegistered(drop.ObjectName))
                {
                    UnityEngine.Debug.LogError($"[CompleteTools] {drop.ObjectName} is not registered; not adding it to loot table {drop.Table}");
                    continue;
                }

                if (!System.Enum.TryParse(drop.Table, out LootTableID table))
                {
                    UnityEngine.Debug.LogError($"[CompleteTools] Unknown loot table {drop.Table}; {drop.ObjectName} will not drop there");
                    continue;
                }

                // Never guaranteed: the guaranteed list is rolled by an accumulated chance computed before this edit,
                // so an appended entry would never be reached.
                LootDropModule.AddNewDrop(table, new DropTableInfo(drop.ObjectName, 1, drop.Weight * factor, false));
            }
        }
    }
}
