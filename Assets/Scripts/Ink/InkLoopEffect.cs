using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 画圈成功的反馈特效：圈内半透明填充 + 加粗轮廓，以圈中心为原点向外"扑"一下（缩放脉冲）后淡出。
/// 纯显示，无碰撞。作为 InkSystem 的子物体创建（F1 关闭时会随之清除）。
/// </summary>
public class InkLoopEffect : MonoBehaviour
{
    float duration;
    float pulse;
    float timer;
    Color fillColor;
    Color outlineColor;
    float outlineWidth;

    Mesh mesh;
    Color[] meshColors;
    LineRenderer outline;

    static readonly List<int> trisBuffer = new List<int>();

    /// <summary>为闭合多边形 poly（世界坐标）创建一次反馈特效。</summary>
    public static InkLoopEffect Create(InkSystem owner, List<Vector2> poly, Material material)
    {
        if (poly == null || poly.Count < 3) return null;

        Vector2 center = InkGeometry.PolygonCenter(poly);

        GameObject go = new GameObject("InkLoopEffect");
        go.transform.SetParent(owner.transform, false);
        go.transform.position = new Vector3(center.x, center.y, 0f);
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        InkLoopEffect e = go.AddComponent<InkLoopEffect>();
        e.duration = Mathf.Max(0.05f, owner.loopFillDuration);
        e.pulse = owner.loopPulseScale;
        e.fillColor = owner.loopFillColor;
        e.outlineColor = owner.loopFlashColor;
        e.outlineWidth = owner.lineWidth * 1.8f;

        // ---- 填充网格（顶点相对圈中心，缩放时以中心为原点）----
        int n = poly.Count;
        Vector3[] verts = new Vector3[n];
        for (int i = 0; i < n; i++)
            verts[i] = poly[i] - center;
        InkGeometry.Triangulate(poly, trisBuffer);

        e.mesh = new Mesh();
        e.mesh.name = "InkLoopFill";
        e.mesh.hideFlags = HideFlags.DontSave;
        e.mesh.vertices = verts;
        e.mesh.SetTriangles(trisBuffer, 0);
        e.meshColors = new Color[n];
        e.ApplyFillColor(e.fillColor);
        e.mesh.RecalculateBounds();

        go.AddComponent<MeshFilter>().sharedMesh = e.mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        if (owner.SortingLayerId.HasValue) mr.sortingLayerID = owner.SortingLayerId.Value;
        mr.sortingOrder = owner.sortingOrder - 2; // 在墨线下方

        // ---- 轮廓（本地坐标，随物体一起缩放）----
        GameObject lineGo = new GameObject("Outline");
        lineGo.transform.SetParent(go.transform, false);
        e.outline = lineGo.AddComponent<LineRenderer>();
        e.outline.useWorldSpace = false;
        e.outline.loop = true;
        e.outline.material = material;
        e.outline.numCornerVertices = 2;
        e.outline.widthMultiplier = e.outlineWidth;
        e.outline.startColor = e.outlineColor;
        e.outline.endColor = e.outlineColor;
        e.outline.positionCount = n;
        e.outline.SetPositions(verts);
        if (owner.SortingLayerId.HasValue) e.outline.sortingLayerID = owner.SortingLayerId.Value;
        e.outline.sortingOrder = owner.sortingOrder + 1; // 在墨线上方

        return e;
    }

    void ApplyFillColor(Color c)
    {
        for (int i = 0; i < meshColors.Length; i++)
            meshColors[i] = c;
        mesh.colors = meshColors;
    }

    void Update()
    {
        timer += Time.deltaTime;
        float t = timer / duration;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        // 缩放脉冲：迅速向外扩张，然后保持（ease-out），同时淡出
        float grow = 1f - (1f - t) * (1f - t) * (1f - t);
        float s = 1f + pulse * grow;
        transform.localScale = new Vector3(s, s, 1f);

        // 填充：开头 8% 时间快速出现（略超出设定透明度更醒目），之后二次方淡出
        float appear = Mathf.Clamp01(t / 0.08f);
        float fade = (1f - t) * (1f - t);
        Color fc = fillColor;
        fc.a *= appear * fade * (t < 0.15f ? 1.25f : 1f);
        ApplyFillColor(fc);

        // 轮廓：先变粗后变细，透明度线性淡出
        Color oc = outlineColor;
        oc.a *= 1f - t;
        outline.startColor = oc;
        outline.endColor = oc;
        outline.widthMultiplier = outlineWidth * (1f + 0.6f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 2f))) * (1f - 0.5f * t);
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
