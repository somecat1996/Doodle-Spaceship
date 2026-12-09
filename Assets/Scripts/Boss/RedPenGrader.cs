using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第 4 页 Boss（方案 A，默认不启用，见 Page4Options / PageDirector.useRedPenBoss）：红笔阅卷老师 "RED PEN TEACHER"。
/// BossRegistry id "RedPenGrader"。一支斜放的大红笔（笔尖朝左下，笔帽套在笔尾），在纸面上方左右移动。
///
///  伤害模型见 PageBoss：本体 × bodyDamageMultiplier；部位（两个笔帽卡扣 + 笔夹）正常伤害。
///  第一阶段：
///   - 画叉（RedPenCross）：玩家附近两笔，虚线预警 → 红墨痕；碰到墨线会反射，反射回去打中笔杆 → 露出弱点。
///   - 画勾：整条勾的轨迹先显示虚线，然后笔尖沿着它冲过去，路上撒出 checkDots 颗红墨点。
///   - 红墨点：笔尖抖动 + 瞄准线预警，然后朝玩家射 dotCount 颗慢速直线弹（可反弹）。
///   - 打掉任何一个部位 → 露出一次弱点（红笔芯尖）。
///  第二阶段（两个卡扣都断）：笔帽飞掉变成在场上弹跳的 RedPenCap；画叉更频繁；新增零分圈（RedPenZero）；召唤 Dog。
///   - 倒戈的敌人撞到红笔累计 allyRamsToExpose 次 → 露出一次弱点。
///  画叉 / 画勾 / 零分圈同一时间只有一个；弱点流程开始时全部取消。
/// 所有对象都是代码创建的，不改场景和预制体。
/// </summary>
public class RedPenGrader : PageBoss
{
    [Header("基础")]
    public string displayName = "RED PEN TEACHER";
    [Tooltip("本体生命")] public int bodyHealth = 50;
    [Tooltip("每个笔帽卡扣的生命（两个都断 → 第二阶段）")] public int latchHealth = 10;
    [Tooltip("笔夹的生命")] public int clipHealth = 6;
    [Tooltip("碰到红笔 / 部位 / 笔帽受到的伤害")] public int contactDamage = 1;
    [Tooltip("红墨痕（叉、零分圈）的伤害")] public int inkDamage = 1;
    public int moneyPerHit = 1;
    public int moneyPerPart = 3;
    public int moneyPerCap = 8;
    public int moneyOnDefeat = 50;

    [Header("本体")]
    [Tooltip("红笔长度（世界单位）")] public float bodyLength = 6f;
    [Tooltip("斜放角度（度）：笔尖朝左下")] public float tiltAngle = 35f;
    [Tooltip("所在高度：活动范围从下(0)到上(1)的比例")] public float bodyHeight = 0.8f;
    public float moveSpeed = 1.1f;
    public float edgeMargin = 0.3f;
    public float entryDuration = 1.6f;
    [Tooltip("部位被打掉后掉落的时间")] public float partFallTime = 0.7f;
    public Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    public Color bodyHitFlashColor = new Color(1f, 0.6f, 0.6f, 1f);
    public float flashTime = 0.15f;

    [Header("移动方式（T38，轮换节奏见 moveVariety）")]
    [Tooltip("弧线：左右移动时走一条往下弯的弧（中间最低，两端回到原来的高度）")]
    public bool arcEnabled = true;
    [Tooltip("弧线被抽到的权重")]
    public float arcWeight = 1f;
    [Tooltip("弧线中间比平时低多少（世界单位）")]
    public float arcDepth = 1.2f;
    [Tooltip("停顿换位：移到一个随机的横向位置，停一下，再换下一个")]
    public bool hopEnabled = true;
    [Tooltip("停顿换位被抽到的权重")]
    public float hopWeight = 1f;
    [Tooltip("换位时的速度倍数（相对 moveSpeed）")]
    public float hopSpeedMultiplier = 1.8f;
    [Tooltip("每次换位后停多久（秒）")]
    public float hopPause = 1.2f;
    [Tooltip("新位置离当前位置至少多远")]
    public float hopMinDistance = 3f;

    [Header("红墨痕外观")]
    public Color inkColor = new Color(0.86f, 0.12f, 0.15f, 1f);
    [Tooltip("虚线预警的粗细")] public float dashWidth = 0.07f;

    [Header("画叉")]
    public float crossInterval = 7f;
    public float firstCrossDelay = 3f;
    public float crossWarning = 1f;
    public float crossDuration = 0.8f;
    [Tooltip("叉的半边长（每一笔长度 = 2 倍）")] public float crossHalfSize = 2f;
    public float crossWidth = 0.26f;
    [Tooltip("叉心离玩家的随机偏移")] public float crossScatter = 0.5f;
    [Tooltip("碰到墨线最多反射几次；0 = 不反射")] public int crossMaxInkBounces = 2;
    [Tooltip("被墨线反射后还能飞多远（够得着上方的红笔）")] public float crossReflectLength = 14f;
    [Tooltip("反射的墨痕打中本体的原始伤害（再乘本体倍率）")] public int crossBodyDamage = 5;
    [Tooltip("反射的墨痕打中部位的伤害")] public int crossPartDamage = 3;

