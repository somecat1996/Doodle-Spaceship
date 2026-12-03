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
