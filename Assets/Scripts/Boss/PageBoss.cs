using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 纸页 Boss 的公共基类：PageDirector 只通过它和 Boss 打交道（血条、名字、击败事件）。
///
/// 伤害模型（PLAYTEST 设计方案 v1 · A 节）：
///  - 本体和身体部位分开计血；Boss 被击败只看本体血量（BodyHealth），血条也只显示本体。
///  - 本体实现 IBossTarget（Zone = Body），部位（触手、炮台）各自实现 IBossTarget（Zone = Part），
///    都在启用时登记到 TargetService，所以反弹子弹、画圈、激光、Dog 冲撞、倒戈敌人都按同一套规则打到 Boss。
///  - 打中部位：正常伤害（部位自己扣血，再调 ReportPartDamage）。
///    打中本体：伤害 × bodyDamageMultiplier，最少 minBodyDamage。
///    打中弱点：DamageWeakPoint（T2 用；默认伤害 = 本体最大血量 × weakPointDamageFraction）。
///  - 部位被打掉、或某个部位累计受伤达到 partDamageExposeThreshold → RequestWeakPointExpose，
///    发出 WeakPointExposeRequested（实例事件）和 CombatEvents.OnBossWeakPointExposeRequested（静态事件），T2 订阅。
///  - 带 Enemy 标签的碰撞体：敌方子弹碰到会消失、离开它后激活；玩家碰到会受伤（实现 Damage 接口）。
///  - 被击败时先触发 Defeated，再销毁自身。
///
/// 新 Boss 的步骤：继承本类，实现 DisplayName / Damage / Die，Awake 里调 InitBodyHealth，再在 BossRegistry 里注册一个工厂。
/// 扩展点一览：
///  - 必须实现：DisplayName（血条名字）、Damage()（接触伤害）、Die()（一般是 if (IsDead) return; IsDead = true; 取消攻击; FinishDefeat(...)）。
///  - 受伤：OnBodyDamaged（闪烁、给钱、按次数请求露弱点）、AcceptBodyHit（挡下某些方向的伤害）、BodyHittable、
///    OnTriggerEnter2D（默认：子弹碰到本体 → BossDamage.HitByBullet；需要特殊判定时覆写，参考 EraserKing 的正面格挡）。
///  - 画圈 / 瞄准：OverlapsLoop、AimTransform。
///  - 弱点流程（BossWeakPointCycle 驱动）：CanLeavePage、AllowForcedExpose、WeakPointLookFor、OnLeavingPage、
///    OnReturnedToPage、SelfHitStunFor、OnSelfHitStunStart；子类 Update 在 WeakPointBusy 时应暂停攻击和移动。
///  - 移动方式轮换：MoveModeWeights、MoveModeName、OnMoveModeChanged，正常移动的帧里调 TickMoveMode。
///  - 小工具：AddMoney、SpawnSmokeBurst、ReportKilled、RequestWeakPointExpose、FinishDefeat。
/// 注意 Unity 消息方法：OnEnable / OnDisable / OnTriggerEnter2D 在基类里是 virtual，子类覆写时用 override（前两个要调 base）。
/// </summary>
public abstract class PageBoss : MonoBehaviour, Damage, IBossTarget
{
    [Header("伤害模型（所有 Boss 共用）")]
    [Tooltip("打中本体时的伤害倍率（原始伤害 × 倍率，四舍五入，最少 minBodyDamage）")]
    public float bodyDamageMultiplier = 0.1f;
    [Tooltip("打中本体时每次最少扣多少血")]
    public int minBodyDamage = 1;
    [Tooltip("弱点命中的默认伤害 = 本体最大血量 × 这个比例（T2 用，见 DamageWeakPoint）")]
    public float weakPointDamageFraction = 0.25f;
    [Tooltip("某个部位累计受伤达到这个值时露出一次弱点（之后重新累计）；0 = 不按累计伤害露出，只在部位被打掉时露出")]
    public int partDamageExposeThreshold = 0;
    [Tooltip("露出弱点事件和弱点流程是否打印到 Console")]
    public bool logWeakPointEvents = true;
    [Tooltip("弱点流程（T2）：离场 / 弱点 / 回场的节奏、兜底强制露出、弱点大小等")]
    public WeakPointTuning weakPoint = new WeakPointTuning();

    // ---------------- 弱点流程（T2，BossWeakPointCycle 驱动） ----------------

    /// <summary>离场中（飞出 → 弱点 → 飞回）：本体和部位都不能被打。</summary>
    public bool IsAway { get; internal set; }

    /// <summary>弱点流程进行中（含离场 / 回场预警）：子类的 Update 应直接返回，攻击、召唤、移动计时都暂停。</summary>
    public bool WeakPointBusy { get; internal set; }

