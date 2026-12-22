using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static MarketingCanvas;
using static MarketingSession;

public sealed class PosterWorkshop : MonoBehaviour
{
    private enum Step { Closed, Pick, Flip, Paste, Place, Press, Smooth, Full }
    private Step step;
    private StreetDirector street;
    private RectTransform root;
    private Image paper, brush, jar, shine, guide, deskOutline;
    private Outline brushEdge, stackEdge;
    private TMP_Text meter;
    private readonly List<Image> creases=new();
    private readonly List<Vector2> targets=new();
    private readonly List<Image> halos=new();
    private static readonly Vector2 desk=new(0,-166), size=new(166,212), stack=new(-372,-170), holder=new(400,-154);
    private bool dragging, holdingBrush;
    private Vector2 previous, offset;
    private int board, destination, painted;
    private float ink, time;
    private const int W=48,H=64;
    private Texture2D wet;
    private Sprite film;
    private readonly Color32[] coverage=new Color32[W*H];

    public void Begin(StreetDirector director, RectTransform parent,int id)
    {
        street=director; root=parent; board=id; step=Step.Pick;
        street.Backdrop(root,street.art.workbench);
        var ui=street.ui;
        int slots=street.session.slotsPerBoard;
        for(int i=0;i<slots;i++)
        {
            Vector2 center=At(((i+.5f)/slots-.5f)*885,95); targets.Add(center);
            Vector2 area=SlotSize();
            if(Posted(board,i)) ui.Flyer(root,center,area);
            var halo=ui.Pic(root,"Placement glow",Glow,center,area*1.55f);
            halo.color=new Color(1,.83f,.43f,0); halos.Add(halo);
        }
        if(targets.TrueForAll(p=>Posted(board,targets.IndexOf(p))))
        {
            step=Step.Full; street.Instruct(L("This board is full. Try another along the lane.","На этой доске нет места. Поищите другую на улице."));return;
        }
        NarrativeManager.PosterStarted();
        guide=ui.Pic(root,"Next step",Glow,stack,size*2);
        guide.preserveAspect=false;
        deskOutline=ui.Pic(root,"Handbill destination",street.art.reverse,desk,size);
        deskOutline.color=new Color(1f,.96f,.71f,.46f);
        stackEdge=GuideEdge(ui.Pic(root,"Spare sheets",street.art.reverse,stack+At(-9,-5),size));
        paper=ui.Flyer(root,stack,size);
        jar=ui.Pic(root,"Paste pot",street.art.paste,At(250,-197),At(110,110));
        brush=ui.Pic(root,"Paste brush",street.art.brush,holder,At(94,130));
        brushEdge=GuideEdge(brush);
        meter=ui.Plaque(root,"Paste coverage",At(0,-305),At(370,37),20);
        meter.transform.parent.parent.gameObject.SetActive(false);
        UpdateGuide();
        street.Instruct(L("Drag a handbill from the stack to the middle of the table.","Перетащите листовку из стопки на середину стола."));
    }
    private Vector2 SlotSize()
    {
        float h=Mathf.Min(195,840f/Mathf.Max(1,street.session.slotsPerBoard)/.79f);
        return At(h*.79f,h);
    }
    private void Update()
    {
        if(step==Step.Closed || step==Step.Full || Mouse.current==null) return;
        var mouse=Mouse.current; var screen=mouse.position.ReadValue(); var p=street.ui.Point(screen);
        bool down=mouse.leftButton.wasPressedThisFrame, up=mouse.leftButton.wasReleasedThisFrame;
        float movement=(p-previous).magnitude;
        switch(step)
        {
            case Step.Pick:
            case Step.Place:
                if(down && Hit(paper.rectTransform,screen))
                { dragging=true; offset=paper.rectTransform.anchoredPosition-p; street.sound.Play(StreetCue.Paper); }
                if(dragging)
                {
                    paper.rectTransform.anchoredPosition=p+offset;
                    float tilt = Mathf.Clamp((p.x - previous.x)*-.16f,-8,8);
                    paper.rectTransform.localRotation=Quaternion.Slerp(paper.rectTransform.localRotation,
                        Quaternion.Euler(0,0,tilt),Time.unscaledDeltaTime*13);
                }
                int slot=Nearest(paper.rectTransform.anchoredPosition);
                if(step==Step.Place)
                    for(int i=0;i<halos.Count;i++) halos[i].color=new Color(1,.82f,.43f,i==slot?.85f:0);
                if(up && dragging)
                {
                    dragging=false;
                    paper.rectTransform.localRotation=Quaternion.identity;
                    if(step==Step.Pick && Vector2.Distance(p,desk)<160)
                    {
                        paper.rectTransform.anchoredPosition=desk; time=0; step=Step.Flip; street.sound.Play(StreetCue.Turn);
                    }
                    else if(step==Step.Place && slot>=0) Attach(slot);
                    else paper.rectTransform.anchoredPosition=step==Step.Pick?stack:desk;
                }
                break;
            case Step.Flip:
                time+=Time.deltaTime*3.4f;
                paper.transform.localScale=At(Mathf.Max(.025f,Mathf.Abs(Mathf.Cos(Mathf.PI*time))),1);
                if(time>=.5f && paper.transform.GetChild(0).gameObject.activeSelf) SetFace(false);
                if(time>=1) { paper.transform.localScale=Vector3.one; StartPaste(); }
                break;
            case Step.Paste:
                if(down && Hit(brush.rectTransform,screen)) holdingBrush=true;
                if(holdingBrush)
                {
                    brush.rectTransform.anchoredPosition=p+At(31,45);
                    brush.rectTransform.localRotation=Quaternion.Slerp(brush.rectTransform.localRotation, Quaternion.Euler(0,0,Mathf.Clamp((p.x-previous.x)*-.25f,-13,13)), Time.unscaledDeltaTime*16);
                    if(Hit(jar.rectTransform,screen) && ink<.97f)
                    { ink=1; street.sound.Play(StreetCue.Dip); }
                    if(mouse.leftButton.isPressed && movement>.1f && ink>0)
                        Paint(previous,p);
                }
                break;
            case Step.Press:
                time+=Time.deltaTime*4;

                if(time>=1) { step=Step.Smooth; paper.transform.localScale=Vector3.one; }
                break;
            case Step.Smooth:
                if(mouse.leftButton.isPressed && movement>.2f) Rub(previous,p);
                break;
        }
        if(step!=Step.Closed) UpdateGuide();
        previous=p;
    }
    private static Outline GuideEdge(Image item)
    {
        var edge=item.gameObject.AddComponent<Outline>();
        edge.effectColor=new Color(1f,.92f,.48f,.94f);
        edge.effectDistance=At(2.4f,-2.4f);
        return edge;
    }
    private void UpdateGuide()
    {
        bool pick=step==Step.Pick;
        bool showBrush=step==Step.Paste && !holdingBrush;
        stackEdge.enabled=pick && !dragging;
        brushEdge.enabled = false;
        deskOutline.enabled=pick && dragging;
        guide.enabled=pick || showBrush;
        if(guide.enabled)
        {
            guide.rectTransform.anchoredPosition=pick ? (dragging ? desk : stack) : holder;
            guide.rectTransform.sizeDelta=pick ? size*2.15f : At(205,205);
            guide.color=new Color(1,.9f,.42f,.78f+.18f*Mathf.Sin(Time.unscaledTime*4));
        }

        bool dry=step==Step.Paste && holdingBrush && ink<=0;
        jar.rectTransform.localRotation=Quaternion.Euler(0,0,dry ? 4f*Mathf.Sin(Time.unscaledTime*5) : 0);
    }

