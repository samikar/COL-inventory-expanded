using System;
using Kind = ItemBase.ItemType;
using Slot = ItemBase.BodyPlacement;

namespace InventoryExpanded
{
    internal static class InventoryCategories
    {
        internal const int Weapons = 1;
        internal const int SlotStart = 17;
        internal static readonly (string label, Func<ItemBase, bool> matches)[] Choices = {
            ("All", item => true),
            ("Weapons", IsWeapon),
            ("Armor", item => item.m_ItemType == Kind.Armor),
            ("Clothing", item => item.m_ItemType == Kind.Clothing),
            ("Shields", IsShield),
            ("Archery", IsArchery),
            ("Books", item => item.m_ItemType == Kind.Book || item.m_ItemType == Kind.SpellBook ||
                item.m_ItemType == Kind.LoreBook || item.unidentifiedName == "Codex"),
            ("Instruments", item => item.m_ItemType == Kind.Instrument),
            ("Notes", item => item.m_ItemType == Kind.Note),
            ("Chests", item => item.m_ItemType == Kind.Chest),
            ("Charms", item => item.m_ItemType == Kind.Charm),
            ("Orbs", item => item.m_ItemType == Kind.Orb),
            ("Food", item => item.m_ItemType == Kind.Food),
            ("Potions", item => item.m_ItemType == Kind.Potion),
            ("Ingredients", item => item.m_ItemType == Kind.Ingredient && !IsOre(item)),
            ("Gems & Ore", item => item.m_ItemType == Kind.Gem || IsOre(item)),
            ("Rings & Necklaces", item => item.m_ItemType == Kind.Ring || item.m_ItemType == Kind.Necklace),
            ("Helmets", item => item.m_BodyPlacement == Slot.Head),
            ("Gloves", item => item.m_BodyPlacement == Slot.Hands),
            ("Chest", item => item.m_BodyPlacement == Slot.Chest),
            ("Boots", item => item.m_BodyPlacement == Slot.Feet),
            ("Belts", item => item.m_BodyPlacement == Slot.Waist),
            ("Cloaks", item => item.m_BodyPlacement == Slot.Back),
            ("Rings", item => item.m_BodyPlacement == Slot.Finger),
            ("Neck", item => item.m_BodyPlacement == Slot.Neck),
            ("Trinkets", item => item.m_BodyPlacement == Slot.Trinket)
        };

        // These are the explicit exceptions in UIController.SortByItemType.
        private static bool IsOre(ItemBase item) => item.identifiedName == "Iron Ore" ||
            item.identifiedName == "Silver Ore" || item.identifiedName == "Corundum Ore" ||
            item.identifiedName == "Manatite" || item.identifiedName == "Elder Stone";

        internal static bool IsArchery(ItemBase item) => item.m_ItemType == Kind.Arrow ||
            item.m_ItemType == Kind.Quiver;

        internal static bool IsShield(ItemBase item) => item.m_ItemType == Kind.Shield ||
            item.m_ItemType == Kind.WeaponShield;

        internal static bool IsWeapon(ItemBase item) => item.m_ItemType == Kind.Weapon ||
            item.m_ItemType == Kind.WeaponShield || item.m_BodyPlacement == Slot.Weapon;

        internal static bool Matches(ItemBase item, int category, bool unidentified, bool sellable)
        {
            if (item.m_ItemType == Kind.Blank || !Choices[category].matches(item)) return false;
            if (unidentified && (!item.needsIdentification || item.identified)) return false;
            return !sellable || (item.canBeSold && !item.locked && !item.sellLock);
        }

        internal static string Keywords(ItemBase item)
        {
            string labels = "";
            foreach (var choice in Choices)
            {
                // Combined button labels shouldn't make "rings" match necklaces or "ore" match gems.
                if (choice.label == "All" || choice.label.Contains("&")) continue;
                if (choice.matches(item)) labels += " " + choice.label;
            }
            if (IsOre(item)) labels += " ore";
            if (item.m_ItemType == Kind.Gem) labels += " gems";
            if (item.m_ItemType == Kind.Necklace) labels += " necklaces";
            return labels;
        }
    }
}
