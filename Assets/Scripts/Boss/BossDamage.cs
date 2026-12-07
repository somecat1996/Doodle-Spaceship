using System.Collections.Generic;
using UnityEngine;

/// <summary>打中 Boss 的哪个区域：决定伤害倍率（见 PageBoss）。</summary>
public enum BossHitZone
{
    /// <summary>本体：伤害 × bodyDamageMultiplier（最少 minBodyDamage）。</summary>
    Body,
    /// <summary>身体部位（触手、炮台等）：正常伤害，部位自己计血。</summary>
    Part,
    /// <summary>弱点（BossWeakPoint）：只认画圈，走 PageBoss.DamageWeakPoint，大量伤害。</summary>
    WeakPoint,
}

/// <summary>伤害来源（统计、露出弱点的计数条件、方向判定会用到）。</summary>
public enum BossDamageSource
{
    /// <summary>子弹（含被墨线反弹的子弹、倒戈敌人的子弹）。</summary>
    Bullet,
    /// <summary>画圈。</summary>
    Loop,
    /// <summary>激光（LaserShooter 的激光、铅笔母舰被反射回来的直尺激光）。</summary>
    Laser,
    /// <summary>被墨线反弹或倒戈的敌人冲撞（Dog 冲刺、倒戈墨渍等）。</summary>
    Ram,
    /// <summary>老师的范围攻击（T5 预留）。</summary>
    Teacher,
    Other,
}

/// <summary>露出弱点的原因（PageBoss.WeakPointExposeRequested / CombatEvents.OnBossWeakPointExposeRequested 的参数）。</summary>
public enum BossExposeReason
{
    /// <summary>一个部位被打掉。</summary>
    PartBroken,
    /// <summary>某个部位累计受伤达到 PageBoss.partDamageExposeThreshold。</summary>
    PartDamage,
    /// <summary>墨水瓶第二阶段：被反弹 / 倒戈的 Dog 撞瓶身累计达到次数。</summary>
    DogRams,
    /// <summary>铅笔母舰：被墨线反射回去的直尺激光打中自己；红笔老师：反射回去的画叉墨痕打中笔杆。</summary>
    LaserReflected,
    /// <summary>橡皮王：反弹子弹命中背面累计达到次数。</summary>
    BackHits,
    /// <summary>橡皮王：冲刺撞墙发晕。</summary>
    WallStun,
    /// <summary>其他。</summary>
    Other,
    /// <summary>T2 兜底：一个阶段里太久没露出过弱点，强制露出（也用于调试键）。</summary>
    Forced,
    /// <summary>红笔老师第二阶段：倒戈敌人撞红笔累计达到次数（T29）。</summary>
    AllyRams,
}

/// <summary>一次对 Boss 的伤害。damage 是"原始伤害"（打部位时的正常伤害），本体倍率由 PageBoss 统一处理。</summary>
public struct BossHitInfo
{
    public int damage;
    public BossDamageSource source;
    /// <summary>造成伤害的对象（子弹、狗、激光的发射者等，可能为 null）。</summary>
    public GameObject instigator;
    /// <summary>来向（伤害物的运动方向，世界坐标，可能为零向量 = 未知）。橡皮王用它判断背面。</summary>
    public Vector2 direction;
    /// <summary>命中点（世界坐标）。</summary>
    public Vector2 point;
    /// <summary>子弹来源时：这颗子弹是否被墨线反弹过。</summary>
    public bool reflected;

    public BossHitInfo(int damage, BossDamageSource source, GameObject instigator, Vector2 direction, Vector2 point)
    {
        this.damage = damage;
        this.source = source;
        this.instigator = instigator;
        this.direction = direction;
        this.point = point;
        reflected = false;
    }
}

