using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BasicBullet : MonoBehaviour, Damage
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
    // Start is called before the first frame update
    protected void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        rigidbody2D = GetComponent<Rigidbody2D>();
        activate = false;
        lifeTimer = 0;
        direction = player.transform.position - transform.position;
    }

    // Update is called once per frame
    protected virtual void Update()
    {
        Move();
    }

    protected virtual void Move()
    {
        if (!reflected && lifeTimer <= life) // 墨线：反弹后不再追踪
        {
            if (GameObject.FindGameObjectWithTag("Bait"))
                direction = (GameObject.FindGameObjectWithTag("Bait").transform.position - transform.position).normalized;
            else
                direction = (player.transform.position - transform.position).normalized;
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
        if (activate) 
            if (collision.tag == "Enemy" || collision.tag == "Player" || collision.tag == "Bait")
            {
                Die();
            }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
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
        Instantiate(smoke, transform.position, transform.rotation);
        Destroy(gameObject);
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
