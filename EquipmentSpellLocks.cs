using System.Collections.Generic;
using HarmonyLib;

namespace InventoryExpanded
{
    [HarmonyPatch(typeof(Leveler), nameof(Leveler.ReassessLocks),
        new[] { typeof(EntityStats), typeof(List<SpellBase>) })]
    internal static class EquipmentSpellLocks
    {
        // UpdateAbilityLVL can pass the previous caster's list for a non-spell ability.
        // Correct only this call's argument, leaving the shared Leveler field alone.
        [HarmonyPrefix]
        internal static bool Prefix(EntityStats characterStats, ref List<SpellBase> spellBase)
        {
            if (characterStats is null) return false;

            var owned = characterStats.skillsHolder?.mySpells;
            if (owned == null || owned.Count == 0)
                owned = characterStats.heroBase?.mySpells;

            // Without an owned list, never apply this character's gear to another hero.
            if (owned == null || owned.Count == 0) return false;
            spellBase = owned;
            return true;
        }
    }
}
