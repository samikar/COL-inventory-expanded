using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using System;
using System.IO;

namespace InventoryExpanded
{
    [HarmonyPatch]
    [BepInPlugin("col.inventoryexpanded", "Inventory Expanded", "0.7.4")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private readonly Harmony patches = new Harmony("col.inventoryexpanded");
        private static ManualLogSource log;
        private static string previousPage;
        private static bool observed;
        private static string trace;

        private void Awake()
        {
            log = Logger;
            trace = Path.Combine(Paths.BepInExRootPath, "InventoryExpanded.log");
            try
            {
                patches.PatchAll(typeof(Plugin));
                patches.PatchAll(typeof(FilterKeyboard));
                patches.PatchAll(typeof(PlayerShortcuts));
                patches.PatchAll(typeof(GridRenderer));
                patches.PatchAll(typeof(GridSelection));
                patches.PatchAll(typeof(GridControls));
                VerifyPostfix(nameof(UIController.ToggleInventory));
                VerifyPostfix(nameof(UIController.PopulateSharedInventory));
                Report("Inventory Expanded loaded. Both inventory hooks registered.");
            }
            catch (Exception error)
            {
                patches.UnpatchSelf();
                Logger.LogError(error);
                return;
            }

            try
            {
                patches.PatchAll(typeof(EquipmentSpellLocks));
                Report("Equipment spell lock fix registered.");
            }
            catch (Exception error)
            {
                Logger.LogWarning($"Could not register equipment spell lock fix. Inventory hooks remain active. {error}");
            }

            try
            {
                patches.PatchAll(typeof(ForgeFilters));
                patches.PatchAll(typeof(LeaveForge));
                ForgeFilters.Enabled = true;
                Report("Forge inventory filtering registered.");
            }
            catch (Exception error)
            {
                Logger.LogWarning($"Forge filters disabled. {error}");
            }

            try
            {
                patches.PatchAll(typeof(CombatShortcuts));
                CombatShortcuts.Enabled = true;
                Report("Combat inventory filtering registered.");
            }
            catch (Exception error)
            {
                Logger.LogWarning($"Combat filters disabled. {error}");
            }
        }

        // Static callbacks should survive destruction of the loader object during scene changes.
        private void OnDestroy() => Report("Plugin object destroyed");

        private static void Report(string message)
        {
            if (trace != null)
            {
                try { File.AppendAllText(trace, $"{DateTime.Now:s} {message}{Environment.NewLine}"); }
                catch (Exception error)
                {
                    trace = null;
                    log.LogWarning(error.Message);
                }
            }
            log.LogInfo(message);
        }

        private void VerifyPostfix(string name)
        {
            var target = AccessTools.Method(typeof(UIController), name, Type.EmptyTypes);
            var info = Harmony.GetPatchInfo(target);
            if (info != null)
                foreach (var patch in info.Postfixes)
                    if (patch.owner == patches.Id) return;
            throw new InvalidOperationException($"Missing postfix on UIController.{name}");
        }

        [HarmonyPostfix, HarmonyPatch(typeof(UIController), nameof(UIController.ToggleInventory))]
        private static void AfterToggle(UIController __instance)
        {
            try { FilterPanel.Sync(__instance); }
            catch (Exception error) { log.LogError(error); }
            previousPage = null;
            Report($"ToggleInventory: inventoryToggle={__instance.inventoryToggle}");
        }

        [HarmonyPostfix, HarmonyPatch(typeof(UIController), nameof(UIController.PopulateSharedInventory))]
        private static void AfterRefresh(UIController __instance)
        {
            try
            {
                var ui = __instance;
                FilterPanel.Sync(ui);
                if (FilterPanel.Current != null) return;
                if (!observed)
                {
                    observed = true;
                    Report("First PopulateSharedInventory callback");
                }
                var party = ui.partyController;
                if (party == null || party.inventoryItems == null || ui.ItemInvSlot == null ||
                    SceneController.sceneController == null || SceneController.sceneController.inMenu)
                    return;

                var items = party.inventoryItems;
                int start = party.itemStartNum;
                if (start < 0 || start > items.Count) return;
                int occupied = 0;
                string sample = "none";
                for (int slot = 0; slot < ui.inventorySlots && slot < ui.ItemInvSlot.Count &&
                    start + slot < items.Count; slot++)
                {
                    var item = items[start + slot];
                    if (item == null || item.prefabName == "blank_item" || ui.ItemInvSlot[slot] == null)
                        continue;
                    if (occupied++ == 0)
                        sample = $"slot {slot} -> index {start + slot}, stack={item.numberInStack}";
                }

                string page = $"PopulateSharedInventory: start={start}, entries={items.Count}, " +
                    $"slots={ui.inventorySlots}, occupied={occupied}, sample={sample}";
                if (page == previousPage) return;
                previousPage = page;
                Report(page);
            }
            catch (Exception error)
            {
                const string failed = "Inventory snapshot failed";
                if (previousPage != failed) log.LogWarning($"{failed}: {error}");
                previousPage = failed;
            }
        }
    }
}
