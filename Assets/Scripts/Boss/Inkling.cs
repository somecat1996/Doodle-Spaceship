using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第 2 页 Boss：墨水瓶章鱼 "INKLING"。由 PageDirector 按 PageConfig.bossId 通过 BossRegistry 生成（id "Inkling"）。
///
/// 一个打翻的墨水瓶（代码生成的涂鸦贴图），停在纸面中上部不动，瓶口伸出 tentacleCount 条墨水触手：
///  伤害模型见 PageBoss：本体（生命 bodyHealth）任何阶段都能受伤，但只吃 × bodyDamageMultiplier 的伤害（最少 1）；
///  触手是部位，吃正常伤害。血条只显示本体。子弹、画圈、激光、被反弹 / 倒戈的 Dog 冲撞都按这套规则结算。
///  第一阶段：每条触手是独立的受击部位（InklingTentacle）：
///           生命 tentacleHealth，被打中闪烁，每 shootInterval 秒从末端吐一颗追踪墨点子弹
///           （BallShooter 的子弹染成墨色，走对象池，可以被墨线反弹）；打断后缩回，留下一摊墨迹，并请求露出一次弱点。
///  第二阶段：所有触手都断了 → Enraged = true（血条变色、名字后显示 ENRAGED）；
///           每 splashInterval 秒朝随机方向喷一团墨，盖住约 splashScreenFraction 的纸面 splashDuration 秒（只挡视线）；
///           每 summonInterval 秒召唤 summonCount 只 Dog。
///           被墨线反弹或倒戈的 Dog 撞到瓶身会伤害本体；累计撞 dogRamsToExpose 次请求露出一次弱点（瓶塞，T2 实现）。
/// 所有对象都是代码创建的，不改场景和预制体。
/// </summary>
/// <summary>墨水瓶按已断触手数升级攻击的一档（T22）。</summary>
[System.Serializable]
public class InklingRageStep
{
    [Tooltip("触手吐弹间隔倍数（乘 shootInterval）")]
    public float shootIntervalMult = 1f;
    [Tooltip("每条触手每次吐几颗；> 1 时朝目标成扇形直线飞出（不追踪）")]
    public int bulletsPerShot = 1;
    [Tooltip("扇形相邻两颗的夹角（度）")]
    public float fanStep = 14f;
    [Tooltip("瓶身喷射间隔（秒），0 = 不喷")]
    public float bodyVolleyInterval = 0f;
    [Tooltip("瓶身每次喷几颗（扇形，直线飞出）")]
    public int bodyVolleyCount = 0;
    [Tooltip("瓶身喷射的扇形总角度（度）")]
    public float bodyVolleySpread = 60f;

    public InklingRageStep() { }

    public InklingRageStep(float intervalMult, int perShot, float volleyInterval, int volleyCount)
    {
        shootIntervalMult = intervalMult;
        bulletsPerShot = perShot;
        bodyVolleyInterval = volleyInterval;
        bodyVolleyCount = volleyCount;
    }
}

public class Inkling : PageBoss
{
    [Header("基础")]
    public string displayName = "INKLING";
    [Tooltip("本体生命（Boss 被击败只看它；受伤 × bodyDamageMultiplier）")]
    public int bodyHealth = 30;
    [Tooltip("每条触手的生命")]
    public int tentacleHealth = 10;
    [Tooltip("是否按页放大血量（乘 PageDirector 的页血量倍率）；默认关，严格按 10/30")]
    public bool scaleHealthWithPage = false;
    [Tooltip("玩家碰到本体或触手时受到的伤害")]
    public int contactDamage = 1;
    [Tooltip("每次打中触手或本体给的金币")]
    public int moneyPerHit = 1;
    [Tooltip("击败时给的金币")]
    public int moneyOnDefeat = 30;

    [Header("本体")]
    [Tooltip("本体所在高度：敌人活动范围从下(0)到上(1)的比例")]
    public float bodyHeight = 0.8f;
    [Tooltip("墨水瓶贴图的大小（世界单位）")]
    public float bodySize = 2.2f;
    [Tooltip("墨水瓶倾倒角度（度，180 = 瓶口朝正下方）")]
    public float bodyTilt = 160f;
    [Tooltip("本体碰撞半径")]
    public float bodyColliderRadius = 0.75f;
    [Tooltip("从屏幕外落到位置用的时间（秒）")]
    public float entryDuration = 1.6f;
    public Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    [Tooltip("本体受伤时的闪烁颜色（本体只吃很少的伤害，用浅一点的颜色和部位区分）")]
    public Color bodyHitFlashColor = new Color(1f, 0.6f, 0.6f, 1f);
    public float flashTime = 0.15f;

