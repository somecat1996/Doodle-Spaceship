using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 铅笔母舰身上的卷笔刀炮台：独立的受击部位。由 PencilCarrier 创建和驱动，参数都读 owner 的字段。
///
///  - 挂在铅笔下方（PencilCarrier 的子物体，跟着本体移动），有自己的运动学刚体，碰撞回调只发给本物体。
///  - 是 Boss 的身体部位（IBossTarget，Zone = Part），启用时登记到 TargetService：
///    子弹、画圈、LaserShooter 的激光、被反弹 / 倒戈的敌人冲撞都吃正常伤害；扣血后报告给 owner（PageBoss.ReportPartDamage，
///    被打掉时请求露出一次弱点）。
///  - 被激活的子弹（Bullet 标签）打中：扣血、闪红；血量归零 → 碰撞体关闭，冒烟、往下掉并淡出。
///  - 直尺激光扫过时直接被摧毁（PencilCarrier.RulerLaser 调 DestroyByLaser）。
///  - 每 owner.turretShootInterval 秒朝玩家发一颗三棱镜弹（由 owner 走对象池生成，出生在炮台碰撞体里，离开后才激活）。
///  - 玩家碰到炮台受 owner.contactDamage 伤害（实现 Damage 接口）。
/// </summary>
public class PencilTurret : MonoBehaviour, Damage, IBossTarget
{
    public int Health { get; private set; }
    public bool Broken { get; private set; }
    /// <summary>炮台中心（世界坐标）。</summary>
    public Vector2 Center { get { return transform.position; } }
    /// <summary>受击半径（世界单位，已含本体缩放）。</summary>
    public float Radius { get { return col != null ? col.radius * Mathf.Abs(transform.lossyScale.x) : 0f; } }

    PencilCarrier owner;
    float shootTimer;
    float flashTimer;
    float fallTimer;
    float wobblePhase;
    Vector3 restLocal;

    CircleCollider2D col;
    SpriteRenderer sr;
    Transform visual;
    LineRenderer clamp;

    public void Setup(PencilCarrier owner, int index, Vector2 localPos, float shootDelay, int sortingLayerId, int sortingOrder, Material lineMat)
    {
        this.owner = owner;
        Health = Mathf.Max(1, owner.MaxTurretHealth);
        shootTimer = -Mathf.Max(0f, shootDelay);
        wobblePhase = index * 1.3f;
        gameObject.tag = "Enemy";
        transform.localPosition = localPos;
        restLocal = localPos;

        Rigidbody2D rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;
        rb.gravityScale = 0f;

        col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = owner.turretRadius;

        warning = ShotTelegraph.Create(transform, lineMat, sortingLayerId, sortingOrder + 3, owner.turretRadius * 1.1f);
        warning.SetStyle(owner.telegraphColor, owner.telegraphAimLength);

        GameObject v = new GameObject("Sharpener");
        v.transform.SetParent(transform, false);
        v.transform.localScale = new Vector3(owner.turretSize, owner.turretSize, 1f);
        sr = v.AddComponent<SpriteRenderer>();
        sr.sprite = PencilDoodle.Sharpener();
        sr.sortingLayerID = sortingLayerId;
        sr.sortingOrder = sortingOrder;
        visual = v.transform;

        // 把卷笔刀"夹"在铅笔上的两根短线
        GameObject cl = new GameObject("Clamp");
        cl.transform.SetParent(transform, false);
        clamp = cl.AddComponent<LineRenderer>();
        clamp.useWorldSpace = false;
        clamp.material = lineMat;
        clamp.widthMultiplier = 0.05f;
        clamp.startColor = clamp.endColor = new Color(0.05f, 0.05f, 0.08f, 1f);
        clamp.sortingLayerID = sortingLayerId;
        clamp.sortingOrder = sortingOrder - 1;
        float top = -localPos.y; // 本地坐标里铅笔中线的位置
        clamp.positionCount = 4;
        clamp.SetPositions(new Vector3[]
        {
            new Vector3(-0.18f, top, 0f), new Vector3(-0.18f, owner.turretSize * 0.3f, 0f),
            new Vector3(0.18f, owner.turretSize * 0.3f, 0f), new Vector3(0.18f, top, 0f),
        });
    }

