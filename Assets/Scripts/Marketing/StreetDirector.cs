using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static MarketingSession;
using static MarketingCanvas;

public sealed class StreetDirector : MonoBehaviour
{
    public StreetArt art;
    public MarketingSession session;
    public StreetAudio sound;
    public StreetCamera rig;
    public MarketingCanvas ui;
    public PosterWorkshop posters;
    public PigeonWorkshop pigeons;
    public SpriteRenderer[] boards, homes;
    public StreetBird[] birds;
    public StreetPassage shop;
    public static StreetDirector Current { get; private set; }
    public bool Modal { get; private set; }
    private CanvasGroup overlay;
    private RectTransform work;
    private TMP_Text instruction, hint, notice, close;
    private float hideNotice, previousX;
    private SpriteRenderer hot;
    private bool releaseGuard;

    private void Awake() => Current=this;
    private void Start()
    {
        // Reserve the left edge for the expanded quest panel, even at the narrowest aspect.
        hint=ui.Plaque(ui.stage,"Street guide",At(170,-302),At(820,42),22);
        hint.text=L("Move along the lane  ·  A / D, screen edges or right-drag","Прогулка по улице  ·  A / D, края экрана или правая кнопка мыши");
        notice=ui.Plaque(ui.stage,"Marketing result",At(0,267),At(860,54),26);
        notice.transform.parent.parent.gameObject.SetActive(false);
        RefreshBoards();
        ShowDelivery(LetterHouse);
    }

    private SpriteRenderer letter;

    internal void ClearDelivery()
    {
        if (!letter) return;
        Destroy(letter.gameObject);
        letter = null;
    }

    internal Vector3 SnowAt(int address) => new Vector3(homes[address].transform.position.x, -4.02f, 0);

    public void ShowDelivery(int address)
    {
        if (address != LetterHouse || address < 0 || address >= homes.Length) return;
        if (!letter)
        {
            var placed = new GameObject("Courier scroll in snow");
            placed.transform.SetParent(transform, false);
            letter = placed.AddComponent<SpriteRenderer>();
            letter.sprite = art.scroll;
            letter.sortingOrder = 8;
            letter.transform.localScale = Vector3.one * (.38f / art.scroll.bounds.size.y);
            letter.transform.rotation = Quaternion.Euler(0, 0, -9);
        }
        letter.transform.position = SnowAt(address);
    }
    private void OnDestroy() { if(Current==this) Current=null; }
    public void RefreshBoards()
    {
        for(int b=0;b<boards.Length;b++)
        {
            for(int s=0;s<session.slotsPerBoard;s++)
            {
                string key="Handbill "+s;
                if(!Posted(b,s) || boards[b].transform.Find(key)) continue;
                var go=new GameObject(key); go.transform.SetParent(boards[b].transform,false);
                var r=go.AddComponent<SpriteRenderer>(); r.sprite=art.flyer; r.sortingOrder=boards[b].sortingOrder+1;
                var bounds=boards[b].sprite.bounds.size;
                float w=bounds.x*.78f/session.slotsPerBoard;
                float fit=Mathf.Min(w*.88f/r.sprite.bounds.size.x,bounds.y*.36f/r.sprite.bounds.size.y);
                go.transform.localScale=Vector3.one*fit;
                go.transform.localPosition=new Vector3((s+.5f-session.slotsPerBoard*.5f)*w,bounds.y*.04f,0);
            }
        }
    }
    internal void ShowDeliveryResult(string message)
    {
        instruction.transform.parent.parent.gameObject.SetActive(false);
        Notify(message);
    }