    [Header("画勾")]
    public float checkInterval = 11f;
    public float firstCheckDelay = 7f;
    public float checkWarning = 0.8f;
    public float checkSpeed = 10f;
    public float checkReturnSpeed = 6f;
    public int checkDots = 5;

    [Header("红墨点")]
    public float dotInterval = 3f;
    public int dotCount = 3;
    public float dotSpread = 18f;
    public float dotSpeedMult = 0.6f;
    public float dotWarning = 0.4f;
    [Tooltip("借用哪个敌人预制体的子弹")] public string bulletSourcePrefabName = "BallShooter";

    [Header("第二阶段")]
    [Tooltip("笔帽飞掉的过场时间（秒），期间不攻击")] public float phaseTwoDuration = 1f;
    [Tooltip("画叉频率倍数")] public float crossRateMult = 1.5f;
    public float zeroInterval = 9f;
    public float firstZeroDelay = 3f;
    public float zeroWarning = 1.2f;
    [Tooltip("实线收缩的时间（秒）")] public float zeroDuration = 1.6f;
    public float zeroRadius = 2.2f;
    [Tooltip("实线收缩到的半径（等于 zeroRadius = 不收缩）")] public float zeroEndRadius = 0.5f;
    [Tooltip("缺口宽度（世界单位）")] public float zeroGap = 1.5f;
    public float zeroWidth = 0.16f;
    [Tooltip("判定时在线宽之外再加的余量（约等于飞船半径）")] public float zeroHitMargin = 0.12f;
    [Tooltip("倒戈敌人撞红笔多少次露出弱点；0 = 不按次数")] public int allyRamsToExpose = 3;
    [Tooltip("同一个倒戈敌人两次撞击至少隔多久才再算一次（秒）：一次冲刺同时扫到笔杆和部位只算一次")] public float ramCountGap = 0.5f;
    public float summonInterval = 8f;
    public float firstSummonDelay = 2f;
    public int summonCount = 2;
    public int maxSummonsAlive = 3;
    public string summonPrefabName = "Dog";

    [Header("笔帽")]
    public float capLifetime = 10f;
    public int capHealth = 4;
    public float capSpeed = 5f;
    public float capLength = 1.6f;
    public float capRadius = 0.45f;

    // ---------------- 状态 ----------------

    public bool PhaseTwo { get; private set; }
    public IList<RedPenPart> Parts { get { return parts; } }
    public RedPenCross Cross { get { return cross; } }
    public RedPenZero Zero { get { return zero; } }
    /// <summary>飞出去的笔帽（没有 / 已消失时 null）。</summary>
    public RedPenCap CapOnField { get; private set; }
    /// <summary>离下一次露出已经累计的倒戈冲撞次数。</summary>
    public int AllyRams { get; private set; }
    /// <summary>正在画勾（预警 / 冲 / 飘回）。</summary>
    public bool Checking { get { return check != CheckState.None; } }

    public override string DisplayName { get { return displayName; } }
    public override int Damage() { return contactDamage; }

    public Vector2 TipPosition { get { return transform.TransformPoint(new Vector3(-bodyLength * 0.5f, 0f, 0f)); } }

    enum CheckState { None, Warning, Dash, Return }

    Rect area;
    Vector2 entryPosition;
    float restY;
    GameObject bulletPrefab, smoke, summonPrefab;
    readonly List<RedPenPart> parts = new List<RedPenPart>();
    readonly List<GameObject> summons = new List<GameObject>();
    bool entering = true;
    float entryTimer;
    float moveDir = -1f;
    float crossTimer, checkTimer, dotTimer, zeroTimer, summonTimer;
    float transition;       // >0：第二阶段过场剩余时间
    bool zeroShown;
    CheckState check;
    float checkClock, checkDist, checkTotal, checkLead;
    int checkDotsLeft;
    readonly List<Vector2> checkPath = new List<Vector2>();
    float flashTimer;
    float shakeTimer;
    BasicEnemy lastRammer;
    float lastRamAt = -99f;

    RedPenCross cross;
    RedPenZero zero;
    Transform marksRoot;    // 世界坐标的线（不跟着红笔转）
    LineRenderer checkLine;
    LineRenderer questionBox;
    ShotTelegraph dotWarn;
    float[] dotAngles;
    SpriteRenderer bodySr, capSr;
    readonly Transform[] eyes = new Transform[2];
    readonly Transform[] pupils = new Transform[2];
    Material lineMaterial, dashMaterial;
    int layerId;

