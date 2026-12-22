using DG.Tweening;

using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Decoration = WinterFurnishings.Item;

public class SceneNavigation : MonoBehaviour
{
    [Header("Brewing Station")]
    public GameObject returnButton;
    public DragIngredient ingredient;
    public IngredientManager ingredientManager;

    [Header("Shop")]
    public TMP_Text orderText;
    public TMP_Text coinsText;
    public TMP_Text reputationText;
    public CustomerAI customerAI;
    [SerializeField] private Sprite garlandArtwork;

    [Header("Customer Delivery")]
    public SpriteRenderer customerSprite;
    public Button brewButton;
    [SerializeField] private Button upgradeButton;
    private Image upgradeGlow, kettleLight;
    private DisplayCounter counterSurface;
    private Camera roomCamera;

    public static bool HasCompletedPotion = false;
    public static string CompletedPotionName = "";

    public static int Coins = 0;
    internal static bool UpgradeTestMode { get; private set; }
    public static int Reputation;
    internal static int ReputationBonus => Mathf.Clamp(Reputation, 0, 100);

    // Keep whole coins and apply the rate in effect before this sale.
    internal static int PaymentWithReputation(int price) => price + price * ReputationBonus / 100;
    public static int CurrentCustomer = 0;

    internal CookiePlate Plate { get; private set; }
    private bool cabinetFullMessageShown;
    private CustomerConversationUI conversation;
    private RectTransform orderBubble;
    private AlchemyCustomerChoices customerChoices;
    private CustomerAlchemyLook customerLook;
    private TMP_Text brewResult, brewNotice;
    private Image brewResultGlow;
    private RectTransform resultGroup;
    private readonly Image[] resultStars = new Image[8];
    private float resultStarted;
    private GameObject exitPrompt;
    private Coroutine noticeAnimation;
    private const float SaleFeedbackDuration = 1.45f;
    private StoryText saleReaction;
    internal bool SaleInProgress { get; private set; }
    internal static bool BrewExitOpen { get; private set; }
    internal bool Talking => conversation && conversation.IsOpen;

    public bool HasActiveCustomer =>
        NarrativeManager.CustomerAllowed && CurrentCustomer >= 0 && CurrentCustomer < 3 &&
        MarketingSession.CurrentSource != MarketingSource.PigeonComplaint &&
        (NarrativeManager.IsStoryCustomer || MarketingSession.CurrentSource.HasValue ||
         CustomerHistory.Active != null);

    internal bool ContainsCustomer(Vector2 point) => HasActiveCustomer && customerSprite &&
        customerSprite.enabled && customerSprite.gameObject.activeInHierarchy && customerSprite.sprite &&
        StreetDirector.Contains(customerSprite, point);

    // Reset everything when Play starts,
    // including when Domain Reload is disabled.
    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void ResetGameSession()
    {
        Coins = 0;
        UpgradeTestMode = false;
        WinterFurnishings.Reset();
        ChapterTwo.Reset();
        WinterFairStory.Restore(WinterFairStory.Step.Fox);
        Reputation = 0;
        CurrentCustomer = 0;
        HasCompletedPotion = false;
        CompletedPotionName = "";
        AlchemySession.Reset();
        BrewExitOpen = false;
    }

