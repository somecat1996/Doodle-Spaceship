using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 课本骑士 Book Knight：举着课本当盾，慢慢转向玩家（有诱饵时转向诱饵），每 shootTime 秒发射一颗直线弹。
///  - 正面 guardHalfAngle×2（默认 120°）内挡住子弹：不掉血，课本闪蓝、抖一下，子弹残影被弹飞；
///    只有背面和侧面能受伤。玩家正面撞上来也伤不到它。
///  - 课本碰到墨线会把那一笔推开（整笔擦掉）。
///  - 画圈、激光、Dog 冲撞走 Hurt，不受课本保护。
///  - 倒戈：转向最近的原阵营敌人并朝它开火（倒戈子弹不伤玩家），课本不再擦玩家的墨线。
/// 由 Batch2Enemies 用代码生成，不需要预制体。
/// </summary>
public class EnemyBookKnight : BasicEnemy
{
    [Header("射击")]
    [Tooltip("子弹预制体（直线弹，默认借用 Prism 的子弹）")]
    public GameObject bullet;
    [Tooltip("射击间隔（秒）")]
    public float shootTime = 3f;
    [Tooltip("目标偏离正前方多少度以内才开火（度）")]
    public float aimTolerance = 30f;

    [Header("转向")]
    [Tooltip("转向速度（度/秒）")]
    public float turnSpeed = 55f;

    [Header("课本盾")]
    [Tooltip("课本（子物体上的 SpriteRenderer），用于闪烁和抖动")]
    public SpriteRenderer book;
    [Tooltip("正面挡弹的半角（度）：60 = 正面 120°")]
    public float guardHalfAngle = 60f;
    [Tooltip("挡住子弹时课本的闪烁颜色")]
    public Color blockFlashColor = new Color(0.35f, 0.6f, 1f, 1f);
    [Tooltip("背面/侧面受伤时身体的闪烁颜色")]
    public Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    [Tooltip("闪烁时长（秒）")]
    public float flashTime = 0.18f;
    [Tooltip("挡弹时课本向前顶出的距离（世界单位）")]
    public float blockPunch = 0.08f;
    [Tooltip("被弹飞的子弹残影速度")]
    public float bounceGhostSpeed = 6f;
    [Tooltip("子弹残影持续时间（秒）")]
    public float bounceGhostTime = 0.35f;

    [Header("推开墨线")]
    [Tooltip("课本推墨线的判定半径（沿课本取三个点，世界单位）")]
    public float bookTouchRadius = 0.14f;
    [Tooltip("课本半长（世界单位），用于沿课本取样")]
    public float bookHalfLength = 0.25f;
    [Tooltip("被推开的墨线残影颜色")]
    public Color eraseFxColor = new Color(0.55f, 0.55f, 0.6f, 0.8f);
    [Tooltip("残影持续时间（秒）")]
    public float eraseFxDuration = 0.35f;

    float shootTimer;
    Collider2D lastHitCollider;
    int lastHitFrame = -1;
    float bookFlashTimer;
    float bodyFlashTimer;
    Vector3 bookRestPos;
    SpriteRenderer bodySprite;
    Color bookBaseColor = Color.white;

    /// <summary>朝向（课本所在的一侧）。</summary>
    public Vector2 Facing { get { return transform.right; } }

    void Awake()
    {
        if (book != null)
        {
            bookRestPos = book.transform.localPosition;
            bookBaseColor = book.color;
        }
        foreach (SpriteRenderer r in GetComponentsInChildren<SpriteRenderer>())
            if (r != book) { bodySprite = r; break; }
    }

    void Update()
    {
        if (player == null)
        {
            Die(false);
            return;
        }
        if (!activated) return;

        Move();
        if (inPosition)
        {
            if (!IsAlly) PushInk();
            TryShoot();
        }
        UpdateVisual(Time.deltaTime);
    }

    protected override void Move()
    {
        if (!inPosition)
        {
            transform.position += direction * speed * Time.deltaTime;
            if ((transform.position - endPosition).magnitude <= 0.1f)
                inPosition = true;
            CheckRange();
            return;
        }

        // 慢慢转向目标（诱饵 > 玩家；倒戈时为最近的原阵营敌人）
        Transform target = FacingTarget();
        if (target != null)
        {
            Vector2 to = target.position - transform.position;
            if (to.sqrMagnitude > 1e-6f)
            {
                float want = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
                float cur = transform.eulerAngles.z;
                float next = Mathf.MoveTowardsAngle(cur, want, turnSpeed * Time.deltaTime);
                transform.rotation = Quaternion.Euler(0f, 0f, next);
                direction = Facing;
            }
        }
        CheckRange();
    }

    void TryShoot()
    {
        if (CombatRules.HoldFire(this)) return; // Passing Notes：巡视期间停火
        shootTimer += Time.deltaTime;
        if (shootTimer < shootTime) return;

        Transform target = FacingTarget();
        if (target == null) return; // 倒戈且没有原阵营敌人：不开火（计时保持已满，找到目标后立刻开火）
        Vector2 to = target.position - transform.position;
        if (Vector2.Angle(to, Facing) > aimTolerance) return; // 还没转过去

        shootTimer = 0f;
        if (bullet == null) return;
        GameObject go = ObjectPool.Spawn(bullet, transform.position, transform.rotation);
        if (go == null) return;
        BasicBullet b = go.GetComponent<BasicBullet>();
        if (b != null) b.SetAlly(IsAlly, IsAlly && CombatRules.AllyBulletsHome); // 出池时阵营已重置，这里总是重新设置
    }

