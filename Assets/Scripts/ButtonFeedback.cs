using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class ButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private bool animate;


    private Button button;
    private Vector3 restScale;
    private bool hovered;
    private bool pressed;
    private Tween scaleMotion;
    private float nextScale = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= AttachToButtons;
        SceneManager.sceneLoaded += AttachToButtons;
    }

    private static void AttachToButtons(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Button candidate in root.GetComponentsInChildren<Button>(true))
            {
                if (!candidate.TryGetComponent<ButtonFeedback>(out _))
                    candidate.gameObject.AddComponent<ButtonFeedback>();
            }
        }
    }

    private void Awake()
    {
        button = GetComponent<Button>();
        restScale = transform.localScale;
        button.onClick.AddListener(PlayClick);
    }

    private void OnDestroy()
    {
        button.onClick.RemoveListener(PlayClick);
    }

    private void OnDisable()
    {
        hovered = false;
        pressed = false;
        scaleMotion?.Kill();
        scaleMotion = null;
        nextScale = 1f;
        if (animate)
            transform.localScale = restScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        GameObject hit = eventData.pointerCurrentRaycast.gameObject;
        if (button.IsInteractable() && hit != null && hit.GetComponentInParent<Button>() == button)
            PlayHover();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pressed = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && button.IsInteractable())
            pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            pressed = false;
    }

    private void Update()
    {
        if (!animate)
            return;

        float scale = !button.IsInteractable() ? 1f : pressed ? .975f : hovered ? 1.035f : 1f;
        if (nextScale == scale) return;
        nextScale = scale;
        scaleMotion?.Kill();
        scaleMotion = transform.DOScale(restScale * scale, pressed ? .075f : .15f)
            .SetEase(pressed ? Ease.OutQuad : Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
    }

    public static void PlayHover() => ShopActionAudio.Play(ShopActionAudio.Cue.Hover);
    public static void PlayClick() => ShopActionAudio.Play(ShopActionAudio.Cue.Click);
}
