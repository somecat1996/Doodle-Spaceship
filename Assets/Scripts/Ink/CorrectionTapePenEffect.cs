using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Correction Tape：墨线变成白色实墙。子弹撞上直接消失（不反弹）；
/// 敌人（BasicEnemy）不能穿过，会被推回墙的一侧。激光和 Dog 冲刺仍按墙面反射。
/// 留存时间更长、墨水消耗更多（见 InkPens.correctionTape）。
/// </summary>
public class CorrectionTapePenEffect : InkPenEffect
{
    readonly List<BasicEnemy> buffer = new List<BasicEnemy>();
    // 敌人上一帧在墙的哪一侧（用于贴墙时决定推出方向，防止被推穿）
    readonly Dictionary<BasicEnemy, Vector2> lastSide = new Dictionary<BasicEnemy, Vector2>();
    LineRenderer outline;
    LineRenderer line;

    protected override void Setup()
    {
        line = GetComponent<LineRenderer>();
        InkSystem owner = InkSystem.Instance;
        if (line == null || owner == null) return;

        // 灰色描边：白墙在纸上不明显
        GameObject go = new GameObject("TapeOutline");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        outline = go.AddComponent<LineRenderer>();
        outline.useWorldSpace = true;
        outline.material = owner.LineMaterial;
        outline.numCapVertices = line.numCapVertices;
        outline.numCornerVertices = line.numCornerVertices;
        outline.sortingLayerID = line.sortingLayerID;
        outline.sortingOrder = line.sortingOrder - 1;
        outline.startColor = outline.endColor = pens.tapeOutlineColor;
        outline.positionCount = 0;
    }

    public override void OnInkTrigger(Collider2D other)
    {
        if (stroke == null || !stroke.IsSolid) return;
        BasicBullet bullet;
        Rigidbody2D rb;
        if (!GetBullet(other, out bullet, out rb)) return;
        bullet.Die();
    }

    void Update()
    {
        if (stroke == null || pens == null || !stroke.IsSolid || Time.deltaTime <= 0f) return;
        if (InkSystem.Instance != null && !InkSystem.Instance.inkEnabled) return;

        List<Vector2> pts = stroke.Points;
        float edgeR = EdgeRadius;
        TargetService.CopyEnemies(buffer);
        foreach (BasicEnemy e in buffer)
        {
            if (e == null || e.health <= 0) continue;
            Vector2 p = e.transform.position;
            Vector2 c;
            int seg;
            float t;
            float d = ClosestOnPolyline(pts, p, out c, out seg, out t);
            float block = EnemyRadius(e) + edgeR + pens.tapeEnemyPadding;
            if (d >= block)
            {
                if (d < block * 3f) lastSide[e] = (p - c) / Mathf.Max(1e-5f, d);
                continue;
            }

            // 推出方向：优先用上一帧所在的一侧（敌人中心已越过线时也能推回原侧）
            Vector2 dir;
            Vector2 side;
            if (lastSide.TryGetValue(e, out side))
                dir = side;
            else if (d > 1e-4f)
                dir = (p - c) / d;
            else
            {
                Vector2 s = pts[seg + 1] - pts[seg];
                dir = new Vector2(-s.y, s.x).normalized;
            }
            Vector2 target = c + dir * block;
            e.transform.position = new Vector3(target.x, target.y, e.transform.position.z);
            Rigidbody2D erb = e.GetComponent<Rigidbody2D>();
            if (erb != null) erb.position = target;
        }
        buffer.Clear();
    }

    void LateUpdate()
    {
        if (outline == null || line == null) return;
        int n = line.positionCount;
        if (outline.positionCount != n) outline.positionCount = n;
        for (int i = 0; i < n; i++)
            outline.SetPosition(i, line.GetPosition(i));
        outline.widthCurve = line.widthCurve;
        outline.widthMultiplier = line.widthMultiplier * (1f + pens.tapeOutlineExtra);
        // 跟随主线的淡出
        Color oc = pens.tapeOutlineColor;
        oc.a *= line.startColor.a / Mathf.Max(1e-4f, stroke.BaseColor.a);
        outline.startColor = outline.endColor = oc;
    }
}
