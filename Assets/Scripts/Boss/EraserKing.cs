using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第一个 Boss：橡皮王 "ERASER KING"。由 PageDirector 按 PageConfig.bossId 通过 BossRegistry 生成（id "EraserKing"）。
///
/// 外观复用橡皮怪 Eraser 预制体（运行时实例化后移除 EnemyEraser 组件、放大约 3 倍，再挂上本组件），不改预制体。
///
/// 设计要点：
///  - 伤害模型见 PageBoss：没有部位，全部算本体（伤害 × bodyDamageMultiplier，最少 1）。
///    子弹、激光、被反弹 / 倒戈的敌人冲撞带来向，同样要从背后打中才算；画圈没有方向，圈住就算。
///  - 慢慢在纸面上来回横扫（之字形分行），扫过的墨线整笔擦掉，扫过的敌方子弹直接清掉。
///  - 只能从背后受伤：子弹的来向（速度方向）与 Boss 朝向的夹角 ≤ backHalfAngle 才算命中背面；
///    正面命中时子弹被弹开（弹飞残影 + 正面弧线闪光），不扣血。
///  - 每 summonInterval 秒在身边召唤 summonCount 只 BallShooter。
///  - 血量低于 enrageThreshold 时移动速度 × enrageSpeedMultiplier。
///  - 受到 dashHitsToTrigger 次攻击（T22：背面命中 + 正面挡下都算）后蓄力 dashWindup 秒，朝玩家（或诱饵）直线冲刺，
///    撞到活动范围的边（"墙"）后发晕 stunDuration 秒；冲刺后重新计数。按时间冲刺（dashInterval）默认关闭（enableTimedDash）。
///  - 露出弱点（T2 实现）：被反弹的子弹从背后命中累计 reflectedBackHitsToExpose 次，或者冲刺撞墙发晕，各请求一次。
/// 仍带 Enemy 标签：敌方子弹碰到它会消失、离开它的碰撞体后激活；玩家碰到它会受伤（实现 Damage 接口）。
/// </summary>
public class EraserKing : PageBoss
{
    [Header("基础")]
    public string displayName = "ERASER KING";
    [Tooltip("本体最大生命（由 PageDirector 按页数放大后传入）；受伤 × bodyDamageMultiplier")]
    public int maxHealth = 40;
    [Tooltip("玩家碰到 Boss 时受到的伤害")]
    public int contactDamage = 1;
    [Tooltip("每次从背后命中给的金币")]
    public int moneyPerHit = 1;
    [Tooltip("击败时给的金币")]
    public int moneyOnDefeat = 30;

    [Header("移动（之字形横扫）")]
    [Tooltip("横扫速度（世界单位/秒）")]
    public float moveSpeed = 1.1f;
    [Tooltip("入场速度（从纸外飞到第一个路点）")]
    public float entrySpeed = 2.5f;
    [Tooltip("转身速度（度/秒）")]
    public float turnSpeed = 140f;
    [Tooltip("横扫分几行（>=1）")]
    public int sweepRows = 3;
    [Tooltip("离路点多近算到达")]
    public float waypointReachDistance = 0.25f;
    [Tooltip("擦线时的左右摇摆角度（度，纯表现）")]
    public float wobbleAngle = 5f;

    [Header("移动方式（T38，轮换节奏见 moveVariety）")]
    [Tooltip("斜线穿行：在最上一行和最下一行之间走之字形（W 形）来回")]
    public bool zigzagEnabled = true;
    [Tooltip("斜线穿行被抽到的权重")]
    public float zigzagWeight = 1f;
    [Tooltip("斜线穿行：从左到右折几段（>= 2）")]
    public int zigzagSegments = 4;
    [Tooltip("追行：只在离玩家最近的那一行左右来回（每到一端重新挑行），行和原来的横扫行相同")]
    public bool chaseRowEnabled = true;
    [Tooltip("追行被抽到的权重")]
    public float chaseRowWeight = 1f;
    [Tooltip("追行时的速度倍数")]
    public float chaseRowSpeedMultiplier = 1f;

    [Header("狂暴")]
    [Tooltip("血量比例低于此值进入狂暴")]
    public float enrageThreshold = 0.5f;
    [Tooltip("狂暴后的移动速度倍数")]
    public float enrageSpeedMultiplier = 2f;
    public Color enrageTint = new Color(1f, 0.72f, 0.72f, 1f);

    [Header("擦除")]
    [Tooltip("离 Boss 中心多近的墨线会被整笔擦掉")]
    public float inkEraseRadius = 0.9f;
    [Tooltip("离 Boss 中心多近的子弹会被擦掉（只擦前半边、且不是正在飞向 Boss 的子弹）")]
    public float bulletEraseRadius = 0.95f;
    public Color eraseFxColor = new Color(0.55f, 0.55f, 0.6f, 0.8f);
    public float eraseFxDuration = 0.35f;

