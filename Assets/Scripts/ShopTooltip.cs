using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

internal sealed class ShopTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    // The shelf is in world space and the plate has a separate, lower canvas.
    // All hover text belongs to the shop HUD, above the cauldron and its glow.
    internal sealed class Sign
    {
        readonly RectTransform canvas, board;
        readonly TMP_Text label;

        internal Sign(Canvas hud, string name, float points = 21)
        {
            canvas = (RectTransform)hud.rootCanvas.transform;
            board = GardenUI.Pic(canvas, GardenUI.Rules.wood, 0, 0, 192, 45).rectTransform;
            board.name = name;
            label = GardenUI.Label(board, "", 0, 0, 156, 30, points, GardenUI.Cream);
            label.richText = false;
            Hide();
        }

        internal void Show(string text, Vector2 screen, float offset, float maxWidth = 332, bool fixedHeight = false)
        {
            if (!board) return;
            if (label.text != text)
            {
                label.text = text;
                float width = Mathf.Clamp(Mathf.Ceil(label.preferredWidth) + 46, 192, maxWidth);
                float height = text.Contains("\n") ? 64 : 45;
                board.sizeDelta = new Vector2(width, height);
                label.rectTransform.sizeDelta = new Vector2(width - 38, height - 14);
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out var point);
            Vector2 half = board.sizeDelta * .5f;
            point.y = fixedHeight ? canvas.rect.yMax - 161 : point.y + offset;
            point.x = Mathf.Clamp(point.x, canvas.rect.xMin + half.x + 8, canvas.rect.xMax - half.x - 8);
            point.y = Mathf.Clamp(point.y, canvas.rect.yMin + half.y + 8, canvas.rect.yMax - half.y - 8);
            board.localPosition = point;
            board.SetAsLastSibling();
            board.gameObject.SetActive(true);
        }

        internal void Hide()
        {
            if (board) board.gameObject.SetActive(false);
        }
    }

    private Sign sign;
    private StoryText caption;
    private bool above, counter, reputation;

    internal void Initialize(StoryText caption, bool showAbove, bool isCounter = false, bool reputation = false)
    {
        this.caption = caption;
        above = showAbove;
        counter = isCounter;
        this.reputation = reputation;
        sign = new Sign(GetComponentInParent<Canvas>(), "Shop tooltip");
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (RecipeJournal.IsOpen || NarrativeManager.InputBlocked) return;
        var rect = (RectTransform)transform;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        string text = reputation
            ? GardenUI.L($"Reputation · +{SceneNavigation.ReputationBonus}% per sale",
                $"Репутация · +{SceneNavigation.ReputationBonus}% к цене зелья")
            : caption.Value;
        float offset = rect.rect.height * .5f + 31;
        sign.Show(text, screen, above ? offset : -offset, fixedHeight: counter);
    }

    public void OnPointerExit(PointerEventData eventData) => sign?.Hide();
    private void OnDisable() => sign?.Hide();
}
