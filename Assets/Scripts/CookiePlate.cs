using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static GardenUI;

internal sealed class CookiePlate : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler,
    IPointerEnterHandler, IPointerExitHandler, ICancelHandler
{
    private static readonly Vector2[] Places = {
        new(0, 11), new(-23, 12), new(23, 12), new(-12, 18), new(12, 18)
    };
    private static readonly float[] Tilts = { -12, 20, -23, 9, -7 };
    private const float BiscuitSize = 42f;
    private readonly Image[] pile = new Image[Places.Length];
    private readonly Image[] stars = new Image[7];
    private SceneNavigation shop;
    private RectTransform canvas, plate, moving, sparkleRoot;
    private TMP_Text count;
    private ShopTooltip.Sign tip;
    private string tipText;
    private Image halo;
    private CustomerPortrait portrait;
    private int? pointer;
    private int heldVisit;
    private bool offering, hovering;
    internal bool AnsweringComplaint { get; set; }
    internal bool Busy => pointer.HasValue || offering;

    // Story dialogue switches off the room HUD. Keep this surface below both
    // canvases, but still visible during the gift reveal and complaint replies.
    internal static CookiePlate Create(SceneNavigation shop)
    {
        var layer = new GameObject("Gifts on the counter", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = layer.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1;
        var scaler = layer.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var area = ShopUi.Image(layer.transform, "Cookie plate", new Vector2(122, 68), new Vector2(95, 0), Color.clear);
        area.rectTransform.anchorMin = area.rectTransform.anchorMax = new Vector2(.5f, .313f);
        area.raycastTarget = true;
        var plate = area.gameObject.AddComponent<CookiePlate>();
        plate.Initialize(shop, (RectTransform)layer.transform);
        return plate;
    }

    private void Initialize(SceneNavigation navigation, RectTransform root)
    {
        shop = navigation;
        portrait = shop.GetComponent<CustomerPortrait>();
        canvas = root;
        plate = (RectTransform)transform;
        var gingerbread = Resources.Load<Sprite>("Followup/Gingerbread");
        var star = MenuArt.Get("Star");
        sparkleRoot = Node(canvas, "Happy customer", 0, 0, 0, 0);
        for (int i = 0; i < stars.Length; i++) stars[i] = Pic(sparkleRoot, star, 0, 0, 17, 17);
        sparkleRoot.gameObject.SetActive(false);

        var shadow = Pic(plate, MarketingCanvas.Glow, -4, -13, 149, 32);
        shadow.preserveAspect = false;
        shadow.color = new Color(.16f, .07f, .035f, .38f);
        var baseShade = Pic(plate, MarketingCanvas.Glow, 0, -17, 90, 15);
        baseShade.preserveAspect = false;
        baseShade.color = new Color(.14f, .04f, .02f, .40f);
        Pic(plate, Resources.Load<Sprite>("Followup/CookiePlate"), 0, 0, 127, 45);
        for (int i = 0; i < pile.Length; i++)
        {
            pile[i] = Pic(plate, gingerbread, Places[i].x, Places[i].y, BiscuitSize, BiscuitSize);
            pile[i].rectTransform.localRotation = Quaternion.Euler(0, 0, Tilts[i]);
        }
        var badge = Pic(plate, Rules.wood, 44, 17, 43, 25);
        count = Label(badge.transform, "", 0, 0, 32, 19, 16, Cream, true);
        tip = new ShopTooltip.Sign(shop.orderText.canvas, "Cookie plate tooltip", 18);

        moving = Node(canvas, "Gingerbread in hand", 0, 0, 1, 1);
        halo = Pic(moving, MarketingCanvas.Glow, 0, 0, 2.15f, 2.15f);
        Pic(moving, gingerbread, 0, 0, 1, 1);
        moving.gameObject.SetActive(false);
        Refresh();
    }

    internal void Place(Camera camera, Vector3 point)
    {
        Vector2 at = camera.WorldToViewportPoint(point);
        plate.anchorMin = plate.anchorMax = at;
        plate.anchoredPosition = Vector2.zero;
        float units = canvas.rect.height / (2f * camera.orthographicSize);
        plate.localScale = Vector3.one * (units * 2.08f / 127f);
    }

    internal void Refresh()
    {
        tipText = null;
        tip.Hide();
        int stock = MarketingSession.Gingerbread;
        int onPlate = stock - (Busy ? 1 : 0);
        for (int i = 0; i < pile.Length; i++) pile[i].enabled = i < onPlate;
        count.transform.parent.gameObject.SetActive(stock > 1);
        count.text = stock.ToString();
    }

    private Vector2 ToCanvas(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out Vector2 point);
        return point;
    }

    private void ShowMoving(Vector2 at, float size, float angle, float light)
    {
        moving.anchoredPosition = at;
        moving.localScale = Vector3.one * size;
        moving.localRotation = Quaternion.Euler(0, 0, angle);
        halo.color = new Color(1f, .69f, .19f, light);
    }

    internal void CancelReceipt() => moving.gameObject.SetActive(false);

    internal IEnumerator Receive()
    {
        int index = Mathf.Min(MarketingSession.Gingerbread, pile.Length - 1);
        Vector2 start = new(79, 32);
        moving.gameObject.SetActive(true);
        ShopActionAudio.Play(ShopActionAudio.Cue.AlchemyDiscovery);
        for (float age = 0; age < 1.85f; age += Time.unscaledDeltaTime)
        {
            float grow = Mathf.Clamp01(age / .29f);
            float flight = Mathf.SmoothStep(0, 1, (age - 1.17f) / .68f);
            float arc = Mathf.Sin(flight * Mathf.PI);
            float size = 174f * (grow + .14f * Mathf.Sin(grow * Mathf.PI));
            Vector2 end = (Vector2)plate.localPosition + Places[index] * plate.localScale.x;
            Vector2 point = Vector2.Lerp(start, end, flight) + new Vector2(55, 28) * arc;
            ShowMoving(point, Mathf.Lerp(size, BiscuitSize, flight),
                Mathf.Lerp(-6, Tilts[index], flight) - 13 * arc, (.88f + .1f * Mathf.Sin(age * 6f)) * (1 - flight));
            yield return null;
        }
        moving.gameObject.SetActive(false);
        ShopActionAudio.Play(ShopActionAudio.Cue.BottleSetDown);
    }

    private bool CanOffer()
    {
        if (MarketingSession.Gingerbread == 0 || !shop.customerSprite.enabled || shop.SaleInProgress ||
            StreetPassage.Busy || StreetFade.ChangingRoom) return false;
        if (AnsweringComplaint) return MarketingSession.ComplaintReply < 0;
        return !shop.Talking && !RecipeJournal.BlocksBrewingInput && shop.HasActiveCustomer && CustomerHistory.Active?.Gifted == false &&
            (!MarketingSession.CurrentSource.HasValue || MarketingSession.Greeted);
    }

    public void OnPointerEnter(PointerEventData e) => hovering = true;
    public void OnPointerExit(PointerEventData e) => hovering = false;

    public void OnPointerDown(PointerEventData e)
    {
        if (moving.gameObject.activeSelf || Busy || e.button != PointerEventData.InputButton.Left || !CanOffer()) return;
        pointer = e.pointerId;
        heldVisit = MarketingSession.Visit;
        moving.gameObject.SetActive(true);
        Refresh();
        OnDrag(e);
        ShopActionAudio.Play(ShopActionAudio.Cue.BottlePickUp);
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != pointer) return;
        ShowMoving(ToCanvas(e.position), 66, -8f, .37f);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != pointer) return;
        bool handed = heldVisit == MarketingSession.Visit && CanOffer() && Camera.main &&
            !e.pointerCurrentRaycast.gameObject && StreetDirector.Contains(shop.customerSprite,
                Camera.main.ScreenToWorldPoint(e.position));
        pointer = null;
        if (handed) Accept();
        moving.gameObject.SetActive(false);
        Refresh();
    }

    private void CancelDrag()
    {
        if (!pointer.HasValue) return;
        pointer = null;
        moving.gameObject.SetActive(false);
        Refresh();
    }

    public void OnCancel(BaseEventData e) => CancelDrag();
    private void OnDisable()
    {
        CancelDrag();
        hovering = false;
        tip?.Hide();
    }
    private void OnApplicationFocus(bool focused) { if (!focused) CancelDrag(); }

    // The original dialogue button also hands over a real biscuit before settling.
    internal void OfferToResident()
    {
        if (!Busy && AnsweringComplaint && CanOffer()) StartCoroutine(HandOver());
    }

    private IEnumerator HandOver()
    {
        offering = true;
        Refresh();
        moving.gameObject.SetActive(true);
        int index = Mathf.Min(MarketingSession.Gingerbread, pile.Length) - 1;
        Vector2 from = (Vector2)plate.localPosition + Places[index] * plate.localScale.x;
        Vector2 to = ToCanvas(Camera.main.WorldToScreenPoint(shop.customerSprite.bounds.center));
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / .48f)
        {
            float arc = Mathf.Sin(t * Mathf.PI);
            ShowMoving(Vector2.Lerp(from, to, Mathf.SmoothStep(0, 1, t)) + Vector2.up * (46 * arc),
                BiscuitSize + 34 * arc, Tilts[index] * (1 - t), .6f * arc);
            yield return null;
        }
        offering = false;
        if (CanOffer()) Accept();
        moving.gameObject.SetActive(false);
        Refresh();
    }

    private void Accept()
    {
        if (AnsweringComplaint)
        {
            if (!MarketingSession.ResolveComplaint(2)) return;
        }
        else
        {
            if (!MarketingSession.GiveCookie(CustomerHistory.Active)) return;
            StartCoroutine(Reward());
        }
        shop.customerAI?.ReceiveFriendlyResponse();
        portrait?.ReactToSale(true);
        ShopActionAudio.Play(ShopActionAudio.Cue.StoryQuest);
        shop.RefreshShop();
    }

    private IEnumerator Reward()
    {
        var label = Label(canvas, L("+10 reputation", "+10 к репутации"), 300, 18, 387, 62, 39, Gold, true);
        label.outlineColor = new Color32(61, 32, 23, 255);
        label.outlineWidth = .24f;
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 1.65f)
        {
            label.alpha = Mathf.Clamp01(Mathf.Min(t * 10, (1 - t) * 4));
            label.rectTransform.anchoredPosition = new Vector2(300, 18 + 49 * t);
            yield return null;
        }
        Destroy(label.gameObject);
    }

    private void LateUpdate()
    {
        if (pointer.HasValue && (heldVisit != MarketingSession.Visit || !CanOffer())) CancelDrag();
        bool showTip = hovering && !Busy && !RecipeJournal.BlocksBrewingInput && !shop.SaleInProgress;
        if (showTip)
        {
            tipText ??= Tip();
            var top = plate.TransformPoint(new Vector3(-12, plate.rect.yMax));
            tip.Show(tipText, RectTransformUtility.WorldToScreenPoint(null, top), 40, 270);
        }
        else if (tipText != null)
        {
            tipText = null;
            tip.Hide();
        }

        bool happy = shop.customerSprite.enabled &&
            (CustomerHistory.Active?.Gifted == true || MarketingSession.ComplaintReply == 2);
        sparkleRoot.gameObject.SetActive(happy);
        if (!happy || !Camera.main) return;
        var bounds = shop.customerSprite.bounds;
        Vector2 min = ToCanvas(Camera.main.WorldToScreenPoint(bounds.min));
        Vector2 max = ToCanvas(Camera.main.WorldToScreenPoint(bounds.max));
        Vector2 radius = (max - min) * .5f + new Vector2(14, 6);
        sparkleRoot.anchoredPosition = (min + max) * .5f;
        for (int i = 0; i < stars.Length; i++)
        {
            // Leave the counter clear below the customer's shoulders.
            float angle = Mathf.Lerp(-.48f, Mathf.PI + .48f, i / (stars.Length - 1f));
            float phase = Time.unscaledTime * 2.9f + i * 2.4f;
            float glint = .5f + .5f * Mathf.Sin(phase);
            var star = stars[i];
            star.rectTransform.anchoredPosition = new Vector2(radius.x * Mathf.Cos(angle),
                radius.y * Mathf.Sin(angle) + Mathf.Sin(phase * .6f) * 5);
            star.rectTransform.localScale = Vector3.one * (.46f + .56f * glint);
            star.rectTransform.localRotation = Quaternion.Euler(0, 0, 15f * Mathf.Cos(phase));
            star.color = new Color(1, .96f, .85f, .16f + glint * .81f);
        }
    }

    private static string Tip()
    {
        if (MarketingSession.Gingerbread == 0)
            return L("A pigeon may bring a visitor\nwith gingerbread.", "Отправьте голубя. Гость может\nпринести имбирное печенье.");
        var guest = CustomerHistory.Active;
        if (guest == null)
            return L("Save a cookie for a visitor.", "Угостите следующего покупателя.");
        if (guest.Gifted) return L("Thanks for the treat!", "Спасибо за угощение!");
        string bonus = guest.Portrait switch
        {
            0 => L("foxes pay ×1.5", "лисы платят ×1,5"),
            1 => L("hares pay ×1.5", "зайцы платят ×1,5"),
            _ => L("raccoons pay ×1.5", "еноты платят ×1,5")
        };
        return L("Drag to the customer\n+10 reputation · ", "Перетащите на покупателя\n+10 к репутации · ") + bonus;
    }
    internal void ShowReputationLoss(int amount) { if (amount > 0) StartCoroutine(ReputationLoss(amount)); }
    private IEnumerator ReputationLoss(int amount)
    {
        var popup = Node(canvas, "Reputation loss", 300, 18, 220, 90);
        var popupCanvas = popup.gameObject.AddComponent<Canvas>();
        popupCanvas.overrideSorting = true;
        popupCanvas.sortingOrder = 100;
        var group = popup.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        var star = Pic(popup, MenuArt.Get("Star"), -60, 0, 80, 80);
        star.color = new Color(1f, .12f, .12f, 1f);
        var label = GardenUI.Label(popup, $"-{amount}", 30, 0, 120, 80, 52, new Color(1f, .15f, .15f), true);
        label.outlineColor = new Color32(61, 32, 23, 255);
        label.outlineWidth = .24f;
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 1.8f)
        {
            group.alpha = Mathf.Clamp01(Mathf.Min(t * 10, (1 - t) * 4));
            popup.anchoredPosition = new Vector2(300, 18 + 50 * t);
            popup.localScale = Vector3.one * (1f + .25f * Mathf.Sin(Mathf.PI * t));
            yield return null;
        }
        Destroy(popup.gameObject);
    }
}
