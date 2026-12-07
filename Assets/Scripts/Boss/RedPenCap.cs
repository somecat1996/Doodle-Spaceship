using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 红笔老师第二阶段飞掉的笔帽（T29）：在场上弹来弹去，capLifetime 秒后消失；碰到玩家受伤；
/// 可以被画圈 / 子弹打掉（capHealth 血），打掉给金币。不是 Boss 的身体：打掉它不露出弱点。
/// 弱点流程期间（Boss 离场）定住、半透明、不伤人，也打不到，免得干扰圈弱点。
/// </summary>
public class RedPenCap : MonoBehaviour, Damage, IBossTarget
{
    RedPenGrader owner;
    CircleCollider2D col;
    SpriteRenderer sr;
    Rect area;
    Vector2 velocity;
    float life;
    float flashTimer;

    public int Health { get; private set; }

    public static RedPenCap Launch(RedPenGrader owner, Vector2 pos, float angle, Vector2 velocity, Rect area, int layerId)
    {
        GameObject go = new GameObject("RedPenCap");
        go.tag = "Enemy";
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        RedPenCap c = go.AddComponent<RedPenCap>();
        c.owner = owner;
        c.area = area;
        c.velocity = velocity;
        c.life = owner.capLifetime;
        c.Health = Mathf.Max(1, owner.capHealth);
        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;
        rb.gravityScale = 0f;
        c.col = go.AddComponent<CircleCollider2D>();
        c.col.isTrigger = true;
        c.col.radius = owner.capRadius;
        GameObject v = new GameObject("Visual");
        v.transform.SetParent(go.transform, false);
        v.transform.localScale = new Vector3(owner.capLength, owner.capLength, 1f);
        c.sr = v.AddComponent<SpriteRenderer>();
        c.sr.sprite = RedPenDoodle.Cap();
        c.sr.sortingLayerID = layerId;
        c.sr.sortingOrder = 5;
        go.SetActive(true);
        return c;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (owner == null || owner.IsDead) { Destroy(gameObject); return; }
        bool frozen = owner.WeakPointBusy;
        col.enabled = !frozen;
        if (flashTimer > 0f) flashTimer -= dt;
        Color c = Color.Lerp(Color.white, owner.hitFlashColor, owner.flashTime > 0f ? Mathf.Clamp01(flashTimer / owner.flashTime) : 0f);
        c.a = frozen ? 0.35f : life < 2f && Mathf.Repeat(life * 6f, 1f) < 0.5f ? 0.5f : 1f; // 快消失时闪
        sr.color = c;
        if (frozen) return;

        life -= dt;
        if (life <= 0f) { Pop(0); return; }
        Vector2 p = (Vector2)transform.position + velocity * dt;
        if (p.x < area.xMin) { p.x = area.xMin; velocity.x = Mathf.Abs(velocity.x); }
        else if (p.x > area.xMax) { p.x = area.xMax; velocity.x = -Mathf.Abs(velocity.x); }
        if (p.y < area.yMin) { p.y = area.yMin; velocity.y = Mathf.Abs(velocity.y); }
        else if (p.y > area.yMax) { p.y = area.yMax; velocity.y = -Mathf.Abs(velocity.y); }
        transform.position = new Vector3(p.x, p.y, 0f);
        transform.Rotate(0f, 0f, 200f * dt);
    }

    void Pop(int coins)
    {
        owner.OnCapGone(transform.position, coins);
        Destroy(gameObject);
    }

    void OnEnable() { TargetService.RegisterBossTarget(this); }
    void OnDisable() { TargetService.UnregisterBossTarget(this); }

    public PageBoss Boss { get { return owner; } }
    public BossHitZone Zone { get { return BossHitZone.Part; } }
    public bool CanBeHit { get { return owner != null && !owner.IsDead && Health > 0 && !owner.WeakPointBusy; } }
    public Transform AimTransform { get { return transform; } }

    public bool OverlapsLoop(List<Vector2> polygon, float margin)
    {
        return BossDamage.PointInLoop(transform.position, polygon, margin);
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
        CombatEvents.RaiseBossHit(this, applied, hit); // 打击反馈（不走 ReportPartDamage：打笔帽不算打 Boss 部位）
        if (Health <= 0) Pop(owner.moneyPerCap);
        return applied;
    }

    public int Damage() { return owner != null ? owner.contactDamage : 1; }
}
