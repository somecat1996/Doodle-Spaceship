using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第 3 页 Boss：铅笔母舰 "PENCIL CARRIER"。由 PageDirector 按 PageConfig.bossId 通过 BossRegistry 生成（id "PencilCarrier"）。
///
/// 一支横躺的巨大铅笔（笔尖朝左，代码生成的涂鸦贴图），在纸面上方缓慢左右移动，身下挂着 turretCount 个卷笔刀炮台：
///  伤害模型见 PageBoss：本体（生命 bodyHealth）任何阶段都能受伤，但只吃 × bodyDamageMultiplier 的伤害（最少 1）；
///  炮台是部位，吃正常伤害。血条只显示本体。子弹、画圈、激光、被反弹 / 倒戈的敌人冲撞都按这套规则结算。
///  打掉一个炮台、或被墨线反射回来的直尺激光打中本体，都会请求露出一次弱点（T2 实现）。
///  第一阶段：每个炮台（PencilTurret）是独立的受击部位：生命 turretHealth，
///           每 turretShootInterval 秒朝玩家发一颗三棱镜直线弹（借 Prism 预制体的子弹，走对象池，可以被墨线反弹）。
///  直尺激光（RulerLaser）：每 laserInterval 秒，铅笔停下，从笔尖朝玩家方向在纸上画一条淡淡的预警线（laserWarningDuration 秒），
///           然后沿这条线拉出直尺激光（laserBeamDuration 秒）。激光伤害玩家，也摧毁它经过的炮台（包括母舰自己的）；
///           碰到墨线会反射（同 LaserShooter：钢笔的线不挡，其他笔的线都反射）。
///  第二阶段：炮台全毁 → 铅笔转成笔尖朝下（phaseTwoTurnDuration 秒），Enraged = true；
///           每 fanInterval 秒从笔尖朝玩家连续射出 fanCount 颗三棱镜弹的扇面；激光间隔缩短为 laserIntervalPhaseTwo。
///  激光被墨线反射回来打中本体（两个阶段都算）：原始伤害 laserBodyDamage（再乘本体倍率），并请求露出弱点。
/// 所有对象都是代码创建的，不改场景和预制体。
/// </summary>
public class PencilCarrier : PageBoss
{
    [Header("基础")]
    public string displayName = "PENCIL CARRIER";
    [Tooltip("本体生命（Boss 被击败只看它；受伤 × bodyDamageMultiplier）")]
    public int bodyHealth = 40;
    [Tooltip("每个炮台的生命")]
    public int turretHealth = 8;
    [Tooltip("是否按页放大血量（乘 PageDirector 的页血量倍率）；默认关，严格按 8/40")]
    public bool scaleHealthWithPage = false;
    [Tooltip("玩家碰到本体或炮台时受到的伤害")]
    public int contactDamage = 1;
    [Tooltip("每次打中炮台或本体给的金币")]
    public int moneyPerHit = 1;
    [Tooltip("每打掉一个炮台额外给的金币")]
    public int moneyPerTurret = 3;
    [Tooltip("击败时给的金币")]
    public int moneyOnDefeat = 40;

    [Header("本体")]
    [Tooltip("铅笔长度（世界单位）；粗细 = 长度 × 贴图高宽比（约 0.12）")]
    public float bodyLength = 7f;
    [Tooltip("第一阶段所在高度：敌人活动范围从下(0)到上(1)的比例")]
    public float bodyHeight = 0.85f;
    [Tooltip("左右移动速度（世界单位/秒）")]
    public float moveSpeed = 1.2f;
    [Tooltip("左右移动时离活动范围边缘留的距离")]
    public float edgeMargin = 0.3f;
    [Tooltip("从屏幕外落到位置用的时间（秒）")]
    public float entryDuration = 1.6f;
    [Tooltip("碰撞盒相对贴图粗细的比例")]
    public float bodyColliderThickness = 0.85f;
    public Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    [Tooltip("本体受伤时的闪烁颜色（本体只吃很少的伤害，用浅一点的颜色和部位区分）")]
    public Color bodyHitFlashColor = new Color(1f, 0.6f, 0.6f, 1f);
    public float flashTime = 0.15f;
    [Tooltip("画圈判定：沿笔杆取几个采样点（任一个被圈住就算圈到本体）")]
    public int loopSamplePoints = 5;

