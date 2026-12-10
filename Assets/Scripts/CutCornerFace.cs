using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public sealed class CutCornerFace : BaseMeshEffect
{
    // One face with clipped corners and a soft vertical shade, tinted by the Button.
    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || mesh.currentVertCount == 0) return;
        Rect r = graphic.GetPixelAdjustedRect();
        float cut = Mathf.Min(12f, r.width * .15f, r.height * .18f);
        Color top = graphic.color;
        Color bottom = new Color(top.r * .66f, top.g * .72f, top.b * .78f, top.a);
        mesh.Clear();
        mesh.AddVert(r.center, Color.Lerp(bottom, top, .5f), Vector2.zero);
        Add(r.xMin + cut, r.yMax);
        Add(r.xMax - cut, r.yMax);
        Add(r.xMax, r.yMax - cut);
        Add(r.xMax, r.yMin + cut);
        Add(r.xMax - cut, r.yMin);
        Add(r.xMin + cut, r.yMin);
        Add(r.xMin, r.yMin + cut);
        Add(r.xMin, r.yMax - cut);
        for (int i = 1; i <= 8; i++) mesh.AddTriangle(0, i, i == 8 ? 1 : i + 1);

        void Add(float x, float y)
        {
            float height = Mathf.InverseLerp(r.yMin, r.yMax, y);
            mesh.AddVert(new Vector2(x, y), Color.Lerp(bottom, top, height), Vector2.zero);
        }
    }
}
