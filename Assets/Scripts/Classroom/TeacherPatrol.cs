using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 老师巡视：每隔一段时间老师会走过来看你的本子。
/// 预警阶段（屏幕一侧出现大阴影、渐渐变暗，中间提示 "TEACHER IS COMING"）之后进入注视阶段（"LOOKING..."），
/// 注视期间玩家移动超过阈值或正在画墨线就会被抓（显示 "CAUGHT!"，每次巡视最多抓一次）。
/// 被抓后老师扔粉笔擦（TeacherStrike，同一物体上自动添加）：本局第 n 次被抓扔 n 个（有上限），次数整局累计，HUD 显示。
/// 敌人照常行动。F2 开关整个系统。在名为 Main 的场景加载时自动创建，无需修改场景文件。
/// </summary>
public class TeacherPatrol : MonoBehaviour
{
    // ---------------- 自动创建（与 InkSystem 相同的做法） ----------------

    const string TargetSceneName = "Main";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        // 先取消再订阅，防止关闭 Domain Reload 时重复订阅
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreate(scene);
    }

    static void TryCreate(Scene scene)
    {
        if (!scene.IsValid() || scene.name != TargetSceneName) return;
        if (FindAnyObjectByType<TeacherPatrol>() != null) return; // 已存在就不重复创建
        GameObject go = new GameObject("TeacherPatrol");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<TeacherPatrol>();
    }

    public static TeacherPatrol Instance { get; private set; }

    // ---------------- 事件（静态，模组可在实例创建前订阅） ----------------

    /// <summary>预警开始（阴影出现）。</summary>
    public static event Action OnPatrolWarning;
    /// <summary>注视开始（此后移动/画线会被抓）。</summary>
    public static event Action OnPatrolLookStart;
    /// <summary>注视结束；参数表示本次是否被抓。巡视被中途关闭时也会触发（若已进入注视）。</summary>
    public static event Action<bool> OnPatrolLookEnd;
    /// <summary>玩家被抓（每次巡视最多一次）。</summary>
    public static event Action OnCaught;

    // ---------------- 可调参数 ----------------

    [Header("开关")]
    [Tooltip("巡视系统是否开启（F2 切换）")]
    public bool patrolEnabled = true;
    public KeyCode toggleKey = KeyCode.F2;

    [Header("节奏（秒，按游戏时间计，暂停时不走）")]
    [Tooltip("开局后这段时间内不会巡视")]
    public float firstPatrolDelay = 30f;
    [Tooltip("两次巡视的最短间隔（从上次巡视结束算起）")]
    public float intervalMin = 25f;
    [Tooltip("两次巡视的最长间隔")]
    public float intervalMax = 45f;
    [Tooltip("预警时长：阴影出现到开始注视")]
    public float warningDuration = 2f;
    [Tooltip("注视时长")]
    public float lookDuration = 1.5f;

    [Header("判定")]
    [Tooltip("移动阈值（单位/秒）：注视期间累计位移 > 阈值 × max(已注视时间, moveMinWindow) 就算被抓")]
    public float moveThresholdPerSecond = 0.6f;
    [Tooltip("计算移动容许量的最短时间窗口（秒），避免注视刚开始时一点点抖动就被抓")]
    public float moveMinWindow = 1f;
    [Tooltip("注视开始后的宽限时间（秒），这段时间内不判定，给松开右键留一点反应余量")]
    public float lookGraceTime = 0.1f;
    [Tooltip("正在画墨线时是否算被抓")]
    public bool catchWhileDrawing = true;
    [Tooltip("旧行为：被抓时直接扣的血（走 PlayerCollider.TakeHit）。只在 TeacherStrike.useStrike 关掉时使用")]
    public int caughtDamage = 1;

    [Header("阴影")]
    [Tooltip("预警结束时的阴影不透明度（预警期间从 0 渐变到此值）")]
    [Range(0f, 1f)] public float warningShadowAlpha = 0.45f;
    [Tooltip("注视期间的阴影不透明度（最暗）")]
    [Range(0f, 1f)] public float lookShadowAlpha = 0.7f;
    [Tooltip("阴影最终覆盖屏幕的比例（从所在边向内）")]
    [Range(0.1f, 1f)] public float shadowCoverage = 0.6f;
    [Tooltip("预警开始时阴影覆盖比例（相对 shadowCoverage），预警期间向内推进")]
    [Range(0f, 1f)] public float shadowStartScale = 0.4f;
    [Tooltip("注视结束后阴影淡出时长（秒）")]
    public float shadowFadeOutDuration = 0.5f;

    [Header("文字（实际显示本地化表 teacher.*；这里的英文只在表里缺 key 时使用，safeText 留空仍表示不显示）")]
    public string warningText = "TEACHER IS COMING";
    public string lookText = "LOOKING...";
    public string caughtText = "CAUGHT!";
    [Tooltip("安全躲过时短暂显示的文字，留空则不显示")]
    public string safeText = "PHEW...";
    [Tooltip("CAUGHT! / PHEW 显示时长（秒）")]
    public float resultTextDuration = 1.2f;
    public int centerFontSize = 72;
    public Color warningTextColor = new Color(1f, 0.92f, 0.55f, 1f);
    public Color lookTextColor = Color.white;
    public Color caughtTextColor = new Color(1f, 0.25f, 0.2f, 1f);
    public Color safeTextColor = new Color(0.7f, 1f, 0.7f, 1f);

    [Header("界面（uGUI，按参考分辨率缩放）")]
    public Vector2 hudReferenceResolution = new Vector2(1920f, 1080f);
    public int hudSortingOrder = 60;
    [Tooltip("状态文字的锚点角：0 左下 1 右下 2 左上 3 右上")]
    [Range(0, 3)] public int statusCorner = 1;
    [Tooltip("状态文字离角落的偏移（参考分辨率下的像素）")]
    public Vector2 statusOffset = new Vector2(28f, 24f);
    public int statusFontSize = 30;
    public Color statusTextColor = new Color(0.08f, 0.12f, 0.38f, 1f);
    [Tooltip("在状态文字上方显示本局被抓次数和下次会扔几个粉笔擦")]
    public bool showCaughtCount = true;
    public int caughtCountFontSize = 26;
    public Color caughtCountColor = new Color(0.75f, 0.15f, 0.12f, 1f);
    [Tooltip("已停用：运行时 UI 统一用 Unity 自带 LegacyRuntime 字体（UIFont）")]
    public Font hudFont;
    public string fontName = "MEllybO0_fONt";

    // ---------------- 状态 ----------------

    public enum Phase { Idle, Warning, Looking }

    public Phase CurrentPhase { get { return phase; } }
    /// <summary>是否处于巡视中（预警或注视）。</summary>
    public bool IsPatrolling { get { return phase != Phase.Idle; } }
    public bool IsLooking { get { return phase == Phase.Looking; } }
    /// <summary>F2 开关状态。</summary>
    public bool IsEnabled { get { return patrolEnabled; } }
    /// <summary>是否被其他系统（如 Boss 战）挂起。</summary>
    public bool IsSuspended { get { return suspendCount > 0; } }
    /// <summary>本局被抓的次数（整局累计，翻页不清零；重开一局时随场景重新创建而归零）。</summary>
    public int CaughtCount { get { return caughtCount; } }
    /// <summary>下次被抓会扔几个粉笔擦。</summary>
    public int NextStrikeCount { get { return strike != null ? Mathf.Clamp(caughtCount + 1, 1, Mathf.Max(1, strike.maxStrikes)) : 1; } }
    /// <summary>距离下次巡视的剩余秒数（Idle 时有效）。</summary>
    public float TimeUntilNextPatrol { get { return Mathf.Max(0f, cooldown); } }

    Phase phase = Phase.Idle;
    float cooldown;          // Idle 时距下次巡视的剩余时间
    float phaseTimer;        // 当前阶段已经过的时间
    bool caughtThisPatrol;
    float movedDistance;     // 注视期间累计位移
    Vector3 lastPlayerPos;
    bool hasLastPlayerPos;
    int resyncFrames; // 暂停恢复后的几帧只记录位置、不累计位移
    int suspendCount;
    int caughtCount;
    TeacherStrike strike;
    bool runEnded;
    bool lastActive;         // 上一帧是否处于"开启且未挂起"

    Transform player;
    bool hadPlayer;
    GameController gameController;
    bool searchedController;

    // 界面
    RawImage shadowImage;
    RectTransform shadowRect;
    Text centerText;
    Outline centerOutline;
    Text statusText;
    string lastStatus;
    Text countText;
    string lastCount;
    int shadowEdge;          // 0 左 1 右 2 上 3 下
    float shadowAlpha;       // 当前显示的阴影不透明度
    float resultTimer;       // 结果文字剩余显示时间
    Texture2D gradH, gradV;

    // ---------------- 公开接口 ----------------

    /// <summary>开关巡视系统（等同 F2）。关闭时会中止正在进行的巡视。</summary>
    public void SetEnabled(bool on)
    {
        patrolEnabled = on;
    }

    /// <summary>挂起巡视（如 Boss 战期间）。可嵌套调用，需与 Resume 成对使用；与 F2 开关互不影响。</summary>
    public void Suspend()
    {
        suspendCount++;
        // 挂起时（Boss 出场前 / Boss 战）已排队、还没落地的粉笔擦一并取消；正在进行的张望在 Update 里中止
        if (strike != null) strike.CancelAll();
    }

    /// <summary>解除一次挂起。</summary>
    public void Resume()
    {
        if (suspendCount > 0) suspendCount--;
    }

    // ---------------- 生命周期 ----------------

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        strike = GetComponent<TeacherStrike>();
        if (strike == null) strike = gameObject.AddComponent<TeacherStrike>();
        cooldown = NextFirstCooldown();
        lastActive = patrolEnabled;
        BuildUI();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (gradH != null) Destroy(gradH);
        if (gradV != null) Destroy(gradV);
    }

    float NextFirstCooldown()
    {
        // 开局前 firstPatrolDelay 秒内不巡视；之后按随机间隔
        return Mathf.Max(firstPatrolDelay, RandomInterval());
    }

    float RandomInterval()
    {
        float a = Mathf.Max(0f, intervalMin);
        float b = Mathf.Max(a, intervalMax);
        return UnityEngine.Random.Range(a, b);
    }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey))
            patrolEnabled = !patrolEnabled;

        if (!runEnded && CheckRunEnded())
        {
            runEnded = true;
            AbortPatrol();
            if (strike != null) strike.CancelAll();
        }

        bool active = patrolEnabled && suspendCount == 0 && !runEnded;
        if (!active && phase != Phase.Idle) AbortPatrol();
        if (active && !lastActive)
            cooldown = Mathf.Max(cooldown, RandomInterval()); // 重新开启后按完整间隔重新计时，不立即巡视
        lastActive = active;

        float dt = Time.deltaTime; // timeScale = 0 时为 0，暂停自然不计时
        bool paused = Time.timeScale <= 0f;

        // 暂停 / 选卡 / 课间时飞船不动，恢复的那一帧会直接跳到鼠标位置（鼠标可能停在 Resume 按钮上）：
        // 这一跳不算玩家在动，恢复后先重新记录位置再开始累计位移（Update 顺序不定，留两帧）
        if (paused) { hasLastPlayerPos = false; resyncFrames = 2; }

        if (active && !paused) Tick(dt);

        UpdateVisuals(dt);
        UpdateStatus();
    }

    void Tick(float dt)
    {
        switch (phase)
        {
            case Phase.Idle:
                cooldown -= dt;
                if (cooldown <= 0f) StartWarning();
                break;

            case Phase.Warning:
                phaseTimer += dt;
                if (phaseTimer >= warningDuration) StartLook();
                break;

            case Phase.Looking:
                phaseTimer += dt;
                CheckCaught();
                if (phaseTimer >= lookDuration) EndLook();
                break;
        }
    }

    void StartWarning()
    {
        phase = Phase.Warning;
        phaseTimer = 0f;
        caughtThisPatrol = false;
        resultTimer = 0f;
        shadowEdge = UnityEngine.Random.Range(0, 4);
        ApplyShadowEdge();
        SetCenterText(Loc.Get("teacher.warning", warningText), warningTextColor);
        Raise(OnPatrolWarning);
    }

    void StartLook()
    {
        phase = Phase.Looking;
        phaseTimer = 0f;
        movedDistance = 0f;
        hasLastPlayerPos = false;
        SetCenterText(Loc.Get("teacher.looking", lookText), lookTextColor);
        Raise(OnPatrolLookStart);
    }

    void EndLook()
    {
        bool caught = caughtThisPatrol;
        phase = Phase.Idle;
        phaseTimer = 0f;
        cooldown = RandomInterval();
        if (!caught)
        {
            if (!string.IsNullOrEmpty(safeText))
            {
                SetCenterText(Loc.Get("teacher.safe", safeText), safeTextColor);
                resultTimer = resultTextDuration;
            }
            else SetCenterText("", lookTextColor);
        }
        else
        {
            // 被抓：CAUGHT! 在注视结束后至少再停留一会儿
            resultTimer = Mathf.Max(resultTimer, resultTextDuration * 0.5f);
        }
        RaiseLookEnd(caught);
    }

    /// <summary>中止正在进行的巡视（关闭、挂起或本局结束时），立即隐藏界面。</summary>
    void AbortPatrol()
    {
        if (phase == Phase.Idle) return;
        bool wasLooking = phase == Phase.Looking;
        phase = Phase.Idle;
        phaseTimer = 0f;
        cooldown = RandomInterval();
        resultTimer = 0f;
        shadowAlpha = 0f;
        SetCenterText("", lookTextColor);
        if (wasLooking) RaiseLookEnd(caughtThisPatrol);
    }

    void CheckCaught()
    {
        Transform p = FindPlayer();
        if (p == null) return;

        // 累计位移（不是瞬时速度）
        Vector3 pos = p.position;
        // 飞船被胶水拖慢 / 正在追上鼠标时，按"鼠标想去的位置"算移动：追赶产生的位移不算玩家在动；切换时重新取起点
        if (p != lagSource) { lagSource = p; lagCtrl = p.GetComponent<PlayerController>(); }
        bool lag = lagCtrl != null && lagCtrl.IsLagging;
        if (lag != wasLagging) { wasLagging = lag; hasLastPlayerPos = false; }
        if (lag) pos = lagCtrl.IntendedPosition;
        if (resyncFrames > 0)
        {
            resyncFrames--;
            hasLastPlayerPos = false;
        }
        if (hasLastPlayerPos)
            movedDistance += Vector2.Distance(pos, lastPlayerPos);
        lastPlayerPos = pos;
        hasLastPlayerPos = true;

        if (caughtThisPatrol || phaseTimer < lookGraceTime) return;

        float allowance = moveThresholdPerSecond * Mathf.Max(phaseTimer, moveMinWindow);
        bool moved = movedDistance > allowance;
        bool drawing = catchWhileDrawing && InkSystem.Instance != null && InkSystem.Instance.inkEnabled && InkSystem.Instance.IsDrawing;
        if (moved || drawing) Caught();
    }

    Transform lagSource;
    PlayerController lagCtrl;
    bool wasLagging;

    void Caught()
    {
        caughtThisPatrol = true;
        caughtCount++;
        if (strike != null && strike.useStrike)
        {
            strike.Launch(caughtCount, shadowEdge); // 第 n 次被抓扔 n 个（TeacherStrike 里限制上限）
        }
        else
        {
            PlayerCollider pc = FindPlayerCollider();
            if (pc != null && caughtDamage > 0) pc.TakeHit(caughtDamage, "Teacher"); // 旧行为，遵守受击无敌
        }
        SetCenterText(Loc.Get("teacher.caught", caughtText), caughtTextColor);
        resultTimer = resultTextDuration;
        Raise(OnCaught);
    }

    /// <summary>调试面板（T19）：模拟被抓并扔 strikes 个粉笔擦（1~5，不改变被抓次数的规则上限）。</summary>
    public void DebugCatchStrikes(int strikes)
    {
        if (runEnded) return;
        caughtCount++;
        if (strike != null) strike.Launch(Mathf.Clamp(strikes, 1, Mathf.Max(1, strike.maxStrikes)), UnityEngine.Random.Range(0, 4));
    }

    /// <summary>调试面板（T19）：老师现在就开始巡视（预警 → 张望）；挂起或已在巡视时无效。</summary>
    public void DebugLookNow()
    {
        if (runEnded || phase != Phase.Idle || IsSuspended) return;
        StartWarning();
    }

    /// <summary>调试（TeacherStrike.debugKey）：模拟一次被抓，只加次数并扔粉笔擦，不发事件、不显示文字。</summary>
    public void DebugCatch()
    {
        if (runEnded) return;
        caughtCount++;
        if (strike != null) strike.Launch(caughtCount, UnityEngine.Random.Range(0, 4));
        Debug.Log("[TeacherPatrol] Debug catch #" + caughtCount);
    }

    void Raise(Action e)
    {
        if (e == null) return;
        try { e(); }
        catch (Exception ex) { Debug.LogException(ex); }
    }

    void RaiseLookEnd(bool caught)
    {
        if (OnPatrolLookEnd == null) return;
        try { OnPatrolLookEnd(caught); }
        catch (Exception ex) { Debug.LogException(ex); }
    }

    // ---------------- 查找玩家 / 本局结束 ----------------

    Transform FindPlayer()
    {
        if (player == null)
        {
            Transform t = TargetService.PlayerTransform;
            if (t != null)
            {
                player = t;
                hadPlayer = true;
            }
        }
        return player;
    }

    PlayerCollider FindPlayerCollider()
    {
        Transform p = FindPlayer();
        if (p == null) return null;
        PlayerCollider pc = p.GetComponentInChildren<PlayerCollider>();
        return pc != null ? pc : FindAnyObjectByType<PlayerCollider>();
    }

    bool CheckRunEnded()
    {
        // 飞船出现过又没了 = 玩家死亡
        FindPlayer();
        if (hadPlayer && player == null) return true;
        if (gameController == null && !searchedController)
        {
            gameController = TargetService.GameController;
            searchedController = gameController != null || Time.timeSinceLevelLoad > 2f; // 开局后仍找不到就不再每帧找
        }
        if (gameController != null && gameController.endPanel != null && gameController.endPanel.activeInHierarchy) return true;
        return false;
    }

    // ---------------- 界面 ----------------

    void BuildUI()
    {
        GameObject go = new GameObject("TeacherPatrolHud");
        go.transform.SetParent(transform, false);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = hudSortingOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = hudReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        // 不加 GraphicRaycaster：不拦截鼠标

        Font font = FindFont();
        gradH = MakeGradient(true);
        gradV = MakeGradient(false);

        // 阴影
        shadowRect = NewRect("Shadow", go.transform);
        shadowImage = shadowRect.gameObject.AddComponent<RawImage>();
        shadowImage.raycastTarget = false;
        shadowImage.color = new Color(0f, 0f, 0f, 0f);
        shadowRect.gameObject.SetActive(false);

        // 中间文字
        RectTransform ct = NewRect("CenterText", go.transform);
        ct.anchorMin = ct.anchorMax = new Vector2(0.5f, 0.5f);
        ct.pivot = new Vector2(0.5f, 0.5f);
        ct.anchoredPosition = new Vector2(0f, 120f);
        ct.sizeDelta = new Vector2(1600f, centerFontSize * 1.6f);
        centerText = ct.gameObject.AddComponent<Text>();
        centerText.font = font;
        centerText.fontSize = centerFontSize;
        centerText.alignment = TextAnchor.MiddleCenter;
        centerText.horizontalOverflow = HorizontalWrapMode.Overflow;
        centerText.verticalOverflow = VerticalWrapMode.Overflow;
        centerText.raycastTarget = false;
        centerText.text = "";
        centerOutline = ct.gameObject.AddComponent<Outline>();
        centerOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        centerOutline.effectDistance = new Vector2(3f, -3f);

        // 角落状态文字
        RectTransform st = NewRect("Status", go.transform);
        bool right = statusCorner == 1 || statusCorner == 3;
        bool top = statusCorner >= 2;
        Vector2 a = new Vector2(right ? 1f : 0f, top ? 1f : 0f);
        st.anchorMin = st.anchorMax = a;
        st.pivot = a;
        st.anchoredPosition = new Vector2(right ? -statusOffset.x : statusOffset.x, top ? -statusOffset.y : statusOffset.y);
        st.sizeDelta = new Vector2(600f, statusFontSize + 8f);
        statusText = st.gameObject.AddComponent<Text>();
        statusText.font = font;
        statusText.fontSize = statusFontSize;
        statusText.alignment = right ? (top ? TextAnchor.UpperRight : TextAnchor.LowerRight) : (top ? TextAnchor.UpperLeft : TextAnchor.LowerLeft);
        statusText.horizontalOverflow = HorizontalWrapMode.Overflow;
        statusText.verticalOverflow = VerticalWrapMode.Overflow;
        statusText.color = statusTextColor;
        statusText.raycastTarget = false;
        Outline so = st.gameObject.AddComponent<Outline>();
        so.effectColor = new Color(1f, 1f, 1f, 0.55f);
        so.effectDistance = new Vector2(1.5f, -1.5f);

        // 被抓次数（状态文字上方 / 下方，远离屏幕边的一侧）
        RectTransform cr = NewRect("CaughtCount", go.transform);
        cr.anchorMin = cr.anchorMax = a;
        cr.pivot = a;
        float gap = statusFontSize + 10f;
        cr.anchoredPosition = st.anchoredPosition + new Vector2(0f, top ? -gap : gap);
        cr.sizeDelta = new Vector2(700f, caughtCountFontSize + 8f);
        countText = cr.gameObject.AddComponent<Text>();
        countText.font = font;
        countText.fontSize = caughtCountFontSize;
        countText.alignment = statusText.alignment;
        countText.horizontalOverflow = HorizontalWrapMode.Overflow;
        countText.verticalOverflow = VerticalWrapMode.Overflow;
        countText.color = caughtCountColor;
        countText.raycastTarget = false;
        Outline co = cr.gameObject.AddComponent<Outline>();
        co.effectColor = new Color(1f, 1f, 1f, 0.55f);
        co.effectDistance = new Vector2(1.5f, -1.5f);
    }

    // 运行时 UI 统一用 Unity 自带字体（见 UIFont）；hudFont / fontName 已不再使用，保留字段只为兼容场景里的序列化数据
    Font FindFont()
    {
        return UIFont.Default;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    /// <summary>生成黑色渐变纹理：坐标 0 处最黑，1 处透明（平滑曲线）。horizontal=true 沿 x 变化。</summary>
    static Texture2D MakeGradient(bool horizontal)
    {
        const int n = 128;
        Texture2D tex = new Texture2D(horizontal ? n : 1, horizontal ? 1 : n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            float a = 1f - Mathf.SmoothStep(0f, 1f, t);
            a *= a; // 靠边更浓，向内更快变淡
            Color c = new Color(0f, 0f, 0f, a);
            if (horizontal) tex.SetPixel(i, 0, c); else tex.SetPixel(0, i, c);
        }
        tex.Apply();
        return tex;
    }

    /// <summary>根据阴影所在的边设置纹理方向（通过翻转 uvRect）。</summary>
    void ApplyShadowEdge()
    {
        bool horizontal = shadowEdge <= 1;
        shadowImage.texture = horizontal ? gradH : gradV;
        switch (shadowEdge)
        {
            case 0: shadowImage.uvRect = new Rect(0f, 0f, 1f, 1f); break;   // 左：x=0 最黑
            case 1: shadowImage.uvRect = new Rect(1f, 0f, -1f, 1f); break;  // 右：翻转
            case 2: shadowImage.uvRect = new Rect(0f, 1f, 1f, -1f); break;  // 上：翻转
            default: shadowImage.uvRect = new Rect(0f, 0f, 1f, 1f); break;  // 下：y=0 最黑
        }
        SetShadowCoverage(shadowCoverage * shadowStartScale);
    }

    void SetShadowCoverage(float c)
    {
        c = Mathf.Clamp01(c);
        switch (shadowEdge)
        {
            case 0: shadowRect.anchorMin = new Vector2(0f, 0f); shadowRect.anchorMax = new Vector2(c, 1f); break;
            case 1: shadowRect.anchorMin = new Vector2(1f - c, 0f); shadowRect.anchorMax = new Vector2(1f, 1f); break;
            case 2: shadowRect.anchorMin = new Vector2(0f, 1f - c); shadowRect.anchorMax = new Vector2(1f, 1f); break;
            default: shadowRect.anchorMin = new Vector2(0f, 0f); shadowRect.anchorMax = new Vector2(1f, c); break;
        }
        shadowRect.offsetMin = shadowRect.offsetMax = Vector2.zero;
    }

    void SetCenterText(string s, Color c)
    {
        centerText.text = s;
        centerText.color = c;
        centerText.rectTransform.localScale = Vector3.one;
    }

    void UpdateVisuals(float dt)
    {
        if (shadowImage == null) return;

        switch (phase)
        {
            case Phase.Warning:
            {
                float t = warningDuration > 0f ? Mathf.Clamp01(phaseTimer / warningDuration) : 1f;
                float e = Mathf.SmoothStep(0f, 1f, t);
                shadowAlpha = warningShadowAlpha * e;
                SetShadowCoverage(shadowCoverage * Mathf.Lerp(shadowStartScale, 1f, e));
                // 预警文字轻微脉动，越接近注视越快
                float pulse = 1f + 0.06f * Mathf.Sin(phaseTimer * Mathf.Lerp(6f, 16f, t));
                centerText.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
                break;
            }
            case Phase.Looking:
                shadowAlpha = lookShadowAlpha;
                SetShadowCoverage(shadowCoverage);
                if (caughtThisPatrol)
                {
                    // 被抓：文字放大回弹
                    float k = 1f + 0.25f * Mathf.Clamp01(resultTimer / Mathf.Max(0.01f, resultTextDuration));
                    centerText.rectTransform.localScale = new Vector3(k, k, 1f);
                }
                break;
            default:
                // 淡出阴影
                float fade = shadowFadeOutDuration > 0f ? lookShadowAlpha / shadowFadeOutDuration : 999f;
                shadowAlpha = Mathf.MoveTowards(shadowAlpha, 0f, fade * dt);
                break;
        }

        // 结果文字（CAUGHT! / PHEW）计时
        if (resultTimer > 0f)
        {
            resultTimer -= dt;
            if (resultTimer <= 0f && phase == Phase.Idle) SetCenterText("", lookTextColor);
        }

        bool show = shadowAlpha > 0.001f;
        if (shadowRect.gameObject.activeSelf != show) shadowRect.gameObject.SetActive(show);
        if (show) shadowImage.color = new Color(0f, 0f, 0f, shadowAlpha);
    }

    void UpdateStatus()
    {
        if (statusText == null) return;
        string s;
        if (!patrolEnabled) s = Loc.Get("teacher.status.off");
        else if (suspendCount > 0) s = Loc.Get("teacher.status.away");
        else if (phase == Phase.Looking) s = Loc.Get("teacher.status.looking");
        else if (phase == Phase.Warning) s = Loc.Get("teacher.status.coming");
        else s = Loc.Get("teacher.status.on");
        if (s != lastStatus)
        {
            statusText.text = s;
            lastStatus = s;
        }

        if (countText != null)
        {
            bool show = showCaughtCount && patrolEnabled && strike != null && strike.useStrike;
            string c = show ? Loc.Format("teacher.caught_count", caughtCount, NextStrikeCount) : "";
            if (c != lastCount)
            {
                countText.text = c;
                lastCount = c;
            }
        }
    }
}
