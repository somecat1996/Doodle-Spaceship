using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 红笔老师的"画叉"（T29）：两笔先是虚线（预警），再变成伤人的红墨痕。由 RedPenGrader 每帧调 Tick。
/// 每一笔像激光一样碰到墨线会反射（预警时虚线就显示反射后的走向）；反射出去的一段更长（crossReflectLength），
/// 打中笔杆 → 请求露出弱点，打中部位 → 部位受伤。每次画叉每个目标只结算一次。
/// </summary>
public class RedPenCross
{
    enum State { Idle, Warning, Ink }

    readonly RedPenGrader owner;
    readonly LineRenderer[] dashed = new LineRenderer[2];
    readonly LineRenderer[] solid = new LineRenderer[2];
    readonly Vector2[] start = new Vector2[2];
    readonly Vector2[] dir = new Vector2[2];
    readonly List<Vector2> path = new List<Vector2>();
    readonly List<Vector2> bounce = new List<Vector2>();
    readonly HashSet<int> hit = new HashSet<int>();
    float length;
    State state;
    float timer;

    public bool Busy { get { return state != State.Idle; } }
    /// <summary>正在伤人（实线）。</summary>
    public bool Inked { get { return state == State.Ink; } }

    public RedPenCross(RedPenGrader owner, Transform root, Material solidMat, Material dashMat, int layerId)
    {
        this.owner = owner;
        for (int i = 0; i < 2; i++)
        {
            dashed[i] = RedPenDoodle.NewLine(root, "CrossDash" + i, dashMat, layerId, 20, 0.35f);
            solid[i] = RedPenDoodle.NewLine(root, "CrossInk" + i, solidMat, layerId, 21);
        }
    }

    public void Begin(Vector2 center, float halfSize, float tilt)
    {
        state = State.Warning;
        timer = 0f;
        hit.Clear();
        length = halfSize * 2f;
        for (int i = 0; i < 2; i++)
        {
            // 两笔都从上往下画：被横着的墨线反射时往上弹，能打回上方的红笔
            float a = ((i == 0 ? -45f : -135f) + tilt) * Mathf.Deg2Rad;
            dir[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            start[i] = center - dir[i] * halfSize;
        }
    }

    public void Cancel()
    {
        state = State.Idle;
        for (int i = 0; i < 2; i++)
        {
            if (dashed[i] != null) dashed[i].enabled = false;
            if (solid[i] != null) solid[i].enabled = false;
        }
    }

    void BuildPath(int i)
    {
        path.Clear();
        path.Add(start[i]);
        InkSystem ink = InkSystem.Instance;
        float d;
        Vector2 n;
        if (ink == null || owner.crossMaxInkBounces <= 0 || !ink.RaycastInk(start[i], dir[i], length, out d, out n))
        {
            path.Add(start[i] + dir[i] * length);
            return;
        }
        Vector2 at = start[i] + dir[i] * d;
        path.Add(at);
        LaserPath.Build(at + n * 0.01f, Vector2.Reflect(dir[i], n), owner.crossReflectLength, owner.crossMaxInkBounces - 1, bounce);
        for (int k = 1; k < bounce.Count; k++) path.Add(bounce[k]);
    }

    public void Tick(float dt)
    {
        if (state == State.Idle) return;
        timer += dt;
        if (state == State.Warning)
        {
            float k = Mathf.Clamp01(timer / Mathf.Max(0.01f, owner.crossWarning));
            Color c = owner.inkColor;
            c.a = Mathf.Lerp(0.35f, 0.9f, k);
            if (k > 0.7f && Mathf.Sin(timer * 40f) < 0f) c.a *= 0.4f;
            for (int i = 0; i < 2; i++)
            {
                BuildPath(i);
                RedPenDoodle.SetLine(dashed[i], path, c, owner.dashWidth);
            }
            if (k < 1f) return;
            state = State.Ink;
            timer = 0f;
            dashed[0].enabled = dashed[1].enabled = false;
            Sfx.Play(Sfx.LoopClose, start[0], 0.9f);
            return;
        }

        float dur = Mathf.Max(0.05f, owner.crossDuration);
        float fade = Mathf.Clamp01((dur - timer) / 0.15f);
        float w = owner.crossWidth * Mathf.Clamp01(timer / 0.08f) * Mathf.Lerp(0.3f, 1f, fade);
        for (int i = 0; i < 2; i++)
        {
            BuildPath(i);
            Color c = owner.inkColor;
            c.a = fade;
            RedPenDoodle.SetLine(solid[i], path, c, w);
            Hits();
            if (state != State.Ink) return; // 打中笔杆引发离场 / 死亡：已取消
        }
        if (timer >= dur) Cancel();
    }

    void Hits()
    {
        float half = owner.crossWidth * 0.5f;
        for (int s = 0; s < path.Count - 1; s++)
        {
            Vector2 seg = path[s + 1] - path[s];
            float len = seg.magnitude;
            if (len < 1e-4f) continue;
            foreach (RaycastHit2D h in Physics2D.CircleCastAll(path[s], half, seg / len, len))
            {
                Collider2D col = h.collider;
                if (col == null) continue;
                PlayerCollider pc = col.GetComponent<PlayerCollider>();
                if (pc != null)
                {
                    if (hit.Add(pc.GetInstanceID())) pc.TakeHit(owner.inkDamage, "RedInk", owner.gameObject);
                    continue;
                }
                Bait bait = col.GetComponentInParent<Bait>();
                if (bait != null)
                {
                    if (hit.Add(bait.GetInstanceID())) bait.Hurt(owner.inkDamage);
                    continue;
                }
                if (s == 0) continue; // 只有被墨线反射过的段才打得到红笔自己
                IBossTarget t = BossDamage.FindTarget(col);
                if (t == null || t.Boss != owner || !hit.Add(col.GetInstanceID())) continue;
                owner.OnReflectedInk(t, h.point, seg / len);
                if (state != State.Ink) return;
            }
        }
    }
}

/// <summary>
/// 红笔老师第二阶段的"零分圈"（T29）：在玩家周围画一个带缺口的大圈。虚线预警 zeroWarning 秒后变成实线，
/// 在 zeroDuration 秒内从 zeroRadius 缩到 zeroEndRadius（待在圈里会被线扫到），碰到实线受伤，从缺口出去不受伤。
/// 缺口方向随机，但保证缺口外面在可活动范围里。
/// </summary>
public class RedPenZero
{
    enum State { Idle, Warning, Ink }

