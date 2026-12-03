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
            // 有诱饵时朝向最近的诱饵，否则朝向玩家
            Transform bait = TargetService.NearestBait(transform.position);
            if (bait != null)
                direction = (bait.position - transform.position).normalized;
            else if (player)
                direction = (player.transform.position - transform.position).normalized;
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
