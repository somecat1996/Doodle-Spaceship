using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One-Stroke Art 的倒戈区域：画圈成功后留在原地的圈（轮廓 = 这一笔的墨色，半透明填充），持续 duration 秒，
/// 每 checkInterval 秒把圈内（多边形内部）的原阵营敌人倒戈 flipDuration 秒（EnemyFaction.Flip，敌人留在圈里会一直刷新）。
/// 不受 RunStats.flipCap 限制；canFlip = false 的敌人（Boss 等）不受影响。
/// 挂在 InkSystem 下面：翻页清墨线、F1 关闭墨线时一起清掉。没有碰撞体，不反弹子弹、不挡敌人。
/// </summary>
public class LoopZone : MonoBehaviour
{
    readonly List<Vector2> poly = new List<Vector2>();
    readonly List<BasicEnemy> buffer = new List<BasicEnemy>();
    static readonly List<int> trisBuffer = new List<int>();

    float duration;
    float flipDuration;
    float checkInterval;
    float timer;
    float checkTimer;
    Color outlineColor;
    Color fillColor;
    LineRenderer outline;
    Mesh mesh;
    Color[] meshColors;

    /// <summary>剩余时间（秒）。</summary>
    public float Remaining { get { return Mathf.Max(0f, duration - timer); } }

    public static LoopZone Create(InkSystem owner, List<Vector2> polygon, Color outlineColor, Color fillColor, float width,
                                  float duration, float flipDuration, float checkInterval)
    {
        if (owner == null || polygon == null || polygon.Count < 3) return null;

        GameObject go = new GameObject("OneStrokeZone");
        go.transform.SetParent(owner.transform, false);
        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        go.layer = owner.strokeLayer;

        LoopZone z = go.AddComponent<LoopZone>();
        z.poly.AddRange(polygon); // 发事件方会复用列表，这里复制一份
        z.duration = Mathf.Max(0.1f, duration);
        z.flipDuration = Mathf.Max(0.1f, flipDuration);
        z.checkInterval = Mathf.Max(0.02f, checkInterval);
        z.outlineColor = outlineColor;
        z.fillColor = fillColor;

        // 填充
        int n = z.poly.Count;
        Vector3[] verts = new Vector3[n];
        for (int i = 0; i < n; i++) verts[i] = z.poly[i];
        InkGeometry.Triangulate(z.poly, trisBuffer);
        z.mesh = new Mesh();
        z.mesh.name = "OneStrokeZoneFill";
        z.mesh.hideFlags = HideFlags.DontSave;
        z.mesh.vertices = verts;
        z.mesh.SetTriangles(trisBuffer, 0);
        z.meshColors = new Color[n];
        z.mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = z.mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = owner.LineMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        if (owner.SortingLayerId.HasValue) mr.sortingLayerID = owner.SortingLayerId.Value;
        mr.sortingOrder = owner.sortingOrder - 3;

        // 轮廓：这一笔"没有消失"
        GameObject lineGo = new GameObject("Outline");
        lineGo.transform.SetParent(go.transform, false);
        lineGo.layer = owner.strokeLayer;
        z.outline = lineGo.AddComponent<LineRenderer>();
        z.outline.useWorldSpace = true;
        z.outline.loop = true;
        z.outline.material = owner.InkMaterial != null ? owner.InkMaterial : owner.LineMaterial;
        z.outline.textureMode = LineTextureMode.Tile;
        z.outline.numCornerVertices = 2;
        z.outline.widthMultiplier = width;
        z.outline.positionCount = n;
        z.outline.SetPositions(verts);
        if (owner.SortingLayerId.HasValue) z.outline.sortingLayerID = owner.SortingLayerId.Value;
        z.outline.sortingOrder = owner.sortingOrder;

        z.ApplyAlpha(1f);
        z.FlipInside(); // 圈成的这一刻就生效
        return z;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        timer += dt;
        if (timer >= duration)
        {
            Destroy(gameObject);
            return;
        }

        checkTimer += dt;
        if (checkTimer >= checkInterval)
        {
            checkTimer = 0f;
            FlipInside();
        }

        // 最后 1 秒淡出，最后 1.5 秒轻微闪烁提示
        float remain = duration - timer;
        float a = Mathf.Clamp01(remain / 1f);
        if (remain < 1.5f && Mathf.Repeat(remain * 6f, 1f) < 0.3f) a *= 0.5f;
        ApplyAlpha(a);
    }

    void FlipInside()
    {
        TargetService.CopyEnemies(buffer);
        foreach (BasicEnemy e in buffer)
        {
            if (e == null || e.health <= 0 || !e.canFlip) continue;
            if (!InkGeometry.PointInPolygon(e.transform.position, poly)) continue;
            EnemyFaction.Flip(e, flipDuration); // 已倒戈的刷新时间
        }
        buffer.Clear();
    }

    void ApplyAlpha(float a)
    {
        Color o = outlineColor;
        o.a *= a;
        if (outline != null) outline.startColor = outline.endColor = o;
        if (mesh != null && meshColors != null)
        {
            Color f = fillColor;
            f.a *= a;
            for (int i = 0; i < meshColors.Length; i++) meshColors[i] = f;
            mesh.colors = meshColors;
        }
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