    [Header("移动方式（T38，轮换节奏见 moveVariety）")]
    [Tooltip("下压：一边左右移动，一边压低到 dipHeight，停一会儿再升回去（只在第一阶段；第二阶段竖起来不下压）")]
    public bool dipEnabled = true;
    [Tooltip("下压被抽到的权重")]
    public float dipWeight = 1f;
    [Tooltip("下压到的高度：活动范围从下(0)到上(1)的比例（第一阶段平时在 bodyHeight 0.85）")]
    [Range(0.5f, 1f)] public float dipHeight = 0.65f;
    [Tooltip("上下移动速度（世界单位/秒）")]
    public float dipSpeed = 1f;
    [Tooltip("压低后停留多久（秒）")]
    public float dipHoldTime = 2f;
    [Tooltip("升回去后隔多久再压（秒）")]
    public float dipRestTime = 1.5f;
    [Tooltip("变速：左右移动忽快忽慢，偶尔掉头（两个阶段都有）")]
    public bool surgeEnabled = true;
    [Tooltip("变速被抽到的权重")]
    public float surgeWeight = 1f;
    [Tooltip("速度在 moveSpeed × (1 ± 这个值) 之间变化")]
    [Range(0f, 0.9f)] public float surgeAmplitude = 0.6f;
    [Tooltip("快慢一个来回的时间（秒）")]
    public float surgePeriod = 3f;
    [Tooltip("每个快慢来回结束时掉头的概率")]
    [Range(0f, 1f)] public float surgeReverseChance = 0.35f;

    [Header("炮台（卷笔刀）")]
    public int turretCount = 4;
    [Tooltip("炮台沿铅笔的位置（相对铅笔中心的 x，世界单位，笔尖在 -bodyLength/2）；个数少于 turretCount 时均匀补齐")]
    public float[] turretOffsets = { -1.9f, -0.6f, 0.7f, 2.0f };
    [Tooltip("炮台挂在铅笔中线下方多远")]
    public float turretHang = 0.8f;
    [Tooltip("卷笔刀贴图大小（世界单位）")]
    public float turretSize = 0.75f;
    [Tooltip("炮台受击半径")]
    public float turretRadius = 0.32f;
    [Tooltip("每个炮台的射击间隔（秒）；各炮台错开相位")]
    public float turretShootInterval = 2.5f;
    [Tooltip("入场后第一发的延迟（秒）")]
    public float turretFirstShotDelay = 1f;
    [Tooltip("借用哪个敌人预制体的子弹（BasicShooter.bullet，三棱镜弹）")]
    public string bulletSourcePrefabName = "Prism";
    [Tooltip("三棱镜弹速度倍数（T22：Prism 子弹原速 20，默认 ×0.5 = 10；被反弹后也保持）")]
    public float prismSpeedMult = 0.5f;
    [Tooltip("炮台开火前的预警时长（秒）：炮台上出现收缩的红圈和瞄准线")]
    public float turretTelegraph = 0.5f;
    [Tooltip("第二阶段扇形弹幕开火前的预警时长（秒）：笔尖出现红圈和每一发的瞄准线")]
    public float fanTelegraph = 0.6f;
    public Color telegraphColor = new Color(0.9f, 0.15f, 0.1f, 1f);
    [Tooltip("预警瞄准线长度（世界单位），0 = 只显示圆圈")]
    public float telegraphAimLength = 3.5f;
    [Tooltip("被打掉后往下掉的距离和时间")]
    public float turretFallDistance = 1.2f;
    public float turretFallTime = 0.6f;

    [Header("直尺激光")]
    [Tooltip("第一阶段激光间隔（秒，从上一次预警开始算）")]
    public float laserInterval = 10f;
    [Tooltip("第二阶段激光间隔（秒）")]
    public float laserIntervalPhaseTwo = 6f;
    [Tooltip("入场后第一次预警的延迟（秒）")]
    public float firstLaserDelay = 5f;
    [Tooltip("进入第二阶段后第一次预警的延迟（秒）")]
    public float firstLaserDelayPhaseTwo = 3f;
    [Tooltip("预警线持续时间（秒）")]
    public float laserWarningDuration = 1.5f;
    [Tooltip("预警线从笔尖画到全长用的时间（秒）")]
    public float laserWarningDrawTime = 0.4f;
    [Tooltip("激光持续时间（秒）")]
    public float laserBeamDuration = 1f;
    [Tooltip("激光最大长度")]
    public float laserLength = 30f;
    [Tooltip("激光显示宽度（直尺宽）")]
    public float laserBeamWidth = 0.42f;
    [Tooltip("激光伤害判定宽度")]
    public float laserHitWidth = 0.3f;
    [Tooltip("光晕宽度相对直尺宽度的倍数")]
    public float laserGlowWidthMult = 1.7f;
    [Tooltip("碰到墨线最多反射几次（再碰到就被挡住）")]
    public int laserMaxInkBounces = 2;
    [Tooltip("激光对玩家（和诱饵）的伤害")]
    public int laserDamage = 1;
    [Tooltip("激光被反射回来打中本体时的原始伤害（再乘 bodyDamageMultiplier，最少 1）")]
    public int laserBodyDamage = 5;
    [Tooltip("直尺刻度纹理每块对应的长度（世界单位）")]
    public float rulerTileLength = 1f;
    public Color laserWarningColor = new Color(0.25f, 0.25f, 0.3f, 0.4f);
    public float laserWarningWidth = 0.06f;
    public Color laserGlowColor = new Color(1f, 0.25f, 0.3f, 0.45f);
    [Tooltip("激光发射瞬间的震屏幅度")]
    public float laserFireShake = 0.08f;

