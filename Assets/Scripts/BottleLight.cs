using UnityEngine;

// Separate backlights keep the glass, liquid, drag bounds and hit tests unchanged.
internal sealed class BottleLight
{
    private readonly SpriteRenderer glass, outer, inner;

    internal BottleLight(SpriteRenderer glass)
    {
        this.glass = glass;
        outer = ShopJuice.LightSprite(glass.transform, "Bottle aureole", MarketingCanvas.Glow);
        inner = ShopJuice.LightSprite(glass.transform, "Bottle radiance", MarketingCanvas.Glow);
        outer.sortingLayerID = inner.sortingLayerID = glass.sortingLayerID;
        outer.enabled = inner.enabled = false;
    }

    internal void Dispose()
    {
        if (outer) Object.Destroy(outer.gameObject);
        if (inner) Object.Destroy(inner.gameObject);
    }

    internal void Show(bool hint, bool ready)
    {
        if (!glass || !outer || !inner) return;
        outer.enabled = hint || ready;
        inner.enabled = ready;
        if (!outer.enabled) return;
        var bounds = glass.sprite.bounds;
        outer.transform.localPosition = inner.transform.localPosition = bounds.center;
        outer.sortingOrder = glass.sortingOrder - 2;
        inner.sortingOrder = glass.sortingOrder - 1;
        float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 3.5f);
        outer.transform.localScale = Vector3.Scale(bounds.size, ready
            ? new Vector3(2.95f, 2.24f, 1) : new Vector3(2.10f, 1.66f, 1));
        outer.color = ready ? new Color(.39f, 1, .77f, .61f + .20f * pulse)
                            : new Color(1, .79f, .36f, .31f + .21f * pulse);
        if (!ready) return;
        inner.transform.localScale = Vector3.Scale(bounds.size, new Vector3(2.04f, 1.64f, 1));
        inner.color = new Color(1, .94f, .55f, .74f + .18f * pulse);
    }
}
