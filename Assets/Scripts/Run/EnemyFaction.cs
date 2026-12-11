using System.Collections.Generic;
using UnityEngine;

/// <summary>阵营：Enemy = 原本的敌方；Ally = 被"涂鸦"策反、暂时站在玩家一边。</summary>
public enum Faction
{
    Enemy,
    Ally,
}

/// <summary>
/// 策反状态（T35 起由辣条画圈触发，原第二批模组 Graffiti Turn；T10 扩充）。由 RunManager / LoopZone 在画圈时按需挂到敌人身上。
/// 负责：剩余时间倒计时、统一的倒戈标记（身体染蓝墨水色 + 蓝色描边 + 头顶小星星，快结束时闪烁）、
/// 到时结束：默认"墨水爆开"（AllyInkBurst：伤害周围原阵营敌人和 Boss，然后消失），消失时给一次金币（PayBurstCoins，12-11 第 48 条）；
/// AllySettings.burstOnEnd 关掉时恢复成 Enemy 阵营和原颜色（旧行为）。
/// 阵营本身记在 BasicEnemy.Faction 上，供子弹、玩家碰撞、TargetService 快速判断。
/// 参数见 AllySettings（RunManager.ally）。
/// </summary>
public class EnemyFaction : MonoBehaviour
{
    BasicEnemy enemy;
    SpriteRenderer[] renderers;
    Color[] originalColors;
    float remaining;
    // 描边（每个身体贴图一份放大的剪影）和头顶标记；都挂着 AllyVisualPiece，复制体（墨渍分裂）上的会自行销毁
    SpriteRenderer[] outlines;
    SpriteRenderer marker;

    static int turnCounter;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetTurnCounter() { turnCounter = 0; }

    /// <summary>倒戈先后顺序（越小越早）：每次新倒戈时递增，只刷新时间不变。名额满时挤掉最早的（RunManager.FlipEnemiesInLoop，第 54 条）。</summary>
    public int TurnOrder { get; private set; }

    /// <summary>倒戈中的敌人（不在倒戈状态时可能为 null 或已经变回敌人）。</summary>
    public BasicEnemy Enemy { get { return enemy; } }

    /// <summary>剩余策反时间（秒）；不在策反状态时为 0。</summary>
    public float Remaining { get { return enabled && enemy != null ? remaining : 0f; } }

    /// <summary>当前是否处于倒戈状态（AllyVisualPiece 用来判断自己是否该存在）。</summary>
    public bool Active { get { return enabled && enemy != null && enemy.IsAlly; } }

    /// <summary>把敌人策反 duration 秒；已经是 Ally 时刷新为两者中较长的时间。inherited = true 表示继承来的倒戈（墨渍分裂出的小墨渍），不算一次新的倒戈事件。</summary>
    public static EnemyFaction Flip(BasicEnemy e, float duration, bool inherited = false)
    {
        if (e == null || duration <= 0f || e.health <= 0) return null;
        EnemyFaction f = e.GetComponent<EnemyFaction>();
        if (f == null) f = e.gameObject.AddComponent<EnemyFaction>();
        f.Begin(e, duration, inherited);
        return f;
    }

    void Begin(BasicEnemy e, float duration, bool inherited)
    {
        bool wasAlly = enabled && enemy == e && e.Faction == Faction.Ally && renderers != null;
        enemy = e;
        remaining = wasAlly ? Mathf.Max(remaining, duration) : duration;
        if (!wasAlly)
        {
            // 每次重新开始都重新记录原色（动画可能改过颜色）；跳过描边、标记这些倒戈装饰
            List<SpriteRenderer> list = new List<SpriteRenderer>();
            foreach (SpriteRenderer r in e.GetComponentsInChildren<SpriteRenderer>())
                if (r != null && r.GetComponent<AllyVisualPiece>() == null) list.Add(r);
            renderers = list.ToArray();
            originalColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
                originalColors[i] = renderers[i].color;
            enemy.Faction = Faction.Ally;
            enabled = true;
            TurnOrder = ++turnCounter;
            CreateVisuals();
            if (!inherited) CombatEvents.RaiseEnemyTurned(enemy); // 继承来的不重复计数（图鉴、统计、教程）
        }
        enemy.Faction = Faction.Ally;
        enabled = true;
    }

    void Update()
    {
        if (enemy == null)
        {
            // Instantiate 复制出来、还没 Begin 的组件（墨渍分裂的小墨渍不在倒戈状态时）：直接停用
            DestroyVisuals();
            enabled = false;
            return;
        }
        remaining -= Time.deltaTime;
        if (remaining <= 0f) Expire();
    }