    [Header("第二阶段")]
    [Tooltip("转成笔尖朝下用的时间（秒）")]
    public float phaseTwoTurnDuration = 1f;
    [Tooltip("第二阶段铅笔的缩放（竖起来太长会挡住纸面）")]
    public float phaseTwoScale = 0.75f;
    [Tooltip("第二阶段铅笔中心高度：活动范围从下(0)到上(1)的比例")]
    public float phaseTwoHeight = 0.9f;
    [Tooltip("扇面间隔（秒）")]
    public float fanInterval = 4f;
    [Tooltip("进入第二阶段后第一次扇面的延迟（秒，从转完算）")]
    public float firstFanDelay = 1.5f;
    public int fanCount = 5;
    [Tooltip("相邻两颗之间的夹角（度）")]
    public float fanSpread = 15f;
    [Tooltip("连射时相邻两颗的间隔（秒，0 = 同时射出）")]
    public float fanShotDelay = 0.08f;
    public float phaseShakeTime = 0.8f;
    public float phaseShakeAmount = 0.12f;

    // ---------------- 状态 ----------------

    public bool PhaseTwo { get; private set; }
    public int MaxTurretHealth { get { return maxTurret; } }
    /// <summary>入场结束、炮台开始射击（第一阶段，未在转身）。</summary>
    public bool TurretsActive { get { return !entering && !IsDead && !PhaseTwo && !WeakPointBusy; } }
    public IList<PencilTurret> Turrets { get { return turrets; } }
    /// <summary>笔尖（世界坐标）。</summary>
    public Vector2 TipPosition { get { return transform.TransformPoint(new Vector3(-bodyLength * 0.5f, 0f, 0f)); } }

    public override string DisplayName { get { return displayName; } }

    public override int Damage()
    {
        return contactDamage;
    }

    // 由 Spawn 传入
    Rect area;
    Vector2 entryPosition;
    float restY;
    GameObject prismPrefab;
    GameObject smoke;

    readonly List<PencilTurret> turrets = new List<PencilTurret>();
    int maxBody, maxTurret;
    bool entering = true;
    float entryTimer;
    float moveDir = 1f;
    float baseX;
    float laserTimer;
    bool turning;
    float turnTimer;
    float turnFromY, turnToY;
    float fanTimer;
    int fanRemaining;
    float fanShotTimer;
    float shakeTimer;
    float flashTimer;
    Color flashColor;

    SpriteRenderer bodySr;
    Transform[] eyes;
    Transform[] pupils;
    Material lineMaterial;
    RulerLaser laser;
    int sortingLayerId;

    // ===================== 生成 =====================

    /// <summary>BossRegistry 工厂：停在敌人活动范围的上部，从屏幕上沿外落下来。</summary>
    public static PageBoss Spawn(BossSpawnContext ctx)
    {
        GameObject go = new GameObject("PencilCarrier");
        go.tag = "Enemy";
        go.SetActive(false); // 先配置好再激活（Awake/Start 推迟到激活时）
        PencilCarrier p = go.AddComponent<PencilCarrier>();

        Rect a = ctx.area;
        p.area = a;
        p.restY = Mathf.Lerp(a.yMin, a.yMax, p.bodyHeight);
        p.baseX = a.center.x;
        p.entryPosition = new Vector2(p.baseX, Mathf.Max(ctx.entryY, p.restY + 1f));
        go.transform.position = p.entryPosition;

        float hm = p.scaleHealthWithPage ? Mathf.Max(0.1f, ctx.healthMultiplier) : 1f;
        p.maxBody = Mathf.Max(1, Mathf.RoundToInt(p.bodyHealth * hm));
        p.maxTurret = Mathf.Max(1, Mathf.RoundToInt(p.turretHealth * hm));

        GameObject shooter = ctx.FindEnemyPrefab(p.bulletSourcePrefabName);
        BasicShooter bs = shooter != null ? shooter.GetComponent<BasicShooter>() : null;
        p.prismPrefab = bs != null ? bs.bullet : null;
        if (p.prismPrefab == null) Debug.LogWarning("[PencilCarrier] No bullet found on '" + p.bulletSourcePrefabName + "', turrets will not shoot.");
        BasicEnemy be = shooter != null ? shooter.GetComponent<BasicEnemy>() : null;
        p.smoke = be != null ? be.smoke : null;

        go.SetActive(true);
        return p;
    }

