#if UNITY_EDITOR
using UnityEditor;
using static MarketingCanvas;
using UnityEditor.SceneManagement;
using UnityEngine;
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Linq;

public sealed class SessionProbe : MonoBehaviour
{
    const string Dir = "D:/PotionShop/PotionShop/Temp/Story16";
    const string Ticket = "Temp/CheckStory16";
    const string Key = "Potion.Story16.Active";
    [InitializeOnLoadMethod]
    static void Install()
    {
        EditorApplication.update += Check;
        EditorApplication.playModeStateChanged += state=>{
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Key,false)) return;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Key+"scene",""));
            SessionState.SetBool(Key,false);
        };
    }
    static double next;
    static void Check()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+1;
        if(!File.Exists(Ticket))return;
        SessionState.SetInt(Key+"pass",int.Parse(File.ReadAllText(Ticket).Trim()));
        File.Delete(Ticket);
        if(SceneManager.sceneCount!=1 || SceneManager.GetActiveScene().isDirty)return;
        SessionState.SetString(Key+"scene",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        SessionState.SetBool(Key,true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/MainMenu.unity");
        EditorApplication.EnterPlaymode();
    }
    static Mouse mouse;
    static SceneNavigation Nav => FindFirstObjectByType<SceneNavigation>();
    static PotionInventory Bag => PotionInventory.Instance;
    static void Log(string s) => File.AppendAllText(Dir + "/run.txt",s+"\n");
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartCheck()
    {
        if(!SessionState.GetBool(Key,false))return;
        Application.runInBackground=true;
        Application.targetFrameRate=55;
        Directory.CreateDirectory(Dir);
        var obj=new GameObject("Standalone checks");
        DontDestroyOnLoad(obj);
        obj.AddComponent<SessionProbe>();
    }
    float start;
    void Update() { if(Time.realtimeSinceStartup-start>235){Log("timeout");EditorApplication.ExitPlaymode();} }
    IEnumerator Start()
    {
        start=Time.realtimeSinceStartup;
        if(Pass==1)File.WriteAllText(Dir+"/run.txt","");
        Log("STAGE "+Pass);
        keys=InputSystem.AddDevice<Keyboard>();
        Log("Editor "+Screen.width+"x"+Screen.height+" "+Application.unityVersion);
        mouse=InputSystem.AddDevice<Mouse>();
        var stack=new Stack<IEnumerator>();
        stack.Push(Test());
        while(stack.Count>0) {
            var top=stack.Peek();
            bool more;
            try {more=top.MoveNext();} catch(Exception e){Log(e.ToString());break;}
            if(!more){stack.Pop();continue;}
            if(top.Current is IEnumerator nested)stack.Push(nested);
            else yield return top.Current;
        }
        if(stack.Count>0){Log("State "+SceneManager.GetActiveScene().name+" / "+Step+" / "+ChapterTwo.Progress);yield return Shot("Issue");}
        else { Log("SUCCESS stage "+Pass); if(Pass<3)File.WriteAllText(Ticket,(Pass+1).ToString()); }
        yield return new WaitForSecondsRealtime(.6f);
        EditorApplication.ExitPlaymode();
    }
    static T F<T>(object target,string field)=>(T)target.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(target);
    static void Assert(bool ok,string note) {if(!ok)throw new Exception("FAIL "+note); Log("PASS "+note);}
    static IEnumerator Wait(Func<bool> f,string note,float sec=10)
    {
        float end=Time.realtimeSinceStartup+sec;
        while(!f()&&Time.realtimeSinceStartup<end)yield return null;
        Assert(f(),note);
    }
    static IEnumerator Shot(string name){
        yield return new WaitForSecondsRealtime(.45f);
        yield return new WaitForEndOfFrame();
        var tex=ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Dir+"/"+name+".png",tex.EncodeToPNG());
        Destroy(tex);
        yield return null;yield return null;
    }
    static Vector2 W(Vector3 p) => Camera.main.WorldToScreenPoint(p);
    static Vector2 B(Component c) => W(c.GetComponent<Collider2D>().bounds.center);
    static IEnumerator Point(Vector2 pos,bool down)
    {
        mouse.MakeCurrent();
        InputSystem.QueueStateEvent(mouse,new MouseState{position=pos}.WithButton(MouseButton.Left,down));
        yield return null;
    }
    static IEnumerator Click(Vector2 pos)
    {
        yield return Point(pos,false);yield return Point(pos,true);yield return Point(pos,false);yield return null;
    }
    static IEnumerator Press(string name)
    {
        yield return null;Canvas.ForceUpdateCanvases();
        var g=GameObject.Find(name);
        if(!g)throw new Exception(name+" absent");
        var r=(RectTransform)g.transform;
        yield return Click(RectTransformUtility.WorldToScreenPoint(null,r.TransformPoint(r.rect.center)));
    }
    static IEnumerator Drag(Vector2 a,Vector2 b)
    {
        yield return Point(a,false);yield return Point(a,true);
        for(int i=1;i<=9;i++)yield return Point(Vector2.Lerp(a,b,i/9f),true);
        yield return Point(b,false); yield return null;
    }
    static IEnumerator Station()
    {
        yield return Press("BrewButton");
        yield return Wait(()=>SceneManager.GetActiveScene().name=="BrewingStation"&&!StreetFade.ChangingRoom,"Brewing station");
        yield return new WaitForSecondsRealtime(.55f);
        if(RecipeJournal.IsOpen){yield return Press("×");yield return Wait(()=>!RecipeJournal.BlocksBrewingInput,"Close journal");}
    }
    static int Pass=>SessionState.GetInt(Key+"pass",1);
    static Keyboard keys;
    static StreetDirector d;
    static string Step=>FindFirstObjectByType<NarrativeManager>() is NarrativeManager n ? F<object>(n,"step").ToString() : "none";
    static string Stage(object o)=>F<object>(o,"step").ToString();
    static IEnumerator ClickWorld(Vector3 p)=>Click(W(p));
    static IEnumerator Pointer(Vector2 p,bool held)=>Point(RectTransformUtility.WorldToScreenPoint(null,d.ui.stage.TransformPoint(p)),held);
    static IEnumerator Talk(Func<bool> done,string label)
    {
        float end=Time.realtimeSinceStartup+48;
        while(!done() && Time.realtimeSinceStartup<end){
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys,new KeyboardState(UnityEngine.InputSystem.Key.Space));yield return null;
            InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
            yield return new WaitForSecondsRealtime(.075f);
        }
        Assert(done(),label);
        yield return new WaitForSecondsRealtime(.35f);
    }
    static IEnumerator Post()
    {
        var inside=FindAnyObjectByType<StreetPassage>();
        yield return ClickWorld(inside.transform.position);
        yield return Wait(()=>StreetDirector.Current&&!StreetPassage.Busy&&Step=="Advertise","Street door");
        d=StreetDirector.Current;
        yield return Talk(()=>!NarrativeManager.InputBlocked&&!d.rig.Locked,"Street introduction");
        yield return Point(new Vector2(Screen.width*.5f,Screen.height*.5f),false);
        float initial=d.rig.transform.position.x;
        d.rig.MoveTo(d.boards[0].transform.position.x);
        yield return null;
        yield return ClickWorld(d.boards[0].transform.position);
        Assert(d.Modal && Stage(d.posters)=="Pick","noticeboard opens");
        var savedX=d.rig.transform.position.x;
        yield return Pointer(At(-372,-170),true);yield return Pointer(At(0,-166),true);yield return Pointer(At(0,-166),false);
        yield return Wait(()=>Stage(d.posters)=="Paste","paper dragged and flipped");
        yield return Pointer(At(400,-154),true);yield return Pointer(At(400,-154),false);
        for(int row=0;row<14 && Stage(d.posters)=="Paste";row++)
        {
            yield return Pointer(At(250,-197),false);
            float y=-253+row*14;
            yield return Pointer(At(-68,y),false);yield return Pointer(At(-68,y),true);
            yield return Pointer(At(0,y),true);yield return Pointer(At(68,y),true);yield return Pointer(At(68,y),false);
        }
        Assert(Stage(d.posters)=="Place","actual brush strokes and refills reach 80 percent");
        yield return Pointer(At(0,-166),true);yield return Pointer(At(-295,95),true);yield return Pointer(At(-295,95),false);
        yield return Wait(()=>Stage(d.posters)=="Smooth","sheet sticks to selected free place");
        ScreenCapture.CaptureScreenshot("Temp/poster-play.png");
        var fractions=new[]{At(-.22f,.24f),At(.2f,.08f),At(-.13f,-.17f),At(.19f,-.29f)};
        foreach(var v in fractions)
        {
            var c=At(-295,95)+Vector2.Scale(v,At(195*.79f,195));
            yield return Pointer(c-At(25,0),false);yield return Pointer(c-At(25,0),true);
            yield return Pointer(c+At(25,0),true);yield return Pointer(c-At(25,0),true);yield return Pointer(c,false);
        }
        Assert(!d.Modal && MarketingSession.Posted(0,0) && SceneNavigation.Reputation==53 && MarketingSession.Waiting==2,"smoothing credits 2 customers and 3 reputation");
        Assert(!d.session.Post(0,0) && MarketingSession.Waiting==2 && d.boards[0].transform.Find("Handbill 0"),"used slot remains visible and cannot pay again");

        yield return Wait(()=>Step=="Return","Poster brings customer");
        d.rig.MoveTo(d.shop.transform.position.x);
        yield return null;
        yield return ClickWorld(d.shop.transform.position);
        yield return Wait(()=>SceneManager.GetActiveScene().name=="WinterPotionShop"&&!StreetPassage.Busy&&Step=="Talk","Back through shop door");
        yield return Shot("FirstVisit");
        yield return ClickWorld(Nav.customerSprite.bounds.center);
        yield return Talk(()=>Step=="Brew"&&!NarrativeManager.InputBlocked,"First customer conversation");
    }
    static IEnumerator MakePotion(bool sleep)
    {
        yield return Station();
        var herb=Nav.ingredient;
        var tool=herb.grindIngredient;
        var cauldron=W(herb.grindIngredient.cauldronCollider.bounds.center);
        if(sleep){
        var flower=GameObject.Find("BlueFlower").GetComponent<IngredientSelector>();
        yield return Drag(B(flower),W(flower.processingArea.bounds.center));
        Assert(flower.IsSelected,"Select flower");
        var petals=F<List<Collider2D>>(flower,"petals");
        for(int i=0;i<5&&petals.Count>0;i++)
        {
            yield return new WaitForSecondsRealtime(.24f);
            Vector3 p=petals[0].bounds.center;
            Vector3 dir=((Vector2)(p-flower.transform.position)).normalized;
            yield return Drag(W(p),W(p+dir*.9f));
        }
        yield return new WaitForSecondsRealtime(.35f);
        Assert(flower.IsGround,"5 petals");
        yield return Drag(W(F<List<GameObject>>(flower,"pieces")[0].transform.position),cauldron);
        Assert(Nav.ingredientManager.CauldronIngredientCount==1,"Petals in liquid");
        var mushroom=GameObject.Find("PurpleMushroom").GetComponent<MushroomTear>();
        yield return Drag(B(mushroom),W(F<Collider2D>(mushroom,"processingArea").bounds.center));
        for(int i=0;i<30&&!mushroom.IsTorn;i++)yield return Click(W(mushroom.transform.position));
        Assert(mushroom.IsTorn,"Tear mushroom");
        yield return new WaitForSecondsRealtime(.4f);
        yield return Drag(W(F<List<Transform>>(mushroom,"halves")[0].GetComponent<SpriteRenderer>().bounds.center),cauldron);
        Assert(Nav.ingredientManager.IsReadyToStir(),"Sleep mixture");

        }else{
        var mortar=herb.mortarCollider.bounds.center;
        yield return Drag(B(herb),W(mortar));
        Assert(herb.IsInMortar,"Mortar");
        yield return Point(W(mortar),false);yield return Point(W(mortar),true);
        for(int i=0;i<125&&!tool.IsFinished;i++)yield return Point(W(mortar+Vector3.right*(i%2==0?-.32f:.32f)),true);
        yield return Point(W(mortar),false);
        Assert(tool.IsFinished,"Grind herb");
        yield return Drag(W(F<List<GameObject>>(tool,"herbPieces")[0].transform.position),cauldron);
        var berry=GameObject.Find("RedBerry").GetComponent<IngredientSelector>();
        yield return Drag(B(berry),W(berry.processingArea.bounds.center));
        for(int i=0;i<15&&!berry.IsGround;i++)yield return Click(W(berry.transform.position));
        Assert(berry.IsGround,"Crush berries");
        yield return Drag(W(F<List<GameObject>>(berry,"pieces")[0].transform.position),cauldron);
        Assert(Nav.ingredientManager.IsReadyToStir(),"Healing mixture");

        }
        var liquid=FindFirstObjectByType<CauldronVisuals>();
        yield return Shot("Mixture");
        var kettle=liquid.GetComponent<AudioSource>();
        Assert(kettle&&kettle.clip&&kettle.clip.name=="cauldron_bubble_loop"&&kettle.loop&&kettle.isPlaying&&kettle.volume>.05f,"Kettle loop active");
        for(int i=0;i<190&&!tool.IsPotionReady;i++){
            float a=Mathf.PI+i*.28f;
            yield return Point(W(liquid.SurfacePosition(.66f*new Vector2(Mathf.Cos(a),Mathf.Sin(a)))),i>0);
        }
        yield return Point(W(liquid.SurfaceCenter),false);
        Assert(tool.IsPotionReady,"Stir on new liquid");
        var bottle=W(herb.bottleCollider.bounds.center);
        yield return Point(bottle,false);
        float end=Time.realtimeSinceStartup+10;
        while(!herb.IsBottleFilled&&Time.realtimeSinceStartup<end)yield return Point(bottle,true);
        yield return Point(bottle,false);
        Assert(herb.IsBottleFilled,"Full bottle");
        yield return Drag(W(herb.bottleCork.GetComponent<Collider2D>().bounds.center),W(herb.corkPoint.position));
        yield return Wait(()=>herb.IsCorkSettled,"Cork");
        yield return Shot("Sealed");
        yield return Press("ReturnButton");
        yield return Wait(()=>SceneManager.GetActiveScene().name=="WinterPotionShop"&&!StreetFade.ChangingRoom,"Return to shop");

        Assert(Bag.potions.Count==1&&Bag.potions[0].Batch.Main==(sleep?AlchemyEffect.Sleep:AlchemyEffect.Healing),"Correct brew");
        if(!sleep)Assert(Bag.potions[0].hasHomegrownBerry,"Homegrown berry confirmed");
    }
    static IEnumerator Serve(bool sleep)
    {
        var brewed=Bag.potions[0];
        yield return Wait(()=>Bag.IsReady(brewed),"Infusion");
        yield return Shot("Sale");
        var vials=F<Dictionary<int,GameObject>>(FindFirstObjectByType<PotionCabinet>(),"bottles");
        var vial=vials[brewed.id].GetComponentsInChildren<SpriteRenderer>().FirstOrDefault(x=>x.enabled&&x.sprite&&x.name=="BottleLiquid");
        yield return Drag(W(vial?vial.bounds.center:vials[brewed.id].transform.position),W(Nav.customerSprite.bounds.center));

        Assert(Bag.potions.Count==0&&AlchemySession.Sales==(sleep?1:2),"Served requested potion");
        yield return Talk(()=>!NarrativeManager.InputBlocked&&!Nav.SaleInProgress&&Step=="Complete","Dialogue and chapter ending");
    }
    static IEnumerator Test()
    {
        yield return new WaitForSecondsRealtime(.6f);
        Assert(SceneManager.GetActiveScene().name=="MainMenu","Main menu");
        Assert((string)typeof(ChapterSave).GetProperty("Key",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)=="PotionShop.CampaignTest.16.u4","Private test key");
        if(Pass==1){
            yield return Press("Play Button");
            if(GameObject.Find("New Game Prompt"))yield return Press("New Game");
            yield return Wait(()=>Step=="Intro"&&Nav,"Intro started");
            yield return Shot("Opening");
            yield return Talk(()=>Step=="Outside"&&!NarrativeManager.InputBlocked,"First chapter");
            yield return Shot("Objective");
            yield return Post();
            yield return MakePotion(true);
            yield return Serve(true);
            Assert(ChapterTwo.Progress==ChapterTwo.Step.Renovate&&SceneNavigation.Coins==20,"Chapter two + 20 coins");
            yield return Shot("Renovate");
            Assert(ChapterSave.Read()?.sales==1,"Read saved progress");
        }
        else {
            Assert(GameObject.Find("Continue"),"Continue available");
            yield return Press("Continue");
            yield return Wait(()=>Step=="Complete"&&Nav&&!NarrativeManager.InputBlocked,"Resume in shop");
            yield return new WaitForSecondsRealtime(.7f);
            Assert(MarketingSession.Posted(0,0),"Poster persists");
            if(Pass==2){
                Assert(ChapterTwo.Progress==ChapterTwo.Step.Renovate&&SceneNavigation.Coins==20&&AlchemySession.Sales==1&&CustomerHistory.Active.Request.Wants==AlchemyEffect.WeightLoss,"Restore first sale and next order");
                yield return Press("Open Greenhouse");
                yield return Wait(()=>GameObject.Find("Plot 1"),"Greenhouse");
                yield return new WaitForSecondsRealtime(.35f);
                yield return Press("Улучшения");
                yield return new WaitForSecondsRealtime(.42f);
                yield return Press("ExtraPot offer/Купить");
                Assert(ChapterTwo.Progress==ChapterTwo.Step.Harvest&&SceneNavigation.Coins==2,"Buy fourth pot");
                yield return Press("Закрыть"); yield return new WaitForSecondsRealtime(.36f);
                yield return Press("RedBerry stock"); yield return Press("Plot 1");yield return Press("Plot 1");
                yield return Wait(()=>ChapterTwo.Garden.pots[0].Phase==ChapterTwo.Stage.Ripe,"Ripe berries",14);
                yield return Press("Plot 1");
                Assert(ChapterTwo.CommissionWaiting,"Commission after harvest");
                yield return Press("В лавку");
                yield return Wait(()=>!ChapterTwo.PanelOpen&&CustomerHistory.Active.GreenhouseOrder,"New commission");
                yield return Shot("Commission");
                yield return MakePotion(false);
                yield return Shot("Shelf");
                Assert(ChapterSave.Read().potions.Length==1,"Potion saved on shelf");
            }else{
                Assert(CustomerHistory.Active.GreenhouseOrder&&Bag.potions.Count==1&&Bag.potions[0].hasHomegrownBerry&&SceneNavigation.Coins==2,"Resume with homegrown potion");
                yield return Serve(false);
                Assert(ChapterTwo.Progress==ChapterTwo.Step.Complete&&SceneNavigation.Coins==37&&ChapterSave.Read().sales==2,"Chapter two complete + 35 coins");
                Assert(CustomerHistory.Active.Request.Wants==AlchemyEffect.WeightLoss,"Restored waiting customer");
                yield return Shot("Final");
                Log("CAMPAIGN COMPLETE");
            }
        }
    }
}
#endif
