using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class BerryCrushVisual : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private Sprite juiceDrop;
    [Min(0.01f)] [SerializeField] private float transitionSeconds = 0.06f;
    [Range(0f, 1f)] [SerializeField] private float splashAt = 0.63f;
    [Min(0.01f)] [SerializeField] private float splashDuration = 0.38f;
    [Range(0f, 1f)] [SerializeField] private float splashOpacity = 0.76f;

    private SpriteRenderer primary;
    private SpriteRenderer overlay;
    private SpriteRenderer[] drops;
    private float target;
    private float shown;
    private float splashAge;
    private bool splashed;
    private bool transferred;
    private float pressure;
    private Vector3 restScale;
    private Color juiceColor = Color.white;

    internal void Configure(IngredientData data)
    {
        if (data.category != IngredientKind.Berry || data.processed.Length < 2) return;
        frames = data.processed;
        juiceColor = Color.Lerp(Color.white, data.pigment, .75f);
        transitionSeconds = data.animationSeconds;
    }

    public bool HasFrames => frames != null && frames.Length > 1 &&
        frames[0] != null && frames[frames.Length - 1] != null;

    private void Awake()
    {
        primary = GetComponent<SpriteRenderer>();
        restScale = transform.localScale;
        if (!HasFrames)
            return;

        primary.sprite = frames[0];
        overlay = CreateLayer("Berry crossfade", frames[0], 1);
        if (juiceDrop == null)
            return;

        drops = new SpriteRenderer[4];
        for (int i = 0; i < drops.Length; i++)
            drops[i] = CreateLayer("Painted juice drop", juiceDrop, 2);
    }

    public void SetProgress(float progress)
    {
        target = Mathf.Clamp01(progress);
        pressure = 1;
        if (target >= 1f)
            AdvanceFrames(1f);
    }

    private void Update()
    {
        if (!HasFrames || transferred)
            return;

        if (shown != target)
        {
            float speed = 1f / ((frames.Length - 1) * transitionSeconds);
            AdvanceFrames(Mathf.MoveTowards(shown, target, speed * Time.deltaTime));
        }

        pressure = Mathf.MoveTowards(pressure, 0, Time.deltaTime * 6);
        transform.localScale = Vector3.Scale(restScale, new Vector3(1 + .09f * pressure, 1 - .115f * pressure, 1));
        if (!splashed && target >= splashAt)
        {
            splashed = true;
            ShopJuice.BerryDrops(primary, primary.bounds.center, juiceColor);
        }
        if (splashed && drops != null && splashAge < splashDuration)
            AnimateSplash();
    }

    private void AdvanceFrames(float progress)
    {
        shown = progress;
        float frame = shown * (frames.Length - 1);
        int first = Mathf.FloorToInt(frame);
        float blend = Mathf.SmoothStep(0f, 1f, frame - first);
        primary.sprite = frames[first];
        overlay.enabled = blend > 0.001f && first + 1 < frames.Length;
        if (overlay.enabled)
        {
            overlay.sprite = frames[first + 1];
            overlay.color = new Color(1f, 1f, 1f, blend);
        }
        primary.color = new Color(1f, 1f, 1f, 1f - blend);
    }

    private void AnimateSplash()
    {
        splashAge += Time.deltaTime;
        for (int i = 0; i < drops.Length; i++)
        {
            var drop = drops[i];
            float delay = i * splashDuration * 0.055f;
            float t = Mathf.Clamp01((splashAge - delay) / (splashDuration - delay));
            drop.enabled = t > 0f && t < 1f;
            if (!drop.enabled)
                continue;

            float direction = i % 2 == 0 ? -1f : 1f;
            float spread = 0.35f + i * 0.07f;
            float arc = 4f * t * (1f - t);
            drop.transform.localPosition = new Vector3(direction * spread * t,
                -0.24f + (0.12f + i * 0.035f) * arc, 0f);
            drop.transform.localRotation = Quaternion.Euler(0f, 0f, direction * (16f + t * 20f));
            drop.transform.localScale = Vector3.one * Mathf.Lerp(0.72f + 0.11f * i, 0.35f, t);
            drop.color = new Color(juiceColor.r, juiceColor.g, juiceColor.b, splashOpacity *
                Mathf.SmoothStep(0f, 1f, t * 9f) * (1f - Mathf.SmoothStep(0f, 1f, t)));
        }
    }

    public GameObject CreatePulp()
    {
        transferred = true;
        transform.localScale = restScale;
        overlay.enabled = false;
        if (drops != null)
        {
            foreach (SpriteRenderer drop in drops)
                drop.enabled = false;
        }

        var pulp = new GameObject("Crushed Berry");
        pulp.transform.SetPositionAndRotation(transform.position, transform.rotation);
        pulp.transform.localScale = transform.lossyScale;
        var renderer = pulp.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[frames.Length - 1];
        renderer.sharedMaterial = primary.sharedMaterial;
        renderer.sortingLayerID = primary.sortingLayerID;
        renderer.sortingOrder = primary.sortingOrder + 1;
        return pulp;
    }

    private SpriteRenderer CreateLayer(string label, Sprite sprite, int sortOffset)
    {
        var layer = new GameObject(label);
        layer.transform.SetParent(transform, false);
        var renderer = layer.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = primary.sharedMaterial;
        renderer.sortingLayerID = primary.sortingLayerID;
        renderer.sortingOrder = primary.sortingOrder + sortOffset;
        renderer.enabled = false;
        return renderer;
    }
}
