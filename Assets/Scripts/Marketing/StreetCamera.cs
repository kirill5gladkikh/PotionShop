using UnityEngine;
using UnityEngine.InputSystem;

public sealed class StreetCamera : MonoBehaviour
{
    public float left = -27, right = 27, speed = 9;
    public Camera view;
    public Transform[] foreground;
    private Vector3[] origins;
    private float velocity, startX;
    public bool Locked { get; private set; }
    private float HalfWidth => Mathf.Min((right-left)*.5f, view.orthographicSize * view.aspect);

    private void Awake()
    {
        startX=transform.position.x; origins=new Vector3[foreground.Length];
        for (int i=0;i<origins.Length;i++) origins[i]=foreground[i].position;
        MoveTo(startX);
    }
    public void Lock(bool value) { Locked=value; velocity=0; }
    public void MoveTo(float x)
    {
        var p=transform.position; p.x=Mathf.Clamp(x,left+HalfWidth,right-HalfWidth); transform.position=p;
        if (origins==null) return;
        for (int i=0;i<origins.Length;i++) foreground[i].position=origins[i]+Vector3.left*((p.x-startX)*.075f);
    }
    private void Update()
    {
        if (Locked || StreetPassage.Busy || NarrativeManager.InputBlocked || Mouse.current==null) return;
        var mouse=Mouse.current; var keys=Keyboard.current;
        float x=mouse.position.ReadValue().x/Mathf.Max(1,Screen.width);
        float direction=x>=0 && x<.08f ? -Mathf.InverseLerp(.08f,0,x) : x<=1 && x>.92f ? Mathf.InverseLerp(.92f,1,x) : 0;
        if(keys!=null && (keys.aKey.isPressed || keys.dKey.isPressed))
            direction=(keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0);
        if(mouse.rightButton.isPressed)
        {
            velocity=0;
            MoveTo(transform.position.x-mouse.delta.ReadValue().x*view.orthographicSize*2/Mathf.Max(1,Screen.height)); return;
        }
        velocity=Mathf.MoveTowards(velocity,direction*speed,Time.deltaTime*speed*4);
        MoveTo(transform.position.x+velocity*Time.deltaTime);
    }
}
