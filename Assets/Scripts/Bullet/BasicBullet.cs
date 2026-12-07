using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BasicBullet : MonoBehaviour, Damage, IPoolable
{
    public int damage = 1;
    public int speed = 4;
    public int acceleration = 5;
    public float life = 5;
    public float range = 15;

    public GameObject smoke;

    [Tooltip("策反子弹追踪敌人时的转向速度（度/秒，局内模组 Red Ink）")]
    public float allyTurnRate = 240f;

    protected Vector2 direction;
    protected Vector2 targetSpeedVector;
    protected Vector2 currentSpeedVector;
    protected Rigidbody2D rigidbody2D;
    protected GameObject player;
    protected bool activate;
    protected float lifeTimer;

    // 对象池：出池复用时 Start 不会再执行，用这个标记在第一次 Update 里补做初始化
    protected bool needsInit;
    bool dying;              // 本帧已调用过 Die，等待回池/销毁
    string initialTag;
    int baseDamage, baseSpeed;
    bool baseCaptured;

    protected virtual void Awake()
    {
        initialTag = gameObject.tag;
        MarkSpawned();
    }

    // Start is called before the first frame update
    protected void Start()
    {
        InitBullet();
    }

    /// <summary>原 Start 的初始化逻辑；新建实例在 Start 里调用，池复用的实例在第一次 Update 里调用。</summary>
    protected virtual void InitBullet()
    {
        needsInit = false;
        CaptureBaseStats();
        player = TargetService.Player;
        rigidbody2D = GetComponent<Rigidbody2D>();
        // 新建实例在 Start 之前就被 Redirect 过（图钉怪爆开、分裂复制体）：已经视为反弹，保持那个方向和激活状态，不再瞄玩家
        if (reflected) return;
        lifeTimer = 0;
        if (ApplyLaunch()) return; // T13：编队弹幕，固定方向
        activate = false;
        if (ally)
        {
            // 策反子弹：出膛时直接朝最近的原阵营敌人（没有时沿发射者朝向）全速飞出
            direction = AllyAimDirection();
            currentSpeedVector = direction.normalized;
            return;
        }
        if (player != null)
            direction = player.transform.position - transform.position;
    }

    /// <summary>池复用的实例在第一次 Update 里补做初始化。</summary>
    protected void EnsureInit()
    {
        if (needsInit) InitBullet();
    }

    protected void CaptureBaseStats()
    {
        if (baseCaptured) return;
        baseCaptured = true;
        baseDamage = damage;
        baseSpeed = speed;
    }

    // Update is called once per frame
    protected virtual void Update()
    {
        EnsureInit();
        Move();
    }

    protected virtual void Move()
    {
        if (ally)
            AllySteer(); // 策反子弹：不追玩家/诱饵
        else if (!reflected && !LaunchedStraight && lifeTimer <= life) // 墨线：反弹后不再追踪；T13 固定方向发射的不追踪
        {
            // 有诱饵时追最近的诱饵，否则追玩家；都没有时保持原方向
            Transform target = TargetService.GetAimTarget(transform.position, AimSeed);
            if (target != null)
                direction = (target.position - transform.position).normalized;
            Turning();
            targetSpeedVector = direction.normalized;
            
            //Change Speed Dircetion
            if ((targetSpeedVector - currentSpeedVector).magnitude < acceleration / speed * Time.deltaTime)
            {
                currentSpeedVector = targetSpeedVector;
            }
            else
            {
                currentSpeedVector += (targetSpeedVector - currentSpeedVector).normalized * acceleration / speed * Time.deltaTime;
            }
        }

        lifeTimer += Time.deltaTime;

        rigidbody2D.linearVelocity = currentSpeedVector * speed;

        CheckRange();
    }

    public int Damage()
    {
        return damage;
    }

    protected void Turning()
    {
        if (currentSpeedVector.x > 0)
            transform.rotation = Quaternion.Euler(0, 0, -Vector2.Angle(Vector2.up, currentSpeedVector) + 90);
        else
            transform.rotation = Quaternion.Euler(0, 0, Vector2.Angle(Vector2.up, currentSpeedVector) + 90);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        EnsureInit(); // 池复用的子弹可能在第一次 Update 前就收到物理回调，先补做初始化（新建实例的 Start 也总在回调之前）
        if (!activate) return;
        if (collision.CompareTag("Enemy"))
        {
            // 自己射出、还没被反弹的子弹穿过发射者（T20：课本骑士的课本 / 转身扫到刚射出的子弹时不再把它吃掉）
            if (Shooter != null && !reflected && IsShooterCollider(collision)) return;
            if (ally)
            {
                // 策反子弹穿过策反中的敌人（含自己的发射者）
                BasicEnemy e = collision.GetComponentInParent<BasicEnemy>();
                if (e != null && e.IsAlly) return;
            }
            // 穿透（局内模组 Bleed Through）：还有穿透次数时不销毁，敌人照常在自己的回调里扣血
            // 同一个敌人身上的多个碰撞体（课本骑士的圆 + 书本方框、墨水瓶触手）只算一次穿透
            Object pierceKey = collision.GetComponentInParent<BasicEnemy>();
            if (pierceKey == null) pierceKey = collision.transform.root;
            if (piercedCount > 0 && pierceKey == lastPierced) return;
            if (piercedCount < CombatRules.BulletPierce)
            {
                piercedCount++;
                lastPierced = pierceKey;
                return;
            }
            Die();
        }
        else if (collision.CompareTag("Player") || collision.CompareTag("Bait"))
        {
            if (ally) return; // 策反子弹不伤玩家、不打诱饵
            Die();
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        EnsureInit();
        if (!activate)
            if (collision.CompareTag("Enemy"))
            {
                activate = true;
                gameObject.tag = "Bullet";
            }
    }

    protected void CheckRange()
    {
        if (transform.position.magnitude > range)
        {
            Die();
        }
    }

    // 墨线：改为 public，供画圈清除子弹时调用
    public void Die()
    {
        if (dying) return; // 同一帧内重复调用（例如同时碰到敌人和玩家）只生效一次
        dying = true;
        ObjectPool.Spawn(smoke, transform.position, transform.rotation);
        // 反弹过的子弹可能被局内成长（RunManager）按引用记录过，直接销毁，不回池复用，避免复用后被当成"已加成"
        if (reflected)
            Destroy(gameObject);
        else
            ObjectPool.Release(gameObject, true); // 延迟到本帧末尾回池，和 Destroy 的时机一致
    }

    // ===== 对象池 =====

    public virtual void OnSpawnedFromPool(bool reused)
    {
        MarkSpawned();
        if (!reused) return; // 新实例走 Awake/Start
        ResetPooledState();
        needsInit = true;
    }

    public virtual void OnReturnedToPool()
    {
        ResetPooledState();
    }

    /// <summary>把运行中会变的状态恢复成刚从预制体创建时的样子。</summary>
    protected virtual void ResetPooledState()
    {
        dying = false;
        activate = false;
        lifeTimer = 0f;
        reflected = false;
        reflectLockUntil = -1f;
        ally = false;
        allyHoming = false;
        piercedCount = 0;
        lastPierced = null;
        Grazed = false;
        ReflectBonusApplied = false;
        Shooter = null;
        StraightDoubled = false;
        ResetBatch3State();
        direction = Vector2.zero;
        targetSpeedVector = Vector2.zero;
        currentSpeedVector = Vector2.zero;
        if (baseCaptured)
        {
            damage = baseDamage;
            speed = baseSpeed;
        }
        if (initialTag != null && !gameObject.CompareTag(initialTag)) gameObject.tag = initialTag;
        if (rigidbody2D == null) rigidbody2D = GetComponent<Rigidbody2D>();
        if (rigidbody2D != null)
        {
            rigidbody2D.linearVelocity = Vector2.zero;
            rigidbody2D.angularVelocity = 0f;
        }
    }

    // ===== 局内模组（第二批）：阵营 / 穿透 / 擦弹 =====
    protected bool ally;         // 策反敌人射出的子弹：只打原阵营敌人，不伤玩家
    protected bool allyHoming;   // 策反子弹是否追踪敌人（Red Ink）
    int piercedCount;            // 已穿透的敌人数
    Object lastPierced;          // 最近一次穿透的敌人（同一敌人的多个碰撞体不重复计数）

    /// <summary>是否是策反敌人射出的子弹（不伤玩家）。</summary>
    public bool IsAllyBullet { get { return ally; } }
    public bool AllyHoming { get { return allyHoming; } }

    /// <summary>擦弹回墨（Graze Refill）是否已对这颗子弹触发过；回池时重置。</summary>
    public bool Grazed { get; set; }

    /// <summary>反弹加成（Speed Strip / Split Nib / 反弹加伤）是否已对这颗子弹生效过（分裂出的复制体也标记）；回池时重置。</summary>
    public bool ReflectBonusApplied { get; set; }

    /// <summary>射出这颗子弹的敌人（倒戈统计用，T10）；图钉弹射、Doodle Master 转化等没有时为 null。回池时清空。</summary>
    public GameObject Shooter { get; set; }

    /// <summary>Ruler & Compass 的直线反弹翻倍是否已对这颗子弹生效过；回池时重置。</summary>
    public bool StraightDoubled { get; set; }

    /// <summary>
    /// 设为策反子弹。必须在生成后、第一次初始化（新实例的 Start / 复用实例的第一次 Update）之前调用，
    /// 也可以用于分裂复制体（复制体的非序列化字段不会被 Instantiate 复制）。
    /// </summary>
    public void SetAlly(bool isAlly, bool homing)
    {
        ally = isAlly;
        allyHoming = isAlly && homing;
    }

    /// <summary>策反子弹的瞄准方向：最近的原阵营敌人或 Boss 本体 / 部位；没有时沿当前朝向（发射者的朝向）。</summary>
    protected Vector2 AllyAimDirection()
    {
        Transform target = TargetService.NearestHostileTarget(transform.position);
        if (target != null)
        {
            Vector2 d = target.position - transform.position;
            if (d.sqrMagnitude > 1e-8f) return d.normalized;
        }
        return transform.right;
    }

    /// <summary>策反子弹每帧的转向：Red Ink 时朝最近的原阵营敌人转向，否则直线；反弹后直线。</summary>
    protected void AllySteer()
    {
        if (!reflected && allyHoming)
        {
            Transform target = TargetService.NearestHostileTarget(transform.position);
            if (target != null)
            {
                Vector2 want = ((Vector2)(target.position - transform.position)).normalized;
                if (currentSpeedVector.sqrMagnitude < 1e-6f)
                    currentSpeedVector = want;
                else
                    currentSpeedVector = Vector3.RotateTowards(currentSpeedVector.normalized, want, allyTurnRate * Mathf.Deg2Rad * Time.deltaTime, 0f);
            }
        }
        if (currentSpeedVector.sqrMagnitude > 1e-6f)
            currentSpeedVector = currentSpeedVector.normalized;
        Turning();
    }

    // ===== 局内模组（第三批）：子弹登记 / 飞行时间 / 减速 / 变友方 / 瞄准种子 =====

    static readonly List<BasicBullet> active = new List<BasicBullet>();
    int activeIndex = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetActiveList() { active.Clear(); }

    /// <summary>把当前激活的子弹复制到 buffer（先清空），供模组遍历（避免每帧 FindObjectsByType）。</summary>
    public static void CopyActive(List<BasicBullet> buffer)
    {
        buffer.Clear();
        for (int i = 0; i < active.Count; i++)
            if (active[i] != null) buffer.Add(active[i]);
    }

    void OnEnable()
    {
        if (activeIndex >= 0) return;
        activeIndex = active.Count;
        active.Add(this);
    }

    void OnDisable()
    {
        // 交换删除，O(1)
        if (activeIndex < 0) return;
        int last = active.Count - 1;
        if (activeIndex <= last && active[activeIndex] == this)
        {
            BasicBullet moved = active[last];
            active[activeIndex] = moved;
            if (moved != null) moved.activeIndex = activeIndex;
            active.RemoveAt(last);
        }
        else
        {
            active.Remove(this); // 防御：索引失效时按值删除
        }
        activeIndex = -1;
    }

    /// <summary>出生时间（新建或出池时刻，Time.time）。</summary>
    public float SpawnTime { get; private set; }
    /// <summary>已飞行的时间（秒）。</summary>
    public float Age { get { return Time.time - SpawnTime; } }
    /// <summary>瞄准种子：有分身（Carbon Copy）时决定这颗子弹追玩家还是分身；每次出生随机。</summary>
    public int AimSeed { get; private set; }

    void MarkSpawned()
    {
        SpawnTime = Time.time;
        AimSeed = Random.Range(0, int.MaxValue);
    }

    float slowFactor = 1f;
    float slowUntil = -1f;
    bool slowApplied;
    bool tinted;
    SpriteRenderer[] tintRenderers;
    Color[] tintOriginal;

    /// <summary>减速（Act Natural）：duration 秒内速度乘以 factor；持续调用即可保持。</summary>
    public void Slow(float factor, float duration)
    {
        slowFactor = Mathf.Clamp(factor, 0.05f, 1f);
        slowUntil = Mathf.Max(slowUntil, Time.time + duration);
    }

    /// <summary>
    /// 飞行中途变成友方子弹（Doodle Master）：不再伤玩家，homing 时追踪最近的原阵营敌人，并染成 tint。
    /// 染色在回池时恢复。
    /// </summary>
    public void TurnFriendly(bool homing, Color tint)
    {
        EnsureInit();
        SetAlly(true, homing);
        Shooter = null; // 不再算发射者自己的子弹：可以打回发射者（T20 的"不伤发射者"只对原样飞出的子弹）
        Tint(tint);
    }

    /// <summary>染色（回池时恢复原色）；已经染过的换成新颜色。</summary>
    public void Tint(Color tint)
    {
        if (tinted)
        {
            foreach (SpriteRenderer r in tintRenderers)
            {
                if (r == null) continue;
                tint.a = r.color.a;
                r.color = tint;
            }
            return;
        }
        tinted = true;
        tintRenderers = GetComponentsInChildren<SpriteRenderer>();
        tintOriginal = new Color[tintRenderers.Length];
        for (int i = 0; i < tintRenderers.Length; i++)
        {
            tintOriginal[i] = tintRenderers[i].color;
            Color c = tint;
            c.a = tintOriginal[i].a;
            tintRenderers[i].color = c;
        }
    }

    // ===== T13：固定方向发射（计算器的数字弹幕、修正液怪的慢弹）=====
    bool hasLaunchDir;
    Vector2 launchDir;
    float speedScale = 1f;

    /// <summary>
    /// 沿 dir 直线发射，速度乘 speedMult（一直保持，回池恢复），并立即激活（可伤玩家；敌方子弹也会像平时一样误伤敌人，
    /// 所以发射点要放在发射者碰撞体外面）。不算"被反弹"。倒戈子弹同样适用（不伤玩家）。
    /// 在 ObjectPool.Spawn 之后、SetAlly 之后调用。
    /// </summary>
    public void LaunchStraight(Vector2 dir, float speedMult)
    {
        if (dir.sqrMagnitude < 1e-10f) return;
        hasLaunchDir = true;
        launchDir = dir.normalized;
        speedScale = Mathf.Clamp(speedMult, 0.05f, 5f);
        activate = true;
        gameObject.tag = "Bullet";
        if (!needsInit) ApplyLaunch(); // 已经初始化过（不会再走 InitBullet）：现在就设方向
    }

    /// <summary>InitBullet 里调用：有固定方向时按它飞，返回 true。</summary>
    protected bool ApplyLaunch()
    {
        if (!hasLaunchDir) return false;
        if (rigidbody2D == null) rigidbody2D = GetComponent<Rigidbody2D>();
        direction = launchDir;
        currentSpeedVector = launchDir;
        targetSpeedVector = launchDir;
        activate = true;
        gameObject.tag = "Bullet";
        if (rigidbody2D != null) rigidbody2D.linearVelocity = launchDir * speed * speedScale;
        Turning();
        return true;
    }

    /// <summary>T13：固定方向发射的子弹不再追踪（BasicBullet.Move 用）。</summary>
    protected bool LaunchedStraight { get { return hasLaunchDir; } }

    /// <summary>collision 是否属于发射者（普通敌人或 Boss，含 Boss 的部位）。</summary>
    bool IsShooterCollider(Collider2D collision)
    {
        BasicEnemy owner = collision.GetComponentInParent<BasicEnemy>();
        if (owner != null) return owner.gameObject == Shooter;
        PageBoss boss = collision.GetComponentInParent<PageBoss>();
        return boss != null && boss.gameObject == Shooter;
    }

    /// <summary>
    /// 设置固定倍速（一直保持，被反弹后也保持；回池恢复 1）。不改变方向和激活状态（T22：铅笔母舰的三棱镜弹减速）。
    /// </summary>
    public void SetSpeedScale(float mult)
    {
        speedScale = Mathf.Clamp(mult, 0.05f, 5f);
    }

    /// <summary>复制另一颗子弹的固定倍速（speedScale 不序列化，Instantiate 不会复制；分叉笔尖的复制体用）。</summary>
    public void CopySpeedScaleFrom(BasicBullet other)
    {
        if (other != null) speedScale = other.speedScale;
    }

    void ResetBatch3State()
    {
        hasLaunchDir = false;
        speedScale = 1f;
        slowFactor = 1f;
        slowUntil = -1f;
        slowApplied = false;
        if (tinted && tintRenderers != null)
        {
            for (int i = 0; i < tintRenderers.Length; i++)
                if (tintRenderers[i] != null) tintRenderers[i].color = tintOriginal[i];
        }
        tinted = false;
    }

    // 减速放在 LateUpdate：各子类在 Update 里写入速度之后再统一按比例缩放
    void LateUpdate()
    {
        bool slowing = Time.time < slowUntil;
        float factor = speedScale * (slowing ? slowFactor : 1f); // T13：固定倍速（LaunchStraight）× 临时减速（胶水、Act Natural）
        bool want = Mathf.Abs(factor - 1f) > 1e-4f;
        if (!want && !slowApplied) return;
        if (rigidbody2D == null) rigidbody2D = GetComponent<Rigidbody2D>();
        if (rigidbody2D == null) return;
        Vector2 v = rigidbody2D.linearVelocity;
        if (v.sqrMagnitude > 1e-8f)
            rigidbody2D.linearVelocity = v.normalized * (speed * factor);
        slowApplied = want;
    }

    // ===== 墨线原型新增 =====
    protected bool reflected = false;   // 被墨线反弹过后不再追踪
    float reflectLockUntil = -1f;        // 在此时间之前忽略墨线碰撞

    /// <summary>是否被墨线反弹过（墨盾敌人据此判断能否破盾）。</summary>
    public bool IsReflected { get { return reflected; } }

    public bool IsReflectLocked()
    {
        return Time.time < reflectLockUntil;
    }

    /// <summary>
    /// 按法线镜面反射当前速度，之后直线飞行。
    /// normal 应指向子弹来向一侧；若方向反了会自动翻转。
    /// </summary>
    public void Reflect(Vector2 normal, float lockTime = 0.1f)
    {
        if (dying) return; // 本帧已经撞到东西（等帧末回池 / 销毁）：不再反弹，否则会分裂出复制体
        EnsureInit(); // 否则随后补做的初始化会覆盖反弹结果
        if (rigidbody2D == null) rigidbody2D = GetComponent<Rigidbody2D>();
        if (rigidbody2D == null || normal.sqrMagnitude < 1e-10f) return;

        Vector2 v = rigidbody2D.linearVelocity;
        if (v.sqrMagnitude < 1e-6f) v = currentSpeedVector;
        if (v.sqrMagnitude < 1e-6f) return;

        normal.Normalize();
        if (Vector2.Dot(v, normal) > 0f) normal = -normal;

        bool first = !reflected;
        currentSpeedVector = Vector2.Reflect(v, normal).normalized;
        reflected = true;
        reflectLockUntil = Time.time + lockTime;
        rigidbody2D.linearVelocity = currentSpeedVector * speed;
        Turning();
        CombatEvents.RaiseBulletReflected(this, first); // 局内成长：反弹加速/加伤/分裂的钩子
    }

    /// <summary>
    /// 局内成长（分裂）用：把子弹改为沿 dir 直线飞行，视为已反弹，并在 lockTime 内忽略墨线。
    /// 已带 Bullet 标签（已激活）的子弹保持激活，用于复制出的子弹。
    /// </summary>
    public void Redirect(Vector2 dir, float lockTime)
    {
        if (dying) return; // 本帧已经死亡的子弹不再改方向
        EnsureInit();
        if (rigidbody2D == null) rigidbody2D = GetComponent<Rigidbody2D>();
        if (rigidbody2D == null || dir.sqrMagnitude < 1e-10f) return;
        currentSpeedVector = dir.normalized;
        reflected = true;
        reflectLockUntil = Time.time + lockTime;
        if (gameObject.CompareTag("Bullet")) activate = true;
        rigidbody2D.linearVelocity = currentSpeedVector * speed;
        Turning();
    }
}
