using System.Collections;
using System.Collections.Generic;
using UnityEngine;


/// <summary>能对碰到的对象造成接触伤害（子弹、敌人、Boss、玩家碰撞体都实现它）。</summary>
interface Damage
{
    /// <summary>这次接触造成的伤害值。</summary>
    public int Damage();
}

/// <summary>可以被指定入场就位点的敌人（旧的"飞入"入场；分裂出的分身仍在用）。</summary>
interface Enemy
{
    /// <summary>开始行动，并从当前位置飞到 p 就位。</summary>
    public void SetPosition(Vector3 p);
}

/// <summary>有血量、能被扣血的实体（敌人、诱饵）。</summary>
interface Enity
{
    /// <summary>扣 d 点血；血量归零时自行处理死亡。</summary>
    public void Hurt(int d);
}

/// <summary>带感应器的敌人（狗）：SensorCollider 发现目标时调用。</summary>
interface Sensor
{
    /// <summary>感应到目标：朝 dest 发起行动（例如蓄力冲刺）。</summary>
    public void Activate(Vector3 dest);
}

/// <summary>
/// 所有普通敌人的抽象基类（Boss 不继承它，见 PageBoss）。
///
/// 负责所有敌人共用的部分：
///  - 生命周期：OnEnable / OnDisable 向 TargetService 登记；第一次启用时发 SpawnInitialized（纸页加血、精英词缀）。
///  - 入场：EnemyDropIn 降落结束调 FinishDropIn，或旧方式 SetPosition 飞到就位点；IsDropping 期间脚本被禁用。
///  - 受伤 / 死亡：Hurt → Die（统一入口，发击杀事件、放烟雾、销毁）；倒戈伤害走 HurtByAlly / HurtFrom 做统计。
///  - 阵营：Faction（倒戈由 EnemyFaction 设置），朝向目标统一用 FacingTarget。
///
/// 扩展点（新增一个敌人时按需覆写）：
///  - Move()：每帧移动 / 朝向。默认"飞到 endPosition 就位，之后朝向诱饵或玩家"。入场阶段一般调 base.Move()。
///  - Update()：整体的每帧流程。默认"玩家没了就移除自己，已激活就 Move()"。需要开火、感应等时覆写，并自己调 Move()。
///  - Start()：初始化（覆写时先调 base.Start()，它会取得 player 和 animator）。
///  - OnTriggerEnter2D：基类不处理碰撞。子类自己写受击（参考 BasicShooter / Batch3Enemy），
///    先问 CombatRules.IgnoreHitOn，扣血用 HurtFrom，加钱用 GiveMoney。
///  - OnEnable / OnDisable：覆写时必须调 base（登记 TargetService）。
/// 更省事的做法是继承已有的中间基类：会开枪的继承 BasicShooter（或带蓄力动画的 ChargeShooter），
/// 游走型的继承 Batch3Enemy（只需写 Tick）。
/// </summary>
public abstract class BasicEnemy : MonoBehaviour, Damage, Enemy, Enity
{
    [Tooltip("血量（纸页系统会按页加血）")]
    public int health = 1;
    [Tooltip("碰到玩家 / 其他敌人时造成的接触伤害")]
    public int damage = 1;

    [Tooltip("旧的飞入入场速度（世界单位/秒）")]
    public int speed = 5;
    [Tooltip("离原点超过这个距离就移除（不算击杀）")]
    public float range = 15;

    [Tooltip("被子弹 / 玩家碰到时给的金币")]
    public int money = 0;

    [Tooltip("死亡时放的烟雾预制体（走对象池）")]
    public GameObject smoke;

    [Tooltip("能否被辣条圈住倒戈（T35）；Boss 等应设为 false")]
    public bool canFlip = true;

    /// <summary>阵营（辣条倒戈）。由 Run/EnemyFaction 设置，默认 Enemy。</summary>
    public Faction Faction { get; set; }
    public bool IsAlly { get { return Faction == Faction.Ally; } }

    /// <summary>
    /// 正在降落（EnemyDropIn）：脚本被禁用、碰撞体关闭、不在 TargetService 里。
    /// 遍历全部敌人（FindObjectsByType 也会找到被禁用的脚本）的系统要跳过它。
    /// </summary>
    public bool IsDropping { get; internal set; }