    /// <summary>
    /// 被自己的攻击打中、正在晕住（T33，BossWeakPointCycle.State.SelfHitStun）。此时 WeakPointBusy 也为 true，
    /// 但 IsAway 为 false：本体和部位照常能挨打；子类只推进"已经在放的"攻击（激光、叉），不开始新的。
    /// </summary>
    public bool SelfHitStunned { get; internal set; }

    /// <summary>
    /// 这次露出前要先晕住多久（T33）。默认：只有 LaserReflected（被反射回来的自己的激光 / 墨痕打中）晕 weakPoint.selfHitStunDuration 秒，
    /// 其他原因 0（立即离场）。子类可以重写，给别的原因也加晕住。
    /// </summary>
    public virtual float SelfHitStunFor(BossExposeReason reason)
    {
        if (reason != BossExposeReason.LaserReflected || weakPoint == null) return 0f;
        return Mathf.Max(0f, weakPoint.selfHitStunDuration);
    }

    /// <summary>开始晕住时调用（T33）：子类停掉还没真正开始的攻击预警（扇面预警、画勾等），已经在放的激光 / 叉不要取消。</summary>
    public virtual void OnSelfHitStunStart() { }

    // ---------------- 移动方式轮换（T38） ----------------

    [Tooltip("移动方式轮换（T38）：多久换一次、原来的方式占多大权重；各种方式自己的开关和参数在各 Boss 的 \"移动方式\" 里")]
    public BossMoveVariety moveVariety = new BossMoveVariety();

    /// <summary>移动方式轮换的运行时状态（子类在正常移动的那一帧调 TickMoveMode）。</summary>
    protected readonly BossMoveSwitcher moveSwitcher = new BossMoveSwitcher();

    /// <summary>当前移动方式（0 = 原来的那种）。</summary>
    public int MoveMode { get { return moveSwitcher.Mode; } }
    /// <summary>本场移动方式切换过几次。</summary>
    public int MoveModeSwitches { get { return moveSwitcher.Switches; } }
    /// <summary>当前移动方式还剩多久（秒；还没开始计时时为负）。</summary>
    public float MoveModeTimeLeft { get { return moveSwitcher.TimeLeft; } }
    /// <summary>当前移动方式的名字（调试面板、日志用，英文）。</summary>
    public virtual string MoveModeName { get { return MoveMode.ToString(); } }

    /// <summary>各移动方式的权重（下标 = 方式，0 号的权重用 moveVariety.originalWeight；0 = 关掉）。null = 这个 Boss 没有别的方式。</summary>
    protected virtual float[] MoveModeWeights { get { return null; } }

    /// <summary>正常移动的那一帧调用：计时并在到点时换方式（换了返回 true，并已调过 OnMoveModeChanged）。</summary>
    protected bool TickMoveMode(float dt)
    {
        if (!moveSwitcher.Tick(moveVariety, dt, MoveModeWeights)) return false;
        OnMoveModeChanged();
        return true;
    }

    /// <summary>直接换到某种移动方式（例如当前方式在新阶段不能用了）。</summary>
    protected void ForceMoveMode(int mode)
    {
        if (moveSwitcher.SetMode(moveVariety, mode)) OnMoveModeChanged();
    }

    /// <summary>换了移动方式时调用：子类在这里重建路线等。</summary>
    protected virtual void OnMoveModeChanged() { }

    /// <summary>调试：立刻换到下一种移动方式（不管现在能不能切换；真正生效要等 Boss 恢复正常移动）。</summary>
    public void DebugNextMoveMode()
    {
        float[] w = MoveModeWeights;
        if (w == null) return;
        int before = MoveMode;
        moveSwitcher.ForceNext(moveVariety, w);
        if (MoveMode != before) OnMoveModeChanged();
    }

    /// <summary>当前能否离场（入场中、转身等过场时返回 false，露出请求会排队）。</summary>
    public virtual bool CanLeavePage { get { return !IsDead; } }

    /// <summary>现在是否允许"多久没露出就强制露出一次"的兜底（BossWeakPoint.forceExposeInterval）。T22：墨水瓶第一阶段默认不允许。</summary>
    public virtual bool AllowForcedExpose { get { return true; } }

    /// <summary>这次露出用哪种弱点外观。</summary>
    public virtual WeakPointLook WeakPointLookFor(BossExposeReason reason) { return WeakPointLook.EraserCore; }

    /// <summary>开始离场预警时调用：子类取消进行中的攻击（激光、冲刺等）。</summary>
    public virtual void OnLeavingPage() { }

    /// <summary>回到原位、恢复战斗时调用。</summary>
    public virtual void OnReturnedToPage() { }

    /// <summary>血条上显示的名字（英文）。</summary>
    public abstract string DisplayName { get; }

