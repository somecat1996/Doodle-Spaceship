using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 老师的范围攻击（PLAYTEST 设计 E）：被老师抓到后，老师朝玩家扔粉笔擦。
///
/// 每次攻击：在目标位置显示预警圈（位置在发动那一刻锁定，不跟随玩家），warningDuration 秒后粉笔擦落地，
/// 圈内的玩家（PlayerCollider.TakeHit，kind = "Teacher"，遵守受击无敌）、普通敌人（BasicEnemy.Hurt）、
/// Boss 本体和部位（IBossTarget.TakeBossHit，来源 BossDamageSource.Teacher，本体按 Boss 自己的本体倍率）都受伤。
///
/// 本局第 n 次被抓就连续扔 n 个（上限 maxStrikes），每个间隔 strikeInterval 秒。
/// 第 1 个瞄准玩家当时的位置，之后的瞄准"玩家当时位置 + 速度 × predictTime + 随机偏移"。
/// 次数由 TeacherPatrol.CaughtCount 记录（整局累计，翻页不清零）。
///
/// 和 TeacherPatrol 挂在同一个物体上（TeacherPatrol.Awake 自动添加）。特效走 ObjectPool（ChalkStrikeFx）。
/// </summary>
public class TeacherStrike : MonoBehaviour
{
    [Header("开关")]
    [Tooltip("被抓时扔粉笔擦；关掉则恢复旧行为（直接扣 TeacherPatrol.caughtDamage 点血）")]
    public bool useStrike = true;

    [Header("次数和节奏（秒，游戏时间，暂停 / 选卡时不走）")]
    [Tooltip("一次被抓最多扔几个（本局第 n 次被抓扔 n 个，不超过这个数）")]
    public int maxStrikes = 5;
    [Tooltip("连续几个粉笔擦之间的间隔（每个的预警开始时间相差这么多）")]
    public float strikeInterval = 0.4f;
    [Tooltip("预警圈显示多久后落地造成伤害")]
    public float warningDuration = 1f;

    [Header("范围")]
    [Tooltip("预警圈面积占屏幕面积的比例（0.25 = 四分之一屏幕）。radiusOverride > 0 时不用这个")]
    [Range(0.02f, 1f)] public float screenAreaFraction = 0.25f;
    [Tooltip("固定半径（世界单位）；0 = 按 screenAreaFraction 和主摄像机计算")]
    public float radiusOverride = 0f;
    [Tooltip("按屏幕算出来的半径的下限 / 上限（世界单位）")]
    public float minRadius = 1f;
    public float maxRadius = 8f;

    [Header("瞄准（第 2 个起）")]
    [Tooltip("预判：瞄准 玩家位置 + 玩家速度 × predictTime（秒）；0 = 不预判")]
    public float predictTime = 0.5f;
    [Tooltip("再加一个随机偏移，最大距离（世界单位）")]
    public float nearbyJitter = 1.2f;
    [Tooltip("预判 + 偏移的总距离上限（世界单位），避免玩家高速移动时扔得太远")]
    public float maxLead = 3f;
    [Tooltip("目标限制在屏幕内，离屏幕边至少这么远（世界单位）")]
    public float screenMargin = 0.5f;

    [Header("伤害")]
    [Tooltip("对玩家的伤害（走 PlayerCollider.TakeHit，受击无敌期间不会再扣）")]
    public int playerDamage = 1;
    [Tooltip("对普通敌人的伤害（BasicEnemy.Hurt）")]
    public int enemyDamage = 2;
    [Tooltip("对 Boss 的原始伤害：部位按这个数扣，本体再乘 Boss 的本体倍率（默认 0.1，最少 1）")]
    public int bossDamage = 3;
    [Tooltip("倒戈中的敌人也会被砸到")]
    public bool hitAllies = true;
    [Tooltip("判定 Boss 目标时圈的额外余量（世界单位）")]
    public float bossMargin = 0.2f;
    [Tooltip("判定普通敌人时圈的额外余量（世界单位）")]
    public float enemyMargin = 0.2f;

