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
        if (inPosition)
            Shoot();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.tag == "Bullet" || collision.tag == "Player")
        {
            Hurt(collision.gameObject.GetComponent<Damage>().Damage());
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
            ObjectPool.Spawn(bullet, transform.position, transform.rotation);
        }
    }
}
