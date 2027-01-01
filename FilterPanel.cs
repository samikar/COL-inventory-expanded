using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using WeaponClass = ItemBase.WeaponClass;
using WeaponType = ItemBase.WeaponType;

namespace InventoryExpanded
{
    internal static class InventoryActions
    {
        internal static bool AllowsFilter(UIController ui, bool forgeVisible, bool inMenu, bool inCombat)
        {
            if (inMenu || ui.shopping || ui.training || ui.brewing || ui.duplicateOpen ||
                ui.stashInventoryToggle || ui.giveItemToggle || ui.combatResolutionToggle) return false;
            if (ui.servicing) return !inCombat && forgeVisible;
            if (!ui.inventoryToggle || !ui.displayInventory) return false;
            if (!inCombat) return true;

            // Only the character inventory uses the normal shared grid during battle.
            var combat = ui.combatCycler;
            return !(combat is null) && combat.handlingInventory && !combat.roundOver && !combat.roundOverPreEmpt;
        }

        internal static bool Blocked(UIController ui, bool dialog, bool quantity, bool split, bool forStacking)
        {
            if (dialog || ui.isDragging || ui.equipping || ui.identifying ||
                (ui.servicing ? forStacking : ui.talking) ||
                ui.combatResolutionToggle || ui.stashIsOpen || ui.swappingCharacters) return true;

            // The game shows split controls immediately on selecting any ordinary stack.
            if (forStacking) return quantity || split;
            return (quantity || split) && !(split && ui.currentItemBase?.numberInStack > 1);
        }
    }

    internal sealed partial class FilterPanel : MonoBehaviour
    {
        private const int Weapons = InventoryCategories.Weapons;
        private enum Order { Original, Newest, Value }
        private Order order;
        private bool unidentified, sellable;
        private Button unknownButton, sellButton, newestButton, valueButton;
        private static readonly (string label, WeaponClass kind, WeaponType style)[] WeaponsBy = {
            ("Swords", WeaponClass.Sword, 0), ("Axes", WeaponClass.Axe, 0),
            ("Bows", WeaponClass.Bow, 0), ("Staves", WeaponClass.Staff, 0),
            ("Clubs", WeaponClass.Club, 0), ("Hammers", WeaponClass.Hammer, 0),
            ("Reach", WeaponClass.Reach, 0), ("Natural", WeaponClass.Natural, 0),
            ("One-handed", 0, WeaponType.OneHanded), ("Two-handed", 0, WeaponType.TwoHanded),
            ("Ranged", 0, WeaponType.Ranged), ("Unarmed", 0, WeaponType.HandToHand)
        };
        private WeaponClass kind;
        private WeaponType style;
        private readonly Button[] weaponButtons = new Button[WeaponsBy.Length];
        private static readonly (string label, Func<ItemBase, bool> matches)[] Categories = InventoryCategories.Choices;
        private static FilterPanel instance;
        private UIController ui;
        private Font font;
        private GameObject launcher, modal, clear;
        private InputField search;
        private string appliedSearch = "";
        private Text count;
        private readonly Button[] chips = new Button[Categories.Length];
        private int category, page;
        private bool filtered;
        private readonly List<(int index, ItemBase item)> results = new List<(int, ItemBase)>();
        private readonly Dictionary<int, int> visible = new Dictionary<int, int>();
        private readonly List<(CanvasGroup mask, float alpha, bool enabled, bool blocks)> masks =
            new List<(CanvasGroup, float, bool, bool)>();
        private int Size => Math.Max(1, Math.Min((int)ui.inventorySlots, ui.ItemInvSlot.Count));
        private int Pages => Math.Max(1, (results.Count + Size - 1) / Size);
        internal static FilterPanel Current => instance != null && instance.filtered ? instance : null;
        internal int DisplayIndex(int index) => visible.TryGetValue(index, out int slot) ? ui.partyController.itemStartNum + slot : -1;
        internal int Source(int slot)
        {
            int n = page * Size + slot;
            return slot >= 0 && slot < Size && n < results.Count ? results[n].index : -1;
        }