    /// <summary>血条比例 0~1：默认只看本体。</summary>
    public virtual float HealthRatio
    {
        get { return MaxBodyHealth > 0 ? Mathf.Clamp01((float)BodyHealth / MaxBodyHealth) : 0f; }
    }

    /// <summary>本体当前血量（Boss 被击败只看它）。</summary>
    public int BodyHealth { get; protected set; }
    public int MaxBodyHealth { get; protected set; }

    /// <summary>弱点命中的默认伤害（T2 的 weakPointDamage 钩子）。</summary>
    public int WeakPointDamage
    {
        get { return Mathf.Max(1, Mathf.RoundToInt(MaxBodyHealth * Mathf.Max(0f, weakPointDamageFraction))); }
    }

    /// <summary>为 true 时血条变色，名字后显示 " - ENRAGED"（狂暴 / 第二阶段）。</summary>
    public bool Enraged { get; protected set; }

    public bool IsDead { get; protected set; }

    /// <summary>被击败（在销毁前触发）。</summary>
    public event Action<PageBoss> Defeated;

    /// <summary>请求露出弱点（T2 订阅）。参数：Boss、原因。</summary>
    public event Action<PageBoss, BossExposeReason> WeakPointExposeRequested;

    /// <summary>本体、部位或弱点受到伤害之后（已扣血）。参数：目标、实际扣血、伤害信息。</summary>
    public event Action<IBossTarget, int, BossHitInfo> Damaged;

    /// <summary>玩家碰到 Boss 时受到的伤害。</summary>
    public abstract int Damage();

    // ---------------- 本体：子类实现 ----------------

    /// <summary>本体血量归零：子类播放死亡、发 RaiseDefeated、销毁。</summary>
    protected abstract void Die();

    /// <summary>本体真正扣血之后（已扣，BodyHealth 可能 ≤ 0，之后会调 Die）：子类做闪烁、给钱等表现。</summary>
    protected virtual void OnBodyDamaged(int applied, BossHitInfo hit) { }

    /// <summary>本体能否被打（离场时由 IsAway 统一挡掉，这里给子类额外限制）。默认：没死就能打。</summary>
    protected virtual bool BodyHittable { get { return true; } }

    /// <summary>
    /// 本体受击前的过滤（例如橡皮王只吃背面）：返回 false 表示挡下，不扣血。默认全部接受。
    /// </summary>
    protected virtual bool AcceptBodyHit(ref BossHitInfo hit) { return true; }

    /// <summary>调试面板（T19）：直接设置本体血量（不触发受伤表现；≤ 0 时按击败处理）。</summary>
    public void DebugSetBodyHealth(int value)
    {
        if (IsDead) return;
        BodyHealth = Mathf.Clamp(value, 0, MaxBodyHealth);
        if (BodyHealth <= 0) Die();
    }

    protected void InitBodyHealth(int max)
    {
        MaxBodyHealth = Mathf.Max(1, max);
        BodyHealth = MaxBodyHealth;
    }

    // ---------------- IBossTarget（本体） ----------------

    public PageBoss Boss { get { return this; } }
    public BossHitZone Zone { get { return BossHitZone.Body; } }
    public bool CanBeHit { get { return !IsDead && !IsAway && BodyHittable; } }
    public virtual Transform AimTransform { get { return transform; } }

    public virtual bool OverlapsLoop(List<Vector2> polygon, float margin)
    {
        Transform t = AimTransform;
        return t != null && BossDamage.PointInLoop(t.position, polygon, margin);
    }

    public int TakeBossHit(BossHitInfo hit)
    {
        if (!CanBeHit || hit.damage <= 0) return 0;
        if (!AcceptBodyHit(ref hit)) return 0;
        return DamageBody(hit);
    }

    /// <summary>按本体倍率换算后的伤害：round(raw × bodyDamageMultiplier)，最少 minBodyDamage。</summary>
    public int ScaleBodyDamage(int raw)
    {
        if (raw <= 0) return 0;
        int scaled = Mathf.RoundToInt(raw * Mathf.Max(0f, bodyDamageMultiplier));
        return Mathf.Max(Mathf.Max(0, minBodyDamage), scaled);
    }

    /// <summary>本体受伤（带倍率）。不经过 AcceptBodyHit 过滤；一般用 TakeBossHit。返回实际扣血。</summary>
    public int DamageBody(BossHitInfo hit)
    {
        return ApplyBodyDamage(ScaleBodyDamage(hit.damage), hit, this);
    }

