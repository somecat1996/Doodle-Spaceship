using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战斗相关的全局静态事件。发事件的一方只调用 RaiseXxx，订阅方自行在 OnDestroy 里取消订阅。
/// </summary>
public static class CombatEvents
{
    /// <summary>敌人被击杀（不含飞出范围、玩家死亡时的清场）。参数：死亡位置、敌人对象（即将被销毁）。</summary>
    public static event Action<Vector3, GameObject> OnEnemyKilled;

    /// <summary>升级。参数：升到的等级。</summary>
    public static event Action<int> OnLevelUp;

    /// <summary>子弹被墨线反弹。参数：子弹、是否是这颗子弹第一次被反弹。</summary>
    public static event Action<BasicBullet, bool> OnBulletReflected;

    /// <summary>
    /// 画出闭合圈（伤害结算之后）。参数：圈的多边形顶点、圈内敌人（含本次被打死的，health ≤ 0；含策反中的）。
    /// 两个列表都由发事件方复用，订阅方不要保存引用。
    /// </summary>
    public static event Action<List<Vector2>, List<BasicEnemy>> OnLoopClosed;

    /// <summary>升级选卡时选中了一个模组（Apply 之后）。参数：模组。</summary>
    public static event Action<RunMod> OnModPicked;

    /// <summary>
    /// 子弹打中敌人或 Boss（扣血之前，挡下的不算）。参数：被打中的对象、子弹（可能为 null）。
    /// 用于统计"反弹击杀"等，打中后同步触发的击杀事件可据此判断击杀来源。
    /// </summary>
    public static event Action<GameObject, BasicBullet> OnBulletHitTarget;

    /// <summary>
    /// 玩家受到伤害（已通过无敌判定，扣血之前）。参数：伤害值、来源种类（Bullet / Collision / Teacher / Laser / Other）、来源对象（可能为 null）。
    /// </summary>
    public static event Action<int, string, GameObject> OnPlayerDamaged;

    /// <summary>
    /// Boss 请求露出弱点（部位被打掉、部位累计受伤够了、Dog 撞瓶身够次数、反射激光打中自己、背面命中够次数、撞墙发晕）。
    /// 参数：Boss、原因。T2 的弱点系统订阅它（也可以订阅 PageBoss.WeakPointExposeRequested）。
    /// </summary>
    public static event Action<PageBoss, BossExposeReason> OnBossWeakPointExposeRequested;

    // ---------------- 倒戈（T10）：统计倒戈输出用 ----------------

    /// <summary>敌人被倒戈（新倒戈，刷新时间不算）。参数：敌人。</summary>
    public static event Action<BasicEnemy> OnEnemyTurned;

    /// <summary>
    /// 倒戈单位造成了伤害（子弹、冲撞、激光、图钉、墨水爆开）。参数：倒戈单位（可能为 null：不知道是谁射的倒戈子弹）、
    /// 被打的对象、实际扣血、是否是 Boss 目标（本体 / 部位）。
    /// </summary>
    public static event Action<GameObject, GameObject, int, bool> OnAllyDamage;

    /// <summary>
    /// 倒戈单位打死了原阵营敌人（在 OnEnemyKilled 之前发）。参数：被打死的敌人、倒戈单位（可能为 null）。
    /// </summary>
    public static event Action<GameObject, GameObject> OnAllyKill;

    /// <summary>倒戈结束时墨水爆开。参数：爆开的敌人、位置、炸到的目标数（敌人 + Boss 目标）。</summary>
    public static event Action<BasicEnemy, Vector2, int> OnAllyBurst;

    // ---------------- T16：只给音效 / 表现用的事件 ----------------

    /// <summary>降落的敌人落地。参数：落点。</summary>
    public static event Action<Vector3> OnEnemyLanded;

    /// <summary>老师的粉笔擦落地（伤害结算前）。参数：落点。</summary>
    public static event Action<Vector2> OnTeacherStrikeImpact;

    /// <summary>（T17）敌人受到伤害（BasicEnemy.Hurt，已扣血、死亡结算之前）。参数：敌人、伤害值。</summary>
    public static event Action<BasicEnemy, int> OnEnemyHit;

    /// <summary>（T17）Boss 本体 / 部位 / 弱点受到伤害（已扣血）。参数：目标、实际扣血、伤害信息。</summary>
    public static event Action<IBossTarget, int, BossHitInfo> OnBossHit;

    public static void RaiseEnemyHit(BasicEnemy e, int damage)
    {
        if (OnEnemyHit != null) OnEnemyHit(e, damage);
    }

    public static void RaiseBossHit(IBossTarget target, int applied, BossHitInfo hit)
    {
        if (OnBossHit != null) OnBossHit(target, applied, hit);
    }

    public static void RaiseEnemyLanded(Vector3 position)
    {
        if (OnEnemyLanded != null) OnEnemyLanded(position);
    }

    public static void RaiseTeacherStrikeImpact(Vector2 position)
    {
        if (OnTeacherStrikeImpact != null) OnTeacherStrikeImpact(position);
    }

    public static void RaiseEnemyTurned(BasicEnemy e)
    {
        if (OnEnemyTurned != null) OnEnemyTurned(e);
    }

    public static void RaiseAllyDamage(GameObject ally, GameObject target, int amount, bool boss)
    {
        if (amount > 0 && OnAllyDamage != null) OnAllyDamage(ally, target, amount, boss);
    }

    public static void RaiseAllyKill(GameObject victim, GameObject ally)
    {
        if (OnAllyKill != null) OnAllyKill(victim, ally);
    }

    public static void RaiseAllyBurst(BasicEnemy e, Vector2 position, int hits)
    {
        if (OnAllyBurst != null) OnAllyBurst(e, position, hits);
    }

    public static void RaiseBossWeakPointExposeRequested(PageBoss boss, BossExposeReason reason)
    {
        if (OnBossWeakPointExposeRequested != null) OnBossWeakPointExposeRequested(boss, reason);
    }

    public static void RaiseModPicked(RunMod mod)
    {
        if (OnModPicked != null) OnModPicked(mod);
    }

    public static void RaiseBulletHitTarget(GameObject target, BasicBullet bullet)
    {
        if (OnBulletHitTarget != null) OnBulletHitTarget(target, bullet);
    }

    public static void RaisePlayerDamaged(int amount, string kind, GameObject source)
    {
        if (OnPlayerDamaged != null) OnPlayerDamaged(amount, kind, source);
    }

    public static void RaiseLoopClosed(List<Vector2> polygon, List<BasicEnemy> enemiesInside)
    {
        if (OnLoopClosed != null) OnLoopClosed(polygon, enemiesInside);
    }

    public static void RaiseEnemyKilled(Vector3 position, GameObject enemy)
    {
        if (OnEnemyKilled != null) OnEnemyKilled(position, enemy);
    }

    public static void RaiseLevelUp(int level)
    {
        if (OnLevelUp != null) OnLevelUp(level);
    }

    public static void RaiseBulletReflected(BasicBullet bullet, bool first)
    {
        if (OnBulletReflected != null) OnBulletReflected(bullet, first);
    }
}
