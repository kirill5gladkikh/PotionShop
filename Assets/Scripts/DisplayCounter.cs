using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class DisplayCounter : MonoBehaviour
{
    public const int RestorationPrice = 35;
    public static bool RestorationOwned { get; private set; }
    private static bool restorationEquipped;
    public static bool RestorationEquipped => restorationEquipped && !WinterFurnishings.IsEquipped(WinterFurnishings.Counters);
    public static readonly Color RestoredTint = new Color32(236, 197, 143, 255);
    [SerializeField] private Sprite restoredSprite;
    [SerializeField] private Sprite winterSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void ResetSession()
    {
        RestorationOwned = false;
        restorationEquipped = false;
    }

    public static bool RestoreOrEquip()
    {
        if (!RestorationOwned && !SceneNavigation.BuyShopUpgrade(RestorationPrice))
            return false;
        RestorationOwned = true;
        restorationEquipped = true;
        WinterFurnishings.Unequip(WinterFurnishings.Counters);
        return true;
    }

    public static void EquipOriginal()
    {
        restorationEquipped = false;
        WinterFurnishings.Unequip(WinterFurnishings.Counters);
    }

    internal static void SaveTo(ChapterSave.Checkpoint saved)
    {
        saved.restored = RestorationOwned;
        saved.restoredEquipped = restorationEquipped;
    }

    internal static void Restore(ChapterSave.Checkpoint saved)
    {
        RestorationOwned = saved.restored;
        restorationEquipped = saved.restored && saved.restoredEquipped;
    }

    private void Awake()
    {
        var artwork = GetComponent<SpriteRenderer>();
        Bounds footprint = artwork.bounds;
        BackEdge = footprint.max.y - .16f;
        var selected = WinterFurnishings.Selected(WinterFurnishings.Counters, WinterFurnishings.Item.Counter, winterSprite);
        if (selected)
            ApplyUpgrade(artwork, selected, footprint);
        else if (RestorationEquipped && restoredSprite)
            ApplyUpgrade(artwork, restoredSprite, footprint);
        else if (RestorationEquipped)
            artwork.color = RestoredTint;

        // Diffuse winter light on the working surface. Keep the wood grain visible.
        var light = Mark(artwork, "Window light", At(4.65f, .52f), new Vector2(10.3f, 1.8f),
            new Color(1, .88f, .59f, .15f));
        light.transform.rotation = Quaternion.Euler(0, 0, 3f);
    }

    internal float BackEdge { get; private set; }
    internal Vector3 At(float x, float depth) => new Vector3(x, BackEdge - depth, transform.position.z);

    internal static SpriteRenderer Mark(SpriteRenderer support, string name, Vector3 center, Vector2 size, Color tint)
    {
        var layer = ShopJuice.LightSprite(support.transform, name, MarketingCanvas.Glow);
        layer.sortingLayerID = support.sortingLayerID;
        layer.sortingOrder = support.sortingOrder;
        var scale = support.transform.lossyScale;
        layer.transform.position = center + Vector3.back * .035f;
        layer.transform.localScale = new Vector3(size.x / scale.x, size.y / scale.y, 1);
        layer.color = tint;
        return layer;
    }

    private readonly Sprite[] panels = new Sprite[2];

    // Only the plain strips on each side of the ornament may grow horizontally.
    // Distances are measured from the outer edge of each original illustration.
    private static (float outer, float inner) PlainStrip(Sprite art) => art.name switch
    {
        "RubyCounter"      => (138, 150),
        "MoonCounter"      => (178, 201),
        "AmberCounter"     => (104, 111),
        "SunflowerCounter" => (100, 115),
        "EnamelCounter"    => (107, 118),
        "CherryCounter"    => (88, 98),
        "MapleCounter"     => (232, 256),
        "RestoredCounter"  => (665, 960),
        "CheapWoodenTable" => (232, 630),
        _ => (art.rect.width * .18f, art.rect.width * .25f)
    };

    private void ApplyUpgrade(SpriteRenderer artwork, Sprite upgraded, Bounds footprint)
    {
        const float frontHeight = 3.26f;
        const float tabletopDepth = 1.04f;
        Rect source = upgraded.rect;
        // The bottom border marks the whole carved front. Use its density on
        // both axes so a circular detail stays circular on every counter.
        float density = upgraded.border.y / frontHeight;
        if (density <= 0) return;
        var (outer, inner) = PlainStrip(upgraded);
        float extension = (footprint.size.x - source.width / density) * .5f;
        float seam = Mathf.Floor(source.width * .5f);
        float trim = upgraded.border.w / density;
        float height = trim + tabletopDepth + frontHeight;
        // The original renderer still supplies the full bounds for counter clicks.
        artwork.forceRenderingOff = true;
        for (int i = 0; i < panels.Length; i++)
        {
            bool left = i == 0;
            Rect half = source;
            if (left) half.xMax = source.x + seam;
            else half.xMin = source.x + seam;
            float center = half.width - inner;
            var border = new Vector4(left ? outer : center, upgraded.border.y,
                left ? center : outer, upgraded.border.w);
            panels[i] = Sprite.Create(upgraded.texture, half, Vector2.one * .5f, density, 0,
                SpriteMeshType.FullRect, border);
            var panel = new GameObject(left ? "Left counter panel" : "Right counter panel").AddComponent<SpriteRenderer>();
            panel.transform.SetParent(transform, true);
            panel.gameObject.layer = gameObject.layer;
            panel.sortingLayerID = artwork.sortingLayerID;
            panel.sortingOrder = artwork.sortingOrder;
            panel.sharedMaterial = artwork.sharedMaterial;
            panel.sprite = panels[i];
            panel.drawMode = SpriteDrawMode.Sliced;
            float width = half.width / density + extension;
            panel.size = new Vector2(width, height);
            panel.transform.position = new Vector3(
                left ? footprint.min.x + width * .5f : footprint.max.x - width * .5f,
                BackEdge + trim - height * .5f, footprint.center.z);
        }
    }

    private void OnDestroy()
    {
        foreach (var panel in panels)
            if (panel) Destroy(panel);
    }
}
