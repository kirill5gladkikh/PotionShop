using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static GardenUI;

internal sealed class GreenhousePanel : MonoBehaviour
{
    private SceneNavigation shop;
    private Button open;
    private TMP_Text caption;
    private int ready = -1;
    private Image glow, leaf;
    private RectTransform dock;
    private static readonly Vector2 Home = new(-148, 58);
    private float pulseStart;
    private bool guiding;

    internal void Initialize(SceneNavigation navigation, TMP_FontAsset typeface)
    {
        shop = navigation;
        open = ActionButton(transform, L("Greenhouse", "Оранжерея"), -148, 58, 252, 75, SetOpen);
        open.name = "Open Greenhouse";
        dock = (RectTransform)open.transform;
        dock.anchorMin = dock.anchorMax = new Vector2(1, 0);
        glow = Pic(transform, MarketingCanvas.Glow, Home.x, Home.y, 345, 146);
        glow.name = "Greenhouse quest light";
        glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = dock.anchorMin;
        glow.preserveAspect = false;
        glow.transform.SetSiblingIndex(open.transform.GetSiblingIndex());
        glow.enabled = false;
        leaf = Pic(dock, Resources.Load<Sprite>("Followup/Sprout"), -86, 0, 52, 52);
        leaf.rectTransform.localEulerAngles = new Vector3(0, 0, 10);
        caption = open.GetComponentInChildren<TMP_Text>();
        caption.font = typeface;
        caption.rectTransform.sizeDelta = new Vector2(158, 47);
        caption.rectTransform.anchoredPosition = new Vector2(23, 0);
    }

    private void Update()
    {
        open.interactable = !shop.SaleInProgress && !RecipeJournal.BlocksBrewingInput && !StreetPassage.Busy;
        GuidePlayer(open.interactable && ChapterTwo.Progress == ChapterTwo.Step.Harvest &&
            shop.gameObject.scene == SceneManager.GetActiveScene());
        if (ChapterTwo.PanelOpen) return;
        int count = 0;
        foreach (var pot in ChapterTwo.Garden.pots)
            if (pot.Phase == ChapterTwo.Stage.Ripe) count++;
        if (count == ready) return;
        ready = count;
        caption.text = L("Greenhouse", "Оранжерея") + (ready > 0 ? $" · {ready}" : "");
    }

    private void GuidePlayer(bool active)
    {
        if (!active && !guiding) return;
        if (active && !guiding) pulseStart = Time.unscaledTime;
        guiding = active;
        glow.enabled = active;
        float wave = active ? .5f - .5f * Mathf.Cos((Time.unscaledTime - pulseStart) * 3.8f) : 0;
        float lift = wave * wave;
        dock.anchoredPosition = Home + Vector2.up * (7 * lift);
        dock.localScale = Vector3.one * (1 + .038f * lift);
        leaf.rectTransform.localEulerAngles = new Vector3(0, 0, 10 - 14 * wave);
        glow.rectTransform.anchoredPosition = dock.anchoredPosition;
        glow.color = new Color(1f, .71f, .17f, .72f + .28f * wave);
        open.image.color = active ? Color.Lerp(Color.white, new Color(1.5f, 1.3f, 1.05f), .4f + .6f * wave) : Color.white;
    }

    private void SetOpen()
    {
        if (ChapterTwo.PanelOpen || !open.interactable) return;
        EventSystem.current?.SetSelectedGameObject(null);
        GuidePlayer(false);
        ChapterTwo.PanelOpen = true;
        SceneManager.sceneUnloaded += OnRoomClosed;
        SceneManager.LoadSceneAsync("Greenhouse", LoadSceneMode.Additive);
    }

    private void OnRoomClosed(Scene scene)
    {
        if (scene.name != "Greenhouse") return;
        SceneManager.sceneUnloaded -= OnRoomClosed;
        ChapterTwo.PanelOpen = false;
        if (shop) shop.GreenhouseClosed();
    }

    private void OnDestroy()
    {
        SceneManager.sceneUnloaded -= OnRoomClosed;
        ChapterTwo.PanelOpen = false;
    }
}