    /// <summary>
    /// 弱点伤害入口（T2 的弱点组件调用）：不乘本体倍率，直接扣本体血。
    /// hit.damage ≤ 0 时用 WeakPointDamage。返回实际扣血。
    /// </summary>
    public virtual int DamageWeakPoint(BossHitInfo hit, IBossTarget weakPoint = null)
    {
        if (IsDead) return 0;
        int dmg = hit.damage > 0 ? hit.damage : WeakPointDamage;
        return ApplyBodyDamage(dmg, hit, weakPoint);
    }

    int ApplyBodyDamage(int dmg, BossHitInfo hit, IBossTarget target)
    {
        if (IsDead || dmg <= 0) return 0;
        BodyHealth -= dmg;
        OnBodyDamaged(dmg, hit);
        RaiseDamaged(target ?? this, dmg, hit);
        if (BodyHealth <= 0)
        {
            BodyHealth = 0;
            Die();
        }
        return dmg;
    }

    // ---------------- 部位 ----------------

    readonly Dictionary<IBossTarget, int> partDamageSinceExpose = new Dictionary<IBossTarget, int>();

    /// <summary>
    /// 部位扣血之后调用（部位自己计血）：发 Damaged 事件；部位被打掉 → 露出一次弱点；
    /// 否则累计伤害达到 partDamageExposeThreshold → 露出一次弱点并重新累计。
    /// </summary>
    public void ReportPartDamage(IBossTarget part, int applied, BossHitInfo hit, bool broken)
    {
        if (IsDead || part == null) return;
        if (applied > 0) RaiseDamaged(part, applied, hit);
        if (broken)
        {
            partDamageSinceExpose.Remove(part);
            RequestWeakPointExpose(BossExposeReason.PartBroken);
            return;
        }
        if (partDamageExposeThreshold <= 0 || applied <= 0) return;
        int sum;
        partDamageSinceExpose.TryGetValue(part, out sum);
        sum += applied;
        if (sum >= partDamageExposeThreshold)
        {
            sum = 0;
            RequestWeakPointExpose(BossExposeReason.PartDamage);
        }
        partDamageSinceExpose[part] = sum;
    }

    /// <summary>请求露出弱点：发实例事件和 CombatEvents 静态事件（T2 订阅其中一个即可）。</summary>
    protected void RequestWeakPointExpose(BossExposeReason reason)
    {
        if (IsDead) return;
        if (logWeakPointEvents) Debug.Log("[Boss] " + DisplayName + " weak point expose requested: " + reason);
        Action<PageBoss, BossExposeReason> h = WeakPointExposeRequested;
        if (h != null) h(this, reason);
        CombatEvents.RaiseBossWeakPointExposeRequested(this, reason);
    }

    void RaiseDamaged(IBossTarget target, int applied, BossHitInfo hit)
    {
        Action<IBossTarget, int, BossHitInfo> h = Damaged;
        if (h != null) h(target, applied, hit);
        CombatEvents.RaiseBossHit(target, applied, hit); // 打击反馈（T17）
    }

    // ---------------- 登记到 TargetService ----------------

    protected virtual void OnEnable()
    {
        TargetService.RegisterBossTarget(this);
        // 弱点流程组件（同一物体上，只挂一次）
        BossWeakPointCycle cycle = GetComponent<BossWeakPointCycle>();
        if (cycle == null) cycle = gameObject.AddComponent<BossWeakPointCycle>();
        cycle.Init(this);
    }
    protected virtual void OnDisable() { TargetService.UnregisterBossTarget(this); }

    // ---------------- 本体被子弹碰到 ----------------

    /// <summary>
    /// 子弹碰到本体的碰撞体：默认交给 BossDamage.HitByBullet 统一结算（本体倍率、统计事件、AcceptBodyHit 过滤）。
    /// 需要按来向格挡等特殊判定时覆写（参考 EraserKing）。
    /// </summary>
    protected virtual void OnTriggerEnter2D(Collider2D collision)
    {
        if (IsDead || !collision.CompareTag("Bullet")) return;
        // 任何阶段都能打到本体，只是伤害很少（bodyDamageMultiplier）
        BossDamage.HitByBullet(this, collision);
    }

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

    /// <summary>
    /// 击败的收尾（各 Boss 的 Die 共用）：在当前位置放一圈烟雾、给击败金币、发击杀事件（掉铅笔屑）、
    /// 触发 Defeated，最后销毁自身（子物体一起销毁）。调用前子类自己设好 IsDead 并取消进行中的攻击。
    /// </summary>
    protected void FinishDefeat(GameObject smoke, int smokeRingCount, float smokeRingRadius, int moneyOnDefeat)
    {
        Vector3 p = transform.position;
        SpawnSmokeBurst(smoke, p, smokeRingCount, smokeRingRadius);
        AddMoney(moneyOnDefeat);
        ReportKilled(p);
        RaiseDefeated();
        Destroy(gameObject);
    }
}
