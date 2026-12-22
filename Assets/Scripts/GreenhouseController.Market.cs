using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Upgrade = ChapterTwo.Upgrade;
using static GardenUI;

public sealed partial class GreenhouseController
{
    private TMP_Text shopBalance, shopNote;
    private CanvasGroup modal;
    private RectTransform offers, sheet;
    private bool upgrades, dismissing;
    private int shopPage;

    private void OpenSheet(bool improvements)
    {
        if (modal || closing) return;
        upgrades = improvements;
        shopPage = page;
        var scrim = Pic(transform, null, 0, 0, 0, 0);
        Stretch(scrim.rectTransform);
        scrim.color = new Color32(26, 19, 37, 165);
        scrim.raycastTarget = true;
        modal = scrim.gameObject.AddComponent<CanvasGroup>();
        sheet = Pic(modal.transform, Rules.paper, 0, 0, 1460, 618).rectTransform;
        string title = upgrades ? L("Greenhouse upgrades", "Улучшения оранжереи") : L("Seed shop", "Магазин семян");
        Label(sheet, title, 0, 241, 740, 65, 42, Ink, true);
        shopBalance = Label(sheet, "", -516, 238, 300, 52, 26, Pine, true);
        ActionButton(sheet, L("Close", "Закрыть"), 574, 238, 185, 64, CloseSheet);
        if (!upgrades && tiles.Length > PageSize)
        {
            ActionButton(sheet, "<", -643, -244, 77, 61, () => Flip(-1));
            ActionButton(sheet, ">", 643, -244, 77, 61, () => Flip(1));
        }
        shopNote = Label(sheet, "", 0, -246, 1165, 45, 23, Ink);
        ShowOffers();
        modal.alpha = 0;
        sheet.localScale = Vector3.one * .94f;
        sheet.DOScale(1f, .22f).SetEase(Ease.OutCubic).SetLink(modal.gameObject);
        modal.DOFade(1, .16f).SetLink(modal.gameObject);
    }

    private void Flip(int delta)
    {
        shopPage = NextPage(shopPage, delta);
        ShowOffers();
    }

    private void ShowOffers()
    {
        if (offers)
        {
            offers.gameObject.SetActive(false);
            Destroy(offers.gameObject);
        }
        offers = Node(sheet, "Offers", 0, -5, 1380, 398);
        shopBalance.text = Coins;
        shopNote.text = upgrades
            ? L("Heating and pot upgrades apply to all plants, including those already growing.",
                "Отопление и новые горшки действуют на все посадки, включая текущие.")
            : L("Out of seeds and coins? Collect a free packet here when supplies run low.",
                "Если монет и семян не осталось, а запас на исходе, здесь можно взять бесплатный пакетик.");
        if (SceneNavigation.UpgradeTestMode)
            shopNote.text = L("Test mode · all items are free", "Тестовый режим · все покупки бесплатны");
        int start = shopPage * PageSize;
        int count = upgrades ? 4 : Mathf.Min(PageSize, tiles.Length - start);
        float spacing = upgrades ? 331 : 271;
        for (int i = 0; i < count; i++)
        {
            var card = Pic(offers, Rules.wood, (i - (count - 1) * .5f) * spacing, 0, spacing - 10, 394).rectTransform;
            if (upgrades) UpgradeOffer(card, (Upgrade)i);
            else SeedOffer(card, start + i);
        }
    }

    private void SeedOffer(RectTransform card, int i)
    {
        var crop = Rules.crops[i];
        var supply = ChapterTwo.Stock(crop.Id);
        card.name = crop.Id + " offer";
        Pic(card, crop.packet, 0, 117, 115, 108);
        Label(card, crop.ingredient.DisplayName, 0, 40, 228, 39, 24, Cream, true);
        int seconds = Mathf.CeilToInt(ChapterTwo.GrowthSeconds(crop));
        string harvest = "+" + ChapterTwo.Yield(crop) + (crop.harvests > 1 ? $" ×{crop.harvests}" : "");
        Label(card, L($"Seeds ×{supply.seeds}  ·  {seconds}s  ·  {harvest}", $"Семена ×{supply.seeds}  ·  {seconds} с  ·  {harvest}"),
            0, -1, 226, 34, 20, Gold);
        PriceButton(card, L("Seeds", "Семена"), -66, ChapterTwo.SeedPrice(crop), () =>
        {
            if (!ChapterTwo.Buy(crop, true)) return;
            Select(i);
            Purchased(L("Packet added. Close the shop and pick a pot.", "Семена выбраны. Закройте магазин и нажмите на горшок."));
        });
        PriceButton(card, L("Ingredient", "Урожай"), -135, crop.supplyPrice, () =>
        {
            if (!ChapterTwo.Buy(crop, false)) return;
            Refresh();
            Purchased(crop.ingredient.DisplayName + L(" +1 · ready for brewing", " +1 · можно использовать для варки"));
        });
    }

