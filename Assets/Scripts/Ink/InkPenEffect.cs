using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 笔的效果组件基类：挂在 InkStroke 上，接管墨线与子弹/敌人的交互。
/// InkStroke 创建时按当前笔挂上对应的子类（见 Attach）；画圈逻辑在 InkSystem 里，不受笔影响。
/// </summary>
public abstract class InkPenEffect : MonoBehaviour
{
    protected InkStroke stroke;
    protected InkPens pens;

    /// <summary>激光、Dog 冲刺（InkSystem.RaycastInk）是否会被这笔反射。</summary>
    public virtual bool ReflectsRaycasts { get { return true; } }

    /// <summary>墨线的触发器碰到其他碰撞体（Enter 和 Stay 都会调用）。</summary>
    public virtual void OnInkTrigger(Collider2D other) { }

    protected virtual void Setup() { }

    /// <summary>按笔的类型给一笔墨线挂上效果组件。</summary>
    public static InkPenEffect Attach(InkStroke stroke, PenType pen, InkPens pens)
    {
        InkPenEffect e;
        switch (pen)
        {
            case PenType.Fountain: e = stroke.gameObject.AddComponent<FountainPenEffect>(); break;
            case PenType.Highlighter: e = stroke.gameObject.AddComponent<HighlighterPenEffect>(); break;
            case PenType.CorrectionTape: e = stroke.gameObject.AddComponent<CorrectionTapePenEffect>(); break;
            case PenType.SpicyStrip: e = stroke.gameObject.AddComponent<SpicyStripPenEffect>(); break;
            default: e = stroke.gameObject.AddComponent<PencilPenEffect>(); break;
        }
        e.stroke = stroke;
        e.pens = pens;
        e.Setup();
        return e;
    }

    // ---------------- 工具 ----------------

    /// <summary>从碰撞体找到子弹及其刚体；不是子弹时返回 false。</summary>
    protected static bool GetBullet(Collider2D other, out BasicBullet bullet, out Rigidbody2D rb)
    {
        rb = other.attachedRigidbody;
        if (rb != null) rb.TryGetComponent(out bullet); // 找不到时不分配（GetComponent 在编辑器里会）
        else bullet = other.GetComponentInParent<BasicBullet>();
        if (bullet == null) return false;
        if (rb == null) rb = bullet.GetComponent<Rigidbody2D>();
        return rb != null;
    }

    /// <summary>点到折线的最近点；返回距离，seg 为最近线段序号。</summary>
    protected static float ClosestOnPolyline(List<Vector2> pts, Vector2 p, out Vector2 closest, out int seg, out float segT)
    {
        closest = pts.Count > 0 ? pts[0] : p;
        seg = 0;
        segT = 0f;
        float best = float.MaxValue;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            float t;
            Vector2 c = InkGeometry.ClosestPointOnSegment(p, pts[i], pts[i + 1], out t);
            float d = (p - c).sqrMagnitude;
            if (d < best)
            {
                best = d;
                closest = c;
                seg = i;
                segT = t;
            }
        }
        return best < float.MaxValue ? Mathf.Sqrt(best) : float.MaxValue;
    }

    readonly Dictionary<BasicEnemy, float> radiusCache = new Dictionary<BasicEnemy, float>();

    /// <summary>敌人的近似半径：根物体碰撞体包围盒较短的半边。</summary>
    protected float EnemyRadius(BasicEnemy e)
    {
        float r;
        if (radiusCache.TryGetValue(e, out r)) return r;
        Collider2D c = e.GetComponent<Collider2D>();
        if (c != null)
        {
            Vector3 ext = c.bounds.extents;
            r = Mathf.Min(ext.x, ext.y);
        }
        if (r <= 1e-3f) r = pens != null ? pens.fallbackEnemyRadius : 0.3f;
        radiusCache[e] = r;
        return r;
    }

    /// <summary>当前这笔的碰撞半径。</summary>
    protected float EdgeRadius
    {
        get
        {
            EdgeCollider2D edge = GetComponent<EdgeCollider2D>();
            return edge != null ? edge.edgeRadius : 0.05f;
        }
    }
}
