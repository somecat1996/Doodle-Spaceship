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