    private void PlaceDecorations()
    {
        if (!WinterFurnishings.IsEquipped(WinterFurnishings.Decorations)) return;

        void Place(Decoration item, float x, float y, float width, int order, float pivot = .5f)
        {
            if (!WinterFurnishings.IsEquipped(item)) return;
            Sprite sprite = item == Decoration.Garland ? garlandArtwork : WinterFurnishings.Artwork(item);
            if (!sprite) return;
            var art = new GameObject(item.ToString(), typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            art.sprite = sprite;
            art.sortingOrder = order;
            float scale = width / sprite.bounds.size.x;
            art.transform.localScale = Vector3.one * scale;
            art.transform.position = new Vector3(x, y + (.5f - pivot) * scale * sprite.bounds.size.y, 0);
        }

        Place(Decoration.Wreath, -6.6f, 1.91f, 2.36f, -1);
        Place(Decoration.Clock, 1.87f, 1.83f, 1.98f, -1);
        // Keep the hanging ornaments clear of the order parchment and the handbook.
        bool baubles = WinterFurnishings.IsEquipped(Decoration.Baubles);
        Place(Decoration.Tinsel, baubles ? -7.02f : -6.48f, 5.64f, baubles ? 3.24f : 4.16f, -1, 1);
        Place(Decoration.Baubles, -4.95f, 5.95f, 1.22f, -1, 1);
        Place(Decoration.Lantern, 4.09f, 5.97f, 1.12f, -1, 1);
        Place(Decoration.Garland, 5.9f, 3.59f, 5.45f, 0);
        bool garland = WinterFurnishings.IsEquipped(Decoration.Garland);
        float edge = garland ? 3.19f : 3.54f;
        Place(Decoration.Snowflake, 4.44f, edge, .66f, 0, 1);
        Place(Decoration.Snowflake, 7.44f, edge, .66f, 0, 1);
        Place(Decoration.Snowflake, 5.92f, garland ? 2.94f : edge, .85f, 0, 1);

        var table = FindFirstObjectByType<DisplayCounter>();
        if (!table) return;
        void Tabletop(Decoration item, float x, float width)
        {
            if (!WinterFurnishings.IsEquipped(item)) return;
            Vector3 feet = table.At(x, .38f);
            DisplayCounter.Mark(table.GetComponent<SpriteRenderer>(), item + " shadow", feet,
                new Vector2(width * 1.18f, .32f), new Color(.17f, .06f, .03f, .54f));
            Place(item, x, feet.y, width, 2, 0);
        }
        Tabletop(Decoration.Candle, 3.69f, 1.36f);
        Tabletop(Decoration.Tree, 8.52f, 1.94f);
    }

    void Start()
    {
        if (SceneManager.GetActiveScene().name == "WinterPotionShop")
            PlaceDecorations();

        if (orderText != null && customerSprite != null && SceneManager.GetActiveScene().name == "WinterPotionShop")
        {
            NarrativeManager.EnsureShopStory(orderText.font);
            Plate = CookiePlate.Create(this);
            orderBubble = ShopDialogueBubble.Attach(orderText);
            customerChoices = new AlchemyCustomerChoices(orderBubble, orderText.font, ReviewReturn, ChooseReturn);
            customerLook = gameObject.AddComponent<CustomerAlchemyLook>();
            customerLook.Initialize(customerSprite);
            if (!orderText.canvas.GetComponent<RecipeJournal>())
                orderText.canvas.gameObject.AddComponent<RecipeJournal>();
            if (brewButton && brewButton.GetComponentInParent<Canvas>() is Canvas shopCanvas)
            {
                var ticket = GardenUI.Pic(shopCanvas.transform, GardenUI.Rules.wood, 0, 0, 475, 66);
                orderCaption = GardenUI.Label(ticket.transform, "", 0, 0, 435, 57, 24, GardenUI.Cream);
                orderCaption.font = orderText.font;
                ticket.rectTransform.anchorMin = ticket.rectTransform.anchorMax = new Vector2(.5f, 0);
                ticket.rectTransform.anchoredPosition = new Vector2(0, 63);
                ConfigureShopIcons();
                AddMenuButton(shopCanvas.transform);
            }
            if (customerAI != null)
            {
                conversation = gameObject.AddComponent<CustomerConversationUI>();
                conversation.Initialize(this, orderBubble, orderText.font);
            }
            if (orderText.canvas)
                orderText.canvas.gameObject.AddComponent<GreenhousePanel>().Initialize(this, orderText.font);
        }

        if (returnButton != null)
        {
            returnButton.SetActive(false);
            if (SceneManager.GetActiveScene().name == "BrewingStation")
            {
                AddBrewingBackButton();
                AddBrewingResult();
                var caption = returnButton.GetComponentInChildren<TMP_Text>(true);
                if (caption)
                {
                    caption.text = new StoryText("Store potion", "Убрать на полку").Value;
                    caption.raycastTarget = false;
                    caption.fontStyle = FontStyles.Normal;
                    caption.textWrappingMode = TextWrappingModes.NoWrap;
                    caption.margin = new Vector4(45, 4, 45, 10);
                    caption.alignment = TextAlignmentOptions.Center;
                    caption.enableAutoSizing = true;
                    caption.font = ShopUi.SignFont;
                    caption.color = GardenUI.Cream;
                    caption.fontSizeMax = 32;
                    caption.fontSizeMin = 16;
                }
                var submit = (RectTransform)returnButton.transform;
                submit.anchorMin = submit.anchorMax = new Vector2(.5f, 1);
                var face = returnButton.GetComponent<Image>();
                face.sprite = Resources.Load<Sprite>("Followup/StorePotion");
                face.type = Image.Type.Simple;
                face.preserveAspect = false;
                face.color = Color.white;
                var shadow = face.gameObject.AddComponent<Shadow>();
                shadow.effectDistance = new Vector2(0, -5);
                shadow.effectColor = new Color(.2f, .07f, .02f, .38f);
                var button = returnButton.GetComponent<Button>();
                var colors = ColorBlock.defaultColorBlock;
                colors.highlightedColor = new Color(1.2f, 1.17f, 1.12f);
                colors.pressedColor = new Color(.79f, .84f, .75f);
                colors.fadeDuration = .08f;
                button.colors = colors;
                submit.anchoredPosition = new Vector2(0, -310);
                submit.sizeDelta = new Vector2(332, 78);
            }
        }

        SetupCustomer();
        UpdateShopUI();
    }

    void Update()
    {
        // The shop manager stays alive while the street is loaded additively.
        // Only admit a walk-in at a visible counter, after any reserved ad visit.
        if (Plate && Plate.isActiveAndEnabled && gameObject.scene == SceneManager.GetActiveScene() &&
            NarrativeManager.ChapterCompleted && !StreetPassage.Busy && !SaleInProgress &&
            !RecipeJournal.BlocksBrewingInput && MarketingSession.TryAdmitRegular())
        {
            SetupCustomer();
            UpdateShopUI();
            ChapterSave.Write();
        }
        if (upgradeGlow)
        {
            bool renovate = ChapterTwo.Progress == ChapterTwo.Step.Renovate &&
                AlchemySession.UpgradeCount == 0 && !NarrativeManager.InputBlocked;
            upgradeGlow.enabled = renovate;
            if (renovate)
                upgradeGlow.color = new Color(1f, .76f, .25f, .49f + .17f * Mathf.Sin(Time.unscaledTime * 2.9f));
        }
        if (orderCaption && orderCaption.gameObject.activeInHierarchy)
            UpdateOrderCaption();
        if (brewResult)
        {
            bool visible = !RecipeJournal.BlocksBrewingInput && ingredient && ingredient.IsCorkSettled &&
                ingredientManager && ingredientManager.Batch != null;
            bool entering = visible && !resultGroup.gameObject.activeSelf;
            resultGroup.gameObject.SetActive(visible);
            returnButton.SetActive(visible);
            if (entering)
            {
                brewResult.text = ingredientManager.Batch.DisplayName;
                resultStarted = Time.unscaledTime;
                var button = (RectTransform)returnButton.transform;
                button.DOKill();
                button.localScale = Vector3.one * .92f;
                button.DOScale(1, .29f).SetDelay(.11f).SetEase(Ease.OutBack).SetLink(button.gameObject);
            }
            if (visible) PositionBrewingResult();
        }
        else if (returnButton && ingredient && ingredient.IsCorkPlaced && !RecipeJournal.IsOpen)
            returnButton.SetActive(true);

        if (cabinetFullMessageShown)
        {
            PotionInventory inventory =
                PotionInventory.Instance;

            if (inventory != null && inventory.HasFreeSpace)
            {
                cabinetFullMessageShown = false;
                UpdateShopUI();
            }
        }
    }

    // =================================
    // COINS
    // =================================

    public static bool SpendCoins(int amount, bool shopUpgrade = true)
    {
        if (amount < 0 || Coins < amount)
            return false;

        Coins -= amount;
        if (amount > 0)
        {
            if (shopUpgrade) AlchemySession.UpgradeBought();
            NarrativeManager.Purchase(Coins, shopUpgrade);
        }
        return true;
    }

    internal static void EnableUpgradeTestMode()
    {
        if (UpgradeTestMode) return;
        ChapterSave.Write();
        UpgradeTestMode = true;
    }

    internal static bool BuyShopUpgrade(int price)
    {
        if (price < 0) return false;
        if (UpgradeTestMode) return true;
        if (!SpendCoins(price)) return false;
        if (price > 0) ChapterTwo.Renovate();
        return true;
    }

    internal static bool BuyGardenSupply(int price) => price >= 0 && (UpgradeTestMode || SpendCoins(price, false));

    public static void AddCoins(int amount)
    {
        if (amount <= 0)
            return;

        Coins += amount;
    }

    // =================================
    // CUSTOMER
    // =================================

    void SetupCustomer()
    {
        HideComplaintAnger();
        if (customerSprite != null)
            customerSprite.enabled = HasActiveCustomer;

        if (customerAI == null || !HasActiveCustomer)
        {
            conversation?.Bind(null);
            return;
        }

        var visit = CustomerHistory.Ensure(NarrativeManager.IsStoryCustomer, CurrentCustomer);
        customerAI.SetupCharacter(visit.Portrait);
        customerAI.requestedPotion = "";
        GetComponent<CustomerPortrait>()?.Show(visit.Portrait);
        customerLook?.Show(CustomerHistory.Look.None);
        if (CustomerHistory.IsReturning)
            StartCoroutine(RevealLook(visit, visit.Appearance, .32f, false));
        conversation?.Bind(visit);
    }

    private GameObject complaintAnger;
    internal void HideComplaintAnger()
    {
        if (complaintAnger) complaintAnger.SetActive(false);

    }
    private void ShowComplaintAnger()
    {
        if (!customerSprite || !customerSprite.sprite) return;
        if (!complaintAnger)
        {
            complaintAnger = new GameObject("Complaint anger");
            complaintAnger.transform.SetParent(customerSprite.transform, false);
            for (int i = 0; i < 4; i++)
            {
                var line = new GameObject("Anger stroke").AddComponent<LineRenderer>();
                line.transform.SetParent(complaintAnger.transform, false);
                line.useWorldSpace = false;
                line.sharedMaterial = customerSprite.sharedMaterial;
                line.sortingLayerID = customerSprite.sortingLayerID;
                line.sortingOrder = customerSprite.sortingOrder + 2;
                line.startColor = line.endColor = new Color(1f, .08f, .04f, 1f);
                line.startWidth = line.endWidth = .1f;
                line.numCapVertices = 4;
                line.numCornerVertices = 4;
                line.positionCount = 3;
                float x = i % 2 == 0 ? -1f : 1f;
                float y = i < 2 ? 1f : -1f;
                line.SetPosition(0, new Vector3(x * .12f, y * .5f, 0f));
                line.SetPosition(1, new Vector3(x * .12f, y * .12f, 0f));
                line.SetPosition(2, new Vector3(x * .5f, y * .12f, 0f));

            }
        }
        var bounds = customerSprite.sprite.bounds;
        complaintAnger.transform.localPosition = new Vector3(bounds.center.x + bounds.extents.x * .5f, bounds.max.y + bounds.size.y * .1f, 0f);
        complaintAnger.transform.localScale = Vector3.one * (bounds.size.y * .25f);
        complaintAnger.SetActive(true);

    }
    internal void ShowPigeonResident()
    {
        if (!customerSprite) return;
        customerAI?.SetupCharacter(CurrentCustomer % 3);
        if (customerAI) customerAI.mood = CustomerAI.CustomerMood.Angry;
        var resident = GetComponent<CustomerPortrait>();
        resident?.Show(CurrentCustomer % 3);
        resident?.ReactToSale(MarketingSession.ComplaintReply == 2);
        customerLook?.Show(CustomerHistory.Look.None);
        customerSprite.enabled = true;
        if (MarketingSession.ComplaintReply < 0) ShowComplaintAnger();
        else HideComplaintAnger();

        conversation?.Bind(null);
        UpdateShopUI();
    }

    public void RefreshShop() => UpdateShopUI();

    internal void GreenhouseClosed()
    {
        if (CustomerHistory.HasScheduledVisit && MarketingSession.TryAdmitRegular())
        {
            SetupCustomer();
            ChapterSave.Write();
        }
        UpdateShopUI();
    }

    internal void ActivateStoryCustomer()
    {
        SetupCustomer();
        UpdateShopUI();
    }

    private TMP_Text orderCaption;

    void UpdateShopUI()
    {
        if (SceneManager.GetActiveScene().name !=
            "WinterPotionShop")
            return;

        if (coinsText != null)
            coinsText.text = Coins.ToString();

        if (reputationText != null)
            reputationText.text = $"{Reputation}/100";

        if (brewButton != null)
            brewButton.interactable = !SaleInProgress && NarrativeManager.CanBrew &&
                MarketingSession.CurrentSource != MarketingSource.PigeonComplaint;
        if (orderCaption)
        {
            var request = CustomerHistory.Active?.Request;
            orderCaption.transform.parent.gameObject.SetActive(request != null && !SaleInProgress &&
                !CustomerHistory.IsReturning && NarrativeManager.OrderAllowed && HasActiveCustomer);
            if (request != null) UpdateOrderCaption();
        }
        if (orderBubble != null)
            orderBubble.gameObject.SetActive(cabinetFullMessageShown || HasActiveCustomer && NarrativeManager.OrderAllowed);
        customerChoices?.Show(!SaleInProgress && !Talking && CustomerHistory.IsReturning ? CustomerHistory.Active : null);

        if (orderText == null)
            return;

        bool complaint = CustomerHistory.IsReturning && CustomerHistory.Active?.State == CustomerHistory.Resolution.Pending;
        if (orderBubble)
            ShopDialogueBubble.SetComplaintLayout(orderText, complaint && !Talking && !SaleInProgress && !cabinetFullMessageShown);
        if (Talking)
        {
            orderText.text = conversation.Line;
        }
        else if (cabinetFullMessageShown)
        {
            orderText.text =
                GameLanguage.Text("Your potion cabinet is full!\nSell or discard a potion to make space.");
        }
        else if (SaleInProgress)
        {
            orderText.text = saleReaction.Value;
        }
        else if (!HasActiveCustomer)
        {
            orderText.text = "";
        }
        else
        {
            var visit = CustomerHistory.Active;
            if (visit == null) return;
            orderText.text = complaint ? visit.Complaint : visit.Request.Problem.Value;
        }
    }

    private void AddMenuButton(Transform parent)
    {
        var face = ShopUi.Image(parent, "Return to main menu", new Vector2(155, 45), Vector2.zero, Color.white);
        var rect = face.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.up;
        rect.anchoredPosition = new Vector2(94, -168);
        var label = ShopUi.Text(rect, new StoryText("Menu", "Меню").Value, rect.sizeDelta, Vector2.zero, 22, GardenUI.Cream);
        var button = face.gameObject.AddComponent<Button>();
        MenuArt.Style(button, "Menu", label);
        button.onClick.AddListener(() =>
        {
            if (SaleInProgress || RecipeJournal.BlocksBrewingInput || StreetPassage.Busy ||
                SceneManager.GetActiveScene() != gameObject.scene) return;
            ChapterSave.LeaveShop();
            StreetFade.LoadRoom("MainMenu");
        });
    }

    private void ConfigureShopIcons()
    {
        SetShopIcon(brewButton, "Cauldron", new StoryText("Brew a potion", "Сварить зелье"),
            new Vector2(.78f, .336f), new Vector2(0, 44), new Vector2(224, 208), true);
        if (brewButton)
        {
            counterSurface = FindFirstObjectByType<DisplayCounter>();
            roomCamera = Camera.main;
            var pot = brewButton.image;
            var art = pot.sprite;
            pot.color = Color.clear;
            void ShadowAt(float x, float y, float width, float height, float opacity)
            {
                var shadow = ShopUi.Image(pot.transform, "Pot contact", new Vector2(width, height),
                    new Vector2(x, y), new Color(.15f, .05f, .025f, opacity), MarketingCanvas.Glow);
                shadow.preserveAspect = false;
            }
            ShadowAt(-8, -86, 246, 42, .35f);
            ShadowAt(-66, -92, 55, 14, .40f);
            ShadowAt(64, -92, 55, 14, .40f);
            var iron = ShopUi.Image(pot.transform, "Iron cauldron", new Vector2(208, 208), Vector2.zero, Color.white, art);
            brewButton.targetGraphic = iron;
            kettleLight = ShopUi.Image(pot.transform, "Potion light", new Vector2(151, 57),
                new Vector2(0, 59), Color.clear, MarketingCanvas.Glow);
            kettleLight.preserveAspect = false;
            var colors = brewButton.colors;
            Color Opaque(Color c) { c.a = 1f; return c; }
            colors.normalColor = Opaque(colors.normalColor);
            colors.highlightedColor = Opaque(colors.highlightedColor);
            colors.pressedColor = Opaque(colors.pressedColor);
            colors.selectedColor = Opaque(colors.selectedColor);
            colors.disabledColor = new Color(.76f, .72f, .72f, 1f);
            brewButton.colors = colors;
        }
        if (upgradeButton)
        {
            SetShopIcon(upgradeButton, "Upgrades", new StoryText("Upgrades", "Улучшения"),
                new Vector2(1, 1), new Vector2(-282, -75), new Vector2(95, 80), false);
            upgradeGlow = ShopUi.Image(upgradeButton.transform, "First upgrade highlight",
                new Vector2(145, 128), Vector2.zero, Color.clear, MarketingCanvas.Glow);
            upgradeGlow.transform.SetAsFirstSibling();
            upgradeGlow.enabled = false;
            // Draw the halo behind the plaque, without expanding the clickable area.
            upgradeButton.image.color = Color.clear;
            var plaque = ShopUi.Image(upgradeButton.transform, "Crown plaque", new Vector2(95, 80),
                Vector2.zero, Color.white, MenuArt.Get("Crown"));
            plaque.transform.SetSiblingIndex(1);
            upgradeButton.targetGraphic = plaque;
        }
        ConfigureShopCounter(coinsText, "Coins", new StoryText("Coins", "Монеты"), -48);
        ConfigureShopCounter(reputationText, "Star", new StoryText("Reputation", "Репутация"), -104);
    }

    private void LateUpdate()
    {
        if (!roomCamera || !counterSurface || !kettleLight || !brewButton) return;
        // World and HUD use different reference resolutions. Project the contact
        // point onto each canvas so a resize keeps every foot on the wood.
        var pot = (RectTransform)brewButton.transform;
        var canvas = (RectTransform)pot.parent;
        float units = canvas.rect.height / (2f * roomCamera.orthographicSize);
        Vector2 at = roomCamera.WorldToViewportPoint(counterSurface.At(5.9f, .63f));
        pot.anchorMin = pot.anchorMax = at;
        pot.anchoredPosition = Vector2.up * (1.15f * units);
        pot.localScale = Vector3.one * (units * 2.60f / 208f);
        kettleLight.color = new Color(.39f, 1, .84f, .18f + .055f * Mathf.Sin(Time.unscaledTime * 2.7f));
        if (Plate) Plate.Place(roomCamera, counterSurface.At(1.65f, .43f));
    }

    private static void SetShopIcon(Button button, string art, StoryText caption, Vector2 anchor,
        Vector2 position, Vector2 size, bool above)
    {
        Sprite sprite = Resources.Load<Sprite>("Followup/" + art);
        if (!button || !button.image || !sprite) return;
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = Vector2.one * .5f;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        button.image.sprite = sprite;
        button.image.type = Image.Type.Simple;
        button.image.preserveAspect = true;
        foreach (var oldLabel in button.GetComponentsInChildren<TMP_Text>())
            oldLabel.gameObject.SetActive(false);
        button.gameObject.AddComponent<ShopTooltip>().Initialize(caption, above);
    }

    private static void ConfigureShopCounter(TMP_Text value, string art, StoryText caption, float y)
    {
        if (!value) return;
        var plate = GardenUI.Pic(value.transform.parent, GardenUI.Rules.wood, -121, y, 194, 54);
        plate.name = art + " counter";
        plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = Vector2.one;
        plate.raycastTarget = true;
        GardenUI.Pic(plate.transform, art == "Star" ? MenuArt.Get("Star") : Resources.Load<Sprite>("Followup/" + art),
            -61, 0, 41, 38).preserveAspect = true;

        var rect = value.rectTransform;
        rect.SetParent(plate.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
        rect.sizeDelta = new Vector2(109, 36);
        rect.anchoredPosition = new Vector2(23, 0);
        value.alignment = TextAlignmentOptions.MidlineRight;
        value.margin = Vector4.zero;
        value.font = GardenUI.Rules.font;
        value.color = GardenUI.Cream;
        value.enableAutoSizing = true;
        value.fontSizeMin = 15;
        value.fontSizeMax = 26;
        value.textWrappingMode = TextWrappingModes.NoWrap;
        value.raycastTarget = false;
        plate.gameObject.AddComponent<ShopTooltip>().Initialize(caption, false, true, art == "Star");
    }

    private void UpdateOrderCaption()
    {
        var request = CustomerHistory.Active?.Request;
        if (request == null) return;
        string caption = CustomerRequests.OrderTitle(request.Wants);
        var inventory = PotionInventory.Instance;
        if (AlchemySession.Sales == 0 && CustomerHistory.Active.OrderBottle() is { } potion)
        {
            int seconds = Mathf.CeilToInt((float)inventory.GetRemainingTime(potion));
            caption += "\n" + (inventory.IsReady(potion)
                ? new StoryText("Drag the potion to the customer", "Перетащите зелье к покупателю").Value
                : new StoryText($"Infusing · {seconds}s", $"Настаивается · {seconds} с").Value);
        }
        else if (AlchemySession.Sales == 1 && request.Wants == AlchemyEffect.WeightLoss)
        {
            var mint = AlchemyCatalog.Find("Wildmint");
            if (mint && AlchemySession.Offered(mint) && !AlchemySession.Available(mint))
                caption += "\n" + new StoryText("Supplies: Wild Mint for this recipe",
                    "В поставках: дикая мята для этого рецепта").Value;
        }
        if (orderCaption.text == caption) return;
        orderCaption.text = caption;
        var frame = (RectTransform)orderCaption.transform.parent;
        frame.sizeDelta = caption.Contains("\n") ? new Vector2(475, 82) : new Vector2(408, 58);
        orderCaption.rectTransform.sizeDelta = frame.sizeDelta - new Vector2(44, 17);
    }

    // =================================
    // SCREEN-SPACE DELIVERY DETECTION
    // =================================

    public bool IsBottleOverCustomer(Bounds bottleBounds)
    {
        if (SaleInProgress || Talking || !HasActiveCustomer || !NarrativeManager.OrderAllowed || NarrativeManager.InputBlocked ||
            RecipeJournal.BlocksBrewingInput || CustomerHistory.Active == null || !CustomerHistory.CanServe)
            return false;

        if (customerSprite == null ||
            !customerSprite.enabled ||
            !customerSprite.gameObject.activeInHierarchy ||
            customerSprite.sprite == null)
        {
            Debug.LogWarning(
                "Customer Sprite is not assigned or visible!"
            );
            return false;
        }

        Camera cam = Camera.main;

        if (cam == null)
        {
            Debug.LogError("Main Camera not found!");
            return false;
        }

        Rect bottleRect = WorldBoundsToScreenRect(
            cam, bottleBounds
        );

        Rect customerRect = WorldBoundsToScreenRect(
            cam, customerSprite.bounds
        );

        if (bottleRect.width <= 0 ||
            bottleRect.height <= 0 ||
            customerRect.width <= 0 ||
            customerRect.height <= 0)
        {
            return false;
        }

        float overlapWidth = Mathf.Max(
            0f,
            Mathf.Min(bottleRect.xMax, customerRect.xMax) -
            Mathf.Max(bottleRect.xMin, customerRect.xMin)
        );

        float overlapHeight = Mathf.Max(
            0f,
            Mathf.Min(bottleRect.yMax, customerRect.yMax) -
            Mathf.Max(bottleRect.yMin, customerRect.yMin)
        );

        float overlapArea = overlapWidth * overlapHeight;
        float bottleArea = bottleRect.width * bottleRect.height;

        float overlapRatio =
            overlapArea / Mathf.Max(1f, bottleArea);

        bool accepted = overlapRatio >= 0.10f;

        Debug.Log(
            "Bottle/customer overlap: " +
            (overlapRatio * 100f).ToString("F1") + "%" +
            " | Target detected: " + accepted
        );

        return accepted;
    }

    private Rect WorldBoundsToScreenRect(
        Camera cam,
        Bounds bounds)
    {
        Vector3 min = bounds.min;
        Vector3 max = bounds.max;

        Vector3 a = cam.WorldToScreenPoint(
            new Vector3(min.x, min.y, bounds.center.z)
        );

        Vector3 b = cam.WorldToScreenPoint(
            new Vector3(max.x, min.y, bounds.center.z)
        );

        Vector3 c = cam.WorldToScreenPoint(
            new Vector3(min.x, max.y, bounds.center.z)
        );

        Vector3 d = cam.WorldToScreenPoint(
            new Vector3(max.x, max.y, bounds.center.z)
        );

        float left = Mathf.Min(a.x, b.x, c.x, d.x);
        float right = Mathf.Max(a.x, b.x, c.x, d.x);
        float bottom = Mathf.Min(a.y, b.y, c.y, d.y);
        float top = Mathf.Max(a.y, b.y, c.y, d.y);

        return Rect.MinMaxRect(
            left, bottom, right, top
        );
    }

    // =================================
    // SELL EXACT SELECTED POTION
    // =================================

    public bool TryServePotion(int potionId)
    {
        if (ChapterTwo.PanelOpen || SaleInProgress || Talking || !HasActiveCustomer || !NarrativeManager.OrderAllowed || NarrativeManager.InputBlocked ||
            RecipeJournal.BlocksBrewingInput || CustomerHistory.Active == null || !CustomerHistory.CanServe)
            return false;

        PotionInventory inventory =
            PotionInventory.Instance;

        if (inventory == null)
            return false;

        PotionInventory.StoredPotion potion =
            inventory.potions.Find(p => p.id == potionId);

        if (potion == null || !inventory.IsReady(potion))
            return false;

        var visit = CustomerHistory.Active;
        bool commission = visit.GreenhouseOrder;
        if (commission && !visit.MatchesOrder(potion))
        {
            if (orderText)
                orderText.text = new StoryText("I need a healing potion brewed with your own red berries.",
                    "Мне нужно лечебное зелье из ваших красных ягод.").Value;
            return false;
        }
        if (visit.FairOrder && !visit.MatchesOrder(potion))
        {
            if (orderText)
                orderText.text = new StoryText("I need the requested potion without side effects.",
                    "Мне нужно именно то зелье, что я заказал, и без побочных эффектов.").Value;
            return false;
        }
        if (!inventory.RemovePotion(potionId))
            return false;

        cabinetFullMessageShown = false;
        var result = CustomerHistory.Serve(potion);
        SaleInProgress = true;
        saleReaction = result.Reaction;
        float feedbackEnds = Time.unscaledTime + SaleFeedbackDuration;
        int previousReputation = Reputation;
        AddCoins(result.Coins);
        ShopActionAudio.Play(ShopActionAudio.Cue.Sale);
        Reputation = Mathf.Clamp(Reputation + result.Reputation, 0, 100);
        GetComponent<CustomerPortrait>()?.ReactToSale(result.Rating == CustomerHistory.Rating.Correct || result.Rating == CustomerHistory.Rating.Partial);
        bool adverse = result.Rating == CustomerHistory.Rating.Incorrect || result.Rating == CustomerHistory.Rating.Opposite || result.Unexpected;
        var look = adverse && !CustomerHistory.IsReturning ? visit.Appearance : CustomerHistory.Look.None;
        if (look != CustomerHistory.Look.None || result.Discovered)
            StartCoroutine(RevealLook(visit, look, .34f, result.Discovered));
        if (result.Coins > 0) ShowSalePayment(result.Coins);
        if (reputationText && Reputation != previousReputation) ShowDelta(reputationText, Reputation - previousReputation);
        if (result.Rating == CustomerHistory.Rating.Correct || result.Rating == CustomerHistory.Rating.Partial)
            customerAI?.ReceiveCorrectPotion();
        else
        {
            customerAI?.ReceiveWrongPotion();
            NarrativeManager.CustomerComplaint();
        }
        var reaction = new ChapterOne.Line(ChapterOne.Speaker.Customer, result.Reaction);
        ChapterOne.Line[] report = result.Manifestation.HasValue
            ? new[] { new ChapterOne.Line(ChapterOne.Speaker.Customer, result.Manifestation.Value), reaction }
            : new[] { reaction };
        StoryText? discovery = result.Discovered
            ? new StoryText("Discovered: " + potion.DisplayName, "Открытие: " + potion.DisplayName)
            : null;
        if (commission) ChapterTwo.Complete();
        var fairStep = WinterFairStory.Progress;
        if (visit.FairOrder) WinterFairStory.Advance();
        ChapterSave.Write();
        if (!(commission && NarrativeManager.FinishChapterTwo(report, FinishSale, discovery)) &&
            !(visit.FairOrder && NarrativeManager.FinishFairSale(fairStep, report, FinishSale, discovery)) &&
            !NarrativeManager.StartFirstSale(FinishSale, report, discovery) &&
            !NarrativeManager.ShowCustomerDialogue(report, FinishSale, discovery, true))
            FinishSale();
        UpdateShopUI();
        return true;

        void FinishSale()
        {
            float remaining = feedbackEnds - Time.unscaledTime;
            if (remaining > 0f)
                StartCoroutine(WaitForSaleFeedback(remaining));
            else
                AdvanceCustomer();
        }
    }

    private IEnumerator WaitForSaleFeedback(float remaining)
    {
        yield return new WaitForSecondsRealtime(remaining);
        AdvanceCustomer();
    }

    internal void EndOffendedVisit(CustomerHistory.Visit guest)
    {
        if (SaleInProgress || guest != CustomerHistory.Active || guest == null) return;
        if (CustomerHistory.IsReturning) guest.State = CustomerHistory.Resolution.Unresolved;
        else if (guest.WasServed) return;
        if (guest.OpeningCustomer) NarrativeManager.OpeningCustomerLeft();
        int before = Reputation;
        MarketingSession.LoseReputation();
        Plate.ShowReputationLoss(before - Reputation);
        AdvanceCustomer();
    }

    private void AdvanceCustomer()
    {
        SaleInProgress = false;
        CustomerHistory.Next();

        HasCompletedPotion = false;
        CompletedPotionName = "";

        SetupCustomer();
        UpdateShopUI();
        ChapterSave.LeaveShop();
    }

    private void ReviewReturn()
    {
        if (!CustomerHistory.IsReturning || RecipeJournal.BlocksBrewingInput) return;
        var customer = CustomerHistory.Active;
        customerLook?.Show(customer.Appearance);
        if (!NarrativeManager.ShowCustomerDialogue(customer.ReturnLines, Reviewed))
            Reviewed();

        void Reviewed()
        {
            customer.Reviewed = true;
            ChapterSave.Write();
            UpdateShopUI();
        }
    }

    private IEnumerator RevealLook(CustomerHistory.Visit visit, CustomerHistory.Look look, float delay, bool discovery)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (CustomerHistory.Active != visit || !customerSprite || !customerSprite.enabled) yield break;
        if (look != CustomerHistory.Look.None)
        {
            customerLook?.Show(look);
            GetComponent<CustomerPortrait>()?.ReactToSale(false);
        }
        if (discovery)
            ShopJuice.Sparkle(customerSprite, customerSprite.bounds.center + Vector3.up * .32f, true);
    }

    private void ChooseReturn(CustomerHistory.Resolution action)
    {
        if (!CustomerHistory.IsReturning || RecipeJournal.BlocksBrewingInput) return;
        var visit = CustomerHistory.Active;
        if (action == CustomerHistory.Resolution.Refunded &&
            (Coins < visit.Payment || !SpendCoins(visit.Payment, false))) return;
        visit.State = action;
        if (action == CustomerHistory.Resolution.Free || action == CustomerHistory.Resolution.Retry)
        {
            visit.Dialogue.Add(new StoryText("Let's try that again.", "Давайте попробуем ещё раз."));
            ChapterSave.Write();
            UpdateShopUI();
            return;
        }
        if (action == CustomerHistory.Resolution.Pending)
        {
            visit.ReturnAfter = AlchemySession.Sales + 1;
            AdvanceCustomer();
            return;
        }
        bool refunded = action == CustomerHistory.Resolution.Refunded;
        if (refunded) Reputation = Mathf.Clamp(Reputation + AlchemyCatalog.Data.repairReputation, 0, 100);
        var line = refunded
            ? new StoryText("A full refund. Please forget my business address.", "Полный возврат. И забудьте, пожалуйста, адрес лавки.")
            : new StoryText("The side effects are complimentary.", "Побочные эффекты за счёт заведения.");
        visit.Dialogue.Add(line);
        ChapterSave.Write();
        if (!NarrativeManager.ShowCustomerDialogue(
            new[] { new ChapterOne.Line(ChapterOne.Speaker.Player, line) }, AdvanceCustomer)) AdvanceCustomer();
    }

    // =================================
    // BREWING
    // =================================

    public void OpenBrewingStation()
    {
        if (SaleInProgress || RecipeJournal.BlocksBrewingInput || !NarrativeManager.CanBrew)
            return;

        PotionInventory inventory =
            PotionInventory.Instance;

        if (inventory == null)
        {
            Debug.LogError("PotionInventory is missing!");
            return;
        }

        if (!inventory.HasFreeSpace)
        {
            cabinetFullMessageShown = true;
            UpdateShopUI();
            return;
        }

        cabinetFullMessageShown = false;

        StreetFade.LoadRoom("BrewingStation");
    }

    private void AddBrewingBackButton()
    {
        var button = GardenUI.ActionButton(returnButton.transform.parent, GameLanguage.Text("Back"), 0, 0, 155, 57, RequestBrewExit);
        button.name = "Back to Shop";
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-18f, -14f);
        button.gameObject.AddComponent<ButtonFeedback>();
    }