        internal static void Sync(UIController owner)
        {
            if (instance != null && instance.ui != owner)
            {
                instance.gameObject.SetActive(false);
                Destroy(instance.gameObject);
                instance = null;
            }
            bool open = owner.inventoryToggle || ForgeFilters.IsOpen(owner);
            if (instance == null && open)
            {
                var root = new GameObject("Inventory Expanded", typeof(RectTransform), typeof(Canvas),
                    typeof(CanvasScaler), typeof(GraphicRaycaster));
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 31000;
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280, 720);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                instance = root.AddComponent<FilterPanel>();
                instance.ui = owner;
                instance.Build();
            }
            if (instance == null) return;
            if (!open) instance.Hide();
        }

        private bool Available() => ui != null && SceneController.sceneController != null &&
            (!SceneController.sceneController.inCombat || CombatShortcuts.Enabled) &&
            InventoryActions.AllowsFilter(ui, ForgeFilters.IsOpen(ui),
                SceneController.sceneController.inMenu, SceneController.sceneController.inCombat) &&
            ui.partyController != null && ui.partyController.inventoryItems != null &&
            ui.ItemInvSlot != null && ui.ItemInvSlot.Count > 0 && ui.ItemInvSlot[0] != null &&
            ui.ItemInvSlot[0].activeInHierarchy;

        private static bool Showing(GameObject obj) => obj != null && obj.activeInHierarchy;

        // Keep temporary action locks separate from Available(). Losing the inventory
        // context resets the filter, whereas a pending action must preserve it.
        private bool ShowStackAll => !ui.servicing && SceneController.sceneController != null &&
            !SceneController.sceneController.inCombat;

        private bool CanEditInventory(bool forStacking = false) => !stacking && Available() &&
            (!forStacking || ShowStackAll) &&
            !InventoryActions.Blocked(ui, Showing(ui.sortingMenu) || Showing(ui.loadingScreenSplit) ||
                Showing(ui.trashOptions), Showing(ui.selectNumberGroup), Showing(ui.splitSetupGroup), forStacking);

        private void Update()
        {
            if (ui == null) { Destroy(gameObject); return; }
            if (!Available())
            {
                if (filtered || modal.activeSelf || launcher.activeSelf)
                {
                    bool restore = filtered && (ui.inventoryToggle || Showing(ui.ItemInvSlot?.FirstOrDefault()));
                    Hide();
                    if (restore) ui.PopulateSharedInventory();
                }
                return;
            }
            if (modal.activeSelf && !CanEditInventory()) Close();
            if (Input.GetKeyDown(KeyCode.F6))
            {
                if (modal.activeSelf) Close(); else Open();
            }
            launcher.SetActive(!modal.activeSelf);
        }

        private void Open()
        {
            if (!CanEditInventory()) return;
            launcher.SetActive(false);
            modal.SetActive(true);
            if (!filtered) Rebuild();
            search.Select();
            search.ActivateInputField();
        }

        private void Close()
        {
            modal.SetActive(false);
            launcher.SetActive(true);
        }

        private void Hide()
        {
            InvalidateSearch();
            modal.SetActive(false);
            launcher.SetActive(false);
            filtered = false;
            page = category = 0;
            ResetOptions();
            kind = 0;
            style = 0;
            appliedSearch = "";
            search.SetTextWithoutNotify(appliedSearch);
            visible.Clear();
            results.Clear();
            RestoreSlots();
            Summary();
        }

        private void ResetOptions()
        {
            order = Order.Original;
            unidentified = sellable = false;
        }

        private void ResetFilter()
        {
            if (!CanEditInventory()) return;
            search.SetTextWithoutNotify("");
            SelectCategory(0);
        }

        private void RestoreSlots()
        {
            foreach (var (mask, alpha, enabled, blocks) in masks)
                if (mask != null)
                {
                    mask.alpha = alpha;
                    mask.interactable = enabled;
                    mask.blocksRaycasts = blocks;
                }
            masks.Clear();
        }