/// <summary>
/// 统一的"可受伤 Boss 目标"入口：Boss 本体（PageBoss）、身体部位（InklingTentacle、PencilTurret）、
/// 以及 T2 的弱点都实现它，并在启用时登记到 TargetService（RegisterBossTarget）。
///
/// 伤害来源（反弹子弹、画圈、激光、Dog 冲撞、倒戈敌人）找到目标后统一调 TakeBossHit：
///  - 碰撞类：collider.GetComponentInParent&lt;IBossTarget&gt;()（部位挂在自己的物体上，会先于本体被找到）。
///  - 区域类（画圈、范围攻击）：TargetService.CopyBossTargets 遍历，用 OverlapsLoop / AimPosition 判断。
///  - 倒戈敌人找目标：TargetService.NearestHostileTarget（同时考虑普通敌人和 Boss 目标）。
/// </summary>
public interface IBossTarget
{
    /// <summary>所属 Boss（本体返回自己）。</summary>
    PageBoss Boss { get; }

    BossHitZone Zone { get; }

    /// <summary>当前能不能被打（部位已断、Boss 已死、Boss 离场时为 false）。</summary>
    bool CanBeHit { get; }

    /// <summary>倒戈敌人瞄准 / 面向用的点（位置会随部位移动）。</summary>
    Transform AimTransform { get; }

    /// <summary>画圈是否圈住了它（margin = InkSystem.enemyLoopMargin）。</summary>
    bool OverlapsLoop(List<Vector2> polygon, float margin);

    /// <summary>受到一次伤害，返回实际扣掉的血量（0 = 没有生效，例如被挡下）。</summary>
    int TakeBossHit(BossHitInfo hit);
}

/// <summary>Boss 伤害相关的小工具。</summary>
public static class BossDamage
{
    /// <summary>
    /// 碰撞体 col 对应的 Boss 目标（部位优先，因为部位的组件就在碰撞体所在物体上）；
    /// 不是 Boss 或当前不能被打时返回 null。
    /// </summary>
    public static IBossTarget FindTarget(Collider2D col)
    {
        if (col == null) return null;
        IBossTarget t = col.GetComponentInParent<IBossTarget>();
        if (t == null || !t.CanBeHit) return null;
        return t;
    }

    /// <summary>
    /// 子弹（Bullet 标签的碰撞体）打中 Boss 目标时的通用结算：发统计事件（OnBulletHitTarget），
    /// 伤害 = 子弹伤害（最少 1）+ Heavy Ink 加成，来向 = 子弹速度方向。返回实际扣血。
    /// </summary>
    public static int HitByBullet(IBossTarget target, Collider2D bulletCol)
    {
        if (target == null || bulletCol == null || !target.CanBeHit) return 0;
        BasicBullet bullet = bulletCol.GetComponentInParent<BasicBullet>();
        // T22：Boss 自己射出、还没被反弹的子弹不伤自己的本体和部位（发射时设 Shooter = Boss）
        if (bullet != null && !bullet.IsReflected && !bullet.IsAllyBullet && bullet.Shooter != null
            && target.Boss != null && bullet.Shooter == target.Boss.gameObject) return 0;
        Damage src = bulletCol.GetComponentInParent<Damage>();
        int dmg = (src != null ? Mathf.Max(1, src.Damage()) : 1) + CombatRules.BulletBonusVsEnemy(bulletCol);

        Rigidbody2D rb = bulletCol.attachedRigidbody;
        Vector2 v = rb != null ? rb.linearVelocity : Vector2.zero;
        Vector2 p = bulletCol.transform.position;

        BossHitInfo hit = new BossHitInfo(dmg, BossDamageSource.Bullet, bulletCol.gameObject, v, p);
        hit.reflected = bullet != null && bullet.IsReflected;
        Component c = target as Component;
        CombatEvents.RaiseBulletHitTarget(c != null ? c.gameObject : null, bullet); // 统计用（扣血前）
        int applied = target.TakeBossHit(hit);
        if (bullet != null && bullet.IsAllyBullet) CombatEvents.RaiseAllyDamage(bullet.Shooter, c != null ? c.gameObject : null, applied, true); // 倒戈统计
        return applied;
    }

    /// <summary>点到多边形：在多边形内，或离边不超过 margin。</summary>
    public static bool PointInLoop(Vector2 p, List<Vector2> polygon, float margin)
    {
        if (polygon == null || polygon.Count < 3) return false;
        if (InkGeometry.PointInPolygon(p, polygon)) return true;
        return margin > 0f && InkGeometry.DistanceToPolygonEdge(p, polygon) <= margin;
    }
}
