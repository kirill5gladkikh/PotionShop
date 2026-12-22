using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

internal sealed class PotionMusic : MonoBehaviour
{
    private AudioSource channel;
    private AudioClip[] shopTracks;
    private AudioClip streetTrack;
    private int shopIndex, shopSample;
    private string zone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var owner = new GameObject("Potion Shop Music");
        DontDestroyOnLoad(owner);
        owner.AddComponent<PotionMusic>();
    }

    private void Awake()
    {
        channel = gameObject.AddComponent<AudioSource>();
        channel.playOnAwake = false;
        channel.volume = .16f;
        shopTracks = new[] { LoadTrack("ShopTheme"), LoadTrack("ShopKettle") };
        streetTrack = LoadTrack("StreetInn");
    }

    private static AudioClip LoadTrack(string name) => Resources.Load<AudioClip>("PotionMedia/" + name);

    private void Update()
    {
        string scene = SceneManager.GetActiveScene().name;
        string next = scene == "Street" ? "street" :
            (scene == "WinterPotionShop" || scene == "BrewingStation") && !NarrativeManager.IntroPending ? "shop" : "";
        if (zone != next)
        {
            if (zone == "shop" && channel.isPlaying) shopSample = channel.timeSamples;
            channel.Stop();
            zone = next;
            channel.loop = zone == "street";
            channel.clip = zone == "street" ? streetTrack : zone == "shop" ? shopTracks[shopIndex] : null;
            if (!channel.clip) return;
            if (zone == "shop") channel.timeSamples = Mathf.Clamp(shopSample, 0, channel.clip.samples - 1);
            channel.Play();
        }
        else if (zone == "shop" && !channel.isPlaying && channel.clip)
        {
            shopIndex = 1 - shopIndex;
            shopSample = 0;
            channel.clip = shopTracks[shopIndex];
            if (channel.clip) channel.Play();
        }
    }

    internal static IEnumerator PlayIntro(System.Func<bool> skip)
    {
        var clip = Resources.Load<VideoClip>("PotionMedia/Intro");
        if (!clip) yield break;
        var owner = new GameObject("Opening Cutscene", typeof(Canvas), typeof(CanvasGroup));
        var canvas = owner.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 64;
        var group = owner.GetComponent<CanvasGroup>();
        var black = new GameObject("Black", typeof(Image)).GetComponent<Image>();
        black.transform.SetParent(owner.transform, false);
        GardenUI.Stretch(black.rectTransform);
        black.color = Color.black;
        var picture = new GameObject("Video", typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
        picture.transform.SetParent(owner.transform, false);
        var fitter = picture.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = (float)clip.width / Mathf.Max(1, (float)clip.height);
        picture.color = Color.clear;

        var player = owner.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.clip = clip;
        player.audioOutputMode = VideoAudioOutputMode.None;
        player.renderMode = VideoRenderMode.APIOnly;
        player.waitForFirstFrame = true;
        bool ended = false;
        player.loopPointReached += _ => ended = true;
        player.errorReceived += (_, message) => { ended = true; Debug.LogWarning(message); };
        player.Prepare();
        float deadline = Time.realtimeSinceStartup + 10;
        while (!player.isPrepared && !ended && !skip() && Time.realtimeSinceStartup < deadline) yield return null;
        if (player.isPrepared && !ended && !skip())
        {
            player.Play();
            deadline = Time.realtimeSinceStartup + 5;
            while (player.frame < 0 && !ended && !skip() && Time.realtimeSinceStartup < deadline) yield return null;
            if (player.frame >= 0 && !ended && !skip())
            {
                picture.texture = player.texture;
                picture.color = Color.white;
                var sting = owner.AddComponent<AudioSource>();
                sting.playOnAwake = false;
                sting.clip = LoadTrack("IntroStinger");
                if (sting.clip) sting.Play();
                deadline = Time.realtimeSinceStartup + (float)clip.length + 3;
                while (!ended && !skip() && Time.realtimeSinceStartup < deadline) yield return null;
                sting.Stop();
            }
        }
        for (float age = 0; age < .85f; age += Time.unscaledDeltaTime)
        {
            group.alpha = 1 - Mathf.SmoothStep(0, 1, age / .85f);
            yield return null;
        }
        Destroy(owner);
    }
}