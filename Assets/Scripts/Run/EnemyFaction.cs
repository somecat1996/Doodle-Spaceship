using UnityEngine;

/// <summary>阵营：Enemy = 原本的敌方；Ally = 被"涂鸦"策反、暂时站在玩家一边。</summary>
public enum Faction
{
    Enemy,
    Ally,
}

/// <summary>
/// 策反状态（第二批模组：Graffiti Turn）。由 RunManager 在画圈时按需挂到敌人身上。
/// 负责：剩余时间倒计时、把敌人染成红墨水色（结束前闪烁）、到时恢复成 Enemy 阵营和原颜色。
/// 阵营本身记在 BasicEnemy.Faction 上，供子弹、玩家碰撞、TargetService 快速判断。
/// </summary>
public class EnemyFaction : MonoBehaviour
{
    /// <summary>红墨水色（策反期间的染色）。</summary>
    public static Color allyTint = new Color(0.9f, 0.12f, 0.16f, 1f);
    /// <summary>剩余时间低于这个值（秒）时开始闪烁，提示即将恢复。</summary>
    public static float blinkTime = 1f;

    BasicEnemy enemy;
    SpriteRenderer[] renderers;
    Color[] originalColors;
    float remaining;

    /// <summary>剩余策反时间（秒）；不在策反状态时为 0。</summary>
    public float Remaining { get { return enabled ? remaining : 0f; } }

    /// <summary>把敌人策反 duration 秒；已经是 Ally 时刷新为两者中较长的时间。</summary>
    public static EnemyFaction Flip(BasicEnemy e, float duration)
    {
        if (e == null || duration <= 0f) return null;
        EnemyFaction f = e.GetComponent<EnemyFaction>();
        if (f == null) f = e.gameObject.AddComponent<EnemyFaction>();
        f.Begin(e, duration);
        return f;
    }

    void Begin(BasicEnemy e, float duration)
    {
        enemy = e;
        bool wasAlly = enabled && enemy.Faction == Faction.Ally;
        remaining = wasAlly ? Mathf.Max(remaining, duration) : duration;
        if (!wasAlly)
        {
            // 每次重新开始都重新记录原色（动画可能改过颜色）
            renderers = e.GetComponentsInChildren<SpriteRenderer>();
            originalColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
                originalColors[i] = renderers[i] != null ? renderers[i].color : Color.white;
        }
        enemy.Faction = Faction.Ally;
        enabled = true;
    }

    void Update()
    {
        remaining -= Time.deltaTime;
        if (remaining <= 0f) End();
    }

    // 放在 LateUpdate：盖过 Animator 可能写入的颜色
    void LateUpdate()
    {
        if (renderers == null) return;
        bool show = remaining > blinkTime || Mathf.Repeat(remaining * 8f, 1f) < 0.5f;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Color c = show ? allyTint : originalColors[i];
            c.a = originalColors[i].a;
            renderers[i].color = c;
        }
    }

    /// <summary>策反结束：恢复 Enemy 阵营和原颜色。</summary>
    public void End()
    {
        remaining = 0f;
        if (enemy != null) enemy.Faction = Faction.Enemy;
        if (renderers != null)
        {
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].color = originalColors[i];
        }
        renderers = null;
        enabled = false;
    }
}

/// <summary>
/// 阵营与第二批模组相关的伤害规则。给范围外的最小钩子（PlayerCollider、敌人碰撞回调、子弹）调用，
/// 数值从 RunManager.Instance.Stats 读取；没有 RunManager 时全部退化为原行为。
/// </summary>
public static class CombatRules
{
    static RunStats Stats
    {
        get { return RunManager.Instance != null ? RunManager.Instance.Stats : null; }
    }

    /// <summary>这个碰撞体是否是玩家这边的（策反子弹 / 策反敌人的身体）：玩家不应因它受伤。</summary>
    public static bool IsFriendlyToPlayer(Collider2D col)
    {
        if (col == null) return false;
        if (col.CompareTag("Bullet"))
        {
            BasicBullet b = col.GetComponentInParent<BasicBullet>();
            return b != null && b.IsAllyBullet;
        }
        if (col.CompareTag("Enemy"))
        {
            BasicEnemy e = col.GetComponentInParent<BasicEnemy>();
            return e != null && e.IsAlly;
        }
        return false;
    }

    /// <summary>
    /// 敌人 self 的碰撞回调里调用：返回 true 表示这次接触不应伤害它。
    /// 策反中的敌人不吃策反子弹，也不因碰到玩家受伤；原阵营敌人照常。
    /// </summary>
    public static bool IgnoreHitOn(BasicEnemy self, Collider2D col)
    {
        if (self == null || col == null || !self.IsAlly) return false;
        if (col.CompareTag("Player")) return true;
        if (col.CompareTag("Bullet"))
        {
            BasicBullet b = col.GetComponentInParent<BasicBullet>();
            return b != null && b.IsAllyBullet;
        }
        return false;
    }

    /// <summary>子弹误伤敌人时的额外伤害（Heavy Ink）。只对子弹生效，玩家撞敌人不加。</summary>
    public static int BulletBonusVsEnemy(Collider2D col)
    {
        RunStats s = Stats;
        if (s == null || s.bulletEnemyDamageBonus == 0 || col == null || !col.CompareTag("Bullet")) return 0;
        return col.GetComponentInParent<BasicBullet>() != null ? s.bulletEnemyDamageBonus : 0;
    }

    /// <summary>子弹打中敌人后还能再穿透几个（Bleed Through）。</summary>
    public static int BulletPierce
    {
        get { RunStats s = Stats; return s != null ? Mathf.Max(0, s.bulletPierce) : 0; }
    }

    /// <summary>Passing Notes：老师巡视期间原阵营敌人停火。由 ThemeMods 按巡视事件设置。</summary>
    public static bool EnemyFireHeld { get; set; }

    /// <summary>这个敌人现在是否应该停火（Passing Notes）；策反中的敌人照常开火。</summary>
    public static bool HoldFire(BasicEnemy e)
    {
        return EnemyFireHeld && e != null && !e.IsAlly;
    }

    /// <summary>策反敌人新射出的子弹是否追踪敌人（Red Ink）。</summary>
    public static bool AllyBulletsHome
    {
        get { RunStats s = Stats; return s != null && s.allyBulletsHome; }
    }
}