    // ===================== 生成 =====================

    public static PageBoss Spawn(BossSpawnContext ctx)
    {
        GameObject go = new GameObject("RedPenGrader");
        go.tag = "Enemy";
        go.SetActive(false); // 先配置好再激活
        RedPenGrader p = go.AddComponent<RedPenGrader>();
        p.area = ctx.area;
        p.restY = Mathf.Lerp(ctx.area.yMin, ctx.area.yMax, p.bodyHeight);
        p.entryPosition = new Vector2(ctx.area.center.x, Mathf.Max(ctx.entryY + 1.5f, p.restY + 1f));
        go.transform.position = p.entryPosition;

        GameObject shooter = ctx.FindEnemyPrefab(p.bulletSourcePrefabName);
        BasicShooter bs = shooter != null ? shooter.GetComponent<BasicShooter>() : null;
        p.bulletPrefab = bs != null ? bs.bullet : null;
        if (p.bulletPrefab == null) Debug.LogWarning("[RedPenGrader] No bullet found on '" + p.bulletSourcePrefabName + "', no ink dots.");
        BasicEnemy be = shooter != null ? shooter.GetComponent<BasicEnemy>() : null;
        p.smoke = be != null ? be.smoke : null;
        p.summonPrefab = ctx.FindEnemyPrefab(p.summonPrefabName);

        go.SetActive(true);
        return p;
    }

    void Awake()
    {
        layerId = SortingLayer.NameToID("Gameobject");
        if (!SortingLayer.IsValid(layerId)) layerId = 0;
        if (area.width <= 0f)
        {
            // 没走 Spawn（手动挂到场景里）：就地出现
            area = Rect.MinMaxRect(-8f, -4f, 8f, 4f);
            entryPosition = transform.position;
            restY = transform.position.y;
        }
        InitBodyHealth(bodyHealth);
        transform.rotation = Quaternion.Euler(0f, 0f, tiltAngle);

        Rigidbody2D rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;
        rb.gravityScale = 0f;
        lineMaterial = new Material(Shader.Find("Sprites/Default"));
        dashMaterial = new Material(lineMaterial);
        dashMaterial.mainTexture = RedPenDoodle.DashTexture();

        marksRoot = new GameObject("RedPenMarks").transform;
        cross = new RedPenCross(this, marksRoot, lineMaterial, dashMaterial, layerId);
        zero = new RedPenZero(this, marksRoot, lineMaterial, dashMaterial, layerId);
        checkLine = RedPenDoodle.NewLine(marksRoot, "CheckDash", dashMaterial, layerId, 20, 0.35f);
        questionBox = RedPenDoodle.NewLine(marksRoot, "QuestionBox", lineMaterial, layerId, 1);

        BuildBody();
        BuildParts();
        dotWarn = ShotTelegraph.Create(transform, lineMaterial, layerId, 21, 0.25f, Mathf.Max(1, dotCount));
        dotWarn.SetStyle(inkColor, 3f);

        BoxCollider2D c = gameObject.AddComponent<BoxCollider2D>();
        c.isTrigger = true;
        c.size = new Vector2(bodyLength, Thickness * 0.85f);

        crossTimer = crossInterval - firstCrossDelay;
        checkTimer = checkInterval - firstCheckDelay;
    }

    float Thickness { get { return bodyLength * PencilDoodle.PencilAspect; } }

    SpriteRenderer NewSprite(string n, Transform parent, Sprite s, int order)
    {
        GameObject go = new GameObject(n);
        go.transform.SetParent(parent, false);
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = s;
        r.sortingLayerID = layerId;
        r.sortingOrder = order;
        return r;
    }

    void BuildBody()
    {
        bodySr = NewSprite("Pen", transform, RedPenDoodle.Pen(), 3);
        bodySr.transform.localScale = new Vector3(bodyLength, bodyLength, 1f);
        capSr = NewSprite("Cap", transform, RedPenDoodle.Cap(), 4);
        capSr.transform.localScale = new Vector3(capLength, Thickness * 1.15f / RedPenDoodle.CapAspect, 1f);
        capSr.transform.localPosition = new Vector3(bodyLength * 0.5f - capLength * 0.4f, 0f, 0f);

        // 瞪大的眼睛 + 压下来的眉毛
        float es = Thickness * 0.72f;
        Color dark = new Color(0.05f, 0.05f, 0.08f, 1f);
        for (int i = 0; i < 2; i++)
        {
            float ex = -bodyLength * 0.12f + i * es * 1.15f;
            SpriteRenderer e = NewSprite("Eye" + i, transform, BossDoodle.EyeWhite(), 5);
            e.transform.localPosition = new Vector3(ex, 0f, 0f);
            e.transform.localScale = new Vector3(es, es, 1f);
            eyes[i] = e.transform;
            SpriteRenderer p = NewSprite("Pupil", e.transform, BossDoodle.Dot(), 6);
            p.transform.localScale = new Vector3(0.4f, 0.4f, 1f);
            p.color = dark;
            pupils[i] = p.transform;

            LineRenderer b = RedPenDoodle.NewLine(transform, "Brow" + i, lineMaterial, layerId, 7);
            b.useWorldSpace = false;
            b.enabled = true;
            b.widthMultiplier = 0.06f;
            b.startColor = b.endColor = dark;
            float inner = i == 0 ? 1f : -1f;
            b.positionCount = 2;
            b.SetPosition(0, new Vector3(ex - inner * es * 0.45f, es * 0.72f, 0f));
            b.SetPosition(1, new Vector3(ex + inner * es * 0.45f, es * 0.45f, 0f));
        }
    }

