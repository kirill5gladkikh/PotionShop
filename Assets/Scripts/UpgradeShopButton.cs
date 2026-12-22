using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class UpgradeShopButton : Button
{
    public RectTransform Visual { private get; set; }
    public Image Frame { private get; set; }
    public Color RestColor { private get; set; }
    public Color HoverColor { private get; set; }

    private bool hovered;
    private bool keyboardFocus;
    private bool pressed;
    private float emphasis;
    private float targetScale = 1f;
    private Tween scaleMotion;

    public override void OnPointerEnter(PointerEventData eventData)
    {
        base.OnPointerEnter(eventData);
        keyboardFocus = false;
        hovered = true;
    }

    public override void OnPointerExit(PointerEventData eventData)
    {
        base.OnPointerExit(eventData);
        hovered = false;
        pressed = false;
    }

    public override void OnPointerDown(PointerEventData eventData)
    {
        base.OnPointerDown(eventData);
        if (eventData.button == PointerEventData.InputButton.Left)
            pressed = true;
    }

    public override void OnPointerUp(PointerEventData eventData)
    {
        base.OnPointerUp(eventData);
        if (eventData.button == PointerEventData.InputButton.Left)
            pressed = false;
    }

    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);
        keyboardFocus = !(eventData is PointerEventData);
    }

    public override void OnDeselect(BaseEventData eventData)
    {
        base.OnDeselect(eventData);
        keyboardFocus = false;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        hovered = keyboardFocus = pressed = false;
        emphasis = 0f;
        scaleMotion?.Kill();
        scaleMotion = null;
        targetScale = 1f;
        if (Visual != null)
            Visual.localScale = Vector3.one;
        if (Frame != null)
            Frame.color = RestColor;
    }

    private void Update()
    {
        if (Visual == null || Frame == null)
            return;

        float target = IsInteractable() && (hovered || keyboardFocus) ? 1f : 0f;
        emphasis = Mathf.MoveTowards(emphasis, target, Time.unscaledDeltaTime * 8f);
        float pulse = target > 0f ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f)) : 0f;
        Frame.color = Color.Lerp(RestColor, HoverColor, emphasis * (0.85f + 0.15f * pulse));
        float scale = pressed && IsInteractable() ? .98f : 1f + .025f * target;
        if (targetScale == scale) return;
        targetScale = scale;
        scaleMotion?.Kill();
        scaleMotion = Visual.DOScale(Vector3.one * scale, .14f).SetEase(Ease.OutCubic)
            .SetUpdate(true).SetLink(gameObject);
    }
}
