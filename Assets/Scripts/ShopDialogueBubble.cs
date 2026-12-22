using TMPro;
using UnityEngine;

public static class ShopDialogueBubble
{
    public static RectTransform Attach(TMP_Text text)
    {
        RectTransform label = text.rectTransform;
        Transform canvas = label.parent;
        int sibling = label.GetSiblingIndex();
        Vector2 position = new Vector2(-57f, 387f);
        Vector2 size = new Vector2(550f, 118f);
        Color edge = new Color32(96, 51, 32, 255);
        Color paper = new Color32(251, 232, 189, 255);
        var frame = ShopUi.Rect(canvas, "Customer Dialogue Bubble", size, position);
        frame.SetSiblingIndex(sibling);
        // Grow longer complaints upwards. The tail, review button and reply choices stay put.
        var paperArea = ShopUi.Rect(frame, "Parchment", size, Vector2.down * 59);
        paperArea.pivot = new Vector2(.5f, 0);
        var shadow = GardenUI.Pic(paperArea, GardenUI.Rules.paper, 0, 0, size.x, size.y);
        GardenUI.Stretch(shadow.rectTransform);
        shadow.rectTransform.anchoredPosition = new Vector2(1, -5);
        shadow.color = new Color(.12f, .04f, .02f, .39f);
        Vector2 tailPosition = new Vector2(-149f, 6f);
        var tail = ShopUi.Image(paperArea, "Dialogue Tail", new Vector2(38, 38), tailPosition, edge);
        tail.rectTransform.anchorMin = tail.rectTransform.anchorMax = new Vector2(.5f, 0);
        tail.transform.localRotation = Quaternion.Euler(0, 0, 45f);
        var innerTail = ShopUi.Image(paperArea, "Tail Parchment", new Vector2(30, 30), tailPosition, paper);
        innerTail.rectTransform.anchorMin = innerTail.rectTransform.anchorMax = new Vector2(.5f, 0);
        innerTail.transform.localRotation = Quaternion.Euler(0, 0, 45f);
        var face = GardenUI.Pic(paperArea, GardenUI.Rules.paper, 0, 0, size.x, size.y);
        GardenUI.Stretch(face.rectTransform);
        label.SetParent(paperArea, false);
        label.anchorMin = label.anchorMax = label.pivot = new Vector2(0.5f, 0.5f);
        SetComplaintLayout(text, false);
        text.color = new Color32(61, 39, 28, 255);
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMax = 29f;
        text.richText = false;
        text.raycastTarget = false;
        return frame;
    }

    internal static void SetComplaintLayout(TMP_Text text, bool complaint)
    {
        var label = text.rectTransform;
        var paper = (RectTransform)label.parent;
        paper.sizeDelta = complaint ? new Vector2(666, 156) : new Vector2(550, 118);
        label.sizeDelta = complaint ? new Vector2(614, 124) : new Vector2(502, 68);
        label.anchoredPosition = new Vector2(0, complaint ? 2 : 12);
        text.fontSizeMin = complaint ? 18 : 20;
    }
}