    readonly RedPenGrader owner;
    readonly LineRenderer dashed, solid;
    readonly List<Vector2> pts = new List<Vector2>();
    State state;
    float timer;
    Vector2 center;
    float gapAngle;
    float radius;
    bool damaged;
    bool hasPrev;
    float prevDist;

    public bool Busy { get { return state != State.Idle; } }
    public bool Inked { get { return state == State.Ink; } }

    public RedPenZero(RedPenGrader owner, Transform root, Material solidMat, Material dashMat, int layerId)
    {
        this.owner = owner;
        dashed = RedPenDoodle.NewLine(root, "ZeroDash", dashMat, layerId, 20, 0.35f);
        solid = RedPenDoodle.NewLine(root, "ZeroInk", solidMat, layerId, 21);
    }

    public void Begin(Vector2 c)
    {
        state = State.Warning;
        timer = 0f;
        damaged = false;
        hasPrev = false;
        center = c;
        radius = owner.zeroRadius;
        Rect a = EnemyDropIn.PlayArea();
        Vector2 toMid = a.center - c;
        gapAngle = Mathf.Atan2(toMid.y, toMid.x); // 兜底：朝场地中间开口
        for (int i = 0; i < 12; i++)
        {
            float t = Random.value * Mathf.PI * 2f;
            if (!a.Contains(c + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * (radius + 0.8f))) continue;
            gapAngle = t;
            break;
        }
    }

    public void Cancel()
    {
        state = State.Idle;
        if (dashed != null) dashed.enabled = false;
        if (solid != null) solid.enabled = false;
    }

    /// <summary>缺口的半角（弧度）：缺口宽度（世界单位）固定，圈越小角度越大。</summary>
    float HalfGap { get { return Mathf.Asin(Mathf.Clamp01(owner.zeroGap * 0.5f / Mathf.Max(0.1f, radius))); } }

    void BuildRing()
    {
        pts.Clear();
        const int n = 56;
        float half = HalfGap;
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.Lerp(gapAngle + half, gapAngle + Mathf.PI * 2f - half, (float)i / n);
            pts.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
    }

    public void Tick(float dt)
    {
        if (state == State.Idle) return;
        timer += dt;
        Color c = owner.inkColor;
        if (state == State.Warning)
        {
            float k = Mathf.Clamp01(timer / Mathf.Max(0.01f, owner.zeroWarning));
            c.a = Mathf.Lerp(0.35f, 0.9f, k);
            if (k > 0.75f && Mathf.Sin(timer * 40f) < 0f) c.a *= 0.4f;
            BuildRing();
            RedPenDoodle.SetLine(dashed, pts, c, owner.dashWidth);
            if (k < 1f) return;
            state = State.Ink;
            timer = 0f;
            dashed.enabled = false;
            Sfx.Play(Sfx.LoopClose, center, 1f);
            return;
        }

        float f = Mathf.Clamp01(timer / Mathf.Max(0.05f, owner.zeroDuration));
        radius = Mathf.Lerp(owner.zeroRadius, Mathf.Min(owner.zeroRadius, owner.zeroEndRadius), f);
        BuildRing();
        c.a = Mathf.Clamp01((1f - f) * 8f);
        RedPenDoodle.SetLine(solid, pts, c, owner.zeroWidth);
        HitPlayer();
        if (state == State.Ink && f >= 1f) Cancel();
    }

    void HitPlayer()
    {
        GameObject player = TargetService.Player;
        PlayerCollider pc = player != null ? player.GetComponentInChildren<PlayerCollider>() : null;
        if (pc == null) return;
        Vector2 to = (Vector2)pc.transform.position - center;
        float d = to.magnitude - radius; // <0 在圈内
        bool crossed = hasPrev && prevDist * d < 0f; // 一帧里跨过线也算
        hasPrev = true;
        prevDist = d;
        if (damaged || (!crossed && Mathf.Abs(d) > owner.zeroWidth * 0.5f + owner.zeroHitMargin)) return;
        float off = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg, gapAngle * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
        if (off <= HalfGap) return;
        damaged = true;
        pc.TakeHit(owner.inkDamage, "RedInk", owner.gameObject);
    }
}