    // ===================== 生命周期 =====================

    void Awake()
    {
        sortingLayerId = SortingLayer.NameToID("Gameobject");
        if (!SortingLayer.IsValid(sortingLayerId)) sortingLayerId = 0;
        if (maxBody <= 0) maxBody = Mathf.Max(1, bodyHealth);
        if (maxTurret <= 0) maxTurret = Mathf.Max(1, turretHealth);
        if (area.width <= 0f)
        {
            // 没走 Spawn（例如手动挂到场景里）：就地出现
            area = Rect.MinMaxRect(-8f, -4f, 8f, 4f);
            entryPosition = transform.position;
            restY = transform.position.y;
            baseX = transform.position.x;
        }
        InitBodyHealth(maxBody);

        Rigidbody2D rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;
        rb.gravityScale = 0f;
        lineMaterial = new Material(Shader.Find("Sprites/Default"));

        BuildBody();
        BuildTurrets();
        laser = RulerLaser.Create(this, sortingLayerId, 20);
        fanWarn = ShotTelegraph.Create(transform, lineMaterial, sortingLayerId, 21, 0.35f, Mathf.Max(1, fanCount));
        fanWarn.SetStyle(telegraphColor, telegraphAimLength);

        BoxCollider2D c = gameObject.AddComponent<BoxCollider2D>();
        c.isTrigger = true;
        c.size = new Vector2(bodyLength, bodyLength * PencilDoodle.PencilAspect * bodyColliderThickness);

        laserTimer = laserInterval - Mathf.Max(0f, firstLaserDelay);
    }