        private void Rebuild()
        {
            results.Clear();
            visible.Clear();
            var terms = ItemSearch.Terms(search.text);
            var timer = terms.Length > 0 ? System.Diagnostics.Stopwatch.StartNew() : null;
            if (terms.Length > 0 && !loadedSkills && ui.database != null && ui.database.defaultSkillsHolder != null)
            {
                var skills = ui.database.defaultSkillsHolder;
                index.Clear();
                index.Register(skills.mySkills);
                index.Register(skills.myAbilities);
                index.Register(skills.mySpells);
                loadedSkills = true;
            }
            var items = ui.partyController.inventoryItems;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || item.prefabName == "blank_item") continue;
                if (!InventoryCategories.Matches(item, category, unidentified, sellable)) continue;
                if (category == Weapons && ((kind != 0 && item.m_WeaponClass != kind) ||
                    (style != 0 && item.m_WeaponType != style))) continue;
                if (terms.Length == 0 || index.Matches(item, terms)) results.Add((i, item));
            }
            if (order == Order.Newest)
                results.Sort((a, b) => CompareDescending(a.item.gatherGlobalTime, b.item.gatherGlobalTime, a.index, b.index));
            else if (order == Order.Value)
            {
                var values = new int[items.Count];
                foreach (var entry in results) values[entry.index] = ReadValue(entry.item);
                results.Sort((a, b) => CompareDescending(values[a.index], values[b.index], a.index, b.index));
            }
            if (timer != null)
                Debug.Log($"Inventory Expanded: searched {items.Count} slots in {timer.ElapsedMilliseconds} ms, matches={results.Count}");
            page = Math.Min(page, Pages - 1);
            for (int slot = 0; slot < Size && page * Size + slot < results.Count; slot++)
                visible.Add(Source(slot), slot);
            Draw();
        }

        private static int CompareDescending<T>(T a, T b, int left, int right) where T : IComparable<T>
        {
            int diff = b.CompareTo(a);
            return diff == 0 ? left.CompareTo(right) : diff;
        }

        // CalculateValue writes these two fields. Keep the existing price and value intact.
        private static int ReadValue(ItemBase item)
        {
            int value = item.value, price = item.currentBarterPrice;
            try { item.CalculateValue(); return item.value; }
            finally { item.value = value; item.currentBarterPrice = price; }
        }

        private readonly ItemSearch index = new ItemSearch(EquipmentText,
            key => LocalizationHelper.GetItemNotes(key),
            skill => LocalizationHelper.GetSkillInfo(skill, LocalizationHelper.SkillTextType.Text),
            (modifier, context) => modifier.CheckForBonuses(context));
        private bool keepIndex, loadedSkills;

        private void InvalidateSearch()
        {
            index.Clear();
            loadedSkills = false;
        }

        private static string EquipmentText(ItemBase item)
        {
            bool hidden = item.needsIdentification && !item.identified;
            string name = hidden || string.IsNullOrEmpty(item.identifiedName)
                ? item.unidentifiedName : item.identifiedName;
            string title = LocalizationHelper.GetComplexItemName(name);
            if (!hidden && !string.IsNullOrEmpty(item.modifiedName))
                title += " " + LocalizationHelper.GetComplexItemName(item.modifiedName);
            if (!hidden && !string.IsNullOrEmpty(item.auraName))
                title += " " + LocalizationHelper.GetItemInfo(item.auraName);
            if (InventoryCategories.IsWeapon(item))
            {
                string grip = WeaponsBy.FirstOrDefault(w => w.style != 0 && w.style == item.m_WeaponType).label;
                title += " " + WeaponsBy.FirstOrDefault(w => w.kind != 0 && w.kind == item.m_WeaponClass).label;
                title += $" {item.m_WeaponClass} {item.m_WeaponType} {grip?.Replace('-', ' ')}";
            }
            return title;
        }

        private void ToggleOrder(Order option)
        {
            order = order == option ? Order.Original : option;
            Apply();
        }

        private void SelectCategory(int index)
        {
            if (index == 0) ResetOptions();
            category = index;
            kind = 0;
            style = 0;
            Apply();
        }

        private void SelectWeapon(int index)
        {
            category = Weapons;
            var option = WeaponsBy[index];
            if (option.kind != 0) kind = kind == option.kind ? 0 : option.kind;
            else style = style == option.style ? 0 : option.style;
            Apply();
        }

        private void Apply()
        {
            if (!CanEditInventory())
            {
                search.SetTextWithoutNotify(appliedSearch);
                return;
            }
            appliedSearch = search.text;
            page = 0;
            filtered = category != 0 || unidentified || sellable || order != Order.Original || !string.IsNullOrWhiteSpace(search.text);
            if (!filtered) Rebuild();
            Refresh(true);
        }

        private void Refresh(bool filterOnly = false)
        {
            if (Showing(ui.splitSetupGroup))
            {
                ui.splitSetupGroup.SetActive(false);
                if (Showing(ui.selectNumberGroup)) ui.selectNumberGroup.SetActive(false);
            }
            ui.currentItem = ui.currentlySelectedItem = ui.previouslySelectedItem = null;
            ui.currentItemBase = null;
            ui.fetchNumMod = 0;
            ui.itemStatsDisplay.SetActive(false);
            ui.markForSaleButton.SetActive(false);
            if (ui.servicing) ClearForgeSelection();
            if (ui.itemHighlighter != null) Destroy(ui.itemHighlighter);
            keepIndex = filterOnly;
            try { ui.PopulateSharedInventory(); }
            finally { keepIndex = false; }
        }

        internal void Navigate(int delta, bool jump)
        {
            if (!CanEditInventory()) return;
            page = jump ? (delta == 0 ? 0 : Pages - 1) : Mathf.Clamp(page + delta, 0, Pages - 1);
            Refresh(true);
        }

        internal static void BeforeGrid(UIController owner)
        {
            var panel = instance;
            if (panel == null || panel.ui != owner) return;
            if (!panel.keepIndex) panel.InvalidateSearch();
            panel.RestoreSlots();
            if (!panel.filtered) return;
            if (!panel.Available()) { panel.Hide(); return; }
            try { panel.Rebuild(); }
            catch (Exception ex) { panel.Hide(); Debug.LogException(ex); }
        }

        internal void FinishGrid()
        {
            ui.pageDisplayBox.text = results.Count == 0 ? "0 / 0" : $"{page + 1} / {Pages}";
            // Leave all layout elements in place. Hide and block unused cells, including badges.
            for (int i = visible.Count; i < Size; i++)
            {
                var cell = ui.ItemInvSlot[i].transform.parent.gameObject;
                var mask = cell.GetComponent<CanvasGroup>() ?? cell.AddComponent<CanvasGroup>();
                masks.Add((mask, mask.alpha, mask.interactable, mask.blocksRaycasts));
                mask.alpha = 0;
                mask.interactable = mask.blocksRaycasts = false;
            }
            Debug.Log($"Inventory Expanded: {Categories[category].label} {kind} {style}, matches={results.Count}, page={page + 1}/{Pages}, first={Source(0)}");
        }

        internal bool Valid(GameObject target)
        {
            if (target == null) return true;
            int slot = ui.ItemInvSlot.IndexOf(target);
            if (slot < 0) return true;
            int index = Source(slot);
            if (index < 0) return false;
            var items = ui.partyController.inventoryItems;
            if (index < items.Count && items[index] != null && items[index] == results[page * Size + slot].item)
                return true;
            if (CanEditInventory()) Refresh();
            return false;
        }

        private void Draw()
        {
            Mark(unknownButton, unidentified);
            Mark(sellButton, sellable);
            Mark(newestButton, order == Order.Newest);
            Mark(valueButton, order == Order.Value);
            for (int i = 0; i < chips.Length; i++)
                Mark(chips[i], i == category);
            for (int i = 0; i < weaponButtons.Length; i++)
            {
                var option = WeaponsBy[i];
                bool selected = option.kind != 0 ? kind == option.kind : style == option.style;
                Mark(weaponButtons[i], selected);
            }
            Summary();
        }

        private void Summary()
        {
            var names = new List<string>();
            if (!string.IsNullOrWhiteSpace(search.text)) names.Add(search.text.Trim());
            if (category != 0 && (category != Weapons || (kind == 0 && style == 0)))
                names.Add(Categories[category].label);
            foreach (var option in WeaponsBy)
                if ((kind != 0 && option.kind == kind) || (style != 0 && option.style == style))
                    names.Add(option.label);
            if (unidentified) names.Add("Unidentified");
            if (sellable) names.Add("Sellable");
            if (order != Order.Original) names.Add(order.ToString());
            string label = string.Join(" + ", names);
            if (label.Length > 31) label = label.Substring(0, 30) + "…";
            count.text = results.Count == 0 ? "No matches" : $"{results.Count} matches";
            UpdateToolbar(label);
            clear.SetActive(filtered);
        }

        private static T Element<T>(Transform parent, string name, float x, float y, float w, float h)
            where T : Graphic
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(T));
            obj.transform.SetParent(parent, false);
            var view = obj.GetComponent<T>();
            view.rectTransform.sizeDelta = new Vector2(w, h);
            view.rectTransform.anchoredPosition = new Vector2(x, y);
            return view;
        }

        private static Image Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = Element<Image>(parent, name, x, y, w, h);
            image.color = color;
            return image;
        }

        private Text Label(Transform parent, string title, float x, float y, float w, float h, int size, Color color)
        {
            var text = Element<Text>(parent, "Label", x, y, w, h);
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 9;
            text.resizeTextMaxSize = size;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.text = title;
            return text;
        }

        private Button ActionButton(Transform parent, string title, float x, float y, float w, float h, Action action)
        {
            var image = Box(parent, title, x, y, w, h, Color.white);
            image.sprite = iron;
            image.type = Image.Type.Sliced;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.colorMultiplier = 1.5f;
            colors.normalColor = colors.selectedColor = new Color(.67f, .67f, .67f);
            colors.highlightedColor = new Color(1f, .93f, .78f);
            colors.pressedColor = new Color(.49f, .49f, .49f);
            colors.fadeDuration = .06f;
            button.colors = colors;
            button.onClick.AddListener(() => { if (CanEditInventory()) action(); });
            Label(image.transform, title.ToUpperInvariant(), 0, 0, w - 10, h - 9, 16, Color.white);
            return button;
        }

        private void Build()
        {
            CreateStyle();
            BuildToolbar();
            // The original 1280x720 layout reserves x=0..410 for the inventory
            // and x=1180..1280 for portraits. Keep both visible while filtering.
            var box = Box(transform, "Inventory filters", 150, -2, 748, 572, Color.white);
            box.sprite = stone;
            box.type = Image.Type.Sliced;
            modal = box.gameObject;
            var panel = box.transform;
            var header = Detail(panel, 0, 248, 706, 42, Color.white);
            header.sprite = inset;
            header.type = Image.Type.Sliced;
            Label(panel, "INVENTORY FILTERS", 0, 248, 500, 35, 23, Gold);

            var field = Box(panel, "Search", -61, 199, 586, 42, Color.white);
            field.sprite = inset;
            field.type = Image.Type.Sliced;
            search = field.gameObject.AddComponent<InputField>();
            search.targetGraphic = field;
            search.textComponent = Label(field.transform, "", 0, 0, 558, 32, 19, Color.white);
            search.textComponent.alignment = TextAnchor.MiddleLeft;
            search.textComponent.resizeTextForBestFit = false;
            // Keep the dynamic font for arbitrary typed characters and item names.
            search.textComponent.font = inputFont;
            search.customCaretColor = true;
            search.caretColor = Gold;
            search.selectionColor = new Color(1f, .73f, .12f, .35f);
            var hint = Label(field.transform, "Search items, materials, spells or bonuses", 0, 0, 558, 32, 16, Parchment);
            hint.alignment = TextAnchor.MiddleLeft;
            search.placeholder = hint;
            search.characterLimit = 96;
            search.onValueChanged.AddListener(_ => Apply());
            ActionButton(panel, "Reset", 297, 199, 114, 42, ResetFilter);

            Heading(panel, "ITEM TYPE", 159, 78);
            Heading(panel, "EQUIPMENT SLOT", 9, 114);
            Heading(panel, "WEAPON CLASS AND HANDLING", -62, 187);
            for (int i = 0; i < chips.Length; i++)
            {
                int index = i;
                bool slot = i >= InventoryCategories.SlotStart;
                float x = slot ? (i - InventoryCategories.SlotStart - 4) * 79 : (i % 6 - 2.5f) * 119;
                float y = slot ? -23 : 127 - i / 6 * 40;
                float width = slot ? 75 : 114;
                if (i == InventoryCategories.SlotStart - 1) { x += 59.5f; width += 119; }
                chips[i] = ActionButton(panel, Categories[i].label, x, y, width, 36, () => SelectCategory(index));
            }
            for (int i = 0; i < weaponButtons.Length; i++)
            {
                int index = i;
                weaponButtons[i] = ActionButton(panel, WeaponsBy[i].label, (i % 6 - 2.5f) * 119, -94 - i / 6 * 40,
                    114, 36, () => SelectWeapon(index));
            }
            Label(panel, "SHOW", -321, -186, 66, 32, 15, Gold);
            unknownButton = ActionButton(panel, "Unidentified", -218, -186, 136, 36,
                () => { unidentified = !unidentified; Apply(); });
            sellButton = ActionButton(panel, "Sellable", -86, -186, 118, 36,
                () => { sellable = !sellable; Apply(); });
            Label(panel, "SORT BY", 37, -186, 94, 32, 15, Gold);
            newestButton = ActionButton(panel, "Newest", 155, -186, 128, 36, () => ToggleOrder(Order.Newest));
            valueButton = ActionButton(panel, "Value", 289, -186, 128, 36, () => ToggleOrder(Order.Value));

            Detail(panel, 0, -217, 706, 2, Ink);
            count = Label(panel, "", -259, -244, 192, 34, 18, Gold);
            Label(panel, "Drag disabled while filtered", 12, -244, 320, 34, 14, Parchment);
            Mark(ActionButton(panel, "Done   F6", 277, -244, 154, 42, Close), true);
            modal.SetActive(false);
        }

        internal static bool BlockKeys => instance != null && instance.modal != null &&
            instance.modal.activeInHierarchy;
    }

    [HarmonyPatch]
    internal static class FilterKeyboard
    {
        [HarmonyTargetMethods]
        private static IEnumerable<System.Reflection.MethodBase> Keys()
        {
            foreach (string key in new[] { "GetKey", "GetKeyDown", "GetKeyUp" })
                yield return AccessTools.Method(typeof(KeyMapperController), key, new[] { typeof(KeyCode) });
        }

        [HarmonyPrefix]
        private static bool BeforeKey() => !FilterPanel.BlockKeys;
    }

    // Both controllers poll Unity directly. Guard only keyboard reads so the rest
    // of the game loop and the text field keep receiving updates.
    [HarmonyPatch]
    internal static class CombatShortcuts
    {
        internal static bool Enabled;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CombatCycler), "Update");
            yield return AccessTools.Method(typeof(CombatCycler), "LateUpdate");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            PlayerShortcuts.Redirect(instructions);
    }

    [HarmonyPatch(typeof(PlayerController), "Update")]
    internal static class PlayerShortcuts
    {
        private static bool GetKeyDown(KeyCode key) => !FilterPanel.BlockKeys && Input.GetKeyDown(key);
        private static bool GetKeyDown(string key) => !FilterPanel.BlockKeys && Input.GetKeyDown(key);
        private static bool GetKeyUp(KeyCode key) => !FilterPanel.BlockKeys && Input.GetKeyUp(key);
        private static bool GetKeyUp(string key) => !FilterPanel.BlockKeys && Input.GetKeyUp(key);
        private static bool GetKey(KeyCode key) => !FilterPanel.BlockKeys && Input.GetKey(key);
        private static bool GetKey(string key) => !FilterPanel.BlockKeys && Input.GetKey(key);

        [HarmonyTranspiler]
        internal static IEnumerable<CodeInstruction> Redirect(IEnumerable<CodeInstruction> instructions)
        {
            int replaced = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Call && instruction.operand is MethodInfo method &&
                    method.DeclaringType == typeof(Input) &&
                    (method.Name == "GetKeyDown" || method.Name == "GetKeyUp" || method.Name == "GetKey"))
                {
                    instruction.operand = AccessTools.Method(typeof(PlayerShortcuts), method.Name,
                        new[] { method.GetParameters()[0].ParameterType });
                    replaced++;
                }
                yield return instruction;
            }
            if (replaced == 0) throw new InvalidOperationException("No keyboard shortcut reads found");
            Debug.Log($"Inventory Expanded: guarded {replaced} keyboard reads");
        }
    }
}