    private void RequestBrewExit()
    {
        if (RecipeJournal.BlocksBrewingInput) return;
        if (ingredient && ingredient.IsCorkPlaced) { OpenShop(); return; }
        if (!ingredientManager || !ingredientManager.HasWork) { StreetFade.LoadRoom("WinterPotionShop"); return; }
        if (!exitPrompt)
        {
            var shade = ShopUi.Image(returnButton.transform.parent, "Leave brewing confirmation", Vector2.zero, Vector2.zero, new Color(.09f,.06f,.04f,.73f));
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.raycastTarget = true;
            exitPrompt = shade.gameObject;
            var panel = GardenUI.Pic(shade.transform, GardenUI.Rules.paper, 0, 0, 560, 194);
            GardenUI.Label(panel.transform, new StoryText("Leave this mixture behind?", "Уйти и оставить эту смесь?").Value,
                0, 37, 488, 59, 28, GardenUI.Ink, true);
            ExitOption(panel.transform, -125, new StoryText("Keep brewing","Продолжить варку"), false);
            ExitOption(panel.transform, 125, new StoryText("Leave mixture","Оставить смесь"), true);
        }
        exitPrompt.transform.SetAsLastSibling();
        exitPrompt.SetActive(true);
        BrewExitOpen = true;
    }

