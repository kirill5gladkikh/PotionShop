using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class RecipeJournal : MonoBehaviour
{
    private enum Section { Ingredients, Recipes, Incidents }
    [SerializeField] private Sprite cover;

    private static readonly Color Leather = new Color32(78, 46, 36, 255);
    private static readonly Color Gold = new Color32(174, 122, 63, 255);
    private static readonly Color Paper = new Color32(249, 226, 182, 255);
    private static readonly Color LeafPaper = new Color32(215, 167, 99, 53);
    private static readonly Color Ink = new Color32(63, 40, 31, 255);
    private static readonly Color MutedInk = new Color32(117, 84, 64, 255);
    private static readonly Color Green = new Color32(63, 93, 70, 255);
    private static readonly Color GrayPaper = new Color32(202, 186, 159, 120);
    private static readonly Color GraySelected = new Color32(194, 168, 133, 210);
    private static readonly Color GrayInk = new Color32(55, 54, 53, 255);
    private static readonly Color MissingInk = new Color32(115, 47, 40, 255);
    private const int RecipesPerPage = 5;
    private static readonly StoryText[] Categories = {
        new("Berries", "Ягоды"), new("Roots", "Корни"), new("Mushrooms", "Грибы"),
        new("Flowers", "Цветы"), new("Herbs", "Травы")
    };

    private static RecipeJournal current;
    private int blockedFrame = -1;
    private Image shade;
    private RectTransform sheet, bindingRoot;
    private CanvasGroup content;
    private Button coverButton;
    private Section section;
    private int page, selected;
    private Tween pageTurn;
    private TMP_Text status;
    private BrewingDiscardBin station;
    private CanvasGroup veil;
    private bool closing;
    private TMP_Text stationOrder, stationAction;
    private SpriteRenderer highlightedIngredient;
    private Transform guideRoot;
    private SpriteRenderer aura, halo;
    private SpriteRenderer[] fireflies;
    private float guideStarted;
    private List<AlchemyCatalog.Recipe> bookRecipes;
    private int bookStock;
    private Material recipeArt;
    private SceneNavigation brewingStation;

    public static bool IsOpen => current && current.shade && current.shade.gameObject.activeInHierarchy;
    public static bool BlocksBrewingInput => NarrativeManager.InputBlocked || ChapterTwo.PanelOpen || StreetFade.ChangingRoom || SceneNavigation.BrewExitOpen ||
        (current && (IsOpen || current.blockedFrame == Time.frameCount));

    private void Awake()
    {
        station = FindFirstObjectByType<BrewingDiscardBin>();
        var artwork = AlchemyCatalog.Data?.bookCover;
        var icon = ShopUi.Image(transform, "Alchemy guide", new Vector2(90, 90), Vector2.zero,
            Color.white, artwork ? artwork : cover);
        Dock(icon.rectTransform, new Vector2(0, 1), new Vector2(94, -61));
        coverButton = Click(icon, Open);
        if (station)
        {
            brewingStation = FindFirstObjectByType<SceneNavigation>();
            var order = GardenUI.Pic(transform, GardenUI.Rules.paper, 0, 0, 426, 56);
            order.name = "Customer order slip";
            Dock(order.rectTransform, new Vector2(.5f, 1f), new Vector2(0, -39));
            stationOrder = GardenUI.Label(order.transform, "", 0, 0, 372, 33, 22, Ink);
            stationOrder.font = ShopUi.SignFont;
            stationOrder.fontSizeMax = 26;
            order.raycastTarget = false;
            stationOrder.raycastTarget = false;
            var prompt = GardenUI.Pic(transform, GardenUI.Rules.wood, 0, 0, 352, 49);
            Dock(prompt.rectTransform, new Vector2(.5f, 0), new Vector2(0, 38));
            stationAction = GardenUI.Label(prompt.transform, "", 0, 0, 312, 34, 22, Paper, true);
            prompt.gameObject.SetActive(false);
            order.gameObject.SetActive(false);
        }
        var ribbon = GardenUI.Pic(icon.transform, GardenUI.Rules.wood, 0, -59, 144, 37);
        ribbon.raycastTarget = true;
        var caption = Text(ribbon.transform, new StoryText("Handbook", "Справочник").Value,
            118, 25, 0, 0, 19, Paper);
        caption.raycastTarget = false;
        shade = ShopUi.Image(transform, "Alchemy guide backdrop", Vector2.zero, Vector2.zero, new Color(.13f, .08f, .07f, .70f));
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        Click(shade, Close);
        veil = shade.gameObject.AddComponent<CanvasGroup>();
        sheet = ShopUi.Rect(shade.transform, "Open alchemy guide", new Vector2(850, 552), Vector2.zero);
        shade.gameObject.SetActive(false);
    }

    private static void Dock(RectTransform rect, Vector2 anchor, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
    }

    private bool showOrderHint;

    private void Open()
    {
        showOrderHint = false;
        if (!AlchemyCatalog.Data || NarrativeManager.InputBlocked || ChapterTwo.PanelOpen ||
            StreetPassage.Busy || StreetFade.ChangingRoom || SceneNavigation.BrewExitOpen) return;
        current = this;
        shade.transform.SetAsLastSibling();
        shade.gameObject.SetActive(true);
        closing = false;
        veil.alpha = 0;
        veil.interactable = true;
        ShopActionAudio.Play(ShopActionAudio.Cue.BookOpen);
        Build(true);
    }

    private void Close()
    {
        if (closing) return;
        ShopActionAudio.Play(ShopActionAudio.Cue.BookClose);
        closing = true;
        veil.interactable = false;
    }

    private void OnDisable()
    {
        PointTo(null);
        HighlightIngredient(null);
        if (current == this && shade) shade.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (guideRoot) Destroy(guideRoot.gameObject);
        if (recipeArt) Destroy(recipeArt);
    }

    private void Update()
    {
        coverButton.interactable = !NarrativeManager.InputBlocked;
        UpdateBookGuide();
        if (stationOrder) UpdateStationGuide();
        if (!shade.gameObject.activeSelf) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        veil.alpha = Mathf.MoveTowards(veil.alpha, closing ? 0 : 1, Time.unscaledDeltaTime * 8);
        if (closing && veil.alpha <= 0)
        {
            closing = false;
            blockedFrame = Time.frameCount;
            shade.gameObject.SetActive(false);
            coverButton.Select();
            return;
        }
        Rect bounds = shade.rectTransform.rect;
        float fit = Mathf.Min(.96f * bounds.width / 850, .94f * bounds.height / 552);
        sheet.localScale = Vector3.one * Mathf.Max(.3f, fit);
        if (section == Section.Recipes && !showOrderHint && bookRecipes != null && VisibleRecipeStock() != bookStock)
            Build(false);
    }

    private void UpdateStationGuide()
    {
        var visit = CustomerHistory.Active;
        var manager = brewingStation ? brewingStation.ingredientManager : null;
        var tool = brewingStation ? brewingStation.ingredient : null;
        var recipe = manager ? manager.OrderRecipe : default;
        bool show = visit != null && tool && !BlocksBrewingInput;
        bool matchingResult = tool && tool.IsCorkSettled && manager && manager.Batch != null;
        stationOrder.transform.parent.gameObject.SetActive(show && !matchingResult);
        string action = "";
        SpriteRenderer nextRenderer = null;
        if (show)
        {
            stationOrder.text = CustomerRequests.OrderTitle(visit.Request.Wants);
            int added = manager ? manager.CauldronIngredientCount : 0;
            if (tool.IsBottleFilled && !tool.IsCorkPlaced)
                action = FinishAction(4).Value;
            else if (tool.grindIngredient && tool.grindIngredient.IsPotionReady && !tool.IsBottleFilled)
                action = FinishAction(3).Value;
            else if (added >= 2 && !tool.IsBottleFilled)
                action = FinishAction(2).Value;
            else if (!tool.IsBottleFilled && manager && added < 2 && manager.SelectedIngredients.Count == added)
            {
                var next = added == 0 ? recipe.first : recipe.second;
                if (next && !AlchemySession.Available(next))
                    action = GardenUI.L("Open the handbook", "Откройте справочник");
                else if (next && !manager.HasSupply(next))
                    action = GardenUI.L("Restock in the greenhouse", "Пополните запас в оранжерее");
                else if (next)
                {
                    nextRenderer = station.StockedIngredient(next.id);
                    if (!nextRenderer)
                        action = GardenUI.L("Open the handbook", "Откройте справочник");
                }
            }
        }
        if (show && guideItem && !nextRenderer && manager && manager.SelectedIngredients.Count == manager.CauldronIngredientCount)
            action = GardenUI.L($"Handbook · {guideItem.DisplayName}", $"Справочник · {guideItem.DisplayName}");
        stationAction.text = action;
        stationAction.transform.parent.gameObject.SetActive(action.Length > 0);
        HighlightIngredient(Mouse.current != null && Mouse.current.leftButton.isPressed ? null : nextRenderer);
    }

    private void HighlightIngredient(SpriteRenderer next)
    {
        if (!next || !next.enabled || !next.gameObject.activeInHierarchy)
        {
            if (guideRoot) guideRoot.gameObject.SetActive(false);
            highlightedIngredient = null;
            return;
        }

        if (!guideRoot)
        {
            guideRoot = new GameObject("Ingredient fireflies").transform;
            aura = ShopJuice.LightSprite(guideRoot, "Honey halo", MarketingCanvas.Glow);
            halo = ShopJuice.LightSprite(guideRoot, "Guiding light", MarketingCanvas.Glow);
            fireflies = new SpriteRenderer[7];
            for (int i = 0; i < fireflies.Length; i++)
                fireflies[i] = ShopJuice.LightSprite(guideRoot, "Guiding star", ShopJuice.Glint);
        }

        var b = next.bounds;
        if (highlightedIngredient != next)
        {
            guideRoot.gameObject.SetActive(true);
            highlightedIngredient = next;
            aura.sortingLayerID = halo.sortingLayerID = next.sortingLayerID;
            aura.sortingOrder = next.sortingOrder - 1;
            halo.sortingOrder = next.sortingOrder + 2;
            foreach (var star in fireflies)
            {
                star.sortingLayerID = next.sortingLayerID;
                star.sortingOrder = next.sortingOrder + 3;
            }
            guideStarted = Time.unscaledTime;
            ShopJuice.Sparkle(next, b.center + Vector3.up * b.extents.y * .72f, true);
        }

        float dt = Time.unscaledTime - guideStarted;
        float pulse = .5f + .5f * Mathf.Sin(dt * 4.4f);
        Vector2 extent = new Vector2(b.extents.x * .87f + .14f, b.extents.y * .88f + .12f);
        // This rig is independent of ingredient colliders, tint and discard hit-testing.
        guideRoot.position = b.center;
        aura.transform.localScale = new Vector3(extent.x + .19f, extent.y + .19f, 1) * (2.87f + .16f * pulse);
        aura.color = new Color(1, .76f, .23f, .46f + .13f * pulse);
        Vector3 tip = Vector3.up * (extent.y + .08f + .07f * pulse);
        halo.transform.localPosition = tip;
        halo.transform.localScale = Vector3.one * (.61f + pulse * .14f);
        halo.color = new Color(1, .74f, .18f, .85f);
        for (int i = 0; i < fireflies.Length; i++)
        {
            var star = fireflies[i];
            float phase = dt * 1.2f + i * 2.4f;
            float light = .5f + .5f * Mathf.Cos(dt * 5.1f + i * 1.8f);
            float angle = i * Mathf.PI / 3 + .26f * Mathf.Sin(phase);
            var pos = new Vector3(extent.x * Mathf.Cos(angle), extent.y * Mathf.Sin(angle));
            star.transform.localPosition = i == 0 ? tip : pos;
            float size = i == 0 ? .36f + .10f * pulse : .08f + .16f * light;
            star.transform.localScale = new Vector3(.78f, 1, 1) * size;
            star.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(phase * 2) * 18);
            star.color = new Color(1, .98f, .7f, i == 0 ? 1 : .18f + light * .82f);
        }
    }

    private static StoryText FinishAction(int index) => index switch
    {
        2 => new("Stir in circles", "Помешивайте по кругу"),
        3 => new("Hold to fill the bottle", "Удерживайте флакон"),
        _ => new("Cork the bottle", "Закрыть пробкой")
    };

    private void Build(bool animate)
    {
        if (content)
        {
            content.gameObject.SetActive(false);
            Destroy(content.gameObject);
        }
        ResetGuideTargets();
        var root = ShopUi.Rect(sheet, "Book spread", sheet.sizeDelta, Vector2.zero);
        content = root.gameObject.AddComponent<CanvasGroup>();
        pageTurn?.Kill();
        if (animate)
        {
            content.alpha = .15f;
            root.anchoredPosition = new Vector2(18, 0);
            pageTurn = DOTween.Sequence().SetUpdate(true).SetLink(root.gameObject)
                .Join(content.DOFade(1, .22f).SetEase(Ease.OutSine))
                .Join(root.DOAnchorPos(Vector2.zero, .27f).SetEase(Ease.OutCubic));
        }

        if (!bindingRoot)
        {
            bindingRoot = ShopUi.Rect(sheet, "Book binding", sheet.sizeDelta, Vector2.zero);
            BuildBinding(bindingRoot);
        }
        root.SetAsLastSibling();
        Tab(root, Section.Ingredients, new("Ingredients", "Ингредиенты"), -248);
        Tab(root, Section.Recipes, new("Recipes", "Рецепты"), 0);
        Tab(root, Section.Incidents, new("Customer Incidents", "Случаи с покупателями"), 248);
        status = Text(root, "", 357, 25, 195, -189, 16, Green);
        status.fontStyle = FontStyles.Italic;
        var visit = CustomerHistory.Active;
        if (visit != null && AlchemySession.Sales > 0 && NarrativeManager.OrderAllowed &&
            CustomerRequests.TryRecipe(visit.Request, out var recipe, out int price))
        {
            var title = showOrderHint ? new StoryText("Back", "Назад") : new StoryText("Order hint", "Подсказка");
            Control(root, title.Value, 155, 38, -297, 168, () =>
            {
                showOrderHint = !showOrderHint;
                Turn();
            }, Green, Paper);
            if (showOrderHint)
            {
                Text(root, CustomerRequests.OrderTitle(recipe.main), 690, 38, 0, 71, 29, Ink);
                DrawOrderIngredient(root, recipe.first, 1, -190, () => ShowIngredient(recipe.first));
                DrawOrderIngredient(root, recipe.second, 2, 190, () => ShowIngredient(recipe.second));
                string note = visit.GreenhouseOrder
                    ? new StoryText("Use red berries harvested in your greenhouse.", "Возьмите красные ягоды из своего урожая.").Value
                    : price > 0
                        ? new StoryText($"Order supplies in Ingredients · {price} coins",
                            $"Закажите поставку на вкладке «Ингредиенты» · {price} мон.").Value
                        : new StoryText("Select an ingredient above to see its supplies.",
                            "Нажмите на название ингредиента, чтобы увидеть его запасы.").Value;
                Text(root, note, 704, 48, 0, -177, 22, Green);
                if (price > 0)
                {
                    var missing = AlchemySession.Available(recipe.first) ? recipe.second : recipe.first;
                    Control(root, new StoryText("View supplier", "К поставщику").Value, 260, 37, -156, -230,
                        () => ShowIngredient(missing), Green, Paper);
                }
                Control(root, new StoryText("Close guide", "Закрыть справочник").Value,
                    280, 37, price > 0 ? 156 : 0, -230, Close, Green, Paper);
                return;
            }
        }
        switch (section)
        {
            case Section.Ingredients: DrawIngredients(root); break;
            case Section.Recipes: DrawRecipes(root); break;
            case Section.Incidents: DrawIncidents(root); break;
        }
    }

    private void BuildBinding(Transform root)
    {
        Pic(root, "Paper backing", 817, 517, 0, 0, new Color32(255, 235, 200, 255));
        var binding = Pic(root, "Illustrated handbook", 850, 552, 0, 0, Color.white,
            Resources.Load<Sprite>("Followup/HandbookSpread"));
        binding.preserveAspect = false;
        binding.raycastTarget = true;
        binding.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
        Text(root, new StoryText("Alchemist’s Handbook", "Справочник алхимика").Value,
            540, 49, 0, 211, 34, Leather).fontStyle = FontStyles.Bold;
        Text(root, new StoryText("Written by a certified genius.", "Написано дипломированным гением.").Value,
            380, 27, 0, 169, 18, MutedInk).fontStyle = FontStyles.Italic;
        foreach (int side in new[] { -1, 1 })
        {
            Pic(root, "Chapter rule", 346, 1, side * 201, 140, Gold);
            Pic(root, "Page rule", 346, 1, side * 201, -207, Gold);
        }
        Control(root, "×", 44, 42, 354, 212, Close, Leather, Paper);
    }

    private void Tab(Transform parent, Section next, StoryText caption, int x)
    {
        tabs[(int)next] = Control(parent, caption.Value, 233, 36, x, 111, () =>
        {
            if (section == next && !showOrderHint) return;
            showOrderHint = false;
            section = next;
            page = selected = 0;
            Turn();
        }, section == next ? Green : LeafPaper, section == next ? Paper : Ink);
    }

    private void Turn()
    {
        ShopActionAudio.Play(ShopActionAudio.Cue.BookPage);
        Build(true);
    }

    private void ShowIngredient(IngredientData item)
    {
        showOrderHint = false;
        section = Section.Ingredients;
        page = (int)item.category;
        var items = Array.FindAll(AlchemyCatalog.Data.ingredients, entry => entry && entry.category == item.category);
        selected = Mathf.Max(0, Array.IndexOf(items, item));
        Turn();
    }

    private void DrawIngredients(Transform root)
    {
        var items = pageIngredients = Array.FindAll(AlchemyCatalog.Data.ingredients, item => item && (int)item.category == page);
        Pagination(root, Categories.Length, Categories[page].Value);
        if (items.Length == 0) return;
        const int maximumRows = 5;
        // Extra definitions in a category are available with the same page controls.
        DrawRows(root, items, maximumRows, item => item.DisplayName, item => item.Icon,
            item => AlchemySession.Available(item) ? "" : new StoryText("Supplier", "Поставщик").Value);
        IngredientData ingredient = items[Mathf.Clamp(selected, 0, items.Length - 1)];
        Pic(root, "Ingredient painting", 174, 96, 195, 0, Color.white, ingredient.Icon);
        Text(root, ingredient.DisplayName, 354, 34, 195, 69, 28, Ink).fontStyle = FontStyles.Bold;
        Text(root, ingredient.Description, 353, 44, 195, -74, 20, MutedInk).fontStyle = FontStyles.Italic;
        var properties = new List<string>();
        foreach (var item in ingredient.properties)
            properties.Add(AlchemySession.Knows(ingredient.id, item.effect) ? AlchemyCatalog.Describe(item.effect).EffectName : "???");
        Text(root, string.Join("  ·  ", properties), 354, 29, 195, -114, 20, Ink);
        var supply = ChapterTwo.Stock(ingredient.id);
        int reserved = station ? brewingStation.ingredientManager.Reserved(ingredient) : 0;
        if (supply != null)
        {
            status.text = new StoryText($"Harvest: {supply.fresh} · pantry: {supply.pantry} · in use: {reserved}",
                $"Урожай: {supply.fresh} · запас: {supply.pantry} · в работе: {reserved}").Value;
            status.fontStyle = FontStyles.Normal;
            status.fontSizeMax = 19;
            status.rectTransform.anchoredPosition = new Vector2(188, -190);
        }

        if (AlchemySession.Available(ingredient))
        {
            if (station)
                supplyAction = Control(root, new StoryText("Take from the shelf", "Взять с полки").Value, 271, 36, 188, -151, () =>
                {
                    if (supply != null && supply.Total <= reserved)
                        status.text = new StoryText("Out of stock. Visit the greenhouse.", "Запас исчерпан. Загляните в оранжерею.").Value;
                    else if (station.TryStock(ingredient)) Close();
                    else status.text = new StoryText("Free a slot on the workbench first.", "Сначала освободите место на рабочей поверхности.").Value;
                }, Green, Paper);
            else
                Text(root, new StoryText("Available at the brewing station", "Доступно на столе зельевара").Value, 340, 31, 188, -151, 19, Green);
            return;
        }

        if (!AlchemySession.Offered(ingredient))
        {
            var unlocks = new List<string>();
            if (ingredient.salesRequired > AlchemySession.Sales)
                unlocks.Add(new StoryText($"sales {AlchemySession.Sales}/{ingredient.salesRequired}", $"продажи {AlchemySession.Sales}/{ingredient.salesRequired}").Value);
            if (ingredient.discoveriesRequired > AlchemySession.DiscoveryCount)
                unlocks.Add(new StoryText($"discoveries {AlchemySession.DiscoveryCount}/{ingredient.discoveriesRequired}", $"открытия {AlchemySession.DiscoveryCount}/{ingredient.discoveriesRequired}").Value);
            if (ingredient.upgradeRequired > AlchemySession.UpgradeCount)
                unlocks.Add(new StoryText($"upgrades {AlchemySession.UpgradeCount}/{ingredient.upgradeRequired}", $"улучшения {AlchemySession.UpgradeCount}/{ingredient.upgradeRequired}").Value);
            if (ingredient.needsChapterOne && !NarrativeManager.ChapterCompleted)
                unlocks.Add(new StoryText("complete Chapter 1", "завершите главу 1").Value);
            Text(root, string.Join("  ·  ", unlocks), 360, 43, 188, -153, 19, MutedInk);
            return;
        }
        string buy = new StoryText($"Order a supply · {ingredient.price} coins", $"Заказать поставку · {ingredient.price} мон.").Value;
        if (ingredient.id == "Wildmint" && CustomerHistory.Active?.Request.Wants == AlchemyEffect.WeightLoss)
            status.text = new StoryText("Wildmint + Swiftleaf → Potion of Lightness",
                "Дикая мята + Скоролист → зелье лёгкости").Value;
        supplyAction = Control(root, buy, 320, 36, 188, -151, () =>
        {
            if (!AlchemySession.Buy(ingredient))
            {
                status.text = GameLanguage.Text("Not enough coins");
                return;
            }
            ShopActionAudio.Play(ShopActionAudio.Cue.Purchase);
            FindFirstObjectByType<SceneNavigation>()?.RefreshShop();
            Build(false);
            status.text = new StoryText("Added to your shelf.", "Теперь есть на полке.").Value;
        }, Green, Paper);
    }

    private void DrawRecipes(Transform root)
    {
        bookRecipes = new List<AlchemyCatalog.Recipe>();
        foreach (var recipe in AlchemyCatalog.Data.recipes)
            if (recipe.first && recipe.second) bookRecipes.Add(recipe);
        foreach (var batch in AlchemySession.Discoveries)
        {
            if (bookRecipes.Exists(recipe => recipe.Matches(batch.First, batch.Second))) continue;
            bookRecipes.Add(new AlchemyCatalog.Recipe
            {
                first = batch.First, second = batch.Second, main = batch.Main,
                hasSide = batch.Side.HasValue, side = batch.Side.GetValueOrDefault()
            });
        }
        if (bookRecipes.Count == 0) return;

        int pages = Mathf.CeilToInt(bookRecipes.Count / (float)RecipesPerPage);
        page = Mathf.Clamp(page, 0, pages - 1);
        int offset = page * RecipesPerPage;
        selected = Mathf.Clamp(selected, 0, Mathf.Min(RecipesPerPage, bookRecipes.Count - offset) - 1);
        bookStock = VisibleRecipeStock();
        Pagination(root, pages, new StoryText("Recipes", "Рецепты").Value);

        DrawRows(root, bookRecipes, RecipesPerPage, recipe => AlchemyCatalog.Describe(recipe.main).PotionName,
            recipe => recipe.first.Icon, recipe => recipe.first.DisplayName + " + " + recipe.second.DisplayName,
            offset, recipe => MissingIngredients(recipe) != 0);

        var chosen = bookRecipes[offset + selected];
        int missing = MissingIngredients(chosen);
        Color text = missing == 0 ? Ink : GrayInk;
        var card = recipeCard = ShopUi.Rect(root, "Recipe card", new Vector2(370, 300), new Vector2(194, -57));
        card.gameObject.AddComponent<RectMask2D>();
        if (missing != 0) Pic(card, "Recipe out of stock", 370, 300, 0, 0, GrayPaper);

        string title = AlchemyCatalog.Describe(chosen.main).PotionName;
        Text(card, title, 344, 40, 0, 127, 27, text).fontStyle = FontStyles.Bold;
        DrawRecipeIngredient(card, chosen.first, 1, -122, (missing & 1) != 0, text);
        DrawRecipeIngredient(card, chosen.second, 2, -5, (missing & 2) != 0, text);
        Text(card, "+", 24, 35, -63, 71, 28, text);
        Text(card, "→", 29, 35, 56, 71, 28, text);
        DrawBottledResult(card, 121, 72, 65, chosen);
        Text(card, new StoryText("Result", "Результат").Value, 100, 30, 121, 27, 19, text);

        for (int step = 2; step <= 4; step++)
        {
            float x = (step - 3) * 116;
            Text(card, $"{step + 1}. {FinishAction(step).Value}", 110, 43, x, -76, 17, text);
        }
        string effect = AlchemyCatalog.Describe(chosen.main).EffectName;
        string effects = new StoryText($"Effect — {effect}", $"Эффект — {effect}").Value;
        if (chosen.hasSide)
        {
            string side = AlchemyCatalog.Describe(chosen.side).EffectName;
            effects += "\n" + new StoryText($"Side effect — {side}", $"Побочный эффект — {side}").Value;
        }
        Text(card, effects, 344, 43, 0, -122, 20, missing == 0 ? Green : text);
    }

    private int VisibleRecipeStock()
    {
        int mask = 0;
        int offset = page * RecipesPerPage;
        for (int i = 0; i < RecipesPerPage && offset + i < bookRecipes.Count; i++)
            mask |= MissingIngredients(bookRecipes[offset + i]) << (2 * i);
        return mask;
    }

    private static int MissingIngredients(AlchemyCatalog.Recipe recipe)
    {
        bool first = AlchemySession.Available(recipe.first) && ChapterTwo.CanUse(recipe.first.id, 1);
        bool second = AlchemySession.Available(recipe.second) &&
            ChapterTwo.CanUse(recipe.second.id, recipe.first == recipe.second ? 2 : 1);
        return (first ? 0 : 1) | (second ? 0 : 2);
    }

    private void DrawRecipeIngredient(Transform root, IngredientData item, int number, float x, bool missing, Color ink)
    {
        var icon = Pic(root, item.DisplayName, 59, 59, x, 74,
            missing ? new Color(.7f, .7f, .7f, .72f) : Color.white, item.Icon);
        icon.preserveAspect = true;
        if (missing) TintRecipeArt(icon);
        Text(root, $"{number}. {item.DisplayName}", 108, 30, x, 26, 18, ink).fontStyle = FontStyles.Bold;
        Text(root, Processing(item).Value, 111, 37, x, -9, 16, ink);
        if (missing)
            Text(root, new StoryText("Missing", "Не хватает").Value, 116, 21, x, -40, 16, MissingInk)
                .fontStyle = FontStyles.Bold;
    }

    private void DrawBottledResult(Transform root, float x, float y, float height, AlchemyCatalog.Recipe recipe)
    {
        var prefab = AlchemyCatalog.Data.shopBottle;
        if (!prefab) return;
        var body = prefab.GetComponent<SpriteRenderer>();
        if (!body || !body.sprite) return;
        var layers = Array.FindAll(prefab.GetComponentsInChildren<SpriteRenderer>(), layer => layer.enabled && layer.sprite);
        Array.Sort(layers, (first, second) => first.sortingOrder.CompareTo(second.sortingOrder));
        var bounds = body.sprite.bounds;
        foreach (var layer in layers)
            bounds.Encapsulate(BottleLayerBounds(layer, body));

        float scale = height / bounds.size.y;
        Color pigment = AlchemyCatalog.Mix(recipe.first, recipe.second).Color;
        foreach (var layer in layers)
        {
            var layerBounds = BottleLayerBounds(layer, body);
            Vector3 center = (layerBounds.center - bounds.center) * scale;
            Vector3 size = layerBounds.size * scale;
            bool liquid = layer.name == "BottleLiquid" || layer.name == "LiquidTop";
            var image = Pic(root, layer.name, size.x, size.y, x + center.x, y + center.y,
                liquid ? pigment * layer.color : layer.color, layer.sprite);
            if (liquid) TintRecipeArt(image);
        }
    }

    private static Bounds BottleLayerBounds(SpriteRenderer layer, SpriteRenderer body)
    {
        var spriteBounds = layer.sprite.bounds;
        if (layer == body) return spriteBounds;
        var transform = layer.transform;
        return new Bounds(transform.localPosition + Vector3.Scale(spriteBounds.center, transform.localScale),
            Vector3.Scale(spriteBounds.size, transform.localScale));
    }

    private void TintRecipeArt(Image image)
    {
        if (!recipeArt)
        {
            var shader = Resources.Load<Shader>("Alchemy/RecipeArt");
            if (!shader) return;
            recipeArt = new Material(shader);
        }
        image.material = recipeArt;
    }

    private static void DrawOrderIngredient(Transform root, IngredientData item, int number, float x, Action inspect)
    {
        Pic(root, item.DisplayName, 82, 82, x, 7, Color.white, item.Icon);
        Control(root, $"{number}. {item.DisplayName}", 292, 36, x, -54, inspect, Green, Paper);
        Text(root, Processing(item).Value, 304, 66, x, -108, 21, MutedInk);
    }

    private static StoryText Processing(IngredientData item) => item.category switch
    {
        IngredientKind.Flower => new("Pull petals, add to cauldron", "Оторвать лепестки, добавить в котёл"),
        IngredientKind.Mushroom => new("Tear on board, add to cauldron", "Разорвать на доске, добавить в котёл"),
        IngredientKind.Root => new("Slice on board, add to cauldron", "Нарезать на доске, добавить в котёл"),
        IngredientKind.Berry => new("Crush in mortar, add to cauldron", "Раздавить в ступке, добавить в котёл"),
        _ => new("Grind in mortar, add to cauldron", "Растереть в ступке, добавить в котёл")
    };

    private void DrawIncidents(Transform root)
    {
        var records = new List<CustomerHistory.Visit>();
        foreach (var visit in CustomerHistory.Records)
            if (visit.WasServed && visit.ReturnLines != null) records.Add(visit);
        if (records.Count == 0)
        {
            Empty(root, new("An entirely respectable record.", "Безупречная репутация."),
                new("No incidents have been entered in the ledger.", "В журнале пока нет записей о происшествиях."));
            return;
        }
        const int count = 5;
        Pagination(root, Mathf.CeilToInt(records.Count / (float)count), new StoryText("Incident ledger", "Журнал происшествий").Value);
        DrawRows(root, records, count,
            v => new StoryText($"Customer {v.Id}", $"Покупатель {v.Id}").Value, v => AlchemyCatalog.Data.bottle,
            v => Resolution(v.State).Value, page * count);
        var incident = records[Mathf.Clamp(page * count + selected, 0, records.Count - 1)];
        Text(root, incident.Incident.Value, 364, 79, 188, 38, 26, Ink).fontStyle = FontStyles.Bold;
        Text(root, "«" + incident.Request.Problem.Value + "»", 368, 80, 188, -47, 21, MutedInk).fontStyle = FontStyles.Italic;
        Text(root, incident.Potion?.DisplayName ?? AlchemyCatalog.Describe(incident.Effect).PotionName, 369, 42, 188, -115, 22, Ink);
        Text(root, Resolution(incident.State).Value, 366, 37, 188, -160, 20, Green);
    }

    private static StoryText Resolution(CustomerHistory.Resolution state) => state switch
    {
        CustomerHistory.Resolution.Pending => new("Follow-up expected", "Ожидается повторный визит"),
        CustomerHistory.Resolution.Free or CustomerHistory.Resolution.Retry => new("Another attempt in progress", "На повторном обслуживании"),
        CustomerHistory.Resolution.Refunded => new("Refunded", "Деньги возвращены"),
        CustomerHistory.Resolution.Repaired => new("Resolved", "Исправлено"),
        CustomerHistory.Resolution.Excused => new("Excuse on record", "Оправдание записано"),
        _ => new("Unresolved", "Не исправлено")
    };

    private void DrawRows<T>(Transform root, IReadOnlyList<T> items, int count, Func<T,string> title,
        Func<T,Sprite> icon, Func<T,string> caption, int offset = 0, Func<T,bool> muted = null)
    {
        if (items.Count > count && section == Section.Ingredients)
        {
            int start = selected / count * count;
            prevGroup = Control(root, "‹", 32, 23, -365, 77, () => { selected = Mathf.Max(0, start - count); Turn(); }, Leather, Paper);
            prevGroup.interactable = start > 0;
            nextGroup = Control(root, "›", 32, 23, -58, 77, () => { selected = Mathf.Min(items.Count - 1, start + count); Turn(); }, Leather, Paper);
            nextGroup.interactable = start + count < items.Count;
            offset = start;
        }
        for (int row = 0; row < count && offset + row < items.Count; row++)
        {
            int index = section == Section.Ingredients ? offset + row : row;
            T item = items[offset + row];
            float y = 50 - row * 53;
            if (section == Section.Ingredients && items.Count > count) y = 38 - row * 50;
            bool gray = muted?.Invoke(item) == true;
            Color background = gray ? (index == selected ? GraySelected : GrayPaper) :
                (index == selected ? (Color)new Color32(212, 156, 76, 135) : LeafPaper);
            var image = Pic(root, "Index entry", 343, 47, -203, y, background);
            if (index == selected) Pic(image.transform, "Selection", 4, 47, -170, 0, Green);
            rows.Add(index, Click(image, () => { selected = index; Turn(); }));
            var picture = Pic(image.transform, "Index picture", 46, 40, -142, 0,
                gray ? new Color(.7f, .7f, .7f, .72f) : Color.white, icon(item));
            if (gray) TintRecipeArt(picture);
            string note = caption(item);
            var text = Text(image.transform, title(item) + (string.IsNullOrEmpty(note) ? "" : "\n" + note),
                267, 42, 27, 0, 19, gray ? GrayInk : Ink);
            text.alignment = TextAlignmentOptions.MidlineLeft;
        }
    }

    private void Pagination(Transform root, int total, string label)
    {
        prevPage = Control(root, "‹", 38, 35, -366, -234, () => { page--; selected = 0; Turn(); }, Leather, Paper);
        prevPage.interactable = page > 0;
        Text(root, label + "    " + (page + 1) + " / " + total, 596, 34, 0, -234, 20, MutedInk);
        nextPage = Control(root, "›", 38, 35, 366, -234, () => { page++; selected = 0; Turn(); }, Leather, Paper);
        nextPage.interactable = page + 1 < total;
    }

    private static void Empty(Transform root, StoryText title, StoryText hint)
    {
        Pic(root, "Closed notebook", 167, 156, -214, -39, Color.white, AlchemyCatalog.Data.bookCover);
        Text(root, title.Value, 356, 60, 188, 4, 30, Ink).fontStyle = FontStyles.Bold;
        Text(root, hint.Value, 354, 99, 188, -83, 23, MutedInk).fontStyle = FontStyles.Italic;
    }

    private static Image Pic(Transform root, string name, float width, float height, float x, float y, Color color, Sprite sprite = null)
        => ShopUi.Image(root, name, new Vector2(width, height), new Vector2(x, y), color, sprite);

    private static TMP_Text Text(Transform root, string value, float width, float height, float x, float y, float size, Color color)
    {
        var label = ShopUi.Text(root, value, new Vector2(width, height), new Vector2(x, y), size, color);
        label.font = GardenUI.Rules.font;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .67f;
        label.fontSizeMax = size;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.richText = false;
        return label;
    }

    private static Button Control(Transform root, string text, float width, float height, float x, float y,
        Action action, Color background, Color foreground)
    {
        bool tab = background == LeafPaper;
        var image = tab ? Pic(root, text, width, height, x, y, Color.clear)
            : GardenUI.Pic(root, GardenUI.Rules.wood, x, y, width, height);
        var label = Text(image.transform, text, width - (width < 60 ? 10 : 26), height - 8,
            0, 0, 20, tab ? MutedInk : foreground);
        label.fontStyle = FontStyles.Bold;
        return Click(image, action);
    }

    private static Button Click(Image image, Action action)
    {
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        return button;
    }
}
