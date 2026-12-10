using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第三批敌人（修正液怪、计算器怪、胶水怪）的共同基类（T13）：
///  - 游走：在可玩区域（Batch2Enemies.PlayArea）里换目标慢慢走；子类用 PickWanderPoint 决定往哪走（例如胶水怪偏向玩家、倒戈时偏向敌人）。
///  - 受击：子弹 / 玩家碰撞扣血（倒戈规则走 CombatRules.IgnoreHitOn，伤害归属走 HurtFrom），画圈由 InkSystem 统一结算。
///  - 表现：受击闪红；倒戈时颜色交给 EnemyFaction。
/// 降落（T4）、精英词缀（EnemyPageScaling）、倒戈标记（T10）都走 BasicEnemy 的通用流程，不需要额外代码。
/// 扩展点：
///  - Tick(dt)（必须实现）：每帧、已就位时调用（在移动之后），写攻击逻辑。
///  - PickWanderPoint(area)：选下一个游走点；CurrentWanderSpeed：当前游走速度；OnMoved(distance)：每次移动之后。
///  - UpdateVisual(dt)：每帧表现（倒戈时不要改 sr.color）；Awake()：覆写时先调 base.Awake()。
///  - 发射用 FireStraight；找目标用 AttackTarget / NearestHostileEnemy。
/// 子类一般不需要再覆写 Update / OnTriggerEnter2D（受击、闪红已统一处理）。
/// </summary>
public abstract class Batch3Enemy : BasicEnemy
{
    [Header("游走")]
    [Tooltip("游走速度（世界单位/秒）")]
    public float wanderSpeed = 1.2f;
    [Tooltip("最长多久换一个游走目标（秒）")]
    public float wanderRetarget = 3f;
    [Tooltip("游走区域向内收缩的边距（世界单位）；涂改带小车开到这条线停下。T37：0.4 → 0.8，少贴边")]
    public float wanderMargin = 0.8f;

    [Header("表现")]
    public Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    public float flashTime = 0.12f;

    protected Vector2 wanderTarget;
    protected float pauseTimer;       // >0 时原地不动（喷修正液、蓄力等）
    float retargetTimer;
    float flashTimer;
    protected SpriteRenderer sr;

    protected virtual void Awake()
    {
        sr = GetComponentInChildren<SpriteRenderer>();
    }

    /// <summary>每帧：移动 → 就位后 Tick → 受击闪烁 → UpdateVisual。</summary>
    protected override void Update()
    {
        if (player == null)
        {
            Die(false);
            return;
        }
        if (!activated) return;
        float dt = Time.deltaTime;
        Move();
        if (inPosition) Tick(dt);
        UpdateFlash(dt);
        UpdateVisual(dt);
    }

    /// <summary>就位后每帧调用（移动之后）。</summary>
    protected abstract void Tick(float dt);

    /// <summary>每帧的额外表现（倒戈时不要改 sr.color）。</summary>
    protected virtual void UpdateVisual(float dt) { }

    protected override void Move()
    {
        if (!inPosition)
        {
            transform.position += direction * speed * Time.deltaTime;
            if ((transform.position - endPosition).magnitude <= 0.1f)
            {
                inPosition = true;
                Retarget();
            }
            CheckRange();
            return;
        }
        if (pauseTimer > 0f)
        {
            pauseTimer -= Time.deltaTime;
            CheckRange();
            return;
        }
        retargetTimer -= Time.deltaTime;
        Vector2 pos = transform.position;
        Vector2 to = wanderTarget - pos;
        if (retargetTimer <= 0f || to.sqrMagnitude < 0.04f)
        {
            Retarget();
            to = wanderTarget - pos;
        }
        if (to.sqrMagnitude > 1e-6f)
        {
            direction = to.normalized;
            float step = Mathf.Min(CurrentWanderSpeed * Time.deltaTime, to.magnitude);
            transform.position += direction * step;
            OnMoved(step);
        }
        CheckRange();
    }

    /// <summary>当前游走速度（子类可按状态改）。</summary>
    protected virtual float CurrentWanderSpeed { get { return wanderSpeed; } }

    /// <summary>每次游走移动后调用（胶水怪用它按距离涂胶）。</summary>
    protected virtual void OnMoved(float distance) { }

