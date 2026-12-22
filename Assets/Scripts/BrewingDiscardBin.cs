using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(IngredientManager))]
public sealed class BrewingDiscardBin : MonoBehaviour
{
    [SerializeField] private Sprite binSprite;
    [SerializeField] private GameObject[] ingredients;
    [SerializeField] private SceneNavigation navigation;
    [SerializeField] private PestleController pestle;
    [SerializeField] private Vector2 position = new Vector2(-5.27f, -3.57f);

    private readonly Dictionary<string, GameObject> originals = new Dictionary<string, GameObject>();
    private readonly List<GameObject> liveIngredients = new List<GameObject>();
    private readonly List<GameObject> stocked = new List<GameObject>();
    private IngredientManager manager;
    private Transform templates;
    private SpriteRenderer bin;
    private SpriteRenderer carried;
    private SpriteRenderer source;
    private GameObject dragged;
    private GameObject leftDrag;
    private Camera mainCamera;
    private int stockSerial;
    private RectTransform ingredientTag;
    private TMP_Text tagTitle;

    internal bool HasExtraGrindingHerb
    {
        get
        {
            foreach (GameObject item in stocked)
                if (item && item.TryGetComponent(out DragIngredient herb) && herb.IsInMortar && !herb.grindIngredient.IsFinished)
                    return true;
            return false;
        }
    }

    private void Awake()
    {
        gameObject.AddComponent<WorkshopAtmosphere>();
        manager = GetComponent<IngredientManager>();
        manager.DiscardBin = this;
        templates = new GameObject("Ingredient reset templates").transform;
        templates.SetParent(transform, false);
        templates.gameObject.SetActive(false);
        foreach (GameObject ingredient in ingredients)
        {
            GameObject original = Instantiate(ingredient, templates, true);
            originals.Add(ingredient.name, original);
            liveIngredients.Add(ingredient);
            ConfigureBaseIngredient(ingredient);
        }

        bin = new GameObject("Ingredient Scrap Bowl").AddComponent<SpriteRenderer>();
        bin.transform.SetParent(transform, false);
        bin.transform.position = new Vector3(position.x, position.y, 0f);
        bin.sprite = binSprite;
        bin.sortingOrder = 1;
        if (binSprite != null)
            bin.transform.localScale = Vector3.one * (2.03f / binSprite.bounds.size.x);

        carried = new GameObject("Dragged ingredient preview").AddComponent<SpriteRenderer>();
        carried.transform.SetParent(transform, false);
        carried.sortingOrder = 50;
        carried.enabled = false;
        mainCamera = Camera.main;
        if (navigation && navigation.returnButton)
        {
            var panel = GardenUI.Pic(navigation.returnButton.transform.parent, GardenUI.Rules.wood, 0, 0, 248, 48);
            panel.name = "Ingredient label";
            panel.raycastTarget = false;
            ingredientTag = panel.rectTransform;
            tagTitle = GardenUI.Label(panel.transform, "", 0, 0, 214, 34, 22, GardenUI.Cream);
            ingredientTag.gameObject.SetActive(false);
        }
    }

    internal bool TryStock(IngredientData data)
    {
        if (!data || !AlchemySession.Available(data) || manager.HasTwoIngredients() || !manager.HasSupply(data)) return false;

        string templateName = data.category switch
        {
            IngredientKind.Berry => "RedBerry",
            IngredientKind.Root => "GoldenRoot",
            IngredientKind.Mushroom => "PurpleMushroom",
            IngredientKind.Flower => "BlueFlower",
            _ => "Herb"
        };
        if (!originals.TryGetValue(templateName, out var template)) return false;
        for (int i = stocked.Count - 1; i >= 0; i--)
        {
            var item = stocked[i];
            if (!item || manager.IsOnWorkbench(item.name) || manager.WasAdded(item.name)) continue;
            stocked.RemoveAt(i);
            liveIngredients.Remove(item);
            item.SetActive(false);
            Destroy(item);
        }
        GameObject itemRoot = Instantiate(template, templates, true);
        itemRoot.name = data.id + "#" + ++stockSerial;
        itemRoot.transform.position = new Vector3(6.66f, -2.7f, template.transform.position.z);
        if (itemRoot.TryGetComponent(out DragIngredient herb))
        {
            herb.IngredientOnly = true;
            herb.grindIngredient.IngredientOnly = true;
            herb.grindIngredient.Configure(data);
            if (data.whole && data.processed.Length > 1)
                itemRoot.GetComponent<HerbGrindingVisual>().Configure(data);
        }
        itemRoot.GetComponent<BerryCrushVisual>()?.Configure(data);
        itemRoot.GetComponent<GoldenRootCutting>()?.Configure(data);
        itemRoot.GetComponent<MushroomTear>()?.Configure(data);
        itemRoot.GetComponent<IngredientSelector>()?.Configure(data);
        // Keep the extra specimen inside the free space to the right of the cauldron.
        if (itemRoot.TryGetComponent(out SpriteRenderer art) && art.sprite)
        {
            float width = art.sprite.bounds.size.x * itemRoot.transform.lossyScale.x;
            if (width > 2.55f) itemRoot.transform.localScale *= 2.55f / width;
        }
        stocked.Add(itemRoot);
        liveIngredients.Add(itemRoot);
        itemRoot.transform.SetParent(null, true);
        ShopMotion.Settle(itemRoot.transform, itemRoot.transform.position, .23f, .23f);
        navigation.BrewingNotice(new StoryText("Ingredient placed on the shelf.", "Ингредиент появился на полке."));
        ShopActionAudio.Play(ShopActionAudio.Cue.IngredientPlaced);
        return true;
    }

