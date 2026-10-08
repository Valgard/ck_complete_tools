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
        /// Declares the section. Call from <c>IMod.EarlyInit</c>: the value is read at bake time,
        /// which runs after EarlyInit and before Init.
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
