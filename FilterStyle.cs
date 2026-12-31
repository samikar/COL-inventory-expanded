using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace InventoryExpanded
{
    internal sealed partial class FilterPanel
    {
        private static readonly Color Ink = new Color32(32, 31, 31, 255);
        private static readonly Color Gold = new Color32(255, 220, 57, 255);
        private static readonly Color Parchment = new Color32(222, 211, 188, 255);
        private readonly List<Sprite> surfaces = new List<Sprite>();
        private Sprite stone, iron, brass, inset;
        private Font inputFont;

        // Draw the frame at half resolution. Nearest-neighbor sampling keeps the
        // stepped corners crisp, and slicing keeps the bevel width constant.
        private Sprite Surface(string name, Color32 face, Color32 light, Color32 dark, bool panel = false)
        {
            int w = panel ? 374 : 32, h = panel ? 286 : 22;
            var pixels = new Color32[w * h];
            var edge = new Color32(16, 15, 16, 255);
            uint seed = 12437;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                int d = Mathf.Min(dx, dy);
                if (dx + dy < (panel ? 4 : 2)) continue;
                bool lit = y >= h - 1 - d || x == d;
                Color32 color = face;
                if (d == 0 || (panel && d == 5)) color = edge;
                else if (d == 1 || (panel && d == 4)) color = lit ^ (d == 4) ? light : dark;
                else if (panel && d < 4) color = new Color32(99, 94, 86, 255);
                else if (panel || d == 2)
                {
                    seed = unchecked(seed * 1664525u + 1013904223u);
                    int shade = (int)(seed >> 29) - 4;
                    color = new Color32((byte)(face.r + shade), (byte)(face.g + shade), (byte)(face.b + shade), 255);
                }
                if (panel && dx < 10 && dy < 10)
                {
                    int radius = Mathf.Abs(dx - 5) + Mathf.Abs(dy - 5);
                    if (radius <= 4) color = radius == 4 ? edge :
                        radius == 3 ? dark : radius == 0 ? (Color32)Gold : new Color32(173, 125, 62, 255);
                }
                pixels[y * w + x] = color;
            }
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, .5f),
                50, 0, SpriteMeshType.FullRect, Vector4.one * (panel ? 10 : 4));
            sprite.name = name;
            surfaces.Add(sprite);
            return sprite;
        }

        private void CreateStyle()
        {
            inputFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            font = ui.characterNameBoxText != null ? ui.characterNameBoxText.font : null;
            if (font == null && ui.pageDisplayBox != null) font = ui.pageDisplayBox.font;
            if (font == null) font = inputFont;
            stone = Surface("Stone", new Color32(64, 61, 59, 255), new Color32(178, 169, 148, 255),
                new Color32(53, 49, 45, 255), true);
            iron = Surface("Iron", new Color32(34, 33, 35, 255), new Color32(126, 124, 120, 255),
                new Color32(76, 72, 71, 255));
            brass = Surface("Brass", new Color32(66, 45, 25, 255), Gold, new Color32(184, 116, 35, 255));
            inset = Surface("Inset", new Color32(27, 25, 24, 255), new Color32(50, 47, 42, 255),
                new Color32(153, 144, 125, 255));
            Debug.Log($"Inventory Expanded: filter window font {font.name}");
        }

        private void OnDestroy()
        {
            RestoreSlots();
            foreach (var sprite in surfaces)
            {
                if (sprite == null) continue;
                Destroy(sprite.texture);
                Destroy(sprite);
            }
        }

        private void Mark(Button button, bool selected)
        {
            button.image.sprite = selected ? brass : iron;
            button.transform.GetChild(0).GetComponent<Text>().color = selected ? Gold : Color.white;
        }

        private void Heading(Transform parent, string title, float y, float gap)
        {
            float line = 354 - gap;
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (gap + line * .5f);
                Detail(parent, x, y - 2, line, 2, Ink);
                Detail(parent, x, y, line, 2, new Color32(153, 136, 105, 255));
                Detail(parent, side * gap, y, 6, 6, Gold).rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            }
            Label(parent, title, 0, y, gap * 2 - 20, 25, 16, Gold);
        }
    }
}
