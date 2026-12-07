using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 红笔老师的部位（T29）：笔帽卡扣（两个，都断掉进第二阶段）和笔夹。写法同 PencilTurret，但不攻击。
/// 部位吃正常伤害，被打掉时请求露出一次弱点（PageBoss.ReportPartDamage）。
/// </summary>
public class RedPenPart : MonoBehaviour, Damage, IBossTarget
{
    public int Health { get; private set; }
    public bool Broken { get; private set; }
    /// <summary>true = 笔帽卡扣；false = 笔夹。</summary>
    public bool IsLatch { get; private set; }

    RedPenGrader owner;
    CircleCollider2D col;
    SpriteRenderer sr;
    float flashTimer, fallTimer;
    Vector3 fallFrom;

    public void Setup(RedPenGrader owner, bool latch, int health, Vector2 localPos, float size, float radius, int layerId, int order)
    {
        this.owner = owner;
        IsLatch = latch;
        Health = Mathf.Max(1, health);
        gameObject.tag = "Enemy";
        transform.localPosition = localPos;

        Rigidbody2D rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;
        rb.gravityScale = 0f;
        col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = radius;

        GameObject v = new GameObject("Visual");
        v.transform.SetParent(transform, false);
        v.transform.localScale = new Vector3(size, size, 1f);
        sr = v.AddComponent<SpriteRenderer>();
        sr.sprite = latch ? RedPenDoodle.Latch() : RedPenDoodle.Clip();
        sr.sortingLayerID = layerId;
        sr.sortingOrder = order;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (owner == null || dt <= 0f) return;
        if (Broken)
        {
            // 往下掉、转、淡出
            fallTimer += dt;
            float k = Mathf.Clamp01(fallTimer / Mathf.Max(0.01f, owner.partFallTime));
            transform.position = fallFrom + new Vector3(0f, -1.4f * k * k, 0f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, 120f * k);
            sr.color = new Color(0.6f, 0.6f, 0.6f, 1f - k);
            if (k >= 1f) gameObject.SetActive(false);
            return;
        }
        if (flashTimer > 0f) flashTimer -= dt;
        sr.color = Color.Lerp(Color.white, owner.hitFlashColor, owner.flashTime > 0f ? Mathf.Clamp01(flashTimer / owner.flashTime) : 0f);
    }

    void OnEnable() { TargetService.RegisterBossTarget(this); }
    void OnDisable() { TargetService.UnregisterBossTarget(this); }

    public PageBoss Boss { get { return owner; } }
    public BossHitZone Zone { get { return BossHitZone.Part; } }
    public bool CanBeHit { get { return owner != null && !Broken && !owner.IsDead && !owner.IsAway; } }
    public Transform AimTransform { get { return transform; } }

    public bool OverlapsLoop(List<Vector2> polygon, float margin)
    {
        return BossDamage.PointInLoop(transform.position, polygon, margin + (col != null ? col.radius : 0f));
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (!CanBeHit || !collision.CompareTag("Bullet")) return;
        BossDamage.HitByBullet(this, collision);
    }

    public int TakeBossHit(BossHitInfo hit)
    {
        if (!CanBeHit || hit.damage <= 0) return 0;
        int applied = Mathf.Min(hit.damage, Health);
        Health -= hit.damage;
        flashTimer = owner.flashTime;
        owner.OnPartHit();
        bool broken = Health <= 0;
        if (broken) Break();
        owner.ReportPartDamage(this, applied, hit, broken);
        owner.NotifyRam(hit); // 倒戈敌人撞部位也算撞笔
        return applied;
    }

    /// <summary>调试面板：直接打掉。</summary>
    public void DebugBreak()
    {
        if (Broken || owner == null || owner.IsDead) return;
        int applied = Health;
        Break();
        owner.ReportPartDamage(this, applied, new BossHitInfo(applied, BossDamageSource.Bullet, null, Vector2.zero, transform.position), true);
    }

    void Break()
    {
        Health = 0;
        Broken = true;
        fallTimer = 0f;
        fallFrom = transform.position;
        if (col != null) col.enabled = false;
        owner.OnPartBroken(this); // 可能进第二阶段（先于露出请求，露出会排队到过场结束）
    }

    public int Damage() { return owner != null ? owner.contactDamage : 1; }
}
