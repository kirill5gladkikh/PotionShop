using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

public static class StreetSceneBuilder
{
    private const string StreetPath="Assets/Scenes/Street.unity";
    private const string ShopPath="Assets/Scenes/WinterPotionShop.unity";
    private static StreetArt art;
    private static Sprite Art(string name)=>AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Marketing/Art/"+name+".png");
    private static AudioClip Clip(StreetCue cue)=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Marketing/Audio/"+cue+".wav");
    private static SpriteRenderer Sprite(string name, Sprite frame,float x,float y,float width,float height,int order,Transform parent=null)
    {
        if(!frame) throw new InvalidOperationException("Missing sprite for "+name);
        var go=new GameObject(name); if(parent) go.transform.SetParent(parent,false);
        go.transform.localPosition=new Vector3(x,y,0);
        var r=go.AddComponent<SpriteRenderer>(); r.sprite=frame; r.sortingOrder=order;
        go.transform.localScale=new Vector3(width/frame.bounds.size.x,height/frame.bounds.size.y,1);return r;
    }
    private static StreetPassage Door(float x,float y,float height,bool inside)
    {
        var frame=inside?AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Followup/PoorDoor.png"):art.door;
        if(!frame && inside) frame=Art("InteriorDoor");
        float width=height*frame.bounds.size.x/frame.bounds.size.y;
        var r=Sprite(inside?"Street door":"Apothecary entrance",frame,x,y,width,height,inside?0:3);
        var pass=r.gameObject.AddComponent<StreetPassage>(); pass.inside=inside;pass.door=r;pass.sound=Clip(StreetCue.Door);return pass;
    }

