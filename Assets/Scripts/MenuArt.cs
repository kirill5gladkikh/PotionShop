using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class MenuArt
{
    private static readonly Dictionary<string, Sprite> sprites = new();

    internal static Sprite Get(string name)
    {
        if (!sprites.TryGetValue(name, out var sprite) || !sprite)
            foreach (var entry in Resources.LoadAll<Sprite>("Followup/MenuSprites"))
                sprites[entry.name] = entry;
        return sprites[name];
    }

    internal static void Style(Button button, string row, TMP_Text label)
    {
        var face = button.GetComponent<Image>();
        face.sprite = Get(row + "Normal");
        face.type = Image.Type.Simple;
        face.preserveAspect = false;
        face.color = Color.white;
        face.raycastTarget = true;
        button.targetGraphic = face;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState {
            highlightedSprite = Get(row + "Hover"),
            selectedSprite = Get(row + "Hover"),
            pressedSprite = Get(row + "Pressed")
        };
        var rect = (RectTransform)button.transform;
        label.rectTransform.sizeDelta = Vector2.Scale(rect.sizeDelta, new Vector2(.72f, .72f));
        label.rectTransform.anchoredPosition = Vector2.up * 2;
        label.font = GardenUI.Rules.font;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.color = GardenUI.Cream;
        label.margin = Vector4.zero;
        label.enableAutoSizing = true;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.fontSizeMin = 14;
        label.fontSizeMax = rect.sizeDelta.y * .45f;
        label.raycastTarget = false;
    }
}
