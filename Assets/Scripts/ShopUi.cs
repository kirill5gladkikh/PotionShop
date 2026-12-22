using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class ShopUi
{
    private static TMP_FontAsset signFont;
    internal static TMP_FontAsset SignFont
    {
        get
        {
            if (signFont) return signFont;
            var source = Resources.Load<Font>("Followup/Lobster-Regular");
            if (!source) return GardenUI.Rules.font;
            signFont = TMP_FontAsset.CreateFontAsset(source);
            if (!signFont) return GardenUI.Rules.font;
            signFont.name = "Potion Shop lettering";
            signFont.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { GardenUI.Rules.font };
            return signFont;
        }
    }

    public static RectTransform Rect(Transform parent, string name, Vector2 size, Vector2 position)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    public static Image Image(Transform parent, string name, Vector2 size, Vector2 position, Color color, Sprite sprite = null)
    {
        var image = Rect(parent, name, size, position).gameObject.AddComponent<Image>();
        image.color = color;
        image.sprite = sprite;
        image.preserveAspect = sprite != null;
        image.raycastTarget = false;
        return image;
    }

    public static TMP_Text Text(Transform parent, string value, Vector2 size, Vector2 position, float points, Color color)
    {
        var label = Rect(parent, value, size, position).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = value;
        label.fontSize = points;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }
}
