using UnityEngine;

/// <summary>
/// 狗：不射击。就位后一直朝向诱饵（没有诱饵时朝向玩家）；
/// 诱饵或玩家进入感应范围后蓄力 dashCountdown 秒，然后沿直线冲刺。
/// 冲刺中撞到其他敌人会对其造成 attackingDamage 点伤害（友伤），自己也会受到对方的接触伤害。
/// 感应时优先诱饵：诱饵在范围内时冲向诱饵，否则才检查玩家。
///
/// 墨线互动：冲刺中碰到墨线时，按线段法线反射冲刺方向，继续冲刺，可以被墨线"引"进敌群。
/// 每次反射后有 inkBounceCooldown 秒冷却，避免贴着墨线来回抖动。
/// 墨线关闭（F1）或 InkSystem 不存在时直接穿过，不做任何反射。
///
/// Boss（PageBoss 伤害模型）：只有被墨线反弹过（InkBounced）或倒戈中的狗，冲刺撞到 Boss 本体 / 部位才造成伤害
/// （伤害来源 Ram，本体再乘本体倍率）；同一个目标 bossRamCooldown 秒内只算一次。普通的狗冲向玩家时穿过 Boss 不算。
/// 倒戈中的狗也会把 Boss 本体和部位当作感应目标（TargetService.NearestHostileTarget）。
/// </summary>
public class EnemyDog : BasicEnemy, Sensor
{
    [Header("冲刺")]
    [Tooltip("冲刺速度（世界单位/秒）")]
    public int dashSpeed = 10;
    [Tooltip("冲刺状态下的接触伤害（对敌人和玩家）")]
    public int attackingDamage = 2;
    [Tooltip("发现目标后蓄力多久才开始冲刺（秒）")]
    public float dashCountdown = 1;
    [Tooltip("感应范围（世界单位）")]
    public float sensorRange = 3;
    [Tooltip("冲刺撞到敌人时自己是否也受到对方的接触伤害（原设计为是）")]
    public bool takeRamDamage = true;

    [Header("墨线反射")]
    [Tooltip("冲刺时是否会被墨线反射")]
    public bool bounceOffInk = true;
    [Tooltip("从中心往前多远检测墨线（约等于狗头到中心的距离，世界单位）")]
    public float inkProbeDistance = 0.45f;
    [Tooltip("两次反射之间的最短间隔（秒），防止贴线抖动")]
    public float inkBounceCooldown = 0.12f;
    [Tooltip("反射后沿法线额外推开的距离（世界单位），防止下一帧又判定在线上")]
    public float inkPushOut = 0.05f;

    [Header("撞 Boss")]
    [Tooltip("同一个 Boss 目标（本体 / 某个部位）两次冲撞结算之间的最短间隔（秒）：部位有多个碰撞圆，避免一次穿过算多次")]
    public float bossRamCooldown = 0.4f;

    bool aggressive = false;
    float allyDashTimer;

    /// <summary>是否快冲出可玩区域（倒戈的狗在边上提前停下，免得飞出屏幕被移除）。</summary>
    bool NearPlayAreaEdge()
    {
        Rect r = EnemyDropIn.PlayArea();
        Vector2 p = transform.position;
        Vector2 ahead = p + (Vector2)direction * 0.4f;
        return !r.Contains(ahead);
    }
    float bounceTimer;
    IBossTarget lastRamTarget;
    float lastRamTime;

    /// <summary>这只狗冲刺时被墨线反弹过（撞 Boss 造成伤害的条件之一）。</summary>
    public bool InkBounced { get; private set; }

    /// <summary>是否已经开始冲刺（蓄力结束）。</summary>
    public bool IsDashing { get { return aggressive && dashCountdown < 0; } }

    /// <summary>每帧：移动 / 冲刺；没在冲刺时感应诱饵、玩家（倒戈时感应原阵营敌人和 Boss）。</summary>
    protected override void Update()
    {
        if (player == null)
            Die();
        if (activated)
        {
            Move();

            if (!aggressive)
            {
                // 策反中：只感应最近的原阵营敌人
                if (IsAlly)
                {
                    Transform foe = TargetService.NearestHostileTarget(transform.position, this); // 含 Boss 本体和部位
                    float range = Mathf.Max(sensorRange, AllySettings.Current.dogSensorRange); // T10：倒戈时感应范围更大
                    if (foe != null && (transform.position - foe.position).magnitude <= range)
                        Activate(foe.position);
                    return;
                }
                // 感应：优先诱饵（最近的一个），其次玩家
                Transform bait = TargetService.NearestBait(transform.position);
                if (bait != null && (transform.position - bait.position).magnitude <= sensorRange)
                    Activate(bait.position);
                else if (player && (transform.position - player.transform.position).magnitude <= sensorRange)
                    Activate(player.transform.position);
            }
        }
    }

