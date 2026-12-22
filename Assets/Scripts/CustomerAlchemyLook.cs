using UnityEngine;
using Look = CustomerHistory.Look;

[DefaultExecutionOrder(70)]
internal sealed class CustomerAlchemyLook : MonoBehaviour
{
    private SpriteRenderer body, halo;
    private readonly SpriteRenderer[] details = new SpriteRenderer[4];
    private Look look;
    private float since;
    private CustomerPortrait portrait;

    internal void Initialize(SpriteRenderer anchor)
    {
        body = anchor;
        portrait = GetComponent<CustomerPortrait>();
        halo = Create("Alchemy halo");
        for (int i = 0; i < details.Length; i++) details[i] = Create("Alchemy overlay " + i);
        Show(Look.None);
    }

    internal void Show(Look next)
    {
        look = next;
        since = Time.time;
        if (portrait)
        {
            portrait.AlchemyScale = look == Look.Oversized ? new Vector2(1.32f, 1.12f) : Vector2.one;
        }
        if (halo) halo.enabled = false;
        foreach (var detail in details)
            if (detail) { detail.enabled = false; detail.flipX = false; }
    }

    private SpriteRenderer Create(string label)
    {
        var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(transform, false);
        renderer.sortingLayerID = body.sortingLayerID;
        renderer.enabled = false;
        return renderer;
    }

    private void LateUpdate()
    {
        if (!body || !body.enabled || look == Look.None || look == Look.Oversized) return;
        Bounds bounds = body.bounds;
        float age = Time.time - since;
        float width = bounds.size.x;
        float height = bounds.size.y;
        Vector3 middle = bounds.center;
        if (look == Look.Glowing || look == Look.Magic)
        {
            var tint = look == Look.Glowing ? new Color(.7f, .99f, .34f, .52f) : new Color(.88f, .57f, .95f, .3f);
            tint.a *= .86f + Mathf.Sin(age * 2) * .14f;
            Place(halo, MarketingCanvas.Glow, middle, width * 1.8f, height * 1.4f, 0, tint, -1);
            for (int i = 0; i < 4; i++)
            {
                float phase = age * 1.2f + i * 1.57f;
                Place(details[i], MarketingCanvas.Glow, middle + new Vector3(Mathf.Cos(phase) * width * .55f,
                    Mathf.Sin(phase) * height * .38f), .24f, .24f, 0, tint * 1.45f, 3);
            }
        }
        else if (look == Look.Garden)
        {
            string[] plants = { "Growleaf", "Heartbloom", "BlueFlower" };
            for (int i = 0; i < plants.Length; i++)
            {
                var plant = AlchemyCatalog.Find(plants[i]);
                float x = (i - 1) * .15f * width;
                Place(details[i], plant ? plant.Icon : null, middle + new Vector3(x, height * (.37f + i * .025f)),
                    width * .32f, height * .25f, (i - 1) * -22 + Mathf.Sin(age * 2 + i) * 4, Color.white, 4 + i);
            }
        }
        else if (look == Look.Pigeons)
        {
            for (int i = 0; i < 2; i++)
            {
                float direction = i == 0 ? -1 : 1;
                Vector3 position = middle + new Vector3((.55f * direction + Mathf.Sin(age + i) * .04f) * width,
                    height * (i == 0 ? -.30f : .24f) + Mathf.Abs(Mathf.Sin(age * 3 + i)) * .07f);
                Place(details[i], AlchemyCatalog.Data.pigeon, position, width * .27f, height * .21f,
                    Mathf.Sin(age * 2 + i) * 5, Color.white, 5);
                details[i].flipX = i == 0;
            }
        }
        else if (look == Look.Tired)
        {
            for (int i = 0; i < 2; i++)
                Place(details[i], MarketingCanvas.Glow, middle + new Vector3((i == 0 ? -.13f : .09f) * width, height * .18f),
                    width * .24f, height * .057f, i == 0 ? -8 : 8, new Color(.28f, .17f, .31f, .62f), 4);
        }
    }

    private void Place(SpriteRenderer target, Sprite sprite, Vector3 position, float width, float height, float tilt, Color tint, int order)
    {
        if (!sprite) return;
        Vector2 size = sprite.bounds.size;
        target.sprite = sprite;
        target.transform.position = position;
        target.transform.localScale = new Vector3(width / size.x, height / size.y, 1);
        target.transform.rotation = Quaternion.Euler(0, 0, tilt);
        target.color = tint;
        target.sortingOrder = body.sortingOrder + order;
        target.enabled = true;
    }
}