    [Header("移动方式（T38，轮换节奏见 moveVariety）")]
    [Tooltip("漂移：在上半区慢慢飘向随机的点，到了再换一个")]
    public bool driftEnabled = true;
    [Tooltip("漂移被抽到的权重")]
    public float driftWeight = 1f;
    [Tooltip("漂移速度（世界单位/秒）")]
    public float driftSpeed = 0.5f;
    [Tooltip("换位：滑到上半区另一个位置，停在那里（像原来一样不动）")]
    public bool relocateEnabled = true;
    [Tooltip("换位被抽到的权重")]
    public float relocateWeight = 1f;
    [Tooltip("换位滑过去用的时间（秒）")]
    public float relocateDuration = 1.8f;
    [Tooltip("漂移 / 换位的范围：高度在活动范围从下(0)到上(1)的这两个比例之间")]
    [Range(0.5f, 1f)] public float roamMinHeight = 0.65f;
    [Range(0.5f, 1f)] public float roamMaxHeight = 0.85f;
    [Tooltip("漂移 / 换位的范围：离活动范围左右边缘至少多远（触手会伸出去）")]
    public float roamSideMargin = 2.5f;
    [Tooltip("换位：新位置离当前位置至少多远")]
    public float relocateMinDistance = 2.5f;
    [Tooltip("回到原来的方式时，滑回最初位置的速度（世界单位/秒）")]
    public float homeSpeed = 1f;

    [Header("触手")]
    public int tentacleCount = 4;
    [Tooltip("触手长度（世界单位）")]
    public float tentacleLength = 3.2f;
    [Tooltip("触手扇形的总张角（度），以瓶口方向为中心")]
    public float tentacleSpread = 130f;
    [Tooltip("沿长度累计的弯曲角度（度），两侧的触手向外卷")]
    public float tentacleCurl = 45f;
    [Tooltip("末端摆动幅度（度）")]
    public float swayAmplitude = 16f;
    [Tooltip("摆动速度（弧度/秒）")]
    public float swaySpeed = 1.3f;
    public float tentacleBaseWidth = 0.42f;
    public float tentacleTipWidth = 0.12f;
    [Tooltip("触手碰撞圆比画出来的宽度多出的半径")]
    public float tentacleHitPadding = 0.05f;
    [Tooltip("触手碰撞圆的最小半径")]
    public float tentacleMinHitRadius = 0.18f;
    public Color inkColor = new Color(0.07f, 0.07f, 0.13f, 1f);
    [Tooltip("打断后缩回用的时间（秒）")]
    public float retractDuration = 0.7f;
    [Tooltip("打断后留下的墨迹大小（世界单位）")]
    public float puddleSize = 1.4f;
    public Color puddleColor = new Color(0.07f, 0.07f, 0.13f, 0.85f);

    [Header("墨点子弹")]
    [Tooltip("每条触手吐弹间隔（秒）；4 条触手错开相位")]
    public float shootInterval = 3f;
    [Tooltip("借用哪个敌人预制体的子弹（BasicShooter.bullet）")]
    public string bulletSourcePrefabName = "BallShooter";
    public Color inkDotColor = new Color(0.12f, 0.12f, 0.22f, 1f);
    [Tooltip("墨点子弹相对原子弹的缩放")]
    public float inkDotScale = 1f;
    [Tooltip("刚吐出的子弹在这段时间内不会打中吐它的那条触手（秒）")]
    public float selfHitGrace = 1f;

    [Header("断触手后升级攻击（T22）")]
    [Tooltip("按已断触手数（0..4，4 = 第二阶段）取一档：剩下的触手吐得更快、一次吐多颗，瓶身开始喷扇形墨点。超出表长按最后一档。\n"
           + "默认每秒墨点数：0 断 1.33 → 1 断 2.5 → 2 断 3.0 → 3 断 3.4 → 第二阶段 3.5（另有喷墨和召唤）")]
    public InklingRageStep[] rageByBroken =
    {
        new InklingRageStep(1f, 1, 0f, 0),
        new InklingRageStep(0.8f, 2, 0f, 0),
        new InklingRageStep(0.7f, 2, 4.5f, 5),
        new InklingRageStep(0.6f, 3, 3.5f, 6),
        new InklingRageStep(1f, 1, 2.3f, 8),
    };
    [Tooltip("瓶身喷射前的预警（秒）：瓶身上出现收缩红圈和每一发的瞄准线")]
    public float bodyVolleyTelegraph = 0.5f;
    public Color telegraphColor = new Color(0.9f, 0.15f, 0.1f, 1f);

    [Header("露出弱点（T22）")]
    [Tooltip("第一阶段也按 BossWeakPoint.forceExposeInterval 兜底强制露出（默认关：第一阶段只有打断触手才露出）")]
    public bool forcedExposeInPhaseOne = false;