    private int Nearest(Vector2 point)
    {
        for(int i=0;i<targets.Count;i++)
        {
            var delta=point-targets[i]; var reach=SlotSize()*.7f;
            if(!Posted(board,i) && Mathf.Abs(delta.x)<reach.x && Mathf.Abs(delta.y)<reach.y) return i;
        }
        return -1;
    }
    private void SetFace(bool front)
    {
        paper.sprite=front?street.art.flyer:street.art.reverse;
        paper.transform.GetChild(0).gameObject.SetActive(front);
    }
    private void StartPaste()
    {
        step=Step.Paste;
        street.Instruct(L("Pick up the brush, dip the tip in paste, then hold and sweep over the paper.","Возьмите кисть, окуните кончик в клей и водите по бумаге с зажатой кнопкой."));
        wet=new Texture2D(W,H,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        System.Array.Clear(coverage,0,coverage.Length); painted=0; ink=0;
        wet.SetPixels32(coverage); wet.Apply();
        film=Sprite.Create(wet,new Rect(0,0,W,H),Vector2.one*.5f);
        shine=street.ui.Pic(paper.transform,"Wet paste",film,Vector2.zero,size*.88f); shine.preserveAspect=false;
        meter.transform.parent.parent.gameObject.SetActive(true); UpdateMeter();
    }
    private void UpdateMeter()
    {
        meter.text=L("Coverage","Покрытие")+" "+Mathf.RoundToInt(100f*painted/(W*H))+"%   ·   "+L("Brush","Кисть")+" "+Mathf.CeilToInt(ink*100)+"%";
    }
    private void Paint(Vector2 from, Vector2 to)
    {
        Vector2 surface=size*.88f;
        var area=new Rect(desk-surface*.5f,surface);
        if(!area.Contains(to)) return;
        if(!area.Contains(from)) from=to;
        int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(from,to)/6));
        bool changed=false;
        for(int s=1;s<=steps && ink>0;s++)
        {
            var p=Vector2.Lerp(from,to,(float)s/steps);
            int cx=Mathf.FloorToInt((p.x-area.x)/area.width*W), cy=Mathf.FloorToInt((p.y-area.y)/area.height*H);
            for(int y=Mathf.Max(0,cy-6);y<=Mathf.Min(H-1,cy+6);y++)
            for(int x=Mathf.Max(0,cx-6);x<=Mathf.Min(W-1,cx+6);x++)
            {
                int d=(y-cy)*(y-cy)+(x-cx)*(x-cx); if(d>36) continue;
                int i=y*W+x; if(coverage[i].a==0) { painted++; ink=Mathf.Max(0,ink-1f/1150); }
                byte alpha=(byte)Mathf.Max(coverage[i].a,75+(36-d)*2);
                if(alpha==coverage[i].a) continue;
                changed=true;
                coverage[i]=new Color32(193,224,226,alpha);
            }
        }
        if(changed) { wet.SetPixels32(coverage); wet.Apply(); UpdateMeter(); }
        street.sound.Stroke(StreetCue.Brush);
        if(painted<W*H*.80f) return;
        step=Step.Place; holdingBrush=false; brush.rectTransform.anchoredPosition=holder; brush.rectTransform.localRotation=Quaternion.identity;
        meter.transform.parent.parent.gameObject.SetActive(false);
        street.Instruct(L("Lift the pasted sheet and release it over a free place on the board.","Перетащите лист на свободное место доски и отпустите."));
    }
    private void Attach(int slot)
    {
        destination=slot; step=Step.Press; time=0;
        foreach(var halo in halos) halo.enabled=false;
        shine.enabled=false; SetFace(true); paper.rectTransform.anchoredPosition=targets[slot];
        paper.rectTransform.localScale=Vector3.one; paper.rectTransform.sizeDelta=SlotSize();
        ShopJuice.Press(paper.rectTransform, new Vector3(1.045f, .93f, 1));
        street.sound.Play(StreetCue.Stick);
        var positions=new[]{At(-.22f,.24f),At(.2f,.08f),At(-.13f,-.17f),At(.19f,-.29f)};
        for(int i=0;i<positions.Length;i++)
        {
            var crease=street.ui.Pic(paper.transform,"Air pocket",Glow,Vector2.Scale(positions[i],SlotSize()),i%2==0?At(56,13):At(29,22));
            crease.preserveAspect=false; crease.color=new Color(.30f,.19f,.11f,.75f); crease.transform.localRotation=Quaternion.Euler(0,0,i*23-19);
            var ridge=street.ui.Pic(crease.transform,"Raised edge",Glow,At(0,3),crease.rectTransform.sizeDelta*.85f);
            ridge.preserveAspect=false; ridge.color=new Color(1,.95f,.76f,.8f); creases.Add(crease);
        }
        street.Instruct(L("Hold and rub out each raised crease and air pocket.","Зажмите кнопку и разгладьте складки и пузыри на листе."));
    }
    private void Rub(Vector2 a,Vector2 b)
    {
        for(int i=creases.Count-1;i>=0;i--)
        {
            var c=creases[i]; Vector2 center=targets[destination]+c.rectTransform.anchoredPosition;
            Vector2 delta=b-a;
            float u=Mathf.Clamp01(Vector2.Dot(center-a,delta)/Mathf.Max(.01f,delta.sqrMagnitude));
            if(Vector2.Distance(a+delta*u,center)>26) continue;
            street.sound.Stroke(StreetCue.Smooth);
            float scale=c.transform.localScale.x-Mathf.Min(delta.magnitude,48)*.018f;
            if(scale>.14f) c.transform.localScale=Vector3.one*scale;
            else { c.gameObject.SetActive(false); creases.RemoveAt(i); street.sound.Play(StreetCue.Bubble); }
        }
        if(creases.Count>0) return;
        bool credited=street.session.Post(board,destination);
        street.Close();
        if(credited) ShopJuice.Sparkle(street.boards[board], street.boards[board].bounds.center);
        if(credited) street.Notify(L("Handbill posted. One customer is on the way.",
            "Объявление размещено. Один покупатель идёт в лавку."));
    }
    public void Cancel()
    {
        step=Step.Closed; dragging=holdingBrush=false; creases.Clear(); halos.Clear(); targets.Clear();
        if(film) Destroy(film); if(wet) Destroy(wet);
    }
}
