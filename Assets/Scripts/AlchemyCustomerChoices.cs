using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Resolution = CustomerHistory.Resolution;

internal sealed class AlchemyCustomerChoices
{
    private readonly Button review, refund;
    private readonly RectTransform options;
    private readonly TMP_FontAsset font;
    private static readonly Color Brass = new Color32(193, 151, 84, 255);
    private static readonly Color Dark = new Color32(61, 46, 41, 255);
    private static readonly Color Ivory = new Color32(252, 231, 187, 255);

    internal AlchemyCustomerChoices(RectTransform bubble, TMP_FontAsset font, Action read, Action<Resolution> choose)
    {
        this.font = font;
        review = Add(bubble, new("Hear them out", "Выслушать"), 0, -78, 210, read);
        options = ShopUi.Rect(bubble, "Alchemy remedies", new Vector2(545, 165), new Vector2(0, -132));
        Add(options, new("Try another potion", "Попробовать другое зелье"), -137, 41, 256, () => choose(Resolution.Retry));
        Add(options, new("Fix it for free", "Исправить бесплатно"), 137, 41, 256, () => choose(Resolution.Free));
        refund = Add(options, new("Refund the sale", "Вернуть деньги"), -137, -6, 256, () => choose(Resolution.Refunded));
        Add(options, new("Offer an excuse", "Придумать оправдание"), 137, -6, 256, () => choose(Resolution.Excused));
        Add(options, new("Deal with this later", "Разобраться позже"), 0, -54, 256, () => choose(Resolution.Pending));
        Show(null);
    }

    internal void Show(CustomerHistory.Visit visit)
    {
        bool pending = visit != null && visit.State == Resolution.Pending;
        review.gameObject.SetActive(pending && !visit.Reviewed);
        options.gameObject.SetActive(pending && visit.Reviewed);
        if (pending) refund.interactable = SceneNavigation.Coins >= visit.Payment;
    }

    private Button Add(Transform parent, StoryText caption, float x, float y, float width, Action call)
    {
        var edge = ShopUi.Image(parent, caption.Value, new Vector2(width, 41), new Vector2(x, y), Brass);
        var face = ShopUi.Image(edge.transform, "Wood", new Vector2(width - 4, 37), Vector2.zero, Dark);
        var label = ShopUi.Text(face.transform, caption.Value, new Vector2(width - 12, 35), Vector2.zero, 23, Ivory);
        label.font = font;
        label.enableAutoSizing = true;
        label.fontSizeMin = 16;
        label.fontSizeMax = 23;
        edge.raycastTarget = true;
        var button = edge.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.onClick.AddListener(() => call());
        return button;
    }
}
