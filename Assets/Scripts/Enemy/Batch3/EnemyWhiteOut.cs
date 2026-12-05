using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 修正液怪 White-Out（T13）：慢慢游走，每隔 puddleInterval 秒停下来在脚下喷一摊修正液（WhiteOutPuddle）：
/// 水洼里的墨线被擦掉、笔尖在里面不能画线，持续几秒。另外隔一会儿朝玩家射一颗慢子弹。
/// 倒戈：喷出的水洼改为擦掉敌方子弹（不擦墨线、不挡画线），慢子弹打向原阵营敌人。
/// 由 Batch3Enemies 用代码生成，不需要预制体。
/// </summary>
public class EnemyWhiteOut : Batch3Enemy
{
    [Header("修正液")]
    [Tooltip("水洼模板（代码生成，走对象池）")]
    public GameObject puddlePrefab;
    [Tooltip("喷修正液的间隔（秒）")]
    public float puddleInterval = 6f;
    [Tooltip("水洼半径（世界单位）")]
    public float puddleRadius = 0.9f;
    [Tooltip("水洼生效时长（秒，不含渐显和淡出）")]
    public float puddleLife = 4.5f;
    [Tooltip("每只修正液怪同时最多几摊（超出时最旧的提前淡出）")]
    public int maxPuddles = 2;
    [Tooltip("喷的时候停下的时间（秒）")]
    public float sprayPause = 0.6f;

    [Header("慢子弹")]
    public GameObject bullet;
    [Tooltip("开火间隔（秒）")]
    public float shootInterval = 3.2f;
    [Tooltip("子弹速度倍率（借用的直线弹原速 20）")]
    public float bulletSpeedMult = 0.25f;

    readonly List<WhiteOutPuddle> puddles = new List<WhiteOutPuddle>();
    float puddleTimer;
    float shootTimer;
    float sprayAnim;

    protected override void Awake()
    {
        base.Awake();
        puddleTimer = puddleInterval * Random.Range(0.35f, 0.7f); // 第一摊来得快一些，错开多只的节奏
        shootTimer = shootInterval * Random.Range(0.3f, 0.8f);
    }

    protected override void Tick(float dt)
    {
        if (CombatRules.HoldFire(this)) return; // Passing Notes：巡视期间不喷、不射

        puddleTimer -= dt;
        if (puddleTimer <= 0f)
        {
            puddleTimer = puddleInterval;
            Spray();
        }

        shootTimer -= dt;
        if (shootTimer <= 0f && pauseTimer <= 0f)
        {
            Transform target = AttackTarget();
            if (target == null) return; // 倒戈且没有敌人：等着
            shootTimer = shootInterval;
            Vector2 to = (Vector2)(target.position - transform.position);
            if (to.sqrMagnitude < 1e-6f) to = Vector2.down;
            to.Normalize();
            FireStraight(bullet, (Vector2)transform.position + to * (BodyRadius() + 0.2f), to, bulletSpeedMult);
        }
    }

    void Spray()
    {
        if (puddlePrefab == null) return;
        puddles.RemoveAll(p => p == null || !p.isActiveAndEnabled || p.Owner != this); // 已回池（可能被别的修正液怪复用）的不再归我管
        while (puddles.Count >= Mathf.Max(1, maxPuddles))
        {
            WhiteOutPuddle oldest = puddles[0];
            puddles.RemoveAt(0);
            if (oldest != null && oldest.isActiveAndEnabled && oldest.Owner == this) ObjectPool.Release(oldest.gameObject);
        }
        GameObject go = ObjectPool.Spawn(puddlePrefab, transform.position, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
        if (go == null) return;
        WhiteOutPuddle p = go.GetComponent<WhiteOutPuddle>();
        if (p == null) return;
        p.Setup(puddleRadius, puddleLife, IsAlly, this);
        puddles.Add(p);
        pauseTimer = sprayPause;
        sprayAnim = sprayPause;
    }

    protected override Vector2 PickWanderPoint(Rect area)
    {
        if (IsAlly)
        {
            // 倒戈：走到原阵营敌人附近（水洼擦它们打出来的子弹）
            BasicEnemy e = NearestHostileEnemy(transform.position);
            if (e != null) return (Vector2)e.transform.position + Random.insideUnitCircle * 1.2f;
        }
        return base.PickWanderPoint(area);
    }

    protected override void UpdateVisual(float dt)
    {
        if (sr == null) return;
        // 喷的时候瓶身一挤一挤
        if (sprayAnim > 0f) sprayAnim -= dt;
        float k = sprayAnim > 0f ? 1f + 0.12f * Mathf.Sin(sprayAnim * 40f) : 1f;
        sr.transform.localScale = new Vector3(1f / k, k, 1f);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        puddles.Clear(); // 死亡后水洼照常留到时间结束
    }
}