    [Header("只能从背后受伤")]
    [Tooltip("子弹来向与 Boss 朝向的夹角不超过此值才算背后命中（度）")]
    public float backHalfAngle = 75f;
    public Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    public Color blockFlashColor = new Color(0.55f, 0.75f, 1f, 1f);
    public float flashTime = 0.15f;
    [Tooltip("正面弹开的子弹残影速度")]
    public float bounceGhostSpeed = 7f;
    [Tooltip("弹开残影持续时间（秒）")]
    public float bounceGhostTime = 0.4f;
    [Tooltip("是否在背后画出红色弧线标出弱点")]
    public bool showBackMarker = true;
    public Color backMarkerColor = new Color(0.95f, 0.2f, 0.2f, 0.75f);
    public Color frontMarkerColor = new Color(0.55f, 0.75f, 1f, 1f);
    [Tooltip("弱点/挡板弧线半径（世界单位）")]
    public float markerRadius = 0.95f;
    public float markerWidth = 0.07f;

    [Header("露出弱点")]
    [Tooltip("被墨线反弹过的子弹从背后命中累计多少次请求露出一次弱点（之后重新计数）；0 = 不按次数露出")]
    public int reflectedBackHitsToExpose = 5;

    [Header("冲刺撞墙")]
    [Tooltip("是否会冲刺（冲刺撞墙发晕是露出弱点的条件之一）")]
    public bool enableDash = true;
    [Tooltip("T22：受到多少次攻击后冲刺（背面命中 + 正面挡下都算一次；冲刺 / 发晕期间不计）；0 = 不按次数冲刺")]
    public int dashHitsToTrigger = 8;
    [Tooltip("T22：是否还按时间冲刺（旧行为，默认关）")]
    public bool enableTimedDash = false;
    [Tooltip("按时间冲刺的间隔（秒，从上一次发晕结束算；enableTimedDash 打开时生效）")]
    public float dashInterval = 12f;
    [Tooltip("入场后第一次按时间冲刺的延迟（秒；enableTimedDash 打开时生效）")]
    public float firstDashDelay = 8f;
    [Tooltip("冲刺前的蓄力时间（秒）：原地抖动、转向目标")]
    public float dashWindup = 0.9f;
    [Tooltip("冲刺速度（世界单位/秒）")]
    public float dashSpeed = 9f;
    [Tooltip("冲刺最长时间（秒），超时没撞墙也停下（不发晕）")]
    public float dashMaxDuration = 3f;
    [Tooltip("\"墙\" = 敌人活动范围（GameController.endRange）向内收缩这么多（世界单位）")]
    public float dashWallMargin = 0.4f;
    [Tooltip("撞墙后发晕的时间（秒）")]
    public float stunDuration = 2.5f;
    [Tooltip("蓄力时的抖动幅度（度）")]
    public float windupWobbleAngle = 6f;
    public Color windupTint = new Color(1f, 0.85f, 0.4f, 1f);
    public Color stunTint = new Color(0.75f, 0.75f, 0.85f, 1f);

    [Header("召唤")]
    [Tooltip("召唤间隔（秒）")]
    public float summonInterval = 6f;
    [Tooltip("每次召唤的数量")]
    public int summonCount = 2;
    [Tooltip("召唤物出生点离 Boss 的距离")]
    public float summonSpawnRadius = 0.9f;
    [Tooltip("召唤物就位点离 Boss 的距离")]
    public float summonEndRadius = 2.6f;
    [Tooltip("场上召唤物上限（超过就少召唤）")]
    public int maxSummonsAlive = 6;

