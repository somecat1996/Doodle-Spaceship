using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 橡皮怪：就位后会主动飞向附近最近的墨线，贴着墨线"擦"一小会儿就把那一整笔擦掉，
/// 擦完停顿片刻（给玩家画圈/引子弹打它的窗口）。附近没有墨线时退化为普通三棱镜，
/// 但射击频率很低。墨线系统关闭（F1）或不存在时完全按普通三棱镜行为运作。
/// 复用三棱镜预制体与蓄力动画（动画事件调用 ShootPrism / CanShoot）。
/// </summary>
public class EnemyEraser : EnemyPrism
{
    [Header("橡皮")]
    [Tooltip("能发现墨线的距离（世界单位）")]
    public float detectRadius = 6f;
    [Tooltip("追墨线时的移动速度")]
    public float chaseSpeed = 2.2f;
    [Tooltip("离墨线多近算碰到")]
    public float eraseRadius = 0.3f;
    [Tooltip("贴着墨线擦多久才擦掉整笔（秒）")]
    public float rubTime = 0.35f;
    [Tooltip("擦掉一笔后原地停顿的时间（秒）")]
    public float eraseCooldown = 1.2f;
    [Tooltip("擦线时左右摇摆的角度（度）")]
    public float rubWobbleAngle = 18f;
    [Tooltip("附近没有墨线时是否射击")]
    public bool shootWhenIdle = true;
    [Tooltip("擦除残影颜色")]
    public Color eraseFxColor = new Color(0.55f, 0.55f, 0.6f, 0.8f);
    [Tooltip("擦除残影持续时间（秒）")]
    public float eraseFxDuration = 0.35f;

    InkStroke target;       // 当前追的那一笔
    bool chasing;           // 是否正在追/擦墨线（追线时不开火）
    float rubTimer;
    float cooldownTimer;

    protected override void Move()
    {
        // 入场阶段与普通敌人一致
        if (!inPosition)
        {
            base.Move();
            return;
        }

        // 策反中不擦玩家的墨线，改为擦敌方子弹（T10）：追最近的敌方子弹，碰到就擦掉；附近没有子弹时按普通三棱镜行为（朝最近的原阵营敌人射击）
        if (IsAlly)
        {
            target = null;
            rubTimer = 0f;
            chasing = AllyEraseBullets();
            if (!chasing) base.Move();
            CheckRange();
            return;
        }

        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
            chasing = false;
            base.Move(); // 原地朝向玩家
            return;
        }

        InkStroke stroke;
        Vector2 point;
        if (!FindNearestInk(out stroke, out point))
        {
            chasing = false;
            target = null;
            rubTimer = 0f;
            base.Move();
            return;
        }

        chasing = true;
        if (stroke != target)
        {
            target = stroke;
            rubTimer = 0f;
        }

        Vector2 pos = transform.position;
        Vector2 to = point - pos;
        float dist = to.magnitude;
        if (dist > 1e-4f)
            direction = to / dist;

        if (dist > eraseRadius)
        {
            // 靠近墨线，不越过最近点
            float step = Mathf.Min(chaseSpeed * Time.deltaTime, dist - eraseRadius * 0.5f);
            transform.position += (Vector3)(direction * step);
            Rotate(direction);
        }
        else
        {
            // 贴着墨线来回擦
            rubTimer += Time.deltaTime;
            Rotate(direction);
            transform.rotation *= Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 40f) * rubWobbleAngle);
            if (rubTimer >= rubTime)
                Erase(stroke);
        }

        CheckRange();
    }

    static readonly List<BasicBullet> bulletBuffer = new List<BasicBullet>();

    /// <summary>倒戈：追最近的敌方子弹并擦掉附近的；附近有子弹可追时返回 true（这时不开火）。</summary>
    bool AllyEraseBullets()
    {
        AllySettings cfg = AllySettings.Current;
        Vector2 pos = transform.position;
        float eraseR2 = cfg.eraserBulletRadius * cfg.eraserBulletRadius;
        float bestD2 = cfg.eraserBulletDetect * cfg.eraserBulletDetect;
        BasicBullet best = null;
        int erased = 0;
        BasicBullet.CopyActive(bulletBuffer);
        for (int i = 0; i < bulletBuffer.Count; i++)
        {
            BasicBullet b = bulletBuffer[i];
            // 只擦敌方子弹：倒戈子弹、被墨线反弹过的（玩家的输出）不擦
            if (b == null || !b.isActiveAndEnabled || b.IsAllyBullet || b.IsReflected) continue;
            float d2 = ((Vector2)b.transform.position - pos).sqrMagnitude;
            if (d2 <= eraseR2)
            {
                b.Die();
                erased++;
                continue;
            }
            if (d2 < bestD2) { bestD2 = d2; best = b; }
        }
        bulletBuffer.Clear();
        if (erased > 0)
            transform.rotation *= Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 40f) * rubWobbleAngle); // 擦的动作
        if (best == null) return erased > 0;

        Vector2 to = (Vector2)best.transform.position - pos;
        float dist = to.magnitude;
        if (dist > 1e-4f)
        {
            direction = to / dist;
            Vector3 np = transform.position + (Vector3)(direction * Mathf.Min(cfg.eraserChaseSpeed * Time.deltaTime, dist));
            Rect area = EnemyDropIn.PlayArea(); // 不追出可玩区域（免得飞出范围被移除）
            np.x = Mathf.Clamp(np.x, area.xMin, area.xMax);
            np.y = Mathf.Clamp(np.y, area.yMin, area.yMax);
            transform.position = np;
            Rotate(direction);
        }
        return true;
    }

    public override void Shoot()
    {
        // 追线、擦完停顿时不开始蓄力；已经开始的蓄力照常由动画事件完成
        if (!shootWhenIdle || chasing || cooldownTimer > 0f)
            return;
        base.Shoot();
    }

    /// <summary>在 detectRadius 内找最近的一笔可碰撞墨线及其上的最近点。墨线关闭时返回 false。</summary>
    bool FindNearestInk(out InkStroke best, out Vector2 bestPoint)
    {
        best = null;
        bestPoint = Vector2.zero;
        InkSystem ink = InkSystem.Instance;
        if (ink == null || !ink.inkEnabled) return false;

        Vector2 pos = transform.position;
        float bestD2 = detectRadius * detectRadius;
        Transform root = ink.transform;
        for (int c = 0; c < root.childCount; c++)
        {
            InkStroke s = root.GetChild(c).GetComponent<InkStroke>();
            if (s == null || !s.IsSolid) continue; // 跳过画圈闪光、提示圈
            List<Vector2> pts = s.Points;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                float t;
                Vector2 p = InkGeometry.ClosestPointOnSegment(pos, pts[i], pts[i + 1], out t);
                float d2 = (p - pos).sqrMagnitude;
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    best = s;
                    bestPoint = p;
                }
            }
        }
        return best != null;
    }

    void Erase(InkStroke stroke)
    {
        if (stroke != null)
        {
            InkEraseFx.Spawn(new List<Vector2>(stroke.Points), stroke.GetComponent<LineRenderer>(), eraseFxColor, eraseFxDuration);
            // 如果擦的是玩家正在画的那一笔，InkSystem 会在下一帧看到它已销毁，按住右键时从飞船处重新起笔
            Destroy(stroke.gameObject);
        }
        target = null;
        rubTimer = 0f;
        chasing = false;
        cooldownTimer = eraseCooldown;
    }
}
