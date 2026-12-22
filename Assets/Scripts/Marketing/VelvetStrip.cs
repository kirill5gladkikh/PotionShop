using UnityEngine;
using UnityEngine.UI;

// The two gold selvages follow the normal to a cubic curve. A third vertex
// down the middle lets the fabric fold and the free end have a V cut.
public sealed class VelvetStrip : Image
{
    private const int Sections = 36;
    private Vector2 start, controlA, controlB, end;
    private float width;
    private bool freeEnd, wrapped;

    public void Drape(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float breadth,
        bool cut = false, bool aroundRoll = false)
    {
        if (start == a && controlA == b && controlB == c && end == d &&
            width == breadth && freeEnd == cut && wrapped == aroundRoll) return;
        start = a;
        controlA = b;
        controlB = c;
        end = d;
        width = breadth;
        freeEnd = cut;
        wrapped = aroundRoll;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (!sprite || width <= 0f) return;
        var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
        Vector2 tangent = (end - start).normalized;
        for (int i = 0; i <= Sections; i++)
        {
            float t = i / (float)Sections;
            Vector2 mid = Vector2.Lerp(controlA, controlB, t);
            Vector2 a = Vector2.Lerp(Vector2.Lerp(start, controlA, t), mid, t);
            Vector2 b = Vector2.Lerp(mid, Vector2.Lerp(controlB, end, t), t);
            if ((b - a).sqrMagnitude > .0001f) tangent = (b - a).normalized;
            Vector2 point = Vector2.Lerp(a, b, t);
            float rise = Mathf.Sin(t * Mathf.PI);
            float breadth = wrapped ? .65f + .36f * rise + .15f * t : .76f + .24f * rise + (freeEnd ? .29f * t : 0f);
            // A wrapped edge follows the cylinder's axis, including at its underside.
            Vector2 across = wrapped ? new Vector2(1, -.04f) : Vector2.Perpendicular(tangent);
            Vector2 half = across * (width * .5f * breadth);
            Vector2 tip = freeEnd ? tangent * (width * .36f * Mathf.InverseLerp(.84f, 1f, t)) : Vector2.zero;
            float u = Mathf.Lerp(uv.x, uv.z, t);
            // The back and the lower curve of the roll are in shade.
            float light = wrapped ? Mathf.Lerp(1.14f, .58f, Mathf.SmoothStep(0, 1, (t - .53f) * 2.5f))
                : .81f + .19f * rise;
            if (wrapped)
            {
                light *= Mathf.Lerp(.50f, 1, Mathf.SmoothStep(0, 1, t * 3.3f));
                if (i >= Sections - 1) light = .28f;
            }
            Color tint = new Color(light, light, light, 1) * color;
            mesh.AddVert(point - half + tip, tint, new Vector2(u, uv.y));
            mesh.AddVert(point, tint * new Color(1.1f, .95f, .97f, 1), new Vector2(u, (uv.y + uv.w) * .5f));
            mesh.AddVert(point + half + tip, tint, new Vector2(u, uv.w));
            if (i == 0) continue;
            for (int j = i * 3; j < i * 3 + 2; j++)
            {
                mesh.AddTriangle(j - 3, j - 2, j);
                mesh.AddTriangle(j, j - 2, j + 1);
            }
        }
    }
}
