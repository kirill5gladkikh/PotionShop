using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class NarrativeView
{
    private static readonly Color Gold = new Color32(214, 170, 96, 255);
    private static readonly Color Cream = new Color32(255, 236, 200, 255);
    private static readonly Color Ink = new Color32(26, 39, 33, 240);
    private readonly TMP_FontAsset font;
    private readonly RectTransform root;
    private readonly Image curtain;
    private readonly Image marker;
    private readonly RectTransform skip;
    private readonly RectTransform dialoguePanel;
    private readonly RectTransform questPanel, questToggle;
    private Sprite questToggleSprite; private Image.Type questToggleType; private Color questToggleColor;
    private readonly RectTransform questDetails;
    private readonly CanvasGroup quest;
    private readonly CanvasGroup dialogue;
    private readonly CanvasGroup chapter;
    private readonly CanvasGroup thought;
    private readonly Image storyCloud;
    private readonly Sprite cloudArt = Resources.Load<Sprite>("ShopUpgrades/Thought");
    private static readonly Color ThoughtInk = new Color32(74, 43, 43, 255);
    private bool openingScene;
    private readonly TMP_Text questHeader, objective, hint, fold, speaker, dialogueLine, continueLabel, chapterLabel, title, aside, thoughtLine;
    private const float QuestWidth = 346f;
    private const float TextWidth = QuestWidth - 40f;
    private float expandedHeight;
    private bool collapsed;
    private float questChanged;
    private RectTransform pigeonReplies;

    internal NarrativeView(GameObject owner, TMP_FontAsset font, Action onSkip)
    {
        this.font = font;
        root = (RectTransform)owner.transform;
        var canvas = owner.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 55;
        var scaler = owner.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        marker = ShopUi.Image(root, "Objective highlight", new Vector2(145, 105), Vector2.zero, Gold, MarketingCanvas.Glow);
        marker.gameObject.SetActive(false);

        questPanel = Plate(root, "Current objective", new Vector2(QuestWidth, 120));
        Dock(questPanel, Vector2.zero, new Vector2(22, 25));
        quest = questPanel.gameObject.AddComponent<CanvasGroup>();
        questHeader = Label(questPanel, new StoryText("To do", "Задание").Value, 242, 29, 0, 0, 20);
        questHeader.color = Gold;
        questHeader.alignment = TextAlignmentOptions.MidlineLeft;
        Dock(questHeader.rectTransform, new Vector2(0, 1), new Vector2(20, -10));
        questDetails = ShopUi.Rect(questPanel, "Objective details", new Vector2(TextWidth, 0), Vector2.zero);
        Dock(questDetails, new Vector2(0, 1), new Vector2(20, -42));
        objective = Label(questDetails, "", TextWidth, 32, 0, 0, 22);
        hint = Label(questDetails, "", TextWidth, 28, 0, 0, 17);
        foreach (var line in new[] { objective, hint })
        {
            line.alignment = TextAlignmentOptions.TopLeft;
            line.enableAutoSizing = false;
            line.textWrappingMode = TextWrappingModes.Normal;
            Dock(line.rectTransform, new Vector2(0, 1), Vector2.zero);
        }
        var toggle = Button(questPanel, "−", new Vector2(33, 28), Vector2.zero, ToggleQuest);
        Dock(toggle, Vector2.one, new Vector2(-13, -11));
        fold = toggle.GetComponentInChildren<TMP_Text>();
        questToggle = toggle;
        var toggleImage = toggle.GetComponent<Image>(); questToggleSprite = toggleImage.sprite; questToggleType = toggleImage.type; questToggleColor = toggleImage.color;
        ToggleQuest();

        var thoughtPanel = Cloud(root, "Passing thought", new Vector2(342, 144)).rectTransform;
        thought = thoughtPanel.gameObject.AddComponent<CanvasGroup>();
        thought.blocksRaycasts = false;
        thoughtLine = Label(thoughtPanel, "", 262, 72, 0, 10, 22);
        thoughtLine.color = ThoughtInk;
        thoughtLine.fontStyle = FontStyles.Italic;

        curtain = ShopUi.Image(root, "Story input and fade", Vector2.zero, Vector2.zero, Color.clear);
        curtain.rectTransform.anchorMin = Vector2.zero;
        curtain.rectTransform.anchorMax = Vector2.one;
        curtain.raycastTarget = true;

        dialoguePanel = Plate(root, "Story dialogue", new Vector2(790, 132));
        SetOpening(false);
        dialogue = dialoguePanel.gameObject.AddComponent<CanvasGroup>();
        storyCloud = Cloud(dialoguePanel, "Inner voice", new Vector2(620, 204));
        storyCloud.enabled = false;
        speaker = Label(dialoguePanel, "", 720, 28, 0, 43, 23);
        speaker.color = Gold;
        dialogueLine = Label(dialoguePanel, "", 720, 65, 0, -1, 33);
        continueLabel = Label(dialoguePanel, new StoryText("Click to continue  ›", "Нажмите, чтобы продолжить  ›").Value, 720, 20, 0, -49, 17);
        continueLabel.color = Gold;

        var card = Plate(root, "Chapter title", new Vector2(820, 249));
        chapter = card.gameObject.AddComponent<CanvasGroup>();
        chapterLabel = Label(card, "", 742, 42, 0, 73, 30);
        chapterLabel.color = Gold;
        title = Label(card, "", 772, 83, 0, 4, 63);
        title.fontStyle = FontStyles.Bold;
        aside = Label(card, "", 730, 46, 0, -63, 30);
        aside.fontStyle = FontStyles.Italic;

        
        skip = Button(root, new StoryText("Skip", "Пропустить").Value, new Vector2(145, 42), Vector2.zero, onSkip);
        Dock(skip, Vector2.one, new Vector2(-24, -22));
        SetModal(false);
        SetThought("", 0);
        SetQuest(false, "", "", false);
    }

    private static void Dock(RectTransform rect, Vector2 anchor, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
    }

    private Image Cloud(Transform parent, string name, Vector2 size)
    {
        Image cloud = ShopUi.Image(parent, name, size, Vector2.zero, Color.white, cloudArt);
        cloud.preserveAspect = false;
        cloud.type = Image.Type.Sliced;
        cloud.pixelsPerUnitMultiplier = cloudArt.rect.height / size.y;
        return cloud;
    }

    private static RectTransform Plate(Transform parent, string name, Vector2 size)
    {
        var panel = GardenUI.Pic(parent, GardenUI.Rules.wood, 0, 0, size.x, size.y);
        panel.name = name;
        return panel.rectTransform;
    }

    private TMP_Text Label(Transform parent, string text, float width, float height, float x, float y, float size)
    {
        TMP_Text label = ShopUi.Text(parent, text, new Vector2(width, height), new Vector2(x, y), size, Cream);
        if (font != null)
            label.font = font;
        label.richText = false;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .68f;
        label.fontSizeMax = size;
        return label;
    }

    private RectTransform Button(Transform parent, string caption, Vector2 size, Vector2 position, Action action)
    {
        var rect = Plate(parent, caption, size);
        rect.anchoredPosition = position;
        var image = rect.GetComponent<Image>();
        image.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        Label(rect, caption, size.x - 6, size.y - 3, 0, 0, 23);
        return rect;
    }

    internal void SetModal(bool open)
    {
        curtain.gameObject.SetActive(open);
        skip.gameObject.SetActive(open);
        SetDialogue(0);
        SetChapter(0);
        SetDim(0);
    }

    internal void ShowPigeonReplies(Action<int> choose)
    {
        skip.gameObject.SetActive(false);
        // Leave the independent counter canvas reachable for a drag during the dispute.
        curtain.raycastTarget = false;
        pigeonReplies = ShopUi.Rect(root, "Pigeon resident replies", new Vector2(840, 58), Vector2.zero);
        Dock(pigeonReplies, new Vector2(.5f, 0), new Vector2(0, 178));
        var pay = Button(pigeonReplies, new StoryText("Pay 10 for cleaning", "Уборка за 10 монет").Value,
            new Vector2(225, 52), new Vector2(-302, 0), () => choose(0));
        pay.GetComponent<Button>().interactable = SceneNavigation.Coins >= 10;
        Button(pigeonReplies, new StoryText("Shoo the freeloader", "Прогнать халявщика").Value,
            new Vector2(214, 52), new Vector2(-71, 0), () => choose(1));
        int cookies = MarketingSession.Gingerbread;
        if (cookies > 0)
            Button(pigeonReplies, new StoryText($"Offer a cookie ({cookies})", $"Подарить печенье ({cookies})").Value,
                new Vector2(252, 52), new Vector2(303, 0), () => choose(2));
    }

    internal void HidePigeonReplies()
    {
        if (pigeonReplies)
        {
            pigeonReplies.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(pigeonReplies.gameObject);
        }
        curtain.raycastTarget = true;
        skip.gameObject.SetActive(true);
    }

    internal bool OverSkip(Vector2 pointer) => RectTransformUtility.RectangleContainsScreenPoint(skip, pointer);

    internal void SetOpening(bool opening)
    {
        openingScene = opening;
        Dock(dialoguePanel, opening ? Vector2.one * .5f : new Vector2(.5f, 0),
            opening ? Vector2.zero : new Vector2(0, 35));
        dialoguePanel.GetComponent<Image>().enabled = !opening;
    }

    internal void SetDim(float alpha)
    {
        curtain.color = new Color(.01f, .016f, .014f, alpha);
    }

    internal int ShowLine(ChapterOne.Line line, string customerName)
    {
        speaker.text = line.Speaker switch
        {
            ChapterOne.Speaker.Customer => customerName,
            ChapterOne.Speaker.Player => new StoryText("Player", "Вы").Value,
            _ => ""
        };
        bool inner = line.Speaker == ChapterOne.Speaker.Thought && !openingScene;
        if (!openingScene)
        {
            // The street stage stays centered when the screen is taller than 16:9.
            dialoguePanel.anchorMin = dialoguePanel.anchorMax = new Vector2(.5f, StreetDirector.Current ? .5f : 0);
            dialoguePanel.anchoredPosition = new Vector2(0, StreetDirector.Current ? -248 : 35);
        }
        dialoguePanel.GetComponent<Image>().enabled = !inner && !openingScene;
        storyCloud.enabled = inner;
        dialogueLine.color = inner ? ThoughtInk : Cream;
        dialogueLine.rectTransform.sizeDelta = inner ? new Vector2(478, 100) : new Vector2(720, 65);
        dialogueLine.rectTransform.anchoredPosition = Vector2.up * (inner ? 20 : -1);
        dialogueLine.fontSizeMax = inner ? 28 : 33;
        dialogueLine.fontSizeMin = inner ? 22 : 33 * .68f;
        continueLabel.color = inner ? ThoughtInk : Gold;
        continueLabel.rectTransform.anchoredPosition = Vector2.down * (inner ? 44 : 49);
        dialogueLine.fontStyle = line.Speaker == ChapterOne.Speaker.Thought ? FontStyles.Italic : FontStyles.Normal;
        dialogueLine.text = line.Text.Value;
        dialogueLine.maxVisibleCharacters = int.MaxValue;
        dialogueLine.ForceMeshUpdate(true);
        int count = dialogueLine.textInfo.characterCount;
        Reveal(0, false);
        return count;
    }

    internal void Reveal(int count, bool finished)
    {
        dialogueLine.maxVisibleCharacters = count;
        continueLabel.enabled = finished;
    }

    internal void SetDialogue(float alpha)
    {
        dialogue.gameObject.SetActive(alpha > 0);
        dialogue.alpha = alpha;
    }

    internal void SetCard(string heading, string name, string subtitle)
    {
        chapterLabel.text = heading;
        title.text = name;
        aside.text = subtitle;
    }

    internal void SetChapter(float alpha)
    {
        chapter.alpha = alpha;
        chapter.gameObject.SetActive(alpha > 0);
        ((RectTransform)chapter.transform).anchoredPosition = new Vector2(0, (1 - alpha) * -13);
    }

    internal void SetThought(string line, float alpha, bool brewing = false)
    {
        if (alpha > 0)
        {
            var panel = (RectTransform)thought.transform;
            var street = StreetDirector.Current;
            bool preparing = street && street.pigeons.PreparingFlyer;
            var size = brewing ? new Vector2(358, 146) :
                preparing ? new Vector2(282, 200) : new Vector2(342, 144);
            if (panel.sizeDelta != size)
            {
                panel.sizeDelta = size;
                panel.GetComponent<Image>().pixelsPerUnitMultiplier = cloudArt.rect.height / size.y;
                thoughtLine.rectTransform.sizeDelta = brewing ? new Vector2(282, 82) :
                    preparing ? new Vector2(218, 110) : new Vector2(262, 72);
                thoughtLine.rectTransform.anchoredPosition = Vector2.up * (preparing ? 15 : 10);
                thoughtLine.fontSizeMax = brewing ? 26 : preparing ? 25 : 22;
                thoughtLine.fontSizeMin = brewing ? 23 : preparing ? 21 : 22 * .68f;
                thoughtLine.fontStyle = brewing ? FontStyles.Normal : FontStyles.Italic;
                thoughtLine.color = brewing ? new Color32(46, 24, 20, 255) : ThoughtInk;
            }

            if (brewing)
            {
                // Match the station canvas so the cloud fits between the handbook and the order.
                float scale = Mathf.Min(root.rect.width / 1600f, root.rect.height / 1000f);
                panel.localScale = Vector3.one * scale;
                Dock(panel, Vector2.up, new Vector2(178, -8) * scale);
            }
            else if (preparing)
            {
                // The street stage uses a 1200 × 675 reference, scaled to 1280 × 720 here.
                panel.localScale = Vector3.one;
                Dock(panel, Vector2.one * .5f, new Vector2(-490, 136));
            }
            else
            {
                panel.localScale = Vector3.one * (street && street.Modal ? .6f : 1f);
                var position = street ? new Vector2(0, -120) : new Vector2(445, -135);
                Dock(panel, new Vector2(.5f, 1f), position);
            }
        }
        thoughtLine.text = line;
        thought.gameObject.SetActive(alpha > 0);
        thought.alpha = alpha;
    }

    internal void SetQuest(bool visible, string task, string instruction, bool changed)
    {
        quest.gameObject.SetActive(visible);
        if (!visible) return;
        if (expandedHeight == 0 || objective.text != task || hint.text != instruction)
        {
            objective.text = task;
            hint.text = instruction;
            // Measure at the same wrap width used by the rendered labels, including localized text.
            float titleHeight = FitLine(objective);
            float hintHeight = FitLine(hint);
            float gap = hintHeight > 0 ? 5f : 0f;
            hint.rectTransform.anchoredPosition = Vector2.down * (titleHeight + gap);
            float contentHeight = titleHeight + gap + hintHeight;
            questDetails.sizeDelta = new Vector2(TextWidth, contentHeight);
            expandedHeight = 42f + contentHeight + 19f;
            SetQuestHeight();
        }
        if (changed) questChanged = Time.unscaledTime;
        float age = Time.unscaledTime - questChanged;
        quest.alpha = Mathf.SmoothStep(.35f, 1f, age * 4f);
        objective.color = Color.Lerp(Gold, Cream, Mathf.Clamp01(age * 2f));
        questPanel.anchoredPosition = new Vector2(22, 25 - (1 - quest.alpha) * 10);
    }

    private static float FitLine(TMP_Text line)
    {
        float height = string.IsNullOrEmpty(line.text) ? 0 :
            Mathf.Ceil(line.GetPreferredValues(line.text, TextWidth, Mathf.Infinity).y) + 2;
        line.rectTransform.sizeDelta = new Vector2(TextWidth, height);
        return height;
    }

    private void SetQuestHeight() =>
questPanel.sizeDelta = new Vector2(collapsed ? 51 : QuestWidth, collapsed ? 51 : expandedHeight);

    private void ToggleQuest()
    {
        collapsed = !collapsed;
        questDetails.gameObject.SetActive(!collapsed);
        questHeader.gameObject.SetActive(!collapsed);
        SetQuestHeight();
        questPanel.GetComponent<Image>().enabled = !collapsed;
        var icon = questToggle.GetComponent<Image>(); icon.sprite = collapsed ? null : questToggleSprite; icon.type = collapsed ? Image.Type.Simple : questToggleType; icon.color = collapsed ? new Color32(55, 32, 23, 255) : questToggleColor; fold.color = collapsed ? Gold : Cream;
        questToggle.sizeDelta = collapsed ? new Vector2(51, 51) : new Vector2(33, 28);
        Dock(questToggle, collapsed ? new Vector2(.5f, .5f) : Vector2.one, collapsed ? Vector2.zero : new Vector2(-13, -11));
        fold.text = collapsed ? "!" : "-";
    }

    internal void Highlight(Vector2? screenPoint)
    {
        marker.gameObject.SetActive(screenPoint.HasValue);
        if (!screenPoint.HasValue) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPoint.Value, null, out var local);
        marker.rectTransform.anchoredPosition = local;
        marker.color = new Color(Gold.r, Gold.g, Gold.b, .29f + .14f * Mathf.Sin(Time.unscaledTime * 3.4f));
    }
}