    [Header("第二阶段：喷墨")]
    public float splashInterval = 8f;
    [Tooltip("进入第二阶段后第一次喷墨的延迟（秒）")]
    public float firstSplashDelay = 3f;
    [Tooltip("墨团覆盖纸面的时间（秒，含淡出）")]
    public float splashDuration = 4f;
    public float splashFadeTime = 0.6f;
    [Tooltip("墨团从瓶口飞到落点的时间（秒）")]
    public float splashTravelTime = 0.3f;
    [Tooltip("墨团大约盖住屏幕面积的比例")]
    public float splashScreenFraction = 1f / 3f;
    [Range(0f, 1f)] public float splashAlpha = 0.85f;
    public Color splashColor = new Color(0.05f, 0.05f, 0.1f, 1f);
    [Tooltip("墨团在 Gameobject 排序层里的层级（越大越靠上，盖住飞船、敌人和子弹）")]
    public int splashSortingOrder = 200;

    [Header("第二阶段：召唤 Dog")]
    public float summonInterval = 10f;
    [Tooltip("进入第二阶段后第一次召唤的延迟（秒）")]
    public float firstSummonDelay = 4f;
    public int summonCount = 2;
    public string summonPrefabName = "Dog";
    public float summonSpawnRadius = 1f;
    public float summonEndRadius = 3f;
    [Tooltip("场上召唤物上限")]
    public int maxSummonsAlive = 6;

    [Header("第二阶段：Dog 撞瓶身")]
    [Tooltip("第二阶段被反弹 / 倒戈的 Dog 撞瓶身累计多少次请求露出一次弱点（之后重新计数）；0 = 不按次数露出")]
    public int dogRamsToExpose = 3;

    [Header("第二阶段：进入时的抖动")]
    public float phaseShakeTime = 0.8f;
    public float phaseShakeAmount = 0.12f;

    // ---------------- 状态 ----------------

    public bool PhaseTwo { get; private set; }
    /// <summary>第二阶段被反弹 / 倒戈的 Dog 撞到瓶身的累计次数（整场）。</summary>
    public int DogRamCount { get; private set; }
    /// <summary>入场结束、触手开始吐弹。</summary>
    public bool TentaclesActive { get { return !entering && !IsDead && !WeakPointBusy; } }
    /// <summary>瓶口的世界坐标（触手根部）。</summary>
    public Vector2 MouthPosition { get { return bodyVisual != null ? (Vector2)bodyVisual.TransformPoint(MouthLocal) : (Vector2)transform.position; } }

    public override string DisplayName { get { return displayName; } }

    /// <summary>瞄准点：瓶身中心（倒戈敌人朝这里冲、画圈按这里判断）。</summary>
    public override Transform AimTransform { get { return aimPoint != null ? aimPoint : transform; } }

    /// <summary>每条触手的最大生命（已按页放大）。</summary>
    public int MaxTentacleHealth { get { return maxTentacle; } }

    public override int Damage()
    {
        return contactDamage;
    }

    static readonly Vector3 MouthLocal = new Vector3(0f, 0.44f, 0f); // 贴图里瓶口的位置（1×1 精灵坐标）

    // 由 Spawn 传入
    Vector2 restPosition;
    Vector2 entryPosition;
    Rect area;
    GameObject inkDotPrefab;
    GameObject summonPrefab;
    GameObject smoke;

    readonly List<InklingTentacle> tentacles = new List<InklingTentacle>();
    /// <summary>触手（调试面板用）。</summary>
    public IList<InklingTentacle> Tentacles { get { return tentacles; } }

    /// <summary>已断的触手数。</summary>
    public int BrokenTentacles
    {
        get
        {
            int n = 0;
            foreach (InklingTentacle t in tentacles) if (t != null && t.Broken) n++;
            return n;
        }
    }

    /// <summary>当前这一档攻击（按已断触手数）；表为空时 null。</summary>
    public InklingRageStep Rage
    {
        get
        {
            if (rageByBroken == null || rageByBroken.Length == 0) return null;
            return rageByBroken[Mathf.Clamp(BrokenTentacles, 0, rageByBroken.Length - 1)];
        }
    }

    /// <summary>触手当前的吐弹间隔（shootInterval × 这一档的倍数）。</summary>
    public float CurrentShootInterval
    {
        get
        {
            InklingRageStep r = Rage;
            return Mathf.Max(0.1f, shootInterval * (r != null ? Mathf.Max(0.05f, r.shootIntervalMult) : 1f));
        }
    }

    /// <summary>第一阶段默认不兜底强制露出（只认打断触手）；第二阶段照常。</summary>
    public override bool AllowForcedExpose { get { return PhaseTwo || forcedExposeInPhaseOne; } }
    readonly List<GameObject> summons = new List<GameObject>();
    int maxBody, maxTentacle;
    int dogRamsSinceExpose;
    Transform aimPoint;
    bool entering = true;
    float entryTimer;
    float splashTimer, summonTimer;
    float shakeTimer;
    float flashTimer;
    Color flashColor;
    int splashSeed;

    Transform bodyVisual;
    SpriteRenderer bodySr;
    Transform[] pupils;
    Transform[] eyes;
    Material lineMaterial;
    int sortingLayerId;

    // ===================== 生成 =====================

