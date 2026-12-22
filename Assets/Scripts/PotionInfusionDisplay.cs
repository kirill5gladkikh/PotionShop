using TMPro;
using UnityEngine;

public sealed class PotionInfusionDisplay : MonoBehaviour
{
    private static Sprite white;
    private static readonly Color Green = new Color32(124, 224, 125, 255);
    private static readonly Color Amber = new Color32(227, 181, 100, 255);
    private PotionInventory inventory;
    private PotionInventory.StoredPotion potion;
    private SpriteRenderer bottle;
    private SpriteRenderer outline, contact;
    private BottleLight glow;
    private Transform home;
    private Transform indicator;
    private SpriteRenderer rim, track, fill;
    private TextMeshPro timer;
    private MeshRenderer timerRenderer;
    private Bounds localBottleBounds;
    private int lastSeconds = -1;
    public SpriteRenderer[] OriginalRenderers { get; private set; }

    public void Initialize(PotionInventory source, PotionInventory.StoredPotion data,
        Material outlineMaterial, Sprite sealedBottleSilhouette)
    {
        inventory = source;
        potion = data;
        bottle = GetComponent<SpriteRenderer>();
        OriginalRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        localBottleBounds = new Bounds(transform.InverseTransformPoint(bottle.bounds.center), Vector3.zero);
        foreach (var renderer in OriginalRenderers)
        {
            localBottleBounds.Encapsulate(transform.InverseTransformPoint(renderer.bounds.min));
            localBottleBounds.Encapsulate(transform.InverseTransformPoint(renderer.bounds.max));
        }

        glow = new BottleLight(bottle);
        home = transform.parent;
        contact = DisplayCounter.Mark(bottle, "Glass contact", new Vector3(bottle.bounds.center.x,
            home.position.y, bottle.transform.position.z), new Vector2(bottle.bounds.size.x * 1.45f, .22f),
            new Color(.13f, .04f, .08f, .53f));
        contact.sortingOrder = bottle.sortingOrder - 1;
        indicator = new GameObject("Infusion Indicator").transform;
        indicator.SetParent(transform, false);
        if (white == null)
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f, 1f);
        track = SpriteLayer(indicator, "Progress Track", white, new Color32(62, 37, 25, 255));
        rim = SpriteLayer(indicator, "Progress Rim", white, new Color32(168, 118, 68, 255));
        rim.transform.localScale = new Vector3(0.80f, 0.132f, 1);
        rim.sortingOrder = 200;
        track.transform.localScale = new Vector3(0.756f, 0.091f, 1);
        fill = SpriteLayer(indicator, "Progress Fill", white, Amber);

        var timerObject = new GameObject("Infusion Countdown");
        timerObject.transform.SetParent(indicator, false);
        timer = timerObject.AddComponent<TextMeshPro>();
        timerRenderer = timerObject.GetComponent<MeshRenderer>();
        timer.font = ShopUi.SignFont;
        timer.fontSize = 2.65f;
        timer.outlineColor = new Color32(51, 22, 19, 255);
        timer.outlineWidth = .19f;
        timer.color = new Color32(255, 230, 181, 255);
        timer.alignment = TextAlignmentOptions.Center;
        timer.rectTransform.sizeDelta = new Vector2(1.2f, 0.4f);
        timer.transform.localPosition = new Vector3(0f, .18f, 0f);

        if (outlineMaterial != null && sealedBottleSilhouette != null)
        {
            outline = SpriteLayer(transform, "Ready Outline", sealedBottleSilhouette, Green);
            outline.sharedMaterial = outlineMaterial;
            outline.enabled = false;
        }
        UpdateDisplay();
    }

    private SpriteRenderer SpriteLayer(Transform parent, string title, Sprite sprite, Color color)
    {
        var layer = new GameObject(title).AddComponent<SpriteRenderer>();
        layer.transform.SetParent(parent, false);
        layer.sprite = sprite;
        layer.color = color;
        layer.sortingLayerID = bottle.sortingLayerID;
        return layer;
    }

    internal void HideForDelivery()
    {
        enabled = false;
        if (indicator) indicator.gameObject.SetActive(false);
        if (outline) outline.enabled = false;
        if (contact) contact.enabled = false;
        glow.Show(false, false);
    }

    private void LateUpdate()
    {
        if (inventory != null)
            UpdateDisplay();
    }

    private void UpdateDisplay()
    {
        contact.enabled = transform.parent == home;
        double remaining = inventory.GetRemainingTime(potion);
        bool ready = potion.isInfusing && remaining <= 0;
        glow.Show(false, ready);
        if (ready && !potion.readyGlintPlayed)
        {
            potion.readyGlintPlayed = true;
            ShopJuice.Sparkle(bottle, bottle.bounds.center + Vector3.up * bottle.bounds.extents.y * .65f);
        }
        float duration = potion.infusionDuration > 0f ? potion.infusionDuration : inventory.GetInfusionDuration(potion.potionName);
        float progress = ready ? 1f : Mathf.Clamp01(1f - (float)remaining / Mathf.Max(duration, 0.01f));
        Vector3 scale = transform.lossyScale;
        indicator.localScale = new Vector3(1f / Mathf.Max(Mathf.Abs(scale.x), 0.001f),
            1f / Mathf.Max(Mathf.Abs(scale.y), 0.001f), 1);
        indicator.position = transform.TransformPoint(new Vector3(localBottleBounds.center.x, localBottleBounds.max.y, 0f)) +
            Vector3.up * 0.20f;

        int order = bottle.sortingOrder + 410;
        rim.enabled = !ready;
        track.enabled = !ready;
        rim.sortingOrder = order;
        track.sortingOrder = order + 1;
        fill.sortingOrder = order + 2;
        fill.color = ready ? Green : Amber;
        fill.enabled = !ready && progress > 0.001f;
        float width = 0.744f * progress;
        fill.transform.localScale = new Vector3(width, 0.080f, 1f);
        fill.transform.localPosition = Vector3.left * ((0.744f - width) * 0.5f);

        timer.gameObject.SetActive(!ready);
        if (!ready)
        {
            int seconds = Mathf.CeilToInt((float)remaining);
            if (seconds != lastSeconds)
            {
                timer.text = (seconds / 60).ToString() + ":" + (seconds % 60).ToString("00");
                lastSeconds = seconds;
            }
            timerRenderer.sortingLayerID = bottle.sortingLayerID;
            timerRenderer.sortingOrder = order + 3;
        }

        if (outline != null)
        {
            outline.enabled = ready;
            outline.sortingOrder = order - 1;
            if (ready)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f + potion.slotIndex * 1.1f);
                outline.color = new Color(Green.r, Green.g, Green.b, 0.28f + pulse * 0.24f);
            }
        }
    }
}
