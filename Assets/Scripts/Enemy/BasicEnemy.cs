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
    /// 就位后朝向的目标：原阵营 = 最近的诱饵，否则玩家；策反中 = 最近的原阵营敌人（没有时返回 null，保持朝向）。
    /// </summary>
    protected Transform FacingTarget()
    {
        if (IsAlly)
        {
            BasicEnemy e = TargetService.NearestHostileEnemy(transform.position, this);
            return e != null ? e.transform : null;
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
        if (health <= 0)
        {
            Die();
        }
    }

    public int Damage()
    {
        return damage;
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

    /// <summary>死亡统一入口。killed = false 表示飞出范围等非击杀的移除；玩家已死时的清场也不算击杀。</summary>
    protected void Die(bool killed = true)
    {
        if (dead) return;
        dead = true;
        if (killed && player != null)
            CombatEvents.RaiseEnemyKilled(transform.position, gameObject);
        ObjectPool.Spawn(smoke, transform.position, transform.rotation); // 烟雾走对象池；敌人本身不池化
        Destroy(gameObject);
    }
}
