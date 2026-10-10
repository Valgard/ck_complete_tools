using System;
using System.Collections.Generic;
using HarmonyLib;
using I2.Loc;
using UnityEngine;

namespace CompleteTools
{
    /// <summary>
    /// Gives the crafting windows this mod adds a title. A workbench prefab carries one title per
    /// window (<c>CraftingUISettings.titles</c>); a window past the end logs
    /// <c>Missing title for crafting UI window</c> every frame (Pug.Other:370852) and falls back to the default title.
    /// <see cref="CraftingBuilding.GetCraftingUISettings"/> (Pug.Other:318081, declared on the class itself) is
    /// read from <c>CraftingBuildingTitle.Update</c> for every window, every frame, and returns a settings object
    /// shared by all buildings of that kind, so the padded copy is cached and the shared object is never touched.
    /// </summary>
    [HarmonyPatch(typeof(CraftingBuilding), nameof(CraftingBuilding.GetCraftingUISettings))]
    internal static class WindowTitlePatch
    {
        /// <summary>The vanilla term "Tools"/"Werkzeuge", used by the vanilla tool workbenches' own titles.</summary>
        private const string ToolsTerm = "tools";

        /// <summary>Recipe slots per window (<c>SimpleCraftingUI</c>, Pug.Other:339044).</summary>
        private const int SlotsPerWindow = 6;

        private sealed class Entry
        {
            public CraftingBuilding.CraftingUISettings Source;
            public int Windows;
            public CraftingBuilding.CraftingUISettings Padded;
        }

        private static HashSet<ObjectID> _stations;
        private static readonly Dictionary<ObjectID, Entry> Cache = new Dictionary<ObjectID, Entry>();

        [HarmonyPostfix]
        private static void Postfix(CraftingBuilding __instance, CraftingHandler ___craftingHandler, ref CraftingBuilding.CraftingUISettings __result)
        {
            // A throw here would break every crafting window of the game.
            try
            {
                if (__result == null || __instance == null || ___craftingHandler == null)
                    return;
                var id = __instance.objectData.objectID;
                if (!Stations.Contains(id))
                    return;

                var recipes = ___craftingHandler.GetRecipes();
                if (!recipes.IsCreated)
                    return;
                // The list as it is now: another mod may have appended to it, the planner may have trimmed it.
                int windows = (recipes.Length + SlotsPerWindow - 1) / SlotsPerWindow;
                if (__result.titles.Count >= windows)
                    return;

                if (!Cache.TryGetValue(id, out var entry))
                    Cache[id] = entry = new Entry();
                if (entry.Padded == null || !ReferenceEquals(entry.Source, __result) || entry.Windows != windows)
                {
                    var titles = new List<LocalizedString>(__result.titles);
                    // Never replace a title that is there: only the windows past the end get one.
                    while (titles.Count < windows)
                        titles.Add(ToolsTerm);
                    entry.Source = __result;
                    entry.Windows = windows;
                    entry.Padded = new CraftingBuilding.CraftingUISettings(__result.craftingUIBackgroundVariation, titles.ToArray());
                }
                __result = entry.Padded;
            }
            catch (Exception e)
            {
                // Runs per window per frame: a persistent fault is logged once, not every frame.
                FaultLog.Error("WindowTitlePatch", e);
            }
        }

        private static HashSet<ObjectID> Stations
        {
            get
            {
                if (_stations != null)
                    return _stations;
                var set = new HashSet<ObjectID>();
                foreach (var plan in ToolCatalog.Stations)
                    if (Enum.TryParse(plan.Station, out ObjectID id))
                        set.Add(id);
                return _stations = set;
            }
        }
    }
}
