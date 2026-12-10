using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>会开火的敌人。</summary>
interface Shooter
{
    /// <summary>每帧（就位且允许开火时）调用：自己计时，到点发射。</summary>
    public void Shoot();
}

/// <summary>
/// 射击敌人的基类（也直接用在测试预制体 TestShooter 上，所以不是 abstract）。
/// 每帧流程：Move() → 就位且允许开火（老师巡视停火、倒戈时没有目标都不开火）时 Shoot()。
/// 受击：子弹 / 玩家碰到扣血（含模组加成和倒戈统计）并给钱。
///
/// 扩展点：
///  - Shoot()：开火节奏。默认每 shootTime 秒 SpawnBullet() 一次。
///  - SpawnBullet()：从对象池生成一颗子弹并设置阵营（倒戈子弹）和射手，子类发射时都用它。
///  - 需要蓄力动画（动画事件里真正开火）的继承 ChargeShooter。
/// </summary>
public class BasicShooter : BasicEnemy, Shooter
{
    [Tooltip("子弹预制体（走对象池）")]
    public GameObject bullet;
    [Tooltip("开火间隔（秒）")]
    public float shootTime = 2;

    protected float shootTimer;
    protected bool canShoot = true;

    protected override void Start()
    {
        base.Start();
        shootTimer = 0;
    }

    /// <summary>每帧：移动；就位后在允许时开火。</summary>
    protected override void Update()
    {
        if (player == null)
            Die();
        Move();
        // 策反中：场上没有原阵营敌人（也没有能打的 Boss 本体 / 部位）时不开火
        // Passing Notes：老师巡视期间原阵营敌人停火（计时也暂停）
        if (inPosition && !CombatRules.HoldFire(this) && (!IsAlly || TargetService.NearestHostileTarget(transform.position, this) != null))
            Shoot();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (CombatRules.IgnoreHitOn(this, collision)) return; // 策反中不吃策反子弹、不因碰玩家受伤
        if (collision.CompareTag("Bullet") || collision.CompareTag("Player"))
        {
            if (collision.CompareTag("Bullet")) CombatEvents.RaiseBulletHitTarget(gameObject, collision.GetComponentInParent<BasicBullet>()); // 统计用
            HurtFrom(collision.gameObject.GetComponent<Damage>().Damage() + CombatRules.BulletBonusVsEnemy(collision), collision);
            GiveMoney(money);
        }
    }

    /// <summary>开火节奏（扩展点）：默认每 shootTime 秒发一颗。</summary>
    public virtual void Shoot()
    {
        shootTimer += Time.deltaTime;
        if (shootTimer >= shootTime)
        {
            shootTimer = 0;
            SpawnBullet();
        }
    }

    /// <summary>从对象池生成一颗子弹；策反中射出的子弹标记为策反子弹（不伤玩家，只打原阵营敌人）。</summary>
    protected GameObject SpawnBullet()
    {
        if (CombatRules.HoldFire(this)) return null; // Passing Notes：巡视开始前已蓄力的那一发也不射出
        GameObject go = ObjectPool.Spawn(bullet, transform.position, transform.rotation);
        if (go != null)
        {
            BasicBullet b = go.GetComponent<BasicBullet>();
            // 复用的子弹在出池时已重置阵营，这里总是重新设置一次
            if (b != null)
            {
                b.SetAlly(IsAlly, IsAlly && CombatRules.AllyBulletsHome);
                b.Shooter = gameObject; // 倒戈统计用
            }
        }
        return go;
    }
}
