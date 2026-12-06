using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Inkling 的一条墨水触手：独立的受击部位。由 Inkling 创建和驱动，参数都读 owner 的字段。
///
///  - 形状：从瓶口沿 baseAngle 伸出，沿长度逐渐弯曲（curlSign 决定往哪边卷），末端缓慢摆动；LineRenderer 画，宽度从根到梢变细。
///  - 碰撞：沿触手放几个 CircleCollider2D（触发器，Enemy 标签），每帧跟着形状移动；挂自己的运动学刚体，碰撞回调只发给本物体。
///  - 是 Boss 的身体部位（IBossTarget，Zone = Part），启用时登记到 TargetService：
///    子弹、画圈、激光、被反弹 / 倒戈的敌人冲撞都吃正常伤害；扣血后报告给 owner（PageBoss.ReportPartDamage）。
///  - 被激活的子弹（Bullet 标签）打中：扣血、闪烁；血量归零 → 碰撞体关闭、缩回，并在触手中段留下一摊墨迹。
///  - 玩家碰到触手受 owner.contactDamage 伤害（实现 Damage 接口）。
///  - 每 owner.shootInterval 秒从末端吐一颗墨点子弹（由 owner 走对象池生成）。
/// </summary>
public class InklingTentacle : MonoBehaviour, Damage, IBossTarget
{
    const int Points = 20;
    const int ColliderCount = 6;

    public int Health { get; private set; }
    public bool Broken { get; private set; }
    /// <summary>缩回动画也播完了。</summary>
    public bool Gone { get; private set; }
    /// <summary>末端（世界坐标）。</summary>
    public Vector2 Tip { get { return pts[Points - 1]; } }

    Inkling owner;
    int index;
    float baseAngle;
    float curlSign;
    float phase;
    float extension;      // 0~1，入场伸出 / 打断缩回
    float shootTimer;
    float flashTimer;
    float retractTimer;
    Color flashColor;
    GameObject lastShot;  // 刚从自己末端吐出的子弹：短时间内不算打中自己
    float lastShotTime;

    LineRenderer line;
    CircleCollider2D[] colliders;
    Transform aimPoint;   // 触手中段（倒戈敌人瞄准用），Rebuild 时跟着移动
    readonly Vector3[] pts = new Vector3[Points];

    public void Setup(Inkling owner, int index, float baseAngle, float curlSign, float phase, float shootDelay, Material mat, int sortingLayerId, int sortingOrder)
    {
        this.owner = owner;
        this.index = index;
        this.baseAngle = baseAngle;
        this.curlSign = curlSign;
        this.phase = phase;
        Health = Mathf.Max(1, owner.MaxTentacleHealth);
        shootTimer = -Mathf.Max(0f, shootDelay);
        gameObject.tag = "Enemy";

        Rigidbody2D rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;
        rb.gravityScale = 0f;

        colliders = new CircleCollider2D[ColliderCount];
        for (int i = 0; i < ColliderCount; i++)
        {
            CircleCollider2D c = gameObject.AddComponent<CircleCollider2D>();
            c.isTrigger = true;
            c.enabled = false; // 伸出一定长度后再打开
            colliders[i] = c;
        }

        GameObject ap = new GameObject("AimPoint");
        ap.transform.SetParent(transform, false);
        aimPoint = ap.transform;

        line = gameObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = Points;
        line.material = mat;
        line.numCapVertices = 4;
        line.numCornerVertices = 2;
        line.sortingLayerID = sortingLayerId;
        line.sortingOrder = sortingOrder;
        line.widthMultiplier = 1f;
        line.widthCurve = new AnimationCurve(
            new Keyframe(0f, owner.tentacleBaseWidth),
            new Keyframe(0.75f, Mathf.Lerp(owner.tentacleBaseWidth, owner.tentacleTipWidth, 0.6f)),
            new Keyframe(1f, owner.tentacleTipWidth));
        SetColor(owner.inkColor);
        Rebuild();
    }

    /// <summary>入场时由 owner 设置伸出比例。</summary>
    public void SetExtension(float e)
    {
        if (Broken) return;
        extension = Mathf.Clamp01(e);
    }

    void Update()
    {
        if (owner == null || Gone) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // 暂停/选卡

        if (Broken)
        {
            retractTimer += dt;
            float d = Mathf.Max(0.01f, owner.retractDuration);
            extension = 1f - Mathf.Clamp01(retractTimer / d);
            if (extension <= 0f)
            {
                Gone = true;
                line.enabled = false;
                return;
            }
        }
        else if (owner.TentaclesActive)
        {
            shootTimer += dt;
            if (shootTimer >= owner.CurrentShootInterval)
            {
                shootTimer = 0f;
                lastShot = owner.ShootFrom(this);
                lastShotTime = Time.time;
            }
        }

        if (flashTimer > 0f) flashTimer -= dt;
    }

    void LateUpdate()
    {
        if (owner == null || Gone) return;
        Rebuild();
        float k = owner.flashTime > 0f ? Mathf.Clamp01(flashTimer / owner.flashTime) : 0f;
        Color c = Color.Lerp(owner.inkColor, flashColor, k);
        if (Broken) c.a *= Mathf.Lerp(0.5f, 1f, extension);
        SetColor(c);
    }

