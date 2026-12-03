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
        activate = false;
        lifeTimer = 0;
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
        if (!reflected && lifeTimer <= life) // 墨线：反弹后不再追踪
        {
            // 有诱饵时追最近的诱饵，否则追玩家；都没有时保持原方向
            Transform target = TargetService.GetAimTarget(transform.position);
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
        if (activate) 
            if (collision.tag == "Enemy" || collision.tag == "Player" || collision.tag == "Bait")
            {
                Die();
            }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        EnsureInit();
        if (!activate)
            if (collision.tag == "Enemy")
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
