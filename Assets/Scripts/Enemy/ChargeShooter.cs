using UnityEngine;

/// <summary>
/// 带蓄力动画的射击敌人的抽象基类（球形炮、三棱镜，以及继承三棱镜的散弹 / 激光 / 橡皮 / 墨盾）。
///
/// 流程：计时到 shootTime 且上一发已经结束（canShoot）→ 触发 Animator 的 "Charge" 蓄力动画，并锁住 canShoot；
/// 动画里的事件负责真正开火（子类各自的方法，例如 EnemyBallShooter.ShootBall、EnemyPrism.ShootPrism），
/// 动画最后的事件调 CanShoot() 解锁，下一轮重新计时。
///
/// 扩展点：
///  - 在子类里写一个 public 方法给动画事件调用，在里面 SpawnBullet()（或放激光等）。
///  - Shoot()：可以覆写来在"刚开始蓄力"时做事（参考 EnemyLaser），或在某些状态下不蓄力（参考 EnemyEraser）。
/// 注意：动画事件按方法名查找，CanShoot / ShootBall / ShootPrism 不要改名。
/// </summary>
public abstract class ChargeShooter : BasicShooter
{
    /// <summary>计时到点且没在蓄力时，触发蓄力动画（真正开火交给动画事件）。</summary>
    public override void Shoot()
    {
        shootTimer += Time.deltaTime;
        if (shootTimer >= shootTime && canShoot)
        {
            shootTimer = 0;
            animator.SetTrigger("Charge");
            canShoot = false;
        }
    }

    /// <summary>动画事件：蓄力动画结束，可以开始下一轮计时。</summary>
    public void CanShoot()
    {
        canShoot = true;
    }
}