    // ---------------- 推开墨线 ----------------

    void PushInk()
    {
        if (book == null || !Batch2Enemies.InkActive) return;
        Vector2 c = book.transform.position;
        Vector2 up = transform.up;
        for (int i = -1; i <= 1; i++)
        {
            List<InkStroke> near = Batch2Enemies.StrokesNear(c + up * (i * bookHalfLength), bookTouchRadius);
            if (near.Count == 0) continue;
            // 先拷贝：EraseStroke 只是延迟销毁，但缓冲区会被下一次查询覆盖
            InkStroke[] hit = near.ToArray();
            foreach (InkStroke s in hit)
                Batch2Enemies.EraseStroke(s, eraseFxColor, eraseFxDuration);
            book.transform.localPosition = bookRestPos + Vector3.right * blockPunch * 0.5f;
            return;
        }
    }

    // ---------------- 受击 ----------------

    /// <summary>某个位置是否在课本正面的挡弹范围内。</summary>
    public bool IsFrontal(Vector2 point)
    {
        Vector2 rel = point - (Vector2)transform.position;
        if (rel.sqrMagnitude < 1e-8f) return false;
        return Vector2.Angle(rel, Facing) <= guardHalfAngle;
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (CombatRules.IgnoreHitOn(this, collision)) return; // 倒戈中不吃倒戈子弹、不因碰玩家受伤
        if (health <= 0) return;
        bool isBullet = collision.CompareTag("Bullet");
        if (!isBullet && !collision.CompareTag("Player")) return;
        // 身体和课本是两个碰撞体：同一个对象同一帧同时碰到两者时只处理一次
        if (collision == lastHitCollider && Time.frameCount == lastHitFrame) return;
        lastHitCollider = collision;
        lastHitFrame = Time.frameCount;

        Vector2 hitPos = collision.transform.position;
        if (isBullet)
        {
            // 用"子弹现在的位置 - 一点速度"近似进入点，避免高速子弹穿进来后被判成侧面
            Rigidbody2D rb = collision.attachedRigidbody;
            if (rb != null) hitPos -= rb.linearVelocity * Time.fixedDeltaTime;
        }

        if (IsFrontal(hitPos))
        {
            Block(collision, hitPos);
            return;
        }

        Damage d = collision.GetComponentInParent<Damage>();
        int dmg = (d != null ? d.Damage() : 1) + CombatRules.BulletBonusVsEnemy(collision);
        GameController gc = TargetService.GameController;
        if (gc != null) gc.AddMoney(money);
        bodyFlashTimer = flashTime;
        Hurt(dmg);
    }

    /// <summary>正面挡下：不扣血；课本闪蓝并向前顶一下，子弹残影被弹飞。子弹本身碰到 Enemy 会自行消失。</summary>
    void Block(Collider2D collision, Vector2 hitPos)
    {
        bookFlashTimer = flashTime;
        if (book != null) book.transform.localPosition = bookRestPos + Vector3.right * blockPunch;

        if (!collision.CompareTag("Bullet")) return;
        Rigidbody2D rb = collision.attachedRigidbody;
        Vector2 v = rb != null ? rb.linearVelocity : Vector2.zero;
        Vector2 normal = Facing;
        Vector2 outDir = v.sqrMagnitude > 1e-6f ? Vector2.Reflect(v.normalized, normal) : normal;
        if (Vector2.Dot(outDir, normal) < 0f) outDir = normal;
        SpriteRenderer bulletSprite = collision.GetComponentInChildren<SpriteRenderer>();
        BossBounceFx.Spawn(bulletSprite, hitPos, outDir * bounceGhostSpeed, bounceGhostTime, blockFlashColor);
    }

    // ---------------- 表现 ----------------

    void UpdateVisual(float dt)
    {
        if (book != null)
        {
            // 课本顶出后弹回
            book.transform.localPosition = Vector3.MoveTowards(book.transform.localPosition, bookRestPos, 0.6f * dt);
        }
        // 倒戈时颜色由 EnemyFaction 在 LateUpdate 里接管
        if (IsAlly) return;

        if (book != null)
        {
            if (bookFlashTimer > 0f)
            {
                bookFlashTimer -= dt;
                book.color = Color.Lerp(bookBaseColor, blockFlashColor, Mathf.Clamp01(bookFlashTimer / Mathf.Max(0.01f, flashTime)));
            }
            else if (book.color != bookBaseColor)
            {
                book.color = bookBaseColor;
            }
        }
        if (bodySprite != null)
        {
            if (bodyFlashTimer > 0f)
            {
                bodyFlashTimer -= dt;
                bodySprite.color = Color.Lerp(Color.white, hitFlashColor, Mathf.Clamp01(bodyFlashTimer / Mathf.Max(0.01f, flashTime)));
            }
            else if (bodySprite.color != Color.white)
            {
                bodySprite.color = Color.white;
            }
        }
    }
}
