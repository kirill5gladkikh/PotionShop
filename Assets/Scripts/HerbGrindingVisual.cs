using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class HerbGrindingVisual : MonoBehaviour
{
    [SerializeField] private Sprite[] stages;
    private SpriteRenderer primary;
    private SpriteRenderer blendLayer;

    public bool HasStages => stages != null && stages.Length >= 2 &&
        stages[0] != null && stages[stages.Length - 1] != null;

    internal void Configure(IngredientData data)
    {
        stages = data.processed;
    }

    private void Awake()
    {
        if (!HasStages)
            return;

        primary = GetComponent<SpriteRenderer>();
        primary.sprite = stages[0];
        blendLayer = CreateLayer("Herb stage blend", stages[0], 1);
    }

    public void SetProgress(float progress)
    {
        if (!primary || !HasStages) return;
        // Each drawing already includes the crushed leaves at its own scale.
        // Keep a solid center through the short overlap between drawings.
        float frame = Mathf.Clamp01(progress) * (stages.Length - 1);
        int index = Mathf.FloorToInt(frame);
        float mix = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, .82f, frame - index));
        primary.sprite = stages[index];
        primary.color = new Color(1, 1, 1, 1f - mix * mix);
        blendLayer.enabled = index + 1 < stages.Length && mix > 0f;
        if (!blendLayer.enabled) return;
        blendLayer.sprite = stages[index + 1];
        blendLayer.color = new Color(1, 1, 1, mix);
    }

    public GameObject CreatePaste()
    {
        SetProgress(1f);
        var paste = new GameObject("Ground Herb");
        paste.transform.SetPositionAndRotation(transform.position, transform.rotation);
        paste.transform.localScale = transform.lossyScale;
        var renderer = paste.AddComponent<SpriteRenderer>();
        renderer.sprite = stages[stages.Length - 1];
        renderer.sharedMaterial = primary.sharedMaterial;
        renderer.sortingLayerID = primary.sortingLayerID;
        renderer.sortingOrder = primary.sortingOrder + 1;
        return paste;
    }

    private SpriteRenderer CreateLayer(string label, Sprite sprite, int sortingOffset)
    {
        var layer = new GameObject(label);
        layer.transform.SetParent(transform, false);
        var renderer = layer.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = primary.sharedMaterial;
        renderer.sortingLayerID = primary.sortingLayerID;
        renderer.sortingOrder = primary.sortingOrder + sortingOffset;
        renderer.enabled = false;
        return renderer;
    }
}