    internal SpriteRenderer StockedIngredient(string id)
    {
        foreach (var item in liveIngredients)
        {
            if (!item || !item.activeInHierarchy ||
                (item.name != id && !item.name.StartsWith(id + "#", System.StringComparison.Ordinal))) continue;
            if (item.TryGetComponent<Collider2D>(out var collider) && collider.enabled)
                return item.GetComponent<SpriteRenderer>();
        }
        return null;
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || mainCamera == null || RecipeJournal.BlocksBrewingInput)
        {
            if (ingredientTag) ingredientTag.gameObject.SetActive(false);
            HideDestination();
            CancelDrag();
            leftDrag = null;
            return;
        }

        Vector2 screen = mouse.position.ReadValue();
        Vector3 point = mainCamera.ScreenToWorldPoint(
            new Vector3(screen.x, screen.y, -mainCamera.transform.position.z));
        ShowIngredientTag(point, !mouse.leftButton.isPressed && !mouse.rightButton.isPressed &&
            !mouse.leftButton.wasReleasedThisFrame && !mouse.rightButton.wasReleasedThisFrame);
        if (ShopMotion.WorldPress && dragged == null)
            FindIngredient(point, out leftDrag, false);
        if (mouse.leftButton.wasReleasedThisFrame)
        {
            if (leftDrag != null)
                TryDrop(leftDrag, point);
            leftDrag = null;
        }

        if (mouse.rightButton.wasPressedThisFrame && !mouse.leftButton.isPressed)
            PickUp(point);

        if (dragged == null)
            return;

