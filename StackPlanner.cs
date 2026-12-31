using System;
using System.Collections.Generic;

namespace InventoryExpanded
{
    // A plan contains final quantities only. No live item is changed during matching.
    internal static class StackPlanner
    {
        private static bool Eligible(ItemBase item) =>
            item != null && item.m_ItemType != ItemBase.ItemType.Blank &&
            item.m_ItemType != ItemBase.ItemType.Chest && !item.chest &&
            !string.IsNullOrEmpty(item.prefabName) && item.prefabName != "blank_item" &&
            !item.locked && !item.sellLock && !item.hasBeenModified && !item.unique &&
            (item.statChangeBase == null || item.statChangeBase.Count == 0) &&
            item.stackMax > 1 && item.numberInStack > 0 && item.numberInStack < item.stackMax &&
            item.itemAttributeModifiers != null;

        private static bool SameState(ItemBase a, ItemBase b) =>
            a.m_ItemType == b.m_ItemType && a.prefabName == b.prefabName &&
            a.m_MaterialType == b.m_MaterialType && a.stackMax == b.stackMax &&
            a.markedForSale == b.markedForSale && a.canBeSold == b.canBeSold &&
            a.lastExchangedFor == b.lastExchangedFor &&
            a.identified == b.identified && a.needsIdentification == b.needsIdentification &&
            a.identifyCounter == b.identifyCounter && a.engravedName == b.engravedName &&
            a.modifiedName == b.modifiedName && a.used == b.used &&
            a.daysUntilRemoval == b.daysUntilRemoval &&
            (a.daysUntilRemoval < 0 || a.timeCreated == b.timeCreated);

        // Only fields read by UIController.CheckForStacking. The native check
        // rejects an oversized sum, so test the amount actually being moved.
        private static ItemBase Probe(ItemBase item, int amount) => new ItemBase
        {
            prefabName = item.prefabName, m_MaterialType = item.m_MaterialType,
            stackMax = item.stackMax, numberInStack = amount,
            hasBeenModified = item.hasBeenModified, itemAttributeModifiers = item.itemAttributeModifiers
        };

        internal static int[] Plan(ItemBase[] items, Func<ItemBase, ItemBase, bool> compatible)
        {
            var amounts = new int[items.Length];
            var candidates = new List<int>();
            for (int i = 0; i < items.Length; i++)
            {
                amounts[i] = items[i]?.numberInStack ?? 0;
                if (Eligible(items[i])) candidates.Add(i);
            }
            for (int i = 0; i < candidates.Count; i++)
            {
                int to = candidates[i];
                if (amounts[to] == 0) continue;
                var target = items[to];
                for (int j = i + 1; j < candidates.Count && amounts[to] < target.stackMax; j++)
                {
                    int from = candidates[j];
                    if (amounts[from] == 0 || !SameState(target, items[from])) continue;
                    int move = Math.Min(amounts[from], target.stackMax - amounts[to]);
                    if (!compatible(Probe(target, amounts[to]), Probe(items[from], move))) continue;
                    amounts[to] += move;
                    amounts[from] -= move;
                }
            }
            return amounts;
        }
    }
}
