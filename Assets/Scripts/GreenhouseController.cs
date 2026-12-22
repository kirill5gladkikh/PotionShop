using System;
using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Crop = GreenhouseSettings.Crop;
using Stage = ChapterTwo.Stage;
using static GardenUI;

[RequireComponent(typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster))]
public sealed partial class GreenhouseController : MonoBehaviour
{
    [SerializeField] private Image backdrop, surround;
    [SerializeField] private RectTransform garden;

    private sealed class Plot
    {
        public RectTransform root;
        public Image pot, plant, tag, can, lamp, glow;
        public Button clear;
        public TMP_Text caption;
        public Stage stage = (Stage)(-1);
        public string plantId;
        public int seconds = -1;
    }

    private sealed class Tile
    {
        public Image frame;
        public TMP_Text seeds, stock;
    }

    private readonly Plot[] plots = new Plot[ChapterTwo.MaxPots];
    private Tile[] tiles;
    private CanvasGroup room;
    private TMP_Text wallet, hint;
    private Image garland, bellLeft, bellRight, lampLeft, lampRight, dragPacket;
    private int selected, page;
    private float clearAt;
    private bool closing, standalone;
    private const int PageSize = 5;
    private static ChapterTwo.State State => ChapterTwo.Garden;
    private static string Coins => GameLanguage.Format("{0} Coins", SceneNavigation.Coins);

    private void Start()
    {
        // Additive entry keeps the customer, cabinet, story and input module alive.
        standalone = SceneManager.GetActiveScene() == gameObject.scene;
        if (standalone && !EventSystem.current)
            new GameObject("Garden input", typeof(EventSystem), typeof(InputSystemUIInputModule));
        ChapterTwo.PanelOpen = true;
        room = GetComponent<CanvasGroup>();
        room.alpha = 0;
        room.DOFade(1, .24f).SetUpdate(true).SetLink(gameObject);

        garland = Pic(garden, Rules.garland, 0, 289, 336, 174);
        bellLeft = Pic(garden, Rules.star, -398, 266, 82, 126);
        bellRight = Pic(garden, Rules.star, 398, 266, 82, 126);
        lampLeft = Pic(garden, Rules.lantern, -708, -120, 102, 143);
        lampRight = Pic(garden, Rules.lantern, 708, -120, 102, 143);

        ActionButton(garden, L("Back to shop", "В лавку"), -661, 395, 226, 72, Back);
        var purse = Pic(garden, Rules.paper, -431, 395, 203, 68);
        wallet = Label(purse.transform, "", 0, 0, 174, 46, 25, Ink, true);
        ActionButton(garden, L("Seed shop", "Магазин семян"), 424, 395, 236, 72, () => OpenSheet(false));
        ActionButton(garden, L("Upgrades", "Улучшения"), 662, 395, 212, 72, () => OpenSheet(true));

        for (int i = 0; i < plots.Length; i++) MakePot(i);
        var line = Pic(garden, Rules.wood, 0, -274, 1010, 54);
        hint = Label(line.transform, "", 0, 0, 964, 35, 22, Cream);
        tiles = new Tile[Rules.crops.Length];
        for (int i = 0; i < tiles.Length; i++) MakeTile(i);
        if (tiles.Length > PageSize)
        {
            ActionButton(garden, "<", -745, -370, 72, 72, () => Select(NextPage(page, -1) * PageSize));
            ActionButton(garden, ">", 745, -370, 72, 72, () => Select(NextPage(page, 1) * PageSize));
        }
        int berry = Array.FindIndex(Rules.crops, c => c.Id == "RedBerry");
        bool quest = ChapterTwo.CommissionWaiting || ChapterTwo.Progress == ChapterTwo.Step.Harvest;
        Select(quest && berry >= 0 ? berry : 0);
    }

