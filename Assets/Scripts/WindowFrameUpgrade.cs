using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class WindowFrameUpgrade : MonoBehaviour
{
    public const int PlasticPrice = 30;
    public static bool PlasticOwned { get; private set; }
    private static bool plasticEquipped;
    public static bool PlasticEquipped => plasticEquipped && !WinterFurnishings.IsEquipped(WinterFurnishings.Frames);

    [SerializeField] private SpriteRenderer scenery;
    [SerializeField] private SpriteRenderer intactGlass;
    [SerializeField] private Sprite brokenGlass;
    [SerializeField] private Sprite plasticFrame;
    [SerializeField] private Sprite winterFrame;
    [SerializeField] private Rect woodenOpening = new Rect(178f / 1655, 145f / 1335, 1286f / 1655, 1080f / 1335);
    [SerializeField] private Rect plasticOpening = new Rect(94f / 1463, 92f / 1224, 1280f / 1463, 1072f / 1224);
    [SerializeField] private Rect winterOpening = new Rect(108f / 1402, 159f / 1122, 1183f / 1402, 842f / 1122);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void ResetSession()
    {
        PlasticOwned = false;
        plasticEquipped = false;
    }

    public static bool BuyOrEquipPlastic()
    {
        if (!PlasticOwned && !SceneNavigation.BuyShopUpgrade(PlasticPrice))
            return false;
        PlasticOwned = true;
        plasticEquipped = true;
        WinterFurnishings.Unequip(WinterFurnishings.Frames);
        return true;
    }

    public static void EquipWooden()
    {
        plasticEquipped = false;
        WinterFurnishings.Unequip(WinterFurnishings.Frames);
    }

    internal static void SaveTo(ChapterSave.Checkpoint saved)
    {
        saved.plastic = PlasticOwned;
        saved.plasticEquipped = plasticEquipped;
    }

    internal static void Restore(ChapterSave.Checkpoint saved)
    {
        PlasticOwned = saved.plastic;
        plasticEquipped = saved.plastic && saved.plasticEquipped;
    }

    private void Awake()
    {
        var frame = GetComponent<SpriteRenderer>();
        Sprite selected = WinterFurnishings.Selected(WinterFurnishings.Frames, WinterFurnishings.Item.Frame, winterFrame);
        bool useWinterFrame = selected != null;
        Rect opening = woodenOpening;
        if (useWinterFrame)
        {
            frame.sprite = selected;
            opening = winterOpening;
        }
        else if (PlasticEquipped && plasticFrame != null)
        {
            frame.sprite = plasticFrame;
            opening = plasticOpening;
        }

        if (scenery != null && scenery.sprite != null)
        {
            Bounds target = scenery.bounds;
            target.size *= 0.985f;
            if (!PlasticEquipped && !useWinterFrame)
            {
                // Fit the landscape to the proportions of the opening, keeping the timber undistorted.
                Vector2 aperture = Vector2.Scale(frame.sprite.bounds.size, opening.size);
                float fit = Mathf.Min(target.size.x / aperture.x, target.size.y / aperture.y);
                target.size = new Vector3(aperture.x * fit, aperture.y * fit, target.size.z);
                Bounds landscape = target;
                landscape.size *= 1f / .985f;
                Fit(scenery, new Rect(0, 0, 1, 1), landscape);
            }
            if (selected && selected != winterFrame)
                FitCarvedFrame(frame, target);
            else
                Fit(frame, opening, target);

            if (intactGlass != null)
            {
                if (!PlasticEquipped && !useWinterFrame && brokenGlass)
                {
                    intactGlass.sprite = brokenGlass;
                    intactGlass.color = Color.white;
                }
                Fit(intactGlass, new Rect(0f, 0f, 1f, 1f), scenery.bounds);
            }
        }

        if (intactGlass != null)
            intactGlass.gameObject.SetActive(PlasticEquipped || useWinterFrame || brokenGlass);
    }

    // The four sprite borders measure the rails around the actual transparent opening.
    // Extend the uprights without stretching the crest or the corner carvings.
    internal static Vector2 CarvedSize(Sprite sprite, float apertureAspect)
    {
        Vector4 b = sprite.border;
        float paneWidth = sprite.rect.width - b.x - b.z;
        return new Vector2(sprite.rect.width, b.y + paneWidth / apertureAspect + b.w);
    }

    private static void FitCarvedFrame(SpriteRenderer frame, Bounds target)
    {
        Sprite sprite = frame.sprite;
        Vector4 b = sprite.border;
        float unit = target.size.x / (sprite.rect.width - b.x - b.z);
        frame.drawMode = SpriteDrawMode.Sliced;
        frame.size = CarvedSize(sprite, target.size.x / target.size.y) / sprite.pixelsPerUnit;
        float scale = unit * sprite.pixelsPerUnit;
        frame.transform.localScale = new Vector3(scale, scale, 1);
        frame.transform.position = new Vector3(target.center.x + (b.z - b.x) * unit * .5f,
            target.center.y + (b.w - b.y) * unit * .5f, frame.transform.position.z);
    }

    private static void Fit(SpriteRenderer layer, Rect opening, Bounds target)
    {
        if (layer.sprite == null)
            return;

        Transform placement = layer.transform;
        Bounds image = layer.sprite.bounds;
        Vector3 parentScale = placement.parent == null ? Vector3.one : placement.parent.lossyScale;
        placement.localScale = new Vector3(
            target.size.x / (image.size.x * opening.width * Mathf.Abs(parentScale.x)),
            target.size.y / (image.size.y * opening.height * Mathf.Abs(parentScale.y)),
            placement.localScale.z);
        Vector3 localCenter = new Vector3(
            image.min.x + image.size.x * opening.center.x,
            image.min.y + image.size.y * opening.center.y,
            0f);
        Vector3 offset = placement.TransformVector(localCenter);
        placement.position = new Vector3(target.center.x - offset.x, target.center.y - offset.y, placement.position.z);
    }
}
