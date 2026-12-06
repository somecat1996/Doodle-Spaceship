using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Bait : MonoBehaviour, Enity
{
    public int speed = 5;
    public int acceleration = 5;
    public float range = 15;
    public float life = 5;

    public GameObject smoke;
    protected Vector3 direction;
    protected Vector3 accelerationDirection;
    protected int target;
    int health;

    Rigidbody2D rigidbody2D;

    // 目标服务：子弹和敌人通过 TargetService 找诱饵，不再按标签全局查找
    void OnEnable()
    {
        TargetService.RegisterBait(this);
    }

    void OnDisable()
    {
        TargetService.UnregisterBait(this);
    }

    // Start is called before the first frame update
    void Start()
    {
        rigidbody2D = GetComponent<Rigidbody2D>();
    }

    // Update is called once per frame
    void Update()
    {
        direction += accelerationDirection * acceleration / speed * Time.deltaTime;
        direction = direction.normalized;
        if (target == 0)
            accelerationDirection = new Vector3(direction.y, -direction.x, 0);
        else
            accelerationDirection = new Vector3(-direction.y, direction.x, 0);

        rigidbody2D.linearVelocity = direction * speed;
        Turning();
        CheckRange();

        life -= Time.deltaTime;
        if (life <= 0)
            Die();
    }

    public void Init(Vector3 d, int h, float l)
    {
        direction = d;
        health = h;
        life = l;
        target = Random.Range(0, 2);
        if (target == 0)
            accelerationDirection = new Vector3(direction.y, -direction.x, 0);
        else
            accelerationDirection = new Vector3(-direction.y, direction.x, 0);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Bullet"))
        {
            BasicBullet bb = collision.GetComponent<BasicBullet>();
            if (bb != null && bb.IsAllyBullet) return; // 策反子弹会穿过诱饵（BasicBullet 里不死），也不该扣诱饵的血
            health -= collision.gameObject.GetComponent<Damage>().Damage();
            if (health <= 0)
            {
                Die();
            }
        }
    }

    protected void Die()
    {
        ObjectPool.Spawn(smoke, transform.position, transform.rotation);
        Destroy(gameObject);
    }

    void Turning()
    {
        if (direction.x > 0)
            transform.rotation = Quaternion.Euler(0, 0, -Vector2.Angle(Vector2.up, direction) + 90);
        else
            transform.rotation = Quaternion.Euler(0, 0, Vector2.Angle(Vector2.up, direction) + 90);
    }

    protected void CheckRange()
    {
        if (transform.position.magnitude > range)
        {
            Die();
        }
    }

    public void Hurt(int d)
    {
        health -= d;
        if (health <= 0)
        {
            Die();
        }
    }
}