    private void UpgradeOffer(RectTransform card, Upgrade kind)
    {
        Sprite icon;
        string name, detail;
        string unavailable = L("Owned", "Куплено");
        int price = ChapterTwo.Price(kind);
        card.name = kind + " offer";
        switch (kind)
        {
            case Upgrade.ExtraPot:
                icon = Rules.pots[State.potLevel];
                name = L("Extra pot", "Новый горшок");
                detail = L($"Pots in use  {State.unlocked} / {ChapterTwo.Capacity}",
                    $"Горшков  {State.unlocked} из {ChapterTwo.Capacity}");
                if (price < 0 && State.unlocked < ChapterTwo.MaxPots)
                    unavailable = L("Expand first", "Расширьте стол");
                break;
            case Upgrade.Expansion:
                icon = State.expansion == 0 ? Rules.garland : Rules.star;
                name = State.expansion == 0 ? L("Renovation", "Ремонт") : L("Winter festival", "Зимний праздник");
                detail = price < 0 ? L("Full-sized bench", "Стол расширен")
                    : L("New decor and +1 pot slot", "Новый декор и ещё одно место");
                break;
            case Upgrade.PotQuality:
                icon = Rules.pots[Mathf.Min(2, State.potLevel + 1)];
                name = State.potLevel == 0 ? L("Glazed pots", "Глазурь") : L("Royal pots", "Позолота");
                int bonus = State.potLevel == 0 ? Rules.glazed.extraYield : Rules.royal.extraYield;
                detail = L($"Base yield +{bonus} per harvest", $"К базовому урожаю +{bonus}");
                break;
            default:
                icon = Rules.watch;
                name = State.speedLevel == 0 ? L("Heating", "Отопление") : L("Insulation", "Утепление");
                float factor = State.speedLevel == 0 ? Rules.heating.timeFactor : Rules.insulation.timeFactor;
                int saving = Mathf.RoundToInt((1f - factor) * 100);
                detail = L($"Growth time −{saving}%", $"Время роста −{saving}%");
                break;
        }
        Pic(card, icon, 0, 94, 158, 143);
        Label(card, name, 0, -7, 277, 45, 28, Cream, true);
        Label(card, detail, 0, -57, 280, 40, 22, Gold);
        PriceButton(card, price < 0 ? unavailable : L("Buy", "Купить"), -129, price, () =>
        {
            if (!ChapterTwo.UpgradeGarden(kind)) return;
            Refresh();
            Purchased(name + L(" · installed", " · готово"));
        });
    }

    private static void PriceButton(RectTransform card, string title, float y, int price, Action buy)
    {
        var frame = Pic(card, Rules.paper, 0, y, 222, 59);
        frame.name = title;
        bool free = price == 0 || SceneNavigation.UpgradeTestMode;
        if (price >= 0)
            title += free ? L(" · free", " · даром") : L($" · {price} coins", $" · {price} мон.");
        bool available = price >= 0 && (free || SceneNavigation.Coins >= price);
        var button = Click(frame, buy);
        button.interactable = available;
        Label(frame.transform, title, 0, 0, 195, 41, 22, available ? Pine : Ink, true);
    }

    private void Purchased(string message)
    {
        ShowOffers();
        ShopActionAudio.Play(ShopActionAudio.Cue.Purchase);
        Pulse(shopBalance.transform);
        shopNote.text = message;
        Pulse(shopNote.transform);
    }

    private void CloseSheet()
    {
        if (dismissing || !modal) return;
        dismissing = true;
        modal.interactable = false;
        modal.DOKill();
        sheet.DOKill();
        sheet.DOScale(.95f, .16f).SetLink(modal.gameObject);
        modal.DOFade(0f, .16f).SetLink(modal.gameObject).OnComplete(() =>
        {
            Destroy(modal.gameObject);
            modal = null;
            dismissing = false;
        });
    }

    private static void Pulse(Transform target)
    {
        target.DOKill();
        target.localScale = Vector3.one;
        target.DOScale(1.09f, .13f).SetLoops(2, LoopType.Yoyo).SetLink(target.gameObject);
    }
}
