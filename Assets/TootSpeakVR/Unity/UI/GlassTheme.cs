using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TootSpeak.VR.Unity.Robot;

namespace TootSpeak.VR.Unity.UI
{
    /// <summary>
    /// Native uGUI theme inspired by toot-speak's LiquidGlassTheme:
    /// neutral frosted-glass surfaces (8% white wash + hairline specular edge),
    /// celadon for progress/active states, rose quartz for missed weak forms,
    /// pearl solid capsules for primary CTAs. All primitives are native UnityEngine.UI.
    /// </summary>
    public static class GlassTheme
    {
        private static Sprite _roundedSprite;
        private static Sprite _capsuleSprite;
        public static TMP_FontAsset FontSans { get; private set; }
        public static TMP_FontAsset FontSerif { get; private set; }

        public static Sprite RoundedSprite => _roundedSprite ??= CreateRoundedSprite(64, 14);
        public static Sprite CapsuleSprite => _capsuleSprite ??= CreateRoundedSprite(64, 31);

        public static void InitializeFonts()
        {
            FontSans = TMP_Settings.defaultFontAsset;
            FontSerif = FontSans;
        }

        public static RectTransform CreatePanel(Transform parent, string name, Vector2 size, Color color, bool capsule = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = capsule ? CapsuleSprite : RoundedSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return rt;
        }

        public static TextMeshProUGUI CreateText(Transform parent, string name, string content, float fontSize,
            Color color, FontStyles style = FontStyles.Normal, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (FontSans != null) tmp.font = FontSans;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button CreateButton(Transform parent, string label, Vector2 size, Color bg, Color fg,
            float fontSize = 26f, bool prominent = false)
        {
            var rt = CreatePanel(parent, $"Btn_{label}", size, bg, capsule: true);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = rt.GetComponent<Image>();
            var colors = btn.colors;
            colors.highlightedColor = Color.Lerp(bg, Color.white, 0.12f);
            colors.pressedColor = Color.Lerp(bg, RobotPalette.Ink, 0.18f);
            colors.selectedColor = bg;
            btn.colors = colors;
            if (prominent) btn.transform.localScale = Vector3.one;

            var txt = CreateText(rt, "Label", label, fontSize, fg, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(txt.rectTransform);
            return btn;
        }

        public static void Stretch(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        public static void AnchorTop(RectTransform rt, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        private static Sprite CreateRoundedSprite(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Signed distance to rounded rect, softened 1.5px for clean anti-aliased edges in VR
                float px = Mathf.Abs(x - (size - 1) * 0.5f) - (size * 0.5f - radius);
                float py = Mathf.Abs(y - (size - 1) * 0.5f) - (size * 0.5f - radius);
                float qx = Mathf.Max(px, 0f), qy = Mathf.Max(py, 0f);
                float dist = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(px, py), 0f) - radius;
                float alpha = Mathf.Clamp01(0.5f - dist / 1.5f);
                // Subtle top specular highlight baked into the sprite
                float spec = y > size - 3 ? 1.15f : 1.0f;
                tex.SetPixel(x, y, new Color(spec, spec, spec, alpha));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }
    }
}