        carried.transform.position = point;
        if (mouse.rightButton.wasReleasedThisFrame)
        {
            GameObject ingredient = dragged;
            CancelDrag();
            TryDrop(ingredient, point);
        }
        else if (!mouse.rightButton.isPressed)
        {
            CancelDrag();
        }
    }

    private sealed class Destination
    {
        internal readonly GameObject root;
        private readonly SpriteRenderer rim;
        private readonly SpriteRenderer[] motes = new SpriteRenderer[8];
        private readonly Vector2 half;
        private readonly bool round;
        private readonly Texture2D glow;

        internal Destination(Collider2D target, Transform owner)
        {
            var artwork = target.GetComponent<SpriteRenderer>();
            round = target is CircleCollider2D;
            root = new GameObject(round ? "Mortar rim light" : "Board edge light");
            root.transform.SetParent(owner, false);
            root.transform.position = artwork.bounds.center + (round ? Vector3.zero : Vector3.up * .08f);
            float radius = Mathf.Min(artwork.bounds.extents.x, artwork.bounds.extents.y);
            half = round ? Vector2.one * (radius * .88f) :
                Vector2.Scale(artwork.bounds.extents, new Vector2(.90f, .82f));

            // World-space distance keeps the light band equally thick on a circle and a board.
            const int density = 88;
            int width = Mathf.CeilToInt((half.x + .24f) * 2 * density);
            int height = Mathf.CeilToInt((half.y + .24f) * 2 * density);
            glow = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, name = root.name };
            var pixels = new Color32[width * height];
            float bevel = round ? half.x : .39f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = Mathf.Abs((x + .5f - width * .5f) / density) - half.x + bevel;
                float v = Mathf.Abs((y + .5f - height * .5f) / density) - half.y + bevel;
                float d = Mathf.Abs(Mathf.Sqrt(Mathf.Max(u, 0) * Mathf.Max(u, 0) +
                    Mathf.Max(v, 0) * Mathf.Max(v, 0)) + Mathf.Min(Mathf.Max(u, v), 0) - bevel);
                float bright = 1 - Mathf.SmoothStep(0, 1, (d - .008f) / .029f);
                float haze = 1 - Mathf.SmoothStep(0, 1, d / .19f);
                pixels[y * width + x] = new Color(1, .63f + .36f * bright, .09f + .69f * bright,
                    Mathf.Max(bright, .76f * haze * haze));
            }
            glow.SetPixels32(pixels);
            glow.Apply(false, true);
            rim = ShopJuice.LightSprite(root.transform, "Gilded rim",
                Sprite.Create(glow, new Rect(0, 0, width, height), Vector2.one * .5f, density));
            rim.sortingLayerID = artwork.sortingLayerID;
            rim.sortingOrder = artwork.sortingOrder + 1;
            for (int i = 0; i < motes.Length; i++)
            {
                var star = motes[i] = ShopJuice.LightSprite(root.transform, "Glint", ShopJuice.Glint);
                star.sortingLayerID = rim.sortingLayerID;
                star.sortingOrder = rim.sortingOrder + 1;
            }
        }

        internal void Show(bool near)
        {
            root.SetActive(true);
            float t = Time.unscaledTime;
            rim.color = near ? new Color(1, 1, 1, 1) :
                new Color(1, .93f, .90f, .77f + .13f * Mathf.Sin(t * 5));
            for (int i = 0; i < motes.Length; i++)
            {
                var star = motes[i];
                float a = i * Mathf.PI / 4 + (round ? .35f * t : .09f * Mathf.Sin(t * 1.8f + i));
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                if (!round) dir *= .95f / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y));
                float twinkle = .5f + .5f * Mathf.Cos(5 * t + i * 2.4f);
                star.transform.localPosition = Vector2.Scale(dir, half);
                star.transform.localScale = new Vector3(.82f, 1.15f, 1) * ((near ? .13f : .08f) + .16f * twinkle);
                star.color = new Color(1, 1, .84f, .36f + .64f * twinkle);
            }
        }

        internal void Dispose()
        {
            if (rim) Object.Destroy(rim.sprite);
            Object.Destroy(glow);
        }
    }

    private readonly Dictionary<Collider2D, Destination> destinations = new();
    private Destination activeDestination;
    private int guideFrame = -1;

    // Each drag handler supplies the same collider that will accept the drop.
    internal void GuideDrop(Collider2D surface, Vector3 ingredientCenter)
    {
        if (!surface || manager.HasTwoIngredients()) return;
        if (!destinations.TryGetValue(surface, out var next))
        {
            if (!surface.TryGetComponent<SpriteRenderer>(out var renderer) || !renderer.sprite) return;
            destinations.Add(surface, next = new Destination(surface, transform));
        }
        guideFrame = Time.frameCount;
        if (activeDestination != next) HideDestination();
        activeDestination = next;
        next.Show(surface.OverlapPoint(ingredientCenter));
    }

    private void LateUpdate()
    {
        if (guideFrame != Time.frameCount && activeDestination != null) HideDestination();
    }

    private void HideDestination()
    {
        if (activeDestination != null) activeDestination.root.SetActive(false);
        activeDestination = null;
    }

    private void OnDestroy()
    {
        foreach (var target in destinations.Values) target.Dispose();
    }

    private SpriteRenderer FindIngredient(Vector3 point, out GameObject ingredient, bool workbenchOnly = true)
    {
        SpriteRenderer best = null;
        ingredient = null;
        foreach (GameObject candidate in liveIngredients)
        {
            if (!candidate || (workbenchOnly ? !manager.IsOnWorkbench(candidate.name) : manager.WasAdded(candidate.name)))
                continue;

            foreach (SpriteRenderer renderer in candidate.GetComponentsInChildren<SpriteRenderer>())
            {
                Bounds bounds = renderer.bounds;
                if (!renderer.enabled || renderer.sprite == null ||
                    !bounds.Contains(new Vector3(point.x, point.y, bounds.center.z)) ||
                    (best != null && renderer.sortingOrder < best.sortingOrder))
                    continue;

                best = renderer;
                ingredient = candidate;
            }
        }

        return best;
    }

    private void ShowIngredientTag(Vector3 point, bool available)
    {
        if (!ingredientTag) return;
        var data = available && FindIngredient(point, out GameObject specimen, false) &&
            !manager.IsOnWorkbench(specimen.name) ? AlchemyCatalog.Find(specimen.name) : null;
        if (!data && (!available || !OverScrapBowl(point)))
        {
            ingredientTag.gameObject.SetActive(false);
            return;
        }
        var canvas = (RectTransform)ingredientTag.parent;
        var screen = mainCamera.WorldToScreenPoint(point);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out var local);
        float halfWidth = ingredientTag.rect.width * .5f + 4;
        local.x = Mathf.Clamp(local.x, canvas.rect.xMin + halfWidth, canvas.rect.xMax - halfWidth);
        // Keep the top row of controls and the pointer clear when hovering over the root.
        local.y += local.y + 46 > canvas.rect.yMax - 106 ? -46 : 46;
        local.y = Mathf.Clamp(local.y, canvas.rect.yMin + 28, canvas.rect.yMax - 28);
        ingredientTag.localPosition = local;
        var supply = data ? ChapterTwo.Stock(data.id) : null;
        int count = supply == null ? 0 : supply.Total - manager.Reserved(data);
        tagTitle.text = !data ? new StoryText("Discard", "Выбросить").Value :
            supply == null ? data.DisplayName : $"{data.DisplayName}  ×{count}";
        tagTitle.color = supply != null && count == 0 ? new Color32(255, 155, 126, 255) : new Color32(249, 228, 181, 255);
        ingredientTag.gameObject.SetActive(true);
    }

    private void PickUp(Vector3 point)
    {
        SpriteRenderer best = FindIngredient(point, out GameObject ingredient);
        if (best == null)
            return;

        dragged = ingredient;
        source = best;
        carried.sprite = best.sprite;
        carried.color = best.color;
        carried.transform.localScale = best.transform.lossyScale;
        carried.transform.rotation = best.transform.rotation;
        carried.enabled = true;
        best.enabled = false;
    }

    internal void ReleasePreview(GameObject ingredient)
    {
        // Discard previews are snapshots. Drop a stale one before a keyboard tear
        // replaces its source, so releasing the right button cannot revive it.
        if (dragged == ingredient) CancelDrag();
    }

    private void CancelDrag()
    {
        if (source != null)
            source.enabled = true;
        source = null;
        dragged = null;
        carried.enabled = false;
    }

    public bool TryDrop(GameObject ingredient, Vector3 point)
    {
        if (!OverScrapBowl(point)) return false;

        int index = liveIngredients.IndexOf(ingredient);
        if (index < 0 || !manager.TryDiscard(ingredient.name))
            return false;

        if (stocked.Remove(ingredient))
        {
            liveIngredients.RemoveAt(index);
            ingredient.SetActive(false);
            Destroy(ingredient);
            return true;
        }

        ingredient.SetActive(false);
        GameObject replacement = Instantiate(originals[ingredient.name], templates, true);
        replacement.name = ingredient.name;
        ConfigureBaseIngredient(replacement);
        replacement.transform.SetParent(ingredient.transform.parent, true);
        liveIngredients[index] = replacement;

        if (ingredient.TryGetComponent(out DragIngredient oldHerb))
        {
            var newHerb = replacement.GetComponent<DragIngredient>();
            if (navigation.ingredient == oldHerb)
            {
                oldHerb.RestoreStationVisuals();
                navigation.ingredient = newHerb;
            }
            pestle.ReplaceHerb(oldHerb, newHerb);
        }
        if (ingredient.TryGetComponent(out IngredientSelector oldSelector))
        {
            for (int i = 0; i < pestle.otherIngredients.Length; i++)
            {
                if (pestle.otherIngredients[i] == oldSelector)
                    pestle.otherIngredients[i] = replacement.GetComponent<IngredientSelector>();
            }
        }

        Destroy(ingredient);
        return true;
    }

    private static void ConfigureBaseIngredient(GameObject ingredient)
    {
        if (ingredient.name == "BlueFlower" && ingredient.TryGetComponent<IngredientSelector>(out var flower))
            flower.Configure(AlchemyCatalog.Find("BlueFlower"));
    }

    private bool OverScrapBowl(Vector3 point) => bin && bin.sprite &&
        Vector2.Distance(point, bin.bounds.center) <= bin.bounds.extents.x * .86f;
}
