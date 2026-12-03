using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyDog : BasicEnemy, Sensor
{
    public int dashSpeed = 10;
    public int attackingDamage = 2;
    public float dashCountdown = 1;
    public int sensorRange = 3;
    bool aggressive = false;
    // Update is called once per frame
    void Update()
    {
        if (player == null)
            Die();
        if (activated)
        {
            Move();

            if (GameObject.FindGameObjectWithTag("Bait") && (!aggressive && (transform.position - GameObject.FindGameObjectWithTag("Bait").transform.position).magnitude <= sensorRange))
                Activate(GameObject.FindGameObjectWithTag("Bait").transform.position);
            else if (!aggressive && player && (transform.position - player.transform.position).magnitude <= sensorRange)
                Activate(player.transform.position);
        }
    }

    protected override void Move()
    {
        if (aggressive)
        {
            if (dashCountdown >= 0)
                dashCountdown -= Time.deltaTime;
            else
                transform.position += direction * dashSpeed * Time.deltaTime;
        }
        else if (inPosition)
        {
            if (GameObject.FindGameObjectWithTag("Bait"))
                direction = (GameObject.FindGameObjectWithTag("Bait").transform.position - transform.position).normalized;
            else
                direction = (player.transform.position - transform.position).normalized;
            Rotate(direction);
        }
        else
        {
            transform.position += direction * speed * Time.deltaTime;
            if ((transform.position - endPosition).magnitude <= 0.1)
            {
                inPosition = true;
            }
        }
        CheckRange();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.tag == "Bullet" || collision.tag == "Player")
        {
            Hurt(collision.gameObject.GetComponent<Damage>().Damage());
            GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>().AddMoney(money);
        }
        else if (aggressive && collision.tag == "Enemy")
        {
            collision.gameObject.GetComponent<Enity>().Hurt(Damage());
            Hurt(collision.gameObject.GetComponent<Damage>().Damage());
            GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>().AddMoney(collision.gameObject.GetComponent<BasicEnemy>().money);
            GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>().AddMoney(money);
        }
    }

    public void Activate(Vector3 dest)
    {
        if (!aggressive)
        {
            aggressive = true;
            direction = (dest - transform.position).normalized;
            Rotate(direction);
            animator.SetTrigger("Aggressive");
            damage = attackingDamage;
        }
    }
}