    public int MaxHealth { get { return Mathf.Max(1, maxHealth); } }
    public override string DisplayName { get { return displayName; } }
    /// <summary>被反弹的子弹从背后命中的累计次数（整场）。</summary>
    public int ReflectedBackHits { get; private set; }
    /// <summary>正在发晕（冲刺撞墙后）。</summary>
    public bool Stunned { get { return dashState == DashState.Stunned; } }
    /// <summary>当前朝向（单位向量）；背后 = 反方向。</summary>
    public Vector2 Facing { get { float r = facingAngle * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(r), Mathf.Sin(r)); } }

    // 由 Create 传入
    GameObject summonPrefab;
    GameObject smoke;
    Rect sweepArea;
    Rect summonArea;

    readonly List<Vector2> waypoints = new List<Vector2>();
    readonly List<GameObject> summons = new List<GameObject>();
    readonly Collider2D[] overlapBuffer = new Collider2D[64];
    ContactFilter2D bulletFilter;

    int waypointIndex;
    bool entering = true;
    float facingAngle;
    float summonTimer;
    float flashTimer;
    Color flashColor;
    float blockTimer;
    SpriteRenderer sr;
    Color baseColor = Color.white;
    LineRenderer backMarker;
    LineRenderer frontMarker;
    Material markerMaterial;
    GameController gameController;

    const int MarkerSegments = 16;

    enum DashState { None, Windup, Dashing, Stunned }
    DashState dashState;
    float dashTimer;       // 距离下一次冲刺的计时 / 当前状态已持续的时间
    Vector2 dashDir;
    int backHitsSinceExpose;

    // ===================== 生成 =====================

    /// <summary>BossRegistry 工厂：用 PageDirector 的 Eraser King 参数生成（行为与拆分前一致）。</summary>
    public static PageBoss Spawn(BossSpawnContext ctx)
    {
        PageDirector d = ctx.director;
        GameObject bossPrefab = ctx.FindEnemyPrefab(d != null ? d.bossPrefabName : "Eraser");
        GameObject summon = ctx.FindEnemyPrefab(d != null ? d.summonPrefabName : "BallShooter");
        float scale = d != null ? d.bossScaleMultiplier : 3f;
        Vector3 spawn = new Vector3(ctx.sweep.xMin, ctx.entryY, 0f);
        return Create(bossPrefab, summon, spawn, scale, ctx.scaledHealth, ctx.sweep, ctx.area);
    }

    /// <summary>
    /// 用橡皮怪预制体生成 Boss：在未激活的临时父物体下实例化（避免 EnemyEraser 的 Start/Update 跑起来），
    /// 移除所有 BasicEnemy 组件、放大，挂上 EraserKing 后再激活。prefab 为 null 时用代码画一个方块代替。
    /// </summary>
    public static EraserKing Create(GameObject eraserPrefab, GameObject summonPrefab, Vector3 position,
                                    float scaleMultiplier, int health, Rect sweepArea, Rect summonArea)
    {
        GameObject holder = new GameObject("EraserKingHolder");
        holder.SetActive(false);

        GameObject go;
        GameObject smoke = null;
        if (eraserPrefab != null)
        {
            go = Instantiate(eraserPrefab, position, Quaternion.identity, holder.transform);
            foreach (BasicEnemy be in go.GetComponents<BasicEnemy>())
            {
                if (smoke == null) smoke = be.smoke;
                DestroyImmediate(be);
            }
            Vector3 s = eraserPrefab.transform.localScale;
            go.transform.localScale = new Vector3(s.x * scaleMultiplier, s.y * scaleMultiplier, s.z);
        }
        else
        {
            Debug.LogWarning("[EraserKing] Eraser prefab not found, using a placeholder body.");
            go = CreatePlaceholderBody(holder.transform, position);
        }
        go.name = "EraserKing";
        go.tag = "Enemy";

        EraserKing k = go.AddComponent<EraserKing>();
        k.maxHealth = Mathf.Max(1, health);
        k.summonPrefab = summonPrefab;
        k.smoke = smoke;
        k.sweepArea = sweepArea;
        k.summonArea = summonArea;

        go.transform.SetParent(null, true); // 脱离未激活的父物体 → 激活，Awake/Start 此时才执行
        Destroy(holder);
        return k;
    }

    static GameObject CreatePlaceholderBody(Transform parent, Vector3 position)
    {
        GameObject go = new GameObject("EraserKing");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        Texture2D tex = new Texture2D(4, 4);
        Color[] px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(0.95f, 0.6f, 0.7f, 1f);
        tex.SetPixels(px);
        tex.Apply();
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        go.transform.localScale = new Vector3(1.6f, 1f, 1f);
        CircleCollider2D c = go.AddComponent<CircleCollider2D>();
        c.isTrigger = true;
        c.radius = 0.5f;
        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        return go;
    }

    // ===================== 生命周期 =====================

    void Awake()
    {
        InitBodyHealth(MaxHealth);
        sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null) baseColor = sr.color;
        bulletFilter = new ContactFilter2D();
        bulletFilter.useTriggers = true;
        bulletFilter.useLayerMask = false;
    }

    void Start()
    {
        gameController = TargetService.GameController;
        BuildWaypoints();
        // 初始朝向：面向第一个路点
        Vector2 to = waypoints[0] - (Vector2)transform.position;
        facingAngle = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
        summonTimer = 0f;
        dashTimer = dashInterval - Mathf.Max(0f, firstDashDelay);
        if (showBackMarker) CreateMarkers();
    }

    /// <summary>移动方式（T38）：0 = 三行来回（原来的），1 = 斜线穿行，2 = 追着玩家所在的行。</summary>
    public enum MoveStyle { Rows, Zigzag, ChaseRow }

    readonly float[] moveWeights = new float[3];
    protected override float[] MoveModeWeights
    {
        get
        {
            moveWeights[0] = 1f;
            moveWeights[1] = zigzagEnabled ? zigzagWeight : 0f;
            moveWeights[2] = chaseRowEnabled && sweepRows > 1 ? chaseRowWeight : 0f;
            return moveWeights;
        }
    }
    public override string MoveModeName { get { return ((MoveStyle)MoveMode).ToString(); } }

    protected override void OnMoveModeChanged()
    {
        BuildWaypoints();
        SnapToNearestWaypoint();
    }

    /// <summary>按当前移动方式生成路点（都在横扫区域 sweepArea 里）。</summary>
    void BuildWaypoints()
    {
        waypoints.Clear();
        if (MoveMode == (int)MoveStyle.Zigzag) { BuildZigzag(); return; }
        if (MoveMode == (int)MoveStyle.ChaseRow) { BuildChaseRow(); return; }
        int rows = Mathf.Max(1, sweepRows);
        float xMin = sweepArea.xMin, xMax = sweepArea.xMax;
        if (rows == 1)
        {
            float y = sweepArea.center.y;
            waypoints.Add(new Vector2(xMin, y));
            waypoints.Add(new Vector2(xMax, y));
            return;
        }
        // 行序列来回：0,1,..,n-1,n-2,..,1（长度为偶数，左右交替可以无缝循环）
        List<int> seq = new List<int>();
        for (int i = 0; i < rows; i++) seq.Add(i);
        for (int i = rows - 2; i >= 1; i--) seq.Add(i);
        for (int k = 0; k < seq.Count; k++)
        {
            float y = Mathf.Lerp(sweepArea.yMax, sweepArea.yMin, (float)seq[k] / (rows - 1));
            bool fromLeft = k % 2 == 0;
            waypoints.Add(new Vector2(fromLeft ? xMin : xMax, y));
            waypoints.Add(new Vector2(fromLeft ? xMax : xMin, y));
        }
    }

    /// <summary>斜线穿行：最上一行和最下一行之间的 W 形，正着走完再倒着走回来（循环无缝）。</summary>
    void BuildZigzag()
    {
        int seg = Mathf.Max(2, zigzagSegments);
        List<Vector2> pts = new List<Vector2>();
        for (int i = 0; i <= seg; i++)
        {
            float x = Mathf.Lerp(sweepArea.xMin, sweepArea.xMax, (float)i / seg);
            pts.Add(new Vector2(x, i % 2 == 0 ? sweepArea.yMax : sweepArea.yMin));
        }
        for (int i = 0; i < pts.Count; i++) waypoints.Add(pts[i]);
        for (int i = pts.Count - 2; i >= 1; i--) waypoints.Add(pts[i]);
    }

    /// <summary>追行：离玩家最近的那一行的两端（行的高度和原来的横扫行相同）。</summary>
    void BuildChaseRow()
    {
        float y = RowNearestPlayer();
        waypoints.Add(new Vector2(sweepArea.xMin, y));
        waypoints.Add(new Vector2(sweepArea.xMax, y));
    }

    float RowNearestPlayer()
    {
        int rows = Mathf.Max(1, sweepRows);
        if (rows == 1) return sweepArea.center.y;
        Transform p = TargetService.PlayerTransform;
        float py = p != null ? p.position.y : sweepArea.center.y;
        float best = sweepArea.yMax, bestD = float.PositiveInfinity;
        for (int i = 0; i < rows; i++)
        {
            float y = Mathf.Lerp(sweepArea.yMax, sweepArea.yMin, (float)i / (rows - 1));
            float d = Mathf.Abs(y - py);
            if (d < bestD) { bestD = d; best = y; }
        }
        return best;
    }

    /// <summary>下一个路点改成离当前位置最近的那个（换方式、冲刺结束时用）。</summary>
    void SnapToNearestWaypoint()
    {
        if (waypoints.Count == 0) return;
        Vector2 pos = transform.position;
        int best = 0;
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < waypoints.Count; i++)
        {
            float d = (waypoints[i] - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = i; }
        }
        waypointIndex = best;
    }

    void Update()
    {
        if (IsDead) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // 暂停/选卡时不动
        if (WeakPointBusy) return; // 弱点流程（离场 / 弱点 / 回场）期间：移动、攻击、召唤计时全部暂停，位置由 BossWeakPointCycle 控制

        if (!UpdateDash(dt)) Move(dt);
        if (dashState != DashState.Stunned)
        {
            EraseInk();
            EraseBullets();
        }
        UpdateSummons(dt);

        if (flashTimer > 0f) flashTimer -= dt;
        if (blockTimer > 0f) blockTimer -= dt;
    }

    void LateUpdate()
    {
        if (IsDead) return;
        if (sr != null)
        {
            Color body = Enraged ? baseColor * enrageTint : baseColor;
            if (dashState == DashState.Windup) body *= windupTint;
            else if (dashState == DashState.Stunned) body *= stunTint;
            float k = flashTime > 0f ? Mathf.Clamp01(flashTimer / flashTime) : 0f;
            sr.color = Color.Lerp(body, flashColor, k);
        }
        UpdateMarkers();
    }

    // ===================== 移动 =====================

    void Move(float dt)
    {
        if (waypoints.Count == 0) return;
        Vector2 pos = transform.position;
        Vector2 target = waypoints[waypointIndex];
        Vector2 to = target - pos;
        float dist = to.magnitude;

        float speed = entering ? entrySpeed : moveSpeed * (Enraged ? enrageSpeedMultiplier : 1f);
        if (!entering && MoveMode == (int)MoveStyle.ChaseRow) speed *= Mathf.Max(0.1f, chaseRowSpeedMultiplier);
        if (dist <= Mathf.Max(0.01f, waypointReachDistance))
        {
            bool wasEntering = entering;
            entering = false;
            if (!wasEntering && MoveMode == (int)MoveStyle.ChaseRow)
            {
                // 追行：每到一端重新挑离玩家最近的行，朝另一端走
                BuildWaypoints();
                waypointIndex = Mathf.Abs(pos.x - sweepArea.xMin) < Mathf.Abs(pos.x - sweepArea.xMax) ? 1 : 0;
                return;
            }
            waypointIndex = (waypointIndex + 1) % waypoints.Count;
            return;
        }
        if (!entering && TickMoveMode(dt)) return; // 正常横扫时才计时换方式（冲刺、发晕、弱点流程期间不走 Move）

        Vector2 dir = to / dist;
        transform.position = (Vector3)(pos + dir * Mathf.Min(dist, speed * dt)) + new Vector3(0f, 0f, transform.position.z);

        // 朝向平滑转向移动方向（背后判定用 facingAngle）
        float want = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float turn = turnSpeed * (Enraged ? enrageSpeedMultiplier : 1f) * dt;
        facingAngle = Mathf.MoveTowardsAngle(facingAngle, want, turn);
        float wobble = Mathf.Sin(Time.time * (Enraged ? 22f : 12f)) * wobbleAngle;
        transform.rotation = Quaternion.Euler(0f, 0f, facingAngle + wobble);
    }

    // ===================== 冲刺撞墙 =====================

    /// <summary>调试面板（T19）：立即开始蓄力冲刺（正在冲刺 / 发晕时无效）。</summary>
    public void DebugDashNow()
    {
        if (dashState != DashState.None || entering || IsDead || WeakPointBusy) return; // 离场 / 弱点流程中不攒冲刺
        dashState = DashState.Windup;
        dashTimer = 0f;
    }

    /// <summary>冲刺状态机；返回 true 表示这一帧由冲刺接管移动（不走横扫）。</summary>
    bool UpdateDash(float dt)
    {
        if (!enableDash || entering) return false;
        switch (dashState)
        {
            case DashState.None:
                dashTimer += dt;
                bool byTime = enableTimedDash && dashInterval > 0f && dashTimer >= dashInterval;
                bool byHits = dashHitsToTrigger > 0 && HitsSinceDash >= dashHitsToTrigger;
                if (byTime || byHits)
                {
                    dashState = DashState.Windup;
                    dashTimer = 0f;
                    HitsSinceDash = 0;
                }
                return false;

            case DashState.Windup:
            {
                dashTimer += dt;
                // 转向目标（诱饵 > 玩家），原地抖动
                Transform target = TargetService.GetAimTarget(transform.position);
                Vector2 to = target != null ? (Vector2)(target.position - transform.position) : Facing;
                if (to.sqrMagnitude > 1e-6f) dashDir = to.normalized;
                float want = Mathf.Atan2(dashDir.y, dashDir.x) * Mathf.Rad2Deg;
                facingAngle = Mathf.MoveTowardsAngle(facingAngle, want, turnSpeed * 3f * dt);
                transform.rotation = Quaternion.Euler(0f, 0f, facingAngle + UnityEngine.Random.Range(-1f, 1f) * windupWobbleAngle);
                if (dashTimer >= Mathf.Max(0f, dashWindup))
                {
                    dashState = DashState.Dashing;
                    dashTimer = 0f;
                    float r = facingAngle * Mathf.Deg2Rad;
                    dashDir = new Vector2(Mathf.Cos(r), Mathf.Sin(r)); // 按最终朝向冲，背后始终在冲刺方向的反面
                }
                return true;
            }

            case DashState.Dashing:
            {
                dashTimer += dt;
                Vector2 pos = (Vector2)transform.position + dashDir * dashSpeed * dt;
                Rect wall = summonArea.width > 0f && summonArea.height > 0f ? summonArea : sweepArea;
                float m = Mathf.Clamp(dashWallMargin, 0f, Mathf.Min(wall.width, wall.height) * 0.25f);
                wall = Rect.MinMaxRect(wall.xMin + m, wall.yMin + m, wall.xMax - m, wall.yMax - m);
                bool hitWall = pos.x <= wall.xMin || pos.x >= wall.xMax || pos.y <= wall.yMin || pos.y >= wall.yMax;
                pos.x = Mathf.Clamp(pos.x, wall.xMin, wall.xMax);
                pos.y = Mathf.Clamp(pos.y, wall.yMin, wall.yMax);
                transform.position = new Vector3(pos.x, pos.y, transform.position.z);
                transform.rotation = Quaternion.Euler(0f, 0f, facingAngle);
                if (hitWall)
                {
                    dashState = DashState.Stunned;
                    dashTimer = 0f;
                    SpawnSmokeBurst(smoke, transform.position, 3, 0.5f);
                    RequestWeakPointExpose(BossExposeReason.WallStun);
                }
                else if (dashTimer >= dashMaxDuration)
                {
                    EndDash();
                }
                return true;
            }

            case DashState.Stunned:
            {
                dashTimer += dt;
                // 发晕：原地晃脑袋，朝向不变（背面照样能打）
                transform.rotation = Quaternion.Euler(0f, 0f, facingAngle + Mathf.Sin(Time.time * 18f) * 12f);
                if (dashTimer >= Mathf.Max(0f, stunDuration)) EndDash();
                return true;
            }
        }
        return false;
    }

    /// <summary>冲刺结束：回到最近的路点继续横扫。</summary>
    // ===================== 弱点流程（T2） =====================

    public override bool CanLeavePage { get { return !IsDead && !entering; } }

    public override WeakPointLook WeakPointLookFor(BossExposeReason reason) { return WeakPointLook.EraserCore; }

    /// <summary>离场前结束冲刺 / 发晕（回场后从横扫继续，冲刺重新计时）。</summary>
    public override void OnLeavingPage()
    {
        if (dashState != DashState.None) EndDash();
        dashTimer = 0f;
        HitsSinceDash = 0; // 回场后重新攒攻击次数，避免一落地就冲刺
    }

    /// <summary>距上次冲刺受到的攻击次数（T22；调试面板显示）。</summary>
    public int HitsSinceDash { get; private set; }

    /// <summary>受到一次攻击（背面命中或正面挡下）：只在正常横扫时计数。</summary>
    void CountDashHit()
    {
        if (!enableDash || entering || IsDead || IsAway || WeakPointBusy || dashState != DashState.None) return; // 离场预警（还能挨打）期间不计数
        HitsSinceDash++;
    }

    void EndDash()
    {
        dashState = DashState.None;
        dashTimer = 0f;
        HitsSinceDash = 0;
        if (MoveMode == (int)MoveStyle.ChaseRow) BuildWaypoints(); // 追行：重新挑行
        SnapToNearestWaypoint();
    }

    // ===================== 擦除 =====================

    /// <summary>与 EnemyEraser 相同的方式整笔擦掉碰到的墨线（墨线系统关闭时什么都不做）。</summary>
    void EraseInk()
    {
        InkSystem ink = InkSystem.Instance;
        if (ink == null || !ink.inkEnabled) return;

        Vector2 pos = transform.position;
        float r2 = inkEraseRadius * inkEraseRadius;
        Transform root = ink.transform;
        for (int c = root.childCount - 1; c >= 0; c--)
        {
            InkStroke s = root.GetChild(c).GetComponent<InkStroke>();
            if (s == null || !s.IsSolid) continue;
            List<Vector2> pts = s.Points;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                float t;
                Vector2 p = InkGeometry.ClosestPointOnSegment(pos, pts[i], pts[i + 1], out t);
                if ((p - pos).sqrMagnitude <= r2)
                {
                    InkEraseFx.Spawn(new List<Vector2>(pts), s.GetComponent<LineRenderer>(), eraseFxColor, eraseFxDuration);
                    Destroy(s.gameObject);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// 擦掉前半边扫过的子弹。正在飞向 Boss 的已激活子弹不擦，让它们撞上来走"正面弹开/背后受伤"的判定；
    /// 后半边的子弹也不擦，否则背后命中永远打不到。
    /// </summary>
    void EraseBullets()
    {
        Vector2 pos = transform.position;
        Vector2 facing = Facing;
        int n = Physics2D.OverlapCircle(pos, bulletEraseRadius, bulletFilter, overlapBuffer);
        for (int i = 0; i < n; i++)
        {
            Collider2D col = overlapBuffer[i];
            overlapBuffer[i] = null;
            if (col == null) continue;
            BasicBullet b = col.GetComponentInParent<BasicBullet>();
            if (b == null || !b.isActiveAndEnabled) continue;
            Vector2 rel = (Vector2)b.transform.position - pos;
            if (Vector2.Dot(rel, facing) < 0f) continue; // 后半边：留给背后命中
            if (b.CompareTag("Bullet"))
            {
                Rigidbody2D rb = col.attachedRigidbody;
                Vector2 v = rb != null ? rb.linearVelocity : Vector2.zero;
                if (Vector2.Dot(v, -rel) > 0f) continue; // 正在飞向 Boss：让它撞上来被弹开
            }
            b.Die();
        }
    }

    // ===================== 受伤 =====================

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (IsDead || !collision.CompareTag("Bullet")) return;

        Rigidbody2D rb = collision.attachedRigidbody;
        Vector2 v = rb != null ? rb.linearVelocity : Vector2.zero;
        Vector2 bulletPos = collision.transform.position;
        if (v.sqrMagnitude < 1e-6f) v = (Vector2)transform.position - bulletPos; // 没有速度时用位置关系近似来向

        if (IsBackHit(v))
            BossDamage.HitByBullet(this, collision); // 统一结算（本体倍率、统计事件），AcceptBodyHit 会再按来向确认
        else
            Block(collision, bulletPos, v);
    }

    /// <summary>来向（子弹速度方向）与朝向的夹角不超过 backHalfAngle → 从背后打中。</summary>
    public bool IsBackHit(Vector2 incomingDirection)
    {
        if (incomingDirection.sqrMagnitude < 1e-8f) return false;
        return Vector2.Angle(incomingDirection, Facing) <= backHalfAngle;
    }

    /// <summary>带来向的伤害（子弹、激光、冲撞）只吃背面；来向未知（画圈等）全部接受。正面挡下时闪一下挡板。</summary>
    protected override bool AcceptBodyHit(ref BossHitInfo hit)
    {
        if (hit.direction.sqrMagnitude < 1e-8f || IsBackHit(hit.direction)) return true;
        flashTimer = flashTime;
        flashColor = blockFlashColor;
        blockTimer = flashTime * 2f;
        CountDashHit(); // T22：正面挡下也算一次攻击
        return false;
    }

    protected override void OnBodyDamaged(int applied, BossHitInfo hit)
    {
        flashTimer = flashTime;
        flashColor = hitFlashColor;
        CountDashHit(); // T22：受到足够攻击后冲刺撞墙
        if (gameController == null) gameController = TargetService.GameController;
        if (gameController != null && moneyPerHit > 0) gameController.AddMoney(moneyPerHit);

        if (!Enraged && BodyHealth > 0 && HealthRatio < enrageThreshold)
            Enraged = true;

        // 被反弹的子弹从背后命中：累计够次数请求露出弱点
        if (hit.source == BossDamageSource.Bullet && hit.reflected && BodyHealth > 0)
        {
            ReflectedBackHits++;
            backHitsSinceExpose++;
            if (reflectedBackHitsToExpose > 0 && backHitsSinceExpose >= reflectedBackHitsToExpose)
            {
                backHitsSinceExpose = 0;
                RequestWeakPointExpose(BossExposeReason.BackHits);
            }
        }
    }

    /// <summary>正面命中：不扣血，生成一个弹飞的子弹残影并让正面挡板闪一下。子弹本身会在碰到 Enemy 时自行消失。</summary>
    void Block(Collider2D collision, Vector2 bulletPos, Vector2 v)
    {
        CountDashHit(); // T22：正面挡下也算一次攻击
        flashTimer = flashTime;
        flashColor = blockFlashColor;
        blockTimer = flashTime * 2f;

        Vector2 normal = bulletPos - (Vector2)transform.position;
        if (normal.sqrMagnitude < 1e-6f) normal = Facing;
        Vector2 outDir = Vector2.Reflect(v.normalized, normal.normalized);
        if (Vector2.Dot(outDir, normal) < 0f) outDir = normal.normalized;
        SpriteRenderer bulletSprite = collision.GetComponentInChildren<SpriteRenderer>();
        BossBounceFx.Spawn(bulletSprite, bulletPos, outDir * bounceGhostSpeed, bounceGhostTime, blockFlashColor);
    }

    protected override void Die()
    {
        if (IsDead) return;
        IsDead = true;

        Vector3 p = transform.position;
        if (smoke != null)
        {
            ObjectPool.Spawn(smoke, p, Quaternion.identity);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.4f;
                ObjectPool.Spawn(smoke, p + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.6f, Quaternion.identity);
            }
        }
        if (gameController == null) gameController = TargetService.GameController;
        if (gameController != null && moneyOnDefeat > 0) gameController.AddMoney(moneyOnDefeat);
        if (TargetService.Player != null)
            CombatEvents.RaiseEnemyKilled(p, gameObject); // 局内成长：掉铅笔屑（Boss 不是 BasicEnemy，按 0 金币算基础经验）

        RaiseDefeated();
        Destroy(gameObject);
    }

    public override int Damage()
    {
        return contactDamage;
    }

    // ===================== 召唤 =====================

    void UpdateSummons(float dt)
    {
        if (summonPrefab == null || summonInterval <= 0f || entering) return;
        summonTimer += dt;
        if (summonTimer < summonInterval) return;
        summonTimer = 0f;

        summons.RemoveAll(s => s == null);
        int n = Mathf.Min(Mathf.Max(0, summonCount), Mathf.Max(0, maxSummonsAlive - summons.Count));
        Vector2 pos = transform.position;
        float baseAngle = UnityEngine.Random.value * Mathf.PI * 2f;
        for (int i = 0; i < n; i++)
        {
            float a = baseAngle + i * Mathf.PI * 2f / Mathf.Max(1, n);
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 spawn = pos + dir * summonSpawnRadius;
            Vector2 end = pos + dir * summonEndRadius;
            end.x = Mathf.Clamp(end.x, summonArea.xMin, summonArea.xMax);
            end.y = Mathf.Clamp(end.y, summonArea.yMin, summonArea.yMax);

            GameObject go = EnemyDropIn.Spawn(summonPrefab, spawn, end); // 降落入场（关掉降落时按原来的方式从 spawn 飞到 end）
            if (go != null) summons.Add(go);
        }
    }

    // ===================== 弱点/挡板弧线 =====================

    void CreateMarkers()
    {
        markerMaterial = new Material(Shader.Find("Sprites/Default"));
        backMarker = CreateArc("BackMarker");
        frontMarker = CreateArc("FrontMarker");
    }

    LineRenderer CreateArc(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = MarkerSegments + 1;
        lr.material = markerMaterial;
        lr.numCapVertices = 2;
        lr.widthMultiplier = markerWidth;
        if (sr != null)
        {
            lr.sortingLayerID = sr.sortingLayerID;
            lr.sortingOrder = sr.sortingOrder + 1;
        }
        return lr;
    }

    void UpdateMarkers()
    {
        if (backMarker == null) return;
        Vector2 c = transform.position;
        float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 6f);

        Color bc = backMarkerColor;
        bc.a *= pulse;
        SetArc(backMarker, c, facingAngle + 180f, backHalfAngle, markerRadius, bc, markerWidth);

        // 正面挡板：平时很淡，弹开子弹时亮起变粗
        float k = flashTime > 0f ? Mathf.Clamp01(blockTimer / (flashTime * 2f)) : 0f;
        Color fc = frontMarkerColor;
        fc.a *= Mathf.Lerp(0.15f, 1f, k);
        SetArc(frontMarker, c, facingAngle, 180f - backHalfAngle, markerRadius * (1f + 0.12f * k), fc, markerWidth * (1f + k));
    }

    static void SetArc(LineRenderer lr, Vector2 center, float midDeg, float halfDeg, float radius, Color color, float width)
    {
        lr.startColor = color;
        lr.endColor = color;
        lr.widthMultiplier = width;
        for (int i = 0; i <= MarkerSegments; i++)
        {
            float a = (midDeg - halfDeg + 2f * halfDeg * i / MarkerSegments) * Mathf.Deg2Rad;
            lr.SetPosition(i, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
    }

    // 橡皮怪预制体的动画事件（蓄力开火）在 Boss 上不会被触发；留空接收者以防报 "no receiver"
    public void ShootPrism() { }
    public void CanShoot() { }
    public void ShootBall() { }

    void OnDestroy()
    {
        if (markerMaterial != null) Destroy(markerMaterial);
    }
}