    void BuildParts()
    {
        float capFront = bodyLength * 0.5f - capLength * 0.9f;
        AddPart("LatchTop", true, latchHealth, new Vector2(capFront, Thickness * 0.75f), 0.55f);
        AddPart("LatchBottom", true, latchHealth, new Vector2(capFront, -Thickness * 0.75f), 0.55f);
        AddPart("Clip", false, clipHealth, new Vector2(bodyLength * 0.5f - 0.35f, Thickness * 0.64f), 1f);
    }

    void AddPart(string n, bool latch, int hp, Vector2 pos, float size)
    {
        GameObject go = new GameObject(n);
        go.transform.SetParent(transform, false);
        RedPenPart p = go.AddComponent<RedPenPart>();
        p.Setup(this, latch, hp, pos, size, 0.3f, layerId, 6);
        parts.Add(p);
    }

    // ===================== 每帧 =====================

    void Update()
    {
        if (IsDead) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // 暂停 / 选卡
        if (flashTimer > 0f) flashTimer -= dt;
        if (shakeTimer > 0f) shakeTimer -= dt;
        if (WeakPointBusy)
        {
            // 弱点流程期间攻击、移动、召唤全部暂停。T33：被自己的墨痕打中晕住时，已经开始的叉 / 零分圈照常播完（不开始新的）
            if (SelfHitStunned)
            {
                cross.Tick(dt);
                if (!IsDead) zero.Tick(dt);
            }
            return;
        }

        if (entering)
        {
            entryTimer += dt;
            float k = Mathf.Clamp01(entryTimer / Mathf.Max(0.01f, entryDuration));
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            SetPosition(Vector2.Lerp(entryPosition, new Vector2(entryPosition.x, restY), e));
            if (k >= 1f) entering = false;
            return;
        }
        if (transition > 0f)
        {
            transition -= dt;
            return;
        }

        cross.Tick(dt);
        if (WeakPointBusy || IsDead || transition > 0f) return; // 反射的墨痕刚打中自己
        zero.Tick(dt);
        if (check != CheckState.None) UpdateCheck(dt);
        else if (!cross.Busy && !zero.Busy) Move(dt);
        UpdateAttacks(dt);
        if (PhaseTwo) UpdateSummon(dt);
    }

    void SetPosition(Vector2 p) { transform.position = new Vector3(p.x, p.y, 0f); }

    float ClampX(float x)
    {
        float half = bodyLength * 0.5f * Mathf.Cos(tiltAngle * Mathf.Deg2Rad) + edgeMargin;
        float lo = area.xMin + half, hi = area.xMax - half;
        return lo < hi ? Mathf.Clamp(x, lo, hi) : area.center.x;
    }

    /// <summary>移动方式（T38）：0 = 左右往返（原来的），1 = 弧线，2 = 停顿换位。</summary>
    public enum MoveStyle { Patrol, Arc, Hop }

    readonly float[] moveWeights = new float[3];
    protected override float[] MoveModeWeights
    {
        get
        {
            moveWeights[0] = 1f;
            moveWeights[1] = arcEnabled ? arcWeight : 0f;
            moveWeights[2] = hopEnabled ? hopWeight : 0f;
            return moveWeights;
        }
    }
    public override string MoveModeName { get { return ((MoveStyle)MoveMode).ToString(); } }

    float hopTargetX;
    float hopTimer;
    bool hopMoving;

    protected override void OnMoveModeChanged()
    {
        hopMoving = false;
        hopTimer = 0f;
    }

    /// <summary>平时的高度：弧线方式按横向位置往下弯（中间最低 restY − arcDepth），其他方式 restY。</summary>
    float PatrolY(float x)
    {
        if (MoveMode != (int)MoveStyle.Arc) return restY;
        float lo = ClampX(float.NegativeInfinity), hi = ClampX(float.PositiveInfinity);
        if (hi - lo < 1e-3f) return restY;
        float u = Mathf.Clamp01((x - lo) / (hi - lo));
        return restY - Mathf.Max(0f, arcDepth) * Mathf.Sin(u * Mathf.PI);
    }

