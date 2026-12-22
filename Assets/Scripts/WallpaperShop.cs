using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Item = WinterFurnishings.Item;

public sealed class WallpaperShop : MonoBehaviour
{
    [SerializeField] private ShopWallpaperCatalog catalog;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private AudioClip purchaseSound;
    [SerializeField] private Sprite counterArtwork;
    [SerializeField] private Sprite restoredCounterArtwork;
    [SerializeField] private Sprite woodenFrameArtwork;
    [SerializeField] private Sprite plasticFrameArtwork;
    [SerializeField] private Sprite winterFrameArtwork;
    [SerializeField] private Sprite winterCounterArtwork;
    [SerializeField] private Sprite cabinetArtwork;
    [SerializeField] private Sprite winterCabinetArtwork;
    [SerializeField] private Sprite garlandArtwork;

    private static readonly HashSet<int> purchased = new HashSet<int>();
    internal const int StartingWallpaper = 0;
    public static int EquippedWallpaper { get; private set; } = StartingWallpaper;

    private static readonly Color Ivory = new Color32(247, 231, 196, 255);
    private static readonly Color Gold = new Color32(233, 194, 115, 255);

    private sealed class Card
    {
        public UpgradeShopButton frame;
        public UpgradeShopButton buy;
        public TMP_Text buyLabel;
        public Image equippedMark;
    }

    private readonly struct Furnishing
    {
        public readonly string Name;
        public readonly Sprite Artwork;
        public readonly int Price;
        public readonly Func<bool> IsOwned;
        public readonly Func<bool> IsEquipped;
        public readonly Func<bool> Equip;

        public Furnishing(string name, Sprite artwork, int price, Func<bool> isOwned,
            Func<bool> isEquipped, Func<bool> equip)
        {
            Name = name;
            Artwork = artwork;
            Price = price;
            IsOwned = isOwned;
            IsEquipped = isEquipped;
            Equip = equip;
        }
    }

    private Card[] cards;
    private RectTransform categories;
    private RectTransform wallpapers;
    private RectTransform furnishingPage;
    private Action refreshFurnishingPage;
    private TMP_Text balance;
    private TMP_Text feedback;
    private AudioSource audioSource;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void ResetWallpaperSession()
    {
        purchased.Clear();
        purchased.Add(StartingWallpaper);
        EquippedWallpaper = StartingWallpaper;
    }

    internal static void SaveTo(ChapterSave.Checkpoint saved)
    {
        saved.wallpapers = new int[purchased.Count];
        purchased.CopyTo(saved.wallpapers);
        saved.equippedWallpaper = EquippedWallpaper;
    }

    internal static void Restore(ChapterSave.Checkpoint saved)
    {
        if (saved.wallpapers != null)
            foreach (int index in saved.wallpapers)
                if (index >= 0) purchased.Add(index);
        if (purchased.Contains(saved.equippedWallpaper)) EquippedWallpaper = saved.equippedWallpaper;
    }

