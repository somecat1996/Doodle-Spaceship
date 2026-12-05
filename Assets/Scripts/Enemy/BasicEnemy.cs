using System.Collections;
using System.Collections.Generic;
using UnityEngine;


interface Damage
{
    public int Damage();
}

interface Enemy
{
    public void SetPosition(Vector3 p);
}

interface Enity
{
    public void Hurt(int d);
}

interface Sensor
{
    public void Activate(Vector3 dest);
}

public class BasicEnemy : MonoBehaviour, Damage, Enemy, Enity
{
    public int health = 1;
    public int damage = 1;

    public int speed = 5;
    public float range = 15;

    public int money = 0;

    public GameObject smoke;

    [Tooltip("能否被涂鸦策反（局内模组 Graffiti Turn）；Boss 等应设为 false")]
    public bool canFlip = true;

    /// <summary>阵营（局内模组：涂鸦策反）。由 Run/EnemyFaction 设置，默认 Enemy。</summary>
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
    // Start is called before the first frame update
    protected void Start()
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

    // Update is called once per frame
    void Update()
    {
        if (player == null)
            Die(false);
        if (activated)
        {
            Move();
        }
    }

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

    /// <summary>移除（不算击杀：不掉经验、不给钱），播放烟雾。倒戈结束墨水爆开后用。</summary>
    public void Vanish()
    {
        Die(false);
    }

    public int Damage()
    {
        return damage;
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

    public void SetPosition(Vector3 p)
    {
        activated = true;
        endPosition = p;
        direction = (p - transform.position).normalized;
        Rotate(direction);
    }

    protected void Rotate(Vector3 d)
    {
        // 方向为零（刚降落时 FinishDropIn 清零、策反后找不到目标）时 Atan(0/0) = NaN，旋转会变成 NaN：保持原朝向
        if (direction.x * direction.x + direction.y * direction.y < 1e-10f) return;
        if (d.x < 0)
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan(direction.y / direction.x) * 180 / Mathf.PI + 180);
        else
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan(direction.y / direction.x) * 180 / Mathf.PI);
    }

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
