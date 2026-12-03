using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyBallShooter : BasicShooter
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

    public void ShootBall()
    {
        ObjectPool.Spawn(bullet, transform.position, transform.rotation);
    }

    public void CanShoot()
    {
        canShoot = true;
    }
}