    void SetColor(Color c)
    {
        line.startColor = c;
        line.endColor = c;
    }

    /// <summary>按当前时间、伸出比例重算触手的点和碰撞体位置。</summary>
    void Rebuild()
    {
        Vector2 origin = owner.MouthPosition;
        transform.position = new Vector3(origin.x, origin.y, transform.position.z);

        float len = Mathf.Max(0.05f, owner.tentacleLength * extension);
        float seg = len / (Points - 1);
        float t = Time.time * owner.swaySpeed + phase;
        Vector2 p = origin;
        for (int i = 0; i < Points; i++)
        {
            pts[i] = p;
            float s = (float)i / (Points - 1);
            // 越靠末端弯得越多、摆得越大；摆动沿触手向外传播（相位随 s 变化）
            float ang = baseAngle + curlSign * owner.tentacleCurl * s * s
                      + owner.swayAmplitude * s * s * Mathf.Sin(t - s * 2.2f);
            float r = ang * Mathf.Deg2Rad;
            p += new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * seg;
        }
        line.SetPositions(pts);
        if (aimPoint != null) aimPoint.position = pts[Mathf.RoundToInt(0.6f * (Points - 1))];

        // 碰撞体沿触手均匀分布，末端那个最靠外（墨点子弹从这里吐出，离开它后才会激活）
        bool on = !Broken && extension >= 0.5f && !owner.IsAway; // Boss 离场期间碰撞体保持关闭（弱点流程关掉后这里不能再打开）
        for (int i = 0; i < ColliderCount; i++)
        {
            float s = (float)(i + 1) / ColliderCount;
            int pi = Mathf.Clamp(Mathf.RoundToInt(s * (Points - 1)), 0, Points - 1);
            CircleCollider2D c = colliders[i];
            c.offset = (Vector2)pts[pi] - origin;
            float w = Mathf.Lerp(owner.tentacleBaseWidth, owner.tentacleTipWidth, s) * 0.5f;
            c.radius = Mathf.Max(owner.tentacleMinHitRadius, w + owner.tentacleHitPadding);
            if (c.enabled != on) c.enabled = on;
        }
    }

    // ---------------- 受伤（IBossTarget：部位） ----------------

    void OnEnable() { TargetService.RegisterBossTarget(this); }
    void OnDisable() { TargetService.UnregisterBossTarget(this); }

    public PageBoss Boss { get { return owner; } }
    public BossHitZone Zone { get { return BossHitZone.Part; } }
    /// <summary>没断、伸出到一半以上（碰撞体打开）、Boss 还活着时能被打。</summary>
    public bool CanBeHit { get { return owner != null && !Broken && !owner.IsDead && !owner.IsAway && extension >= 0.5f; } }
    public Transform AimTransform { get { return aimPoint != null ? aimPoint : transform; } }

    /// <summary>画圈：沿触手的任一个碰撞圆心被圈住（或离圈的边不超过 margin + 碰撞半径）就算。</summary>
    public bool OverlapsLoop(List<Vector2> polygon, float margin)
    {
        if (colliders == null) return false;
        Vector2 origin = transform.position;
        for (int i = 0; i < colliders.Length; i++)
        {
            CircleCollider2D c = colliders[i];
            if (c == null) continue;
            if (BossDamage.PointInLoop(origin + c.offset, polygon, margin + c.radius)) return true;
        }
        return false;
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (!CanBeHit || !collision.CompareTag("Bullet")) return;
        if (lastShot != null && Time.time - lastShotTime < owner.selfHitGrace && collision.attachedRigidbody != null
            && collision.attachedRigidbody.gameObject == lastShot) return;
        BossDamage.HitByBullet(this, collision);
    }

    /// <summary>部位受伤：正常伤害（不乘本体倍率）。返回实际扣血。</summary>
    /// <summary>调试面板（T19）：直接打断这条触手（不管是否伸出），按子弹伤害上报。</summary>
    public void DebugBreak()
    {
        if (owner == null || Broken || owner.IsDead) return;
        int applied = Health;
        Health = 0;
        Broken = true;
        retractTimer = 0f;
        for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
        Vector2 p = pts[Mathf.RoundToInt(0.6f * (Points - 1))];
        owner.OnTentacleBroken(this, p);
        owner.ReportPartDamage(this, applied, new BossHitInfo(applied, BossDamageSource.Bullet, null, Vector2.zero, p), true);
    }

    public int TakeBossHit(BossHitInfo hit)
    {
        if (!CanBeHit || hit.damage <= 0) return 0;
        int applied = Mathf.Min(hit.damage, Health);
        Health -= hit.damage;
        flashTimer = owner.flashTime;
        flashColor = owner.hitFlashColor;
        owner.OnTentacleHit(this);
        bool broken = false;
        if (Health <= 0)
        {
            Health = 0;
            Broken = true;
            broken = true;
            retractTimer = 0f;
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
            owner.OnTentacleBroken(this, pts[Mathf.RoundToInt(0.6f * (Points - 1))]);
        }
        owner.ReportPartDamage(this, applied, hit, broken);
        return applied;
    }

    public int Damage()
    {
        return owner != null ? owner.contactDamage : 1;
    }
}
