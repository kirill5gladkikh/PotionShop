using System;
using System.Collections;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CustomerConversationUI : MonoBehaviour
{
    SceneNavigation shop;
    TMP_FontAsset font;
    Button open, close;
    RectTransform rows;
    TMP_Text chosen;
    readonly TMP_Text[] labels = new TMP_Text[3];
    CustomerHistory.Visit visit;
    CustomerTalk talk;
    GeminiApiClient client;
    Coroutine ending;
    bool receiving;

    internal bool IsOpen => talk != null && talk.open && visit == CustomerHistory.Active;
    internal string Line => talk.waiting ? GardenUI.L("Thinking…", "Думает…") : talk.turn?.line;

    internal void Initialize(SceneNavigation owner, RectTransform bubble, TMP_FontAsset face)
    {
        shop = owner;
        font = face;
        open = Paper(bubble, 224, -97, 84, 59, Show);
        open.name = "Talk to customer";
        open.image.sprite = SpeechIcon();
        open.image.type = Image.Type.Simple;
        open.image.preserveAspect = true;
        close = Paper(bubble, 271, 50, 53, 53, Close);
        close.name = "Close conversation";
        for (int i = 0; i < 2; i++)
        {
            var stroke = ShopUi.Image(close.transform, "Cross", new Vector2(27, 6), Vector2.zero, new Color32(130,44,28,255));
            stroke.transform.localRotation = Quaternion.Euler(0, 0, i == 0 ? 45 : -45);
            stroke.raycastTarget = false;
        }
        rows = GardenUI.Node(bubble, "Replies", 320, -195, 500, 240);
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var button = Paper(rows, 0, 79 - i * 79, 500, 77, () => Choose(index));
            button.name = "Reply " + (i + 1);
            labels[i] = Label(button, "", 454, 58, 24);
        }
        var selection = GardenUI.Pic(bubble, GardenUI.Rules.paper, 320, -116, 500, 77);
        selection.name = "Chosen reply";
        chosen = GardenUI.Label(selection.transform, "", 0, 0, 452, 58, 23, GardenUI.Ink);
        chosen.font = font;
        chosen.richText = false;
        chosen.textWrappingMode = TextWrappingModes.Normal;
        Bind(null);
    }

    // Draw once at double resolution so the outline and dots also work with fonts lacking bullet glyphs.
    static Sprite icon;
    static Sprite SpeechIcon()
    {
        if (icon) return icon;
        const int w = 168, h = 120;
        var map = new Texture2D(w,h,TextureFormat.RGBA32,false);
        var pixels = new Color32[w*h];
        for (int y=0; y<h; y++)
        for (int x=0; x<w; x++)
        {
            float dx = Mathf.Max(0,Mathf.Abs(x-84)-39);
            float dy = Mathf.Max(0,Mathf.Abs(y-68)-7);
            float rim = 43-Mathf.Sqrt(dx*dx+dy*dy);
            float fold = Mathf.Min(48-y, Mathf.Min(x-33-y*.19f, 32+y*1.4f-x));
            float depth = Mathf.Max(rim,fold);
            if (depth < 0) continue;
            Color32 color = depth < 6 ? new Color32(82,39,26,255) :
                depth < 10 ? new Color32(229,155,69,255) :
                depth < 14 ? new Color32(137,70,35,255) :
                y < 51 ? new Color32(241,190,121,255) :
                y > 88 ? new Color32(255,245,208,255) : new Color32(255,225,168,255);
            for (int dot=54;dot<=114;dot+=30)
                if ((x-dot)*(x-dot)+(y-68)*(y-68)<81) color = new Color32(102,45,29,255);
            pixels[y*w+x] = color;
        }
        map.SetPixels32(pixels);
        map.Apply(false,true);
        return icon = Sprite.Create(map,new Rect(0,0,w,h),Vector2.one*.5f);
    }

    Button Paper(Transform parent,int x,int y,int w,int h,UnityEngine.Events.UnityAction click)
    {
        var face = GardenUI.Pic(parent,GardenUI.Rules.paper,x,y,w,h);
        face.preserveAspect = false;
        face.raycastTarget = true;
        var b = face.gameObject.AddComponent<Button>();
        b.targetGraphic = face;
        var c = b.colors;
        c.highlightedColor = new Color(1.12f,1.07f,.94f);
        c.pressedColor = new Color(.91f,.79f,.65f);
        c.fadeDuration = .1f;
        b.colors = c;
        b.onClick.AddListener(click);
        return b;
    }

    TMP_Text Label(Button b,string text,int w,int h,int size)
    {
        var l = GardenUI.Label(b.transform,text,0,0,w,h,size,GardenUI.Ink);
        l.font = font;
        l.textWrappingMode = TextWrappingModes.Normal;
        l.richText = l.raycastTarget = false;
        l.enableAutoSizing = true;
        l.fontSizeMin = 18;
        l.fontSizeMax = size;
        l.alignment = TextAlignmentOptions.Center;
        return l;
    }

    internal void Bind(CustomerHistory.Visit customer)
    {
        StopEnding();
        visit = customer;
        talk = visit?.Talk;
        if (IsOpen) talk.Prepare(visit);
        Render();
    }

    bool Available => visit != null && visit == CustomerHistory.Active && shop.HasActiveCustomer &&
        shop.gameObject.scene == SceneManager.GetActiveScene() && !shop.SaleInProgress &&
        (!MarketingSession.CurrentSource.HasValue || MarketingSession.Greeted) &&
        !StreetPassage.Busy && NarrativeManager.OrderAllowed && !RecipeJournal.BlocksBrewingInput &&
        shop.Plate && !shop.Plate.Busy;

    void Update()
    {
        if (!IsOpen)
        {
            bool show = Available && talk?.finished != true;
            if (show)
            {
                bool remedies = CustomerHistory.IsReturning && visit.Reviewed && visit.State == CustomerHistory.Resolution.Pending;
                open.image.rectTransform.anchoredPosition = new Vector2(224, remedies ? -239 : -97);
            }
            open.gameObject.SetActive(show);
            return;
        }

        // Temporary input locks (book, greenhouse, transitions) never dismiss a conversation.
        if (!Available) return;
        if (talk.waiting)
        {
            talk.request ??= talk.Generate(talk.Prompt(visit, shop.customerAI), Send);
            if (!talk.request.IsCompleted) return;
            var reply = talk.request.GetAwaiter().GetResult();
            if (reply == null) return;
            talk.Accept(reply);
            Render();
            ChapterSave.LeaveShop();
        }
        if (talk.pendingEnding && ending == null) ending = StartCoroutine(End(talk));
    }

    Task<GeminiResult> Send(string prompt, CancellationToken cancellation)
    {
        client ??= GeminiApiClient.FromLocalKeyFile(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PotionShop", "GeminiApiKey.txt"));
        return client.GenerateAsync(prompt, dialogue: true, cancellation: cancellation);
    }

    void Show()
    {
        if (IsOpen || !Available || talk?.finished == true) return;
        talk = visit.Talk ??= new CustomerTalk();
        talk.Prepare(visit);
        talk.open = true;
        Render();
        ChapterSave.LeaveShop();
    }

    void Choose(int index)
    {
        if (!IsOpen || !Available || talk.waiting || talk.finished || talk.pendingEnding) return;
        var pick = talk.turn.options[index];
        talk.Choose(pick);
        if (pick.intent is "kind" or "sorry") shop.customerAI.ReceiveFriendlyResponse();
        else if (pick.intent is "rude" or "refuse") shop.customerAI.ReceiveRudeResponse();
        Render();
        ChapterSave.LeaveShop();
    }

    void Close()
    {
        if (!IsOpen) return;
        talk.open = false;
        StopEnding();
        if (talk.pendingEnding) Resolve(talk);
        else
        {
            // Keep the in-flight task on the visit. Opening it again does not send a second choice.
            Render();
            ChapterSave.LeaveShop();
        }
    }

    void Render()
    {
        bool visible = IsOpen;
        open.gameObject.SetActive(false);
        close.gameObject.SetActive(visible);
        bool choosing = visible && !talk.waiting && talk.turn?.options?.Length == labels.Length;
        rows.gameObject.SetActive(choosing);
        if (choosing)
            for (int i = 0; i < labels.Length; i++) labels[i].text = talk.turn.options[i].text;
        bool echo = visible && talk.waiting && !string.IsNullOrEmpty(talk.lastReply);
        chosen.transform.parent.gameObject.SetActive(echo);
        if (echo) chosen.text = GardenUI.L("You: ", "Вы: ") + talk.lastReply;
        shop.RefreshShop();
    }

    IEnumerator End(CustomerTalk current)
    {
        yield return new WaitForSecondsRealtime(2.6f);
        while (!Available) yield return null;
        if (current.turn.outcome == "gift")
        {
            receiving = true;
            yield return shop.Plate.Receive();
            receiving = false;
        }
        ending = null;
        Resolve(current);
    }

    void StopEnding()
    {
        if (ending != null) StopCoroutine(ending);
        ending = null;
        if (receiving && shop.Plate) shop.Plate.CancelReceipt();
        receiving = false;
    }

    void Resolve(CustomerTalk current)
    {
        if (current != talk || visit != CustomerHistory.Active || !current.pendingEnding) return;
        current.pendingEnding = false;
        current.finished = true;
        if (current.turn.outcome == "leave")
        {
            current.open = false;
            shop.EndOffendedVisit(visit);
            return;
        }
        MarketingSession.ReceiveConversationGift();
        shop.Plate.Refresh();
        // Keep the customer's final words on screen until the player closes them.
        Render();
        ChapterSave.LeaveShop();
    }
}
