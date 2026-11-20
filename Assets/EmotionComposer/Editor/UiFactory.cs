using EmotionComposer.UI.Graphics;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.EditorTools
{
    /// <summary>
    /// シーン自動生成用の uGUI 部品ファクトリ。
    /// 座標は「親の左上を原点、下向きが +y」のピクセル指定(1920x1080基準)。
    /// </summary>
    internal sealed class UiFactory
    {
        private const int UiLayer = 5;
        private readonly TMP_FontAsset _font;

        public UiFactory(TMP_FontAsset font)
        {
            _font = font;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = UiLayer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>親いっぱいに広げる(inset で内側に余白)</summary>
        public static RectTransform Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        /// <summary>親の左上基準で配置(ピボットは中心。拡大演出が中心から行われるように)</summary>
        public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
            return rt;
        }

        public RectTransform Container(string name, Transform parent, bool stretch = true)
        {
            var rt = NewRect(name, parent);
            if (stretch) Stretch(rt);
            return rt;
        }

        public TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align, float x, float y, float w, float h, bool bold = false)
        {
            var rt = Place(NewRect(name, parent), x, y, w, h);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (_font != null) t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            if (bold) t.fontStyle = FontStyles.Bold;
            return t;
        }

        public static RoundedRectGraphic RoundRect(Transform parent, string name, Color color, float radius,
            float x, float y, float w, float h, bool raycast = false)
        {
            var rt = Place(NewRect(name, parent), x, y, w, h);
            return AddRoundRect(rt, color, radius, raycast);
        }

        public static RoundedRectGraphic AddRoundRect(RectTransform rt, Color color, float radius, bool raycast = false)
        {
            var g = rt.gameObject.AddComponent<RoundedRectGraphic>();
            g.color = color;
            g.Radius = radius;
            g.raycastTarget = raycast;
            return g;
        }

        public static CircleGraphic Circle(Transform parent, string name, Color color, float x, float y, float w, float h, float ring = 0f)
        {
            var rt = Place(NewRect(name, parent), x, y, w, h);
            var g = rt.gameObject.AddComponent<CircleGraphic>();
            g.color = color;
            g.RingThickness = ring;
            g.raycastTarget = false;
            return g;
        }

        /// <summary>角丸ボタン(背景+ラベル)</summary>
        public Button Button(Transform parent, string name, string label, float fontSize,
            Color bgColor, Color textColor, float x, float y, float w, float h, float radius = 24f)
        {
            var bg = RoundRect(parent, name, bgColor, radius, x, y, w, h, true);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.82f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;

            var t = Text(bg.transform, "Label", label, fontSize, textColor, TextAlignmentOptions.Center, 0, 0, w, h, true);
            Stretch(t.rectTransform);
            return button;
        }

        // ---- SerializedObject 経由でprivateフィールドを設定する ----

        public static void Set(Object target, string prop, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogError($"[Setup] {target.GetType().Name}.{prop} が見つかりません"); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetInt(Object target, string prop, int value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogError($"[Setup] {target.GetType().Name}.{prop} が見つかりません"); return; }
            p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetArray(Object target, string prop, Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogError($"[Setup] {target.GetType().Name}.{prop} が見つかりません"); return; }
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
