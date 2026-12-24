using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Cue = ShopActionAudio.Cue;

public sealed class NarrativeManager : MonoBehaviour
{
    private enum Step { Intro, Outside, Advertise, Attract, Return, Talk, Brew, Serve, FirstSale, Complete }
    private enum Moment { Poster, Posted, Catch, Launch, Delivered, Complaint, Upgrade, Broke, Wall, Window, Till, Shelf, Alchemy, Processed, Unknown }
    private static NarrativeManager instance;
    private static readonly StoryText[] Objectives = {
        default,
        new("Go outside.", "Выйдите на улицу."),
        new("Advertise your shop.", "Дайте рекламу лавки."),
        new("Attract your first customer.", "Привлеките первого покупателя."),
        new("Return to your shop.", "Вернитесь в лавку."),
        new("Talk to your first customer.", "Поговорите с первым покупателем."),
        new("Brew the first order.", "Сварите зелье для первого заказа."),
        new("Serve your first customer.", "Обслужите первого покупателя.")
    };

    private readonly HashSet<Moment> seen = new();
    private readonly Queue<StoryText> thoughts = new();
    private Step step;
    private NarrativeView view;
    private SceneNavigation shop;
    private SceneNavigation brewing;
    private StreetPassage shopDoor;
    private DisplayCounter counter;
    private WindowFrameUpgrade window;
    private WallpaperUpgrade wall;
    private PotionCabinet cabinet;
    private Camera sceneCamera;
    private AudioSource audioSource;
    private AudioClip wind;
    private Coroutine sceneEntry;
    private bool streetIntroSeen, modal, skip, questChanged, advanceArmed;
    private int blockedThroughFrame = -1;
    private float thoughtStarted;
    private string currentThought;
    private Action restoreShot;
    private float lastCheckpoint;
    private ChapterTwo.Step lastChapterTwoStep;
    private WinterFairStory.Step lastFairStep;
    [SerializeField, Min(.005f)] private float secondsPerCharacter = .027f;

    public static bool InputBlocked => ChapterTwo.PanelOpen || instance && (instance.modal || Time.frameCount <= instance.blockedThroughFrame);
    public static bool IsStoryCustomer => instance && instance.step >= Step.Talk && instance.step <= Step.FirstSale;
    internal static bool ChapterCompleted => !instance || instance.step == Step.Complete;
    public static bool CustomerAllowed => !instance || instance.step >= Step.Talk;
    public static bool OrderAllowed => !instance || (instance.step >= Step.Brew && instance.step <= Step.Serve) || instance.step == Step.Complete;
    public static bool CanBrew => !instance || instance.step >= Step.Brew && instance.step != Step.FirstSale;
    public static bool NeedsShopDoor(bool inside) => instance && !instance.modal &&
        (inside
            ? (instance.step >= Step.Outside && instance.step <= Step.Attract) ||
                WinterFairStory.Active && WinterFairStory.Progress == WinterFairStory.Step.Fair
            : instance.step == Step.Return || MarketingSession.Waiting > 0 ||
                WinterFairStory.Active && WinterFairStory.Progress == WinterFairStory.Step.BackToShop);
    public static bool ShowStrategy => instance && instance.step >= Step.Advertise && instance.step <= Step.Attract;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => instance = null;

    internal static int OpeningStep => instance ? (int)instance.step : 0;
    internal static bool CanResumeOpening(int value) => value >= (int)Step.Outside && value <= (int)Step.Serve;

    internal static void Begin(TMP_FontAsset font, AudioClip wind, ChapterSave.Checkpoint saved = null)
    {
        if (instance)
        {
            instance.gameObject.SetActive(false);
            Destroy(instance.gameObject);
        }
        SceneNavigation.ResetGameSession();
        MarketingSession.ResetSession();
        StreetPassage.ResetState();
        CustomerAI.ResetVisit();
        WallpaperShop.ResetWallpaperSession();
        WindowFrameUpgrade.ResetSession();
        DisplayCounter.ResetSession();
        if (PotionInventory.Instance) PotionInventory.Instance.ResetSession();

        CreateStory(font, wind);
        if (saved != null)
        {
            instance.step = saved.garden.step == ChapterTwo.Step.Inactive && CanResumeOpening(saved.openingStep)
                ? (Step)saved.openingStep : Step.Complete;
            instance.streetIntroSeen = instance.step >= Step.Advertise;
            ChapterTwo.Restore(saved.garden);
            WinterFairStory.Restore(saved.fair);
            SceneNavigation.Coins = saved.coins;
            SceneNavigation.Reputation = saved.reputation;
            SceneNavigation.CurrentCustomer = saved.customer;
            AlchemySession.Restore(saved);
            MarketingSession.Restore(saved.street);
            CustomerHistory.Restore(saved.orders, saved.sales);
            WallpaperShop.Restore(saved);
            WindowFrameUpgrade.Restore(saved);
            DisplayCounter.Restore(saved);
            WinterFurnishings.Restore(saved);
            PotionInventory.LoadOnEntry(saved.potions);
            return;
        }
        instance.BeginModal();
        instance.view.SetDim(1);
    }