    private void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        var canvas = (RectTransform)transform;
        var layout = Place(canvas, "Shop Layout", 0, 0, 1600, 900);
        Decorate(canvas, layout);
        categories = Place(layout, "Categories", 0, 0, 0, 0);
        wallpapers = Place(layout, "Wallpapers", 0, 0, 0, 0);
        BuildCategories(layout);
        BuildCatalog();
        ShowCatalog(false);
        balance.transform.parent.SetAsLastSibling();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        UpgradeShopButton testButton = null;
        testButton = MakeAction(layout, SceneNavigation.UpgradeTestMode ? "Test Mode Active" : "Test Mode",
            -645, -391, 229, 51, () =>
            {
                SceneNavigation.EnableUpgradeTestMode();
                testButton.GetComponentInChildren<TMP_Text>().text = GameLanguage.Text("Test Mode Active");
                testButton.interactable = false;
                Refresh();
                refreshFurnishingPage?.Invoke();
            });
        testButton.interactable = !SceneNavigation.UpgradeTestMode;
#endif
    }

    private void BuildCategories(RectTransform layout)
    {
        Title(categories, "Upgrade Shop");
        MakeAction(categories, "Back to Shop", -593, 342, 250, 64, ReturnToShop);

        AddCategory("Wallpapers", -548, catalog[0].sprite, () => ShowCatalog(true));

        AddFurnishingPage("Decorations", -274, garlandArtwork,
            Original("Bare Wall", catalog[EquippedWallpaper].sprite,
                () => !WinterFurnishings.IsEquipped(WinterFurnishings.Decorations),
                () => WinterFurnishings.Unequip(WinterFurnishings.Decorations)),
            Upgrade(Item.Garland, "Fir and Bells", 25, garlandArtwork),
            Upgrade(Item.Candle, "Holly Candle", 30),
            Upgrade(Item.Snowflake, "Paper Snowflakes", 35),
            Upgrade(Item.Tinsel, "Golden Tinsel", 40),
            Upgrade(Item.Wreath, "Holly Wreath", 45),
            Upgrade(Item.Baubles, "Glass Baubles", 50),
            Upgrade(Item.Lantern, "Star Lantern", 55),
            Upgrade(Item.Tree, "Little Fir", 60),
            Upgrade(Item.Clock, "Cuckoo Clock", 70));
        AddFurnishingPage("Window Frames", 0, winterFrameArtwork,
            Original("Weathered Wood", woodenFrameArtwork,
                () => !WindowFrameUpgrade.PlasticEquipped && !WinterFurnishings.IsEquipped(WinterFurnishings.Frames),
                WindowFrameUpgrade.EquipWooden),
            new Furnishing("Plastic Frame", plasticFrameArtwork, WindowFrameUpgrade.PlasticPrice,
                () => WindowFrameUpgrade.PlasticOwned, () => WindowFrameUpgrade.PlasticEquipped,
                WindowFrameUpgrade.BuyOrEquipPlastic),
            Upgrade(Item.Frame, "Frosted Wood Frame", 45, winterFrameArtwork),
            Upgrade(Item.OakFrame, "Brassbound Oak", 55),
            Upgrade(Item.CedarFrame, "Carved Cedar", 65),
            Upgrade(Item.ChestnutFrame, "Crowned Chestnut", 75),
            Upgrade(Item.LaurelFrame, "Gilded Laurel", 85),
            Upgrade(Item.IceFrame, "Silver Frost", 95),
            Upgrade(Item.GarnetFrame, "Royal Garnet", 110),
            Upgrade(Item.SapphireFrame, "Sapphire Crown", 125));
        AddFurnishingPage("Potion Cabinets", 274, winterCabinetArtwork,
            Original("Weathered Shelf", cabinetArtwork, () => !WinterFurnishings.IsEquipped(WinterFurnishings.Shelves),
                () => WinterFurnishings.Unequip(WinterFurnishings.Shelves)),
            Upgrade(Item.Cabinet, "Winter Cabinet", 45, winterCabinetArtwork),
            Upgrade(Item.MapleShelf, "Maple Shelf", 55),
            Upgrade(Item.CherryShelf, "Cherry Carving", 65),
            Upgrade(Item.SunflowerShelf, "Sunflower Shelf", 75),
            Upgrade(Item.EnamelShelf, "Enamel & Gold", 85),
            Upgrade(Item.AmberShelf, "Amber Shelf", 95),
            Upgrade(Item.SunShelf, "Sun Crest", 105),
            Upgrade(Item.MoonShelf, "Moonlight Shelf", 115),
            Upgrade(Item.RubyShelf, "Ruby Reliquary", 130));
        AddFurnishingPage("Display Counters", 548, winterCounterArtwork,
            Original("Weathered Counter", counterArtwork,
                () => !DisplayCounter.RestorationEquipped && !WinterFurnishings.IsEquipped(WinterFurnishings.Counters),
                DisplayCounter.EquipOriginal),
            new Furnishing("Restored Counter", restoredCounterArtwork, DisplayCounter.RestorationPrice,
                () => DisplayCounter.RestorationOwned, () => DisplayCounter.RestorationEquipped,
                DisplayCounter.RestoreOrEquip),
            Upgrade(Item.Counter, "Winter Counter", 50, winterCounterArtwork),
            Upgrade(Item.MapleCounter, "Braced Maple", 60),
            Upgrade(Item.CherryCounter, "Cherry Scrolls", 70),
            Upgrade(Item.SunflowerCounter, "Sunflower Inlay", 80),
            Upgrade(Item.EnamelCounter, "Ivory Inlay", 90),
            Upgrade(Item.AmberCounter, "Amber Medallion", 100),
            Upgrade(Item.MoonCounter, "Celestial Gold", 115),
            Upgrade(Item.RubyCounter, "Ruby Treasury", 135));

        void AddFurnishingPage(string name, float x, Sprite preview, params Furnishing[] items)
        {
            RectTransform page = Place(layout, name, 0, 0, 0, 0);
            Action refresh = BuildComparison(page, name, items);
            page.gameObject.SetActive(false);
            AddCategory(name, x, preview, () =>
            {
                ShowCatalog(false);
                categories.gameObject.SetActive(false);
                furnishingPage = page;
                refreshFurnishingPage = refresh;
                page.gameObject.SetActive(true);
                refresh();
            });
        }
    }

    private readonly RectTransform[] snow = new RectTransform[38];
    private Sprite signArt, buttonArt;
    private static readonly Color Unlit = new Color(.64f, .86f, .83f, 1);
    private static readonly Color Candle = new Color(1, .93f, .69f, 1);
    private static readonly Color Wreath = new Color(.70f, 1, .82f, 1);

    private void Decorate(RectTransform canvas, RectTransform layout)
    {
        signArt = Resources.Load<Sprite>("Followup/WinterSign");
        buttonArt = Resources.Load<Sprite>("Followup/StorePotion");
        var scene = Surface(canvas, "Winter shop window", 0, 0, 1600, 900, Color.white,
            Resources.Load<Sprite>("Followup/WinterShowroom"));
        scene.transform.SetAsFirstSibling();
        var fit = scene.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio = scene.sprite.rect.width / scene.sprite.rect.height;
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        for (int i = 0; i < snow.Length; i++)
        {
            float size = 5 + i % 5 * 2;
            var flake = Surface(scene.rectTransform, "Snowfall", 0, 0, size, size, Color.white, MarketingCanvas.Glow);
            flake.color = new Color(1, 1, 1, .62f + .06f * (i % 5));
            snow[i] = flake.rectTransform;
        }
        var purse = Wood(layout, "Purse", 597, 342, 215, 67);
        Surface(purse, "Coins", -64, 2, 57, 45, Color.white,
            Resources.Load<Sprite>("Followup/Coins")).preserveAspect = true;
        balance = Label(purse, "", 26, 1, 117, 41, 31, Gold, weight: FontWeight.Bold);
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        for (int i = 0; i < snow.Length; i++)
        {
            var flake = snow[i];
            float x = Mathf.Repeat(i * .618034f, 1) - .5f;
            float y = Mathf.Repeat(i * .417f + t * (.047f + .006f * (i % 6)), 1);
            flake.anchorMin = flake.anchorMax = new Vector2(.5f + x * .68f, .78f - .56f * y);
            flake.anchoredPosition = Vector2.right * (13 * Mathf.Sin(i * 3.7f + t * .8f));
        }
    }

    private static RectTransform Wood(RectTransform parent, string name, float x, float y, float w, float h)
    {
        var wood = GardenUI.Pic(parent, GardenUI.Rules.wood, x, y, w, h);
        wood.name = name;
        wood.preserveAspect = false;
        return wood.rectTransform;
    }

    private void Title(RectTransform page, string title)
    {
        Place(page, "Suspension", 0, 0, 0, 0);
        var plaque = Wood(page, "Shop sign", 0, 289, 493, 94);
        var lettering = Label(plaque, title, 0, 4, 410, 74, 52, Ivory);
        lettering.font = ShopUi.SignFont;
        foreach (int sign in new[] { -1, 1 })
        {
            var star = Surface(plaque, "Gilded star", sign * 213, 0, 25, 30, Gold, ShopJuice.Glint);
            star.color = Gold;
        }
    }

    private static void Hang(RectTransform page, float x, float y, float w, float h, float ceiling)
    {
        var rail = (RectTransform)page.Find("Suspension");
        float end = y + .405f * h;
        foreach (int side in new[] { -1, 1 })
        {
            float at = x + side * (w * .334f);
            float center = (ceiling + end) * .5f;
            float height = ceiling - end;
            Surface(rail, "Leather cord", at, center, 5.2f, height, new Color32(83, 43, 36, 255));
            Surface(rail, "Gold thread", at - .55f, center, 2.2f, height, new Color32(218, 151, 78, 255));
            var knot = Surface(rail, "Fastening", at, ceiling, 13, 13, Gold);
            knot.rectTransform.localEulerAngles = new Vector3(0, 0, 45);
        }
    }

    private UpgradeShopButton Sign(RectTransform page, string name, float x, float y, float w, float h,
        out RectTransform face, float ceiling = 413)
    {
        Hang(page, x, y, w, h, ceiling);
        var button = MakeButton(page, name, x, y, w, h, Unlit, Color.white, out face);
        // The illustrated frame has a transparent center. Keep the painted enamel below it.
        Surface(face, "Enamel", 0, -.03f * h, .765f * w, .63f * h, new Color32(16, 53, 50, 255));
        var light = Surface(face, "Lantern glow", 0, -.02f * h, .75f * w, .62f * h, Color.white, MarketingCanvas.Glow);
        light.color = new Color(.48f, .81f, .70f, .34f);
        var rim = Surface(face, "Carved sign", 0, 0, w, h, Color.white, signArt);
        var shadow = rim.gameObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2, -6);
        shadow.effectColor = new Color(.12f, .05f, .09f, .28f);
        button.Frame = rim;
        return button;
    }

    private static Image Preview(RectTransform face, Sprite art, float x, float y, float w, float h, float tilt = 0)
    {
        var preview = Surface(face, "Sample", x, y, w, h, Color.white, art);
        preview.preserveAspect = true;
        preview.rectTransform.localEulerAngles = new Vector3(0, 0, tilt);
        var shadow = preview.gameObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(1, -4);
        shadow.effectColor = new Color(.08f, .035f, .05f, .45f);
        return preview;
    }

    private void AddCategory(string name, float x, Sprite artwork, UnityEngine.Events.UnityAction open)
    {
        float y = -67 + 76 * Mathf.Pow(x / 548f, 2);
        var button = Sign(categories, name, x, y, 263, 313, out var face);
        if (name == "Wallpapers")
        {
            Preview(face, catalog[3].sprite, -27, 13, 108, 96, 16);
            Preview(face, catalog[8].sprite, 24, 15, 112, 94, -11);
            Preview(face, catalog[4].sprite, 0, -2, 114, 96, 3);
        }
        else Preview(face, artwork, 0, 12, 196, 116);
        var caption = Label(face, name, 0, -76, 201, 50, 29, Ivory);
        caption.font = ShopUi.SignFont;
        button.onClick.AddListener(open);
    }

    private Card PriceCard(UpgradeShopButton frame, RectTransform face, float y, float width, float height,
        UnityEngine.Events.UnityAction buyOrEquip)
    {
        var buy = MakeAction(face, "Buy", 0, y, width, height, buyOrEquip, true);
        var mark = GardenUI.Pic(face, GardenUI.Rules.wood, 0, y, width, height);
        mark.preserveAspect = false;
        Surface(mark.rectTransform, "Equipped star", -.35f * width, 1, height * .48f, height * .48f,
            Gold, MenuArt.Get("Star")).preserveAspect = true;
        Label(mark.rectTransform, GardenUI.L("In use", "Выбрано"), .065f * width, 0,
            width * .61f, height * .78f, height > 46 ? 24 : 20, Gold, weight: FontWeight.Bold);
        return new Card { frame = frame, buy = buy, buyLabel = buy.GetComponentInChildren<TMP_Text>(),
            equippedMark = mark };
    }

    private static void ShowPrice(Card card, int price, bool owned, bool active)
    {
        card.frame.RestColor = active ? Candle : owned ? Wreath : Unlit;
        card.frame.HoverColor = Color.white;
        card.frame.navigation = new Navigation { mode = Navigation.Mode.None };
        card.buyLabel.text = owned ? GardenUI.L("Use", "Выбрать") : BuyCaption(price);
        card.buy.gameObject.SetActive(!active);
        card.equippedMark.gameObject.SetActive(active);
    }

    private static Furnishing Original(string name, Sprite artwork, Func<bool> isEquipped, Action equip) =>
        new Furnishing(name, artwork, 0, () => true, isEquipped, () => { equip(); return true; });

    private static Furnishing Upgrade(Item item, string name, int price, Sprite artwork = null) =>
        new Furnishing(name, artwork ? artwork : WinterFurnishings.Artwork(item), price, () => WinterFurnishings.IsOwned(item),
            () => WinterFurnishings.IsEquipped(item), () => WinterFurnishings.BuyOrEquip(item, price));

    private void ReturnToShop()
    {
        StreetFade.LoadRoom("WinterPotionShop");
    }

    private void BuildCatalog()
    {
        Title(wallpapers, "Wallpapers");
        MakeAction(wallpapers, "Back to Categories", -593, 342, 250, 64, () => ShowCatalog(false));
        feedback = Message(wallpapers);

        cards = new Card[catalog.Count];
        for (int index = 0; index < cards.Length; index++)
        {
            int item = index;
            var sample = catalog[item];
            float x = (index % 5 - 2) * 247f;
            float y = 86 - index / 5 * 270f;
            var frame = Sign(wallpapers, sample.name, x, y, 237, 259,
                out var face, index < 5 ? 411 : y + 169);
            Preview(face, sample.sprite, 0, 24, 145, 83);
            Label(face, sample.name, 0, -34, 182, 32, 22, Ivory, weight: FontWeight.SemiBold);
            cards[item] = PriceCard(frame, face, -76, 163, 42, () =>
            {
                if (purchased.Contains(item)) Equip(item);
                else Buy(item);
            });
            frame.onClick.AddListener(() => Equip(item));
        }
    }

    private TMP_Text Message(RectTransform page)
    {
        var notice = Label(page, "", 0, -369, 698, 67, 32, GardenUI.Ink, weight: FontWeight.Bold);
        notice.font = ShopUi.SignFont;
        return notice;
    }

    private void ShowCatalog(bool open)
    {
        EventSystem.current?.SetSelectedGameObject(null);
        categories.gameObject.SetActive(!open);
        wallpapers.gameObject.SetActive(open);
        if (furnishingPage != null)
            furnishingPage.gameObject.SetActive(false);
        furnishingPage = null;
        refreshFurnishingPage = null;
        feedback.text = "";
        Refresh();
    }

    private Action BuildComparison(RectTransform page, string title, Furnishing[] items)
    {
        Title(page, title);
        MakeAction(page, "Back to Categories", -593, 342, 250, 64, () => ShowCatalog(false));
        TMP_Text notice = Message(page);
        var options = new Card[items.Length];
        bool decorations = title == "Decorations";
        Image bareWall = null;
        for (int index = 0; index < items.Length; index++)
        {
            Furnishing item = items[index];
            float x = (index % 5 - 2) * 247f;
            float y = 86 - index / 5 * 270f;
            var button = Sign(page, item.Name, x, y, 237, 259, out var face, index < 5 ? 411 : y + 169);
            Image sample = Preview(face, item.Artwork, 0, 24, 171, 84);
            if (decorations && index == 0) bareWall = sample;
            if (title == "Window Frames" && index >= 3)
            {
                Vector2 pixels = WindowFrameUpgrade.CarvedSize(item.Artwork, 939f / 769);
                sample.type = Image.Type.Sliced;
                sample.pixelsPerUnitMultiplier = pixels.y / 84f;
                sample.rectTransform.sizeDelta = pixels / sample.pixelsPerUnitMultiplier;
            }
            Label(face, item.Name, 0, -34, 182, 32, 22, Ivory, weight: FontWeight.SemiBold);
            bool toggle = decorations && index > 0;
            options[index] = PriceCard(button, face, -76, 163, 42, () => Purchase(item));
            button.onClick.AddListener(() => { if (item.IsOwned() && (toggle || !item.IsEquipped())) Purchase(item); });
        }
        return RefreshPage;

        void Purchase(Furnishing item)
        {
            bool owned = item.IsOwned();
            if (!item.Equip())
            {
                notice.text = GameLanguage.Text("Not enough coins");
                return;
            }

            if (!owned && purchaseSound != null)
                audioSource.PlayOneShot(purchaseSound, 0.55f);
            ChapterSave.Write();
            RefreshPage();
        }

        void RefreshPage()
        {
            balance.text = SceneNavigation.Coins.ToString();
            notice.text = "";
            if (bareWall) bareWall.sprite = catalog[EquippedWallpaper].sprite;
            for (int index = 0; index < items.Length; index++)
            {
                var item = items[index];
                var card = options[index];
                ShowPrice(card, item.Price, item.IsOwned(), item.IsEquipped());
                if (decorations && index > 0 && item.IsEquipped())
                {
                    card.equippedMark.gameObject.SetActive(false);
                    card.buy.gameObject.SetActive(true);
                    card.buyLabel.text = GardenUI.L("Remove", "Убрать");
                }
            }
        }
    }

    private static string BuyCaption(int price) => SceneNavigation.UpgradeTestMode
        ? GameLanguage.Text("Take for Free")
        : GameLanguage.Format("Buy  ·  {0} Coins", price);

    private void Buy(int index)
    {
        if (purchased.Contains(index))
            return;

        if (!SceneNavigation.BuyShopUpgrade(catalog[index].price))
        {
            feedback.text = GameLanguage.Text("Not enough coins");
            return;
        }

        purchased.Add(index);
        Equip(index);
        if (purchaseSound != null)
            audioSource.PlayOneShot(purchaseSound, 0.55f);
    }

    private void Equip(int index)
    {
        if (!purchased.Contains(index))
            return;

        EquippedWallpaper = index;
        ChapterSave.Write();
        feedback.text = "";
        Refresh();
    }

    private void Refresh()
    {
        balance.text = SceneNavigation.Coins.ToString();
        for (int i = 0; i < cards.Length; i++)
        {
            ShowPrice(cards[i], catalog[i].price, purchased.Contains(i), EquippedWallpaper == i);
        }
    }

    private UpgradeShopButton MakeAction(RectTransform parent, string title, float x, float y,
        float width, float height, UnityEngine.Events.UnityAction action, bool purchase = false)
    {
        var button = MakeButton(parent, title, x, y, width, height,
            new Color(.94f, .90f, .87f), Color.white, out var face);
        var art = GardenUI.Pic(face, purchase ? buttonArt : GardenUI.Rules.wood, 0, 0, width, height);
        art.preserveAspect = false;
        button.Frame = art;
        var caption = Label(face, title, 0, purchase ? 2 : 1, width * .79f, height * .72f,
            height > 50 ? 25 : 20, Ivory, weight: FontWeight.Bold);
        if (!purchase)
        {
            caption.font = ShopUi.SignFont;
            caption.fontWeight = FontWeight.Regular;
        }
        button.onClick.AddListener(action);
        return button;
    }

    private static UpgradeShopButton MakeButton(RectTransform parent, string name, float x, float y,
        float width, float height, Color rest, Color hover, out RectTransform face)
    {
        Image hitArea = Surface(parent, name, x, y, width, height, new Color(0f, 0f, 0f, 0.01f));
        hitArea.raycastTarget = true;
        face = Place(hitArea.rectTransform, "Visual", 0, 0, width, height);
        UpgradeShopButton button = hitArea.gameObject.AddComponent<UpgradeShopButton>();
        button.targetGraphic = hitArea;
        button.transition = Selectable.Transition.None;
        button.Visual = face;
        button.RestColor = rest;
        button.HoverColor = hover;
        return button;
    }

    private TMP_Text Label(RectTransform parent, string value, float x, float y, float width,
        float height, int size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center,
        FontWeight weight = FontWeight.Regular)
    {
        RectTransform rect = Place(parent, value.Length == 0 ? "Status" : value, x, y, width, height);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontWeight = weight;
        label.text = GameLanguage.Text(value);
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.fontSizeMin = size * 0.68f;
        label.fontSizeMax = size;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    private static Image Surface(RectTransform parent, string name, float x, float y, float width,
        float height, Color color, Sprite sprite = null)
    {
        RectTransform rect = Place(parent, name, x, y, width, height);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = sprite == null ? color : Color.white;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform Place(RectTransform parent, string name, float x, float y,
        float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
