using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace InventoryExpanded
{
    [HarmonyPatch(typeof(UIController), nameof(UIController.PopulateSharedInventory))]
    internal static class GridRenderer
    {
        private static void Prefix(UIController __instance) => FilterPanel.BeforeGrid(__instance);

        private static void Postfix() => FilterPanel.Current?.FinishGrid();

        // The game loops over the entire inventory. Change only the destination slot
        // and its visibility test. All native item/holder reads still use the real index.
        private static int DisplayIndex(int source)
        {
            var panel = FilterPanel.Current;
            return panel == null ? source : panel.DisplayIndex(source);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var start = AccessTools.Field(typeof(PartyController), nameof(PartyController.itemStartNum));
            var size = AccessTools.Field(typeof(UIController), nameof(UIController.inventorySlots));
            int i = 1;
            while (i < code.Count && !(code[i].opcode == OpCodes.Sub && code[i-1].LoadsField(start))) i++;
            // Map k in the three expressions k-start, k<start and k>=start+size.
            // Harmony normalizes short local opcodes. Keep the original loads and branches.
            if (i < 4 || i + 16 >= code.Count || !code[i+5].LoadsField(start) ||
                !code[i+11].LoadsField(start) || !code[i+14].LoadsField(size) ||
                !code[i-4].opcode.Name.StartsWith("ldloc") ||
                !code[i+2].opcode.Name.StartsWith("ldloc") || !code[i+7].opcode.Name.StartsWith("ldloc"))
                throw new InvalidOperationException("Unsupported inventory drawing loop: " +
                    string.Join(" ", code.Skip(Math.Max(0, i-4)).Take(21).Select(c => c.opcode.Name)));
            var map = AccessTools.Method(typeof(GridRenderer), nameof(DisplayIndex));
            foreach (var position in new[] { i+7, i+2, i-4 })
                code.Insert(position+1, new CodeInstruction(OpCodes.Call, map));
            return code;
        }
    }

    [HarmonyPatch]
    internal static class GridSelection
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(UIController), nameof(UIController.FetchInventoryItemStats));
            yield return AccessTools.Method(typeof(DragObject), nameof(DragObject.SimulateOnMouseDown));
            yield return AccessTools.Method(typeof(ButtonHighlighter), nameof(ButtonHighlighter.AdaptToObjectSize));
        }

        private static int Resolve(int slot, int offset)
        {
            var panel = FilterPanel.Current;
            if (panel == null) return slot + offset;
            // Equipment and identification use a synthetic slot with an already
            // resolved source index, even when that index fits on this page.
            if (EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject == Tracker.ST.uiController.dummySlot)
                return slot + offset;
            int source = panel.Source(slot);
            return source < 0 ? slot + offset : source;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var field = AccessTools.Field(typeof(PartyController), nameof(PartyController.itemStartNum));
            bool afterOffset = false;
            int replacements = 0;
            foreach (var instruction in instructions)
            {
                if (afterOffset && instruction.opcode == OpCodes.Add)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(GridSelection), nameof(Resolve));
                    replacements++;
                }
                afterOffset = instruction.LoadsField(field);
                yield return instruction;
            }
            if (replacements != 1) throw new InvalidOperationException("Unsupported inventory selection logic");
        }
    }

    [HarmonyPatch]
    internal static class GridControls
    {
        [HarmonyPrefix, HarmonyPatch(typeof(UIController), nameof(UIController.ChangeInventoryRange))]
        private static bool Step(int changeBy)
        {
            if (FilterPanel.Current == null) return true;
            FilterPanel.Current.Navigate(changeBy, false);
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(UIController), nameof(UIController.ChangeInventoryRangeMax))]
        private static bool Jump(int changeBy)
        {
            if (FilterPanel.Current == null) return true;
            FilterPanel.Current.Navigate(changeBy, true);
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(DragObject), nameof(DragObject.SimulateOnBeginDrag))]
        private static bool Drag() => FilterPanel.Current == null;

        [HarmonyPrefix, HarmonyPatch(typeof(DragObject), nameof(DragObject.SimulateOnMouseDown))]
        private static bool Pointer(DragObject __instance) =>
            FilterPanel.Current == null || FilterPanel.Current.Valid(__instance.gameObject);

        [HarmonyPrefix, HarmonyPatch(typeof(UIController), nameof(UIController.FetchInventoryItemStats))]
        private static bool Select(UIController __instance)
        {
            var panel = FilterPanel.Current;
            if (panel == null || __instance.equipping) return true;
            var target = EventSystem.current?.currentSelectedGameObject;
            if (target != null && !target.name.Contains("ItemInv") && __instance.previouslySelectedItem != null)
                target = __instance.previouslySelectedItem;
            return panel.Valid(target);
        }
    }
}
