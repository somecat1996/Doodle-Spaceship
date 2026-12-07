using UnityEngine;

/// <summary>
/// 选择题方框 Multiple Choice（T30，第 4 页，默认关闭）：A/B/C/D 四个方框一列，其中一个涂黑。
/// 每 shootTime 秒重新涂黑一个（提前 windup 秒，站定），四格各朝目标发一颗慢弹：
/// 只有涂黑那格的是真子弹，其余三颗是假子弹（FakeBullets，不伤人、碰墨线散掉）。
/// 四颗并排平行飞，排列顺序和方框一致。倒戈：四颗都是真的，打敌人。
/// 字段名 shootTime 和现有射手一样，Sketchy 精英会自动缩短它。
/// </summary>
public class EnemyMultipleChoice : Batch3Enemy
{
    [Header("选择题")]
    public GameObject bullet;
    [Tooltip("发射间隔（秒）")]
    public float shootTime = 4f;
    [Tooltip("涂黑之后多久发射（秒），期间站定")]
    public float windup = 0.8f;
    [Tooltip("子弹速度倍率（借用的直线弹原速 20）")]
    public float bulletSpeedMult = 0.25f;
    [Tooltip("四颗子弹并排的间距（世界单位）")]
    public float bulletSpacing = 0.5f;

    [Header("外观（代码生成）")]
    public SpriteRenderer mark;
    [Tooltip("相邻方框的中心距（本地单位）")]
    public float boxStep = 0.28f;

    float fireTimer;
    float windupTimer = -1f;

    /// <summary>涂黑的是第几格（0 = A，从上往下）。</summary>
    public int Answer { get; private set; }
    /// <summary>发射过几轮（测试用）。</summary>
    public int Volleys { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        fireTimer = shootTime * Random.Range(0.4f, 0.8f);
        SetAnswer(Random.Range(0, 4));
    }

    void SetAnswer(int i)
    {
        Answer = Mathf.Clamp(i, 0, 3);
        if (mark != null) mark.transform.localPosition = new Vector3(0f, (1.5f - Answer) * boxStep, 0f);
    }

    protected override void Tick(float dt)
    {
        transform.rotation = Quaternion.identity; // 分身弹开时会被转向：题目始终正着
        if (windupTimer >= 0f)
        {
            windupTimer -= dt;
            pauseTimer = Mathf.Max(pauseTimer, 0.05f);
            if (windupTimer < 0f) Fire();
            return;
        }
        if (CombatRules.HoldFire(this)) return;
        fireTimer -= dt;
        if (fireTimer > Mathf.Max(0f, windup) || AttackTarget() == null) return;
        fireTimer = shootTime;
        SetAnswer(Random.Range(0, 4));
        windupTimer = Mathf.Max(0.05f, windup);
    }

    void Fire()
    {
        windupTimer = -1f;
        Transform target = AttackTarget();
        if (target == null || bullet == null || CombatRules.HoldFire(this)) return;
        fireTimer = shootTime;
        Vector2 c = transform.position;
        Vector2 dir = (Vector2)target.position - c;
        dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.down;
        // 并排方向：A 在上（水平排时 A 在左），从敌人碰撞体外面出发
        Vector2 side = new Vector2(-dir.y, dir.x);
        if (side.y < -0.01f || (Mathf.Abs(side.y) <= 0.01f && side.x > 0f)) side = -side;
        BasicBullet proto = bullet.GetComponent<BasicBullet>();
        Vector2 vel = dir * (proto != null ? proto.speed : 20f) * bulletSpeedMult;
        float ahead = Mathf.Max(0.1f, boxStep * 2f * Mathf.Abs(transform.lossyScale.y)) + 0.35f;
        for (int i = 0; i < 4; i++)
        {
            Vector2 from = c + dir * ahead + side * ((1.5f - i) * bulletSpacing);
            if (IsAlly || i == Answer) FireStraight(bullet, from, dir, bulletSpeedMult);
            else FakeBullets.Fire(from, vel);
        }
        Volleys++;
    }

    protected override Vector2 PickWanderPoint(Rect area)
    {
        return (Vector2)transform.position + Random.insideUnitCircle * 1.2f;
    }

    protected override void UpdateVisual(float dt)
    {
        if (mark == null) return;
        float s = windupTimer >= 0f ? 1f + 0.25f * Mathf.Abs(Mathf.Sin(windupTimer * 12f)) : 1f; // 蓄力时涂黑的格子一跳一跳
        mark.transform.localScale = new Vector3(s, s, 1f);
    }
}