    private static void CreateStory(TMP_FontAsset font, AudioClip wind)
    {
        var owner = new GameObject("Story and objectives", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(AudioSource), typeof(NarrativeManager));
        DontDestroyOnLoad(owner);
        instance = owner.GetComponent<NarrativeManager>();
        instance.wind = wind;
        instance.audioSource = owner.GetComponent<AudioSource>();
        instance.audioSource.playOnAwake = false;
        instance.view = new NarrativeView(owner, font, () => instance.skip = true);
    }

    // Opening the shop scene directly in the editor skips the menu and intro.
    internal static void EnsureShopStory(TMP_FontAsset font)
    {
        if (instance) return;
        CreateStory(font, null);
        instance.step = Step.Complete;
        instance.OnSceneChanged(default, SceneManager.GetActiveScene());
    }

    private void OnEnable() => SceneManager.activeSceneChanged += OnSceneChanged;

    private void OnApplicationQuit() => ChapterSave.Write();

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= OnSceneChanged;
        restoreShot?.Invoke();
        restoreShot = null;
    }

    private void OnSceneChanged(Scene previous, Scene next)
    {
        if (sceneEntry != null) StopCoroutine(sceneEntry);
        restoreShot?.Invoke();
        restoreShot = null;
        shop = brewing = null;
        sceneCamera = null;
        if (next.name == "MainMenu")
        {
            if (instance == this) instance = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        sceneEntry = StartCoroutine(EnterScene(next.name));
    }

    private IEnumerator EnterScene(string name)
    {
        yield return null;
        while (StreetPassage.Busy) yield return null;

        sceneCamera = Camera.main;
        switch (name)
        {
            case "WinterPotionShop":
                shop = FindFirstObjectByType<SceneNavigation>();
                shopDoor = FindFirstObjectByType<StreetPassage>();
                counter = FindFirstObjectByType<DisplayCounter>();
                wall = FindFirstObjectByType<WallpaperUpgrade>();
                window = FindFirstObjectByType<WindowFrameUpgrade>();
                cabinet = FindFirstObjectByType<PotionCabinet>();
                if (step == Step.Intro)
                    yield return Intro();
                if (step == Step.Complete) MarketingSession.StartClockIfIdle();
                if ((step == Step.Return || step == Step.Complete) && MarketingSession.Waiting > 0)
                {
                    yield return new WaitForSeconds(MarketingSession.AdvertisedDelay);
                    while (RecipeJournal.BlocksBrewingInput || StreetPassage.Busy) yield return null;
                }
                if ((step == Step.Return || step == Step.Complete) && MarketingSession.TryActivateCustomer() &&
                    !MarketingSession.Greeted && shop)
                {
                    if (step == Step.Return) SetStep(Step.Talk);
                    if (MarketingSession.CurrentSource == MarketingSource.PigeonComplaint)
                        yield return PigeonComplaint();
                    else
                        yield return WelcomeVisitor();
                }
                if (WinterFairStory.Active && WinterFairStory.Progress == WinterFairStory.Step.BackToShop)
                {
                    BeginModal();
                    yield return Dialogue(WinterFairStory.Closing);
                    yield return Card(new StoryText("STORY COMPLETE", "ИСТОРИЯ ЗАВЕРШЕНА"), WinterFairStory.FifthTitle,
                        new StoryText("The shop is still open", "Лавка всё ещё открыта").Value, Cue.StoryComplete);
                    WinterFairStory.Advance();
                    ChapterSave.Write();
                    EndModal();
                }
                break;
            case "Street":
                if (step == Step.Outside) SetStep(Step.Advertise);
                if (WinterFairStory.Active && WinterFairStory.Progress == WinterFairStory.Step.Fair)
                {
                    BeginModal();
                    yield return Dialogue(WinterFairStory.FairLines, new StoryText("Fox", "Лис").Value);
                    WinterFairStory.Advance();
                    ChapterSave.Write();
                    EndModal();
                }
                else if (step <= Step.Attract && !streetIntroSeen && StreetDirector.Current)
                {
                    yield return StreetIntro(StreetDirector.Current);
                    streetIntroSeen = true;
                }
                break;
            case "BrewingStation":
                brewing = FindFirstObjectByType<SceneNavigation>();
                if (step == Step.Brew)
                    Once(Moment.Alchemy, new StoryText("Okay. How hard can alchemy possibly be?", "Так. Насколько сложной может быть алхимия?"));
                break;
        }
        sceneEntry = null;
    }

    internal static bool IntroPending => !instance || instance.step == Step.Intro;

    private IEnumerator Intro()
    {
        view.SetOpening(false);
        view.SetDim(0);
        yield return PotionMusic.PlayIntro(() => skip);
        SetStep(Step.Outside);
        EndModal();
    }

    private Vector3 WallPoint(Vector3 original) => original + new Vector3(-2.1f, 1.7f, 0);

    private IEnumerator ShopShot(Vector3 target, float size, ChapterOne.Line line)
    {
        yield return MoveCamera(target, size);
        yield return Dialogue(new[] { line });
    }

    private IEnumerator MoveCamera(Vector3 target, float size)
    {
        if (!sceneCamera || skip) yield break;
        Vector3 start = sceneCamera.transform.position;
        float startSize = sceneCamera.orthographicSize;
        target.z = start.z;
        for (float t = 0; t < 1 && !skip; t += Time.unscaledDeltaTime / .7f)
        {
            float blend = Mathf.SmoothStep(0, 1, t);
            sceneCamera.transform.position = Vector3.Lerp(start, target, blend);
            sceneCamera.orthographicSize = Mathf.Lerp(startSize, size, blend);
            yield return null;
        }
        if (!skip) { sceneCamera.transform.position = target; sceneCamera.orthographicSize = size; }
    }

    private IEnumerator StreetIntro(StreetDirector street)
    {
        BeginModal();
        var rig = street.rig;
        float initialX = rig.transform.position.x;
        rig.Lock(true);
        var streetView = rig.view; float initialSize = streetView.orthographicSize; float initialY = streetView.transform.position.y; restoreShot = () => { if (streetView) { streetView.orthographicSize = initialSize; var p = streetView.transform.position; p.y = initialY; streetView.transform.position = p; } if (rig) { rig.MoveTo(initialX); rig.Lock(false); } };
        var board = Nearest(street.boards, initialX, renderer => renderer.bounds.center.x);
        var bird = Nearest(street.birds, board ? board.bounds.center.x : initialX, item => item.transform.position.x);
        if (board && !skip)
        {
            yield return PanStreet(rig, board.bounds.center.x);
            if (!skip) board.color = new Color(1, .9f, .68f);
        }
        yield return Dialogue(ChapterOne.Board);
        if (board) board.color = Color.white;
        if (!skip) street.sound.Play(StreetCue.Coo);
        if (bird && !skip)
        {
            yield return PanStreet(rig, bird.transform.position.x);
            bird.FaceCamera(rig.transform.position.x);
            var start = streetView.transform.position;
            float zoom = initialSize * .65f;
            var target = start;
            target.y = Mathf.Clamp(bird.transform.position.y, start.y - (initialSize - zoom), start.y + (initialSize - zoom));
            if (sceneCamera == streetView) yield return MoveCamera(target, zoom);
            if (sceneCamera == streetView) yield return Pause(2f);
            if (sceneCamera == streetView) yield return MoveCamera(start, initialSize);
        }
        yield return Pause(.55f);
        yield return Dialogue(ChapterOne.Bird);
        yield return PanStreet(rig, initialX);
        restoreShot?.Invoke();
        restoreShot = null;
        EndModal();
    }

    private static T Nearest<T>(T[] items, float x, Func<T, float> getX) where T : UnityEngine.Object
    {
        T result = null;
        float closest = float.PositiveInfinity;
        foreach (var item in items)
        {
            if (!item) continue;
            float distance = Mathf.Abs(x - getX(item));
            if (distance >= closest) continue;
            closest = distance;
            result = item;
        }
        return result;
    }

    private IEnumerator PanStreet(StreetCamera rig, float targetX)
    {
        float start = rig.transform.position.x;
        for (float t = 0; t < 1 && !skip; t += Time.unscaledDeltaTime / .8f)
        {
            rig.MoveTo(Mathf.SmoothStep(start, targetX, t));
            yield return null;
        }
        if (!skip) rig.MoveTo(targetX);
    }

    // Story dialogue and Skip have their own canvas above the room controls.
    private void SetRoomControls(bool visible)
    {
        if (shop && shop.brewButton)
            shop.brewButton.GetComponentInParent<Canvas>().enabled = visible;
        if (brewing && brewing.returnButton)
            brewing.returnButton.GetComponentInParent<Canvas>(true).enabled = visible;
    }

    private void BeginModal()
    {
        skip = false;
        modal = true;
        advanceArmed = false;
        SetRoomControls(false);
        view.SetModal(true);
    }

    private void EndModal()
    {
        SetRoomControls(true);
        view.SetModal(false);
        audioSource.Stop();
        modal = false;
        blockedThroughFrame = Time.frameCount;
    }

    private IEnumerator Dialogue(ChapterOne.Line[] lines, string speaker = null)
    {
        if (skip) yield break;
        view.SetDialogue(.01f);
        string name = speaker ?? (shop && shop.customerAI ? shop.customerAI.customerName : new StoryText("Customer", "Покупатель").Value);
        foreach (var line in lines)
        {
            if (skip) break;
            int count = view.ShowLine(line, name);
            float elapsed = 0;
            int visible = -1;
            int lastTick = -4;
            while (!skip)
            {
                elapsed += Time.unscaledDeltaTime;
                int next = Mathf.Min(count, Mathf.FloorToInt(elapsed / secondsPerCharacter));
                view.SetDialogue(Mathf.SmoothStep(.01f, 1f, elapsed * 6));
                if (AdvancePressed())
                {
                    if (visible == count) { ShopActionAudio.Play(Cue.StoryPage); break; }
                    next = count;
                    elapsed = Mathf.Max(.18f, count * secondsPerCharacter);
                }
                if (next != visible)
                {
                    view.Reveal(next, next == count);
                    if (next < count && next - lastTick >= 4)
                    {
                        ShopActionAudio.Play(Cue.StoryType);
                        lastTick = next;
                    }
                    visible = next;
                }
                yield return null;
            }
            yield return null;
        }
        for (float t = 1; t > 0 && !skip; t -= Time.unscaledDeltaTime * 6)
        {
            view.SetDialogue(t);
            yield return null;
        }
        view.SetDialogue(0);
    }

    private bool AdvancePressed()
    {
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        if (!advanceArmed)
        {
            if (!(mouse?.leftButton.isPressed ?? false) && !(keyboard?.spaceKey.isPressed ?? false)) advanceArmed = true;
            return false;
        }
        return (keyboard?.spaceKey.wasPressedThisFrame ?? false) ||
            (mouse != null && mouse.leftButton.wasPressedThisFrame && !view.OverSkip(mouse.position.ReadValue()));
    }

    private IEnumerator Pause(float duration)
    {
        for (float t = 0; t < duration && !skip; t += Time.unscaledDeltaTime) yield return null;
    }

    private IEnumerator Card(StoryText heading, StoryText title, string subtitle, Cue cue = Cue.StoryChapter)
    {
        if (skip) yield break;
        view.SetCard(heading.Value, title.Value, subtitle);
        ShopActionAudio.Play(cue);
        for (float t = 0; t < 2.55f && !skip; t += Time.unscaledDeltaTime)
        {
            float alpha = Mathf.SmoothStep(0, 1, Mathf.Min(t / .52f, (2.55f - t) / .57f));
            view.SetChapter(alpha);
            view.SetDim(alpha * .64f);
            yield return null;
        }
        view.SetChapter(0);
        view.SetDim(0);
    }

    private void SetStep(Step next)
    {
        if (next <= step) return;
        step = next;
        questChanged = true;
        if (next != Step.Outside && next != Step.FirstSale && next != Step.Complete)
            ShopActionAudio.Play(Cue.StoryQuest);
    }

    private void Update()
    {
        if (view == null) return;
        bool streetModal = StreetDirector.Current && StreetDirector.Current.Modal;
        if (ChapterTwo.Progress != ChapterTwo.Step.Inactive && Time.unscaledTime - lastCheckpoint >= 15f)
        {
            lastCheckpoint = Time.unscaledTime;
            ChapterSave.Write();
        }
        bool chapterTwoQuest = step == Step.Complete && ChapterTwo.Progress >= ChapterTwo.Step.Renovate &&
            ChapterTwo.Progress < ChapterTwo.Step.Complete && (shop || brewing);
        bool fairQuest = step == Step.Complete && WinterFairStory.Active && (shop || brewing || StreetDirector.Current);
        bool showQuest = !modal && !RecipeJournal.IsOpen && !StreetPassage.Busy && !streetModal && !ChapterTwo.PanelOpen &&
            (fairQuest || chapterTwoQuest || step >= Step.Outside && step <= Step.Serve);
        if (lastFairStep != WinterFairStory.Progress)
        {
            lastFairStep = WinterFairStory.Progress;
            questChanged = true;
        }
        if (lastChapterTwoStep != ChapterTwo.Progress)
        {
            lastChapterTwoStep = ChapterTwo.Progress;
            questChanged = true;
        }
        if (step == Step.Serve && !HasReadyOrder())
        {
            step = Step.Brew;
            questChanged = true;
        }
        showQuest &= SceneManager.GetActiveScene().name != "BrewingStation";
        string objective = !showQuest ? "" : fairQuest ? WinterFairStory.Objective.Value :
            chapterTwoQuest ? ChapterTwo.Objective : Objectives[(int)step].Value;
        string hint = !showQuest ? "" : fairQuest ? FairHint() : chapterTwoQuest ? ChapterTwo.Hint : Hint();
        if (showQuest && shop && step == Step.Return && MarketingSession.Waiting > 0)
        {
            objective = new StoryText("A customer is on the way.", "Покупатель уже в пути.").Value;
            hint = "";
        }
        view.SetQuest(showQuest, objective, hint, questChanged);
        if (showQuest) questChanged = false;
        view.Highlight(showQuest ? HighlightTarget() : null);
        UpdateThought();
        if (!InputBlocked && !StreetPassage.Busy && shop && sceneCamera) HandleShopClick();
    }

    private string FairHint()
    {
        if (!WinterFairStory.TakingOrders) return "";
        var visit = CustomerHistory.Active;
        if (visit == null)
        {
            if (MarketingSession.AdVisit)
                return new StoryText("A customer is on the way.", "Покупатель уже в пути.").Value;
            if (CustomerHistory.HasScheduledVisit)
                return new StoryText("The next customer is on the way.", "Следующий покупатель уже в пути.").Value;
            return new StoryText("Check the ingredients in the handbook.", "Проверьте запасы ингредиентов в справочнике.").Value;
        }
        if (!visit.FairOrder)
            return new StoryText("Finish the current visit to take the story order.", "Завершите текущий визит, чтобы принять сюжетный заказ.").Value;
        if (brewing && brewing.ingredient && brewing.ingredientManager)
            return BrewingHint(brewing);
        return new StoryText("Deliver a ready potion without side effects.", "Выдайте готовое зелье без побочных эффектов.").Value;
    }

    private string Hint()
    {
        if (step == Step.Brew && brewing && brewing.ingredient && brewing.ingredientManager)
            return BrewingHint(brewing);
        if (step == Step.Brew && CustomerHistory.Active?.OrderBottle() is { } bottle)
        {
            int seconds = Mathf.CeilToInt((float)PotionInventory.Instance.GetRemainingTime(bottle));
            return new StoryText($"Infusing on the shelf · {seconds}s", $"Настаивается на полке · {seconds} с").Value;
        }
        if ((step == Step.Advertise || step == Step.Attract) && shop)
            return new StoryText("Go back outside to advertise.", "Выйдите на улицу, чтобы дать рекламу.").Value;
        return step switch
        {
            Step.Outside => new StoryText("Go outside and advertise your shop.", "Выйдите на улицу и дайте рекламу лавки.").Value,
            Step.Advertise or Step.Attract => new StoryText("Post a notice or send a pigeon.",
                "Повесьте объявление или отправьте голубя.").Value,
            Step.Return => new StoryText("Use the door to your potion shop.", "Войдите через дверь лавки зелий.").Value,
            Step.Talk => new StoryText("Click the customer at the counter.", "Нажмите на покупателя у прилавка.").Value,
            Step.Brew => new StoryText("Open the brewing station.", "Перейдите к столу зельевара.").Value,
            Step.Serve when brewing => new StoryText("Return to the shop to serve the finished potion.", "Вернитесь в лавку, чтобы отдать готовое зелье.").Value,
            Step.Serve => new StoryText("Drag the finished potion from the cabinet to the customer.", "Перетащите готовое зелье из шкафа к покупателю.").Value,
            _ => ""
        };
    }

    internal static string BrewingHint(SceneNavigation brewing)
    {
        var tool = brewing.ingredient;
        var manager = brewing.ingredientManager;
        if (tool.IsCorkPlaced) return new StoryText("Return to the shop to store the bottle.", "Вернитесь в лавку, чтобы убрать флакон в шкаф.").Value;
        if (tool.IsBottleFilled) return new StoryText("Seal the bottle with the cork.", "Закройте флакон пробкой.").Value;
        if (tool.grindIngredient && tool.grindIngredient.IsPotionReady)
            return new StoryText("Click and hold on the bottle to fill it.", "Нажмите на флакон и удерживайте, чтобы наполнить его.").Value;
        if (manager.IsReadyToStir()) return new StoryText("Stir the potion with the spoon.", "Размешайте зелье ложкой.").Value;
        if (manager.IsOnWorkbench("Herb"))
            return tool.grindIngredient && tool.grindIngredient.IsFinished
                ? new StoryText("Drag the ground herb into the cauldron.", "Перетащите растёртую траву в котёл.").Value
                : new StoryText("Grind the herb in the mortar.", "Разотрите траву в ступке.").Value;
        if (manager.IsOnWorkbench("RedBerry"))
            return new StoryText("Prepare the red berry and add its juice to the cauldron.", "Раздавите красную ягоду и добавьте её сок в котёл.").Value;
        foreach (var id in manager.SelectedIngredients)
        {
            if (!manager.IsOnWorkbench(id)) continue;
            var data = AlchemyCatalog.Find(id);
            if (!data) continue;
            var item = GameObject.Find(id);
            if (item && (item.TryGetComponent<MushroomTear>(out var mushroom) && mushroom.IsTorn ||
                item.TryGetComponent<IngredientSelector>(out var selector) && selector.IsGround))
                return new StoryText("Drag the prepared ingredient into the cauldron.", "Перенесите подготовленный ингредиент в котёл.").Value;
            return data.category switch
            {
                IngredientKind.Root => new StoryText("Slice along the guides, then drag a piece to the cauldron.", "Разрежьте корень по линиям и перетащите кусочек в котёл.").Value,
                IngredientKind.Mushroom => new StoryText("Click the mushroom to tear it, then drag a piece to the cauldron.", "Нажимайте на гриб, чтобы разорвать его, затем перетащите часть в котёл.").Value,
                IngredientKind.Flower => new StoryText("Pull off the petals, then drag them into the cauldron.", "Оторвите лепестки и перетащите их в котёл.").Value,
                IngredientKind.Herb => new StoryText("Grind the herb in the mortar and transfer it to the cauldron.", "Разотрите траву в ступке и перенесите в котёл.").Value,
                _ => new StoryText("Press the berry repeatedly, then move its pulp to the cauldron.", "Несколько раз нажмите на ягоду, затем перенесите мякоть в котёл.").Value
            };
        }
        if (CustomerHistory.Active?.GreenhouseOrder == true)
        {
            if (!manager.WasAdded("RedBerry") && ChapterTwo.Stock("RedBerry").fresh == 0)
                return new StoryText("Harvest a crimson berry in the greenhouse first.", "Сначала соберите багровую ягоду в оранжерее.").Value;
            if (!manager.WasAdded("Herb") && !ChapterTwo.CanUse("Herb", 1))
                return new StoryText("Pick up Swiftleaf in the greenhouse.", "Пополните запас скоролиста в оранжерее.").Value;
            return ChapterTwo.Hint;
        }
        var recipe = manager.OrderRecipe;
        if (recipe.first && recipe.second)
        {
            var next = manager.CauldronIngredientCount == 0 ? recipe.first : recipe.second;
            if (!AlchemySession.Available(next))
                return new StoryText($"Check supplies for {next.DisplayName} in the handbook.",
                    $"Проверьте поставки ингредиента «{next.DisplayName}» в справочнике.").Value;
            if (!manager.HasSupply(next))
                return new StoryText($"Restock {next.DisplayName} in the greenhouse.", $"Нужен ингредиент «{next.DisplayName}». Загляните в оранжерею.").Value;
            return new StoryText($"Take {next.DisplayName}.", $"Возьмите ингредиент «{next.DisplayName}».").Value;
        }
        return new StoryText("Pick two ingredients. Use the mortar or cutting board to prepare each.", "Выберите два ингредиента. Обработайте их в ступке или на доске.").Value;
    }

    private Vector2? HighlightTarget()
    {
        if (!sceneCamera) return null;
        if (shop)
        {
            if (step == Step.Talk && shop.customerSprite)
                return sceneCamera.WorldToScreenPoint(shop.customerSprite.bounds.center);
            if (step == Step.Brew && !HasStoredOrder() && shop.brewButton)
                return RectTransformUtility.WorldToScreenPoint(null, shop.brewButton.transform.position);
        }
        return null;
    }

    private void HandleShopClick()
    {
        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame ||
            (EventSystem.current && EventSystem.current.IsPointerOverGameObject())) return;
        Vector2 point = sceneCamera.ScreenToWorldPoint(mouse.position.ReadValue());
        if (shop.ContainsCustomer(point))
        {
            if (step == Step.Talk)
            {
                BeginModal();
                StartCoroutine(MeetCustomer());
            }
            return;
        }
        if (shopDoor && StreetDirector.Contains(shopDoor.door, point)) return;
        if (wall && WallpaperShop.EquippedWallpaper == WallpaperShop.StartingWallpaper &&
            Vector2.Distance(point, (Vector2)WallPoint(sceneCamera.transform.position)) < 1.4f)
            Once(Moment.Wall, ChapterOne.OldWall);
        if (window && !WindowFrameUpgrade.PlasticEquipped && !WinterFurnishings.IsEquipped(WinterFurnishings.Frames) && Hit(window, point))
            Once(Moment.Window, ChapterOne.OldWindow);
        if (SceneNavigation.Coins == 0 && counter && Hit(counter, point))
            Once(Moment.Till, ChapterOne.EmptyTill);
        if (cabinet && PotionInventory.Instance && PotionInventory.Instance.potions.Count == 0 && Hit(cabinet, point))
            Once(Moment.Shelf, ChapterOne.EmptyShelf);
    }

    private static bool Hit(Component target, Vector2 point)
    {
        var renderer = target.GetComponentInChildren<SpriteRenderer>();
        return renderer && StreetDirector.Contains(renderer, point);
    }

    private IEnumerator MeetCustomer()
    {
        var lines = ChapterOne.FirstOrder;
        if (CustomerHistory.Active != null)
            foreach (var line in lines) CustomerHistory.Active.Dialogue.Add(line.Text);
        yield return Dialogue(lines);
        SetStep(HasReadyOrder() ? Step.Serve : Step.Brew);
        if (shop) shop.RefreshShop();
        EndModal();
    }

    internal static void OpeningCustomerLeft()
    {
        if (!IsStoryCustomer) return;
        instance.step = Step.Attract;
        instance.questChanged = true;
    }

    private bool HasStoredOrder() => CustomerHistory.Active?.OrderBottle() != null;

    private bool HasReadyOrder() => PotionInventory.Instance &&
        PotionInventory.Instance.IsReady(CustomerHistory.Active?.OrderBottle());

    internal static void PotionReady()
    {
        if (instance && instance.step == Step.Brew && instance.HasReadyOrder()) instance.SetStep(Step.Serve);
    }

    internal static void IngredientProcessed()
    {
        if (instance && instance.step == Step.Brew)
            instance.Once(Moment.Processed, new StoryText("That looks professional enough.", "Выглядит вполне профессионально."));
    }

    internal static void PotionBrewed(AlchemyBatch batch)
    {
        if (instance && instance.step == Step.Brew && batch != null && !batch.Known && !batch.NamedByGuide)
            instance.Once(Moment.Unknown, new StoryText("My first time brewing this one.", "Впервые варю такое зелье."));
    }

    internal static void PosterStarted()
    {
        if (ShowStrategy) instance.Once(Moment.Poster, ChapterOne.PosterStart);
    }

    internal static void PigeonCaught()
    {
        if (instance && MarketingSession.Flights == 0) instance.Once(Moment.Catch, ChapterOne.PigeonCaught);
    }

    internal static void PigeonLaunched()
    {
        if (!instance) return;
        instance.Once(Moment.Launch, ChapterOne.PigeonLaunch);
        if (ShowStrategy) instance.SetStep(Step.Attract);
    }

    internal static void CampaignResult(MarketingSource source, int customers, DeliveryOutcome? outcome = null)
    {
        if (!instance) return;
        if (source == MarketingSource.NormalMarketing)
            instance.Once(Moment.Posted, ChapterOne.PosterSuccess);
        else if (customers > 0 && outcome != DeliveryOutcome.Complaint)
            instance.Once(Moment.Delivered, ChapterOne.PigeonSuccess);
        if (!ShowStrategy) return;
        if (customers > 0)
        {
            instance.SetStep(Step.Return);
            instance.thoughts.Enqueue(ChapterOne.Return);
        }
        else
            instance.SetStep(Step.Attract);
    }

    internal static bool StartFirstSale(Action afterSale, ChapterOne.Line[] report, StoryText? discovery)
    {
        if (!instance || (instance.step != Step.Brew && instance.step != Step.Serve)) return false;
        instance.SetStep(Step.FirstSale);
        instance.BeginModal();
        instance.StartCoroutine(instance.FinishChapter(afterSale, report, discovery));
        return true;
    }

    internal static bool ShowCustomerDialogue(ChapterOne.Line[] lines, Action after, StoryText? discovery = null, bool sale = false)
    {
        if (!instance || instance.modal) return false;
        instance.BeginModal();
        instance.StartCoroutine(instance.CustomerDialogue(lines, after, discovery, sale));
        return true;
    }

    private IEnumerator CustomerDialogue(ChapterOne.Line[] lines, Action after, StoryText? discovery, bool sale)
    {
        if (sale) yield return Pause(.64f);
        yield return Dialogue(lines);
        if (discovery.HasValue) thoughts.Enqueue(discovery.Value);
        EndModal();
        after();
    }

    private IEnumerator FinishChapter(Action afterSale, ChapterOne.Line[] report, StoryText? discovery)
    {
        yield return Pause(.64f);
        yield return Dialogue(ChapterOne.Sale);
        yield return Pause(.55f);
        yield return Dialogue(report);
        yield return Dialogue(new[]
        {
            new ChapterOne.Line(ChapterOne.Speaker.Customer, "I'll come back and tell you how it worked.",
                "Я ещё зайду и расскажу, как подействовало.")
        });
        yield return Card(new StoryText("CHAPTER COMPLETE", "ГЛАВА ПРОЙДЕНА"), ChapterOne.Title, "", Cue.StoryComplete);
        yield return Card(new StoryText("CHAPTER 2", "ГЛАВА 2"), ChapterOne.NextTitle, "");
        SetStep(Step.Complete);
        ChapterTwo.Begin(CustomerHistory.Active?.Portrait ?? SceneNavigation.CurrentCustomer, AlchemySession.UpgradeCount > 0);
        ChapterSave.Write();
        if (discovery.HasValue) thoughts.Enqueue(discovery.Value);
        afterSale();
        while (shop && shop.SaleInProgress) yield return null;
        yield return Dialogue(ChapterOne.EmptyAfterSale);
        EndModal();
    }

    private IEnumerator WelcomeVisitor()
    {
        BeginModal();
        shop.ActivateStoryCustomer();
        bool gift = MarketingSession.CurrentSource == MarketingSource.PigeonGift;
        var lines = gift && step == Step.Talk
            ? new[] { ChapterOne.PigeonGreeting, ChapterOne.AdvertisementWorked, ChapterOne.Gingerbread }
            : gift ? new[] { ChapterOne.PigeonGreeting, ChapterOne.Gingerbread } :
            new[] { MarketingSession.CurrentSource == MarketingSource.NormalMarketing
                ? ChapterOne.BoardGreeting : ChapterOne.PigeonGreeting };
        var visit = CustomerHistory.Active;
        if (visit != null)
            for (int i = 0; i < lines.Length; i++) visit.Dialogue.Insert(i, lines[i].Text);
        yield return Dialogue(lines);
        if (gift) yield return shop.Plate.Receive();
        MarketingSession.FinishGreeting();
        shop.Plate.Refresh();
        if (gift && MarketingSession.Flights == 1) yield return Dialogue(new[] { ChapterOne.CookieTip });
        shop.RefreshShop();
        EndModal();
    }

    private IEnumerator PigeonComplaint()
    {
        shop.ShowPigeonResident();
        BeginModal();
        string resident = new StoryText("Resident", "Жилец").Value;
        if (MarketingSession.ComplaintReply < 0)
        {
            yield return Dialogue(new[] { ChapterOne.PigeonResident }, resident);
            skip = false;
            view.ShowLine(ChapterOne.PigeonResident, resident);
            view.Reveal(int.MaxValue, false);
            view.SetDialogue(1);
            shop.Plate.AnsweringComplaint = true;
            view.ShowPigeonReplies(choice =>
            {
                if (shop.Plate.Busy || MarketingSession.ComplaintReply >= 0) return;
                if (choice == 2) shop.Plate.OfferToResident();
                else
                {
                    int before = SceneNavigation.Reputation;
                    if (MarketingSession.ResolveComplaint(choice) && choice == 1)
                        shop.Plate.ShowReputationLoss(before - SceneNavigation.Reputation);
                }
            });
            while (MarketingSession.ComplaintReply < 0) yield return null;
            shop.HideComplaintAnger();
            shop.Plate.AnsweringComplaint = false;
            view.HidePigeonReplies();
            shop.RefreshShop();
        }
        int reply = MarketingSession.ComplaintReply;
        yield return Dialogue(new[] { ChapterOne.PigeonReplies[reply] }, resident);
        if (reply == 2)
            yield return Dialogue(new[] { new ChapterOne.Line(ChapterOne.Speaker.Customer,
                "All right. We can call it even.", "Ладно. Будем считать, что мы в расчёте.") }, resident);
        MarketingSession.NextCustomer();
        shop.ActivateStoryCustomer();
        ChapterSave.Write();
        EndModal();
    }

    internal static bool FinishChapterTwo(ChapterOne.Line[] report, Action afterSale, StoryText? discovery)
    {
        if (!instance || instance.modal) return false;
        instance.BeginModal();
        instance.StartCoroutine(instance.ChapterTwoFinale(report, afterSale, discovery));
        return true;
    }

    private IEnumerator ChapterTwoFinale(ChapterOne.Line[] report, Action afterSale, StoryText? discovery)
    {
        yield return Dialogue(report);
        yield return Dialogue(new[]
        {
            new ChapterOne.Line(ChapterOne.Speaker.Customer, new StoryText(
                "Those berries taste fresh. Did you grow them yourself?", "Какие свежие ягоды. Вы сами их вырастили?")),
            new ChapterOne.Line(ChapterOne.Speaker.Player, new StoryText(
                "I did. I'm the grower, the brewer, and the accountant. No staffing problems so far.",
                "Да. Я теперь и садовник, и зельевар, и бухгалтер. С кадрами пока проблем нет.")),
            new ChapterOne.Line(ChapterOne.Speaker.Customer, "The winter fair is looking for a potion maker. I'll mention your shop at the bakery.",
                "К зимней ярмарке ищут зельевара. Расскажу о вашей лавке в пекарне.")
        });
        yield return Card(new StoryText("CHAPTER COMPLETE", "ГЛАВА ПРОЙДЕНА"), ChapterOne.NextTitle, "", Cue.StoryComplete);
        yield return Card(new StoryText("CHAPTER 3", "ГЛАВА 3"), WinterFairStory.ThirdTitle, "");
        if (discovery.HasValue) thoughts.Enqueue(discovery.Value);
        EndModal();
        afterSale();
    }

    internal static bool FinishFairSale(WinterFairStory.Step delivered, ChapterOne.Line[] report, Action afterSale, StoryText? discovery)
    {
        if (delivered != WinterFairStory.Step.Fox && delivered != WinterFairStory.Step.Musician) return false;
        if (!instance || instance.modal) return false;
        instance.BeginModal();
        instance.StartCoroutine(instance.FairSale(delivered, report, afterSale, discovery));
        return true;
    }

    private IEnumerator FairSale(WinterFairStory.Step delivered, ChapterOne.Line[] report, Action afterSale, StoryText? discovery)
    {
        yield return Dialogue(report);
        if (delivered == WinterFairStory.Step.Fox)
        {
            yield return Dialogue(WinterFairStory.Invitation);
            yield return Card(new StoryText("CHAPTER 4", "ГЛАВА 4"), WinterFairStory.FourthTitle, "");
        }
        else
        {
            yield return Dialogue(new[]
            {
                new ChapterOne.Line(ChapterOne.Speaker.Customer, "That's the last bottle. See you at the fair tomorrow!",
                    "Это последний флакон. До завтра на ярмарке!")
            });
            yield return Card(new StoryText("CHAPTER 5", "ГЛАВА 5"), WinterFairStory.FifthTitle,
                new StoryText("The next morning", "На следующее утро").Value);
        }
        if (discovery.HasValue) thoughts.Enqueue(discovery.Value);
        EndModal();
        afterSale();
    }

    internal static void Purchase(int balance, bool upgrade)
    {
        if (!instance) return;
        if (upgrade) instance.Once(Moment.Upgrade, ChapterOne.Upgrade);
        if (balance == 0) instance.Once(Moment.Broke, ChapterOne.Broke);
    }

    internal static void CustomerComplaint()
    {
        if (instance) instance.Once(Moment.Complaint, ChapterOne.Complaint);
    }

    private void Once(Moment moment, params StoryText[] lines)
    {
        if (!seen.Add(moment)) return;
        foreach (var line in lines) thoughts.Enqueue(line);
    }

    private void UpdateThought()
    {
        if (modal || ChapterTwo.PanelOpen || StreetPassage.Busy || RecipeJournal.IsOpen ||
            (!shop && !brewing && !StreetDirector.Current) ||
            (StreetDirector.Current && StreetDirector.Current.pigeons.ChoosingHouse))
        {
            view.SetThought("", 0);
            return;
        }
        float now = Time.unscaledTime;
        if (currentThought == null || now >= thoughtStarted + 2.5f)
        {
            currentThought = thoughts.Count > 0 ? thoughts.Dequeue().Value : null;
            thoughtStarted = now;
        }
        float age = now - thoughtStarted;
        float alpha = Mathf.Clamp01(Mathf.Min(age * 5, (2.5f - age) * 4));
        view.SetThought(currentThought ?? "", currentThought == null ? 0 : alpha, brewing != null);
    }
}
