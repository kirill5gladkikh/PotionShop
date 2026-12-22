using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class StreetPassage : MonoBehaviour
{
    public SpriteRenderer door;
    public bool inside;
    public AudioClip sound;
    private SceneNavigation shop;
    private SpriteRenderer customer;
    private Color customerRestColor;
    private static bool busy;
    private static readonly List<GameObject> sleeping = new();
    public static bool Busy => busy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void ResetState() { busy = false; sleeping.Clear(); }

    private void Start()
    {
        if (!inside) return;
        shop = FindFirstObjectByType<SceneNavigation>();
        if (!shop || shop.gameObject.scene != gameObject.scene) return;
        customer = shop.customerSprite;
        if (customer) customerRestColor = customer.color;
    }

    private void OnDisable()
    {
        if (customer) customer.color = customerRestColor;
    }

    private void Update()
    {
        var mouse = Mouse.current;
        var camera = Camera.main;
        if (mouse == null || !camera || busy || RecipeJournal.BlocksBrewingInput)
        {
            if (customer) customer.color = customerRestColor;
            return;
        }
        if (!inside && StreetDirector.Current && StreetDirector.Current.Modal) return;

        Vector2 point = camera.ScreenToWorldPoint(mouse.position.ReadValue());
        bool overUi = EventSystem.current && EventSystem.current.IsPointerOverGameObject();
        bool overCustomer = !overUi && customer && shop.ContainsCustomer(point);
        if (customer)
            customer.color = overCustomer ? customerRestColor * new Color(1f, .88f, .68f) : customerRestColor;
        if (overCustomer)
        {
            door.color = Color.white;
            return;
        }

        bool over = !overUi && StreetDirector.Contains(door, point, inside ? 0f : 3f);
        Color tint = over ? new Color(1f,.85f,.57f) : Color.white;
        if (!over && NarrativeManager.NeedsShopDoor(inside))
            tint = Color.Lerp(Color.white, new Color(1f,.79f,.41f), .53f + .35f * Mathf.Sin(Time.unscaledTime * 3f));
        door.color = Color.Lerp(door.color, tint, Time.deltaTime*12);
        if (over && mouse.leftButton.wasPressedThisFrame) Travel();
    }

    public void Travel()
    {
        if (busy || (shop && shop.SaleInProgress) || RecipeJournal.BlocksBrewingInput) return;
        busy = true;
        StreetAudio.doorClip = sound;
        var runner = new GameObject("Doorway fade", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(StreetFade));
        DontDestroyOnLoad(runner);
        runner.GetComponent<StreetFade>().Begin(inside);
    }

    internal static IEnumerator Cross(bool leaving, Image veil)
    {
        StreetAudio.PlayDoor(veil.gameObject);
        yield return Fade(veil, 0, 1);
        Scene shop = SceneManager.GetSceneByName("WinterPotionShop");
        if (leaving)
        {
            foreach (var root in shop.GetRootGameObjects())
                if (root.activeSelf && !root.GetComponent<CustomerPortrait>()) { sleeping.Add(root); root.SetActive(false); }
            var listener=veil.gameObject.AddComponent<AudioListener>();
            void StreetLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.name=="Street") listener.enabled=false;
            }
            SceneManager.sceneLoaded+=StreetLoaded;
            yield return SceneManager.LoadSceneAsync("Street",LoadSceneMode.Additive);
            SceneManager.sceneLoaded-=StreetLoaded;
            listener.enabled=false;
            SceneManager.SetActiveScene(SceneManager.GetSceneByName("Street"));
        }
        else if (shop.IsValid() && shop.isLoaded)
        {
            SceneManager.SetActiveScene(shop);
            var street = SceneManager.GetSceneByName("Street");
            foreach (var root in street.GetRootGameObjects()) root.SetActive(false);
            foreach (var root in sleeping) if (root) root.SetActive(true);
            yield return SceneManager.UnloadSceneAsync(street);
            sleeping.Clear();
            foreach (var nav in FindObjectsByType<SceneNavigation>(FindObjectsSortMode.None)) nav.RefreshShop();
        }
        else yield return SceneManager.LoadSceneAsync("WinterPotionShop");
        StreetAudio.PlayDoor(veil.gameObject);
        yield return Fade(veil, 1, 0);
        busy = false;
        Destroy(veil.canvas.gameObject);
    }

    private static IEnumerator Fade(Image image, float a, float b)
    {
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .3f)
        {
            image.color = new Color(.06f,.08f,.11f,Mathf.Lerp(a,b,Mathf.SmoothStep(0,1,t)));
            yield return null;
        }
        image.color = new Color(.06f,.08f,.11f,b);
    }
}
