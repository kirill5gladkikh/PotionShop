using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MarketingCanvas : MonoBehaviour
{
    public StreetArt art;
    public RectTransform stage;
    public static readonly Color Cream=new Color32(255,236,197,255);
    public static readonly Color Ink=new Color32(35,43,44,245);
    public static readonly Color Gold=new Color32(218,173,95,255);
    private static Sprite glow;
    public static Sprite Glow
    {
        get
        {
            if (glow) return glow;
            var tex=new Texture2D(64,64,TextureFormat.RGBA32,false);
            var data=new Color32[4096];
            for (int y=0;y<64;y++) for (int x=0;x<64;x++)
            {
                float r=Vector2.Distance(new Vector2(x+.5f,y+.5f),Vector2.one*32)/32;
                data[y*64+x]=new Color(1,1,1,1-Mathf.SmoothStep(0,1,r));
            }
            tex.SetPixels32(data); tex.Apply(false,true);
            return glow=Sprite.Create(tex,new Rect(0,0,64,64),Vector2.one*.5f,64);
        }
    }
    public Vector2 Point(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(stage,screen,null,out var p); return p;
    }
    public static Vector2 At(float x,float y)=>new Vector2(x,y);
    public Image Pic(Transform parent,string name,Sprite sprite,Vector2 pos,Vector2 size)
        => ShopUi.Image(parent,name,size,pos,Color.white,sprite);
    public Image Fill(Transform parent,string name,Vector2 pos,Vector2 size,Color color)
        => ShopUi.Image(parent,name,size,pos,color);
    public TMP_Text Label(Transform parent,string value,Vector2 pos,Vector2 size,float points,Color color)
    {
        var t=ShopUi.Text(parent,value,size,pos,points,color); t.font=art.font;
        t.enableAutoSizing=true; t.fontSizeMin=12; t.fontSizeMax=points;
        t.richText=false; return t;
    }
    public TMP_Text Plaque(Transform parent,string name,Vector2 pos,Vector2 size,float points)
    {
        var border=Fill(parent,name,pos,size,Gold);
        var panel=Fill(border.transform,"Walnut",Vector2.zero,size-Vector2.one*3,Ink);
        return Label(panel.transform,"",Vector2.zero,size-new Vector2(16,6),points,Cream);
    }
    public Image Flyer(Transform parent,Vector2 pos,Vector2 size)
    {
        var img=Pic(parent,"Printed handbill",art.flyer,pos,size);
        var print = ShopUi.Rect(img.transform, "Handbill print", size, Vector2.zero);
        Label(print, MarketingSession.L("Potion Shop — Magical Potions for Everyone!","Лавка зелий — волшебные зелья для всех!"),
            new Vector2(0,-size.y*.23f),new Vector2(size.x*.8f,size.y*.29f),size.y*.105f,new Color32(75,48,31,255));
        return img;
    }
    public static bool Hit(RectTransform r,Vector2 screen) => RectTransformUtility.RectangleContainsScreenPoint(r,screen,null);
}