    [Header("表现")]
    [Tooltip("粉笔擦从老师阴影那一侧飞进来，飞行时间（秒，算在预警时间的最后一段里）")]
    public float flightTime = 0.45f;
    [Tooltip("飞行弧线的高度（世界单位，向屏幕上方拱起）")]
    public float arcHeight = 2.5f;
    [Tooltip("粉笔擦大小（世界单位，宽 × 高）")]
    public Vector2 eraserSize = new Vector2(1.3f, 0.6f);
    [Tooltip("落地后粉笔擦留在纸上的时间和淡出时间（秒）")]
    public float eraserLinger = 0.35f;
    public float eraserFade = 0.3f;
    [Tooltip("落地震屏（借用 InkSystem 上的 InkCameraShake）")]
    public float shakeAmplitude = 0.12f;
    public float shakeDuration = 0.2f;
    [Tooltip("落地时扬起的粉笔灰：颗数、扩散距离（相对半径）、持续时间")]
    public int dustCount = 14;
    [Range(0.1f, 1.5f)] public float dustSpread = 0.7f;
    public float dustLife = 0.55f;
    public Color warningColor = new Color(0.95f, 0.2f, 0.15f, 0.9f);
    public Color fillColor = new Color(0.95f, 0.25f, 0.2f, 0.16f);
    public Color dustColor = new Color(1f, 1f, 1f, 0.85f);
    [Tooltip("预警圈的排序（纸面 -1000 之上、敌人之下）；粉笔擦和粉笔灰的排序（墨线 10 之上）")]
    public int circleSortingOrder = -5;
    public int eraserSortingOrder = 20;
    [Tooltip("粉笔擦和粉笔灰所在的排序层（敌人、墨线都在 Gameobject 层；预警圈留在 Default 层，压在纸面上）")]
    public string eraserSortingLayer = "Gameobject";

    [Header("调试")]
    [Tooltip("按这个键模拟一次被抓（计数 +1 并扔对应数量的粉笔擦，Boss 战中也能用）；None = 关闭")]
    public KeyCode debugKey = KeyCode.F8;

    // ---------------- 状态 ----------------

    /// <summary>当前在场上的粉笔擦数量 + 还没开始的数量。</summary>
    public int ActiveCount { get { return active.Count + pending.Count; } }

    readonly List<float> pending = new List<float>();     // 还没开始的攻击：剩余等待时间
    readonly List<ChalkStrikeFx> active = new List<ChalkStrikeFx>();
    int strikeIndexInVolley;
    int volleyEdge;

    GameObject template;
    Vector3 lastPlayerPos;
    bool hasLastPlayerPos;
    Vector2 playerVelocity;

    readonly List<BasicEnemy> enemyBuffer = new List<BasicEnemy>();
    readonly List<IBossTarget> bossBuffer = new List<IBossTarget>();
    readonly List<Vector2> circlePoly = new List<Vector2>();

    TeacherPatrol patrol;

    void Awake()
    {
        patrol = GetComponent<TeacherPatrol>();
        BuildTemplate();
    }

    /// <summary>
    /// 池用的"预制体"：一个挂了 ChalkStrikeFx 的空物体，放在未激活的父物体下（自己保持激活，
    /// 所以 Instantiate 出来的副本是激活的；模板本身不会执行 Awake）。
    /// </summary>
    void BuildTemplate()
    {
        GameObject holder = new GameObject("ChalkStrikeTemplate");
        holder.transform.SetParent(transform, false);
        holder.SetActive(false);
        template = new GameObject("ChalkStrike");
        template.transform.SetParent(holder.transform, false);
        template.AddComponent<ChalkStrikeFx>();
    }

    // ---------------- 公开接口 ----------------

