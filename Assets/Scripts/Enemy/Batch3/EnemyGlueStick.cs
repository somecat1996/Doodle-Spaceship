using UnityEngine;

/// <summary>
/// 胶水怪 Glue Stick（T13）：游走时一路留下胶水痕（GlueTrail），游走目标偏向玩家附近，在玩家要走的路上涂胶。
/// 飞船经过胶水减速；任何子弹经过胶水都变慢（敌我一样）。自己不开火，靠身体撞人。
/// 倒戈：走到原阵营敌人附近涂胶（倒戈胶水不粘飞船，只让原阵营敌人减速；子弹照样变慢）。
/// 由 Batch3Enemies 用代码生成，不需要预制体。
/// </summary>
public class EnemyGlueStick : Batch3Enemy
{
    [Header("胶水")]
    [Tooltip("每走多远涂一个胶水点（世界单位）")]
    public float blobSpacing = 0.35f;
    [Tooltip("胶水点半径（世界单位）")]
    public float blobRadius = 0.32f;
    [Tooltip("胶水点持续时间（秒，不含淡出）")]
    public float blobLife = 6f;
    [Tooltip("游走目标落在玩家附近的概率（0~1），其余随机")]
    [Range(0f, 1f)] public float chasePlayerChance = 0.6f;
    [Tooltip("游走目标在玩家 / 敌人周围的随机半径")]
    public float targetJitter = 1.6f;

    float sinceLastBlob;
    float wobble;

    protected override void Tick(float dt) { }

    protected override void OnMoved(float distance)
    {
        if (CombatRules.HoldFire(this)) return; // Passing Notes：巡视期间不涂胶
        sinceLastBlob += distance;
        if (sinceLastBlob < Mathf.Max(0.05f, blobSpacing)) return;
        sinceLastBlob = 0f;
        // 涂在身后（胶头那一端）
        Vector2 back = (Vector2)transform.position - (Vector2)direction * BodyRadius() * 0.6f;
        GlueTrail.Add(back, blobRadius, blobLife, IsAlly);
    }

    protected override Vector2 PickWanderPoint(Rect area)
    {
        if (IsAlly)
        {
            BasicEnemy e = NearestHostileEnemy(transform.position);
            if (e != null) return (Vector2)e.transform.position + Random.insideUnitCircle * targetJitter * 0.6f;
            return base.PickWanderPoint(area);
        }
        Transform p = TargetService.PlayerTransform;
        if (p != null && Random.value < chasePlayerChance)
            return (Vector2)p.position + Random.insideUnitCircle * targetJitter;
        return base.PickWanderPoint(area);
    }

    protected override void UpdateVisual(float dt)
    {
        if (sr == null) return;
        // 走路时左右扭
        wobble += dt * (pauseTimer > 0f ? 0f : 10f);
        sr.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(wobble) * 10f);
    }
}
