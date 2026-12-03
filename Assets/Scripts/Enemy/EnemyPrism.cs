using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyPrism : BasicShooter
{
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

    // 改为 virtual：散弹/激光敌人复用同一套蓄力动画，在动画事件里各自开火
    public virtual void ShootPrism()
    {
        ObjectPool.Spawn(bullet, transform.position, transform.rotation);
    }

    public void CanShoot()
    {
        canShoot = true;
    }
}
