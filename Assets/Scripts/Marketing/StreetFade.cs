using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class StreetFade : MonoBehaviour
{
    internal static bool ChangingRoom { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRoomTransition() => ChangingRoom = false;

    internal static void LoadRoom(string name)
    {
        if (ChangingRoom || StreetPassage.Busy) return;
        ChangingRoom = true;
        var owner = new GameObject("Room transition", typeof(RectTransform), typeof(Canvas),
            typeof(GraphicRaycaster), typeof(StreetFade));
        DontDestroyOnLoad(owner);
        var fade = owner.GetComponent<StreetFade>();
        fade.StartCoroutine(fade.CrossRoom(name, fade.MakeCurtain()));
    }

    public void Begin(bool leaving)
        => StartCoroutine(StreetPassage.Cross(leaving, MakeCurtain()));

    private Image MakeCurtain()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
        var image = new GameObject("Curtain", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(transform,false);
        var r = image.rectTransform; r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one;
        r.offsetMin=r.offsetMax=Vector2.zero;
        image.color = new Color(.06f, .08f, .11f, 0);
        return image;
    }

    private IEnumerator CrossRoom(string name, Image curtain)
    {
        yield return Blend(curtain, 0, 1);
        yield return SceneManager.LoadSceneAsync(name);
        yield return Blend(curtain, 1, 0);
        ChangingRoom = false;
        Destroy(gameObject);
    }

    private static IEnumerator Blend(Image image, float from, float to)
    {
        image.color = new Color(.06f, .08f, .11f, from);
        yield return image.DOFade(to, .19f).SetEase(Ease.InOutSine).SetUpdate(true)
            .SetLink(image.gameObject).WaitForCompletion();
    }
}
