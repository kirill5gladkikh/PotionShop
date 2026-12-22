using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class GardenUI
{
    internal static readonly Color Cream = new Color32(255, 240, 202, 255);
    internal static readonly Color Ink = new Color32(67, 35, 38, 255);
    internal static readonly Color Pine = new Color32(28, 82, 69, 255);
    internal static readonly Color Gold = new Color32(255, 213, 126, 255);
    internal static GreenhouseSettings Rules => ChapterTwo.Settings;

    internal static string L(string english, string russian) => GameLanguage.IsRussian ? russian : english;

    internal static RectTransform Node(Transform parent, string name, float x, float y, float w, float h)
        => ShopUi.Rect(parent, name, new Vector2(w, h), new Vector2(x, y));

    internal static Image Pic(Transform parent, Sprite sprite, float x, float y, float w, float h)
    {
        var image = ShopUi.Image(parent, sprite ? sprite.name : "Backdrop",
            new Vector2(w, h), new Vector2(x, y), Color.white, sprite);
        if (sprite && sprite.border != Vector4.zero)
        {
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
        }
        return image;
    }

    internal static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal static TMP_Text Label(Transform parent, string value, float x, float y, float w, float h,
        float size, Color color, bool bold = false)
    {
        var label = ShopUi.Text(parent, value, new Vector2(w, h), new Vector2(x, y), size, color);
        label.name = "Caption";
        label.font = Rules.font;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.fontSizeMax = size;
        label.fontSizeMin = size * .68f;
        label.enableAutoSizing = true;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    internal static Button Click(Image image, Action action)
    {
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = button.colors;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.1f);
        colors.pressedColor = new Color(.82f, .76f, .69f);
        colors.disabledColor = new Color(.68f, .68f, .68f, .91f);
        button.colors = colors;
        button.onClick.AddListener(() => action());
        return button;
    }

    internal static Button ActionButton(Transform parent, string caption, float x, float y,
        float w, float h, Action action)
    {
        var frame = Pic(parent, Rules.wood, x, y, w, h);
        frame.name = caption;
        Label(frame.transform, caption, 0, 0, w - 34, h - 14, 25, Cream, true);
        return Click(frame, action);
    }
}
