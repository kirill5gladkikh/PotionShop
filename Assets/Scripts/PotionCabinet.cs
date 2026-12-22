
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using System.Collections.Generic;

public class PotionCabinet : MonoBehaviour
{
    [Header("Bottle Prefab")]
    public GameObject bottlePrefab;
    [SerializeField] private Material readyOutlineMaterial;
    [SerializeField] private Sprite sealedBottleSilhouette;
    [SerializeField] private SpriteRenderer cabinetArtwork;
    [SerializeField] private Sprite winterCabinetArtwork;

    [Header("Cabinet Slots")]
    public Transform[] slots = new Transform[3];

    [Header("Bottle Settings")]
    [Range(0.1f, 2f)]
    public float bottleScale = 1f;

    [Header("Customer Delivery")]
    public SceneNavigation shopNavigation;

    [Tooltip("Automatically finds the Customer object")]
    public SpriteRenderer customerSprite;

    [Min(0.01f)]
    public float dragThreshold = 0.15f;

    [Range(0f, 1f)]
    public float deliveryOverlapRequired = 0.1f;

    [Header("Delete Button")]
    [Range(0.1f, 0.5f)]
    public float deleteButtonSize = 0.22f;

    public Vector2 deleteButtonOffset =
        new Vector2(0.05f, 0.05f);

    private readonly Dictionary<int, GameObject> bottles =
        new Dictionary<int, GameObject>();

    private readonly Dictionary<SpriteRenderer, int> sortingOrders =
        new Dictionary<SpriteRenderer, int>();

    private Camera mainCamera;
    private Sprite crossSprite;

    private int selectedId = -1;
    private int pressedId = -1;

    private bool dragging;

    private Vector3 mouseStart;
    private Vector3 dragOffset;
    private float bottleZ;

    private GameObject deleteButton;
    private BoxCollider2D deleteCollider;
    private bool deleteHovered;
    private readonly List<int> removedBottles = new();
    private int hoveredBottleId = -1;
    private CustomerPortrait watchingCustomer;
    private ShopTooltip.Sign bottleTag;