    [MenuItem("Tools/Potion Shop/Build street and marketing")]
    public static void Build()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        AssetDatabase.Refresh();
        const string artPath="Assets/Marketing/StreetArt.asset";
        art=AssetDatabase.LoadAssetAtPath<StreetArt>(artPath);
        if(!art){art=ScriptableObject.CreateInstance<StreetArt>(); AssetDatabase.CreateAsset(art,artPath);}
        foreach(var field in typeof(StreetArt).GetFields())
        {
            if(field.FieldType!=typeof(Sprite) || field.GetValue(art) is Sprite assigned && assigned) continue;
            string name=char.ToUpperInvariant(field.Name[0])+field.Name.Substring(1);
            var frame=Art(name); if(!frame) throw new Exception("Missing "+name);field.SetValue(art,frame);
        }
        art.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Alegreya SemiBold SDF.asset");
        EditorUtility.SetDirty(art);
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var go=new GameObject("Street marketing");
        var director=go.AddComponent<StreetDirector>();director.art=art;director.session=go.AddComponent<MarketingSession>();
        director.sound=go.AddComponent<StreetAudio>();director.sound.clips=Enum.GetValues(typeof(StreetCue)).Cast<StreetCue>().Select(Clip).ToArray();
        if(director.sound.clips.Any(x=>!x)) throw new Exception("Missing audio");
        director.posters=go.AddComponent<PosterWorkshop>();director.pigeons=go.AddComponent<PigeonWorkshop>();
        var cam=new GameObject("Street camera",typeof(Camera),typeof(AudioListener));
        cam.tag="MainCamera";cam.transform.position=new Vector3(-17.6f,0,-10);
        var camera=cam.GetComponent<Camera>(); camera.orthographic=true;camera.orthographicSize=5f;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color32(61,64,88,255);
        var rig=cam.AddComponent<StreetCamera>();rig.view=camera; director.rig=rig;
        var light=new GameObject("Soft winter light").AddComponent<Light2D>();light.lightType=Light2D.LightType.Global;
        var scenery=new GameObject("Painted facades").transform;
        Sprite("Apothecary and west residences",art.lane,-13.525f,0,27.05f,10.2f,0,scenery);
        Sprite("Eastern residences",art.eastLane,13.525f,0,27.05f,10.2f,0,scenery);
        director.shop=Door(-19.84f,-1.64f,3.65f,false);
        var lamps=new List<Transform>();
        foreach(float x in new[]{-24f,-3f,18f})
            lamps.Add(Sprite("Snowy spruce bough",art.pine,x,4.8f,3.4f,2.2f,12,scenery).transform);
        rig.foreground=lamps.ToArray();
        director.boards=new SpriteRenderer[3];
        float[] boardX={-15.3f,1.55f,18.7f};
        float boardWidth=3.1f*art.noticeboard.rect.width/art.noticeboard.rect.height;
        for(int i=0;i<3;i++) director.boards[i]=Sprite("Noticeboard "+(i+1),art.noticeboard,boardX[i],-2.25f,boardWidth,3.1f,7);
        float[] addresses={-16.5f,-11.5f,-6f,4.7f,12.8f,22.8f};
        var glow=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Marketing/Art/Light.png");
        director.homes=new SpriteRenderer[addresses.Length];
        for(int i=0;i<addresses.Length;i++)
        { var h=Sprite("Residential address "+(i+1),glow,addresses[i],.35f,3.2f,4.5f,4);h.enabled=false;director.homes[i]=h; }
        director.birds=new StreetBird[3];
        float[] birdX={-18f,4.6f,21.5f};
        for(int i=0;i<3;i++)
        {
            var bird=new GameObject("Pigeon "+(i+1)).AddComponent<StreetBird>();
            bird.transform.position=new Vector3(birdX[i],-3.9f,0);bird.art=art;
            bird.body=Sprite("Feathered courier",art.pigeon,0,0,1.06f,1,11,bird.transform);
            bird.eyelid=Sprite("Eyelid",glow,0,0,.19f,.11f,12,bird.body.transform);
            bird.eyelid.color=new Color32(114,105,122,255);bird.eyelid.enabled=false;director.birds[i]=bird;
        }
        Snow(glow);
        var canvas=new GameObject("Street interface",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1200,675);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        director.ui=canvas.AddComponent<MarketingCanvas>();director.ui.art=art;
        director.ui.stage=ShopUi.Rect(canvas.transform,"Activity layout",new Vector2(1200,675),Vector2.zero);
        var events=new GameObject("EventSystem",typeof(EventSystem));events.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        EditorSceneManager.SaveScene(scene,StreetPath);
        var shop=EditorSceneManager.OpenScene(ShopPath);
        if(!UnityEngine.Object.FindAnyObjectByType<StreetPassage>()) Door(.85f,.18f,5.55f,true);
        EditorSceneManager.SaveScene(shop);
        var scenes=EditorBuildSettings.scenes.Where(s=>s.path!=StreetPath).ToList();
        scenes.Add(new EditorBuildSettingsScene(StreetPath,true));EditorBuildSettings.scenes=scenes.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("Street scene, shop doorway and build list ready.");
    }
    private static void Snow(Sprite glow)
    {
        var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Marketing/Snow.mat");
        if(!mat){ mat=new Material(Shader.Find("Sprites/Default"));AssetDatabase.CreateAsset(mat,"Assets/Marketing/Snow.mat"); }
        mat.mainTexture=glow.texture;EditorUtility.SetDirty(mat);
        var go=new GameObject("Drifting snow");go.transform.position=new Vector3(0,5.6f,0);
        var ps=go.AddComponent<ParticleSystem>();var main=ps.main;
        main.startSpeed=0;main.startLifetime=15;main.startSize=new ParticleSystem.MinMaxCurve(.035f,.11f);
        main.startColor=new Color(.95f,.96f,1,.72f);main.maxParticles=750;main.prewarm=true;
        var emission=ps.emission;emission.rateOverTime=48;
        var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(57,.2f,.1f);
        var velocity=ps.velocityOverLifetime;velocity.enabled=true;
        velocity.x=new ParticleSystem.MinMaxCurve(.10f,.27f);velocity.y=new ParticleSystem.MinMaxCurve(-.94f,-.72f);
        velocity.z=new ParticleSystem.MinMaxCurve(0,0);
        var r=go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial=mat;r.sortingOrder=20;
    }
}