    void Update()
    {
        if (owner == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // 暂停/选卡

        if (Broken)
        {
            // 被打掉：往下掉、转一下、淡出，之后隐藏
            fallTimer += dt;
            float k = Mathf.Clamp01(fallTimer / Mathf.Max(0.01f, owner.turretFallTime));
            transform.localPosition = restLocal + new Vector3(0f, -owner.turretFallDistance * k * k, 0f);
            visual.localRotation = Quaternion.Euler(0f, 0f, 70f * k);
            Color c = new Color(0.6f, 0.6f, 0.6f, 1f - k);
            sr.color = c;
            clamp.enabled = false;
            if (k >= 1f) gameObject.SetActive(false);
            return;
        }

        // 轻微晃动
        visual.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 3f + wobblePhase) * 0.03f, 0f);

        if (owner.TurretsActive)
        {
            shootTimer += dt;
            // T22：开火前 turretTelegraph 秒显示预警（收缩红圈 + 瞄准线）
            float interval = owner.turretShootInterval;
            float warn = Mathf.Clamp(owner.turretTelegraph, 0f, Mathf.Max(0f, interval * 0.8f));
            if (warning != null)
            {
                if (warn > 0f && shootTimer >= interval - warn && shootTimer < interval)
                {
                    Vector2 c = Center;
                    Transform target = TargetService.GetAimTarget(c);
                    Vector2 dir = target != null ? (Vector2)target.position - c : Vector2.down;
                    warning.Show(c, dir, (shootTimer - (interval - warn)) / warn);
                }
                else warning.Hide();
            }
            if (shootTimer >= interval)
            {
                shootTimer = 0f;
                if (warning != null) warning.Hide();
                owner.ShootTurret(this);
            }
        }
        else if (warning != null) warning.Hide();

        if (flashTimer > 0f) flashTimer -= dt;
        float f = owner.flashTime > 0f ? Mathf.Clamp01(flashTimer / owner.flashTime) : 0f;
        sr.color = Color.Lerp(Color.white, owner.hitFlashColor, f);
    }

    // ---------------- 受伤（IBossTarget：部位） ----------------

    void OnEnable() { TargetService.RegisterBossTarget(this); }
    void OnDisable() { TargetService.UnregisterBossTarget(this); }

    public PageBoss Boss { get { return owner; } }
    public BossHitZone Zone { get { return BossHitZone.Part; } }
    public bool CanBeHit { get { return owner != null && !Broken && !owner.IsDead && !owner.IsAway; } }
    public Transform AimTransform { get { return transform; } }

    /// <summary>画圈：炮台中心被圈住，或离圈的边不超过 margin + 受击半径。</summary>
    public bool OverlapsLoop(List<Vector2> polygon, float margin)
    {
        return BossDamage.PointInLoop(Center, polygon, margin + Radius);
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (!CanBeHit || !collision.CompareTag("Bullet")) return;
        BossDamage.HitByBullet(this, collision);
    }

    /// <summary>部位受伤：正常伤害（不乘本体倍率）。返回实际扣血。</summary>
    public int TakeBossHit(BossHitInfo hit)
    {
        if (!CanBeHit || hit.damage <= 0) return 0;
        int applied = Mathf.Min(hit.damage, Health);
        Health -= hit.damage;
        flashTimer = owner.flashTime;
        owner.OnTurretHit(this);
        bool broken = Health <= 0;
        if (broken) Break();
        owner.ReportPartDamage(this, applied, hit, broken);
        return applied;
    }

    /// <summary>调试面板（T19）：直接摧毁这个炮台（不管能不能被打），按子弹伤害上报。</summary>
    public void DebugBreak()
    {
        if (Broken || owner == null || owner.IsDead) return;
        int applied = Health;
        Break();
        owner.ReportPartDamage(this, applied, new BossHitInfo(applied, BossDamageSource.Bullet, null, Vector2.zero, Center), true);
    }

    /// <summary>被直尺激光扫到：直接摧毁（不论剩多少血）。</summary>
    public void DestroyByLaser()
    {
        if (Broken || owner == null) return;
        int applied = Health;
        Break();
        owner.ReportPartDamage(this, applied, new BossHitInfo(applied, BossDamageSource.Laser, owner.gameObject, Vector2.zero, Center), true);
    }

    ShotTelegraph warning;

    void Break()
    {
        if (warning != null) warning.Hide();
        Health = 0;
        Broken = true;
        fallTimer = 0f;
        if (col != null) col.enabled = false;
        owner.OnTurretBroken(this);
    }

    public int Damage()
    {
        return owner != null ? owner.contactDamage : 1;
    }
}
