using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Slot = ItemBase.BodyPlacement;

namespace InventoryExpanded
{
    // One cache per inventory view. Native grid refreshes invalidate it. Filter-only
    // refreshes (including keystrokes and paging) reuse the same item descriptions.
    internal sealed class ItemSearch
    {
        private static readonly Regex Tags = new Regex(@"</?(?:color|size|b|i|material|quad|br)\b[^>]*>", RegexOptions.IgnoreCase);
        private static readonly Regex Spaces = new Regex(@"\s+");
        private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly Dictionary<ItemBase, (bool hidden, string text)> cache =
            new Dictionary<ItemBase, (bool, string)>();
        private readonly Dictionary<string, SkillBase> skills =
            new Dictionary<string, SkillBase>(StringComparer.OrdinalIgnoreCase);
        private readonly Func<ItemBase, string> equipment;
        private readonly Func<string, string> notes;
        private readonly Func<SkillBase, string> skillTitle;
        private readonly Func<ItemAttributeModifier, ItemBase, string> bonus;

        internal ItemSearch(Func<ItemBase, string> equipment, Func<string, string> notes,
            Func<SkillBase, string> skillTitle, Func<ItemAttributeModifier, ItemBase, string> bonus)
        {
            this.equipment = equipment;
            this.notes = notes;
            this.skillTitle = skillTitle;
            this.bonus = bonus;
        }

        internal void Clear()
        {
            cache.Clear();
            skills.Clear();
        }

        internal void Register(IEnumerable<SkillBase> entries)
        {
            if (entries == null) return;
            foreach (var skill in entries)
                if (!string.IsNullOrWhiteSpace(skill?.skillName)) skills[skill.skillName] = skill;
        }

        internal static string[] Terms(string query) =>
            (query ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);

        internal bool Matches(ItemBase item, string[] terms)
        {
            bool hidden = item.needsIdentification && !item.identified;
            if (!cache.TryGetValue(item, out var entry) || entry.hidden != hidden)
            {
                entry = (hidden, Build(item, hidden));
                cache[item] = entry;
            }
            foreach (var term in terms)
                if (entry.text.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }

        private string Build(ItemBase item, bool hidden)
        {
            var text = new StringBuilder();
            string name = hidden || string.IsNullOrEmpty(item.identifiedName)
                ? item.unidentifiedName : item.identifiedName;
            text.Append(name).Append(' ').Append(item.engravedName).Append(' ').Append(item.m_ItemType);
            if (item.numberInStack > 1) text.Append(" x").Append(item.numberInStack);
            if (item.m_MaterialType != ItemBase.MaterialType.Blank) text.Append(' ').Append(item.m_MaterialType);
            if (item.m_BodyPlacement != Slot.Shield || InventoryCategories.IsShield(item))
                text.Append(' ').Append(item.m_BodyPlacement);
            text.Append(' ').Append(hidden ? "" : InventoryCategories.Keywords(item));
            text.Append(' ').Append(equipment(item));
            if (!hidden)
            {
                text.Append(' ').Append(item.namePrefix).Append(' ').Append(item.modifiedName)
                    .Append(' ').Append(item.setName).Append(' ').Append(item.specialInfo).Append(' ').Append(item.itemNotes);
                if (!string.IsNullOrWhiteSpace(item.specialInfo) || !string.IsNullOrWhiteSpace(item.itemNotes))
                {
                    string key = item.m_ItemType + "_" + item.prefabName;
                    string description = notes(key);
                    if (description != key) text.Append(' ').Append(description);
                }
                if (!string.IsNullOrWhiteSpace(item.auraName)) text.Append(" Aura ").Append(item.auraName);
                if (item.stunChance > 0) text.Append(" Stun");
                if (item.rootChance > 0) text.Append(" Root");
                if (item.diminishChance > 0) text.Append(" Diminish");
                if (item.m_DamageType != 0) text.Append(' ').Append(item.m_DamageType).Append(" Damage");
                if (item.m_OtherDamageType != 0) text.Append(' ').Append(item.m_OtherDamageType).Append(" Damage");
                if (item.m_SecondaryDamageType != 0) text.Append(' ').Append(item.m_SecondaryDamageType).Append(" Damage");
                if (item.attributeList != null)
                    foreach (string id in item.attributeList)
                        if (!string.IsNullOrWhiteSpace(id) &&
                            (item.m_ItemType == ItemBase.ItemType.SpellBook || skills.ContainsKey(id)))
                            AddSkill(text, id);
                if (!item.used && item.invokeOnGenerate?.StartsWith("LearnSkill_", StringComparison.Ordinal) == true)
                    AddSkill(text, item.invokeOnGenerate.Split(new[] { '_' })[1]);
                AddBonuses(text, item, item.itemAttributeModifiers);
                if (item.statChangeBase != null)
                    foreach (var effect in item.statChangeBase)
                    {
                        if (effect == null) continue;
                        AddSkill(text, effect.statChangeTitle);
                        AddBonuses(text, item, effect.itemAttributeModifiers);
                    }
            }
            return Spaces.Replace(Tags.Replace(text.ToString(), " "), " ");
        }

        private void AddSkill(StringBuilder text, string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            text.Append(' ').Append(id.Replace('_', ' '));
            if (skills.TryGetValue(id, out var skill))
                text.Append(' ').Append(skill.skill_Text).Append(' ').Append(skillTitle(skill));
        }

        private void AddBonuses(StringBuilder text, ItemBase item, List<ItemAttributeModifier> modifiers)
        {
            if (modifiers == null || modifiers.Count == 0) return;
            var context = new ItemBase { m_ItemType = item.m_ItemType };
            foreach (var source in modifiers)
            {
                if (source == null) continue;
                if (!string.IsNullOrWhiteSpace(source.modExtraSpell))
                {
                    text.Append(" Spell +1");
                    AddSkill(text, source.modExtraSpell);
                }
                if (source.temp) text.Append(" Set Bonus ").Append(source.setName);
                // CheckForBonuses clears these lists. Give each copy private scratch
                // lists and resolve its spell separately, even if the lookup fails.
                var copy = (ItemAttributeModifier)Clone.Invoke(source, null);
                copy.attributesModifiedSoFar = new List<string>();
                copy.attributeValuesModifiedSoFar = new List<float>();
                copy.modExtraSpell = "";
                context.itemAttributeModifiers.Add(copy);
            }
            foreach (var copy in context.itemAttributeModifiers)
            {
                try { text.Append(' ').Append(bonus(copy, context)); }
                catch (Exception ex) { UnityEngine.Debug.LogWarning("Inventory Expanded: skipped bonus " + ex.Message); }
            }
        }
    }
}