    /// <summary>BossRegistry 工厂：停在敌人活动范围的中上部，从屏幕上沿外落下来。</summary>
    public static PageBoss Spawn(BossSpawnContext ctx)
    {
        GameObject go = new GameObject("Inkling");
        go.tag = "Enemy";
        go.SetActive(false); // 先配置好再激活（Awake/Start 推迟到激活时）
        Inkling k = go.AddComponent<Inkling>();

        Rect a = ctx.area;
        k.area = a;
        k.restPosition = new Vector2(a.center.x, Mathf.Lerp(a.yMin, a.yMax, k.bodyHeight));
        k.entryPosition = new Vector2(k.restPosition.x, Mathf.Max(ctx.entryY, k.restPosition.y + 1f));
        go.transform.position = k.entryPosition;

        float hm = k.scaleHealthWithPage ? Mathf.Max(0.1f, ctx.healthMultiplier) : 1f;
        k.maxBody = Mathf.Max(1, Mathf.RoundToInt(k.bodyHealth * hm));
        k.maxTentacle = Mathf.Max(1, Mathf.RoundToInt(k.tentacleHealth * hm));

        GameObject shooter = ctx.FindEnemyPrefab(k.bulletSourcePrefabName);
        BasicShooter bs = shooter != null ? shooter.GetComponent<BasicShooter>() : null;
        k.inkDotPrefab = bs != null ? InkDotTemplate(bs.bullet, k.inkDotColor, k.inkDotScale) : null;
        if (k.inkDotPrefab == null) Debug.LogWarning("[Inkling] No bullet found on '" + k.bulletSourcePrefabName + "', tentacles will not shoot.");

        k.summonPrefab = ctx.FindEnemyPrefab(k.summonPrefabName);
        BasicEnemy be = k.summonPrefab != null ? k.summonPrefab.GetComponent<BasicEnemy>() : null;
        if (be == null && shooter != null) be = shooter.GetComponent<BasicEnemy>();
        k.smoke = be != null ? be.smoke : null;

        go.SetActive(true);
        return k;
    }

    // 墨点子弹模板：复制一份原子弹、染成墨色，放在未激活的父物体下（不会跑 Awake/Update）。
    // 对象池按"预制体"分组，所以墨点和原子弹各用各的池，染色不会串到普通 BallShooter 的子弹上。
    // 模板跟随场景销毁，下次用时重建。
    static GameObject inkDotTemplate;
    static GameObject inkDotSource;

    static GameObject InkDotTemplate(GameObject source, Color color, float scale)
    {
        if (source == null) return null;
        if (inkDotTemplate != null && inkDotSource == source) return inkDotTemplate;

        GameObject holder = new GameObject("[InklingInkDotTemplate]");
        holder.SetActive(false);
        GameObject t = Instantiate(source, holder.transform);
        t.name = "InkDot";
        Vector3 s = source.transform.localScale;
        t.transform.localScale = new Vector3(s.x * scale, s.y * scale, s.z);
        foreach (SpriteRenderer r in t.GetComponentsInChildren<SpriteRenderer>(true))
            r.color = new Color(color.r, color.g, color.b, r.color.a * color.a);
        inkDotTemplate = t;
        inkDotSource = source;
        return t;
    }

    // ===================== 生命周期 =====================

    void Awake()
    {
        sortingLayerId = SortingLayer.NameToID("Gameobject");
        if (!SortingLayer.IsValid(sortingLayerId)) sortingLayerId = 0;
        splashSeed = Random.Range(0, 1000);
        if (maxBody <= 0) maxBody = Mathf.Max(1, bodyHealth);
        if (maxTentacle <= 0) maxTentacle = Mathf.Max(1, tentacleHealth);
        if (restPosition == Vector2.zero && entryPosition == Vector2.zero)
        {
            // 没走 Spawn（例如手动挂到场景里）：就地出现
            restPosition = entryPosition = transform.position;
        }
        InitBodyHealth(maxBody);

        Rigidbody2D rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;
        rb.gravityScale = 0f;
        lineMaterial = new Material(Shader.Find("Sprites/Default"));
        BuildBody();
        BuildTentacles();
        partDamageExposeThreshold = 0; // T22：不按部位累计伤害露出，只认打断触手（和第二阶段的 Dog 撞瓶身）

        int maxVolley = 1;
        if (rageByBroken != null)
            foreach (InklingRageStep r in rageByBroken) if (r != null) maxVolley = Mathf.Max(maxVolley, r.bodyVolleyCount);
        bodyWarn = ShotTelegraph.Create(transform, lineMaterial, sortingLayerId, 6, 0.45f, maxVolley);
        bodyWarn.SetStyle(telegraphColor, 3f);

        CircleCollider2D c = gameObject.AddComponent<CircleCollider2D>();
        c.isTrigger = true;
        c.radius = bodyColliderRadius;
        c.offset = BodyCenterLocal();

        GameObject ap = new GameObject("AimPoint");
        ap.transform.SetParent(transform, false);
        ap.transform.localPosition = BodyCenterLocal();
        aimPoint = ap.transform;
    }

