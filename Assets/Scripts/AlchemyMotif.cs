using System.Collections.Generic;
using UnityEngine;

internal sealed class AlchemyMotif : MonoBehaviour
{
    private static readonly Dictionary<AlchemyTell, Sprite> sprites = new();
    private readonly SpriteRenderer[] motes = new SpriteRenderer[5];
    private SpriteRenderer anchor;
    private AlchemyTell tell;
    private Color pigment;
    private float started, width;
    private bool persistent;

    internal static void Add(SpriteRenderer anchor, AlchemyTell tell, Color pigment, bool persistent)
    {
        if (!anchor) return;
        var host = new GameObject("Alchemy glints");
        host.transform.SetParent(anchor.transform, false);
        var effect = host.AddComponent<AlchemyMotif>();
        effect.anchor = anchor;
        effect.tell = tell;
        effect.pigment = Color.Lerp(pigment, Color.white, .46f);
        effect.persistent = persistent;
        effect.width = Mathf.Clamp(anchor.bounds.size.x, .32f, 4f);
        effect.started = Time.time;
        for (int i = 0; i < effect.motes.Length; i++)
        {
            var particle = new GameObject("Mote").AddComponent<SpriteRenderer>();
            particle.transform.SetParent(host.transform, false);
            particle.sprite = Artwork(tell);
            particle.sortingLayerID = anchor.sortingLayerID;
            effect.motes[i] = particle;
        }
    }

    private void LateUpdate()
    {
        float age = Time.time - started;
        if (!anchor || (!persistent && age > 2.2f))
        {
            Destroy(gameObject);
            return;
        }
        float interval = tell == AlchemyTell.Steam ? 2.8f : 1.65f;
        float quiet = persistent ? .55f : Mathf.Clamp01(2.2f - age);
        if (anchor.sprite == null) return;
        Bounds bounds = anchor.bounds;
        for (int i = 0; i < motes.Length; i++)
        {
            float offset = i * 1.64f;
            float progress = Mathf.Repeat(age / interval + i * .24f, 1);
            float fade = Mathf.Sin(progress * Mathf.PI) * quiet;
            float drift = Mathf.Sin(progress * 4f + offset);
            var particle = motes[i];
            particle.sortingOrder = anchor.sortingOrder + 2;
            particle.transform.position = bounds.center + new Vector3(
                (Mathf.Sin(offset) * .31f + drift * .12f) * width, (.13f + progress * .55f) * width, -.02f);
            var parentScale = transform.lossyScale;
            float size = (tell == AlchemyTell.Steam ? .32f : .15f) * Mathf.Clamp(width, .55f, 1.3f);
            particle.transform.localScale = new Vector3(size / Mathf.Max(.01f, Mathf.Abs(parentScale.x)),
                size / Mathf.Max(.01f, Mathf.Abs(parentScale.y)), 1);
            particle.transform.rotation = Quaternion.Euler(0, 0, (offset + progress) * 83);
            particle.color = new Color(pigment.r, pigment.g, pigment.b, fade * (tell == AlchemyTell.Steam ? .45f : .8f));
            particle.enabled = anchor.enabled;
        }
    }

    private static Sprite Artwork(AlchemyTell kind)
    {
        if (sprites.TryGetValue(kind, out var sprite) && sprite) return sprite;
        const int size = 40;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = kind + " alchemy mote" };
        texture.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float px = (x + .5f) * 2 / size - 1, py = (y + .5f) * 2 / size - 1;
            float radius = Mathf.Sqrt(px * px + py * py);
            float angle = Mathf.Atan2(py, px);
            float alpha = kind switch
            {
                AlchemyTell.Sparks => 1 - radius / (.23f + .72f * Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 2)), 8)),
                AlchemyTell.Frost => Mathf.Min((.83f - radius) * 8, (Mathf.Abs(Mathf.Cos(angle * 3)) - .88f) * 14),
                AlchemyTell.Bubbles => (.16f - Mathf.Abs(radius - .63f)) * 8,
                AlchemyTell.Leaves => (1 - Mathf.Abs(px + py) * .75f - Mathf.Abs(px - py) * 2.25f) * 2.4f,
                AlchemyTell.Emotion => 1 - radius / (.56f + .22f * Mathf.Cos(angle * 5)),
                _ => (1 - radius) * (1 - radius)
            };
            if (radius >= 1) alpha = 0;
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, size);
        sprites[kind] = sprite;
        return sprite;
    }
}
