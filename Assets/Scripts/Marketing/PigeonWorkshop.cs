using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static MarketingCanvas;
using static MarketingSession;

public sealed partial class PigeonWorkshop : MonoBehaviour
{
    private enum Step { Closed, Feed, Approach, Catch, Surprise, Roll, Mount, Tie, Aim, Fly, Depart }
    private Step step;
    private StreetDirector street;
    private RectTransform root, table, chart, unrolled;
    private StreetBird courier;
    private Image bird, bowl, grain, page, roll, carrier;
    private readonly List<Image> mapDots=new();
    private readonly List<TMP_Text> pins=new();
    private Material chanceMaterial, glowMaterial;
    private int temptingHouse = -1;
    internal bool ChoosingHouse => step == Step.Aim;
    internal bool PreparingFlyer => step >= Step.Surprise && step <= Step.Tie;
    private bool launched;
    private readonly List<SpriteRenderer> route=new();
    private GameObject flightObjects;
    private SpriteRenderer flying, mail;
    private DeliveryOutcome delivery;
    private bool drag;
    private Vector2 previous, feedSpot;
    private int target;
    private float clock, progress, baseY, nextPeck;
    private bool wasPecking;
    private const float LiftOffLeadIn = .16f;
    private Vector2 launch, arrival;
    private Vector3 dropStart;
    private static readonly Vector2 sheetPos=new(-228,-12);
    private Vector2 RingCenter => carrier.rectTransform.anchoredPosition +
        Vector2.Scale(carrier.rectTransform.sizeDelta, At(.189f,.198f));
    private void ScrollBurst()
    {
        var flash = ShopUi.Image(roll.rectTransform, "Scroll burst", new Vector2(240, 110), Vector2.zero, new Color(1f, .78f, .25f, .9f), MarketingCanvas.Glow);
        flash.raycastTarget = false;
        flash.rectTransform.localScale = Vector3.one * .6f;
        flash.rectTransform.DOScale(1.4f, .55f).SetEase(Ease.OutQuad).SetLink(flash.gameObject);
        flash.DOFade(0f, .7f).SetEase(Ease.OutQuad).SetLink(flash.gameObject).OnComplete(() => Destroy(flash.gameObject));
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * 2f / 8f;
            var mote = ShopUi.Image(roll.rectTransform, "Scroll sparkle", new Vector2(28, 28), Vector2.zero, new Color(1f, .85f, .4f, 1f), MarketingCanvas.Glow);
            mote.raycastTarget = false;
            mote.rectTransform.DOAnchorPos(new Vector2(Mathf.Cos(angle) * 120f, Mathf.Sin(angle) * 72f), .7f).SetEase(Ease.OutQuad).SetLink(mote.gameObject);
            mote.DOFade(0f, .7f).SetEase(Ease.InQuad).SetLink(mote.gameObject).OnComplete(() => Destroy(mote.gameObject));

        }
    }
    public void Begin(StreetDirector director,RectTransform parent,StreetBird selected)
    {
        street=director; root=parent; courier=selected; step=Step.Feed; clock=0; drag=false; launched=false;
        table=ShopUi.Rect(root,"Snowy work area",At(1200,675),Vector2.zero);
        street.Backdrop(table,street.art.snowbank);
        bird=street.ui.Pic(table,"Courier pigeon",street.art.pigeon,At(-340,30),At(235,208));
        bowl=street.ui.Pic(table,"Grain bowl",street.art.seeds,At(360,-170),At(158,135));
        grain=street.ui.Pic(table,"Handful of grain",street.art.scatter,Vector2.zero,At(75,52));
        grain.transform.SetSiblingIndex(bird.transform.GetSiblingIndex());
        grain.enabled=false;
        street.Instruct(L("Drag a handful of grain from the bowl onto the snow.","Перетащите горсть зерна из миски на снег."));
    }
    // Keep the actual button-down position even when Unity batches a whole drag.
    private InputAction grab;
    private Vector2 pressScreen;
    private void OnEnable()
    {
        grab=new InputAction("Courier grab",InputActionType.Button,"<Mouse>/leftButton");
        grab.started+=RememberPress;
        grab.Enable();
    }
    private void RememberPress(InputAction.CallbackContext context)
    {
        pressScreen=((Mouse)context.control.device).position.ReadValue();
    }
    private void OnDisable()
    {
        grab?.Dispose();
        grab=null;
        drag=false;
    }
    private void Update()
    {
        if(step==Step.Closed || NarrativeManager.InputBlocked || Mouse.current==null) return;
        var mouse=Mouse.current; var screen=mouse.position.ReadValue(); Vector2 p=street.ui.Point(screen);
        bool down=mouse.leftButton.wasPressedThisFrame, up=mouse.leftButton.wasReleasedThisFrame;
        Vector2 start=down?street.ui.Point(pressScreen):p;
        float move=Vector2.Distance(previous,p);
        switch(step)
        {
            case Step.Feed:
                if(down && Hit(bowl.rectTransform,pressScreen)) {drag=true; grain.enabled=true;street.sound.Play(StreetCue.Grain);}
                if(drag) grain.rectTransform.anchoredPosition=p;
                if(up && drag)
                {
                    drag=false;
                    if(Mathf.Abs(p.x)<280 && p.y<40 && p.y>-270)
                    {
                        feedSpot=p; step=Step.Approach; street.sound.Play(StreetCue.Grain);
                        street.Instruct(L("Let the courier snack, then click the pigeon.","Дайте курьеру поклевать зерно и нажмите на него."));
                    }
                    else grain.enabled=false;
                }
                break;
            case Step.Approach:
                var dest=feedSpot+At(-98,81);
                bird.rectTransform.anchoredPosition=Vector2.MoveTowards(bird.rectTransform.anchoredPosition,dest,Time.deltaTime*205);
                bird.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(Time.time*13)*3);
                if(Vector2.Distance(bird.rectTransform.anchoredPosition,dest)<1) {step=Step.Catch; nextPeck=0; wasPecking=false;}
                break;
            case Step.Catch:
                bool pecking=Mathf.Sin(Time.time*6)>.25f;
                bird.sprite=pecking?street.art.peck:street.art.pigeon;
                float look = Mathf.Clamp((p.x-bird.rectTransform.anchoredPosition.x)*.035f,-5,5);
                bird.rectTransform.localRotation=Quaternion.Slerp(bird.rectTransform.localRotation,
                    Quaternion.Euler(0,0,pecking?-7:look),Time.unscaledDeltaTime*12);
                if(pecking && !wasPecking && Time.time>=nextPeck)
                { street.sound.Play(StreetCue.Peck); nextPeck=Time.time+.65f; }
                wasPecking=pecking;
                if(down && Hit(bird.rectTransform,screen))
                {
                    step=Step.Surprise;clock=0;bird.sprite=street.art.wingsUp;street.sound.Play(StreetCue.Feather);
                    ShopJuice.Press(bird.rectTransform, new Vector3(1.055f, .92f, 1f));
                    NarrativeManager.PigeonCaught();
                }
                break;
            case Step.Surprise:
                clock+=Time.deltaTime*2.3f;
                bird.rectTransform.anchoredPosition=feedSpot+At(-98,81+Mathf.Sin(Mathf.Min(clock,1)*Mathf.PI)*46);
                if(clock>=1) BeginRoll();
                break;
            case Step.Roll:
                float bottom=sheetPos.y-118+progress*218;
                if(down && Mathf.Abs(start.x-sheetPos.x)<106 && Mathf.Abs(start.y-bottom)<34)
                {drag=true; baseY=start.y-progress*218;}
                if(drag)
                {
                    progress=Mathf.Max(progress,Mathf.Clamp01((p.y-baseY)/218));
                    float height=236-progress*218;
                    unrolled.sizeDelta=At(178,Mathf.Max(2,height));
                    unrolled.anchoredPosition=sheetPos+At(0,118-height/2);
                    page.rectTransform.anchoredPosition=At(0,height/2-118);
                    UpdateCurl();
                    if(move>.4f) street.sound.Stroke(StreetCue.Roll);
                    if(progress>=.98f)
                    {
                        drag=false; step=Step.Mount; page.gameObject.SetActive(false);
                        roll.sprite=street.art.scroll;
                        roll.preserveAspect=true;
                        roll.rectTransform.sizeDelta=At(180,56);
                        ScrollBurst();
                        street.sound.Play(StreetCue.Paper); street.Instruct(L("Bring the scroll to the brass ring.","Поднесите свиток к кольцу на ремешке."));
                    }
                }
                if(up) drag=false;
                break;
            case Step.Mount:
                if(down && Hit(roll.rectTransform,pressScreen)) drag=true;
                if(drag) roll.rectTransform.anchoredPosition=p;
                if(up && drag)
                {
                    drag=false;
                    if(Vector2.Distance(p,RingCenter)<100) BeginTie();
                    else roll.rectTransform.anchoredPosition=sheetPos;
                }
                break;
            case Step.Tie:
                Pack(p,start,down,up,move); break;
            case Step.Aim:
                Aim(p,screen,down,up); break;
            case Step.Fly:
            case Step.Depart:
                AnimateFlight(); break;
        }
        if (step == Step.Roll)
            ShowDirection(sheetPos + At(0, -118 + progress * 218), Vector2.up, At(133, 0));
        if (step == Step.Mount)
        {
            var at = roll.rectTransform.anchoredPosition;
            Vector2 delta = RingCenter - at;
            ShowDirection(at, delta.magnitude < 100 ? Vector2.zero : delta, At(0, 58));
        }
        previous=p;
    }
    private void BeginRoll()
    {
        step=Step.Roll; progress=0; clock=0; drag=false;
        grain.enabled=false; bowl.enabled=false; bird.sprite=street.art.pigeon;
        bird.enabled=false;
        carrier=street.ui.Pic(table,"Loose mail carrier",street.art.carrier,At(129,85),At(445,531));
        unrolled=ShopUi.Rect(table,"Unrolled portion",At(178,236),sheetPos);
        unrolled.gameObject.AddComponent<RectMask2D>();
        page=street.ui.Flyer(unrolled,Vector2.zero,At(178,236));
        roll=street.ui.Pic(table,"Curl at lower edge",street.art.scroll,Vector2.zero,At(184,64));
        roll.preserveAspect=false;
        UpdateCurl();
        directionArrow = street.ui.Pic(table, "Courier gesture", MenuArt.Get("Arrow"), Vector2.zero, At(100, 38));
        ContactShadow(directionArrow, At(1, -3));
        street.Instruct(L("Grab the lower edge of the handbill and roll it upward.","Возьмитесь за нижний край листовки и сверните её движением вверх."));
    }
    private void UpdateCurl()
    {
        roll.enabled = progress > 0;
        var frames = street.art.rollFrames;
        if (frames != null && frames.Length > 0)
            roll.sprite = frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(progress * frames.Length))];
        roll.rectTransform.anchoredPosition = sheetPos + At(0, -148 + progress * 218);
    }
    private Image Dot(Transform parent,string name,Vector2 at,float size,Color color)
    {
        var d=street.ui.Pic(parent,name,Glow,at,At(size,size));d.color=color;return d;
    }
    private void BeginAim()
    {
        step=Step.Aim; drag=false; target=-1; table.gameObject.SetActive(false);
        launch=courier.transform.position;
        flightObjects=new GameObject("Pigeon flight and dotted trajectory");
        flightObjects.transform.SetParent(street.transform,false);
        for(int i=0;i<24;i++)
        { var r=WorldSprite("Flight dot",Glow,29);r.transform.localScale=Vector3.one*.16f;r.color=new Color(1,.8f,.38f,.9f);r.enabled=false;route.Add(r); }
        chart=ShopUi.Rect(root,"Lane overview",At(875,108),At(0,-250));
        var frame = GardenUI.Pic(chart, GardenUI.Rules.wood, 0, 0, 902, 135);
        frame.name = "Map frame";
        var west=street.ui.Pic(chart,"West lane",street.art.lane,At(-216,0),At(437,108));west.preserveAspect=false;
        var east=street.ui.Pic(chart,"East lane",street.art.eastLane,At(219,0),At(437,108));east.preserveAspect=false;
        for(int i=0;i<15;i++) {var dot=Dot(chart,"Map route",Vector2.zero,9,Cream);dot.enabled=false;mapDots.Add(dot);}
        var chances = street.session.FlightChances(street.homes.Length);
        var gift = Resources.Load<Sprite>("Followup/GiftBox");
        temptingHouse = -1;
        for (int i = 0; i < street.homes.Length; i++)
        {
            if (Flights == 1 && chances[i] == 93) temptingHouse = i;
            float x = Map(street.homes[i].transform.position).x;
            // The entire house and its number share a target, even through the empty sky.
            var hit = ShopUi.Rect(chart, "Address " + (i + 1), At(78, 162), At(x, 23));
            var chance = ShopUi.Rect(hit, "Gift chance", At(77, 38), At(0, 62));
            // Scale the icon and both text layers together. The narrowest address gap is 80 units.
            var backing = GardenUI.Pic(chance, GardenUI.Rules.wood, 0, 0, 77, 35);
            backing.preserveAspect = false;
            backing.raycastTarget = false;
            street.ui.Pic(chance, "Gift", gift, At(-23, 1), At(27, 27));
            var digits = At(11, 0);
            var digitBox = At(46, 34);
            var glow = street.ui.Label(chance, chances[i] + "%", digits, digitBox, 22, GardenUI.Gold);
            glow.fontStyle = FontStyles.Bold;
            glow.textWrappingMode = TextWrappingModes.NoWrap;
            if (!glowMaterial)
            {
                glowMaterial = new Material(glow.fontSharedMaterial) { name = "Warm light around digits" };
                glowMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, .55f);
                glowMaterial.SetFloat(ShaderUtilities.ID_OutlineSoftness, .95f);
            }
            glow.fontSharedMaterial = glowMaterial;
            glow.UpdateMeshPadding();
            var pin = street.ui.Label(chance, chances[i] + "%", digits, digitBox, 22, Cream);
            pin.textWrappingMode = TextWrappingModes.NoWrap;
            pin.fontStyle = FontStyles.Bold;
            pin.fontSharedMaterial = ChanceMaterial(pin);
            pin.UpdateMeshPadding();
            pins.Add(pin);
        }
        if (TakeSecondJoke() && NarrativeManager.ShowCustomerDialogue(new[] { ChapterOne.SecondFlight },
                () => { if (chart) chart.gameObject.SetActive(true); }))
            chart.gameObject.SetActive(false);
        street.Instruct(L("Choose a house. The number above its roof is your chance of a gift.",
            "Выберите дом. Процент над крышей показывает шанс получить подарок."));
    }

    private Material ChanceMaterial(TMP_Text label)
    {
        if (chanceMaterial) return chanceMaterial;
        chanceMaterial = new Material(label.fontSharedMaterial) { name = "Frosted gold lettering" };
        chanceMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(77, 43, 73, 255));
        chanceMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, .28f);
        chanceMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, .10f);
        chanceMaterial.EnableKeyword("OUTLINE_ON");
        chanceMaterial.EnableKeyword("UNDERLAY_ON");
        chanceMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, new Color32(255, 187, 68, 230));
        chanceMaterial.SetFloat(ShaderUtilities.ID_UnderlayDilate, .54f);
        chanceMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .76f);
        return chanceMaterial;
    }

    private void OnDestroy()
    {
        if (chanceMaterial) Destroy(chanceMaterial);
        if (glowMaterial) Destroy(glowMaterial);
    }

    private SpriteRenderer WorldSprite(string title,Sprite sprite,int layer)
    {
        var g=new GameObject(title);g.transform.SetParent(flightObjects.transform,false);
        var r=g.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sortingOrder=layer;return r;
    }
    private Vector2 Map(Vector2 world) => At(Mathf.InverseLerp(street.rig.left,street.rig.right,world.x)*866-433,world.y*8);
    private Vector2 Curve(float t)
        =>Vector2.Lerp(launch,arrival,t)+Vector2.up*(Mathf.Sin(t*Mathf.PI)*Mathf.Min(4.6f,1.35f+Mathf.Abs(arrival.x-launch.x)*.15f));
    private void Aim(Vector2 p,Vector2 screen,bool down,bool up)
    {
        int over=-1; Vector2 world=street.rig.view.ScreenToWorldPoint(screen);
        for(int i=0;i<street.homes.Length;i++)
        {
            var home=street.homes[i];
            bool onMap = Hit((RectTransform)pins[i].transform.parent.parent, screen);
            var d=world-(Vector2)home.transform.position;
            if (onMap) { over = i; break; }
            if (p.y > -142 && Mathf.Abs(d.x) < 1.6f && Mathf.Abs(d.y) < 2.4f) over = i;
        }
        if(down && (over>=0 || p.y<240)) drag=true;
        target=over;
        for(int i=0;i<street.homes.Length;i++)
        {
            street.homes[i].enabled=true;
            street.homes[i].color=new Color(1,.78f,.30f,i==target?.65f:.25f);
            bool selected = i == target;
            pins[i].color = selected ? Color.white : i == temptingHouse ? GardenUI.Gold : new Color32(255, 245, 204, 255);
            float size = selected ? 1.12f : i == temptingHouse ? 1.04f + .035f * Mathf.Sin(Time.time * 3) : 1;
            var pin = (RectTransform)pins[i].transform.parent;
            pin.localScale = Vector3.Lerp(pin.localScale, Vector3.one * size, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
        }
        if(target>=0) arrival=street.homes[target].transform.position;
        for(int i=0;i<route.Count;i++)
        {route[i].enabled=target>=0; if(target>=0) route[i].transform.position=Curve((i+1f)/(route.Count+1));}
        for(int i=0;i<mapDots.Count;i++)
        {mapDots[i].enabled=target>=0;if(target>=0) mapDots[i].rectTransform.anchoredPosition=Map(Curve((i+1f)/(mapDots.Count+1)));}
        if(up && drag)
        {
            drag=false;if(target<0)return;
            if (!street.session.Deliver(target, out delivery)) return;
            street.ClearDelivery();
            launched = true;
            step=Step.Fly;clock=0;
            NarrativeManager.PigeonLaunched();
            foreach(var dot in route) dot.enabled=false;
            chart.gameObject.SetActive(false);
            foreach(var home in street.homes) home.enabled=false;
            flying=WorldSprite("Flying courier",street.art.wingsUp,32);
            flying.transform.localScale=Vector3.one*(1.35f/street.art.wingsUp.bounds.size.y);
            flying.flipX=arrival.x<launch.x; flying.transform.position=launch;
            mail=WorldSprite("Courier's handbill",street.art.scroll,33);
            mail.transform.SetParent(flying.transform,false);mail.transform.localScale=Vector3.one*.25f;
            mail.transform.localPosition=new Vector3(0,-street.art.wingsUp.bounds.size.y*.34f);
            var flightBow=WorldSprite("Courier bow",Cloth("Bow"),34);
            flightBow.transform.SetParent(mail.transform,false);
            flightBow.transform.localPosition=Vector3.up*.11f;
            flightBow.transform.localScale=Vector3.one*(mail.sprite.bounds.size.x*.46f/flightBow.sprite.bounds.size.x);
            courier.gameObject.SetActive(false); street.sound.Play(StreetCue.Lift);
            Vector3 normal = flying.transform.localScale;
            float baseSize = normal.x;
            flying.transform.localScale = new Vector3(baseSize * 1.11f, baseSize * .83f, baseSize);
            flying.transform.DOScale(normal, .32f).SetEase(Ease.OutBack, 1.3f).SetLink(flying.gameObject);
            ShopJuice.Material(flying, launch, new Color32(224,233,239,255), .67f);
            street.Instruct(L("Pigeon post is on its way.","Голубиная почта в пути."));
        }
    }
    private void AnimateFlight()
    {
        float dt=Time.deltaTime;
        clock+=dt; flying.sprite=Mathf.Repeat(clock,.34f)<.17f?street.art.wingsUp:street.art.wingsDown;
        if(Mathf.Repeat(clock,.54f)<dt) street.sound.Play(StreetCue.Flap);
        if(step==Step.Depart)
        {
            if (mail.enabled)
            {
                float fall = Mathf.Clamp01(clock / .55f);
                mail.transform.position = Vector3.Lerp(dropStart, street.SnowAt(target), fall * fall);
                mail.transform.rotation = Quaternion.Euler(0, 0, Mathf.Lerp(0, -9, fall));
                if (fall >= 1f)
                {
                    mail.gameObject.SetActive(false);
                    mail.enabled = false;
                    street.ShowDelivery(target);
                }
            }
            flying.transform.position+=new Vector3(flying.flipX?-1.7f:1.7f,2.9f)*dt;
            if(clock>.85f) street.Close();
            return;
        }
        if (clock < LiftOffLeadIn)
        {
            float coil = Mathf.Sin(clock / LiftOffLeadIn * Mathf.PI);
            flying.transform.position = (Vector3)launch + Vector3.down * (.13f * coil);
            return;
        }
        float t=Mathf.Clamp01((clock-LiftOffLeadIn)/(1.15f+Vector2.Distance(launch,arrival)*.065f));
        Vector2 pos=Curve(Mathf.SmoothStep(0,1,t));
        flying.transform.position=pos;
        street.rig.MoveTo(Mathf.Lerp(street.rig.transform.position.x,pos.x,1-Mathf.Exp(-5*dt)));
        if(t<1)return;
        dropStart = mail.transform.position;
        mail.transform.SetParent(flightObjects.transform, true);
        mail.transform.localScale = Vector3.one * (.38f / mail.sprite.bounds.size.y);
        if(delivery==DeliveryOutcome.Delivered) ShopJuice.Sparkle(street.homes[target], arrival);
        street.ShowDeliveryResult(OutcomeText(delivery));
        step=Step.Depart;clock=0;
    }
    private static string OutcomeText(DeliveryOutcome outcome)=>outcome switch {
        DeliveryOutcome.Delivered=>L("Your advertisement has landed. Literally.","Ваша реклама приземлилась. В буквальном смысле."),
        DeliveryOutcome.Complaint when Flights == 2 => L("The flyer arrived. Let's check the shop!", "Листовка доставлена. Заглянем в лавку!"),
        DeliveryOutcome.Complaint=>L("Someone is extremely unhappy with your marketing strategy.","Кто-то крайне недоволен вашей рекламной стратегией."),
        _=>L("A customer is on the way with a surprise.", "В лавку идёт покупатель с сюрпризом.")};
    public void Cancel()
    {
        if(step==Step.Closed)return;
        foreach(var home in street.homes) home.enabled=false;
        if(courier) courier.gameObject.SetActive(!launched);
        if (launched) street.ShowDelivery(target);
        if(flightObjects) Destroy(flightObjects);
        route.Clear();pins.Clear();mapDots.Clear();
        step=Step.Closed;drag=false;
    }
}
