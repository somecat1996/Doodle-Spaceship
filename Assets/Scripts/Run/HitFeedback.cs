using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 涂鸦风打击反馈（T17）：Main 场景自动创建 [HitFeedback]，参数在 settings（FeedbackSettings）。全部通过事件接入：
/// - 敌人被击中（CombatEvents.OnEnemyHit）：身后一份放大的墨色剪影（描边加粗）+ 小笔划星形，约 0.15 秒。
/// - Boss 被击中（CombatEvents.OnBossHit）：命中点的小星形，本体更小。
/// - 击杀（OnEnemyKilled）：纸团碎屑飞散 + 顿帧（一帧只顿一次）+ 连击计数。
/// - 反弹（OnBulletReflected）：接触点的小 V 形墨点。
/// - 画圈闭合（OnLoopClosed）：圈线加粗后淡出，圈内敌人同步闪（同一帧已经闪过的不重复）。
/// - 玩家受伤（OnPlayerDamaged）：屏幕边缘红色铅笔涂抹暗角 + 飞船上叠一层红色剪影闪烁（不碰飞船自己的颜色，和无敌闪烁不冲突）。
/// 特效物体走 ObjectPool（模板挂在本物体下未激活的 holder 里）。
///
/// 顿帧：把 Time.timeScale 临时设成 hitStopTimeScale（不是 0，避免被当成暂停），实时 hitStopDuration 秒后
/// 只在 timeScale 还是这个值时恢复 1；期间有人改了 timeScale（暂停、选卡、课间、卷页）就不再管。
/// 选卡 / 课间保存 timeScale 时用 UnstoppedTimeScale()，不会把顿帧的值存下来。
/// </summary>
public class HitFeedback : MonoBehaviour
{
    const string TargetSceneName = "Main";

    public static HitFeedback Instance { get; private set; }

    public FeedbackSettings settings = new FeedbackSettings();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { TryCreate(scene); }

    static void TryCreate(Scene scene)
    {
        if (!scene.IsValid() || scene.name != TargetSceneName) return;
        if (FindAnyObjectByType<HitFeedback>() != null) return;
        GameObject go = new GameObject("[HitFeedback]");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<HitFeedback>();
    }

    // ---------------- 顿帧 ----------------