    void BuildBody()
    {
        GameObject v = new GameObject("Pencil");
        v.transform.SetParent(transform, false);
        v.transform.localScale = new Vector3(bodyLength, bodyLength, 1f);
        bodySr = v.AddComponent<SpriteRenderer>();
        bodySr.sprite = PencilDoodle.Pencil();
        bodySr.sortingLayerID = sortingLayerId;
        bodySr.sortingOrder = 3;

        // 两只瞪着玩家的眼睛 + 皱起的眉毛，画在笔杆上靠笔尖一侧
        float thick = bodyLength * PencilDoodle.PencilAspect;
        float es = thick * 0.62f;
        float[] ex = { -1.55f, -0.95f };
        eyes = new Transform[2];
        pupils = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject e = new GameObject("Eye" + i);
            e.transform.SetParent(transform, false);
            e.transform.localPosition = new Vector3(ex[i], 0f, 0f);
            e.transform.localScale = new Vector3(es, es, 1f);
            SpriteRenderer er = e.AddComponent<SpriteRenderer>();
            er.sprite = BossDoodle.EyeWhite();
            er.sortingLayerID = sortingLayerId;
            er.sortingOrder = 4;
            eyes[i] = e.transform;

            GameObject p = new GameObject("Pupil");
            p.transform.SetParent(e.transform, false);
            p.transform.localScale = new Vector3(0.42f, 0.42f, 1f);
            SpriteRenderer pr = p.AddComponent<SpriteRenderer>();
            pr.sprite = BossDoodle.Dot();
            pr.color = new Color(0.05f, 0.05f, 0.08f, 1f);
            pr.sortingLayerID = sortingLayerId;
            pr.sortingOrder = 5;
            pupils[i] = p.transform;

            // 眉毛：往中间压下来的斜线
            GameObject b = new GameObject("Brow" + i);
            b.transform.SetParent(transform, false);
            LineRenderer lr = b.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.material = lineMaterial;
            lr.widthMultiplier = 0.06f;
            lr.numCapVertices = 2;
            lr.startColor = lr.endColor = new Color(0.05f, 0.05f, 0.08f, 1f);
            lr.sortingLayerID = sortingLayerId;
            lr.sortingOrder = 6;
            float inner = i == 0 ? 1f : -1f; // 朝两眼中间那一侧
            lr.positionCount = 2;
            lr.SetPosition(0, new Vector3(ex[i] - inner * es * 0.45f, es * 0.62f, 0f));
            lr.SetPosition(1, new Vector3(ex[i] + inner * es * 0.45f, es * 0.4f, 0f));
        }
    }

    void BuildTurrets()
    {
        int n = Mathf.Max(0, turretCount);
        for (int i = 0; i < n; i++)
        {
            float x;
            if (turretOffsets != null && i < turretOffsets.Length) x = turretOffsets[i];
            else x = Mathf.Lerp(-bodyLength * 0.3f, bodyLength * 0.3f, n == 1 ? 0.5f : (float)i / (n - 1));
            GameObject go = new GameObject("Turret" + i);
            go.transform.SetParent(transform, false);
            PencilTurret t = go.AddComponent<PencilTurret>();
            float delay = turretFirstShotDelay + i * turretShootInterval / Mathf.Max(1, n);
            t.Setup(this, i, new Vector2(x, -turretHang), delay, sortingLayerId, 2, lineMaterial);
            turrets.Add(t);
        }
    }

    void Update()
    {
        if (IsDead) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // 暂停/选卡时不动
        if (WeakPointBusy) return; // 弱点流程（离场 / 弱点 / 回场）期间：移动、攻击、召唤计时全部暂停，位置由 BossWeakPointCycle 控制

        if (entering)
        {
            entryTimer += dt;
            float k = Mathf.Clamp01(entryTimer / Mathf.Max(0.01f, entryDuration));
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            SetPosition(Vector2.Lerp(entryPosition, new Vector2(baseX, restY), e));
            if (k >= 1f) entering = false;
            return;
        }

        if (turning)
        {
            UpdateTurn(dt);
        }
        else
        {
            // 预警和发射期间停下（预警线是画在纸上的一条固定线）
            if (!laser.Busy) Move(dt);
            UpdateLaser(dt);
            if (PhaseTwo) UpdateFan(dt);
        }

        Vector2 shake = Vector2.zero;
        if (shakeTimer > 0f)
        {
            shakeTimer -= dt;
            shake = Random.insideUnitCircle * GameSettings.Shake(phaseShakeAmount) * Mathf.Clamp01(shakeTimer / Mathf.Max(0.01f, phaseShakeTime));
        }
        if (bodySr != null) bodySr.transform.localPosition = shake;
        if (flashTimer > 0f) flashTimer -= dt;
    }

    // ===================== 弱点流程（T2） =====================

    /// <summary>入场和第二阶段转身期间不离场（露出请求排队，转身结束后再露出）。</summary>
    public override bool CanLeavePage { get { return !IsDead && !entering && !turning; } }

    public override WeakPointLook WeakPointLookFor(BossExposeReason reason) { return WeakPointLook.PencilLead; }

    /// <summary>离场前取消正在预警 / 发射的直尺激光。</summary>
    public override void OnLeavingPage()
    {
        if (laser != null) laser.Cancel();
        fanRemaining = 0;
        if (fanWarn != null) fanWarn.Hide();
    }

    /// <summary>
    /// 被反射回来的激光打中自己、开始晕住（T33）：这发激光不取消（RulerLaser 自己的 LateUpdate 推进，照常播完），
    /// 扇面停掉（进行中的连射也停），炮台因为 TurretsActive 为 false 自动停火并收起预警。
    /// </summary>
    public override void OnSelfHitStunStart()
    {
        fanRemaining = 0;
        if (fanWarn != null) fanWarn.Hide();
    }

    /// <summary>回场后激光重新计时，不会一落地就开火。</summary>
    public override void OnReturnedToPage()
    {
        laserTimer = 0f;
    }

    void SetPosition(Vector2 p)
    {
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }

    /// <summary>移动方式（T38）：0 = 左右往返（原来的），1 = 下压，2 = 变速。</summary>
    public enum MoveStyle { Patrol, Dip, Surge }

    readonly float[] moveWeights = new float[3];
    protected override float[] MoveModeWeights
    {
        get
        {
            moveWeights[0] = 1f;
            moveWeights[1] = dipEnabled && !PhaseTwo ? dipWeight : 0f;
            moveWeights[2] = surgeEnabled ? surgeWeight : 0f;
            return moveWeights;
        }
    }
    public override string MoveModeName { get { return ((MoveStyle)MoveMode).ToString(); } }

    int dipStage;      // 0 下压中，1 压低停留，2 升回中，3 升回后停留
    float dipTimer;
    float surgeTimer;

    protected override void OnMoveModeChanged()
    {
        dipStage = 0;
        dipTimer = 0f;
        surgeTimer = 0f;
    }

    /// <summary>平时所在高度：第一阶段 restY，第二阶段转完后的高度。</summary>
    float BaseY { get { return PhaseTwo ? Mathf.Lerp(area.yMin, area.yMax, phaseTwoHeight) : restY; } }

    /// <summary>这一帧想到的高度（下压方式按阶段推进；其他方式回到 BaseY）。</summary>
    float TargetY(float y, float dt)
    {
        float baseY = BaseY;
        if (MoveMode != (int)MoveStyle.Dip || PhaseTwo) return baseY;
        float lowY = Mathf.Min(baseY, Mathf.Lerp(area.yMin, area.yMax, dipHeight));
        switch (dipStage)
        {
            case 0:
                if (Mathf.Abs(y - lowY) < 0.01f) { dipStage = 1; dipTimer = 0f; }
                return lowY;
            case 1:
                dipTimer += dt;
                if (dipTimer >= dipHoldTime) dipStage = 2;
                return lowY;
            case 2:
                if (Mathf.Abs(y - baseY) < 0.01f) { dipStage = 3; dipTimer = 0f; }
                return baseY;
            default:
                dipTimer += dt;
                if (dipTimer >= dipRestTime) dipStage = 0;
                return baseY;
        }
    }

    /// <summary>左右往返：横躺时按半个笔长留边，竖起来后按半个粗细留边。T38：按移动方式下压 / 变速。</summary>
    void Move(float dt)
    {
        TickMoveMode(dt); // 只有正常移动时计时（入场、转身、激光预警 / 发射、弱点流程都不走这里）
        float speed = moveSpeed;
        if (MoveMode == (int)MoveStyle.Surge)
        {
            float period = Mathf.Max(0.5f, surgePeriod);
            float before = surgeTimer;
            surgeTimer += dt;
            speed *= 1f + Mathf.Clamp(surgeAmplitude, 0f, 0.9f) * Mathf.Sin(surgeTimer / period * Mathf.PI * 2f);
            if (Mathf.Floor(before / period) != Mathf.Floor(surgeTimer / period) && Random.value < surgeReverseChance) moveDir = -moveDir;
        }
        float half = PhaseTwo ? bodyLength * PencilDoodle.PencilAspect * phaseTwoScale * 0.5f : bodyLength * 0.5f;
        float minX = area.xMin + half + edgeMargin;
        float maxX = area.xMax - half - edgeMargin;
        Vector2 p = transform.position;
        p.y = Mathf.MoveTowards(p.y, TargetY(p.y, dt), Mathf.Max(0.05f, dipSpeed) * dt);
        if (minX >= maxX)
        {
            p.x = Mathf.MoveTowards(p.x, area.center.x, speed * dt);
        }
        else
        {
            p.x += moveDir * speed * dt;
            if (p.x >= maxX) { p.x = maxX; moveDir = -1f; }
            else if (p.x <= minX) { p.x = minX; moveDir = 1f; }
        }
        SetPosition(p);
    }

    void LateUpdate()
    {
        if (IsDead) return;
        if (bodySr != null)
        {
            Color body = PhaseTwo ? new Color(1f, 0.85f, 0.85f, 1f) : Color.white;
            float k = flashTime > 0f ? Mathf.Clamp01(flashTimer / flashTime) : 0f;
            bodySr.color = Color.Lerp(body, flashColor, k);
        }
        // 瞳孔看向玩家（眼睛会随本体转动，所以换算到眼睛的本地方向）
        Transform player = TargetService.PlayerTransform;
        for (int i = 0; i < pupils.Length; i++)
        {
            Vector2 dir = Vector2.down;
            if (player != null)
            {
                Vector2 d = (Vector2)(player.position - eyes[i].position);
                if (d.sqrMagnitude > 1e-6f) dir = d.normalized;
            }
            Vector3 local = eyes[i].InverseTransformDirection(dir);
            pupils[i].localPosition = new Vector3(local.x, local.y, 0f).normalized * 0.2f;
        }
    }

    // ===================== 直尺激光 =====================

    void UpdateLaser(float dt)
    {
        // 间隔从上一次预警开始算（预警 + 发射的时间也计入）；上一发没打完时推迟到打完
        laserTimer += dt;
        float interval = PhaseTwo ? laserIntervalPhaseTwo : laserInterval;
        if (interval > 0f && laserTimer >= interval && !laser.Busy)
        {
            laserTimer = 0f;
            Vector2 from = TipPosition;
            Transform target = TargetService.GetAimTarget(from);
            Vector2 dir = target != null ? (Vector2)target.position - from : (PhaseTwo ? Vector2.down : Vector2.left + Vector2.down);
            laser.Begin(from, dir);
        }
    }

    /// <summary>直尺激光（测试 / 调试用）。</summary>
    public RulerLaser Laser { get { return laser; } }

    /// <summary>调试 / 测试（T33）：下一帧立即开始一次激光预警（入场、转身、弱点流程中、上一发没打完时拒绝）。</summary>
    public bool DebugFireLaser()
    {
        if (IsDead || entering || turning || WeakPointBusy || laser == null || laser.Busy) return false;
        laserTimer = Mathf.Max(laserTimer, PhaseTwo ? laserIntervalPhaseTwo : laserInterval);
        return true;
    }

    public void OnLaserHitTurret(PencilTurret t)
    {
        if (t == null || t.Broken) return;
        t.DestroyByLaser();
    }

    /// <summary>被墨线反射回来的直尺激光打中本体（RulerLaser 只在反射后的段调用）：本体受伤并请求露出弱点。</summary>
    public void OnLaserHitBody(Vector2 point, Vector2 direction)
    {
        if (IsDead) return;
        TakeBossHit(new BossHitInfo(laserBodyDamage, BossDamageSource.Laser, laser != null ? laser.gameObject : gameObject, direction, point));
        if (!IsDead) RequestWeakPointExpose(BossExposeReason.LaserReflected);
    }

    // ===================== 炮台回调 =====================

    /// <summary>从炮台发一颗三棱镜弹（走对象池）：出生在炮台碰撞体里，离开后激活；生成后由 PrismBullet 自己瞄准玩家/诱饵。</summary>
    public void ShootTurret(PencilTurret t)
    {
        if (prismPrefab == null || IsDead || t == null) return;
        SpawnPrism(t.Center, 0f);
    }

    GameObject SpawnPrism(Vector2 at, float aimOffset)
    {
        GameObject go = ObjectPool.Spawn(prismPrefab, at, Quaternion.identity);
        if (go == null) return null;
        BasicBullet b = go.GetComponent<BasicBullet>();
        if (b != null)
        {
            b.SetAlly(false, false); // 出池已重置阵营，这里再明确一次
            b.Shooter = gameObject;  // T22：没被反弹前不伤自己（本体 / 其他炮台）
            b.SetSpeedScale(prismSpeedMult); // T22：减速
        }
        PrismBullet pb = go.GetComponent<PrismBullet>();
        if (pb != null) pb.aimOffset = aimOffset; // 初始化（Start / 第一次 Update）在此之后，偏转角会生效
        return go;
    }

    public void OnTurretHit(PencilTurret t)
    {
        AddMoney(moneyPerHit);
    }

    public void OnTurretBroken(PencilTurret t)
    {
        if (smoke != null) ObjectPool.Spawn(smoke, (Vector3)t.Center, Quaternion.identity);
        AddMoney(moneyPerTurret);
        shakeTimer = Mathf.Max(shakeTimer, 0.3f);
        foreach (PencilTurret other in turrets)
            if (other != null && !other.Broken) return;
        EnterPhaseTwo();
    }

    // ===================== 第二阶段 =====================

    void EnterPhaseTwo()
    {
        if (PhaseTwo) return;
        PhaseTwo = true;
        Enraged = true;
        laser.Cancel(); // 最后一个炮台被激光打掉时，这发激光就此结束
        turning = true;
        turnTimer = 0f;
        turnFromY = transform.position.y;
        turnToY = Mathf.Lerp(area.yMin, area.yMax, phaseTwoHeight);
        shakeTimer = phaseShakeTime;
        fanRemaining = 0;
        if (MoveMode == (int)MoveStyle.Dip) ForceMoveMode((int)MoveStyle.Patrol); // 第二阶段不下压（T39）
    }

    void UpdateTurn(float dt)
    {
        turnTimer += dt;
        float k = Mathf.Clamp01(turnTimer / Mathf.Max(0.01f, phaseTwoTurnDuration));
        float e = k * k * (3f - 2f * k);
        // 绕 z 轴转 +90°：本地 -x（笔尖）转到世界 -y（朝下）
        transform.rotation = Quaternion.Euler(0f, 0f, 90f * e);
        float s = Mathf.Lerp(1f, phaseTwoScale, e);
        transform.localScale = new Vector3(s, s, 1f);
        SetPosition(new Vector2(transform.position.x, Mathf.Lerp(turnFromY, turnToY, e)));
        if (k >= 1f)
        {
            turning = false;
            fanTimer = fanInterval - Mathf.Max(0f, firstFanDelay);
            laserTimer = laserIntervalPhaseTwo - Mathf.Max(0f, firstLaserDelayPhaseTwo);
        }
    }

    ShotTelegraph fanWarn;
    float[] fanAngles;

    Vector2 FanOrigin { get { return transform.TransformPoint(new Vector3(-bodyLength * 0.5f + 0.3f, 0f, 0f)); } }

    void UpdateFan(float dt)
    {
        if (fanRemaining > 0)
        {
            if (fanWarn != null) fanWarn.Hide();
            fanShotTimer -= dt;
            while (fanRemaining > 0 && fanShotTimer <= 0f)
            {
                int n = Mathf.Max(1, fanCount);
                int i = n - fanRemaining;
                float offset = -fanSpread * (n - 1) * 0.5f + fanSpread * i;
                // 出生在笔尖稍里面（本体碰撞盒内），离开本体后激活
                SpawnPrism(FanOrigin, offset);
                fanRemaining--;
                fanShotTimer += Mathf.Max(0f, fanShotDelay);
            }
            return;
        }
        fanTimer += dt;
        // T22：开火前 fanTelegraph 秒，笔尖出现收缩红圈 + 每一发的瞄准线（方向跟着目标走）
        float warn = Mathf.Clamp(fanTelegraph, 0f, Mathf.Max(0f, fanInterval * 0.8f));
        if (fanWarn != null && warn > 0f && fanInterval > 0f && prismPrefab != null && fanTimer >= fanInterval - warn)
        {
            int n = Mathf.Max(1, fanCount);
            if (fanAngles == null || fanAngles.Length != n) fanAngles = new float[n];
            for (int i = 0; i < n; i++) fanAngles[i] = -fanSpread * (n - 1) * 0.5f + fanSpread * i;
            Vector2 from = FanOrigin;
            Transform target = TargetService.GetAimTarget(from);
            Vector2 dir = target != null ? (Vector2)target.position - from : Vector2.down;
            fanWarn.Show(from, dir, (fanTimer - (fanInterval - warn)) / warn, fanAngles);
        }
        if (fanInterval > 0f && fanTimer >= fanInterval && prismPrefab != null)
        {
            fanTimer = 0f;
            fanRemaining = Mathf.Max(1, fanCount);
            fanShotTimer = 0f;
            if (fanWarn != null) fanWarn.Hide();
        }
    }

    // ===================== 本体受伤 =====================

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (IsDead || !collision.CompareTag("Bullet")) return;
        // 任何阶段都能打到本体，只是伤害很少（PageBoss.bodyDamageMultiplier）
        BossDamage.HitByBullet(this, collision);
    }

    protected override void OnBodyDamaged(int applied, BossHitInfo hit)
    {
        flashTimer = flashTime;
        flashColor = bodyHitFlashColor;
        AddMoney(moneyPerHit);
    }

    /// <summary>画圈：沿笔杆（本地 x 轴）取 loopSamplePoints 个点，任一个被圈住（或离边不超过 margin + 半个粗细）就算。</summary>
    public override bool OverlapsLoop(List<Vector2> polygon, float margin)
    {
        int n = Mathf.Max(1, loopSamplePoints);
        float half = bodyLength * PencilDoodle.PencilAspect * 0.5f * Mathf.Abs(transform.lossyScale.y);
        for (int i = 0; i < n; i++)
        {
            float f = n == 1 ? 0.5f : (float)i / (n - 1);
            Vector2 p = transform.TransformPoint(new Vector3(Mathf.Lerp(-0.4f, 0.4f, f) * bodyLength, 0f, 0f));
            if (BossDamage.PointInLoop(p, polygon, margin + half)) return true;
        }
        return false;
    }

    protected override void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (laser != null) laser.Cancel();
        Vector3 p = transform.position;
        SpawnSmokeBurst(smoke, p, 6, 1f);
        AddMoney(moneyOnDefeat);
        ReportKilled(p);
        RaiseDefeated();
        Destroy(gameObject); // 炮台、激光都是子物体，一起销毁
    }

    void OnDestroy()
    {
        if (lineMaterial != null) Destroy(lineMaterial);
    }
}