    private void Update()
    {
        if (closing) return;
        if (standalone && !PotionInventory.Instance) ChapterTwo.Tick(Time.deltaTime);
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (modal) CloseSheet();
            else Back();
            return;
        }
        for (int i = 0; i < State.unlocked; i++)
        {
            var pot = State.pots[i];
            var plot = plots[i];
            if (pot.Phase != plot.stage || Mathf.CeilToInt(pot.remaining) != plot.seconds)
                RefreshPlot(i);
        }
        if (clearAt > 0 && Time.unscaledTime >= clearAt) ShowHint();
    }

    private void Back()
    {
        if (modal || closing) return;
        closing = true;
        room.interactable = false;
        EventSystem.current?.SetSelectedGameObject(null);
        room.DOFade(0, .18f).SetUpdate(true).SetLink(gameObject).OnComplete(() =>
        {
            if (standalone)
            {
                ChapterTwo.PanelOpen = false;
                SceneManager.LoadSceneAsync("WinterPotionShop");
            }
            else SceneManager.UnloadSceneAsync(gameObject.scene);
        });
    }

    private void MakePot(int i)
    {
        var hit = Pic(garden, null, 0, 0, 207, 411);
        hit.color = Color.clear;
        hit.name = "Plot " + (i + 1);
        Click(hit, () => Tend(i));
        Listen(hit, EventTriggerType.Drop, _ =>
        {
            if (dragPacket && State.pots[i].Phase == Stage.Empty) Tend(i);
        });
        var plot = plots[i] = new Plot { root = hit.rectTransform };
        var shadow = Pic(plot.root, MarketingCanvas.Glow, 0, -146, 236, 58);
        shadow.preserveAspect = false;
        shadow.color = new Color(.13f, .06f, .08f, .82f);
        plot.pot = Pic(plot.root, Rules.pots[0], 0, -71, 185, 171);
        plot.plant = Pic(plot.root, Rules.seeds, 0, -29, 69, 38);
        plot.plant.rectTransform.pivot = new Vector2(.5f, 0);
        plot.tag = Pic(plot.root, Rules.paper, 0, -177, 201, 54);
        plot.caption = Label(plot.tag.transform, "", 0, 0, 177, 36, 22, Ink, true);
        plot.can = Pic(plot.tag.transform, Rules.wateringCan, -64, 0, 43, 36);
        plot.glow = Pic(plot.root, MarketingCanvas.Glow, 72, -80, 114, 114);
        plot.glow.color = new Color(1, .74f, .29f, .9f);
        plot.lamp = Pic(plot.root, Rules.lantern, 72, -80, 52, 70);
        plot.lamp.name = "Lamp " + (i + 1);
        Click(plot.lamp, () =>
        {
            ChapterTwo.SetWarmPot(i);
            Notify(L("The lamp speeds up growth in this pot.", "Под этой лампой растение созреет быстрее."));
            Refresh();
            Pulse(plot.lamp.transform);
        });
        plot.clear = ActionButton(plot.root, L("Clear", "Убрать"), 0, 143, 140, 45, () =>
        {
            if (ChapterTwo.ClearRegrowth(i)) Refresh();
        });
    }

    private void MakeTile(int i)
    {
        var crop = Rules.crops[i];
        var frame = Pic(garden, Rules.paper, 0, -373, 264, 124);
        frame.name = crop.Id + " stock";
        Click(frame, () => Select(i));
        Pic(frame.transform, crop.packet, -79, 0, 77, 87);
        Label(frame.transform, crop.ingredient.DisplayName, 38, 32, 162, 32, 21, Ink, true);
        var tile = tiles[i] = new Tile { frame = frame };
        tile.seeds = Label(frame.transform, "", 36, 0, 156, 32, 21, Pine, true);
        Pic(frame.transform, crop.item, 1, -30, 39, 36);
        tile.stock = Label(frame.transform, "", 52, -30, 84, 32, 21, Ink);
        Listen(frame, EventTriggerType.BeginDrag, _ =>
        {
            Select(i);
            if (ChapterTwo.Stock(crop.Id).seeds > 0)
                dragPacket = Pic(garden, crop.packet, 0, -350, 90, 105);
        });
        Listen(frame, EventTriggerType.Drag, data =>
        {
            if (dragPacket && RectTransformUtility.ScreenPointToLocalPointInRectangle(garden, data.position, null, out var point))
                dragPacket.rectTransform.anchoredPosition = point;
        });
        Listen(frame, EventTriggerType.EndDrag, _ =>
        {
            if (dragPacket) Destroy(dragPacket.gameObject);
            dragPacket = null;
        });
    }

    private static void Listen(Image image, EventTriggerType type, Action<PointerEventData> action)
    {
        if (!image.TryGetComponent(out EventTrigger trigger)) trigger = image.gameObject.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => action((PointerEventData)data));
        trigger.triggers.Add(entry);
    }

    private static int NextPage(int current, int delta)
    {
        int count = (Rules.crops.Length + PageSize - 1) / PageSize;
        return (current + count + delta) % count;
    }

    private void Select(int index)
    {
        selected = index;
        page = index / PageSize;
        clearAt = 0;
        Refresh();
    }

    private void Refresh()
    {
        wallet.text = Coins;
        surround.sprite = backdrop.sprite = Rules.rooms[State.expansion];
        garland.enabled = State.expansion == 1;
        bellLeft.enabled = bellRight.enabled = State.potLevel == 2;
        lampLeft.enabled = State.speedLevel >= 1;
        lampRight.enabled = State.speedLevel >= 2;
        int start = page * PageSize;
        int count = Mathf.Min(PageSize, tiles.Length - start);
        for (int i = 0; i < tiles.Length; i++)
        {
            var tile = tiles[i];
            bool visible = i >= start && i < start + count;
            tile.frame.gameObject.SetActive(visible);
            if (!visible) continue;
            tile.frame.rectTransform.anchoredPosition = new Vector2(
                (i - start - (count - 1) * .5f) * 278, i == selected ? -364 : -375);
            tile.frame.color = i == selected ? new Color(1, .82f, .5f) : Color.white;
            var supply = ChapterTwo.Stock(Rules.crops[i].Id);
            tile.seeds.text = L($"Seeds × {supply.seeds}", $"Семена × {supply.seeds}");
            tile.stock.text = "× " + supply.Total;
        }
        float spacing = Mathf.Min(341f, 1310f / State.unlocked);
        for (int i = 0; i < plots.Length; i++)
        {
            var plot = plots[i];
            plot.root.gameObject.SetActive(i < State.unlocked);
            if (i >= State.unlocked) continue;
            plot.root.anchoredPosition = new Vector2((i - (State.unlocked - 1) * .5f) * spacing, -35);
            plot.pot.sprite = Rules.pots[State.potLevel];
            plot.glow.enabled = i == State.warmPot;
            plot.lamp.color = i == State.warmPot ? Color.white : new Color(.50f, .54f, .61f, .81f);
            RefreshPlot(i);
        }
        if (clearAt == 0) ShowHint();
    }

    private void RefreshPlot(int slot)
    {
        var pot = State.pots[slot];
        var plot = plots[slot];
        var crop = Rules.Find(pot.plantId);
        var stage = pot.Phase;
        if (stage != plot.stage || pot.plantId != plot.plantId)
        {
            plot.stage = stage;
            plot.plantId = pot.plantId;
            plot.plant.enabled = stage != Stage.Empty;
            plot.plant.rectTransform.DOKill();
            if (plot.plant.enabled)
            {
                plot.plant.sprite = stage switch
                {
                    Stage.Dry => Rules.seeds,
                    Stage.Sprout => crop.sprout,
                    Stage.Bud => crop.bud,
                    _ => crop.ripe
                };
                float w = stage switch { Stage.Dry => 61, Stage.Sprout => 86, Stage.Bud => 137, _ => 185 };
                var plant = plot.plant.rectTransform;
                plant.sizeDelta = new Vector2(w, Mathf.Min(190, w * plot.plant.sprite.rect.height / plot.plant.sprite.rect.width));
                plant.anchoredPosition = new Vector2(0, stage == Stage.Dry ? -40 : -30);
                plant.localScale = Vector3.one * .52f;
                plant.DOScale(1f, .36f).SetEase(Ease.OutBack).SetLink(gameObject);
                if (stage == Stage.Ripe)
                    plant.DOScale(1.035f, 1.1f).SetDelay(.38f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(gameObject);
            }
            plot.tag.color = stage == Stage.Ripe ? new Color(.73f, 1f, .76f) : Color.white;
            plot.can.enabled = stage == Stage.Dry;
            plot.caption.rectTransform.anchoredPosition = new Vector2(plot.can.enabled ? 18 : 0, 0);
        }
        plot.clear.gameObject.SetActive(pot.cuts > 0 && stage != Stage.Ripe);
        if (stage == Stage.Ripe && clearAt == 0) ShowHint();
        plot.seconds = Mathf.CeilToInt(pot.remaining);
        plot.caption.text = stage switch
        {
            Stage.Empty => L("Plant", "Посадить"),
            Stage.Dry => L("Water", "Полить"),
            Stage.Ripe => L($"Harvest +{ChapterTwo.Yield(crop)}", $"Собрать +{ChapterTwo.Yield(crop)}"),
            _ => crop.ingredient.DisplayName + " · " + plot.seconds + L("s", " с")
        };
    }

    private void ShowHint()
    {
        clearAt = 0;
        var crop = Rules.crops[selected];
        if (Array.Exists(State.pots, p => p.Phase == Stage.Ripe))
            hint.text = L("Click a ripe plant to harvest it. It will wait for you.",
                "Нажмите на созревшее растение, чтобы собрать урожай. Оно не завянет.");
        else if (ChapterTwo.Stock(crop.Id).seeds > 0)
            hint.text = L("Choose a packet, then click an empty pot. Click a lantern to move the light.",
                "Выберите семена и нажмите на горшок. Чтобы перенести свет, нажмите на фонарь.");
        else
            hint.text = L("Out of seeds for this plant. Visit the seed shop or select another packet.",
                "Эти семена закончились. Выберите другой пакетик или загляните в магазин семян.");
    }

    private void Notify(string message)
    {
        hint.text = message;
        clearAt = Time.unscaledTime + 3;
    }

    private void Tend(int i)
    {
        if (modal || closing) return;
        var pot = State.pots[i];
        switch (pot.Phase)
        {
            case Stage.Empty:
                if (!ChapterTwo.Plant(i, Rules.crops[selected])) { OpenSheet(false); return; }
                ShopActionAudio.Play(ShopActionAudio.Cue.Plant);
                Notify(L("Planted! Click the pot again to water it.", "Семена в земле! Нажмите на горшок ещё раз, чтобы полить."));
                break;
            case Stage.Dry:
                if (!ChapterTwo.Water(i)) return;
                ShopActionAudio.Play(ShopActionAudio.Cue.Water);
                StartCoroutine(Pour(plots[i].root));
                Notify(L("Watered! The plant will grow while you work in the shop.",
                    "Полито! Растение продолжит расти, пока вы работаете в лавке."));
                break;
            case Stage.Ripe:
                var crop = Rules.Find(pot.plantId);
                if (!ChapterTwo.Harvest(i)) return;
                ShopActionAudio.Play(ShopActionAudio.Cue.Harvest);
                StartCoroutine(Collect(i, Array.IndexOf(Rules.crops, crop)));
                Notify($"{crop.ingredient.DisplayName}  +{ChapterTwo.Yield(crop)}" +
                    (pot.cuts < crop.harvests ? L(" · A second harvest is growing.", " · Скоро созреет новый урожай.") : ""));
                break;
            default:
                Notify(L("Growing. No more water needed.", "Растение подрастает. Больше поливать не нужно."));
                break;
        }
        Refresh();
    }

    private IEnumerator Pour(RectTransform target)
    {
        var can = Pic(target, Rules.wateringCan, 0, 0, 131, 110);
        // Keep the spout over the soil as the can tips. Each spray leaves the
        // spout in turn and falls under gravity independently of the can.
        const float firstDrop = .24f, interval = .09f, duration = .36f;
        var drops = new Image[6];
        for (int i = 0; i < drops.Length; i++)
            drops[i] = Pic(target, Rules.droplets, 0, 0, 23, 29);
        for (float t = 0; t < 1.11f; t += Time.unscaledDeltaTime)
        {
            float tip = Mathf.SmoothStep(0, 1, t / .28f) * Mathf.SmoothStep(1, 0, (t - .70f) / .32f);
            var rotation = Quaternion.Euler(0, 0, 48 * tip);
            Vector2 spout = new Vector2(17, 84) + new Vector2(14, 38) * (1 - tip);
            can.rectTransform.localRotation = rotation;
            can.rectTransform.anchoredPosition = spout - (Vector2)(rotation * new Vector2(-52, 22));
            can.color = new Color(1, 1, 1, Mathf.Clamp01(Mathf.Min(t, 1.11f - t) * 7));
            for (int i = 0; i < drops.Length; i++)
            {
                float age = Mathf.Clamp01((t - firstDrop - i * interval) / duration);
                var spray = drops[i];
                float spread = (i % 3 - 1) * 11;
                spray.rectTransform.anchoredPosition = new Vector2(12 + (spread - 15) * age, 77 - 30 * age - 70 * age * age);
                spray.color = new Color(1, 1, 1, Mathf.Clamp01(Mathf.Min(age, 1 - age) * 7));
            }
            yield return null;
        }
        Destroy(can.gameObject);
        foreach (var spray in drops) Destroy(spray.gameObject);
    }

    private IEnumerator Collect(int slot, int index)
    {
        var fruit = Pic(garden, Rules.crops[index].item, 0, 0, 90, 90);
        Vector2 start = plots[slot].root.anchoredPosition + Vector2.up*55f;
        Vector2 end = tiles[index].frame.gameObject.activeSelf ?
            tiles[index].frame.rectTransform.anchoredPosition : new Vector2(0,-350);
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .56f)
        {
            fruit.rectTransform.anchoredPosition = Vector2.Lerp(start,end,Mathf.SmoothStep(0,1,t))
                + Vector2.up*(130*Mathf.Sin(t*Mathf.PI));
            fruit.rectTransform.localScale = Vector3.one * (1-.55f*t);
            yield return null;
        }
        Destroy(fruit.gameObject);
    }
}