    // 放在 LateUpdate：盖过 Animator 可能写入的颜色和贴图
    void LateUpdate()
    {
        if (renderers == null || enemy == null) return;
        AllySettings cfg = AllySettings.Current;
        bool show = remaining > cfg.blinkTime || Mathf.Repeat(remaining * 8f, 1f) < 0.5f;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Color c = show ? Color.Lerp(originalColors[i], cfg.allyColor, Mathf.Clamp01(cfg.tintStrength)) : originalColors[i];
            c.a = originalColors[i].a;
            renderers[i].color = c;
        }
        if (outlines != null)
        {
            for (int i = 0; i < outlines.Length; i++)
            {
                SpriteRenderer o = outlines[i];
                if (o == null || i >= renderers.Length || renderers[i] == null) continue;
                o.sprite = renderers[i].sprite; // 跟着动画换帧
                o.flipX = renderers[i].flipX;
                o.flipY = renderers[i].flipY;
                o.enabled = show && renderers[i].enabled;
                o.sortingLayerID = renderers[i].sortingLayerID;
                o.sortingOrder = renderers[i].sortingOrder - 1;
            }
        }
        if (marker != null)
        {
            marker.enabled = show;
            // 标记保持正立、放在身体上方（身体会旋转）
            Transform mt = marker.transform;
            mt.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 3f) * 12f);
            float top = TopOfBody();
            mt.position = new Vector3(enemy.transform.position.x, top + cfg.markerHeight, enemy.transform.position.z);
            float s = cfg.markerSize;
            Vector3 ls = enemy.transform.lossyScale;
            mt.localScale = new Vector3(s / Mathf.Max(0.01f, Mathf.Abs(ls.x)), s / Mathf.Max(0.01f, Mathf.Abs(ls.y)), 1f);
        }
    }

    float TopOfBody()
    {
        float top = enemy.transform.position.y + 0.3f;
        bool any = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null || !renderers[i].enabled || renderers[i].sprite == null) continue;
            float y = renderers[i].bounds.max.y;
            top = any ? Mathf.Max(top, y) : y;
            any = true;
        }
        return top;
    }

    void CreateVisuals()
    {
        DestroyVisuals();
        AllySettings cfg = AllySettings.Current;
        if (cfg.outline && renderers != null)
        {
            outlines = new SpriteRenderer[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer src = renderers[i];
                if (src == null) continue;
                GameObject go = new GameObject("AllyOutline");
                go.transform.SetParent(src.transform, false);
                go.transform.localScale = Vector3.one * Mathf.Max(1f, cfg.outlineScale);
                go.AddComponent<AllyVisualPiece>().owner = this;
                SpriteRenderer o = go.AddComponent<SpriteRenderer>();
                o.sprite = src.sprite;
                o.color = cfg.outlineColor;
                o.sortingLayerID = src.sortingLayerID;
                o.sortingOrder = src.sortingOrder - 1;
                outlines[i] = o;
            }
        }
        if (cfg.marker)
        {
            GameObject m = new GameObject("AllyMark");
            m.transform.SetParent(enemy.transform, false);
            m.AddComponent<AllyVisualPiece>().owner = this;
            marker = m.AddComponent<SpriteRenderer>();
            marker.sprite = AllyVisualPiece.StarSprite();
            marker.color = cfg.outlineColor;
            SpriteRenderer body = renderers != null && renderers.Length > 0 ? renderers[0] : null;
            if (body != null)
            {
                marker.sortingLayerID = body.sortingLayerID;
                marker.sortingOrder = body.sortingOrder + 2;
            }
        }
    }

    void DestroyVisuals()
    {
        if (outlines != null)
            foreach (SpriteRenderer o in outlines)
                if (o != null) Destroy(o.gameObject);
        outlines = null;
        if (marker != null) Destroy(marker.gameObject);
        marker = null;
    }

    /// <summary>倒戈时间到：默认墨水爆开并消失；关掉 burstOnEnd 时变回敌人。</summary>
    void Expire()
    {
        BasicEnemy e = enemy;
        if (e != null && AllySettings.Current.burstOnEnd && e.health > 0)
        {
            End();
            e.Faction = Faction.Ally; // 爆开结算时仍算自己人（不被自己的爆开波及、统计算倒戈伤害）
            AllyInkBurst.Explode(e);
            e.Faction = Faction.Enemy;
            PayBurstCoins(e);
            e.Vanish();
            return;
        }
        End();
    }

    /// <summary>提前结束倒戈并墨水爆开（课本骑士护盾碎掉、名额满被新倒戈的挤掉时用）；burstOnEnd 关掉时直接移除。</summary>
    public void BreakAndBurst()
    {
        BasicEnemy e = enemy;
        if (e == null || e.IsDead) return; // 已经爆开 / 死了：不重复爆开、不重复给钱
        End();
        if (AllySettings.Current.burstOnEnd && e.health > 0)
        {
            e.Faction = Faction.Ally;
            AllyInkBurst.Explode(e);
            e.Faction = Faction.Enemy;
        }
        PayBurstCoins(e);
        e.Vanish();
    }

    /// <summary>
    /// 倒戈敌人爆开消失时给的金币（12-11，PLAYTEST 第 48 条）：数额 = 这只敌人的 money，和普通敌人挨一下给的一样，没有折扣。
    /// 只在"倒戈结束、墨水爆开消失"这一刻给（到时爆开、课本骑士护盾碎掉、名额满被挤掉），倒戈那一刻不给（画圈时就不给）。
    /// 每只只给一次：调用后紧接着 Vanish（Die 有 dead 标记，敌人随即销毁）；已经死了（IsDead / 血量 ≤ 0）的不给——
    /// 倒戈期间被打死的，按它原来的受击规则给钱，不会再多给这一笔。burstOnEnd 关掉时倒戈结束是变回敌人，不消失，也不给。
    /// </summary>
    static void PayBurstCoins(BasicEnemy e)
    {
        if (e == null || e.IsDead || e.health <= 0 || e.money <= 0) return;
        GameController gc = TargetService.GameController;
        if (gc != null) gc.AddMoney(e.money);
    }

    /// <summary>策反结束：恢复 Enemy 阵营和原颜色（不爆开）。</summary>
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
        DestroyVisuals();
        enabled = false;
    }

    /// <summary>
    /// 把复制体（Instantiate 本体得到的，层级相同）的精灵颜色还原成倒戈前的原色：
    /// 复制会带上染成倒戈色的颜色，而复制体上的 EnemyFaction 被去掉后没人还原（Layered 精英分裂用）。
    /// </summary>
    public void RestoreOriginalColorsOn(GameObject clone)
    {
        if (clone == null || renderers == null || originalColors == null || !Active) return;
        List<SpriteRenderer> list = new List<SpriteRenderer>();
        foreach (SpriteRenderer r in clone.GetComponentsInChildren<SpriteRenderer>(true))
            if (r != null && r.GetComponent<AllyVisualPiece>() == null) list.Add(r);
        if (list.Count != originalColors.Length) return; // 层级对不上：不冒险乱改
        for (int i = 0; i < list.Count; i++) list[i].color = originalColors[i];
    }

    void OnDestroy()
    {
        DestroyVisuals();
    }
}

