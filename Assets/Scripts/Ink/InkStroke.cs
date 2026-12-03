using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一笔墨线：负责显示（LineRenderer）、碰撞（EdgeCollider2D，Trigger）、
/// 画完后的留存与淡出，以及对敌方子弹的反弹。
/// 由 InkSystem 创建和驱动，不需要手动挂到场景里。
/// </summary>
public class InkStroke : MonoBehaviour
{
    InkSystem owner;
    readonly List<Vector2> points = new List<Vector2>();

    LineRenderer line;
    EdgeCollider2D edge;

    bool finished;          // 是否已画完（开始计算留存时间）
    float timer;            // 画完后经过的时间
    float lifetime;         // 画完后的总留存时间
    float fadeDuration;     // 末尾淡出时长
    Color baseColor;

    bool hasTip;            // 正在画时，笔尖（飞船当前位置）作为显示用的最后一个点
    Vector2 tip;

    public List<Vector2> Points { get { return points; } }
    public int Count { get { return points.Count; } }
    /// <summary>是否是可碰撞的墨线（画圈闪光不算）。</summary>
    public bool IsSolid { get { return edge != null && points.Count >= 2; } }
    public Vector2 LastPoint { get { return points[points.Count - 1]; } }

    /// <summary>创建一笔可碰撞的墨线。</summary>
    public static InkStroke Create(InkSystem owner, Vector2 start)
    {
        InkStroke s = CreateBase(owner, "InkStroke", owner.inkColor, owner.lineWidth, false);

        // 碰撞：静态 EdgeCollider2D（子弹是 Dynamic 刚体，可以触发 Trigger 回调）
        s.edge = s.gameObject.AddComponent<EdgeCollider2D>();
        s.edge.isTrigger = true;
        s.edge.edgeRadius = owner.edgeRadius;
        s.edge.enabled = false; // 少于 2 个点时不启用

        s.points.Add(start);
        s.RefreshLine();
        return s;
    }

    /// <summary>创建一个画圈成功时的闪光轮廓（无碰撞，立即开始淡出）。</summary>
    public static InkStroke CreateFlash(InkSystem owner, List<Vector2> polygon)
    {
        InkStroke s = CreateBase(owner, "InkLoopFlash", owner.loopFlashColor, owner.lineWidth * 1.8f, true);
        s.points.AddRange(polygon);
        s.RefreshLine();
        s.Finish(owner.loopFlashDuration, owner.loopFlashDuration);
        return s;
    }

    static InkStroke CreateBase(InkSystem owner, string name, Color color, float width, bool loop)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(owner.transform, false);
        go.transform.position = Vector3.zero;   // 保证本地坐标 = 世界坐标
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        InkStroke s = go.AddComponent<InkStroke>();
        s.owner = owner;
        s.baseColor = color;

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.material = owner.LineMaterial;
        lr.widthMultiplier = width;
        lr.numCapVertices = 3;
        lr.numCornerVertices = 2;
        lr.startColor = color;
        lr.endColor = color;
        lr.positionCount = 0;
        if (owner.SortingLayerId.HasValue)
            lr.sortingLayerID = owner.SortingLayerId.Value;
        lr.sortingOrder = owner.sortingOrder;
        s.line = lr;
        return s;
    }

    /// <summary>追加一个采样点并同步碰撞体。</summary>
    public void AddPoint(Vector2 p)
    {
        points.Add(p);
        if (edge != null && points.Count >= 2)
        {
            edge.points = points.ToArray();
            edge.enabled = true;
        }
        RefreshLine();
    }

    /// <summary>设置显示用的笔尖位置（不参与碰撞）。</summary>
    public void SetTip(Vector2 p)
    {
        hasTip = true;
        tip = p;
        RefreshLine();
    }

    /// <summary>结束这一笔，开始留存计时。</summary>
    public void Finish(float life, float fade)
    {
        if (finished) return;
        finished = true;
        hasTip = false;
        timer = 0f;
        lifetime = life;
        fadeDuration = Mathf.Max(0.0001f, fade);
        RefreshLine();

        // 只有一个点的笔画没有意义，直接销毁
        if (points.Count < 2)
            Destroy(gameObject);
    }

    void RefreshLine()
    {
        if (line == null) return;
        bool showTip = hasTip && (tip - points[points.Count - 1]).sqrMagnitude > 1e-4f;
        int n = points.Count + (showTip ? 1 : 0);
        line.positionCount = n;
        for (int i = 0; i < points.Count; i++)
            line.SetPosition(i, points[i]);
        if (showTip)
            line.SetPosition(n - 1, tip);
    }

    void Update()
    {
        if (!finished) return;

        timer += Time.deltaTime;
        float remain = lifetime - timer;
        if (remain <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        // 最后 fadeDuration 秒逐渐透明
        float alpha = remain < fadeDuration ? remain / fadeDuration : 1f;
        Color c = baseColor;
        c.a *= alpha;
        line.startColor = c;
        line.endColor = c;
    }

    // ---------------- 子弹反弹 ----------------

    void OnTriggerEnter2D(Collider2D other)
    {
        TryReflect(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        TryReflect(other);
    }

    void TryReflect(Collider2D other)
    {
        if (owner == null || !owner.inkEnabled || points.Count < 2) return;

        Rigidbody2D rb = other.attachedRigidbody;
        BasicBullet bullet = rb != null ? rb.GetComponent<BasicBullet>() : other.GetComponentInParent<BasicBullet>();
        if (bullet == null || bullet.IsReflectLocked()) return;
        if (rb == null) rb = bullet.GetComponent<Rigidbody2D>();
        if (rb == null) return;

        Vector2 pos = rb.position;
        Vector2 vel = rb.linearVelocity;
        if (vel.sqrMagnitude < 1e-6f) return;

        // 找到离子弹最近的线段
        int best = 0;
        float bestDist = float.MaxValue;
        float bestT = 0f;
        Vector2 bestPoint = points[0];
        for (int i = 0; i < points.Count - 1; i++)
        {
            float t;
            Vector2 c = InkGeometry.ClosestPointOnSegment(pos, points[i], points[i + 1], out t);
            float d = (pos - c).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                best = i;
                bestT = t;
                bestPoint = c;
            }
        }

        Vector2 seg = points[best + 1] - points[best];
        Vector2 normal;
        bool atStartCap = best == 0 && bestT <= 0f;
        bool atEndCap = best == points.Count - 2 && bestT >= 1f;
        Vector2 toBullet = pos - bestPoint;
        if ((atStartCap || atEndCap) && toBullet.sqrMagnitude > 1e-6f)
        {
            // 打在笔画两端的"笔帽"上：法线取端点指向子弹的方向
            normal = toBullet.normalized;
        }
        else
        {
            if (seg.sqrMagnitude < 1e-10f) return;
            normal = new Vector2(-seg.y, seg.x).normalized;
            // 法线取子弹所在（即来向）的一侧
            float side = Vector2.Dot(toBullet, normal);
            if (side < 0f || (Mathf.Abs(side) < 1e-5f && Vector2.Dot(vel, normal) > 0f))
                normal = -normal;
        }

        // 只有朝线运动时才反弹；反弹后速度背离线，同一段线不会再次触发
        if (Vector2.Dot(vel, normal) >= 0f) return;

        bullet.Reflect(normal, owner.reflectLockTime);

        // 防止贴线：把子弹中心沿法线推出到至少 pushOutDistance
        float dist = Vector2.Dot(pos - bestPoint, normal);
        if (dist < owner.pushOutDistance)
            rb.position = pos + normal * (owner.pushOutDistance - dist);
    }
}
