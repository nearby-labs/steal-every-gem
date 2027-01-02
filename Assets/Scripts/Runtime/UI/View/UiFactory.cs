#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    public static class UiFactory
    {
        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size, Vector2 position)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        public static RectTransform Stretch(string name, Transform parent, float left = 0.0f, float top = 0.0f, float right = 0.0f, float bottom = 0.0f)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        public static Image CreateImage(string name, Transform parent, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Text CreateText(
            string name,
            Transform parent,
            string text,
            int fontSize,
            Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal)
        {
            RectTransform rect = CreateRect(name, parent);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = UiTheme.DefaultFont;
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.fontStyle = style;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        public static Button CreateButton(string name, Transform parent, string label, int fontSize = 20)
        {
            RectTransform rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = UiTheme.PanelRaised;
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = UiTheme.PanelRaised;
            colors.highlightedColor = new Color(0.16f, 0.34f, 0.39f, 0.96f);
            colors.pressedColor = new Color(0.09f, 0.22f, 0.27f, 1.0f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.10f, 0.12f, 0.13f, 0.75f);
            colors.colorMultiplier = 1.0f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            Text text = CreateText("Label", rect, label, fontSize, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(12.0f, 4.0f);
            text.rectTransform.offsetMax = new Vector2(-12.0f, -4.0f);
            return button;
        }

        public static RectTransform CreatePill(string name, Transform parent, Color color, out Image image)
        {
            RectTransform rect = CreateRect(name, parent);
            image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        public static HorizontalLayoutGroup AddHorizontalLayout(GameObject target, float spacing, TextAnchor childAlignment = TextAnchor.MiddleLeft)
        {
            var layout = target.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = childAlignment;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static VerticalLayoutGroup AddVerticalLayout(GameObject target, float spacing, TextAnchor childAlignment = TextAnchor.UpperLeft)
        {
            var layout = target.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = childAlignment;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static LayoutElement AddLayoutElement(GameObject target, float preferredWidth = -1.0f, float preferredHeight = -1.0f, float flexibleWidth = -1.0f)
        {
            var element = target.AddComponent<LayoutElement>();
            if (preferredWidth >= 0.0f)
            {
                element.preferredWidth = preferredWidth;
            }

            if (preferredHeight >= 0.0f)
            {
                element.preferredHeight = preferredHeight;
            }

            if (flexibleWidth >= 0.0f)
            {
                element.flexibleWidth = flexibleWidth;
            }

            return element;
        }

        public static void SetSize(RectTransform rect, float width, float height)
        {
            rect.sizeDelta = new Vector2(width, height);
        }

        public static void SetAnchoredPosition(RectTransform rect, float x, float y)
        {
            rect.anchoredPosition = new Vector2(x, y);
        }

        public static void ConfigureGridNavigation(Selectable[] selectables, int columns)
        {
            if (selectables == null || columns <= 0)
            {
                return;
            }

            for (int i = 0; i < selectables.Length; i++)
            {
                if (selectables[i] == null)
                {
                    continue;
                }

                Navigation navigation = selectables[i].navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = i - columns >= 0 ? selectables[i - columns] : null;
                navigation.selectOnDown = i + columns < selectables.Length ? selectables[i + columns] : null;
                navigation.selectOnLeft = i % columns > 0 ? selectables[i - 1] : null;
                navigation.selectOnRight = i % columns < columns - 1 && i + 1 < selectables.Length ? selectables[i + 1] : null;
                selectables[i].navigation = navigation;
            }
        }

        public static void ConfigureVerticalNavigation(Selectable[] selectables)
        {
            ConfigureGridNavigation(selectables, 1);
        }
    }
}
