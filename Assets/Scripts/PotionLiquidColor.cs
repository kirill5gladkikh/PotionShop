using UnityEngine;

public static class PotionLiquidColor
{
    private static readonly int Pigment = Shader.PropertyToID("_PotionPigment");
    private static readonly int Region = Shader.PropertyToID("_LiquidRegion");
    private static readonly int Motion = Shader.PropertyToID("_LiquidMotion");
    private static MaterialPropertyBlock properties;

    internal static void SetMotion(SpriteRenderer renderer, Vector4 motion)
    {
        if (!renderer || !renderer.sprite) return;
        properties ??= new MaterialPropertyBlock();
        renderer.GetPropertyBlock(properties);
        Vector4 uv = UnityEngine.Sprites.DataUtility.GetOuterUV(renderer.sprite);
        properties.SetVector(Region, new Vector4(uv.x + uv.z, uv.y + uv.w, uv.z - uv.x, uv.w - uv.y) * .5f);
        properties.SetVector(Motion, motion);
        renderer.SetPropertyBlock(properties);
    }

    public static void Apply(SpriteRenderer renderer, Color pigment, float strength = 1f)
    {
        if (renderer == null)
            return;

        if (properties == null)
            properties = new MaterialPropertyBlock();

        renderer.GetPropertyBlock(properties);
        properties.SetVector(Pigment, new Vector4(pigment.r, pigment.g, pigment.b, strength));
        renderer.SetPropertyBlock(properties);
    }
}
