using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 图钉怪 Thumbtack Miner：在场上随机游走，每 placeInterval 秒在当前位置按下一枚图钉（Thumbtack）。
/// 每只图钉怪最多同时保留 maxTacks 枚，超出时最旧的先消失。自己没有子弹。
/// 图钉怪死亡后，已按下的图钉照常留到寿命结束。
/// 倒戈：游走时朝最近的原阵营敌人靠近，按下的是倒戈图钉（不伤玩家，碰到原阵营敌人就弹射）。
/// 由 Batch2Enemies 用代码生成，不需要预制体。
/// </summary>
public class EnemyThumbtackMiner : BasicEnemy
{
    [Header("游走")]
    [Tooltip("游走速度（世界单位/秒）")]
    public float wanderSpeed = 1.6f;
    [Tooltip("最长多久换一个游走目标（秒）")]
    public float wanderRetarget = 3f;
    [Tooltip("游走区域向内收缩的边距（世界单位），区域来自 GameController.endRange。T37：0.3 → 0.8，少贴边")]
    public float wanderMargin = 0.8f;
    [Tooltip("倒戈时，游走目标在原阵营敌人周围的随机半径")]
    public float allyTargetJitter = 1f;

    [Header("图钉")]
    [Tooltip("图钉预制体（代码生成的模板，走对象池）")]
    public GameObject tackPrefab;
    [Tooltip("按图钉的间隔（秒）")]
    public float placeInterval = 4f;
    [Tooltip("同时最多保留几枚图钉（超出时最旧的消失）")]
    public int maxTacks = 4;
    [Tooltip("按图钉时停下的时间（秒）")]
    public float placePause = 0.35f;

    [Header("表现")]
    [Tooltip("受击闪烁颜色")]
    public Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    [Tooltip("闪烁时长（秒）")]
    public float flashTime = 0.12f;

    readonly List<Thumbtack> tacks = new List<Thumbtack>();
    Vector2 wanderTarget;
    float retargetTimer;
    float placeTimer;
    float pauseTimer;
    float flashTimer;
    float walkPhase;
    SpriteRenderer sr;

    void Awake()
    {
        sr = GetComponentInChildren<SpriteRenderer>();
        walkPhase = Random.value * 10f;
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
        if (inPosition) UpdatePlacing(Time.deltaTime);
        UpdateVisual(Time.deltaTime);
    }

    protected override void Move()
    {
        if (!inPosition)
        {
            transform.position += direction * speed * Time.deltaTime;
            if ((transform.position - endPosition).magnitude <= 0.1f)
            {
                inPosition = true;
                PickWanderTarget();
            }
            CheckRange();
            return;
        }

        if (pauseTimer > 0f)
        {
            pauseTimer -= Time.deltaTime;
            CheckRange();
            return;
        }

        retargetTimer -= Time.deltaTime;
        Vector2 pos = transform.position;
        Vector2 to = wanderTarget - pos;
        if (retargetTimer <= 0f || to.sqrMagnitude < 0.04f)
        {
            PickWanderTarget();
            to = wanderTarget - pos;
        }
        if (to.sqrMagnitude > 1e-6f)
        {
            direction = to.normalized;
            float step = Mathf.Min(wanderSpeed * Time.deltaTime, to.magnitude);
            transform.position += direction * step;
        }
        CheckRange();
    }

    void PickWanderTarget()
    {
        retargetTimer = wanderRetarget * Random.Range(0.6f, 1f);
        Rect area = Batch2Enemies.PlayArea();
        float m = Mathf.Min(wanderMargin, area.width * 0.25f, area.height * 0.25f);
        area = Rect.MinMaxRect(area.xMin + m, area.yMin + m, area.xMax - m, area.yMax - m);

        if (IsAlly)
        {
            // T10：倒戈时去敌人最密集的地方布雷（没有普通敌人时去最近的 Boss 本体 / 部位）
            Vector2 c;
            bool has = DensestHostileSpot(out c);
            if (!has)
            {
                Transform foe = TargetService.NearestHostileTarget(transform.position, this);
                if (foe != null) { c = foe.position; has = true; }
            }
            if (has)
            {
                Vector2 p = c + Random.insideUnitCircle * allyTargetJitter;
                wanderTarget = new Vector2(Mathf.Clamp(p.x, area.xMin, area.xMax), Mathf.Clamp(p.y, area.yMin, area.yMax));
                return;
            }
        }
        wanderTarget = new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
    }

    static readonly List<BasicEnemy> clusterBuffer = new List<BasicEnemy>();