    void Move(float dt)
    {
        TickMoveMode(dt); // 只在正常移动时计时（入场、弱点流程、叉 / 零分圈 / 画勾期间不走这里）
        Vector2 p = transform.position;
        if (MoveMode == (int)MoveStyle.Hop)
        {
            if (!hopMoving)
            {
                hopTimer -= dt;
                if (hopTimer <= 0f)
                {
                    float lo = ClampX(float.NegativeInfinity), hi = ClampX(float.PositiveInfinity);
                    hopTargetX = Random.Range(lo, hi);
                    for (int i = 0; i < 6 && Mathf.Abs(hopTargetX - p.x) < hopMinDistance; i++) hopTargetX = Random.Range(lo, hi);
                    hopMoving = true;
                }
            }
            else
            {
                p.x = Mathf.MoveTowards(p.x, ClampX(hopTargetX), moveSpeed * Mathf.Max(0.1f, hopSpeedMultiplier) * dt);
                if (Mathf.Abs(p.x - ClampX(hopTargetX)) < 1e-3f) { hopMoving = false; hopTimer = Mathf.Max(0f, hopPause); }
            }
            moveDir = hopTargetX >= p.x ? 1f : -1f; // 切回往返时沿原来的方向走
        }
        else
        {
            float want = p.x + moveDir * moveSpeed * dt;
            float cx = ClampX(want);
            if (Mathf.Abs(cx - want) > 1e-4f) moveDir = cx < want ? -1f : 1f;
            p.x = Mathf.MoveTowards(p.x, cx, moveSpeed * dt);
        }
        p.y = Mathf.MoveTowards(p.y, PatrolY(p.x), moveSpeed * 2f * dt);
        SetPosition(p);
    }

    bool MajorBusy { get { return cross.Busy || zero.Busy || check != CheckState.None; } }

    Vector2 TargetPoint(Vector2 from)
    {
        Transform t = TargetService.GetAimTarget(from);
        return t != null ? (Vector2)t.position : area.center;
    }

    float CrossInterval { get { return crossInterval / (PhaseTwo ? Mathf.Max(0.1f, crossRateMult) : 1f); } }

    void UpdateAttacks(float dt)
    {
        crossTimer += dt;
        checkTimer += dt;
        if (PhaseTwo)
        {
            zeroTimer += dt;
            if (zeroInterval > 0f && zeroTimer >= zeroInterval && !MajorBusy) BeginZero();
        }
        if (checkInterval > 0f && checkTimer >= checkInterval && !MajorBusy) BeginCheck();
        if (crossInterval > 0f && crossTimer >= CrossInterval && !MajorBusy) BeginCross();
        if (check == CheckState.None) UpdateDots(dt);
    }

    void BeginCross()
    {
        crossTimer = 0f;
        Vector2 c = TargetPoint(TipPosition) + Random.insideUnitCircle * crossScatter;
        cross.Begin(c, crossHalfSize, Random.Range(-12f, 12f));
        Sfx.Play(Sfx.TeacherWarn, c, 0.7f);
    }

    void BeginZero()
    {
        zeroTimer = 0f;
        Transform player = TargetService.PlayerTransform;
        zero.Begin(player != null ? (Vector2)player.position : area.center); // 只追玩家：零分是打给玩家的
        Sfx.Play(Sfx.TeacherWarn);
        if (!zeroShown)
        {
            zeroShown = true;
            Banner("boss.redpen.zero", 1.6f);
        }
    }

    void Banner(string key, float duration)
    {
        PageDirector d = PageDirector.Instance;
        if (d != null) d.ShowBossBanner(Loc.Get(key), duration, inkColor);
    }

    // ---------------- 红墨点 ----------------

    void UpdateDots(float dt)
    {
        if (bulletPrefab == null || dotInterval <= 0f) return;
        dotTimer += dt;
        float warn = Mathf.Clamp(dotWarning, 0f, dotInterval * 0.8f);
        if (dotTimer < dotInterval - warn) return;
        Vector2 from = TipPosition;
        Vector2 dir = TargetPoint(from) - from;
        int n = Mathf.Max(1, dotCount);
        if (dotAngles == null || dotAngles.Length != n) dotAngles = new float[n];
        for (int i = 0; i < n; i++) dotAngles[i] = dotSpread * (i - (n - 1) * 0.5f);
        if (dotTimer < dotInterval)
        {
            shakeTimer = Mathf.Max(shakeTimer, 0.05f); // 笔抖动
            dotWarn.Show(from, dir, (dotTimer - (dotInterval - warn)) / Mathf.Max(0.01f, warn), dotAngles);
            return;
        }
        dotTimer = 0f;
        dotWarn.Hide();
        for (int i = 0; i < n; i++) ShootDot(from, Quaternion.Euler(0f, 0f, dotAngles[i]) * dir);
    }