    void Retarget()
    {
        retargetTimer = wanderRetarget * Random.Range(0.6f, 1f);
        Rect area = Area();
        Vector2 p = PickWanderPoint(area);
        wanderTarget = new Vector2(Mathf.Clamp(p.x, area.xMin, area.xMax), Mathf.Clamp(p.y, area.yMin, area.yMax));
    }

    /// <summary>选下一个游走点（会被限制在 area 内）。默认：随机点。</summary>
    protected virtual Vector2 PickWanderPoint(Rect area)
    {
        return new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
    }

    /// <summary>收缩过边距的游走区域。</summary>
    protected Rect Area()
    {
        Rect area = Batch2Enemies.PlayArea();
        float m = Mathf.Min(wanderMargin, area.width * 0.25f, area.height * 0.25f);
        return Rect.MinMaxRect(area.xMin + m, area.yMin + m, area.xMax - m, area.yMax - m);
    }

    /// <summary>攻击目标：原阵营 = 诱饵或玩家；倒戈 = 最近的原阵营敌人或 Boss 本体 / 部位（没有时 null）。</summary>
    protected Transform AttackTarget() { return FacingTarget(); }

    // ---------------- 发射 ----------------

    /// <summary>
    /// 发一颗固定方向的子弹（BasicBullet.LaunchStraight）。from 要在自己碰撞体外面（敌方子弹一激活就会误伤敌人）。
    /// 倒戈时是倒戈子弹（不伤玩家），Passing Notes 巡视期间不发。
    /// </summary>
    protected BasicBullet FireStraight(GameObject prefab, Vector2 from, Vector2 dir, float speedMult)
    {
        if (prefab == null || CombatRules.HoldFire(this)) return null;
        GameObject go = ObjectPool.Spawn(prefab, from, Quaternion.identity);
        if (go == null) return null;
        BasicBullet b = go.GetComponent<BasicBullet>();
        if (b == null) return null;
        b.SetAlly(IsAlly, false); // 编队弹幕不追踪（Red Ink 也不改）
        b.Shooter = gameObject;   // 倒戈统计用
        b.LaunchStraight(dir, speedMult);
        return b;
    }

    /// <summary>自己碰撞体的大致半径（世界单位）。</summary>
    protected float BodyRadius()
    {
        CircleCollider2D c = GetComponent<CircleCollider2D>();
        if (c == null) return 0.3f;
        return c.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
    }

    // ---------------- 受击 ----------------

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (CombatRules.IgnoreHitOn(this, collision)) return; // 倒戈中不吃倒戈子弹、不因碰玩家受伤
        if (health <= 0) return;
        if (!collision.CompareTag("Bullet") && !collision.CompareTag("Player")) return;
        if (collision.CompareTag("Bullet")) CombatEvents.RaiseBulletHitTarget(gameObject, collision.GetComponentInParent<BasicBullet>()); // 统计用
        Damage d = collision.GetComponentInParent<Damage>();
        int dmg = (d != null ? d.Damage() : 1) + CombatRules.BulletBonusVsEnemy(collision);
        GiveMoney(money);
        flashTimer = flashTime;
        HurtFrom(dmg, collision);
    }

    void UpdateFlash(float dt)
    {
        if (sr == null || IsAlly) return; // 倒戈时颜色由 EnemyFaction 接管
        if (flashTimer > 0f)
        {
            flashTimer -= dt;
            sr.color = Color.Lerp(Color.white, hitFlashColor, Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, flashTime)));
        }
        else if (sr.color != Color.white)
        {
            sr.color = Color.white;
        }
    }

    // ---------------- 工具 ----------------

    static readonly List<BasicEnemy> enemyBuffer = new List<BasicEnemy>();

    /// <summary>离 pos 最近的原阵营普通敌人（不含自己、倒戈中的、降落中的）；没有时 null。</summary>
    protected BasicEnemy NearestHostileEnemy(Vector2 pos)
    {
        TargetService.CopyEnemies(enemyBuffer);
        BasicEnemy best = null;
        float bestD = float.MaxValue;
        for (int i = 0; i < enemyBuffer.Count; i++)
        {
            BasicEnemy e = enemyBuffer[i];
            if (e == null || e == this || e.IsAlly || e.health <= 0 || e.IsDead) continue;
            float d = ((Vector2)e.transform.position - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = e; }
        }
        enemyBuffer.Clear();
        return best;
    }
}
