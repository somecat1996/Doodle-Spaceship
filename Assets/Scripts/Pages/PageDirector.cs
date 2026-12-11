using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 纸页结构："一张纸 = 一关，纸页末尾出 Boss"。一局共 pages.Length 页（默认 4 页）。
///
/// 每页流程：
///  普通阶段（normalDuration 秒，默认 150）：沿用 SpawnDirector 刷怪，开页时按本页参数重建刷怪调度；
///  清场阶段：停止刷普通怪，等场上 BasicEnemy 清空（或 clearTimeout 秒后强制清掉）；
///  Boss 阶段：按 PageConfig.bossId 通过 BossRegistry 生成本页 Boss（默认第 2 页 Inkling，第 3 页 Pencil Carrier，其余 Eraser King；
///            Eraser King 血量 = bossBaseHealth × (1 + bossHealthGrowthPerPage × 页序号)），挂起老师巡视；
///  课间：Boss 死后 "PAGE CLEAR!" 停顿结束，先暂停进入课间（Intermission："BREAK TIME"，从 3 个节点里选 1 个），
///        选完（以及 Desk Mate 给的额外选卡选完）才发 PageTurnStarted、开始卷页；最后一页不出课间。
///  翻页：Boss 死后短暂停顿，纸从右侧盖上 → 清墨线、子弹、残余敌人 → 显示 "PAGE n" → 纸翻走 → 下一页。
///  最后一页的 Boss 死后显示 "CLASS DISMISSED!"，然后调用 GameController.End() 进结算。
///
/// 运行时在 Main 场景自动创建（与 TeacherPatrol 相同的方式），不改场景。
/// 调试（普通阶段/清场阶段可用）：F4 直接跳到本页 Boss；
///   Shift+F4 跳到 debugJumpPageNumbers 里的下一页 Boss（默认第 2、3 页轮流，第一次是第 2 页；轮到哪页在整个游戏运行期间记住，Restart 不重置）；
///   Shift+1~9 直接跳到第 n 页的 Boss（超出页数时忽略）。
///
/// 铅笔屑（局内经验掉落）翻页时不清除：它们是玩家已经挣到的经验，留在场上可以继续拾取；
/// 而且 Run/ 的逻辑不能改，直接销毁会让 RunManager 的计数（shavingsAlive）对不上。
/// </summary>
public class PageDirector : MonoBehaviour
{
    const string TargetSceneName = "Main";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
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
        if (FindAnyObjectByType<PageDirector>() != null) return;
        GameObject go = new GameObject("PageDirector");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<PageDirector>();
    }

    public static PageDirector Instance { get; private set; }

    public enum PagePhase { Starting, Normal, Clearing, Boss, Turning, Finished }

    // ---------------- 事件（只通知，不影响流程；视觉层 Assets/Scripts/Visual/ 订阅） ----------------

    /// <summary>新的一页开始（BeginPage 末尾），参数 = 页序号（从 0 开始）。</summary>
    public static event System.Action<int> PageStarted;
    /// <summary>翻页开始（"PAGE CLEAR!" 停顿结束、纸开始盖上之前；最后一页不发），参数 = 当前页序号。</summary>
    public static event System.Action<int> PageTurnStarted;
    /// <summary>纸已盖满并清完场（墨线、子弹、残余敌人），参数 = 下一页序号。</summary>
    public static event System.Action<int> PageCleared;

    // ---------------- 可调参数 ----------------

    [Header("纸页")]
    [Tooltip("每页的难度参数；数组长度 = 页数")]
    public PageConfig[] pages = PageConfig.CreateDefaults();
    [Tooltip("普通阶段结束后，最多等多少秒场上敌人自然清空，超时强制清场（秒）")]
    public float clearTimeout = 10f;
    [Tooltip("调试：直接跳到本页 Boss")]
    public KeyCode debugBossKey = KeyCode.F4;
    [Tooltip("调试：Shift + debugBossKey 每按一次，按顺序轮流跳到这些页（从 1 开始）的 Boss")]
    public int[] debugJumpPageNumbers = { 2, 3 };
    [Tooltip("调试：Shift + 数字键 1~9 直接跳到第 n 页的 Boss")]
    public bool debugShiftNumberJump = true;

    // Shift+F4 轮到 debugJumpPageNumbers 的第几项（静态：Restart 重新加载场景后继续轮）
    static int debugJumpCycle;

    [Header("Boss（通用）")]
    [Tooltip("第 1 页 Boss 血量（Eraser King 用；各 Boss 自己决定是否按页放大）")]
    public int bossBaseHealth = 40;
    [Tooltip("每往后一页 Boss 血量增加的比例（0.3 = 每页 +30%，按第 1 页血量线性增加）")]
    public float bossHealthGrowthPerPage = 0.3f;
    [Tooltip("横扫范围 = GameController.endRange 向内收缩这么多（世界单位）")]
    public float bossSweepMargin = 1f;
    [Tooltip("Boss 从屏幕上沿外多远处入场")]
    public float bossEntryOffset = 1.5f;

    [Header("Boss：Eraser King")]
    [Tooltip("用作 Boss 外观的预制体名称（在 GameController.enemyList 里按名称查找）")]
    public string bossPrefabName = "Eraser";
    [Tooltip("Boss 召唤的小怪预制体名称（在 enemyList 里查找）")]
    public string summonPrefabName = "BallShooter";
    [Tooltip("Boss 相对原预制体的放大倍数")]
    public float bossScaleMultiplier = 3f;

    [Header("第 4 页新内容（默认打开，由 Page4Options.DefaultXxx 决定；这里勾上只是额外强制打开）")]
    [Tooltip("强制打开：第 4 页的 Boss 换成红笔阅卷老师（T29）。默认已由 Page4Options 打开，保持不勾，调试面板才能关掉")]
    public bool useRedPenBoss = false;
    [Tooltip("强制打开：涂改带小车、选择题方框加入第 4 页的刷怪表（T30）。默认已由 Page4Options 打开，保持不勾，调试面板才能关掉")]
    public bool usePage4Enemies = false;

    [Header("老师")]
    [Tooltip("普通阶段剩余不到这么多秒时挂起老师巡视（不再开始新的张望，已排队的粉笔擦取消），直到 Boss 战结束翻页后恢复。0 = 清场阶段开始时才挂起")]
    public float teacherQuietBeforeBoss = 8f;

    [Header("翻页")]
    [Tooltip("Boss 死后停顿多久再翻页（秒）")]
    public float pageClearPause = 1.5f;
    public float turnInDuration = 0.6f;
    [Tooltip("纸盖满后显示 \"PAGE n\" 的时间（秒）")]
    public float pageHoldDuration = 1.2f;
    public float turnOutDuration = 0.6f;
    [Tooltip("最后一页通关后显示 CLASS DISMISSED! 的时间（秒），之后进结算")]
    public float finalBannerDuration = 2.5f;

    [Header("HUD")]
    public int pageLabelFontSize = 30;
    public Vector2 pageLabelOffset = new Vector2(0f, -58f);
    public int bossNameFontSize = 30;
    public Vector2 bossBarOffset = new Vector2(0f, -96f);
    public Vector2 bossBarSize = new Vector2(720f, 24f);
    public Color bossBarColor = new Color(0.85f, 0.2f, 0.3f, 1f);
    public Color bossBarEnragedColor = new Color(1f, 0.5f, 0.1f, 1f);
    public int bannerFontSize = 96;
    public Color textColor = new Color(0.1f, 0.12f, 0.35f, 1f);
    public Color bannerColor = new Color(0.1f, 0.12f, 0.35f, 1f);
    public Color bossBannerColor = new Color(0.8f, 0.15f, 0.2f, 1f);
    public Color paperColor = new Color(0.98f, 0.97f, 0.92f, 1f);
    public Color paperLineColor = new Color(0.55f, 0.7f, 0.9f, 0.6f);
    public Color paperMarginColor = new Color(0.9f, 0.35f, 0.35f, 0.7f);

    // ---------------- 状态 ----------------

    public PagePhase Phase { get; private set; }
    /// <summary>当前页序号（从 0 开始）。</summary>
    public int PageIndex { get; private set; }
    public int PageNumber { get { return PageIndex + 1; } }
    public int PageCount { get { return pages != null && pages.Length > 0 ? pages.Length : 1; } }
    public float PhaseTimeLeft { get; private set; }
    public PageBoss Boss { get { return boss; } }
    /// <summary>是否正在课间选择（Phase 仍是 Turning）。</summary>
    public bool InBreak { get { return intermission != null && intermission.IsOpen; } }

    GameController gc;
    PageHud hud;
    PageBoss boss;
    Intermission intermission;     // 课间选路（同一物体上）
    float clearTimer;
    float clearCheckTimer;
    bool teacherSuspended;
    bool stopped;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (pages == null || pages.Length == 0) pages = PageConfig.CreateDefaults();
        Phase = PagePhase.Starting;
        // 敌人按页加血 + 精英词缀、课间选路：挂在同一物体上（Awake 里加，赶在第一只敌人生成之前）
        if (GetComponent<EnemyPageScaling>() == null) gameObject.AddComponent<EnemyPageScaling>();
        intermission = GetComponent<Intermission>();
        if (intermission == null) intermission = gameObject.AddComponent<Intermission>();
    }

    IEnumerator Start()
    {
        hud = PageHud.Create(this);
        // 等 GameController.Start 跑完（它在 Start 里合并 enemyList 并初始化刷怪）
        while (TargetService.GameController == null) yield return null;
        yield return null;
        gc = TargetService.GameController;
        BeginPage(0);
    }

    void OnDestroy()
    {
        ResumeTeacher();
        if (hud != null) Destroy(hud.gameObject);
        if (Instance == this) Instance = null;
    }

    // ---------------- 主循环 ----------------

    void Update()
    {
        if (Phase == PagePhase.Starting || stopped) return;

        if (gc == null || gc.IsEnded)
        {
            // 玩家死亡（或其他原因）结束：停止纸页流程
            stopped = true;
            StopAllCoroutines();
            if (gc != null) gc.SpawningEnabled = false;
            hud.HideBoss();
            hud.HideBanner(); // 翻页途中死亡时 "PAGE n" 横幅别挡住结算面板
            hud.SetCover(0f, 0f);
            ResumeTeacher();
            return;
        }

        if (Time.timeScale > 0f && !gc.IsPaused)
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(debugBossKey))
            {
                if (shift) DebugCycleJump();
                else JumpToBoss();
            }
            else if (shift && debugShiftNumberJump)
            {
                for (int n = 1; n <= 9; n++)
                {
                    if (!Input.GetKeyDown(KeyCode.Alpha0 + n) && !Input.GetKeyDown(KeyCode.Keypad0 + n)) continue;
                    if (n <= PageCount) JumpToPageBoss(n - 1);
                    break;
                }
            }
        }

        float dt = Time.deltaTime;
        switch (Phase)
        {
            case PagePhase.Normal:
                PhaseTimeLeft -= dt;
                // Boss 出场前一段时间老师不巡视（Lin 12-05 决定：免得 Boss 入场时板擦还在落）
                if (PhaseTimeLeft <= Mathf.Max(0f, teacherQuietBeforeBoss)) SuspendTeacher();
                if (PhaseTimeLeft <= 0f)
                {
                    PhaseTimeLeft = 0f;
                    EnterClearing();
                }
                break;

            case PagePhase.Clearing:
                clearTimer += dt;
                clearCheckTimer -= dt;
                if (clearTimer >= clearTimeout)
                {
                    ForceClearEnemies();
                    StartBoss();
                }
                else if (clearCheckTimer <= 0f)
                {
                    clearCheckTimer = 0.25f;
                    if (FindObjectsByType<BasicEnemy>(FindObjectsSortMode.None).Length == 0)
                        StartBoss();
                }
                break;

            case PagePhase.Boss:
                if (boss != null)
                    hud.UpdateBoss(Loc.BossName(boss), boss.HealthRatio, boss.Enraged);
                else
                    OnBossDefeated(null); // 意外被销毁时也翻页，避免卡关
                break;
        }

        hud.SetPageLabel(BuildLabel());
    }

    string BuildLabel()
    {
        string page = Loc.Format("page.n", PageNumber);
        switch (Phase)
        {
            case PagePhase.Normal:
                int t = Mathf.CeilToInt(Mathf.Max(0f, PhaseTimeLeft));
                return page + " | " + (t / 60) + ":" + (t % 60).ToString("00");
            case PagePhase.Clearing: return page + " | " + Loc.Get("page.boss_incoming");
            case PagePhase.Boss: return page + " | " + Loc.Get("page.boss");
            case PagePhase.Turning: return page + " | " + Loc.Get(InBreak ? "page.break" : "page.clear");
            case PagePhase.Finished: return Loc.Get("page.dismissed");
            default: return page;
        }
    }

    // ---------------- 阶段切换 ----------------

    void BeginPage(int index)
    {
        PageIndex = Mathf.Clamp(index, 0, PageCount - 1);
        PageConfig cfg = pages[PageIndex] ?? new PageConfig();
        Phase = PagePhase.Normal;
        PhaseTimeLeft = Mathf.Max(0f, cfg.normalDuration);
        SpawnSettings spawn = cfg.BuildSpawnSettings(gc.spawnSettings, PageIndex); // 按页过滤第三批敌人（T13）
        float interval = cfg.intervalScale;
        if (intermission != null) intermission.ApplyToPage(PageIndex, spawn, ref interval); // 课间的"下一页"修正
        gc.RestartSpawner(spawn, interval);
        hud.ShowBanner(Loc.Format("page.n", PageNumber), 1.6f, bannerColor);
        if (PageStarted != null) PageStarted(PageIndex);
    }

    void EnterClearing()
    {
        Phase = PagePhase.Clearing;
        clearTimer = 0f;
        clearCheckTimer = 0f;
        gc.SpawningEnabled = false;
        gc.ShowSpawnerIdle();
        SuspendTeacher(); // 清场阶段起老师就不巡视（F4 / Shift+数字跳 Boss 也会走这里）
        hud.ShowBanner(Loc.Get("banner.boss_incoming"), 2f, bossBannerColor);
    }

    /// <summary>调试（F4）：跳过本页剩余普通阶段和清场等待，立刻出 Boss。</summary>
    public void JumpToBoss()
    {
        if (Phase == PagePhase.Normal) EnterClearing();
        if (Phase != PagePhase.Clearing) return;
        ForceClearEnemies();
        StartBoss();
    }

    /// <summary>
    /// 调试（Shift+F4）：直接跳到第 pageIndex 页（从 0 开始）的 Boss。换页时先清掉墨线、子弹和敌人；
    /// 击败后照常翻到下一页。只在普通阶段/清场阶段有效。
    /// </summary>
    public void JumpToPageBoss(int pageIndex)
    {
        if (Phase != PagePhase.Normal && Phase != PagePhase.Clearing) return;
        pageIndex = Mathf.Clamp(pageIndex, 0, PageCount - 1);
        if (Phase == PagePhase.Normal) EnterClearing();
        if (pageIndex != PageIndex)
        {
            ClearPage();
            PageIndex = pageIndex;
        }
        ForceClearEnemies();
        StartBoss();
    }

    /// <summary>调试（Shift+F4）：轮流跳到 debugJumpPageNumbers 里的下一页 Boss；跳转失败（不在普通/清场阶段）时不前进。</summary>
    void DebugCycleJump()
    {
        if (debugJumpPageNumbers == null || debugJumpPageNumbers.Length == 0) return;
        if (Phase != PagePhase.Normal && Phase != PagePhase.Clearing) return;
        int i = ((debugJumpCycle % debugJumpPageNumbers.Length) + debugJumpPageNumbers.Length) % debugJumpPageNumbers.Length;
        debugJumpCycle = i + 1;
        JumpToPageBoss(debugJumpPageNumbers[i] - 1);
    }

    void StartBoss(string overrideId = null)
    {
        Phase = PagePhase.Boss;
        SuspendTeacher();

        Rect area = EnemyArea();
        Rect sweep = Rect.MinMaxRect(area.xMin + bossSweepMargin, area.yMin + bossSweepMargin,
                                     area.xMax - bossSweepMargin, area.yMax - bossSweepMargin);
        if (sweep.width <= 0f || sweep.height <= 0f) sweep = area;

        Camera cam = Camera.main;
        float top = cam != null && cam.orthographic ? cam.transform.position.y + cam.orthographicSize : area.yMax + 1f;

        float mult = 1f + bossHealthGrowthPerPage * PageIndex;
        BossSpawnContext ctx = new BossSpawnContext
        {
            director = this,
            pageIndex = PageIndex,
            healthMultiplier = mult,
            scaledHealth = Mathf.Max(1, Mathf.RoundToInt(bossBaseHealth * mult)),
            area = area,
            sweep = sweep,
            entryY = top + bossEntryOffset,
            findEnemyPrefab = FindEnemyPrefab,
        };
        PageConfig cfg = pages[PageIndex] ?? new PageConfig();
        boss = BossRegistry.Spawn(!string.IsNullOrEmpty(overrideId) ? overrideId : BossIdFor(PageIndex, cfg), ctx);
        boss.Defeated += OnBossDefeated;

        string bossName = Loc.BossName(boss);
        hud.ShowBoss(bossName);
        hud.ShowBanner(bossName, 2f, bossBannerColor);
    }

    /// <summary>第 pageIndex 页出哪个 Boss：一般是 PageConfig.bossId；红笔老师开关打开时，第 4 页换成它。</summary>
    static string BossIdFor(int pageIndex, PageConfig cfg)
    {
        return pageIndex == 3 && Page4Options.RedPenBoss ? BossRegistry.RedPenGraderId : cfg.bossId;
    }

    void OnBossDefeated(PageBoss k)
    {
        if (Phase != PagePhase.Boss || stopped) return; // 玩家死后 Boss 才被残余子弹 / 倒戈敌人打死：不再翻页
        if (boss != null) boss.Defeated -= OnBossDefeated;
        boss = null;
        Phase = PagePhase.Turning;
        hud.HideBoss();
        StartCoroutine(PageTurn());
    }

    // ---------------- 调试面板（T19）----------------

    /// <summary>当前 Boss（没有时 null）。</summary>
    public PageBoss CurrentBoss { get { return boss; } }

    /// <summary>调试：在当前页直接生成指定 Boss（不管开关；场上已有 Boss 时换掉它）。只在普通、清场、Boss 阶段有效。</summary>
    public bool DebugSpawnBoss(string bossId)
    {
        if (stopped || !BossRegistry.IsKnown(bossId)) return false;
        if (Phase != PagePhase.Normal && Phase != PagePhase.Clearing && Phase != PagePhase.Boss) return false;
        if (Phase == PagePhase.Normal) EnterClearing();
        if (boss != null)
        {
            boss.Defeated -= OnBossDefeated;
            Destroy(boss.gameObject);
            boss = null;
        }
        ForceClearEnemies();
        StartBoss(bossId);
        return true;
    }

    bool debugSkipIntermission;

    /// <summary>
    /// 调试：立即结束本页并翻页（清掉敌人和 Boss）。withIntermission = true 时照常先进课间。
    /// 只在普通、清场、Boss 阶段有效；最后一页会直接结束这一局。
    /// </summary>
    public bool DebugTurnPage(bool withIntermission)
    {
        if (stopped || (Phase != PagePhase.Normal && Phase != PagePhase.Clearing && Phase != PagePhase.Boss)) return false;
        if (Phase == PagePhase.Normal) EnterClearing();
        ForceClearEnemies();
        if (boss != null)
        {
            boss.Defeated -= OnBossDefeated;
            Destroy(boss.gameObject);
            boss = null;
        }
        Phase = PagePhase.Turning;
        hud.HideBoss();
        debugSkipIntermission = !withIntermission;
        StartCoroutine(PageTurn());
        return true;
    }

    IEnumerator PageTurn()
    {
        bool last = PageIndex >= PageCount - 1;
        hud.ShowBanner(Loc.Get(last ? "banner.class_dismissed" : "banner.page_clear"), last ? 0f : pageClearPause, bannerColor);
        yield return Wait(last ? finalBannerDuration : pageClearPause);

        if (last)
        {
            Phase = PagePhase.Finished;
            hud.HideBanner(); // 别挡住结算面板
            hud.SetPageLabel(BuildLabel());
            ResumeTeacher();
            stopped = true;
            gc.SpawningEnabled = false;
            gc.End();
            yield break;
        }

        // 课间：先选完再翻页（卷页效果订阅 PageTurnStarted，所以一定在课间之后）
        bool skipBreak = debugSkipIntermission;
        debugSkipIntermission = false;
        if (intermission != null && !skipBreak)
        {
            yield return intermission.Run(PageIndex);
            // Desk Mate 给的额外选卡会在时间恢复后的下一帧弹出：等它们选完再翻页
            yield return null;
            while (RunManager.Instance != null && RunManager.Instance.IsChoosing) yield return null;
        }

        if (PageTurnStarted != null) PageTurnStarted(PageIndex);

        // 纸从右侧盖上
        for (float t = 0f; t < turnInDuration; t += Time.deltaTime)
        {
            hud.SetCover(Smooth(t / turnInDuration), 0f);
            yield return null;
        }
        hud.SetCover(1f, 0f);

        // 盖满时换纸：清墨线、子弹、残余敌人
        ClearPage();
        int next = PageIndex + 1;
        hud.ShowBanner(Loc.Format("page.n", next + 1), 0f, bannerColor);
        if (PageCleared != null) PageCleared(next);
        yield return Wait(pageHoldDuration);
        hud.HideBanner();

        // 纸向左翻走，下一页开始
        for (float t = 0f; t < turnOutDuration; t += Time.deltaTime)
        {
            hud.SetCover(1f, Smooth(t / turnOutDuration));
            yield return null;
        }
        hud.SetCover(0f, 0f);

        ResumeTeacher();
        BeginPage(next);
    }

    /// <summary>按游戏时间等待（暂停/选卡时不走）。</summary>
    static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
            yield return null;
    }

    static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    // ---------------- 清场 ----------------

    /// <summary>翻页时清空纸面：墨线、敌方子弹、残余敌人。铅笔屑保留（见类注释）。</summary>
    void ClearPage()
    {
        InkSystem ink = InkSystem.Instance;
        if (ink != null && ink.inkEnabled)
        {
            // SetEnabled(false) 会销毁所有笔画并装满墨水；随后立刻重新打开
            ink.SetEnabled(false);
            ink.SetEnabled(true);
        }

        foreach (BasicBullet b in FindObjectsByType<BasicBullet>(FindObjectsSortMode.None))
            if (b != null && b.isActiveAndEnabled) b.Die(); // 走 Die：池化的子弹回池
        FakeBullets.ClearAll(); // 选择题的假子弹不是 BasicBullet，单独清（T32）
        TapeTrail.ClearAll();

        ForceClearEnemies();
    }

    /// <summary>移除场上所有普通敌人（不算击杀：不掉经验、不给钱），播放烟雾。</summary>
    void ForceClearEnemies()
    {
        foreach (BasicEnemy e in FindObjectsByType<BasicEnemy>(FindObjectsSortMode.None))
        {
            if (e == null) continue;
            if (e.smoke != null) ObjectPool.Spawn(e.smoke, e.transform.position, e.transform.rotation);
            Destroy(e.gameObject);
        }
    }

    // ---------------- 工具 ----------------

    GameObject FindEnemyPrefab(string prefabName)
    {
        if (gc == null || gc.enemyList == null) return null;
        foreach (GameObject e in gc.enemyList)
            if (e != null && e.name == prefabName) return e;
        Debug.LogWarning("[PageDirector] Enemy prefab '" + prefabName + "' not found in GameController.enemyList.");
        return null;
    }

    /// <summary>敌人活动范围（GameController.endRange），缺省时用 (-8,-4)~(8,4)。</summary>
    Rect EnemyArea()
    {
        if (gc != null && gc.endRange != null && gc.endRange.Length >= 2)
        {
            Vector2 a = gc.endRange[0], b = gc.endRange[1];
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
        return Rect.MinMaxRect(-8f, -4f, 8f, 4f);
    }

    /// <summary>Boss 弱点流程的横幅提示（BossWeakPointCycle 调用）。</summary>
    public void ShowBossBanner(string text, float duration, Color color)
    {
        if (hud != null && Phase == PagePhase.Boss && !stopped) hud.ShowBanner(text, duration, color);
    }

    void SuspendTeacher()
    {
        if (teacherSuspended) return;
        TeacherPatrol t = TeacherPatrol.Instance;
        if (t == null) return;
        t.Suspend();
        teacherSuspended = true;
    }

    void ResumeTeacher()
    {
        if (!teacherSuspended) return;
        teacherSuspended = false;
        TeacherPatrol t = TeacherPatrol.Instance;
        if (t != null) t.Resume();
    }
}