    /// <summary>射一颗红墨点（普通圆弹染红、减速、直线）。没被反弹前穿过红笔自己（Shooter）。</summary>
    void ShootDot(Vector2 from, Vector2 dir)
    {
        if (bulletPrefab == null) return;
        if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;
        GameObject go = ObjectPool.Spawn(bulletPrefab, from, Quaternion.identity);
        BasicBullet b = go != null ? go.GetComponent<BasicBullet>() : null;
        if (b == null) return;
        b.SetAlly(false, false);
        b.Shooter = gameObject;
        b.Tint(inkColor);
        b.LaunchStraight(dir, dotSpeedMult);
    }

    // ---------------- 画勾 ----------------

    void BeginCheck()
    {
        checkTimer = 0f;
        Vector2 tip = TipPosition;
        Vector2 low = TargetPoint(tip);
        low.x = Mathf.Clamp(low.x, area.xMin + 1.5f, area.xMax - 2.5f);
        low.y = Mathf.Clamp(low.y, area.yMin, area.yMax - 2.5f);
        checkPath.Clear();
        checkPath.Add(tip);
        checkPath.Add(low + new Vector2(-1.4f, 1.2f));
        checkPath.Add(low);
        checkPath.Add(low + new Vector2(2.4f, 2.6f));
        checkTotal = 0f;
        for (int i = 0; i < checkPath.Count - 1; i++) checkTotal += (checkPath[i + 1] - checkPath[i]).magnitude;
        checkLead = (checkPath[1] - checkPath[0]).magnitude;
        checkDotsLeft = Mathf.Max(0, checkDots);
        checkDist = 0f;
        checkClock = 0f;
        check = CheckState.Warning;
        dotTimer = 0f;
        dotWarn.Hide();
        Sfx.Play(Sfx.TeacherWarn, tip, 0.7f);
    }

    void UpdateCheck(float dt)
    {
        checkClock += dt;
        if (check == CheckState.Warning)
        {
            float k = Mathf.Clamp01(checkClock / Mathf.Max(0.01f, checkWarning));
            Color c = inkColor;
            c.a = Mathf.Lerp(0.3f, 0.8f, k);
            RedPenDoodle.SetLine(checkLine, checkPath, c, dashWidth);
            if (k >= 1f)
            {
                check = CheckState.Dash;
                Sfx.Play(Sfx.LoopClose, TipPosition, 0.8f);
            }
            return;
        }
        if (check == CheckState.Dash)
        {
            checkDist = Mathf.Min(checkTotal, checkDist + checkSpeed * dt);
            Vector2 offset = (Vector2)transform.position - TipPosition;
            SetPosition(PointAt(checkDist) + offset);
            // 墨点均匀撒在勾上（不含飞过去的那段）
            int total = Mathf.Max(1, checkDots);
            while (checkDotsLeft > 0 && checkDist >= checkLead + (checkTotal - checkLead) * (total - checkDotsLeft + 1f) / total - 1e-3f)
            {
                checkDotsLeft--;
                ShootDot(TipPosition, Random.insideUnitCircle.normalized + Vector2.down * 0.6f);
            }
            if (checkDist >= checkTotal)
            {
                check = CheckState.Return;
                checkLine.enabled = false;
            }
            return;
        }
        Vector2 p = transform.position;
        Vector2 home = new Vector2(ClampX(p.x), restY);
        p = Vector2.MoveTowards(p, home, checkReturnSpeed * dt);
        SetPosition(p);
        if ((p - home).sqrMagnitude < 1e-4f) check = CheckState.None;
    }

    Vector2 PointAt(float dist)
    {
        for (int i = 0; i < checkPath.Count - 1; i++)
        {
            float len = (checkPath[i + 1] - checkPath[i]).magnitude;
            if (dist <= len) return Vector2.Lerp(checkPath[i], checkPath[i + 1], len > 1e-5f ? dist / len : 1f);
            dist -= len;
        }
        return checkPath[checkPath.Count - 1];
    }

    // ---------------- 第二阶段 ----------------

    void EnterPhaseTwo()
    {
        if (PhaseTwo || IsDead) return;
        PhaseTwo = true;
        Enraged = true;
        CancelAttacks();
        transition = Mathf.Max(0.05f, phaseTwoDuration);
        shakeTimer = transition;
        zeroTimer = zeroInterval - Mathf.Max(0f, firstZeroDelay);
        summonTimer = summonInterval - Mathf.Max(0f, firstSummonDelay);
        Vector2 at = capSr.transform.position;
        capSr.enabled = false;
        Vector2 v = new Vector2(Random.value < 0.5f ? -1f : 1f, -0.8f).normalized * capSpeed;
        CapOnField = RedPenCap.Launch(this, at, tiltAngle, v, EnemyDropIn.PlayArea(), layerId);
        if (smoke != null) ObjectPool.Spawn(smoke, (Vector3)at, Quaternion.identity);
        Sfx.Play(Sfx.EraserLand, at);
        Banner("boss.redpen.cap_off", 1.6f);
    }