    protected GameObject player;
    protected Animator animator;
    protected Vector3 direction;
    protected Vector3 endPosition;
    protected bool activated = false;
    protected bool inPosition = false;

    /// <summary>初始化：取得玩家和 Animator。子类覆写时先调 base.Start()。</summary>
    protected virtual void Start()
    {
        player = TargetService.Player;
        animator = GetComponent<Animator>();
    }

    /// <summary>
    /// 敌人第一次启用时调用一次（在 Instantiate 里同步执行，早于 Start 和第一帧 Update）。
    /// 纸页系统（Pages/EnemyPageScaling）用它按页加生命、掷精英词缀；不改各敌人的行为逻辑。
    /// </summary>
    public static System.Action<BasicEnemy> SpawnInitialized;
    // 序列化（会被 Instantiate 复制）：从场上敌人复制出来的分身（墨渍分裂、Layered 分裂）不再触发 SpawnInitialized
    [SerializeField, HideInInspector] bool spawnInitialized;

    // 注册到 TargetService，供"最近的敌对单位"查询（策反敌人/子弹找目标）
    protected virtual void OnEnable()
    {
        TargetService.RegisterEnemy(this);
        if (!spawnInitialized)
        {
            spawnInitialized = true;
            if (SpawnInitialized != null) SpawnInitialized(this);
        }
    }
    protected virtual void OnDisable() { TargetService.UnregisterEnemy(this); }

    /// <summary>
    /// 就位后朝向的目标：原阵营 = 最近的诱饵，否则玩家；策反中 = 最近的原阵营敌人或 Boss 本体 / 部位（没有时返回 null，保持朝向）。
    /// </summary>
    protected Transform FacingTarget()
    {
        if (IsAlly)
        {
            return TargetService.NearestHostileTarget(transform.position, this);
        }
        Transform bait = TargetService.NearestBait(transform.position);
        if (bait != null) return bait;
        return player != null ? player.transform : null;
    }

    /// <summary>每帧流程：玩家没了就移除自己（不算击杀）；已激活就 Move()。子类可整体覆写。</summary>
    protected virtual void Update()
    {
        if (player == null)
            Die(false);
        if (activated)
        {
            Move();
        }
    }

    /// <summary>
    /// 每帧移动（扩展点）。默认：还没就位时飞向 endPosition；就位后朝向 FacingTarget；最后检查是否飞出范围。
    /// </summary>
    protected virtual void Move()
    {
        // 入场：飞到 endPosition。普通刷怪和 Boss 召唤改用 EnemyDropIn 降落后，这一段只剩
        // 分裂出的小墨渍 / Layered 分身"弹开"、以及降落关闭时的旧入场在用（落地时 FinishDropIn 让它原地就位）
        if (!inPosition)
        {
            transform.position += direction * speed * Time.deltaTime;
            if ((transform.position - endPosition).magnitude <= 0.1)
            {
                inPosition = true;
            }
        }
        else
        {
            // 有诱饵时朝向最近的诱饵，否则朝向玩家；策反中朝向最近的原阵营敌人
            Transform target = FacingTarget();
            if (target != null)
                direction = (target.position - transform.position).normalized;
            Rotate(direction);
        }
        CheckRange();
    }

    /// <summary>扣血（伤害 &gt; 0 时发打击反馈事件）；血量归零时 Die()。</summary>
    public void Hurt(int d)
    {
        health -= d;
        if (d > 0 && !dead) CombatEvents.RaiseEnemyHit(this, d); // 打击反馈（T17）
        if (health <= 0)
        {
            Die();
        }
    }

    // 本次伤害是否来自倒戈单位（HurtByAlly 期间为 true；Die 里据此发 OnAllyKill）
    bool allyHitPending;
    GameObject allyAttacker;

    /// <summary>
    /// 倒戈单位造成的伤害（子弹、冲撞、激光、图钉、墨水爆开）：照常 Hurt，另外发 CombatEvents.OnAllyDamage，
    /// 打死时发 OnAllyKill（统计倒戈输出，T10）。ally = 倒戈单位，可为 null（不知道是谁射的倒戈子弹）。
    /// </summary>
    public void HurtByAlly(int d, GameObject ally)
    {
        if (health <= 0) { Hurt(d); return; }
        int before = health;
        allyHitPending = true;
        allyAttacker = ally;
        Hurt(d);
        allyHitPending = false;
        allyAttacker = null;
        CombatEvents.RaiseAllyDamage(ally, gameObject, Mathf.Clamp(before - Mathf.Max(0, health), 0, Mathf.Max(0, d)), false);
    }

