using UnityEngine;

// Render-only details, kept separate from all ingredient colliders and drag targets.
internal sealed class WorkshopAtmosphere : MonoBehaviour
{
    private readonly SpriteRenderer[] subjects = new SpriteRenderer[12];
    private readonly Transform[] contacts = new Transform[12];
    private int count;

    private void Start()
    {
        foreach (string id in new[] { "CuttingBoard", "Cauldron", "Mortar", "PotionBottle",
            "BottleCork", "GoldenRoot", "BlueFlower", "RedBerry", "PurpleMushroom", "Herb" })
        {
            var target = GameObject.Find(id);
            if (!target) continue;
            if (!target || !target.TryGetComponent(out SpriteRenderer source)) continue;
            if (id == "BlueFlower") Contact(source, 2.18f, 1.75f, -.16f);
            else if (id == "PotionBottle") Contact(source, 2.7f, .72f, -1.45f);
            else if (id == "Cauldron") Contact(source, 5.1f, 4.4f, -.42f);
            else if (id == "Mortar") Contact(source, 4.21f, 3.9f, -.34f);
            else if (id == "CuttingBoard") Contact(source, 8.7f, 5.7f, -.55f);
            else
            {
                var size = source.bounds.size;
                Contact(source, size.x * 1.32f, size.y * 1.14f, -size.y * .2f);
            }
        }
    }

    private SpriteRenderer Detail(Sprite art, float x, float y, float width, int layer)
    {
        var item = new GameObject(art.name).AddComponent<SpriteRenderer>();
        item.transform.SetParent(transform, false);
        item.transform.position = new Vector3(x, y, 0);
        item.sprite = art;
        item.sortingOrder = layer;
        item.transform.localScale = Vector3.one * (width / art.bounds.size.x);
        return item;
    }

    private void Contact(SpriteRenderer source, float width, float height, float offset)
    {
        var image = Detail(MarketingCanvas.Glow, 0, 0, 1, -9);
        image.name = source.name + " shadow";
        image.color = new Color(.08f,.025f,.035f,.74f);
        image.transform.localScale = new Vector3(width, height, 1);
        offsets[count] = Vector3.up * offset;
        subjects[count] = source;
        contacts[count++] = image.transform;
    }

    private readonly Vector3[] offsets = new Vector3[12];

    private void LateUpdate()
    {
        for (int i = 0; i < count; i++)
        {
            var source = subjects[i];
            bool visible = source && source.enabled && source.gameObject.activeInHierarchy;
            if (visible != contacts[i].gameObject.activeSelf) contacts[i].gameObject.SetActive(visible);
            if (visible) contacts[i].position = source.bounds.center + offsets[i];
        }
    }
}