    private void ExitOption(Transform parent, int x, StoryText label, bool leave)
    {
        GardenUI.ActionButton(parent, label.Value, x, -38, 235, 57, () =>
        {
            BrewExitOpen = false;
            exitPrompt.SetActive(false);
            if (leave) StreetFade.LoadRoom("WinterPotionShop");
        });
    }

    internal void BrewingNotice(StoryText message)
    {
        if (!brewNotice) return;
        if (noticeAnimation != null) StopCoroutine(noticeAnimation);
        brewNotice.text = message.Value;
        noticeAnimation = StartCoroutine(FadeMessage(brewNotice, false));
    }

    private void ShowDelta(TMP_Text anchor, int amount)
    {
        var label = ShopUi.Text(anchor.transform, amount.ToString("+0;-0"), new Vector2(126,40), new Vector2(-16,-62),
            29, amount > 0 ? new Color32(255,216,134,255) : new Color32(255,165,148,255));
        label.font = anchor.font;
        StartCoroutine(FadeMessage(label, true));
    }

    private void ShowSalePayment(int amount)
    {
        if (!customerSprite || !orderText || !orderText.canvas || !Camera.main) return;
        Canvas canvas = orderText.canvas.rootCanvas;
        var parent = (RectTransform)canvas.transform;
        Bounds portrait = customerSprite.bounds;
        Vector3 world = new Vector3(portrait.max.x + .82f,
            Mathf.Lerp(portrait.center.y, portrait.max.y, .45f), portrait.center.z);
        Vector2 screen = Camera.main.WorldToScreenPoint(world);
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out Vector2 point))
            return;
        Rect rect = parent.rect;
        point.x = Mathf.Clamp(point.x, rect.xMin + 110f, rect.xMax - 110f);
        point.y = Mathf.Clamp(point.y, rect.yMin + 65f, rect.yMax - 120f);
        var payment = ShopUi.Rect(parent, "Sale payment", new Vector2(210, 95), Vector2.zero);
        payment.localPosition = point;
        var opacity = payment.gameObject.AddComponent<CanvasGroup>();
        opacity.blocksRaycasts = false;
        opacity.interactable = false;
        ShopUi.Image(payment, "Gold glow", new Vector2(204, 90), Vector2.zero,
            new Color(1f, .61f, .16f, .47f), MarketingCanvas.Glow);
        string value = amount.ToString("+0");
        var shadow = ShopUi.Text(payment, value, new Vector2(195, 90), new Vector2(2f, -4f),
            65f, new Color32(83, 37, 16, 245));
        var label = ShopUi.Text(payment, value, new Vector2(195, 90), Vector2.zero,
            65f, new Color32(255, 228, 139, 255));
        label.font = shadow.font = orderText.font;
        label.fontWeight = shadow.fontWeight = FontWeight.Bold;
        StartCoroutine(AnimateSalePayment(payment, opacity, point));
    }

    private IEnumerator AnimateSalePayment(RectTransform payment, CanvasGroup opacity, Vector2 start)
    {
        float appeared = Time.unscaledTime;
        for (float age = 0f; age < SaleFeedbackDuration; age = Time.unscaledTime - appeared)
        {
            float rise = Mathf.Clamp01(age / SaleFeedbackDuration);
            float grow = Mathf.Clamp01(age / .24f);
            float pop = Mathf.Lerp(.67f, 1f, grow) + Mathf.Sin(grow * Mathf.PI) * .24f;
            payment.localScale = Vector3.one * pop;
            payment.localPosition = start + Vector2.up * (52f * (1f - (1f - rise) * (1f - rise)));
            opacity.alpha = Mathf.Clamp01(Mathf.Min(age / .10f, (SaleFeedbackDuration - age) / .37f));
            yield return null;
        }
        Destroy(payment.gameObject);
    }

    private IEnumerator FadeMessage(TMP_Text label, bool disposable)
    {
        label.gameObject.SetActive(true);
        Vector2 start = label.rectTransform.anchoredPosition;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / (disposable ? 1.45f : 2.6f))
        {
            label.alpha = Mathf.Clamp01(Mathf.Min(t * 11, (1 - t) * 5));
            label.rectTransform.anchoredPosition = start + Vector2.up * (disposable ? t * 18 : 0);
            yield return null;
        }
        if (disposable) Destroy(label.gameObject);
        else label.gameObject.SetActive(false);
    }

    private void PositionBrewingResult()
    {
        var area = ((RectTransform)resultGroup.parent).rect;
        float fit = Mathf.Min(1, area.width * .63f / 700, area.height * .27f / 234);
        float age = Time.unscaledTime - resultStarted;
        float rise = Mathf.Clamp01(age / .46f);
        float ease = 1 - Mathf.Pow(1 - rise, 3);
        float pulse = Mathf.Sin(age * 2.6f);
        resultGroup.anchoredPosition = Vector2.down * (105 + 50 * (1 - ease) + pulse * 2) * fit;
        resultGroup.localScale = Vector3.one * fit * (.67f + .33f * ease + .076f * Mathf.Sin(rise * Mathf.PI) + .009f * pulse);
        resultGroup.localRotation = Quaternion.Euler(0, 0, -4 * (1 - ease));
        brewResultGlow.color = new Color(1, .68f, .18f, .30f + .08f * pulse);
        for (int i = 0; i < resultStars.Length; i++)
        {
            float t = Mathf.Clamp01((age - .045f * i) / .86f);
            float shine = Mathf.Sin(Mathf.PI * t);
            var star = resultStars[i];
            star.enabled = shine > .01f;
            if (!star.enabled) continue;
            float x = (i % 2 == 0 ? -1 : 1) * (284 + 85 * t + i * 3);
            star.rectTransform.anchoredPosition = new Vector2(x, -69 + (i / 2) * 32 + 45 * t);
            star.rectTransform.localScale = Vector3.one * shine;
            star.rectTransform.localRotation = Quaternion.Euler(0, 0, t * 75);
        }
        var submit = (RectTransform)returnButton.transform;
        submit.anchoredPosition = Vector2.down * (201 * fit + 40);
    }

    private void AddBrewingResult()
    {
        resultGroup = ShopUi.Rect(returnButton.transform.parent, "Potion reveal", new Vector2(700, 234), Vector2.zero);
        resultGroup.anchorMin = resultGroup.anchorMax = new Vector2(.5f, 1);
        brewResultGlow = ShopUi.Image(resultGroup, "Result glow", new Vector2(830, 264), Vector2.zero,
            Color.clear, MarketingCanvas.Glow);
        brewResultGlow.preserveAspect = false;
        var slip = GardenUI.Pic(resultGroup, Resources.Load<Sprite>("Followup/PotionScroll"), 0, 0, 700, 234);
        slip.name = "Apothecary's label";
        var shade = slip.gameObject.AddComponent<Shadow>();
        shade.effectDistance = new Vector2(1.5f, -5);
        shade.effectColor = new Color(.20f, .08f, .04f, .30f);
        brewResult = GardenUI.Label(resultGroup, "", 8, -7, 425, 84, 56, new Color32(115, 47, 27, 255));
        brewResult.font = ShopUi.SignFont;
        brewResult.fontSizeMin = 21;
        for (int i = 0; i < resultStars.Length; i++)
            resultStars[i] = ShopUi.Image(resultGroup, "Label sparkle", Vector2.one * (24 + i % 3 * 9),
                Vector2.zero, new Color(1, .88f, .42f), ShopJuice.Glint);
        resultGroup.gameObject.SetActive(false);
        brewNotice = ShopUi.Text(returnButton.transform.parent, "", new Vector2(470,46), Vector2.zero, 23,
            new Color32(255,218,156,255));
        brewNotice.rectTransform.anchorMin = brewNotice.rectTransform.anchorMax = new Vector2(.5f,1);
        brewNotice.rectTransform.anchoredPosition = new Vector2(0,-107);
        brewNotice.font = GardenUI.Rules.font;
        brewNotice.enableAutoSizing = true;
        brewNotice.fontSizeMin = 15;
        brewNotice.fontSizeMax = 22;
        brewNotice.outlineColor = new Color32(48, 28, 24, 255);
        brewNotice.outlineWidth = .22f;
        brewNotice.gameObject.SetActive(false);
    }

    public void OpenShop()
    {
        if (StreetPassage.Busy || RecipeJournal.BlocksBrewingInput) return;
        if (ingredient == null || !ingredient.IsCorkPlaced)
        {
            Debug.LogWarning(
                "The bottle must be sealed first!"
            );
            return;
        }

        if (ingredientManager == null)
        {
            Debug.LogError(
                "IngredientManager is missing!"
            );
            return;
        }

        PotionInventory inventory =
            PotionInventory.Instance;

        if (inventory == null)
        {
            Debug.LogError("PotionInventory is missing!");
            return;
        }

        AlchemyBatch batch = ingredientManager.Batch;
        if (batch == null)
        {
            Debug.LogWarning(
                "Potion recipe has not been identified!"
            );
            return;
        }

        if (!inventory.AddPotion(batch))
        {
            BrewingNotice(inventory.HasFreeSpace
                ? new StoryText("Out of ingredients. Restock in the greenhouse.", "Пополните запас ингредиентов в оранжерее.")
                : new StoryText("The cabinet is full.", "На полке нет свободного места."));
            return;
        }

        HasCompletedPotion = false;
        CompletedPotionName = "";

        ShopActionAudio.Play(ShopActionAudio.Cue.BottleSetDown);
        AlchemySession.MarkBrewed(batch);
        NarrativeManager.PotionBrewed(batch);
        StreetFade.LoadRoom("WinterPotionShop");
    }

    // =================================
    // UPGRADE SHOP
    // =================================

    public void OpenUpgradeShop()
    {
        if (SaleInProgress || RecipeJournal.BlocksBrewingInput)
            return;
        StreetFade.LoadRoom("UpgradeShop");
    }

    public void ReturnFromUpgradeShop()
    {
        StreetFade.LoadRoom("WinterPotionShop");
    }
}
