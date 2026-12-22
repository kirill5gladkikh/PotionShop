using UnityEngine;

public enum StreetCue { Paper, Turn, Dip, Brush, Stick, Smooth, Bubble, Coo, Grain, Peck, Feather, Roll, Twine, Bow, Flap, Lift, Door, Wind, Town }

public sealed class StreetAudio : MonoBehaviour
{
    public AudioClip[] clips;
    public static AudioClip doorClip;
    private AudioSource effects, motion;
    private StreetCue stroke;
    private float motionUntil, nextCoo;
    private readonly float[] last = new float[19];

    private AudioSource Channel() { var s=gameObject.AddComponent<AudioSource>(); s.playOnAwake=false; return s; }
    private void Awake()
    {
        effects=Channel(); motion=Channel(); motion.loop=true; motion.volume=0;
        Ambience(StreetCue.Wind,.075f); Ambience(StreetCue.Town,.038f);
        nextCoo=Time.time+4;
    }
    private void Ambience(StreetCue cue,float volume)
    {
        var source=Channel(); source.clip=clips[(int)cue]; source.loop=true; source.volume=volume; source.Play();
    }
    public void Play(StreetCue cue)
    {
        int i=(int)cue;
        if (Time.unscaledTime-last[i]<.14f) return;
        last[i]=Time.unscaledTime;
        effects.pitch=Random.Range(.92f,1.07f); effects.PlayOneShot(clips[i],Random.Range(.22f,.32f));
    }
    public void Stroke(StreetCue cue)
    {
        if (stroke!=cue || !motion.isPlaying)
        {
            stroke=cue; motion.clip=clips[(int)cue]; motion.pitch=Random.Range(.94f,1.05f); motion.Play();
        }
        motionUntil=Time.unscaledTime+.07f;
    }
    public void Quiet() => motionUntil=0;
    private void Update()
    {
        float target=Time.unscaledTime<motionUntil?.26f:0;
        motion.volume=Mathf.MoveTowards(motion.volume,target,Time.unscaledDeltaTime*2.3f);
        if (target==0 && motion.volume==0 && motion.isPlaying) motion.Stop();
        if (Time.time>nextCoo)
        {
            Play(StreetCue.Coo); nextCoo=Time.time+Random.Range(8f,16f);
        }
    }
    public static void PlayDoor(GameObject owner)
    {
        if (!doorClip) return;
        if (!owner.TryGetComponent<AudioSource>(out var source)) source=owner.AddComponent<AudioSource>();
        source.pitch=Random.Range(.9f,1.04f); source.PlayOneShot(doorClip,.36f);
    }
}