    /// <summary>
    /// 连续扔 count 个粉笔擦（第一个立即开始预警）。shadowEdge 是老师阴影所在的边（0 左 1 右 2 上 3 下），
    /// 粉笔擦从那一侧飞进来。正在扔的一轮还没扔完时，新的一轮排在后面。
    /// </summary>
    public void Launch(int count, int shadowEdge)
    {
        count = Mathf.Clamp(count, 0, Mathf.Max(1, maxStrikes));
        if (count <= 0) return;
        if (pending.Count == 0) strikeIndexInVolley = 0;
        volleyEdge = shadowEdge;
        float baseDelay = pending.Count > 0 ? pending[pending.Count - 1] + Mathf.Max(0f, strikeInterval) : 0f;
        for (int i = 0; i < count; i++)
            pending.Add(baseDelay + i * Mathf.Max(0f, strikeInterval));
    }

    /// <summary>取消还没开始的攻击，场上的预警圈和粉笔擦立即回收（本局结束时）。</summary>
    public void CancelAll()
    {
        pending.Clear();
        for (int i = active.Count - 1; i >= 0; i--)
            if (active[i] != null) active[i].Cancel();
        active.Clear();
    }

    /// <summary>当前设置下的预警圈半径（世界单位）。</summary>
    public float Radius
    {
        get
        {
            if (radiusOverride > 0f) return radiusOverride;
            Camera cam = Camera.main;
            float h = cam != null && cam.orthographic ? cam.orthographicSize * 2f : 10f;
            float w = cam != null ? h * cam.aspect : h * 16f / 9f;
            // 圆面积 = 屏幕面积 × 比例 → r = sqrt(w·h·比例 / π)
            float r = Mathf.Sqrt(w * h * Mathf.Clamp01(screenAreaFraction) / Mathf.PI);
            return Mathf.Clamp(r, Mathf.Max(0.1f, minRadius), Mathf.Max(minRadius, maxRadius));
        }
    }

    // ---------------- 每帧 ----------------

    void Update()
    {
        TrackPlayer();

        if (debugKey != KeyCode.None && Input.GetKeyDown(debugKey) && patrol != null)
            patrol.DebugCatch();

        float dt = Time.deltaTime; // 暂停 / 选卡（timeScale = 0）时为 0，攻击跟着停
        if (pending.Count > 0)
        {
            for (int i = 0; i < pending.Count; i++) pending[i] -= dt;
            while (pending.Count > 0 && pending[0] <= 0f)
            {
                pending.RemoveAt(0);
                StartStrike();
            }
        }
        for (int i = active.Count - 1; i >= 0; i--)
            if (active[i] == null || !active[i].isActiveAndEnabled) active.RemoveAt(i);
    }

    void TrackPlayer()
    {
        Transform p = TargetService.PlayerTransform;
        float dt = Time.deltaTime;
        if (p == null) { hasLastPlayerPos = false; playerVelocity = Vector2.zero; return; }
        if (dt <= 0f) { hasLastPlayerPos = false; return; } // 暂停时飞船不动、恢复时跳到鼠标处：这一跳不算速度
        Vector3 pos = p.position;
        if (hasLastPlayerPos && dt > 0f)
        {
            Vector2 v = (pos - lastPlayerPos) / dt;
            playerVelocity = Vector2.Lerp(playerVelocity, v, 1f - Mathf.Exp(-dt * 8f)); // 平滑，避免鼠标抖动
        }
        lastPlayerPos = pos;
        hasLastPlayerPos = true;
    }

    void StartStrike()
    {
        Transform p = TargetService.PlayerTransform;
        if (p == null) return; // 玩家已经没了：不扔
        Vector2 target = p.position;
        if (strikeIndexInVolley > 0)
        {
            Vector2 lead = playerVelocity * Mathf.Max(0f, predictTime) + Random.insideUnitCircle * Mathf.Max(0f, nearbyJitter);
            target += Vector2.ClampMagnitude(lead, Mathf.Max(0f, maxLead));
        }
        strikeIndexInVolley++;
        target = ClampToScreen(target);

        GameObject go = ObjectPool.Spawn(template, target, Quaternion.identity);
        if (go == null) return;
        ChalkStrikeFx fx = go.GetComponent<ChalkStrikeFx>();
        if (fx == null) { ObjectPool.Release(go); return; }
        fx.Begin(this, target, Radius, EdgeStart(target, volleyEdge));
        active.Add(fx);
    }