    static bool stopping;
    static float stopUntil;
    static float stopScale;
    static int lastStopFrame = -1;
    static float lastStopEnd = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        stopping = false;
        lastStopFrame = -1;
        lastStopEnd = -999f;
        Instance = null;
    }

    /// <summary>
    /// 要保存"当前 timeScale"以便之后恢复的地方用（选卡、课间）：顿帧中返回 1（顿帧值不应被保存），
    /// timeScale 为 0 时也返回 1。
    /// </summary>
    public static float UnstoppedTimeScale()
    {
        if (stopping && Mathf.Approximately(Time.timeScale, stopScale)) return 1f;
        return Time.timeScale > 0f ? Time.timeScale : 1f;
    }

    /// <summary>现在是否在顿帧。</summary>
    public static bool IsHitStopping { get { return stopping && Mathf.Approximately(Time.timeScale, stopScale); } }

    // ---------------- 状态 ----------------

    GameObject spriteTemplate, lineTemplate;
    // 贴图在 Awake 取一次（DoodleArt 的缓存 key 是字符串拼接，每次命中都取会产生垃圾）
    Sprite starSprite, checkSprite;
    readonly Sprite[] shardSprites = new Sprite[3];
    Material lineMaterial;
    int defaultLayer;
    int fxOrder = 20;

    readonly Dictionary<int, int> flashedFrame = new Dictionary<int, int>();
    readonly Dictionary<int, SpriteRenderer> mainRenderer = new Dictionary<int, SpriteRenderer>();
    int reflectFrame = -1, reflectCount;

    PlayerCollider playerCollider;

    // 连击
    int comboCount;
    float lastKillTime = -999f;
    float comboShowTimer;
    float comboPop;

    // 界面
    Canvas canvas;
    Image vignette;
    float vignetteTimer;
    Text comboText;

    // ---------------- 生命周期 ----------------

    void Awake()
    {
        Instance = this;
        GameObject holder = new GameObject("Templates");
        holder.transform.SetParent(transform, false);
        holder.SetActive(false);

        spriteTemplate = new GameObject("FeedbackSprite");
        spriteTemplate.transform.SetParent(holder.transform, false);
        SpriteRenderer sr = spriteTemplate.AddComponent<SpriteRenderer>();
        sr.enabled = false;
        spriteTemplate.AddComponent<FeedbackFx>();

        lineTemplate = new GameObject("FeedbackLine");
        lineTemplate.transform.SetParent(holder.transform, false);
        LineRenderer lr = lineTemplate.AddComponent<LineRenderer>();
        lr.enabled = false;
        lr.positionCount = 0;
        lineTemplate.AddComponent<FeedbackFx>();

        lineMaterial = new Material(Shader.Find("Sprites/Default"));
        starSprite = DoodleArt.HitStar(1f);
        checkSprite = DoodleArt.InkCheck(1f);
        for (int i = 0; i < shardSprites.Length; i++) shardSprites[i] = DoodleArt.PaperShard(1f, i);
        defaultLayer = SortingLayer.NameToID("Gameobject");
        BuildUI();
    }

    void OnEnable()
    {
        CombatEvents.OnEnemyHit += HandleEnemyHit;
        CombatEvents.OnBossHit += HandleBossHit;
        CombatEvents.OnEnemyKilled += HandleKilled;
        CombatEvents.OnBulletReflected += HandleReflected;
        CombatEvents.OnLoopClosed += HandleLoop;
        CombatEvents.OnPlayerDamaged += HandleHurt;
    }

    void OnDisable()
    {
        CombatEvents.OnEnemyHit -= HandleEnemyHit;
        CombatEvents.OnBossHit -= HandleBossHit;
        CombatEvents.OnEnemyKilled -= HandleKilled;
        CombatEvents.OnBulletReflected -= HandleReflected;
        CombatEvents.OnLoopClosed -= HandleLoop;
        CombatEvents.OnPlayerDamaged -= HandleHurt;
        EndHitStop();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (lineMaterial != null) Destroy(lineMaterial);
        // 暗角贴图每次进 Main 场景都新建：跟着销毁，否则每次重开漏一张 256×256 贴图
        if (vignette != null && vignette.sprite != null)
        {
            Sprite sp = vignette.sprite;
            if (sp.texture != null) Destroy(sp.texture);
            Destroy(sp);
        }
    }

    void Update()
    {
        if (stopping && Time.unscaledTime >= stopUntil) EndHitStop();

        FeedbackSettings s = settings;
        // 界面上的暗角、连击字按实时淡出：受伤 / 连击后马上暂停或弹出选卡时，不会一直盖在暂停菜单、卡片上
        float dt = Time.unscaledDeltaTime;

        // 暗角
        if (vignette != null)
        {
            if (vignetteTimer > 0f) vignetteTimer -= dt;
            float k = s.vignetteTime > 0f ? Mathf.Clamp01(vignetteTimer / s.vignetteTime) : 0f;
            // 一出现就最浓，然后淡出
            Color c = s.vignetteColor;
            c.a *= k;
            vignette.color = c;
            vignette.enabled = c.a > 0.003f;
        }

        // 连击文字
        if (comboText != null)
        {
            if (comboShowTimer > 0f) comboShowTimer -= dt;
            if (comboPop > 0f) comboPop = Mathf.Max(0f, comboPop - dt * 5f);
            float a = Mathf.Clamp01(comboShowTimer / 0.3f);
            Color c = s.comboColor;
            c.a *= a;
            comboText.color = c;
            comboText.enabled = a > 0.003f && s.enabled && s.combo;
            comboText.rectTransform.localScale = Vector3.one * (1f + 0.35f * comboPop);
        }

        if (flashedFrame.Count > 512) flashedFrame.Clear();
        if (mainRenderer.Count > 512) mainRenderer.Clear();
    }

    // ---------------- 事件 ----------------

    void HandleEnemyHit(BasicEnemy e, int damage)
    {
        FeedbackSettings s = settings;
        if (!s.enabled || !s.enemyHit || e == null) return;
        SpriteRenderer r = MainRenderer(e);
        Flash(e, r);
        Vector3 at = r != null ? r.bounds.center : e.transform.position;
        at += (Vector3)(Random.insideUnitCircle * 0.12f);
        SpawnPop(starSprite, s.hitStarColor, s.hitStarSize, s.hitStarTime, at, Random.Range(0f, 360f), r);
    }

    void HandleBossHit(IBossTarget target, int applied, BossHitInfo hit)
    {
        FeedbackSettings s = settings;
        if (!s.enabled || !s.bossHit || applied <= 0 || target == null) return;
        Vector3 at = hit.point;
        if (((Vector2)at).sqrMagnitude < 1e-6f && target.AimTransform != null) at = target.AimTransform.position;
        float scale = target.Zone == BossHitZone.Body ? s.bossBodyScale : 1f;
        if (scale <= 0f) return;
        SpawnPop(starSprite, s.hitStarColor, s.hitStarSize * scale, s.hitStarTime, at, Random.Range(0f, 360f), null);
    }

    void HandleKilled(Vector3 pos, GameObject enemy)
    {
        FeedbackSettings s = settings;
        if (!s.enabled) return;

        if (s.killDebris && s.debrisCount > 0)
        {
            SpriteRenderer r = enemy != null ? MainRenderer(enemy.GetComponent<BasicEnemy>()) : null;
            int layer = r != null ? r.sortingLayerID : defaultLayer;
            int order = (r != null ? r.sortingOrder : fxOrder) + 2;
            float baseAng = Random.Range(0f, 360f);
            for (int i = 0; i < s.debrisCount; i++)
            {
                float a = (baseAng + i * 360f / s.debrisCount + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                FeedbackFx fx = SpawnFx(spriteTemplate, pos + dir * 0.08f, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
                if (fx == null) continue;
                fx.PlayShard(shardSprites[Random.Range(0, shardSprites.Length)], s.debrisColor, s.debrisSize * Random.Range(0.7f, 1.2f),
                    s.debrisTime * Random.Range(0.8f, 1.15f), dir * s.debrisSpeed * Random.Range(0.6f, 1.2f),
                    Random.Range(-540f, 540f), layer, order);
            }
        }

        if (s.hitStop) RequestHitStop(s);

        if (s.combo)
        {
            float now = Time.time;
            comboCount = now - lastKillTime <= Mathf.Max(0.05f, s.comboWindow) ? comboCount + 1 : 1;
            lastKillTime = now;
            if (comboCount >= Mathf.Max(2, s.comboMin) && comboText != null)
            {
                comboText.text = Loc.FormatOr("feedback.combo", "x{0}", comboCount);
                comboText.fontSize = s.comboFontSize;
                comboShowTimer = Mathf.Max(0.3f, s.comboWindow);
                comboPop = 1f;
            }
        }
    }

    void HandleReflected(BasicBullet b, bool first)
    {
        FeedbackSettings s = settings;
        if (!s.enabled || !s.reflectMark || b == null) return;
        if (reflectFrame != Time.frameCount) { reflectFrame = Time.frameCount; reflectCount = 0; }
        if (reflectCount >= Mathf.Max(0, s.reflectMarkPerFrame)) return;
        reflectCount++;

        Rigidbody2D rb = b.GetComponent<Rigidbody2D>();
        Vector2 v = rb != null ? rb.linearVelocity : Vector2.up;
        float ang = v.sqrMagnitude > 1e-6f ? Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg - 90f : 0f; // V 的开口朝向新的飞行方向
        SpriteRenderer br = b.GetComponentInChildren<SpriteRenderer>();
        SpawnPop(checkSprite, s.reflectMarkColor, s.reflectMarkSize, s.reflectMarkTime, b.transform.position, ang, br, 0.8f);
    }

    void HandleLoop(List<Vector2> polygon, List<BasicEnemy> inside)
    {
        FeedbackSettings s = settings;
        if (!s.enabled || !s.loopFlash) return;
        if (polygon != null && polygon.Count >= 3)
        {
            InkSystem ink = InkSystem.Instance;
            int layer = ink != null && ink.SortingLayerId.HasValue ? ink.SortingLayerId.Value : defaultLayer;
            int order = (ink != null ? ink.sortingOrder : fxOrder) + 2;
            FeedbackFx fx = SpawnFx(lineTemplate, Vector3.zero, Quaternion.identity, true);
            if (fx != null) fx.PlayLoop(polygon, lineMaterial, s.loopColor, s.loopWidthFrom, s.loopWidthTo, s.loopTime, layer, order);
        }
        if (inside != null && s.enemyHit)
            for (int i = 0; i < inside.Count; i++)
            {
                BasicEnemy e = inside[i];
                if (e == null || e.IsAlly) continue;
                Flash(e, MainRenderer(e));
            }
    }

    void HandleHurt(int amount, string kind, GameObject source)
    {
        FeedbackSettings s = settings;
        if (!s.enabled || !s.playerHurt) return;
        vignetteTimer = Mathf.Max(0f, s.vignetteTime);
        if (playerCollider == null) playerCollider = FindAnyObjectByType<PlayerCollider>();
        SpriteRenderer pr = playerCollider != null ? playerCollider.GetComponent<SpriteRenderer>() : null;
        if (pr == null || s.shipBlinkTime <= 0f) return;
        FeedbackFx fx = SpawnFx(spriteTemplate, pr.transform.position, pr.transform.rotation, true);
        if (fx != null) fx.PlayFollow(pr, s.shipBlinkColor, 1f, s.shipBlinkTime, 1, Mathf.Max(0.1f, s.shipBlinkRate));
    }

    // ---------------- 工具 ----------------

    /// <summary>敌人身后的墨色剪影（描边加粗）；同一帧同一个敌人只闪一次。</summary>
    void Flash(BasicEnemy e, SpriteRenderer r)
    {
        if (e == null || r == null || !r.enabled || !r.gameObject.activeInHierarchy) return;
        FeedbackSettings s = settings;
        int id = e.GetInstanceID();
        int f;
        if (flashedFrame.TryGetValue(id, out f) && f == Time.frameCount) return;
        flashedFrame[id] = Time.frameCount;
        FeedbackFx fx = SpawnFx(spriteTemplate, r.transform.position, r.transform.rotation);
        if (fx != null) fx.PlayFollow(r, s.hitOutlineColor, Mathf.Max(1f, s.hitOutlineScale), s.hitFlashTime, -1, 0f);
    }

    void SpawnPop(Sprite sprite, Color c, float size, float time, Vector3 at, float angle, SpriteRenderer near, float popFrom = 0.6f)
    {
        int layer = near != null ? near.sortingLayerID : defaultLayer;
        int order = (near != null ? near.sortingOrder : fxOrder) + 3;
        FeedbackFx fx = SpawnFx(spriteTemplate, new Vector3(at.x, at.y, 0f), Quaternion.Euler(0f, 0f, angle));
        if (fx != null) fx.PlayPop(sprite, c, size, time, layer, order, popFrom);
    }

    /// <summary>生成一个特效；同时数量到上限时返回 null（always = true 不受限）。</summary>
    FeedbackFx SpawnFx(GameObject template, Vector3 pos, Quaternion rot, bool always = false)
    {
        if (!always && settings.maxActiveFx > 0 && FeedbackFx.ActiveCount >= settings.maxActiveFx) return null;
        GameObject go = ObjectPool.Spawn(template, pos, rot);
        return go != null ? go.GetComponent<FeedbackFx>() : null;
    }

    /// <summary>敌人身上面积最大的精灵（跳过倒戈描边、标记），缓存。</summary>
    SpriteRenderer MainRenderer(BasicEnemy e)
    {
        if (e == null) return null;
        int id = e.GetInstanceID();
        SpriteRenderer best;
        if (mainRenderer.TryGetValue(id, out best) && best != null) return best;
        best = null;
        float bestArea = 0f;
        foreach (SpriteRenderer r in e.GetComponentsInChildren<SpriteRenderer>())
        {
            AllyVisualPiece piece;
            if (r == null || r.sprite == null || !r.enabled || r.TryGetComponent(out piece)) continue;
            Vector3 size = r.bounds.size;
            float area = size.x * size.y;
            if (area > bestArea) { bestArea = area; best = r; }
        }
        mainRenderer[id] = best;
        return best;
    }

    void RequestHitStop(FeedbackSettings s)
    {
        if (s.hitStopDuration <= 0f || Time.frameCount == lastStopFrame || stopping) return;
        if (Time.unscaledTime - lastStopEnd < Mathf.Max(0f, s.hitStopCooldown)) return; // 连续击杀：顿完要隔一会儿才再顿
        if (!Mathf.Approximately(Time.timeScale, 1f)) return; // 暂停、选卡、课间、卷页时不顿
        GameController gc = TargetService.GameController;
        if (gc != null && (gc.IsPaused || gc.IsEnded)) return;
        RunManager rm = RunManager.Instance;
        if (rm != null && rm.IsChoosing) return;

        lastStopFrame = Time.frameCount;
        stopping = true;
        stopScale = Mathf.Clamp(s.hitStopTimeScale, 0.001f, 0.5f);
        stopUntil = Time.unscaledTime + s.hitStopDuration;
        Time.timeScale = stopScale;
    }

    static void EndHitStop()
    {
        if (!stopping) return;
        stopping = false;
        lastStopEnd = Time.unscaledTime;
        if (Mathf.Approximately(Time.timeScale, stopScale)) Time.timeScale = 1f; // 期间被别人改过就不动
    }

    // ---------------- 界面 ----------------

    void BuildUI()
    {
        GameObject root = new GameObject("FeedbackCanvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140; // HUD 之上、新手引导（150）和设置面板之下；没有 GraphicRaycaster，不挡鼠标
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject v = new GameObject("HurtVignette", typeof(RectTransform));
        v.transform.SetParent(root.transform, false);
        RectTransform vr = (RectTransform)v.transform;
        vr.anchorMin = Vector2.zero;
        vr.anchorMax = Vector2.one;
        vr.offsetMin = vr.offsetMax = Vector2.zero;
        vignette = v.AddComponent<Image>();
        vignette.sprite = VignetteSprite(settings.vignetteWidth);
        vignette.raycastTarget = false;
        vignette.enabled = false;

        GameObject t = new GameObject("Combo", typeof(RectTransform));
        t.transform.SetParent(root.transform, false);
        RectTransform tr = (RectTransform)t.transform;
        tr.anchorMin = tr.anchorMax = new Vector2(1f, 0.62f);
        tr.pivot = new Vector2(1f, 0.5f);
        tr.anchoredPosition = new Vector2(-48f, 0f);
        tr.sizeDelta = new Vector2(360f, 80f);
        tr.localRotation = Quaternion.Euler(0f, 0f, -6f); // 歪着写，像随手记的
        comboText = t.AddComponent<Text>();
        comboText.font = UIFont.Default;
        comboText.fontStyle = FontStyle.Bold;
        comboText.alignment = TextAnchor.MiddleRight;
        comboText.horizontalOverflow = HorizontalWrapMode.Overflow;
        comboText.raycastTarget = false;
        comboText.enabled = false;
    }

    /// <summary>
    /// 屏幕边缘的红色铅笔涂抹：四周向内渐淡，叠一层斜向排线和噪点（白色，颜色由 Image 再染）。
    /// width = 占短边的比例（贴图是正方形，拉伸到全屏后左右稍宽，问题不大）。
    /// </summary>
    static Sprite VignetteSprite(float width)
    {
        const int S = 256;
        Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[S * S];
        System.Random rng = new System.Random(5);
        float w = Mathf.Clamp(width, 0.05f, 0.5f);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S, v = (y + 0.5f) / S;
                float d = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float wob = 0.012f * Mathf.Sin(u * 37f + v * 11f) + 0.01f * Mathf.Sin(v * 29f - u * 17f);
                float edge = Mathf.Clamp01((w + wob - d) / w);
                edge = edge * edge;
                float hatch = 0.65f + 0.35f * Mathf.Sin((x + y) * 0.55f + 2f * Mathf.Sin(y * 0.07f));
                float grain = 0.8f + 0.2f * (float)rng.NextDouble();
                px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(edge * hatch * grain));
            }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
    }
}
