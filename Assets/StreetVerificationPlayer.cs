#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static MarketingCanvas;
internal sealed class StreetVerificationPlayer : MonoBehaviour
{
    private StreetDirector d;
    private Mouse mouse;
    private static void Check(bool ok,string message){if(!ok)throw new Exception(message);Log(message);}
    private static void Log(string s)=>File.AppendAllText("Logs/MarketingQA.txt",s+"\n");
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        int pass=SessionState.GetInt("MarketingQA",0);
        if(pass!=1 && pass!=2)return;
        var g=new GameObject("Marketing QA");DontDestroyOnLoad(g);
        var driver=g.AddComponent<StreetVerificationPlayer>();driver.StartCoroutine(driver.Guarded(pass));
    }
    private IEnumerator Guarded(int pass)
    {
        yield return null;yield return null;
        if(pass==1)File.WriteAllText("Logs/MarketingQA.txt","");
        var stack=new Stack<IEnumerator>();stack.Push(pass==1?Run():ResetCheck());
        while(stack.Count>0)
        {
            var iter=stack.Peek();bool more;
            try{more=iter.MoveNext();}
            catch(Exception e){ Log("FAIL "+e);SessionState.SetInt("MarketingQA",3);EditorApplication.ExitPlaymode();yield break; }
            if(!more){stack.Pop();continue;}
            if(iter.Current is IEnumerator nested){stack.Push(nested);continue;}
            yield return iter.Current;
        }
        if(mouse!=null)InputSystem.RemoveDevice(mouse);
        SessionState.SetInt("MarketingQA",pass+1);EditorApplication.ExitPlaymode();
    }
    private IEnumerator ResetCheck()
    {
        Check(SceneNavigation.Reputation==50 && SceneNavigation.Coins==0 && MarketingSession.Waiting==0 && MarketingSession.Visit==0 &&
            !MarketingSession.Posted(0,0) && !MarketingSession.Contacted(4) && !DisplayCounter.RestorationOwned && PotionInventory.Instance.potions.Count==0,"PASS fresh Play Mode resets all session state");
        yield break;
    }
    private IEnumerator Wait(Func<bool> when,string name,float timeout=14)
    {
        float until=Time.realtimeSinceStartup+timeout;
        while(!when() && Time.realtimeSinceStartup<until)yield return null;
        Check(when(),name);
    }
    private IEnumerator ScreenPoint(Vector2 at,bool pressed)
    {
        var state=new MouseState{position=at}.WithButton(MouseButton.Left,pressed);
        InputSystem.QueueStateEvent(mouse,state);
        yield return null;
    }
    private IEnumerator Pointer(Vector2 p,bool held)=>ScreenPoint(RectTransformUtility.WorldToScreenPoint(null,d.ui.stage.TransformPoint(p)),held);
    private IEnumerator ClickWorld(Vector3 world)
    {
        Vector2 p=Camera.main.WorldToScreenPoint(world);yield return ScreenPoint(p,false);yield return ScreenPoint(p,true);yield return ScreenPoint(p,false);
    }
    private static string Stage(object workshop)=>workshop.GetType().GetField("step",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(workshop).ToString();
    private IEnumerator Run()
    {
        mouse=InputSystem.AddDevice<Mouse>(); mouse.MakeCurrent();
        GameLanguage.Select(false);
        var shop=UnityEngine.Object.FindObjectsByType<SceneNavigation>(FindObjectsSortMode.None).First(n=>n.customerSprite && n.orderText);
        var inv=PotionInventory.Instance; SceneNavigation.AddCoins(51);DisplayCounter.RestoreOrEquip();inv.AddPotion("Healing Potion"); inv.potions[0].finishTime=0;
        var inside=UnityEngine.Object.FindAnyObjectByType<StreetPassage>();
        ScreenCapture.CaptureScreenshot("Temp/shop-door-play.png");yield return null;
        yield return ClickWorld(inside.transform.position);
        yield return Wait(()=>StreetDirector.Current && !StreetPassage.Busy,"shop door opens Street");
        d=StreetDirector.Current;
        Check(d.sound.clips.All(c=>c && c.samples>100) && d.sound.GetComponents<AudioSource>().Any(s=>s.clip && s.isPlaying),"audio clips assigned and ambience playing");
        foreach(var r in SceneManager.GetSceneByName("Street").GetRootGameObjects())
            Check(!r.GetComponentsInChildren<Component>(true).Any(c=>c==null),"No missing scripts on "+r.name);
        yield return null;
        ScreenCapture.CaptureScreenshot("Temp/street-play.png");
        var keyboard=InputSystem.AddDevice<Keyboard>(); var cameraX=d.rig.transform.position.x;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D));
        yield return new WaitForSeconds(.3f);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
        Check(d.rig.transform.position.x>cameraX+.1f,"D key scrolls camera");
        InputSystem.RemoveDevice(keyboard);
        cameraX=d.rig.transform.position.x;
        yield return ScreenPoint(new Vector2(Screen.width*.995f,Screen.height*.5f),false);
        yield return new WaitForSeconds(.25f);Check(d.rig.transform.position.x>cameraX+.1f,"screen edge scrolls camera");
        cameraX=d.rig.transform.position.x;
        InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(Screen.width*.5f,Screen.height*.5f),delta=new Vector2(130,0)}.WithButton(MouseButton.Right,true));
        yield return null;Check(d.rig.transform.position.x<cameraX-.05f,"right drag pans camera");
        yield return ScreenPoint(new Vector2(Screen.width*.5f,Screen.height*.5f),false);
        d.rig.MoveTo(999);float max=d.rig.transform.position.x;
        Check(max<=27-d.rig.view.aspect*5+.01f,"camera clamps east");d.rig.MoveTo(-17.6f);
        yield return ClickWorld(d.boards[0].transform.position);
        Check(d.Modal && Stage(d.posters)=="Pick","noticeboard opens");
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
        Check(Stage(d.posters)=="Place","actual brush strokes and refills reach 80 percent");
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
        Check(!d.Modal && MarketingSession.Posted(0,0) && SceneNavigation.Reputation==53 && MarketingSession.Waiting==2,"smoothing credits 2 customers and 3 reputation");
        Check(!d.session.Post(0,0) && MarketingSession.Waiting==2 && d.boards[0].transform.Find("Handbill 0"),"used slot remains visible and cannot pay again");
        yield return ClickWorld(d.boards[0].transform.position);
        Check(d.Modal,"open again to cancel");
        yield return Pointer(At(500,292),true);yield return Pointer(At(500,292),false);
        yield return Wait(()=>!d.Modal,"Close button cancels without credit");
        Check(MarketingSession.Waiting==2 && Mathf.Abs(savedX-d.rig.transform.position.x)<.25f,"cancel leaves camera and reward intact");
        yield return null;yield return null;
        yield return ClickWorld(d.birds[0].transform.position);
        Check(Stage(d.pigeons)=="Feed","street pigeon opens");
        yield return Pointer(At(360,-170),true);yield return Pointer(At(0,-120),true);yield return Pointer(At(0,-120),false);
        yield return Wait(()=>Stage(d.pigeons)=="Catch","pigeon approaches dropped grain");
        yield return Pointer(At(-62,-56),true);yield return Pointer(At(-62,-56),false);
        yield return Wait(()=>Stage(d.pigeons)=="Roll","peck and surprise lead to rolling");
        yield return Pointer(At(-160,-130),true);yield return Pointer(At(-160,0),true);yield return Pointer(At(-160,92),true);yield return Pointer(At(-160,92),false);
        Check(Stage(d.pigeons)=="Mount","roll follows bottom edge drag");
        yield return Pointer(At(-160,90),true);yield return Pointer(At(206,-35),true);yield return Pointer(At(206,-35),false);
        Check(Stage(d.pigeons)=="Tie","scroll mounted on carrier");
        ScreenCapture.CaptureScreenshot("Temp/pigeon-tie-play.png");
        var paths=new[]{new[]{At(-125,-120),At(-112,-63),At(-64,-37),At(-12,-55),At(8,-100)},new[]{At(48,-63),At(88,-78),At(66,-114),At(8,-100)},new[]{At(-27,-133),At(-62,-116),At(-45,-88),At(8,-100),At(40,-142)}};
        yield return Pointer(paths[0][0],true);yield return Pointer(paths[0][1],true);yield return Pointer(paths[0][1],false);
        foreach(var path in paths)foreach(var p in path)yield return Pointer(p,true);
        yield return Pointer(At(40,-142),false);
        Check(Stage(d.pigeons)=="Aim","three traced loops including a release and retry");
        var pin=d.ui.stage.GetComponentsInChildren<Image>().First(i=>i.name=="Address 5");
        var point=RectTransformUtility.WorldToScreenPoint(null,pin.rectTransform.position);
        foreach(var rule in d.session.deliveries)rule.weight=rule.outcome==DeliveryOutcome.Delivered?1:0;
        yield return ScreenPoint(point,true);yield return ScreenPoint(point,false);
        yield return Wait(()=>Stage(d.pigeons)=="Fly","release selects distant home and launches flight");
        yield return Wait(()=>!d.Modal,"delivery lands and camera returns");
        Check(MarketingSession.Contacted(4) && MarketingSession.Waiting==8 && SceneNavigation.Reputation==49 && !d.session.Deliver(4,out _),"delivery credits 6, costs 4 and repeat is blocked");
        for(int i=1;i<5;i++)
        {
            foreach(var rule in d.session.deliveries)rule.weight=(int)rule.outcome==i?1:0;
            Check(d.session.Deliver(i-1,out var outcome) && (int)outcome==i && MarketingSession.Waiting==8,"failure outcome "+i+" pays no customers");
        }
        yield return ClickWorld(d.birds[0].transform.position);
        Check(d.Modal,"open pigeon activity to cancel: camera="+d.rig.transform.position+" bird="+d.birds[0].body.bounds+" active="+d.birds[0].gameObject.activeInHierarchy+" mouse="+mouse.position.ReadValue()+" stage="+Stage(d.pigeons));
        yield return Pointer(At(500,292),true);yield return Pointer(At(500,292),false);
        yield return Wait(()=>!d.Modal && MarketingSession.Waiting==8,"cancel pigeon activity with no penalty");
        yield return null;
        yield return ClickWorld(d.shop.transform.position);
        yield return Wait(()=>SceneManager.GetActiveScene().name=="WinterPotionShop" && !StreetPassage.Busy,"returned through shop door");
        Check(PotionInventory.Instance==inv && inv.potions.Count==1 && DisplayCounter.RestorationEquipped && SceneNavigation.Coins==16 && SceneNavigation.CurrentCustomer==0,"same shop, inventory, upgrade, coins and original customer");
        for(int i=0;i<3;i++){
            if(i>0){inv.AddPotion(shop.customerAI.requestedPotion);inv.potions[0].finishTime=0;}
            Check(shop.TryServePotion(inv.potions[0].id),"sell requested potion "+i);
            Check(MarketingSession.CurrentSource==(i<2?MarketingSource.NormalMarketing:MarketingSource.PigeonSpam) && shop.orderText.text.Contains(MarketingSession.Greeting()),"FIFO customer source and greeting "+i);
        }
        Log("PASS full Play Mode scenario");
    }
}
#endif