using System.Collections;
using System.Collections.Generic;
using UnityEngine;

interface Shooter
{
    public void Shoot();
}

public class BasicShooter : BasicEnemy, Shooter
{
    public GameObject bullet;
    public float shootTime = 2;

    protected float shootTimer;
    protected bool canShoot = true;
    // Start is called before the first frame update
    void Start()
    {
        base.Start();
        shootTimer = 0;
    }

    // Update is called once per frame
    void Update()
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
            GameController gc = TargetService.GameController;
            if (gc != null) gc.AddMoney(money);
        }
    }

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