    Vector2 ClampToScreen(Vector2 v)
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic) return v;
        float h = cam.orthographicSize, w = h * cam.aspect;
        Vector2 c = cam.transform.position;
        float mx = Mathf.Max(0f, w - screenMargin), my = Mathf.Max(0f, h - screenMargin);
        return new Vector2(Mathf.Clamp(v.x, c.x - mx, c.x + mx), Mathf.Clamp(v.y, c.y - my, c.y + my));
    }

    /// <summary>粉笔擦的起飞点：老师阴影那一侧的屏幕外。</summary>
    Vector2 EdgeStart(Vector2 target, int edge)
    {
        Camera cam = Camera.main;
        float h = cam != null && cam.orthographic ? cam.orthographicSize : 5f;
        float w = h * (cam != null ? cam.aspect : 16f / 9f);
        Vector2 c = cam != null ? (Vector2)cam.transform.position : Vector2.zero;
        switch (edge)
        {
            case 0: return new Vector2(c.x - w - 1.5f, target.y);
            case 1: return new Vector2(c.x + w + 1.5f, target.y);
            case 2: return new Vector2(target.x, c.y + h + 1.5f);
            default: return new Vector2(target.x, c.y - h - 1.5f);
        }
    }

    // ---------------- 落地结算（ChalkStrikeFx 调用） ----------------

    /// <summary>粉笔擦落地：结算圈内的伤害，并震屏。</summary>
    public void Impact(Vector2 center, float radius)
    {
        CombatEvents.RaiseTeacherStrikeImpact(center); // T16 音效
        // 玩家
        Transform p = TargetService.PlayerTransform;
        if (p != null && playerDamage > 0 && Vector2.Distance(p.position, center) <= radius)
        {
            PlayerCollider pc = p.GetComponentInChildren<PlayerCollider>();
            if (pc == null) pc = FindAnyObjectByType<PlayerCollider>();
            if (pc != null) pc.TakeHit(playerDamage, "Teacher", gameObject); // 遵守受击无敌；Desk Cover 照常生效
        }

        // 普通敌人
        if (enemyDamage > 0)
        {
            TargetService.CopyEnemies(enemyBuffer);
            float r = radius + Mathf.Max(0f, enemyMargin);
            for (int i = 0; i < enemyBuffer.Count; i++)
            {
                BasicEnemy e = enemyBuffer[i];
                if (e == null || e.health <= 0 || e.IsDropping) continue;
                if (e.IsAlly && !hitAllies) continue;
                if (Vector2.Distance(e.transform.position, center) > r) continue;
                e.Hurt(enemyDamage);
            }
            enemyBuffer.Clear();
        }

        // Boss 本体和部位：用圆形多边形和画圈同样的判定
        if (bossDamage > 0)
        {
            BuildCircle(center, radius);
            TargetService.CopyBossTargets(bossBuffer);
            for (int i = 0; i < bossBuffer.Count; i++)
            {
                IBossTarget t = bossBuffer[i];
                if (t == null || !t.CanBeHit || !t.OverlapsLoop(circlePoly, Mathf.Max(0f, bossMargin))) continue;
                Transform at = t.AimTransform;
                Vector2 point = at != null ? (Vector2)at.position : center;
                Vector2 dir = point - center;
                t.TakeBossHit(new BossHitInfo(bossDamage, BossDamageSource.Teacher, gameObject,
                    dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.zero, point));
            }
            bossBuffer.Clear();
        }

        // 震屏
        InkSystem ink = InkSystem.Instance;
        InkCameraShake shake = ink != null ? ink.GetComponent<InkCameraShake>() : null;
        if (shake != null) shake.Shake(shakeAmplitude, shakeDuration);
    }

    void BuildCircle(Vector2 c, float r)
    {
        circlePoly.Clear();
        const int n = 32;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            circlePoly.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
        }
    }
}
