using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class WindowSnow : MonoBehaviour
{
    private struct Flake
    {
        public SpriteRenderer Renderer;
        public float X, Phase, Speed, Radius, Sway, Opacity;
    }

    private readonly Flake[] flakes = new Flake[56];
    private Bounds opening;
    private float elapsed;

    private void Start()
    {
        var scenery = GetComponent<SpriteRenderer>();
        opening = scenery.sprite.bounds;
        // The frame covers the small overlap between the landscape and the opening.
        opening.size *= 0.985f;
        var random = new System.Random(251);
        float Sample(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        for (int i = 0; i < flakes.Length; i++)
        {
            float radius = Sample(0.019f, 0.065f);
            float sway = Mathf.Min(Sample(0.1f, 0.34f), opening.extents.x - radius);
            var flake = new GameObject("Snowflake").AddComponent<SpriteRenderer>();
            flake.transform.SetParent(transform, false);
            flake.transform.localScale = Vector3.one * (2f * radius);
            flake.sprite = MarketingCanvas.Glow;
            flake.sharedMaterial = scenery.sharedMaterial;
            flake.sortingLayerID = scenery.sortingLayerID;
            flake.sortingOrder = scenery.sortingOrder + 1;
            flakes[i] = new Flake
            {
                Renderer = flake,
                X = Sample(opening.min.x + radius + sway, opening.max.x - radius - sway),
                Phase = Sample(0f, 1f),
                Speed = Sample(0.055f, 0.14f),
                Radius = radius,
                Sway = sway,
                Opacity = Sample(0.48f, 0.91f)
            };
        }

        PlaceFlakes();
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        PlaceFlakes();
    }

    private void PlaceFlakes()
    {
        foreach (var flake in flakes)
        {
            float progress = Mathf.Repeat(flake.Phase + elapsed * flake.Speed, 1f);
            float x = flake.X + flake.Sway * Mathf.Sin(elapsed * 0.85f + flake.Phase * 2f * Mathf.PI);
            float y = Mathf.Lerp(opening.max.y - flake.Radius, opening.min.y + flake.Radius, progress);
            float fade = Mathf.Clamp01(Mathf.Min(progress, 1f - progress) * 14f);
            flake.Renderer.transform.localPosition = new Vector3(x, y, 0f);
            flake.Renderer.color = new Color(0.94f, 0.97f, 1f, flake.Opacity * fade);
        }
    }
}