    protected override void Move()
    {
        if (aggressive)
        {
            if (dashCountdown >= 0)
                dashCountdown -= Time.deltaTime;
            else
            {
                Dash(Time.deltaTime);
                // T10：倒戈的狗冲一小段就停下，重新找目标再冲（不再一路冲出屏幕）
                if (IsAlly)
                {
                    allyDashTimer += Time.deltaTime;
                    if (allyDashTimer >= Mathf.Max(0.1f, AllySettings.Current.dogDashTime) || NearPlayAreaEdge())
                    {
                        allyDashTimer = 0f;
                        aggressive = false;
                        dashCountdown = Mathf.Max(0f, AllySettings.Current.dogRewindup);
                    }
                }
            }
        }
        else if (inPosition)
        {
            Transform target = FacingTarget(); // 诱饵 > 玩家；策反中为最近的原阵营敌人
            if (target != null)
                direction = (target.position - transform.position).normalized;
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

    /// <summary>沿当前方向冲刺一帧；途中碰到墨线时反射方向。</summary>
    void Dash(float dt)
    {
        float step = dashSpeed * dt;
        if (bounceTimer > 0f)
            bounceTimer -= dt;
        else if (bounceOffInk)
            TryBounceOffInk(step);

        transform.position += direction * step;
    }

    void TryBounceOffInk(float step)
    {
        InkSystem ink = InkSystem.Instance;
        if (ink == null || !ink.inkEnabled) return;

        Vector2 origin = transform.position;
        Vector2 dir = direction;
        if (dir.sqrMagnitude < 1e-6f) return;

        float hitDist;
        Vector2 normal;
        // 从中心向前检测"狗头距离 + 本帧位移"，覆盖本帧会穿过的墨线
        if (!ink.RaycastInk(origin, dir, inkProbeDistance + step, out hitDist, out normal)) return;
        if (normal.sqrMagnitude < 1e-6f) return;

        Vector2 reflected = Vector2.Reflect(dir, normal).normalized;
        if (reflected.sqrMagnitude < 1e-6f) return;

        direction = new Vector3(reflected.x, reflected.y, 0f);
        // 推离墨线一点（法线朝向来向一侧），避免冷却结束时仍然压在线上
        transform.position += (Vector3)(normal * inkPushOut);
        Rotate(direction);
        bounceTimer = inkBounceCooldown;
        InkBounced = true;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        GameController gc = FindController();
        if (CombatRules.IgnoreHitOn(this, collision)) return; // 策反中不吃策反子弹、不因碰玩家受伤
        if (collision.CompareTag("Bullet") || collision.CompareTag("Player"))
        {
            Damage d = collision.GetComponentInParent<Damage>();
            if (d != null && collision.CompareTag("Bullet")) CombatEvents.RaiseBulletHitTarget(gameObject, collision.GetComponentInParent<BasicBullet>()); // 统计用
            if (d != null) HurtFrom(d.Damage() + CombatRules.BulletBonusVsEnemy(collision), collision);
            if (gc) gc.AddMoney(money);
        }
        else if (aggressive && collision.CompareTag("Enemy"))
        {
            // Boss 本体 / 部位：走统一伤害入口（只有被反弹或倒戈的狗才算）
            IBossTarget boss = BossDamage.FindTarget(collision);
            if (boss != null)
            {
                RamBoss(boss, collision);
                return;
            }
            // 冲刺友伤：撞到的敌人扣血，自己也吃对方的接触伤害（保留原设计）
            Enity other = collision.GetComponentInParent<Enity>();
            if (other == null || ReferenceEquals(other, this)) return;
            BasicEnemy otherEnemy = collision.GetComponentInParent<BasicEnemy>();
            if (IsAlly && otherEnemy != null && otherEnemy.IsAlly) return; // 策反的狗不撞自己人
            int otherMoney = otherEnemy ? otherEnemy.money : 0;
            Damage otherDamage = collision.GetComponentInParent<Damage>();

            BasicEnemy otherBe = other as BasicEnemy;
            if (IsAlly && otherBe != null) otherBe.HurtByAlly(Damage(), gameObject); // 倒戈统计
            else other.Hurt(Damage());
            if (takeRamDamage && otherDamage != null) Hurt(otherDamage.Damage());
            if (gc)
            {
                gc.AddMoney(otherMoney);
                gc.AddMoney(money);
            }
        }
    }

    /// <summary>冲刺撞到 Boss 目标：被墨线反弹过或倒戈中才造成伤害；自己照样吃对方的接触伤害。</summary>
    void RamBoss(IBossTarget target, Collider2D collision)
    {
        if (!IsDashing || (!IsAlly && !InkBounced)) return;
        if (ReferenceEquals(target, lastRamTarget) && Time.time - lastRamTime < bossRamCooldown) return;
        lastRamTarget = target;
        lastRamTime = Time.time;

        BossHitInfo hit = new BossHitInfo(Damage(), BossDamageSource.Ram, gameObject, direction, transform.position);
        int applied = target.TakeBossHit(hit);
        if (IsAlly) CombatEvents.RaiseAllyDamage(gameObject, (target as Component) != null ? ((Component)target).gameObject : null, applied, true);
        Damage otherDamage = collision.GetComponentInParent<Damage>();
        if (takeRamDamage && otherDamage != null) Hurt(otherDamage.Damage());
    }

    static GameController FindController()
    {
        return TargetService.GameController;
    }

    public void Activate(Vector3 dest)
    {
        if (!aggressive)
        {
            aggressive = true;
            direction = (dest - transform.position).normalized;
            Rotate(direction);
            if (animator) animator.SetTrigger("Aggressive");
            damage = attackingDamage;
        }
    }
}
