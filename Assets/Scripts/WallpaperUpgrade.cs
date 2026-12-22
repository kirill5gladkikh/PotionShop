using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class WallpaperUpgrade : MonoBehaviour
{
    [SerializeField] private ShopWallpaperCatalog catalog;

    private const int PanelsAcross = 2;
    private Sprite panelSprite;
    private Sprite lowerSprite;

    private void Awake()
    {
        int equipped = WallpaperShop.EquippedWallpaper;
        if (!catalog || equipped <= WallpaperShop.StartingWallpaper || equipped >= catalog.Count) return;

        Sprite paper = catalog[equipped].sprite;
        if (!paper) return;

        var wall = GetComponent<SpriteRenderer>();
        Bounds localWall = wall.localBounds;
        // The shop previews include wooden trim. The scene already draws its own trim.
        Rect image = paper.rect;
        Rect panel = new Rect(
            image.x + image.width * .09f, image.y + image.height * .225f,
            image.width * .82f, image.height * .65f);
        panelSprite = CreatePanel(paper, panel);

        // Continue the paper below the first row using its lower part. Keep
        // top ornaments and scenery upright under the counter and window.
        bool repeatingPattern = paper.name == "WinterKnit" || paper.name == "ChristmasBrocade";
        lowerSprite = repeatingPattern ? panelSprite : CreatePanel(paper,
            new Rect(panel.x, panel.y, panel.width, panel.height * .26f));

        float panelWidth = localWall.size.x / PanelsAcross;
        float panelHeight = panelWidth * panel.height / panel.width;
        float lowerHeight = panelHeight * lowerSprite.rect.height / panel.height;
        float top = localWall.max.y;
        for (int row = 0; top > localWall.min.y; row++)
        {
            Sprite sprite = row == 0 ? panelSprite : lowerSprite;
            float height = row == 0 ? panelHeight : lowerHeight;
            for (int column = 0; column < PanelsAcross; column++)
            {
                var tile = new GameObject("Wallpaper panel").AddComponent<SpriteRenderer>();
                tile.gameObject.layer = gameObject.layer;
                tile.transform.SetParent(transform, false);
                tile.transform.localPosition = new Vector3(
                    localWall.min.x + (column + .5f) * panelWidth, top - height * .5f, 0f);
                tile.transform.localScale = Vector3.one * (panelWidth / sprite.bounds.size.x);
                tile.sprite = sprite;
                tile.flipX = column % 2 != 0;
                tile.flipY = row % 2 != 0;
                tile.sharedMaterial = wall.sharedMaterial;
                tile.sortingLayerID = wall.sortingLayerID;
                tile.sortingOrder = wall.sortingOrder;
                tile.color = wall.color;
            }
            top -= height;
        }
        wall.enabled = false;
    }

    private static Sprite CreatePanel(Sprite paper, Rect area) =>
        Sprite.Create(paper.texture, area, new Vector2(.5f, .5f),
            paper.pixelsPerUnit, 0, SpriteMeshType.FullRect);

    private void OnDestroy()
    {
        if (lowerSprite && lowerSprite != panelSprite) Destroy(lowerSprite);
        if (panelSprite) Destroy(panelSprite);
    }
}