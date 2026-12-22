using UnityEngine;

public sealed class StreetBird : MonoBehaviour
{
    public StreetArt art;
    public SpriteRenderer body, eyelid;
    public float range = .75f;
    private Vector3 origin, scale;
    private float phase;
    private void Awake() { origin=transform.position; scale=body.transform.localScale; phase=Random.value*18; }
    private void Update()
    {
        if (NarrativeManager.InputBlocked || (StreetDirector.Current && StreetDirector.Current.Modal)) return;
        phase+=Time.deltaTime;
        float t=phase, beat=Mathf.Repeat(t,8);
        float walk=Mathf.Sin(t*.48f);
        transform.position=origin+new Vector3(walk*range,Mathf.Abs(Mathf.Sin(t*6))*.025f,0);
        body.flipX=Mathf.Cos(t*.48f)<0;
        body.sprite=beat>4 && beat<5.7f && Mathf.Sin(t*8)>-.25f ? art.peck : art.pigeon;
        float shake=beat>6.4f && beat<6.8f ? Mathf.Sin(t*52)*4 : 0;
        body.transform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(t*2)*2+shake);
        body.transform.localScale=scale*(1+Mathf.Sin(t*3)*.012f);
        if(eyelid)
        {
            eyelid.enabled=body.sprite==art.pigeon && Mathf.Repeat(t,3.3f)<.15f;
            var b=body.sprite.bounds; var pos=eyelid.transform.localPosition;
            pos.x=(body.flipX?-1:1)*b.size.x*.30f; pos.y=b.size.y*.39f; eyelid.transform.localPosition=pos;
        }
    }

    internal void FaceCamera(float cameraX)
    {
        body.sprite = art.pigeon;
        body.flipX = cameraX < transform.position.x;
        if (eyelid) eyelid.enabled = false;
    }
}