    /// <summary>子类不走 Hurt 的死亡路径（例如墨渍分裂）用：标记"接下来的死亡算倒戈单位打的"，结束后 ClearAllyHit。</summary>
    protected void MarkAllyHit(GameObject ally) { allyHitPending = true; allyAttacker = ally; }
    protected void ClearAllyHit() { allyHitPending = false; allyAttacker = null; }

    /// <summary>碰撞回调里扣血用：碰到的是倒戈子弹时按倒戈伤害结算（统计），否则同 Hurt。</summary>
    protected void HurtFrom(int d, Collider2D col)
    {
        BasicBullet b = col != null && col.CompareTag("Bullet") ? col.GetComponentInParent<BasicBullet>() : null;
        if (b != null && b.IsAllyBullet) HurtByAlly(d, b.Shooter);
        else Hurt(d);
    }

    /// <summary>移除（不算击杀：不掉经验，这里也不给钱），播放烟雾。倒戈结束墨水爆开后用（爆开的金币由 EnemyFaction 在调用前给一次）。</summary>
    public void Vanish()
    {
        Die(false);
    }

    /// <summary>接触伤害（Damage 接口）。</summary>
    public int Damage()
    {
        return damage;
    }

    /// <summary>给玩家加金币（场上有 GameController 时）。受击给钱统一用它。</summary>
    protected static void GiveMoney(int amount)
    {
        GameController gc = TargetService.GameController;
        if (gc != null) gc.AddMoney(amount);
    }

    /// <summary>
    /// 降落结束（EnemyDropIn 调用）：从当前位置开始正常行动。endPosition 设为当前位置、方向清零，
    /// 各子类 Move 的入场分支在下一帧就会判定"已就位"（并做各自的就位处理，例如图钉怪选游走点）。
    /// </summary>
    public void FinishDropIn()
    {
        IsDropping = false;
        activated = true;
        inPosition = false;
        endPosition = transform.position;
        direction = Vector3.zero;
    }

    /// <summary>旧的入场方式：开始行动，从当前位置飞到 p 就位。</summary>
    public void SetPosition(Vector3 p)
    {
        activated = true;
        endPosition = p;
        direction = (p - transform.position).normalized;
        Rotate(direction);
    }

    /// <summary>让敌人朝向 d（贴图默认朝 +x）。</summary>
    protected void Rotate(Vector3 d)
    {
        // 方向为零（刚降落时 FinishDropIn 清零、策反后找不到目标）时 Atan(0/0) = NaN，旋转会变成 NaN：保持原朝向
        if (direction.x * direction.x + direction.y * direction.y < 1e-10f) return;
        if (d.x < 0)
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan(direction.y / direction.x) * 180 / Mathf.PI + 180);
        else
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan(direction.y / direction.x) * 180 / Mathf.PI);
    }

    /// <summary>飞出 range 时移除自己（不算击杀）。Move 的末尾调用。</summary>
    protected void CheckRange()
    {
        if (transform.position.magnitude > range)
        {
            Die(false); // 飞出范围不算击杀
        }
    }

    bool dead; // 防止同一帧内多次死亡（重复掉落/重复事件）
    /// <summary>已经死亡或被移除（Destroy 要到帧末才生效，这一帧里还会出现在 TargetService 的列表里）。</summary>
    public bool IsDead { get { return dead; } }

    /// <summary>死亡统一入口。killed = false 表示飞出范围等非击杀的移除；玩家已死时的清场也不算击杀。</summary>
    protected void Die(bool killed = true)
    {
        if (dead) return;
        dead = true;
        if (killed && player != null)
        {
            if (allyHitPending) CombatEvents.RaiseAllyKill(gameObject, allyAttacker); // 倒戈单位打死的（统计）
            CombatEvents.RaiseEnemyKilled(transform.position, gameObject);
        }
        ObjectPool.Spawn(smoke, transform.position, transform.rotation); // 烟雾走对象池；敌人本身不池化
        Destroy(gameObject);
    }
}