    public void Notify(string message)
    {
        notice.text=message; notice.transform.parent.parent.gameObject.SetActive(true); hideNotice=Time.unscaledTime+5;
    }
    private void Update()
    {
        if(!hint || StreetPassage.Busy || NarrativeManager.InputBlocked) return;
        if (letter && LetterHouse < 0) ClearDelivery();
        if(Time.unscaledTime>hideNotice) notice.transform.parent.parent.gameObject.SetActive(false);
        if(Modal)
        {
            overlay.alpha=Mathf.MoveTowards(overlay.alpha,1,Time.unscaledDeltaTime*6);
            if(Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
            return;
        }
        if(Mouse.current==null) return;
        var mouse=Mouse.current;
        if(releaseGuard)
        {
            releaseGuard=mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame;
            if(releaseGuard) return;
        }
        var p=(Vector2)rig.view.ScreenToWorldPoint(mouse.position.ReadValue());
        SpriteRenderer next=null;
        string line=L("Move along the lane  ·  A / D, screen edges or right-drag","Прогулка по улице  ·  A / D, края экрана или правая кнопка мыши");
        bool click=mouse.leftButton.wasPressedThisFrame && !(EventSystem.current && EventSystem.current.IsPointerOverGameObject());
        for(int i=0;i<boards.Length;i++) if(Contains(boards[i],p,3.35f))
        {
            next=boards[i];
            line= NarrativeManager.ShowStrategy
                ? L("Professional Marketing · Legal. Respectable. Boring.", "Профессиональный маркетинг · Законно. Солидно. Скучно.")
                : L("Noticeboard · Post a handbill","Доска объявлений · Разместить листовку");
            if(click)
            {
                if (CanPost) { Open(); posters.Begin(this,work,i); }
                else Notify(L("See the visitor in your shop first.", "Сначала загляните в лавку. Вас ждёт посетитель."));
            }
            break;
        }
        if(!next) foreach(var bird in birds) if(bird.gameObject.activeInHierarchy && Contains(bird.body,p))
        {
            next=bird.body;
            line= NarrativeManager.ShowStrategy
                ? L("Questionable Marketing · Cheap. Effective. Morally questionable.", "Сомнительный маркетинг · Дёшево. Эффективно. Совесть потерпит.")
                : L("Pigeon post · Recruit a courier","Голубиная почта · Нанять курьера");
            if(click)
            {
                if (CanFly) { Open(); pigeons.Begin(this,work,bird); }
                else Notify(L("See the visitor in your shop first.", "Сначала загляните в лавку. Вас ждёт посетитель."));
            }
            break;
        }
        if(Contains(shop.door,p,3f)) line=L("Enter the potion shop","Войти в лавку зелий");
        if(hot && hot!=next) hot.color=Color.white;
        hot=next; if(hot) hot.color=new Color(1,.86f,.65f);
        hint.text=line;
    }
    public static bool Contains(SpriteRenderer renderer, Vector2 point, float minimumWidth = 0f)
    {
        Bounds bounds = renderer.bounds;
        Vector3 size = bounds.size;
        size.x = Mathf.Max(size.x, minimumWidth);
        bounds.size = size;
        return bounds.Contains(new Vector3(point.x, point.y, bounds.center.z));
    }

    private void Open()
    {
        Modal=true; previousX=rig.transform.position.x; rig.Lock(true);
        hint.transform.parent.parent.gameObject.SetActive(false);
        notice.transform.parent.parent.gameObject.SetActive(false);
        var baseRect=ShopUi.Rect(ui.stage,"Marketing activity",At(1200,675),Vector2.zero);
        overlay=baseRect.gameObject.AddComponent<CanvasGroup>(); overlay.alpha=0;
        work=ShopUi.Rect(baseRect,"Work area",At(1200,675),Vector2.zero);
        instruction=ui.Plaque(baseRect,"Current instruction",At(-43,292),At(900,52),24);
        close=ui.Plaque(baseRect,"Close activity",At(503,292),At(150,52),25);
        close.text=L("Close ×","Закрыть ×");
        var bg=close.transform.parent.GetComponent<Image>(); bg.raycastTarget=true;
        var btn=bg.gameObject.AddComponent<Button>(); btn.targetGraphic=bg; btn.onClick.AddListener(Close);
    }
    public void Instruct(string text) { instruction.text=text; }
    public void Backdrop(RectTransform parent, Sprite sprite)
    {
        var bg=ui.Pic(parent,"Illustrated backdrop",sprite,Vector2.zero,At(1200,675));
        bg.preserveAspect=false;
        // Extend the painted backdrop into letterbox margins on ultrawide displays.
        var surround=ui.Fill(parent,"Surround",Vector2.zero,At(6000,4000),Ink);
        surround.transform.SetAsFirstSibling(); bg.transform.SetSiblingIndex(1);
    }
    public void Close()
    {
        if(!Modal) return;
        posters.Cancel(); pigeons.Cancel(); sound.Quiet();
        rig.MoveTo(previousX); rig.Lock(false); Modal=false;
        releaseGuard=Mouse.current!=null && Mouse.current.leftButton.isPressed;
        overlay.gameObject.SetActive(false); Destroy(overlay.gameObject);
        if(hot) hot.color=Color.white;
        hint.transform.parent.parent.gameObject.SetActive(true);
        RefreshBoards();
    }
}
