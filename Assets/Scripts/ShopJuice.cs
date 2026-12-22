using CartoonFX;
using DG.Tweening;
using UnityEngine;
using System.Collections.Generic;

public sealed class ShopJuice : ScriptableObject
{
    [SerializeField] private GameObject splash, ripple, poof, stars;
    [SerializeField] private GameObject softSteam, plantDust, juiceDrops;
    [SerializeField] private Shader simpleParticleShader;
    private readonly Dictionary<Material, Material> simpleMaterials = new();
    private static ShopJuice catalog;
    private static readonly Color Honey = new Color32(245, 211, 149, 255);
    private static ShopJuice Data => catalog ? catalog : catalog = Resources.Load<ShopJuice>("ShopJuice");
    internal static Shader ParticleShader => Data ? Data.simpleParticleShader : null;

    internal static void Liquid(SpriteRenderer surface, Vector3 point, Color pigment, float scale = 1f)
    {
        var data = Data;
        if (!data || !surface) return;
        Color color = Color.Lerp(pigment, new Color32(243, 230, 199, 255), .24f);
        Burst(data.splash, surface, point, color, .36f * scale, .76f, "Cauldron droplets");
        Burst(data.ripple, surface, point, color, .42f * scale, .48f, "Liquid contact ripple",
            Quaternion.Euler(-28, 0, 0));
    }

    internal static void Material(SpriteRenderer surface, Vector3 point, Color tint, float scale = 1f)
    {
        var data = Data;
        if (data && surface)
            Burst(data.poof, surface, point, tint, .22f * scale, .44f, "Soft contact puff");
    }

    internal static void Sparkle(SpriteRenderer surface, Vector3 point, bool discovery = false)
    {
        var data = Data;
        if (data && surface)
            Burst(data.stars, surface, point, Honey, discovery ? .33f : .19f,
                discovery ? .74f : .48f, discovery ? "Recipe discovery glints" : "Warm contact glints");
    }

    private static Sprite glint;
    internal static Sprite Glint
    {
        get
        {
            if (glint) return glint;
            const int n = 64;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "Four-pointed glint", wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = Mathf.Abs((x + .5f) / (n * .5f) - 1);
                float v = Mathf.Abs((y + .5f) / (n * .5f) - 1);
                float rim = u + v + 5.5f * u * v;
                float alpha = 1f - Mathf.SmoothStep(0, 1, (rim - .83f) * 6);
                var light = Color.Lerp(Color.white, new Color(1, .72f, .22f), rim * .85f);
                light.a = alpha;
                pixels[y * n + x] = light;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return glint = Sprite.Create(texture, new Rect(0, 0, n, n), Vector2.one * .5f, n);
        }
    }

    internal static SpriteRenderer LightSprite(Transform parent, string label, Sprite sprite)
    {
        var light = new GameObject(label).AddComponent<SpriteRenderer>();
        light.transform.SetParent(parent, false);
        light.sprite = sprite;
        return light;
    }

    // Sprite highlights keep the silhouette readable even over a bright glass reflection.
    internal static void Glints(SpriteRenderer source, Vector3 center, Vector2 radius, int count, float size)
    {
        if (!source) return;
        for (int i = 0; i < count; i++)
        {
            float a = (i * 2.39996f) + Time.time;
            Vector3 offset = new Vector3(Mathf.Cos(a) * radius.x, Mathf.Sin(a) * radius.y);
            var star = LightSprite(null, "Potion glint", Glint);
            star.sortingLayerID = source.sortingLayerID;
            star.sortingOrder = source.sortingOrder + 11;
            star.color = i % 3 == 1 ? new Color(1, .87f, .42f) : new Color(1, 1, .91f);
            var t = star.transform;
            t.position = center + offset * .68f;
            t.localScale = Vector3.zero;
            float peak = size * (.7f + .3f * (i % 3));
            var span = new Vector3(peak * .8f, peak, 1f);
            DOTween.Sequence().SetLink(star.gameObject)
                .AppendInterval(.045f * (i % 5))
                .Append(t.DOScale(span, .16f).SetEase(Ease.OutBack))
                .Append(t.DOScale(Vector3.zero, .42f).SetEase(Ease.InQuad))
                .Insert(.045f * (i % 5), t.DOMove(center + offset * 1.15f + Vector3.up * .35f, .58f)
                    .SetEase(Ease.OutSine))
                .Join(t.DORotate(Vector3.forward * (i % 2 == 0 ? 48 : -50), .58f))
                .OnComplete(() => { if (star) Destroy(star.gameObject); });
        }
    }