    void UpdateSummon(float dt)
    {
        summonTimer += dt;
        if (summonPrefab == null || summonInterval <= 0f || summonTimer < summonInterval) return;
        summonTimer = 0f;
        summons.RemoveAll(s => s == null);
        int n = Mathf.Min(Mathf.Max(0, summonCount), maxSummonsAlive - summons.Count);
        for (int i = 0; i < n; i++)
        {
            Vector2 end = new Vector2(transform.position.x + (i % 2 == 0 ? -2.5f : 2.5f), transform.position.y - 2.5f);
            end.x = Mathf.Clamp(end.x, area.xMin, area.xMax);
            end.y = Mathf.Clamp(end.y, area.yMin, area.yMax);
            GameObject go = EnemyDropIn.Spawn(summonPrefab, transform.position, end);
            if (go != null) summons.Add(go);
        }
    }

    public void OnCapGone(Vector3 pos, int coins)
    {
        if (smoke != null) ObjectPool.Spawn(smoke, pos, Quaternion.identity);
        if (coins <= 0) return;
        AddMoney(coins);
        Sfx.Play(Sfx.EnemyKill, pos);
    }

    /// <summary>倒戈敌人撞到红笔（本体或部位）：第二阶段累计 allyRamsToExpose 次露出弱点。弱点流程进行中不计。</summary>
    public void NotifyRam(BossHitInfo hit)
    {
        if (hit.source != BossDamageSource.Ram || !PhaseTwo || IsDead || BodyHealth <= 0 || WeakPointBusy || hit.instigator == null) return;
        BasicEnemy e = hit.instigator.GetComponent<BasicEnemy>();
        if (e == null || !e.IsAlly) return;
        // 一次冲刺会同时碰到笔杆和卡扣：只算一次（T32）
        if (e == lastRammer && Time.time - lastRamAt < ramCountGap) return;
        lastRammer = e;
        lastRamAt = Time.time;
        AllyRams++;
        if (allyRamsToExpose <= 0 || AllyRams < allyRamsToExpose) return;
        AllyRams = 0;
        RequestWeakPointExpose(BossExposeReason.AllyRams);
    }

    /// <summary>被墨线反射的叉打中自己：部位受伤；笔杆受伤并露出弱点。</summary>
    public void OnReflectedInk(IBossTarget target, Vector2 point, Vector2 direction)
    {
        if (IsDead) return;
        bool body = target.Zone == BossHitZone.Body;
        target.TakeBossHit(new BossHitInfo(body ? crossBodyDamage : crossPartDamage, BossDamageSource.Laser, gameObject, direction, point));
        if (body && !IsDead) RequestWeakPointExpose(BossExposeReason.LaserReflected);
    }

    // ---------------- 部位回调 ----------------

    public void OnPartHit() { AddMoney(moneyPerHit); }

    public void OnPartBroken(RedPenPart p)
    {
        if (smoke != null) ObjectPool.Spawn(smoke, p.transform.position, Quaternion.identity);
        AddMoney(moneyPerPart);
        Sfx.Play(Sfx.EnemyKill, p.transform.position);
        shakeTimer = Mathf.Max(shakeTimer, 0.3f);
        foreach (RedPenPart x in parts)
            if (x != null && x.IsLatch && !x.Broken) return;
        EnterPhaseTwo();
    }

    // ===================== 弱点流程 =====================

    public override bool CanLeavePage { get { return !IsDead && !entering && transition <= 0f; } }

    public override WeakPointLook WeakPointLookFor(BossExposeReason reason) { return WeakPointLook.RedPenTip; }

    public override void OnLeavingPage() { CancelAttacks(); }

    /// <summary>
    /// 被反射的叉打中自己、开始晕住（T33）：叉和零分圈不取消（Update 里继续推进到结束）；
    /// 红墨点预警收起；画勾预警直接取消，正在冲的勾立即停下（之后从回场位置飘回上方，同离场时的处理）。
    /// </summary>
    public override void OnSelfHitStunStart()
    {
        if (dotWarn != null) dotWarn.Hide();
        if (checkLine != null) checkLine.enabled = false;
        if (check == CheckState.Warning) check = CheckState.None;
        else if (check == CheckState.Dash) check = CheckState.Return;
    }

    /// <summary>回场后重新攒一小会儿，不会一落地就攻击；画勾途中离场的从回场位置飘回上方。</summary>
    public override void OnReturnedToPage()
    {
        const float grace = 1.5f;
        crossTimer = Mathf.Min(crossTimer, CrossInterval - grace);
        checkTimer = Mathf.Min(checkTimer, checkInterval - grace);
        zeroTimer = Mathf.Min(zeroTimer, zeroInterval - grace);
        dotTimer = 0f;
        Vector2 p = transform.position;
        // T38：弧线方式本来就比 restY 低，差得不比弧线深就不算"画勾途中离场"
        float slack = MoveMode == (int)MoveStyle.Arc ? Mathf.Max(0f, arcDepth) : 0f;
        check = Mathf.Abs(p.y - restY) > 0.1f + slack || Mathf.Abs(ClampX(p.x) - p.x) > 0.1f ? CheckState.Return : CheckState.None;
    }

