using System;
using UnityEngine;

/// <summary>
/// 纸页 Boss 的公共基类：PageDirector 只通过它和 Boss 打交道（血条、名字、击败事件）。
///
/// 约定：
///  - Boss 不继承 BasicEnemy：画圈只伤害 BasicEnemy，所以 Boss 天然免疫画圈伤害（画圈仍会清掉附近的子弹）；
///    激光、Dog 冲撞、倒戈敌人也打不到 Boss。
///  - 带 Enemy 标签的碰撞体：敌方子弹碰到会消失、离开它后激活；玩家碰到会受伤（实现 Damage 接口）。
///  - 被击败时先触发 Defeated，再销毁自身。
/// 新 Boss：继承本类，实现 DisplayName / HealthRatio / Damage，再在 BossRegistry 里注册一个工厂。
/// </summary>
public abstract class PageBoss : MonoBehaviour, Damage
{
    /// <summary>血条上显示的名字（英文）。</summary>
    public abstract string DisplayName { get; }

    /// <summary>血条比例 0~1。</summary>
    public abstract float HealthRatio { get; }

    /// <summary>为 true 时血条变色，名字后显示 " - ENRAGED"（狂暴 / 第二阶段）。</summary>
    public bool Enraged { get; protected set; }

    public bool IsDead { get; protected set; }

    /// <summary>被击败（在销毁前触发）。</summary>
    public event Action<PageBoss> Defeated;

    /// <summary>玩家碰到 Boss 时受到的伤害。</summary>
    public abstract int Damage();

    protected void RaiseDefeated()
    {
        Action<PageBoss> h = Defeated;
        if (h != null) h(this);
    }

    // ---------------- 子类可用的小工具 ----------------

    protected static void AddMoney(int amount)
    {
        if (amount <= 0) return;
        GameController gc = TargetService.GameController;
        if (gc != null) gc.AddMoney(amount);
    }

    /// <summary>在 p 处放一团烟雾，再在半径 ringRadius 的圆上放 ringCount 团（走对象池）。</summary>
    protected static void SpawnSmokeBurst(GameObject smoke, Vector3 p, int ringCount, float ringRadius)
    {
        if (smoke == null) return;
        ObjectPool.Spawn(smoke, p, Quaternion.identity);
        for (int i = 0; i < ringCount; i++)
        {
            float a = i * Mathf.PI * 2f / Mathf.Max(1, ringCount) + 0.4f;
            ObjectPool.Spawn(smoke, p + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * ringRadius, Quaternion.identity);
        }
    }

    /// <summary>局内成长：按击杀处理（掉铅笔屑）。Boss 不是 BasicEnemy，按 0 金币算基础经验。</summary>
    protected void ReportKilled(Vector3 p)
    {
        if (TargetService.Player != null)
            CombatEvents.RaiseEnemyKilled(p, gameObject);
    }
}
