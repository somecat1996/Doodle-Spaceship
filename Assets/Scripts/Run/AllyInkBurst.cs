using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 倒戈结束时的"墨水爆开"（T10）：以倒戈敌人为中心，对半径内的原阵营普通敌人和 Boss 本体 / 部位造成伤害。
///  - 普通敌人：HurtByAlly（算倒戈伤害 / 击杀，打死照常掉铅笔屑并给钱）；降落中的不受影响（TargetService.CopyEnemies 已跳过）。
///  - Boss：按 T1 统一入口 TakeBossHit（来源 Other、来向未知 → 橡皮王正面也吃；本体再乘本体倍率）。弱点只认画圈，炸不到。
///  - 半径、伤害见 AllySettings（burstRadius / burstDamage）+ RunStats（Leaky Pen 模组：allyBurstRadiusMult / allyBurstDamageBonus）。
/// </summary>
public static class AllyInkBurst
{
    static readonly List<BasicEnemy> enemyBuffer = new List<BasicEnemy>();
    static readonly List<IBossTarget> bossBuffer = new List<IBossTarget>();
    static readonly List<Vector2> circle = new List<Vector2>();

    public static float CurrentRadius
    {
        get
        {
            RunManager rm = RunManager.Instance;
            float mult = rm != null && rm.Stats != null ? Mathf.Max(0.1f, rm.Stats.allyBurstRadiusMult) : 1f;
            return Mathf.Max(0.1f, AllySettings.Current.burstRadius) * mult;
        }
    }

    public static int CurrentDamage
    {
        get
        {
            RunManager rm = RunManager.Instance;
            int bonus = rm != null && rm.Stats != null ? rm.Stats.allyBurstDamageBonus : 0;
            return Mathf.Max(1, AllySettings.Current.burstDamage + bonus);
        }
    }

    /// <summary>以 source（倒戈敌人）为中心爆开。返回炸到的目标数。</summary>
    public static int Explode(BasicEnemy source)
    {
        if (source == null) return 0;
        AllySettings cfg = AllySettings.Current;
        Vector2 center = source.transform.position;
        float radius = CurrentRadius;
        int dmg = CurrentDamage;
        int hits = 0;
        GameObject src = source.gameObject;
        GameController gc = TargetService.GameController;

        TargetService.CopyEnemies(enemyBuffer);
        for (int i = 0; i < enemyBuffer.Count; i++)
        {
            BasicEnemy e = enemyBuffer[i];
            if (e == null || e == source || e.IsAlly || e.health <= 0 || e.IsDead) continue;
            if (((Vector2)e.transform.position - center).sqrMagnitude > radius * radius) continue;
            int money = e.money;
            e.HurtByAlly(dmg, src);
            if (gc != null) gc.AddMoney(money);
            hits++;
        }
        enemyBuffer.Clear();

        // Boss：用圆形多边形判断是否碰到（铅笔母舰这种长条本体也能判到）
        circle.Clear();
        const int seg = 16;
        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            circle.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
        TargetService.CopyBossTargets(bossBuffer);
        for (int i = 0; i < bossBuffer.Count; i++)
        {
            IBossTarget t = bossBuffer[i];
            if (t == null || !t.CanBeHit || t.Zone == BossHitZone.WeakPoint) continue;
            if (!t.OverlapsLoop(circle, 0f)) continue;
            int applied = t.TakeBossHit(new BossHitInfo(dmg, BossDamageSource.Other, src, Vector2.zero, center));
            Component c = t as Component;
            CombatEvents.RaiseAllyDamage(src, c != null ? c.gameObject : null, applied, true);
            if (applied > 0) hits++;
        }
        bossBuffer.Clear();

        // 倒戈敌人消失不算击杀，但照常掉它的铅笔屑（以前变回敌人后还能打死它拿经验；此时阵营仍是 Ally，Yearbook 翻倍）
        RunManager rm = RunManager.Instance;
        if (cfg.burstDropsShavings && rm != null) rm.DropShavings(center, src);

        AllyInkBurstFx.Play(center, radius, cfg.burstColor, cfg.burstFxDuration);
        CombatEvents.RaiseAllyBurst(source, center, hits);
        return hits;
    }
}