    /// <summary>原阵营敌人最密集的位置（以每个敌人为中心数 minerClusterRadius 内的敌人数，取最多的那几个的平均位置）。没有敌人时返回 false。</summary>
    bool DensestHostileSpot(out Vector2 spot)
    {
        spot = Vector2.zero;
        TargetService.CopyEnemies(clusterBuffer);
        float r2 = AllySettings.Current.minerClusterRadius * AllySettings.Current.minerClusterRadius;
        int bestCount = 0;
        for (int i = 0; i < clusterBuffer.Count; i++)
        {
            BasicEnemy a = clusterBuffer[i];
            if (a == null || a == this || a.IsAlly || a.health <= 0) continue;
            Vector2 ap = a.transform.position;
            Vector2 sum = Vector2.zero;
            int n = 0;
            for (int j = 0; j < clusterBuffer.Count; j++)
            {
                BasicEnemy b = clusterBuffer[j];
                if (b == null || b == this || b.IsAlly || b.health <= 0) continue;
                Vector2 bp = b.transform.position;
                if ((bp - ap).sqrMagnitude > r2) continue;
                sum += bp;
                n++;
            }
            if (n > bestCount)
            {
                bestCount = n;
                spot = sum / n;
            }
        }
        clusterBuffer.Clear();
        return bestCount > 0;
    }

    // ---------------- 图钉 ----------------

    void UpdatePlacing(float dt)
    {
        if (CombatRules.HoldFire(this)) return; // Passing Notes：巡视期间不放图钉
        placeTimer += dt;
        float interval = IsAlly ? placeInterval * Mathf.Max(0.1f, AllySettings.Current.minerPlaceIntervalMultiplier) : placeInterval; // T10：倒戈时布雷更快
        if (placeTimer < interval) return;
        placeTimer = 0f;
        PlaceTack();
    }

    void PlaceTack()
    {
        if (tackPrefab == null) return;
        tacks.RemoveAll(t => t == null || !t.isActiveAndEnabled);
        // 超出上限：最旧的先消失（不弹射）
        while (tacks.Count >= Mathf.Max(1, maxTacks))
        {
            Thumbtack oldest = tacks[0];
            tacks.RemoveAt(0);
            if (oldest != null) oldest.Remove(true);
        }

        GameObject go = ObjectPool.Spawn(tackPrefab, transform.position, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
        if (go == null) return;
        Thumbtack tack = go.GetComponent<Thumbtack>();
        if (tack == null) return;
        tack.Setup(this, IsAlly);
        tacks.Add(tack);
        pauseTimer = placePause;
    }

    /// <summary>图钉消失时回调（被引爆、到时、被顶掉）。</summary>
    public void OnTackRemoved(Thumbtack t)
    {
        tacks.Remove(t);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        // 死亡后图钉留在场上，只是不再归它管（不会再因为上限被顶掉）
        foreach (Thumbtack t in tacks)
            if (t != null) t.Detach();
        tacks.Clear();
    }

    // ---------------- 受击 ----------------

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (CombatRules.IgnoreHitOn(this, collision)) return; // 倒戈中不吃倒戈子弹、不因碰玩家受伤
        if (health <= 0) return;
        if (!collision.CompareTag("Bullet") && !collision.CompareTag("Player")) return;

        Damage d = collision.GetComponentInParent<Damage>();
        int dmg = (d != null ? d.Damage() : 1) + CombatRules.BulletBonusVsEnemy(collision);
        GameController gc = TargetService.GameController;
        if (gc != null) gc.AddMoney(money);
        flashTimer = flashTime;
        HurtFrom(dmg, collision);
    }

    // ---------------- 表现 ----------------

    void UpdateVisual(float dt)
    {
        if (sr == null) return;
        // 走路时左右摇晃
        bool walking = inPosition && pauseTimer <= 0f;
        walkPhase += dt * (walking ? 12f : 0f);
        sr.transform.localRotation = Quaternion.Euler(0f, 0f, walking ? Mathf.Sin(walkPhase) * 8f : 0f);
        float squash = pauseTimer > 0f ? 0.85f : 1f; // 按图钉时往下压
        sr.transform.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f);

        if (IsAlly) return; // 倒戈时颜色由 EnemyFaction 接管
        if (flashTimer > 0f)
        {
            flashTimer -= dt;
            sr.color = Color.Lerp(Color.white, hitFlashColor, Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, flashTime)));
        }
        else if (sr.color != Color.white)
        {
            sr.color = Color.white;
        }
    }
}
