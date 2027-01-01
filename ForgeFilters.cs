using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace InventoryExpanded
{
    [HarmonyPatch]
    internal static class ForgeFilters
    {
        internal static bool Enabled;

        // The services picker also sets servicing. Only the actual forge activates
        // service button 2, even before a weapon or piece of armor is selected.
        internal static bool IsOpen(UIController ui) =>
            Enabled && ui.servicing && !ui.shopping && !ui.training && !ui.brewing &&
            ui.serviceButtons != null && ui.serviceButtons.Count > 2 &&
            ui.serviceButtons[2] != null && ui.serviceButtons[2].gameObject.activeInHierarchy;

        [HarmonyPostfix, HarmonyPatch(typeof(UIController), nameof(UIController.ServicesToggle))]
        private static void Enter(UIController __instance)
        {
            if (IsOpen(__instance)) FilterPanel.Sync(__instance);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(ForgeController), nameof(ForgeController.ForgeItem))]
        private static bool BeforeForge()
        {
            var panel = FilterPanel.Current;
            if (!Enabled || panel == null) return true;
            try { return panel.PrepareForge(); }
            catch (Exception error)
            {
                Debug.LogException(error);
                return false;
            }
        }

        internal static int NativeSlot(List<ItemBase> items, ItemBase item, int mapped, int size)
        {
            if (size <= 0 || item == null || mapped < 0 || mapped >= items.Count ||
                !ReferenceEquals(items[mapped], item)) return -1;
            return mapped % size;
        }
    }

    [HarmonyPatch]
    internal static class LeaveForge
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var name in new[] { nameof(UIController.BuySellToggle), nameof(UIController.CloseShop),
                nameof(UIController.ServicesToggleProxy), nameof(UIController.ServicesToggle),
                nameof(UIController.TrainSkillSetup), nameof(UIController.BrewToggle) })
                yield return AccessTools.Method(typeof(UIController), name);
        }

        private static void Prefix(UIController __instance)
        {
            if (ForgeFilters.Enabled && __instance.servicing)
                FilterPanel.ExitForge(__instance);
        }
    }

    internal sealed partial class FilterPanel
    {
        private void ClearForgeSelection()
        {
            ui.currentItem = ui.currentlyClickedItem = ui.currentlySelectedItem = ui.previouslySelectedItem = null;
            ui.currentItemBase = null;
            ui.fetchNumMod = 0;
            ui.shopItemInfoHolder.gameObject.SetActive(false);
            ui.shopSellLock.gameObject.SetActive(false);
            ui.shopMarkedForSaleButton.SetActive(false);
            var forge = Tracker.ST.forgeController;
            forge.displayGroup.SetActive(false);
            forge.DisplaySetup();
        }

        internal static void ExitForge(UIController owner)
        {
            var panel = instance;
            if (panel == null || panel.ui != owner) return;
            bool redraw = panel.filtered;
            panel.Hide();
            if (redraw) panel.Refresh();
        }

        // ForgeItem can split a stack and ReFindItem adds a physical page offset.
        // Restore the native page before either operation or the first gold debit.
        internal bool PrepareForge()
        {
            if (!ForgeFilters.IsOpen(ui) || modal.activeSelf) return false;
            var party = ui.partyController;
            int slot = ui.ItemInvSlot.IndexOf(ui.currentlySelectedItem);
            int source = Source(slot);
            var item = ui.currentItemBase;
            int native = ForgeFilters.NativeSlot(party.inventoryItems, item, source, Size);
            if (native < 0 || results[page * Size + slot].item != item ||
                ui.currentItem == null || ui.currentItem.transform.parent != party.inventoryHolder ||
                ui.currentItem.transform.GetSiblingIndex() != source ||
                ui.currentItem.GetComponent<ItemHolder>()?.itemBase != item)
            {
                Debug.LogWarning("Inventory Expanded: forge selection changed. Select the item again.");
                Refresh();
                return false;
            }

            Hide();
            party.itemStartNum = source - native;
            ui.fetchNumMod = 0;
            ui.currentlySelectedItem = ui.previouslySelectedItem = ui.ItemInvSlot[native];
            ui.PopulateSharedInventory();
            return ui.currentItemBase == item && party.inventoryItems[source] == item;
        }
    }
}