    internal static void BottleMagic(SpriteRenderer bottle, bool corked)
    {
        if (!bottle) return;
        var b = bottle.bounds;
        if (corked)
        {
            var neck = b.center + Vector3.up * b.extents.y * .85f;
            Glints(bottle, neck, new Vector2(.68f, .37f), 9, .29f);
            Sparkle(bottle, neck, true);
        }
        else
        {
            Glints(bottle, b.center, Vector2.Scale(b.extents, new Vector2(1.07f, .83f)), 13, .35f);
            Sparkle(bottle, b.center, true);
        }
    }

    internal static void Steam(SpriteRenderer surface, Vector3 point)
    {
        var data = Data;
        if (data && surface)
            Burst(data.softSteam, surface, point, new Color32(214, 219, 238, 255), .31f, .57f,
                "Simple FX cauldron steam", simple: true);
    }

    internal static void PlantDust(SpriteRenderer surface, Vector3 point)
    {
        var data = Data;
        if (data && surface)
            Burst(data.plantDust, surface, point, new Color32(192, 198, 133, 255), .17f, .40f,
                "Simple FX herb dust", simple: true);
    }

    internal static void BerryDrops(SpriteRenderer surface, Vector3 point, Color pigment)
    {
        var data = Data;
        if (data && surface)
            Burst(data.juiceDrops, surface, point, pigment, .21f, .60f, "Simple FX berry drops", simple: true);
    }

    internal static Tween Press(RectTransform target, Vector3 compressed, float down = .085f, float up = .16f)
    {
        return DOTween.Sequence().SetUpdate(true).SetLink(target.gameObject)
            .Append(target.DOScale(compressed, down).SetEase(Ease.OutQuad))
            .Append(target.DOScale(Vector3.one, up).SetEase(Ease.OutBack, 1.15f));
    }

    private static void Burst(GameObject prefab, SpriteRenderer surface, Vector3 point, Color tint,
        float scale, float opacity, string label, Quaternion? rotation = null, bool simple = false)
    {
        if (!prefab) return;
        var host = new GameObject(label);
        host.SetActive(false);
        host.transform.SetParent(surface.transform, false);
        host.transform.position = point;
        host.transform.rotation = Quaternion.identity;
        Vector3 parentScale = surface.transform.lossyScale;
        host.transform.localScale = new Vector3(scale / Mathf.Max(.001f, Mathf.Abs(parentScale.x)),
            scale / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), scale / Mathf.Max(.001f, Mathf.Abs(parentScale.z)));

        var effect = Instantiate(prefab, host.transform, false);
        if (rotation.HasValue) effect.transform.localRotation = rotation.Value;
        foreach (var controller in effect.GetComponentsInChildren<CFXR_Effect>(true))
        {
            if (controller.cameraShake != null) controller.cameraShake.enabled = false;
            controller.animatedLights = System.Array.Empty<CFXR_Effect.AnimatedLight>();
            controller.clearBehavior = CFXR_Effect.ClearBehavior.None;
        }
        foreach (var light in effect.GetComponentsInChildren<Light>(true)) light.enabled = false;
        foreach (var particles in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = particles.main;
            bool wasLooping = main.loop;
            float alpha = main.startColor.colorMax.a;
            main.startColor = new Color(tint.r, tint.g, tint.b, Mathf.Max(.25f, alpha) * opacity);
            main.loop = false;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.stopAction = ParticleSystemStopAction.None;
            main.maxParticles = Mathf.Min(main.maxParticles, 22);
            if (simple)
            {
                main.startLifetimeMultiplier *= .62f;
                if (wasLooping) main.duration = .85f;
            }
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            if (!renderer) continue;
            if (simple && Data.simpleParticleShader && renderer.sharedMaterial)
            {
                renderer.sharedMaterial = Data.SimpleMaterial(renderer.sharedMaterial);
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.alignment = ParticleSystemRenderSpace.View;
            }
            renderer.sortingLayerID = surface.sortingLayerID;
            renderer.sortingOrder = surface.sortingOrder + 3 + Mathf.Clamp(renderer.sortingOrder, -1, 2);
        }
        host.SetActive(true);
        Destroy(host, 2.8f);
    }

    private Material SimpleMaterial(Material source)
    {
        if (simpleMaterials.TryGetValue(source, out var found) && found) return found;
        var material = new Material(simpleParticleShader) { name = source.name + " / Potion Shop" };
        material.mainTexture = source.mainTexture ? source.mainTexture : MarketingCanvas.Glow.texture;
        simpleMaterials[source] = material;
        return material;
    }

    private void OnDisable()
    {
        foreach (var material in simpleMaterials.Values)
            if (material) Destroy(material);
        simpleMaterials.Clear();
    }
}
