using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace InventoryExpanded
{
    internal sealed partial class FilterPanel
    {
        private bool stacking;
        private string stackMessage;
        private float stackMessageUntil;

        private static bool Showing(GameObject obj) => obj != null && obj.activeInHierarchy;

        private bool CanStack() => !stacking && Available() && !modal.activeSelf && !ui.isDragging &&
            !ui.equipping && !ui.identifying && !ui.talking && !ui.combatResolutionToggle &&
            !ui.stashIsOpen && !ui.swappingCharacters && !Showing(ui.sortingMenu) &&
            !Showing(ui.loadingScreenSplit) && !Showing(ui.splitSetupGroup) &&
            !Showing(ui.selectNumberGroup) && !Showing(ui.trashOptions);

        private void StackAll()
        {
            if (!CanStack()) return;
            stacking = true;
            try
            {
                var inventory = new StackInventory(ui.partyController);
                var amounts = StackPlanner.Plan(inventory.Items, ui.CheckForStacking);
                var result = inventory.Apply(ui, amounts);
                if (result.moved == 0) stackMessage = "No compatible stacks found";
                else
                {
                    stackMessage = $"Stacked {result.moved}  /  Slots freed {result.freed}";
                    ui.DeselectMenuItem();
                    ui.previousItem = ui.splitItem = ui.itemToSwap1 = ui.itemToSwap2 = null;
                    ui.collectItemsButton.SetActive(false);
                    Refresh();
                }
                Debug.Log($"Inventory Expanded: {stackMessage}");
            }
            catch (Exception ex)
            {
                stackMessage = "Stack All interrupted. Check the log.";
                Debug.LogException(ex);
                Refresh();
            }
            finally
            {
                stackMessageUntil = Time.unscaledTime + 3f;
                stacking = false;
            }
        }
    }

    // Keep originals alive until every replacement has been validated.
    internal sealed class StackInventory
    {
        private readonly PartyController party;
        private readonly Transform holder;
        private readonly Transform[] original;
        private readonly StashBase[] stashes;
        private readonly int[] before;
        internal readonly ItemBase[] Items;

        internal StackInventory(PartyController party)
        {
            this.party = party;
            holder = party.inventoryHolder;
            Items = party.inventoryItems.ToArray();
            stashes = party.inventoryItemsSB.ToArray();
            if (holder.childCount != Items.Length || stashes.Length != Items.Length)
                throw new InvalidOperationException("Inventory sizes disagree");
            original = new Transform[Items.Length];
            before = new int[Items.Length];
            for (int i = 0; i < Items.Length; i++)
            {
                original[i] = holder.GetChild(i);
                before[i] = Items[i]?.numberInStack ?? 0;
            }
        }

        internal (long moved, int freed) Apply(UIController ui, int[] after)
        {
            var changed = new List<int>();
            var removed = new List<int>();
            var seen = new HashSet<ItemBase>();
            long moved = 0, balance = 0;
            for (int i = 0; i < Items.Length; i++)
            {
                var item = Items[i];
                if (item != null && item.prefabName != "blank_item" && !seen.Add(item))
                    throw new InvalidOperationException("Duplicate inventory reference");
                if (after[i] == before[i]) continue;
                if (item == null || before[i] <= 0 || before[i] > item.stackMax ||
                    after[i] < 0 || after[i] > item.stackMax || item.numberInStack != before[i] ||
                    party.inventoryItems[i] != item || holder.GetChild(i) != original[i] ||
                    original[i].GetComponent<ItemHolder>()?.itemBase != item)
                    throw new InvalidOperationException($"Invalid inventory slot {i}");
                balance += after[i] - before[i];
                moved += Math.Max(0, after[i] - before[i]);
                changed.Add(i);
                if (after[i] == 0) removed.Add(i);
            }
            if (balance != 0) throw new InvalidOperationException("Stack totals disagree");
            if (changed.Count == 0) return (0, 0);
            if (removed.Count > 0 && (ui.blankItem == null ||
                ui.blankItem.GetComponent<ItemHolder>()?.itemBase == null ||
                ui.blankItem.GetComponent<SpriteRenderer>() == null))
                throw new InvalidOperationException("Missing blank item template");

            try
            {
                // With destruction disabled the native helper parks each old
                // object at the end of the holder, leaving other indices stable.
                foreach (int i in removed)
                    ui.ReplaceItemWithBlank(original[i].gameObject, holder, i, false);
                foreach (int i in removed) original[i].SetParent(null);
                if (holder.childCount != Items.Length) throw new InvalidOperationException("Slot count changed");
                foreach (int i in changed)
                {
                    var child = holder.GetChild(i);
                    if (child.GetComponent<ItemHolder>()?.itemBase != party.inventoryItems[i] ||
                        (after[i] == 0 ? child.name != "blank_item" || party.inventoryItems[i] == Items[i]
                                       : child != original[i] || party.inventoryItems[i] != Items[i]))
                        throw new InvalidOperationException($"Replacement failed at {i}");
                    if (after[i] > 0) Items[i].numberInStack = after[i];
                }
            }
            catch
            {
                foreach (int i in changed)
                {
                    Items[i].numberInStack = before[i];
                    party.inventoryItems[i] = Items[i];
                    party.inventoryItemsSB[i] = stashes[i];
                }
                var existing = new HashSet<Transform>(original);
                for (int i = holder.childCount - 1; i >= 0; i--)
                {
                    var child = holder.GetChild(i);
                    if (existing.Contains(child) || child.name != "blank_item") continue;
                    child.SetParent(null);
                    Object.Destroy(child.gameObject);
                }
                for (int i = 0; i < original.Length; i++)
                {
                    if (original[i].parent != holder) original[i].SetParent(holder);
                    original[i].SetSiblingIndex(i);
                }
                throw;
            }
            foreach (int i in removed) Object.Destroy(original[i].gameObject);
            return (moved, removed.Count);
        }
    }
}