    void CancelAttacks()
    {
        cross.Cancel();
        zero.Cancel();
        if (checkLine != null) checkLine.enabled = false;
        if (dotWarn != null) dotWarn.Hide();
        if (check == CheckState.Warning) check = CheckState.None;
        else if (check == CheckState.Dash) check = CheckState.Return;
    }

    // ===================== 表现 =====================

    void LateUpdate()
    {
        if (IsDead || bodySr == null) return;
        float k = flashTime > 0f ? Mathf.Clamp01(flashTimer / flashTime) : 0f;
        bodySr.color = Color.Lerp(PhaseTwo ? new Color(1f, 0.85f, 0.85f, 1f) : Color.white, bodyHitFlashColor, k);
        capSr.color = Color.Lerp(Color.white, bodyHitFlashColor, k);
        if (Time.timeScale > 0f)
            bodySr.transform.localPosition = shakeTimer > 0f ? (Vector3)(Random.insideUnitCircle * GameSettings.Shake(0.08f)) : Vector3.zero;

        Transform player = TargetService.PlayerTransform;
        for (int i = 0; i < 2; i++)
        {
            Vector2 dir = player != null ? (Vector2)(player.position - eyes[i].position) : Vector2.down;
            Vector3 local = eyes[i].InverseTransformDirection(dir);
            pupils[i].localPosition = new Vector3(local.x, local.y, 0f).normalized * 0.2f;
        }

        // 笔尖下正在批改的题目框（只是装饰）
        bool show = !IsAway && !entering;
        questionBox.enabled = show;
        if (!show) return;
        Vector2 c = TipPosition + new Vector2(0f, -0.25f);
        questionBox.startColor = questionBox.endColor = new Color(0.2f, 0.2f, 0.28f, 0.45f);
        questionBox.widthMultiplier = 0.04f;
        questionBox.positionCount = 5;
        for (int i = 0; i < 5; i++)
        {
            float sx = i == 1 || i == 2 ? 0.6f : -0.6f, sy = i == 2 || i == 3 ? -0.3f : 0.3f;
            questionBox.SetPosition(i, c + new Vector2(sx, sy));
        }
    }

    // ===================== 受伤 / 死亡 =====================

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (IsDead || !collision.CompareTag("Bullet")) return;
        BossDamage.HitByBullet(this, collision);
    }

    protected override void OnBodyDamaged(int applied, BossHitInfo hit)
    {
        flashTimer = flashTime;
        AddMoney(moneyPerHit);
        NotifyRam(hit);
    }

    /// <summary>画圈：沿笔杆取 5 个点，任一个被圈住就算。</summary>
    public override bool OverlapsLoop(List<Vector2> polygon, float margin)
    {
        for (int i = 0; i < 5; i++)
        {
            Vector2 p = transform.TransformPoint(new Vector3(Mathf.Lerp(-0.42f, 0.42f, i / 4f) * bodyLength, 0f, 0f));
            if (BossDamage.PointInLoop(p, polygon, margin + Thickness * 0.5f)) return true;
        }
        return false;
    }

    protected override void Die()
    {
        if (IsDead) return;
        IsDead = true;
        CancelAttacks();
        Vector3 p = transform.position;
        SpawnSmokeBurst(smoke, p, 6, 1.2f);
        AddMoney(moneyOnDefeat);
        ReportKilled(p);
        RaiseDefeated();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (CapOnField != null) Destroy(CapOnField.gameObject);
        if (marksRoot != null) Destroy(marksRoot.gameObject);
        if (lineMaterial != null) Destroy(lineMaterial);
        if (dashMaterial != null) Destroy(dashMaterial);
    }

    // ===================== 调试面板 =====================

    bool DebugReady { get { return !IsDead && !entering && transition <= 0f && !WeakPointBusy && !MajorBusy; } }
    public bool DebugCross() { if (!DebugReady) return false; BeginCross(); return true; }
    public bool DebugCheck() { if (!DebugReady) return false; BeginCheck(); return true; }
    public bool DebugZero() { if (!DebugReady) return false; BeginZero(); return true; }
    public void DebugDots() { dotTimer = dotInterval - Mathf.Max(0f, dotWarning); }
    /// <summary>直接打掉两个卡扣（进第二阶段）。</summary>
    public void DebugPhaseTwo()
    {
        foreach (RedPenPart p in parts) if (p != null && p.IsLatch) p.DebugBreak();
    }
}
