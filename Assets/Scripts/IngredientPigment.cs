using System.Collections.Generic;
using UnityEngine;

public static class IngredientPigment
{
    private const int SampleSize = 48;
    private const int HueBins = 24;
    private static readonly Dictionary<Sprite, Color32[]> pixelsBySprite = new Dictionary<Sprite, Color32[]>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearCache() => pixelsBySprite.Clear();

    public static Color Sample(SpriteRenderer source)
    {
        if (source == null)
            return new Color(0.42f, 0.58f, 0.43f);

        Color tint = source.color;
        Sprite sprite = source.sprite;
        if (sprite == null)
            return tint;

        if (!pixelsBySprite.TryGetValue(sprite, out Color32[] pixels))
        {
            pixels = ReadSprite(sprite);
            pixelsBySprite[sprite] = pixels;
        }

        var weights = new float[HueBins];
        var saturations = new float[HueBins];
        var values = new float[HueBins];
        var hues = new Vector2[HueBins];
        float fallbackValue = 0f;
        float fallbackWeight = 0f;
        foreach (Color32 pixel in pixels)
        {
            Color swatch = (Color)pixel * tint;
            if (swatch.a < 0.55f)
                continue;

            Color.RGBToHSV(swatch, out float hue, out float saturation, out float value);
            float midtone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.33f, value));
            fallbackValue += midtone * value;
            fallbackWeight += midtone;
            float pigment = Mathf.InverseLerp(0.12f, 0.55f, saturation);
            float highlight = 1f - Mathf.InverseLerp(0.82f, 1f, value) * (1f - pigment);
            float weight = swatch.a * pigment * midtone * highlight;
            int bin = Mathf.Min((int)(hue * HueBins), HueBins - 1);
            float angle = hue * Mathf.PI * 2f;
            weights[bin] += weight;
            saturations[bin] += saturation * weight;
            values[bin] += value * weight;
            hues[bin] += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * weight;
        }

        int peak = 0;
        float best = 0f;
        for (int i = 0; i < HueBins; i++)
        {
            float density = weights[i] + 0.5f * (weights[(i + HueBins - 1) % HueBins] + weights[(i + 1) % HueBins]);
            if (density > best)
            {
                peak = i;
                best = density;
            }
        }

        if (best < 0.01f)
        {
            if (fallbackWeight < 0.01f)
                return tint;
            float neutral = fallbackValue / fallbackWeight;
            return new Color(neutral, neutral, neutral);
        }

        Vector2 hueSum = Vector2.zero;
        float saturationSum = 0f;
        float valueSum = 0f;
        float weightSum = 0f;
        for (int offset = -2; offset <= 2; offset++)
        {
            int bin = (peak + offset + HueBins) % HueBins;
            hueSum += hues[bin];
            saturationSum += saturations[bin];
            valueSum += values[bin];
            weightSum += weights[bin];
        }

        float selectedHue = Mathf.Repeat(Mathf.Atan2(hueSum.y, hueSum.x) / (2f * Mathf.PI), 1f);
        return Color.HSVToRGB(selectedHue, saturationSum / weightSum, valueSum / weightSum);
    }

    public static Color Blend(Color first, Color second, float amount)
    {
        Color.RGBToHSV(first, out float firstHue, out float firstSaturation, out float firstValue);
        Color.RGBToHSV(second, out float secondHue, out float secondSaturation, out float secondValue);
        if (firstSaturation < 0.1f)
            firstHue = secondHue;
        if (secondSaturation < 0.1f)
            secondHue = firstHue;

        float hue = Mathf.Repeat(Mathf.LerpAngle(firstHue * 360f, secondHue * 360f, amount) / 360f, 1f);
        return Color.HSVToRGB(hue, Mathf.Lerp(firstSaturation, secondSaturation, amount),
            Mathf.Lerp(firstValue, secondValue, amount));
    }

    private static Color32[] ReadSprite(Sprite sprite)
    {
        Texture2D source = sprite.texture;
        // UVs also work for trimmed and rotated sprites in an atlas.
        Vector2[] uv = sprite.uv;
        Vector2 min = Vector2.one;
        Vector2 max = Vector2.zero;
        foreach (Vector2 point in uv)
        {
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        if (source.isReadable)
        {
            var pixels = new Color32[SampleSize * SampleSize];
            for (int y = 0; y < SampleSize; y++)
            for (int x = 0; x < SampleSize; x++)
                pixels[y * SampleSize + x] = source.GetPixelBilinear(
                    Mathf.Lerp(min.x, max.x, (x + 0.5f) / SampleSize),
                    Mathf.Lerp(min.y, max.y, (y + 0.5f) / SampleSize));
            return pixels;
        }

        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            return System.Array.Empty<Color32>();

        RenderTexture previous = RenderTexture.active;
        bool previousWrite = GL.sRGBWrite;
        RenderTexture target = RenderTexture.GetTemporary(SampleSize, SampleSize, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var sample = new Texture2D(SampleSize, SampleSize, TextureFormat.RGBA32, false);
        try
        {
            GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Graphics.Blit(source, target, max - min, min);
            RenderTexture.active = target;
            sample.ReadPixels(new Rect(0, 0, SampleSize, SampleSize), 0, 0, false);
            return sample.GetPixels32();
        }
        finally
        {
            GL.sRGBWrite = previousWrite;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(sample);
        }
    }
}
