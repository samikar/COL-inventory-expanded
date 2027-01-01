using System;
using UnityEngine;
using UnityEngine.UI;

namespace InventoryExpanded
{
    internal sealed partial class FilterPanel
    {
        private RectTransform toolbar, sortControl, hintBox;
        private Canvas sortCanvas;
        private Text hintText;
        private Image funnel;
        private Button stackButton, filterButton, clearButton;
        private const float StackY = 162;
        private string filterHint;
        private readonly Vector3[] corners = new Vector3[4];
        private static readonly Color Silver = new Color32(206, 204, 211, 255);

        private void BuildToolbar()
        {
            var root = new GameObject("Inventory tools", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            toolbar = root.GetComponent<RectTransform>();
            toolbar.anchorMin = toolbar.anchorMax = new Vector2(0, 1);
            toolbar.sizeDelta = new Vector2(56, 56);
            launcher = root;
            var stack = Tool("Stack All", StackY, StackAll);
            stackButton = stack.GetComponent<Button>();
            // Three offset bars and a downward arrow.
            for (int i = 0; i < 3; i++)
                Detail(stack, -6, -12 + i * 10, 24 - i * 4, 6, Silver);
            Detail(stack, 13, 5, 4, 20, Gold);
            for (int i = 0; i < 3; i++)
                Detail(stack, 13, -5 - i * 3, 14 - 5 * i, 3, Gold);
            var button = Tool("Filter", 0, Open);
            filterButton = button.GetComponent<Button>();
            // Stepped funnel with a hollow neck, in the same 56-unit square as the other tools.
            funnel = Detail(button, 0, 15, 36, 4, Silver);
            for (int i = 0; i < 5; i++)
            {
                foreach (int side in new[] { -1, 1 })
                    Detail(funnel.transform, side * (16 - 3 * i), -3 - i * 3, 4, 4, Silver);
            }
            Detail(funnel.transform, -4, -22, 4, 13, Silver);
            Detail(funnel.transform, 4, -25, 4, 19, Silver);
            Detail(funnel.transform, 0, -30, 5, 4, Silver);
            clear = Tool("Clear filter", -65, ResetFilter).gameObject;
            clearButton = clear.GetComponent<Button>();
            for (int i = -4; i <= 4; i++)
            {
                Detail(clear.transform, i * 3, i * 3, 5, 5, Silver);
                if (i != 0) Detail(clear.transform, i * 3, -i * 3, 5, 5, Silver);
            }
            clear.SetActive(false);
            hintBox = Detail(toolbar, 0, 0, 200, 36, Ink).rectTransform;
            hintBox.pivot = new Vector2(0, .5f);
            hintText = Label(hintBox, "", 0, 0, 184, 32, 16, Gold);
            hintBox.gameObject.SetActive(false);
            UpdateToolbar("");
            FindSortControl();
        }

        private RectTransform Tool(string name, float y, Action click)
        {
            var plate = Box(toolbar, name, 0, y, 56, 56, new Color32(34, 33, 36, 255));
            var button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => click());
            var colors = button.colors;
            colors.highlightedColor = new Color32(110, 150, 152, 255);
            colors.pressedColor = Gold;
            colors.colorMultiplier = 1.65f;
            colors.normalColor = colors.selectedColor = new Color(.61f, .61f, .61f);
            button.colors = colors;
            foreach (int x in new[] { -1, 1 })
            foreach (int v in new[] { -1, 1 })
            {
                Detail(plate.transform, x * 20, v * 24, 10, 3, Silver);
                Detail(plate.transform, x * 24, v * 20, 3, 10, Silver);
            }
            return plate.rectTransform;
        }

        private static Image Detail(Transform parent, float x, float y, float w, float h, Color color)
        {
            var part = Box(parent, "Detail", x, y, w, h, color);
            part.raycastTarget = false;
            return part;
        }

        private void UpdateToolbar(string label)
        {
            filterHint = filtered ? $"{label}  ·  {count.text}  ·  F6" : "Filter inventory  ·  F6";
            foreach (var part in funnel.GetComponentsInChildren<Image>(true))
                part.color = filtered ? Gold : Silver;
        }

        private void FindSortControl()
        {
            if (Tracker.ST == null || Tracker.ST.buttonLists == null ||
                Tracker.ST.buttonLists.inventoryButtons == null) return;
            foreach (var obj in Tracker.ST.buttonLists.inventoryButtons)
            {
                if (obj == null) continue;
                var button = obj.GetComponent<Button>();
                if (button == null) continue;
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                {
                    if (button.onClick.GetPersistentMethodName(i) != nameof(UIController.ToggleSortingMenu)) continue;
                    sortControl = button.transform as RectTransform;
                    sortCanvas = button.GetComponentInParent<Canvas>();
                    return;
                }
            }
        }

        private void LateUpdate()
        {
            if (toolbar == null || !launcher.activeInHierarchy) return;
            var canvas = (RectTransform)transform;
            // Fallback for builds that wire the sorting callback at runtime.
            float size = 56;
            var center = new Vector2(35, -554);
            if (sortControl != null && sortCanvas != null && sortControl.gameObject.activeInHierarchy)
            {
                var camera = sortCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : sortCanvas.worldCamera;
                sortControl.GetWorldCorners(corners);
                Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                float scale = canvas.rect.width / Screen.width;
                float width = (max.x - min.x) * scale;
                if (width > 20 && width < 100 && max.x < Screen.width * .15f)
                {
                    size = width;
                    center.x = (min.x + max.x) * .5f * scale;
                    center.y = (min.y - Screen.height) * scale - size * .7f;
                }
            }
            toolbar.localScale = Vector3.one * (size / 56f);
            toolbar.anchoredPosition = center;
            bool showStack = ShowStackAll;
            stackButton.gameObject.SetActive(showStack);
            stackButton.interactable = CanStack();
            filterButton.interactable = clearButton.interactable = CanEditInventory();
            bool stackHover = showStack && RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)stackButton.transform, Input.mousePosition);
            bool showResult = showStack && Time.unscaledTime < stackMessageUntil;
            bool over = RectTransformUtility.RectangleContainsScreenPoint(toolbar, Input.mousePosition);
            bool reset = clear.activeSelf &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)clear.transform, Input.mousePosition);
            if (over || reset) showResult = false;
            bool stackHint = stackHover || showResult;
            hintBox.gameObject.SetActive(over || reset || stackHint);
            if (!over && !reset && !stackHint) return;
            hintBox.anchoredPosition = new Vector2(33, stackHint ? StackY : reset ? -65 : 0);
            hintText.text = showResult ? stackMessage : stackHover ?
                (stackButton.interactable ? "Stack All  ·  All pages, including hidden items" : "Finish the current action first") :
                !filterButton.interactable ? "Finish the current action first" :
                reset ? "Clear filter" : filterHint;
            float w = Mathf.Clamp(hintText.preferredWidth + 26, 110, 500);
            hintBox.sizeDelta = new Vector2(w, 36);
            hintText.rectTransform.sizeDelta = new Vector2(w - 12, 32);
        }
    }
}