    void BuildBody()
    {
        GameObject v = new GameObject("Bottle");
        v.transform.SetParent(transform, false);
        v.transform.localRotation = Quaternion.Euler(0f, 0f, bodyTilt);
        v.transform.localScale = new Vector3(bodySize, bodySize, 1f);
        bodySr = v.AddComponent<SpriteRenderer>();
        bodySr.sprite = BossDoodle.Bottle();
        bodySr.sortingLayerID = sortingLayerId;
        bodySr.sortingOrder = 3;
        bodyVisual = v.transform;

        // 两只眼睛（不随瓶身旋转），画在瓶身中间，瞳孔看向玩家
        Vector2 center = BodyCenterLocal();
        eyes = new Transform[2];
        pupils = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject e = new GameObject("Eye" + i);
            e.transform.SetParent(transform, false);
            e.transform.localPosition = new Vector3(center.x + (i == 0 ? -0.28f : 0.28f) * bodySize / 2.2f, center.y, 0f);
            float es = 0.42f * bodySize / 2.2f;
            e.transform.localScale = new Vector3(es, es, 1f);
            SpriteRenderer er = e.AddComponent<SpriteRenderer>();
            er.sprite = BossDoodle.EyeWhite();
            er.sortingLayerID = sortingLayerId;
            er.sortingOrder = 4;
            eyes[i] = e.transform;

            GameObject p = new GameObject("Pupil");
            p.transform.SetParent(e.transform, false);
            p.transform.localScale = new Vector3(0.4f, 0.4f, 1f);
            SpriteRenderer pr = p.AddComponent<SpriteRenderer>();
            pr.sprite = BossDoodle.Dot();
            pr.color = new Color(0.05f, 0.05f, 0.08f, 1f);
            pr.sortingLayerID = sortingLayerId;
            pr.sortingOrder = 5;
            pupils[i] = p.transform;
        }
    }

    /// <summary>瓶身（不含瓶颈）中心相对根物体的位置：贴图里在 (0, -0.16)，随 bodyTilt 旋转。</summary>
    Vector2 BodyCenterLocal()
    {
        return Quaternion.Euler(0f, 0f, bodyTilt) * new Vector3(0f, -0.16f * bodySize, 0f);
    }

    void BuildTentacles()
    {
        // 瓶口方向（世界角度）：贴图里瓶口朝上 (90°)，再转 bodyTilt
        float mouthAngle = 90f + bodyTilt;
        int n = Mathf.Max(1, tentacleCount);
        for (int i = 0; i < n; i++)
        {
            float f = n == 1 ? 0.5f : (float)i / (n - 1);
            float ang = mouthAngle - tentacleSpread * 0.5f + tentacleSpread * f;
            float curl = f < 0.5f ? -1f : 1f; // 两侧向外卷
            GameObject go = new GameObject("Tentacle" + i);
            go.transform.SetParent(transform, false);
            InklingTentacle t = go.AddComponent<InklingTentacle>();
            t.Setup(this, i, ang, curl, i * 1.7f, i * shootInterval / n, lineMaterial, sortingLayerId, 2);
            t.SetExtension(0f);
            tentacles.Add(t);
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
            SetPosition(Vector2.Lerp(entryPosition, restPosition, e));
            foreach (InklingTentacle t in tentacles) t.SetExtension(Mathf.Clamp01((k - 0.3f) / 0.7f));
            if (k >= 1f) entering = false;
        }
        else
        {
            Vector2 shake = Vector2.zero;
            if (shakeTimer > 0f)
            {
                shakeTimer -= dt;
                shake = Random.insideUnitCircle * GameSettings.Shake(phaseShakeAmount) * Mathf.Clamp01(shakeTimer / Mathf.Max(0.01f, phaseShakeTime));
            }
            // T38：按移动方式移动锚点（anchor），原来的方式是固定在 restPosition
            UpdateRoam(dt);
            // 轻微上下浮动，看起来是"活的"
            Vector2 bob = new Vector2(0f, Mathf.Sin(Time.time * 1.4f) * 0.05f);
            SetPosition(anchor + bob + shake);
        }

        if (!entering) UpdateBodyVolley(dt);
        if (PhaseTwo) UpdatePhaseTwo(dt);
        if (flashTimer > 0f) flashTimer -= dt;
    }

    // ===================== 移动方式（T38） =====================

    /// <summary>移动方式：0 = 固定不动（原来的），1 = 漂移，2 = 换位。</summary>
    public enum MoveStyle { Hold, Drift, Relocate }

    Vector2 anchor;          // 当前锚点（不含浮动和抖动）；入场结束时 = restPosition
    bool anchorSet;
    Vector2 roamFrom, roamTo;
    float roamTimer;

    readonly float[] moveWeights = new float[3];
    protected override float[] MoveModeWeights
    {
        get
        {
            moveWeights[0] = 1f;
            bool roam = area.width > 0f && area.height > 0f; // 没走 Spawn（手动放进场景）时没有活动范围：只固定不动
            moveWeights[1] = roam && driftEnabled ? driftWeight : 0f;
            moveWeights[2] = roam && relocateEnabled ? relocateWeight : 0f;
            return moveWeights;
        }
    }
    public override string MoveModeName { get { return ((MoveStyle)MoveMode).ToString(); } }

    /// <summary>漂移 / 换位允许的范围（上半区，左右留边）。</summary>
    Rect RoamArea()
    {
        Rect a = area;
        float lo = Mathf.Lerp(a.yMin, a.yMax, Mathf.Min(roamMinHeight, roamMaxHeight));
        float hi = Mathf.Lerp(a.yMin, a.yMax, Mathf.Max(roamMinHeight, roamMaxHeight));
        float m = Mathf.Min(Mathf.Max(0f, roamSideMargin), a.width * 0.5f - 0.01f);
        return Rect.MinMaxRect(a.xMin + m, lo, a.xMax - m, hi);
    }

    Vector2 RandomRoamPoint(Vector2 from, float minDist)
    {
        Rect r = RoamArea();
        Vector2 best = r.center;
        float bestD = -1f;
        for (int i = 0; i < 8; i++)
        {
            Vector2 c = new Vector2(Random.Range(r.xMin, r.xMax), Random.Range(r.yMin, r.yMax));
            float d = Vector2.Distance(c, from);
            if (d >= minDist) return c;
            if (d > bestD) { bestD = d; best = c; }
        }
        return best;
    }

    protected override void OnMoveModeChanged()
    {
        if (!anchorSet) { anchor = restPosition; anchorSet = true; }
        roamFrom = anchor;
        roamTimer = 0f;
        if (MoveMode == (int)MoveStyle.Relocate) roamTo = RandomRoamPoint(anchor, relocateMinDistance);
        else if (MoveMode == (int)MoveStyle.Drift) roamTo = RandomRoamPoint(anchor, 1f);
    }

    void UpdateRoam(float dt)
    {
        if (!anchorSet) { anchor = restPosition; anchorSet = true; }
        TickMoveMode(dt); // 只在正常状态计时（入场、弱点流程期间 Update 不走到这里）
        switch ((MoveStyle)MoveMode)
        {
            case MoveStyle.Drift:
                anchor = Vector2.MoveTowards(anchor, roamTo, Mathf.Max(0.05f, driftSpeed) * dt);
                if ((anchor - roamTo).sqrMagnitude < 0.0004f) roamTo = RandomRoamPoint(anchor, 1f);
                break;
            case MoveStyle.Relocate:
            {
                roamTimer += dt;
                float k = Mathf.Clamp01(roamTimer / Mathf.Max(0.1f, relocateDuration));
                anchor = Vector2.Lerp(roamFrom, roamTo, k * k * (3f - 2f * k));
                break;
            }
            default:
                anchor = Vector2.MoveTowards(anchor, restPosition, Mathf.Max(0.05f, homeSpeed) * dt); // 回到最初的位置固定不动
                break;
        }
    }

    // ===================== 瓶身喷射（T22，断触手后出现） =====================

    ShotTelegraph bodyWarn;
    float bodyVolleyTimer;
    float[] volleyAngles = new float[0];

    void UpdateBodyVolley(float dt)
    {
        InklingRageStep r = Rage;
        if (r == null || r.bodyVolleyInterval <= 0f || r.bodyVolleyCount <= 0 || inkDotPrefab == null)
        {
            bodyVolleyTimer = 0f;
            if (bodyWarn != null) bodyWarn.Hide();
            return;
        }
        bodyVolleyTimer += dt;

        int n = Mathf.Max(1, r.bodyVolleyCount);
        if (volleyAngles.Length != n) volleyAngles = new float[n];
        float step = n > 1 ? r.bodyVolleySpread / (n - 1) : 0f;
        for (int i = 0; i < n; i++) volleyAngles[i] = -r.bodyVolleySpread * 0.5f + step * i;
        if (n == 1) volleyAngles[0] = 0f;

        Vector2 c = AimTransform.position;
        Transform target = TargetService.GetAimTarget(c);
        Vector2 dir = target != null ? (Vector2)target.position - c : Vector2.down;
        if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;
        dir.Normalize();

        float warn = Mathf.Clamp(bodyVolleyTelegraph, 0f, r.bodyVolleyInterval * 0.8f);
        if (bodyWarn != null)
        {
            if (warn > 0f && bodyVolleyTimer >= r.bodyVolleyInterval - warn)
                bodyWarn.Show(c, dir, (bodyVolleyTimer - (r.bodyVolleyInterval - warn)) / warn, volleyAngles);
            else bodyWarn.Hide();
        }
        if (bodyVolleyTimer < r.bodyVolleyInterval) return;
        bodyVolleyTimer = 0f;
        if (bodyWarn != null) bodyWarn.Hide();
        float spawnOut = bodyColliderRadius * 0.6f;
        for (int i = 0; i < n; i++)
        {
            Vector2 d = Quaternion.Euler(0f, 0f, volleyAngles[i]) * dir;
            SpawnInkDot(c + d * spawnOut, d);
        }
    }

    /// <summary>生成一颗墨点：dir 非零时直线飞出（不追踪），否则按原子弹自己瞄准 / 追踪。没被反弹前不伤自己。</summary>
    GameObject SpawnInkDot(Vector2 at, Vector2 dir)
    {
        GameObject go = ObjectPool.Spawn(inkDotPrefab, at, Quaternion.identity);
        if (go == null) return null;
        BasicBullet b = go.GetComponent<BasicBullet>();
        if (b != null)
        {
            b.SetAlly(false, false); // 出池已重置阵营，这里再明确一次
            b.Shooter = gameObject;  // T22：没被反弹前不打自己的触手 / 瓶身
            if (dir.sqrMagnitude > 1e-6f) b.LaunchStraight(dir, 1f);
        }
        return go;
    }

    /// <summary>离场时收起预警、喷射重新计时。</summary>
    public override void OnLeavingPage()
    {
        bodyVolleyTimer = 0f;
        if (bodyWarn != null) bodyWarn.Hide();
    }

    // ===================== 弱点流程（T2） =====================

    public override bool CanLeavePage { get { return !IsDead && !entering; } }

    /// <summary>打断触手露出眼睛（最后一条断的瞬间已进入第二阶段，仍然是眼睛）；Dog 撞瓶身露出瓶塞；兜底按当前阶段。</summary>
    public override WeakPointLook WeakPointLookFor(BossExposeReason reason)
    {
        if (reason == BossExposeReason.PartBroken || reason == BossExposeReason.PartDamage) return WeakPointLook.InklingEye;
        if (reason == BossExposeReason.DogRams) return WeakPointLook.InklingStopper;
        return PhaseTwo ? WeakPointLook.InklingStopper : WeakPointLook.InklingEye;
    }

    void SetPosition(Vector2 p)
    {
        transform.position = new Vector3(p.x, p.y, transform.position.z);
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
        // 瞳孔看向玩家
        Transform player = TargetService.PlayerTransform;
        for (int i = 0; i < pupils.Length; i++)
        {
            Vector2 dir = Vector2.down;
            if (player != null)
            {
                Vector2 d = (Vector2)(player.position - eyes[i].position);
                if (d.sqrMagnitude > 1e-6f) dir = d.normalized;
            }
            pupils[i].localPosition = dir * 0.2f;
        }
    }

    // ===================== 触手回调 =====================

    /// <summary>从触手末端吐一颗墨点子弹（走对象池），返回子弹物体。</summary>
    public GameObject ShootFrom(InklingTentacle t)
    {
        if (inkDotPrefab == null || IsDead) return null;
        InklingRageStep r = Rage;
        int n = r != null ? Mathf.Max(1, r.bulletsPerShot) : 1;
        if (n == 1) return SpawnInkDot(t.Tip, Vector2.zero); // 原来的：一颗、自己瞄准
        // T22：断了触手以后一次吐多颗，朝目标成扇形直线飞出
        Vector2 from = t.Tip;
        Transform target = TargetService.GetAimTarget(from);
        Vector2 dir = target != null ? (Vector2)target.position - from : Vector2.down;
        if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;
        dir.Normalize();
        GameObject first = null;
        for (int i = 0; i < n; i++)
        {
            float a = -r.fanStep * (n - 1) * 0.5f + r.fanStep * i;
            GameObject go = SpawnInkDot(from, Quaternion.Euler(0f, 0f, a) * dir);
            if (first == null) first = go;
        }
        return first;
    }

    public void OnTentacleHit(InklingTentacle t)
    {
        AddMoney(moneyPerHit);
    }

    public void OnTentacleBroken(InklingTentacle t, Vector2 puddleAt)
    {
        // 留下一摊墨迹（放在不跟 Boss 移动的根物体下，Boss 销毁时一起销毁）
        if (puddleRoot == null) puddleRoot = new GameObject("InklingPuddles").transform;
        GameObject p = new GameObject("InkPuddle");
        p.transform.SetParent(puddleRoot, false);
        p.transform.position = puddleAt;
        p.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        p.transform.localScale = new Vector3(puddleSize, puddleSize * 0.8f, 1f);
        SpriteRenderer sr = p.AddComponent<SpriteRenderer>();
        sr.sprite = BossDoodle.Blob(splashSeed + 101 + tentacles.IndexOf(t));
        sr.color = puddleColor;
        sr.sortingLayerID = sortingLayerId;
        sr.sortingOrder = -2;
        if (smoke != null) ObjectPool.Spawn(smoke, (Vector3)puddleAt, Quaternion.identity);

        foreach (InklingTentacle other in tentacles)
            if (other != null && !other.Broken) return;
        EnterPhaseTwo();
    }

    void EnterPhaseTwo()
    {
        if (PhaseTwo) return;
        PhaseTwo = true;
        Enraged = true;
        shakeTimer = phaseShakeTime;
        splashTimer = splashInterval - Mathf.Max(0f, firstSplashDelay);
        summonTimer = summonInterval - Mathf.Max(0f, firstSummonDelay);
    }

    // ===================== 第二阶段 =====================

    void UpdatePhaseTwo(float dt)
    {
        splashTimer += dt;
        if (splashInterval > 0f && splashTimer >= splashInterval)
        {
            splashTimer = 0f;
            Splash();
        }
        summonTimer += dt;
        if (summonInterval > 0f && summonTimer >= summonInterval)
        {
            summonTimer = 0f;
            Summon();
        }
    }

    /// <summary>朝随机方向喷一团墨：落点限制在屏幕里，大小按屏幕面积 × splashScreenFraction 算。</summary>
    void Splash()
    {
        Rect view = CameraRect();
        float targetArea = view.width * view.height * Mathf.Clamp01(splashScreenFraction);
        // 墨团贴图主体半径约 0.33，覆盖率约 π·0.33² ≈ 0.34
        float size = Mathf.Sqrt(targetArea / 0.34f);
        float r = size * 0.33f;

        Vector2 from = MouthPosition;
        float ang = Random.Range(0f, Mathf.PI * 2f);
        Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
        Vector2 to = from + dir * Random.Range(0.5f, 1f) * Mathf.Max(view.width, view.height) * 0.5f;
        // 至少大半个墨团在屏幕里
        float inset = r * 0.6f;
        to.x = view.width > 2f * inset ? Mathf.Clamp(to.x, view.xMin + inset, view.xMax - inset) : view.center.x;
        to.y = view.height > 2f * inset ? Mathf.Clamp(to.y, view.yMin + inset, view.yMax - inset) : view.center.y;

        splashSeed++;
        InklingSplat.Spawn(transform, from, to, size, splashColor, splashAlpha, splashTravelTime, splashDuration,
                           splashFadeTime, sortingLayerId, splashSortingOrder, splashSeed % 6);
        shakeTimer = Mathf.Max(shakeTimer, 0.25f); // 喷墨时瓶身抖一下
    }

    Rect CameraRect()
    {
        Camera cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            float h = cam.orthographicSize;
            float w = h * cam.aspect;
            Vector3 c = cam.transform.position;
            return Rect.MinMaxRect(c.x - w, c.y - h, c.x + w, c.y + h);
        }
        return area;
    }

    void Summon()
    {
        if (summonPrefab == null) return;
        summons.RemoveAll(s => s == null);
        int n = Mathf.Min(Mathf.Max(0, summonCount), Mathf.Max(0, maxSummonsAlive - summons.Count));
        Vector2 pos = transform.position;
        float baseAngle = Random.value * Mathf.PI * 2f;
        for (int i = 0; i < n; i++)
        {
            float a = baseAngle + i * Mathf.PI * 2f / Mathf.Max(1, n);
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 spawn = pos + dir * summonSpawnRadius;
            Vector2 end = pos + dir * summonEndRadius;
            end.x = Mathf.Clamp(end.x, area.xMin, area.xMax);
            end.y = Mathf.Clamp(end.y, area.yMin, area.yMax);

            GameObject go = EnemyDropIn.Spawn(summonPrefab, spawn, end); // 降落入场（关掉降落时按原来的方式从 spawn 飞到 end）
            if (go != null) summons.Add(go);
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

        // 第二阶段：被反弹 / 倒戈的 Dog 撞瓶身（EnemyDog 只在这两种情况下对 Boss 造成冲撞伤害）
        if (hit.source == BossDamageSource.Ram && PhaseTwo && hit.instigator != null
            && hit.instigator.GetComponent<EnemyDog>() != null)
        {
            DogRamCount++;
            dogRamsSinceExpose++;
            if (dogRamsToExpose > 0 && dogRamsSinceExpose >= dogRamsToExpose && BodyHealth > 0)
            {
                dogRamsSinceExpose = 0;
                RequestWeakPointExpose(BossExposeReason.DogRams);
            }
        }
    }

    protected override void Die()
    {
        if (IsDead) return;
        IsDead = true;
        Vector3 p = transform.position;
        SpawnSmokeBurst(smoke, p, 5, 0.8f);
        AddMoney(moneyOnDefeat);
        ReportKilled(p);
        RaiseDefeated();
        Destroy(gameObject); // 触手、墨迹、墨团都是子物体，一起销毁
    }

    Transform puddleRoot; // 墨迹留在纸面上：不能是 Boss 的子物体，否则会跟着弱点离场 / 抖动一起移动

    void OnDestroy()
    {
        if (puddleRoot != null) Destroy(puddleRoot.gameObject);
        if (lineMaterial != null) Destroy(lineMaterial);
    }
}
