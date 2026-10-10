using ModSettingsMenu.Settings;
using PugMod;
using UnityEngine;

namespace CompleteTools
{
    /// <summary>
    /// The mod's single setting, declared through Mod Settings Menu (v1 API).
    /// </summary>
    public static class Settings
    {
        private static SettingHandle<bool> _lootToolsCraftable;

        /// <summary>
        /// Whether the loot-only tools are craftable. False until <see cref="Register"/> has
        /// succeeded, and when binding failed.
        /// </summary>
        public static bool LootToolsCraftable => _lootToolsCraftable != null && _lootToolsCraftable.Value;

        /// <summary>
        /// Declares the section. The value is read once, by <see cref="WorkbenchInjector"/> on the first
        /// <c>IMod.Update</c>, and the world conversion then bakes the edited workbench lists. Binding in
        /// <c>IMod.Init</c> would be early enough for that; <c>EarlyInit</c> is used because it is also early
        /// enough for a read during the startup conversion, which runs between EarlyInit and Init.
        /// </summary>
        public static void Register(IMod mod)
        {
            try
            {
                ModSettings
                    .Section(mod)
                    .Hint("Hammers, Garden Trowel and Hand Drills at the workbench. Takes effect after a restart.")
                    .Toggle(out _lootToolsCraftable, "lootToolsCraftable", false)
                    .RequiresRestart()
                    .Build();
            }
            catch (System.Exception e)
            {
                _lootToolsCraftable = null;
                Debug.LogError($"[CompleteTools] Settings.Register: {e}");
            }
        }
    }
}