/// <summary>
/// 倒戈装饰（描边、头顶标记）上的小组件：owner 不再处于倒戈状态时自行销毁。
/// 墨渍分裂用 Instantiate 复制整只敌人时，这些装饰也会被复制，但 owner（不序列化）在复制体上是 null，于是自动清掉。
/// </summary>
public class AllyVisualPiece : MonoBehaviour
{
    [System.NonSerialized] public EnemyFaction owner;

    void LateUpdate()
    {
        if (owner == null || !owner.Active) Destroy(gameObject);
    }

    static Sprite star;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { star = null; }

    /// <summary>手绘感的五角星（1 世界单位大小，白色，用 SpriteRenderer.color 上色）。</summary>
    public static Sprite StarSprite()
    {
        if (star != null) return star;
        const int n = 48;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Atan2(dy, dx) + Mathf.PI * 0.5f;
                // 五角星的半径随角度在内外半径之间变化（带一点抖动，像手画的）
                float k = Mathf.Abs(Mathf.Repeat(a * 5f / (Mathf.PI * 2f), 1f) - 0.5f) * 2f; // 1 = 尖角，0 = 凹处
                float edge = Mathf.Lerp(0.2f, 0.46f, k) + 0.015f * Mathf.Sin(a * 7f);
                float outline = Mathf.Clamp01((edge - r) * n * 0.5f);
                float inner = Mathf.Clamp01((edge - 0.07f - r) * n * 0.5f);
                // 描边实心、里面半透明：像用蓝笔圈出来的星星
                float alpha = Mathf.Max(inner * 0.45f, outline - inner);
                px[y * n + x] = new Color(1f, 1f, 1f, alpha);
            }
        tex.SetPixels(px);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        star = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        star.name = "AllyStar";
        return star;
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
    /// 自己射出、还没被反弹的子弹永远不伤自己（T20：课本骑士转身时课本扫到刚射出的子弹会打到自己）；
    /// 策反中的敌人不吃策反子弹，也不因碰到玩家受伤；原阵营敌人照常。
    /// </summary>
    public static bool IgnoreHitOn(BasicEnemy self, Collider2D col)
    {
        if (self == null || col == null) return false;
        if (IsOwnBullet(self, col)) return true;
        if (!self.IsAlly) return false;
        if (col.CompareTag("Player")) return true;
        if (col.CompareTag("Bullet"))
        {
            BasicBullet b = col.GetComponentInParent<BasicBullet>();
            return b != null && b.IsAllyBullet;
        }
        return false;
    }

    /// <summary>col 是不是 self 自己射出、还没被墨线反弹过的子弹（BasicBullet.Shooter）。</summary>
    public static bool IsOwnBullet(BasicEnemy self, Collider2D col)
    {
        if (self == null || col == null) return false;
        BasicBullet b = col.GetComponentInParent<BasicBullet>();
        return b != null && !b.IsReflected && b.Shooter != null && b.Shooter == self.gameObject;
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
