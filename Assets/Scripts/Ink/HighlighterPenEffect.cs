using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Highlighter：子弹碰到线时被吸附，沿线滑行到线的一端，再沿该处切线方向飞出（视为被墨线反弹，
/// 发 CombatEvents.OnBulletReflected，原有的反弹类模组照常生效）。
/// 滑行方向：这一笔画完后按子弹速度在切线上的投影决定；还在画时一律滑向起点，避免滑进笔尖（飞船）。
/// </summary>
public class HighlighterPenEffect : InkPenEffect
{
    class Captured
    {
        public BasicBullet bullet;
        public Rigidbody2D rb;
        public float s;          // 沿线的弧长位置
        public int dir;          // +1 滑向末端，-1 滑向起点
        public bool wasReflected;
        public float time;
    }

    readonly List<Captured> captured = new List<Captured>();
    readonly HashSet<BasicBullet> done = new HashSet<BasicBullet>(); // 这一笔已经吸过的子弹，不再吸第二次
    const float HoldLock = 0.1f;

    public override void OnInkTrigger(Collider2D other)
    {
        if (stroke == null || !stroke.IsSolid) return;
        BasicBullet bullet;
        Rigidbody2D rb;
        if (!GetBullet(other, out bullet, out rb)) return;
        if (bullet.IsReflectLocked() || done.Contains(bullet)) return;

        List<Vector2> pts = stroke.Points;
        Vector2 c;
        int seg;
        float t;
        ClosestOnPolyline(pts, rb.position, out c, out seg, out t);
        float s = ArcLengthAt(pts, seg, t);

        int dir;
        if (!stroke.IsFinished)
            dir = -1;
        else
        {
            Vector2 tan = pts[seg + 1] - pts[seg];
            dir = Vector2.Dot(rb.linearVelocity, tan) >= 0f ? 1 : -1;
        }

        done.Add(bullet);
        Captured cap = new Captured { bullet = bullet, rb = rb, s = s, dir = dir, wasReflected = bullet.IsReflected, time = 0f };
        captured.Add(cap);
        Hold(cap, pts);
    }

    void Update()
    {
        if (captured.Count == 0 || stroke == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        List<Vector2> pts = stroke.Points;
        float total = TotalLength(pts);
        for (int i = captured.Count - 1; i >= 0; i--)
        {
            Captured c = captured[i];
            // 子弹已死亡/回池（回池后 IsReflected 被重置），丢弃
            if (c.bullet == null || !c.bullet.isActiveAndEnabled || !c.bullet.IsReflected)
            {
                captured.RemoveAt(i);
                continue;
            }
            c.time += dt;
            c.s += c.dir * Mathf.Max(1f, c.bullet.speed) * pens.slideSpeedMult * dt;
            bool atEnd = c.dir > 0 ? c.s >= total : c.s <= 0f;
            if (atEnd || c.time >= pens.maxSlideTime)
            {
                c.s = Mathf.Clamp(c.s, 0f, total);
                Launch(c, pts);
                captured.RemoveAt(i);
                continue;
            }
            Hold(c, pts);
        }
    }

    /// <summary>把子弹放在线上的 s 处，速度沿切线（每帧调用，锁住墨线碰撞避免被其他笔画反弹）。</summary>
    void Hold(Captured c, List<Vector2> pts)
    {
        Vector2 pos, tan;
        Sample(pts, c.s, out pos, out tan);
        c.rb.position = pos;
        c.bullet.transform.position = new Vector3(pos.x, pos.y, c.bullet.transform.position.z);
        c.bullet.Redirect(tan * c.dir, HoldLock);
    }

    void Launch(Captured c, List<Vector2> pts, bool raiseEvent = true)
    {
        Vector2 pos, tan;
        Sample(pts, c.s, out pos, out tan);
        c.rb.position = pos;
        c.bullet.transform.position = new Vector3(pos.x, pos.y, c.bullet.transform.position.z);
        c.bullet.Redirect(tan * c.dir, pens.launchLockTime);
        if (raiseEvent) CombatEvents.RaiseBulletReflected(c.bullet, !c.wasReflected);
    }

    void OnDestroy()
    {
        // 这一笔消失（淡出、被擦掉、画圈、翻页清场）：还在滑的子弹从当前位置沿切线飞出。
        // 不发反弹事件：此时子弹可能已被画圈清掉（本帧末尾才回收），避免分裂模组复制出"死子弹"
        if (stroke == null || captured.Count == 0) return;
        List<Vector2> pts = stroke.Points;
        foreach (Captured c in captured)
        {
            if (c.bullet == null || !c.bullet.isActiveAndEnabled || !c.bullet.IsReflected) continue;
            c.s = Mathf.Clamp(c.s, 0f, TotalLength(pts));
            Launch(c, pts, false);
        }
        captured.Clear();
    }

    // ---------------- 折线弧长 ----------------

    static float TotalLength(List<Vector2> pts)
    {
        float l = 0f;
        for (int i = 0; i < pts.Count - 1; i++) l += (pts[i + 1] - pts[i]).magnitude;
        return l;
    }

    static float ArcLengthAt(List<Vector2> pts, int seg, float t)
    {
        float l = 0f;
        for (int i = 0; i < seg && i < pts.Count - 1; i++) l += (pts[i + 1] - pts[i]).magnitude;
        if (seg < pts.Count - 1) l += (pts[seg + 1] - pts[seg]).magnitude * Mathf.Clamp01(t);
        return l;
    }

    /// <summary>折线上弧长 s 处的点和单位切线（沿点序方向）。</summary>
    static void Sample(List<Vector2> pts, float s, out Vector2 pos, out Vector2 tangent)
    {
        pos = pts.Count > 0 ? pts[0] : Vector2.zero;
        tangent = Vector2.right;
        if (pts.Count < 2) return;
        float acc = 0f;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector2 a = pts[i], b = pts[i + 1];
            float len = (b - a).magnitude;
            if (len < 1e-6f) continue;
            tangent = (b - a) / len;
            if (s <= acc + len || i == pts.Count - 2)
            {
                float k = Mathf.Clamp01((s - acc) / len);
                pos = a + (b - a) * k;
                return;
            }
            acc += len;
        }
        pos = pts[pts.Count - 1];
    }
}