    void Start()
    {
        var selected = WinterFurnishings.Selected(WinterFurnishings.Shelves, WinterFurnishings.Item.Cabinet, winterCabinetArtwork);
        if (cabinetArtwork && cabinetArtwork.sprite && selected)
        {
            float width = cabinetArtwork.sprite.bounds.size.x;
            cabinetArtwork.sprite = selected;
            cabinetArtwork.transform.localScale *= width / selected.bounds.size.x;
        }

        if (cabinetArtwork && cabinetArtwork.sprite)
        {
            Bounds shelf = cabinetArtwork.bounds;
            var counter = FindFirstObjectByType<DisplayCounter>();
            if (counter)
            {
                Vector3 feet = counter.At(-6.60f, .66f);
                cabinetArtwork.transform.position += new Vector3(feet.x - shelf.center.x,
                    feet.y - shelf.min.y, 0);
                shelf = cabinetArtwork.bounds;
                var wood = counter.GetComponent<SpriteRenderer>();
                var shade = new Color(.15f, .05f, .03f, .43f);
                DisplayCounter.Mark(wood, "Shelf shadow", feet + new Vector3(-.11f, .05f),
                    new Vector2(shelf.size.x * 1.24f, .56f), shade);
                foreach (float side in new[] { -1f, 1f })
                    DisplayCounter.Mark(wood, "Shelf foot", feet + Vector3.right * (side * shelf.extents.x * .9f),
                        new Vector2(.93f, .23f), shade);
            }
            // For the new shelves the bottom sprite border marks the bottle contact line.
            float ledge = selected && selected.border.y > 0 ? selected.border.y / selected.rect.height
                : selected ? .24f : .21f;
            float surface = Mathf.Lerp(shelf.min.y, shelf.max.y, ledge);
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i]) continue;
                float x = Mathf.Lerp(shelf.min.x, shelf.max.x, slots.Length == 1 ? .5f : .21f + .58f * i / (slots.Length - 1f));
                slots[i].position = new Vector3(x, surface, slots[i].position.z);
            }
        }

        mainCamera = Camera.main;

        FindShopReferences();
        if (shopNavigation) watchingCustomer = shopNavigation.GetComponent<CustomerPortrait>();
        if (shopNavigation && shopNavigation.orderText && shopNavigation.orderText.canvas)
            bottleTag = new ShopTooltip.Sign(shopNavigation.orderText.canvas, "Cabinet potion title");

        crossSprite = Sprite.Create(
            Texture2D.whiteTexture,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1f
        );

        RefreshCabinet();
    }

    void Update()
    {
        RefreshCabinet();

        if (Mouse.current == null || mainCamera == null || RecipeJournal.BlocksBrewingInput || ChapterTwo.PanelOpen)
        {
            if (watchingCustomer) watchingCustomer.WatchBottle(false);
            ShowBottleTag(-1);
            return;
        }

        Vector3 mouse = MouseWorld();
        if (watchingCustomer)
            watchingCustomer.WatchBottle(dragging && customerSprite && customerSprite.enabled &&
                Vector2.Distance(mouse, customerSprite.bounds.center) < customerSprite.bounds.extents.x + .8f);
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool overDelete = !overUi && deleteCollider != null && deleteCollider.OverlapPoint(mouse);
        if (overDelete && !deleteHovered)
            ButtonFeedback.PlayHover();
        deleteHovered = overDelete;

        if (!dragging)
        {
            int hoverId = overUi || overDelete ? -1 : FindBottle(mouse);
            if (hoverId >= 0 && hoverId != hoveredBottleId && pressedId < 0)
                ShopActionAudio.Play(ShopActionAudio.Cue.BottleHover);
            hoveredBottleId = hoverId;
        }

        if (!overUi && Mouse.current.leftButton.wasPressedThisFrame)
            MouseDown(mouse);

        if (Mouse.current.leftButton.isPressed &&
            pressedId >= 0)
        {
            MouseHold(mouse);
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
            MouseUp(mouse);

        UpdateCrossPosition();
        ShowBottleTag(dragging ? -1 : hoveredBottleId);
    }

    private void ShowBottleTag(int id)
    {
        if (bottleTag == null) return;
        var inventory = PotionInventory.Instance;
        var potion = inventory && id >= 0 ? inventory.potions.Find(item => item.id == id) : null;
        if (potion == null || !bottles.TryGetValue(id, out GameObject bottle) || !bottle ||
            !TryGetBottleBounds(bottle, out Bounds bounds))
        {
            bottleTag.Hide();
            return;
        }
        float top = bounds.max.y;
        if (deleteButton != null)
            top = Mathf.Max(top, deleteButton.transform.position.y + deleteButtonSize * .5f);
        var screen = mainCamera.WorldToScreenPoint(new Vector3(bounds.center.x, top, bounds.center.z));
        bottleTag.Show(potion.DisplayName, screen, 33);
    }

    // =====================================
    // FIND CUSTOMER AND SHOP MANAGER
    // =====================================

    void FindShopReferences()
    {
        if (shopNavigation == null)
        {
            shopNavigation =
                FindFirstObjectByType<SceneNavigation>();
        }

        if (customerSprite == null)
        {
            GameObject customer =
                GameObject.Find("Customer");

            if (customer != null)
            {
                customerSprite =
                    customer.GetComponent<SpriteRenderer>();
            }
        }

        if (customerSprite == null)
        {
            Debug.LogError(
                "PotionCabinet: Customer Sprite not found!"
            );
        }
        else
        {
            Debug.Log(
                "PotionCabinet: Customer found: " +
                customerSprite.gameObject.name
            );
        }

        if (shopNavigation == null)
        {
            Debug.LogError(
                "PotionCabinet: ShopManager not found!"
            );
        }
    }

    // =====================================
    // CABINET DISPLAY
    // =====================================

    void RefreshCabinet()
    {
        PotionInventory inventory =
            PotionInventory.Instance;

        if (inventory == null || bottlePrefab == null)
            return;

        HashSet<int> validIds = new HashSet<int>();

        foreach (var potion in inventory.potions)
        {
            int index = potion.slotIndex;

            if (index < 0 ||
                index >= slots.Length ||
                slots[index] == null)
            {
                continue;
            }

            validIds.Add(potion.id);

            if (!bottles.TryGetValue(
                potion.id,
                out GameObject bottle) ||
                bottle == null)
            {
                bottle = Instantiate(
                    bottlePrefab,
                    slots[index]
                );

                bottle.name =
                    potion.potionName + "_" + potion.id;

                ResetBottle(bottle);

                if (potion.hasLiquidColor)
                    SetPotionColor(bottle, potion.liquidColor);

                bottle.AddComponent<PotionInfusionDisplay>().Initialize(
                    inventory, potion, readyOutlineMaterial, sealedBottleSilhouette);
                if (potion.Batch != null)
                {
                    var effect = AlchemyCatalog.Describe(potion.Batch.Main);
                    foreach (var renderer in bottle.GetComponentsInChildren<SpriteRenderer>())
                    {
                        if (renderer.name != "BottleLiquid") continue;
                        Color tint = renderer.color;
                        tint.a *= effect.tell == AlchemyTell.Steam ? .71f : effect.tell == AlchemyTell.Glow ? .95f : .88f;
                        renderer.color = tint;
                        AlchemyMotif.Add(renderer, effect.tell, potion.Batch.Color, true);
                        break;
                    }
                }

                bottles[potion.id] = bottle;
            }
            else if (pressedId != potion.id &&
                     bottle.transform.parent != slots[index])
            {
                ReturnToSlot(potion.id);
            }
        }

        var removed = removedBottles;
        removed.Clear();

        foreach (var pair in bottles)
        {
            if (!validIds.Contains(pair.Key) ||
                pair.Value == null)
            {
                if (pair.Value != null)
                    Destroy(pair.Value);

                removed.Add(pair.Key);
            }
        }

        foreach (int id in removed)
        {
            bottles.Remove(id);

            if (selectedId == id)
                Deselect();

            if (pressedId == id)
            {
                pressedId = -1;
                dragging = false;
                RestoreSorting();
            }
        }
    }

    void ResetBottle(GameObject bottle)
    {
        bottle.transform.localPosition = Vector3.zero;
        bottle.transform.localRotation = Quaternion.identity;

        bottle.transform.localScale =
            bottlePrefab.transform.localScale * bottleScale;
        if (TryGetBottleBounds(bottle, out Bounds bounds))
            bottle.transform.position += Vector3.up * (bottle.transform.parent.position.y - bounds.min.y);
    }

    // =====================================
    // MOUSE INPUT
    // =====================================

    void MouseDown(Vector3 mouse)
    {
        if (selectedId >= 0 &&
            deleteCollider != null &&
            deleteCollider.OverlapPoint(mouse))
        {
            ButtonFeedback.PlayClick();
            DeletePotion();
            return;
        }

        int id = FindBottle(mouse);

        if (id < 0)
        {
            Deselect();
            return;
        }

        pressedId = id;
        mouseStart = mouse;
        dragging = false;

        GameObject bottle = bottles[id];

        dragOffset = bottle.transform.position - mouse;
        bottleZ = bottle.transform.position.z;
    }

    void MouseHold(Vector3 mouse)
    {
        if (!bottles.TryGetValue(
            pressedId,
            out GameObject bottle) ||
            bottle == null)
        {
            return;
        }

        if (!dragging)
        {
            float movement =
                Vector2.Distance(mouseStart, mouse);

            if (movement < dragThreshold)
                return;

            PotionInventory inventory =
                PotionInventory.Instance;

            if (inventory == null)
                return;

            var potion = inventory.potions.Find(
                p => p.id == pressedId
            );

            if (potion == null)
                return;

            if (!inventory.IsReady(potion))
            {
                return;
            }

            dragging = true;
            ShopActionAudio.Play(ShopActionAudio.Cue.BottlePickUp);
            Deselect();

            bottle.transform.SetParent(null, true);

            BringToFront(bottle);

            Debug.Log(
                "BOTTLE DRAG START: " +
                potion.potionName
            );
        }

        Vector3 target = mouse + dragOffset;
        target.z = bottleZ;

        bottle.transform.position = target;
    }

    void MouseUp(Vector3 mouse)
    {
        if (pressedId < 0)
            return;

        int id = pressedId;
        bool wasDragging = dragging;

        pressedId = -1;
        dragging = false;

        if (!bottles.TryGetValue(
            id,
            out GameObject bottle) ||
            bottle == null)
        {
            return;
        }

        if (!wasDragging)
        {
            SelectBottle(id);
            return;
        }

        Debug.Log("BOTTLE RELEASED");

        bool accepted = TryDeliver(
            id,
            bottle,
            mouse
        );

        RestoreSorting();

        if (!accepted)
        {
            ReturnToSlot(id);
            ShopActionAudio.Play(ShopActionAudio.Cue.BottleSetDown);

            Debug.Log(
                "BOTTLE RETURNED TO CABINET"
            );
        }
        else
        {
            bottles.Remove(id);
            bottle.transform.SetParent(transform, true);
            if (bottle.TryGetComponent<PotionInfusionDisplay>(out var indicator)) indicator.HideForDelivery();
            var bounds = customerSprite.bounds;
            ShopMotion.Settle(bottle.transform, new Vector3(bounds.center.x,
                Mathf.Lerp(bounds.min.y, bounds.center.y, .48f), bottle.transform.position.z), .26f, .12f, true);
        }

        Deselect();
        RefreshCabinet();
    }

    // =====================================
    // CUSTOMER DELIVERY
    // =====================================

    bool TryDeliver(
        int id,
        GameObject bottle,
        Vector3 mouse)
    {
        // Find references again if necessary.
        if (shopNavigation == null ||
            customerSprite == null)
        {
            FindShopReferences();
        }

        if (shopNavigation == null)
        {
            Debug.LogError(
                "DELIVERY FAILED: ShopManager missing."
            );

            return false;
        }

        if (customerSprite == null)
        {
            Debug.LogError(
                "DELIVERY FAILED: Customer not found."
            );

            return false;
        }

        if (!customerSprite.enabled ||
            !customerSprite.gameObject.activeInHierarchy ||
            customerSprite.sprite == null)
        {
            Debug.LogWarning(
                "DELIVERY FAILED: Customer is not visible."
            );

            return false;
        }

        if (!TryGetBottleBounds(
            bottle,
            out Bounds bottleBounds))
        {
            Debug.LogWarning(
                "DELIVERY FAILED: Bottle bounds missing."
            );

            return false;
        }

        Bounds customerBounds =
            customerSprite.bounds;

        // Method 1: mouse directly over customer.
        bool cursorOverCustomer =
            mouse.x >= customerBounds.min.x &&
            mouse.x <= customerBounds.max.x &&
            mouse.y >= customerBounds.min.y &&
            mouse.y <= customerBounds.max.y;

        // Method 2: bottle sprite overlaps customer.
        float overlapWidth = Mathf.Max(
            0f,
            Mathf.Min(
                bottleBounds.max.x,
                customerBounds.max.x
            ) -
            Mathf.Max(
                bottleBounds.min.x,
                customerBounds.min.x
            )
        );

        float overlapHeight = Mathf.Max(
            0f,
            Mathf.Min(
                bottleBounds.max.y,
                customerBounds.max.y
            ) -
            Mathf.Max(
                bottleBounds.min.y,
                customerBounds.min.y
            )
        );

        float bottleArea = Mathf.Max(
            0.0001f,
            bottleBounds.size.x *
            bottleBounds.size.y
        );

        float overlapRatio =
            overlapWidth * overlapHeight /
            bottleArea;

        bool bottleOverCustomer =
            overlapRatio >= deliveryOverlapRequired;

        bool detected =
            cursorOverCustomer || bottleOverCustomer;

        Debug.Log(
            "CUSTOMER CHECK: " +
            "Cursor=" + cursorOverCustomer +
            " | Bottle overlap=" +
            (overlapRatio * 100f).ToString("F1") +
            "% | Detected=" + detected
        );

        if (!detected)
            return false;

        bool sold =
            shopNavigation.TryServePotion(id);

        Debug.Log(
            "SALE RESULT: " + sold
        );

        return sold;
    }

    // =====================================
    // BOTTLE BOUNDS
    // =====================================

    bool TryGetBottleBounds(
        GameObject bottle,
        out Bounds result)
    {
        result = new Bounds();

        bool found = false;

        SpriteRenderer[] renderers = bottle.TryGetComponent<PotionInfusionDisplay>(out var indicator)
            ? indicator.OriginalRenderers
            : bottle.GetComponentsInChildren<SpriteRenderer>(true);

        foreach (SpriteRenderer renderer in renderers)
        {
            if (!renderer.enabled ||
                !renderer.gameObject.activeInHierarchy ||
                renderer.sprite == null ||
                renderer.color.a <= 0.01f)
            {
                continue;
            }

            if (!found)
            {
                result = renderer.bounds;
                found = true;
            }
            else
            {
                result.Encapsulate(renderer.bounds);
            }
        }

        return found;
    }

    int FindBottle(Vector3 mouse)
    {
        foreach (var pair in bottles)
        {
            if (pair.Value == null)
                continue;

            if (!TryGetBottleBounds(
                pair.Value,
                out Bounds bounds))
            {
                continue;
            }

            if (mouse.x >= bounds.min.x &&
                mouse.x <= bounds.max.x &&
                mouse.y >= bounds.min.y &&
                mouse.y <= bounds.max.y)
            {
                return pair.Key;
            }
        }

        return -1;
    }

    // =====================================
    // RETURN TO CABINET
    // =====================================

    void ReturnToSlot(int id)
    {
        PotionInventory inventory =
            PotionInventory.Instance;

        if (inventory == null ||
            !bottles.TryGetValue(
                id,
                out GameObject bottle) ||
            bottle == null)
        {
            return;
        }

        var potion = inventory.potions.Find(
            p => p.id == id
        );

        if (potion == null ||
            potion.slotIndex < 0 ||
            potion.slotIndex >= slots.Length)
        {
            return;
        }

        Transform slot = slots[potion.slotIndex];

        if (slot == null)
            return;

        bottle.transform.SetParent(slot, false);

        ResetBottle(bottle);
    }

    // =====================================
    // RENDER ORDER
    // =====================================

    void BringToFront(GameObject bottle)
    {
        sortingOrders.Clear();

        foreach (SpriteRenderer renderer in
            bottle.GetComponentsInChildren<SpriteRenderer>(
                true
            ))
        {
            sortingOrders[renderer] =
                renderer.sortingOrder;

            renderer.sortingOrder += 200;
        }
    }

    void RestoreSorting()
    {
        foreach (var pair in sortingOrders)
        {
            if (pair.Key != null)
            {
                pair.Key.sortingOrder = pair.Value;
            }
        }

        sortingOrders.Clear();
    }

    // =====================================
    // SELECT BOTTLE
    // =====================================

    void SelectBottle(int id)
    {
        if (!bottles.ContainsKey(id))
            return;

        Deselect();

        selectedId = id;

        CreateDeleteCross();
    }

    void Deselect()
    {
        selectedId = -1;

        if (deleteButton != null)
        {
            Destroy(deleteButton);
        }

        deleteButton = null;
        deleteCollider = null;
    }

    // =====================================
    // DISCARD POTION
    // =====================================

    void DeletePotion()
    {
        if (selectedId < 0)
            return;

        PotionInventory inventory =
            PotionInventory.Instance;

        if (inventory != null)
        {
            if (inventory.DiscardPotion(selectedId))
                ShopActionAudio.Play(ShopActionAudio.Cue.Discard);
        }

        Deselect();
        RefreshCabinet();
    }

    // =====================================
    // DELETE CROSS
    // =====================================

    void CreateDeleteCross()
    {
        deleteButton =
            new GameObject("DeletePotionButton");

        deleteButton.transform.SetParent(
            transform,
            false
        );

        GameObject background =
            new GameObject("Background");

        background.transform.SetParent(
            deleteButton.transform,
            false
        );

        SpriteRenderer bg =
            background.AddComponent<SpriteRenderer>();

        bg.sprite = crossSprite;
        bg.color = new Color(0.75f, 0.15f, 0.15f);
        bg.sortingOrder = 501;

        background.transform.localScale =
            new Vector3(
                deleteButtonSize,
                deleteButtonSize,
                1f
            );

        CreateCrossLine(45f);
        CreateCrossLine(-45f);

        // Create the hit area at the visible cross, even before the next physics step.
        UpdateCrossPosition();
        deleteCollider =
            deleteButton.AddComponent<BoxCollider2D>();

        deleteCollider.isTrigger = true;

        deleteCollider.size = new Vector2(
            deleteButtonSize,
            deleteButtonSize
        );
    }

    void CreateCrossLine(float angle)
    {
        GameObject line =
            new GameObject("CrossLine");

        line.transform.SetParent(
            deleteButton.transform,
            false
        );

        SpriteRenderer renderer =
            line.AddComponent<SpriteRenderer>();

        renderer.sprite = crossSprite;
        renderer.color = Color.white;
        renderer.sortingOrder = 502;

        line.transform.localRotation =
            Quaternion.Euler(0f, 0f, angle);

        line.transform.localScale =
            new Vector3(
                deleteButtonSize * 0.65f,
                deleteButtonSize * 0.12f,
                1f
            );
    }

    void UpdateCrossPosition()
    {
        if (deleteButton == null ||
            selectedId < 0 ||
            !bottles.TryGetValue(
                selectedId,
                out GameObject bottle) ||
            bottle == null)
        {
            return;
        }

        if (!TryGetBottleBounds(
            bottle,
            out Bounds bounds))
        {
            return;
        }

        deleteButton.transform.position =
            new Vector3(
                bounds.max.x + deleteButtonOffset.x,
                bounds.max.y + deleteButtonOffset.y,
                transform.position.z
            );

        deleteButton.transform.localScale =
            new Vector3(
                1f / Mathf.Max(
                    0.001f,
                    Mathf.Abs(transform.lossyScale.x)
                ),
                1f / Mathf.Max(
                    0.001f,
                    Mathf.Abs(transform.lossyScale.y)
                ),
                1f
            );
    }

    // =====================================
    // POTION COLORS
    // =====================================

    private static void SetPotionColor(GameObject bottle, Color color)
    {
        foreach (SpriteRenderer renderer in bottle.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (renderer.name == "BottleLiquid" || renderer.name == "LiquidTop")
                PotionLiquidColor.Apply(renderer, color);
        }
    }
    // =====================================
    // MOUSE WORLD
    // =====================================

    Vector3 MouseWorld()
    {
        Vector2 screen =
            Mouse.current.position.ReadValue();

        return mainCamera.ScreenToWorldPoint(
            new Vector3(
                screen.x,
                screen.y,
                -mainCamera.transform.position.z
            )
        );
    }

    void OnDestroy()
    {
        RestoreSorting();

        if (crossSprite != null)
        {
            Destroy(crossSprite);
        }
    }
}
