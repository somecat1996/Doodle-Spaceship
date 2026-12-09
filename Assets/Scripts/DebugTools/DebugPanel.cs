using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 运行时调试面板（T19）。按 ` 或 F12 打开 / 关闭；只在编辑器和 Development Build 里存在（Debug.isDebugBuild）。
/// IMGUI 实现，文字只用英文（不走 LocTable）。打开时屏蔽画线和技能（GameplayInputBlock），默认同时暂停游戏。
/// 页签：Mods（模组 / 装备）、Enemies（生成 / 倒戈 / 清场）、Boss（跳页 / 弱点 / 部位 / 冲刺）、
/// Timing（老师 / 升级 / 课间 / 翻页 / 速度 / 单步）、Player（无敌 / 回血 / 金币 / 铅笔屑 / 无限墨水）、Info（状态）。
/// 原有的 F 键调试键保持不变。
/// </summary>
public class DebugPanel : MonoBehaviour
{
    public static DebugPanel Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (!Debug.isDebugBuild || Instance != null) return;
        GameObject go = new GameObject("[DebugPanel]");
        DontDestroyOnLoad(go);
        go.AddComponent<DebugPanel>();
    }

    public KeyCode toggleKey = KeyCode.BackQuote;
    public KeyCode altToggleKey = KeyCode.F12;
    [Tooltip("打开面板时暂停游戏（timeScale = 0）")]
    public bool pauseWhenOpen = true;
    [Tooltip("面板缩放（按 1080p 再乘这个系数）")]
    public float uiScale = 1f;

    static readonly string[] TabNames = { "Mods", "Enemies", "Boss", "Timing", "Player", "Info" };
    static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f };

    bool open;
    int tab;
    Rect window = new Rect(20f, 20f, 520f, 620f);
    Vector2 scroll;
    float guiScale = 1f;

    // 时间控制
    float heldScale = -1f;      // 面板暂停前的 timeScale；-1 = 没有暂停
    float speed = 1f;
    bool stepPending, stepRestore;

    // Player
    bool invincible, infiniteInk;

    // Info 小浮窗
    bool infoOverlay;

    // Mods
    string modSearch = "";
    int modFilter; // 0 全部 1 普通 2 超级 3 装备
    static readonly string[] ModFilters = { "All", "Normal", "Super", "Pens" };
    SkillManager skillCache; // Mods 页状态行显示当前技能（T34）
    List<RunMod> modCache;

    // Enemies
    int enemyIndex;
    bool enemyDropIn = true;
    int affixIndex;
    static readonly string[] AffixNames = { "None", "Bold", "Sketchy", "Layered", "Crayon" };
    enum ClickMode { None, Spawn, Flip, Kill }
    ClickMode clickMode;
    static readonly string[] ClickModeNames = { "Off", "Spawn", "Ally", "Kill" };

    // Boss
    string bossHpText = "";

    // Timing
    int catchStrikes = 1;

    readonly List<BasicEnemy> enemyBuf = new List<BasicEnemy>();
    readonly List<BasicBullet> bulletBuf = new List<BasicBullet>();
    string lastMessage = "";
    float lastMessageTime;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Close();
        Instance = null;
    }

    void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        // 换场景时关面板、放开输入，速度恢复 1（避免把慢动作带进下一局）
        Close();
        speed = 1f;
        stepPending = stepRestore = false;
        clickMode = ClickMode.None;
        modCache = null;
    }

    // ---------------- 开关 ----------------

    void Open()
    {
        if (open) return;
        open = true;
        GameplayInputBlock.Acquire();
        if (pauseWhenOpen) Hold();
    }

    void Close()
    {
        if (!open) return;
        open = false;
        GameplayInputBlock.Release();
        ReleaseHold();
        stepPending = stepRestore = false;
        clickMode = ClickMode.None;
    }

    void Hold()
    {
        if (heldScale >= 0f || Time.timeScale <= 0f) return; // 游戏自己已经暂停（Esc / 选卡）时不接管
        heldScale = HitFeedback.UnstoppedTimeScale();
        Time.timeScale = 0f;
    }

    void ReleaseHold()
    {
        if (heldScale < 0f) return;
        if (Time.timeScale <= 0f) Time.timeScale = heldScale;
        heldScale = -1f;
    }

    bool Held { get { return heldScale >= 0f; } }

    // ---------------- 每帧 ----------------

    void Update()
    {
        if (Input.GetKeyDown(toggleKey) || Input.GetKeyDown(altToggleKey))
        {
            if (open) Close(); else Open();
        }

        // 单步：上一帧放了一帧时间，这一帧停回去
        if (stepRestore)
        {
            stepRestore = false;
            if (Held) Time.timeScale = 0f;
        }
        if (stepPending)
        {
            stepPending = false;
            if (Held)
            {
                Time.timeScale = Mathf.Max(0.01f, speed);
                stepRestore = true;
            }
        }

        // 被别的系统（选卡结束、Esc 继续）放开了：不再认为是面板暂停
        if (Held && Time.timeScale > 0f && !stepRestore) heldScale = -1f;

        ApplySpeed();

        if (invincible)
        {
            GameObject p = TargetService.Player;
            PlayerCollider pc = p != null ? p.GetComponentInChildren<PlayerCollider>() : null; // 受击碰撞体在子物体上
            if (pc == null) pc = UnityEngine.Object.FindAnyObjectByType<PlayerCollider>();
            if (pc != null) pc.SetInvensible(0.25f);
        }
        if (infiniteInk && InkSystem.Instance != null) InkSystem.Instance.AddInk(9999f);

        if (open && clickMode != ClickMode.None && Input.GetMouseButtonDown(0) && !MouseOverWindow()) HandleWorldClick();
    }

    /// <summary>
    /// 速度：只在"正常游戏"时覆盖 timeScale（不在暂停、选卡、课间、顿帧、面板暂停中），所以这些系统的暂停 / 恢复不受影响。
    /// </summary>
    void ApplySpeed()
    {
        if (Held || stepRestore) return;
        if (Time.timeScale <= 0.05f) return; // 暂停或顿帧
        if (HitFeedback.IsHitStopping) return;
        GameController gc = TargetService.GameController;
        if (gc == null || gc.IsPaused || gc.IsEnded) return;
        if (RunManager.Instance != null && RunManager.Instance.IsChoosing) return;
        if (Intermission.Instance != null && Intermission.Instance.IsOpen) return;
        if (!Mathf.Approximately(Time.timeScale, speed)) Time.timeScale = speed;
    }

    bool MouseOverWindow()
    {
        Vector3 m = Input.mousePosition;
        Vector2 g = new Vector2(m.x, Screen.height - m.y) / Mathf.Max(0.01f, guiScale);
        return window.Contains(g);
    }

    Vector2 MouseWorld()
    {
        Camera c = Camera.main;
        if (c == null) return Vector2.zero;
        Vector3 w = c.ScreenToWorldPoint(Input.mousePosition);
        return new Vector2(w.x, w.y);
    }

    void HandleWorldClick()
    {
        Vector2 p = MouseWorld();
        switch (clickMode)
        {
            case ClickMode.Spawn:
                SpawnEnemy(p);
                break;
            case ClickMode.Flip:
            {
                BasicEnemy e = NearestEnemy(p, 1.5f, true);
                if (e != null) FlipEnemy(e);
                else Msg("No hostile enemy near the click");
                break;
            }
            case ClickMode.Kill:
            {
                BasicEnemy e = NearestEnemy(p, 1.5f, false);
                if (e != null) e.Vanish();
                break;
            }
        }
    }

    // ---------------- GUI ----------------

    void OnGUI()
    {
        guiScale = Mathf.Max(0.5f, Screen.height / 1080f) * Mathf.Clamp(uiScale, 0.5f, 3f);
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(guiScale, guiScale, 1f));

        if (open)
        {
            window = GUI.Window(0x7D19, window, DrawWindow, "Debug Panel  (` / F12)");
            // 拖出屏幕后拉回来
            float sw = Screen.width / guiScale, sh = Screen.height / guiScale;
            window.x = Mathf.Clamp(window.x, 0f, Mathf.Max(0f, sw - 60f));
            window.y = Mathf.Clamp(window.y, 0f, Mathf.Max(0f, sh - 30f));
        }
        else if (infoOverlay)
        {
            GUI.Box(new Rect(10f, 10f, 330f, 150f), "");
            GUILayout.BeginArea(new Rect(16f, 14f, 320f, 145f));
            DrawInfoLines();
            GUILayout.EndArea();
        }

        GUI.matrix = old;
    }

    void DrawWindow(int id)
    {
        tab = GUILayout.Toolbar(tab, TabNames);

        GUILayout.BeginHorizontal();
        bool p = GUILayout.Toggle(Held, "Pause game");
        if (p != Held) { if (p) Hold(); else ReleaseHold(); }
        pauseWhenOpen = GUILayout.Toggle(pauseWhenOpen, "Pause on open");
        infoOverlay = GUILayout.Toggle(infoOverlay, "Info overlay when closed");
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(lastMessage) && Time.unscaledTime - lastMessageTime < 4f)
            GUILayout.Label("> " + lastMessage);

        scroll = GUILayout.BeginScrollView(scroll);
        switch (tab)
        {
            case 0: DrawMods(); break;
            case 1: DrawEnemies(); break;
            case 2: DrawBoss(); break;
            case 3: DrawTiming(); break;
            case 4: DrawPlayer(); break;
            case 5: DrawInfoLines(); break;
        }
        GUILayout.EndScrollView();

        GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
    }

    void Msg(string s)
    {
        lastMessage = s;
        lastMessageTime = Time.unscaledTime;
        Debug.Log("[DebugPanel] " + s);
    }

    static bool InRun { get { return RunManager.Instance != null && RunManager.Instance.Stats != null; } }

    // ---------------- Mods ----------------

    void DrawMods()
    {
        if (!InRun) { GUILayout.Label("Not in a run."); return; }
        RunManager rm = RunManager.Instance;
        if (modCache == null) modCache = rm.DebugAllMods();

        GUILayout.BeginHorizontal();
        GUILayout.Label("Search", GUILayout.Width(50f));
        modSearch = GUILayout.TextField(modSearch ?? "");
        GUILayout.EndHorizontal();
        modFilter = GUILayout.Toolbar(modFilter, ModFilters);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Max all normal mods"))
        {
            int n = 0;
            foreach (RunMod m in RunModLibrary.All)
                while (rm.Stats.GetStacks(m.id) < m.maxStacks && n < 500) { rm.DebugApplyMod(m); n++; }
            Msg("Applied " + n + " stacks");
        }
        if (GUILayout.Button("Pen: next"))
        {
            RunMod next = NextLoadout("pen_", rm.Stats.pen.ToString().ToLowerInvariant());
            if (next != null) { rm.DebugApplyMod(next); Msg("Pen -> " + next.EnglishName); }
        }
        GUILayout.EndHorizontal();

        RunStats s = rm.Stats;
        if (skillCache == null) skillCache = FindAnyObjectByType<SkillManager>();
        SkillManager sm = skillCache;
        GUILayout.Label("Pen: " + s.pen + "   Skill: " + (sm != null && !string.IsNullOrEmpty(sm.ActiveSkillName) ? sm.ActiveSkillName : "-") +
                        "   Ship: " + (s.hullTrait ?? "-") + (s.hitboxScale != 1f ? " (hitbox x" + s.hitboxScale.ToString("0.##") + ")" : ""));

        string q = (modSearch ?? "").Trim().ToLowerInvariant();
        int superStart = RunModLibrary.All.Count;
        int loadoutStart = superStart + RunSuperMods.All.Count;
        for (int i = 0; i < modCache.Count; i++)
        {
            RunMod m = modCache[i];
            int kind = i < superStart ? 1 : i < loadoutStart ? 2 : 3;
            if (modFilter != 0 && modFilter != kind) continue;
            if (q.Length > 0 && m.id.ToLowerInvariant().IndexOf(q) < 0 && m.EnglishName.ToLowerInvariant().IndexOf(q) < 0) continue;

            int st = s.GetStacks(m.id);
            GUILayout.BeginHorizontal();
            string label = (kind == 2 ? "[S] " : kind == 3 ? "[" + m.SlotLabelText + "] " : "") + m.EnglishName + "  (" + m.id + ")";
            GUI.color = st > 0 ? new Color(0.6f, 1f, 0.6f) : Color.white;
            GUILayout.Label(label);
            GUI.color = Color.white;
            GUILayout.Label(st + "/" + m.maxStacks, GUILayout.Width(40f));
            if (GUILayout.Button("+", GUILayout.Width(26f))) { rm.DebugApplyMod(m); Msg("+ " + m.id); }
            GUI.enabled = st > 0;
            if (GUILayout.Button("-", GUILayout.Width(26f))) { rm.DebugRemoveMod(m.id); Msg("- " + m.id); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
    }

    RunMod NextLoadout(string prefix, string currentSuffix)
    {
        List<RunMod> pens = new List<RunMod>();
        foreach (RunMod m in modCache) if (m.id.StartsWith(prefix)) pens.Add(m);
        if (pens.Count == 0) return null;
        int cur = pens.FindIndex(m => m.id == prefix + currentSuffix);
        return pens[(cur + 1) % pens.Count];
    }

    // ---------------- Enemies ----------------

    void DrawEnemies()
    {
        GameController gc = TargetService.GameController;
        if (gc == null || gc.enemyList == null || gc.enemyList.Length == 0) { GUILayout.Label("No GameController / enemy list."); return; }

        bool p4 = GUILayout.Toggle(Page4Options.Enemies, "Page 4 spawns TapeRacer + MultipleChoice (applies when page 4 starts)");
        if (p4 != Page4Options.Enemies)
        {
            Page4Options.Enemies = p4;
            Msg("Page 4 enemies " + (p4 ? "ON" : "OFF") + " (until you quit)");
        }
        GUILayout.Label("Type:");
        string[] names = new string[gc.enemyList.Length];
        for (int i = 0; i < names.Length; i++) names[i] = gc.enemyList[i] != null ? gc.enemyList[i].name : "(null)";
        enemyIndex = Mathf.Clamp(enemyIndex, 0, names.Length - 1);
        enemyIndex = GUILayout.SelectionGrid(enemyIndex, names, 3);

        GUILayout.BeginHorizontal();
        enemyDropIn = GUILayout.Toggle(enemyDropIn, "Play drop-in");
        GUILayout.Label("Elite:", GUILayout.Width(40f));
        affixIndex = GUILayout.Toolbar(affixIndex, AffixNames);
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Spawn at random point")) SpawnEnemy(null);
        if (GUILayout.Button("Spawn x5 random")) for (int i = 0; i < 5; i++) SpawnEnemy(null);
        GUILayout.EndHorizontal();

        GUILayout.Label("Click in the game view (outside this window):");
        clickMode = (ClickMode)GUILayout.Toolbar((int)clickMode, ClickModeNames);
        if (clickMode != ClickMode.None && Held) GUILayout.Label("(game is paused: spawned enemies start when time runs)");

        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Turn ALL to allies"))
        {
            int n = 0;
            TargetService.CopyEnemies(enemyBuf);
            foreach (BasicEnemy e in enemyBuf) if (e != null && !e.IsDead && !e.IsAlly && FlipEnemy(e)) n++;
            Msg("Turned " + n + " enemies (cap ignored)");
        }
        if (GUILayout.Button("Clear enemies"))
        {
            TargetService.CopyEnemies(enemyBuf);
            int n = 0;
            foreach (BasicEnemy e in enemyBuf) if (e != null && !e.IsDead) { e.Vanish(); n++; }
            Msg("Removed " + n + " enemies (no reward)");
        }
        if (GUILayout.Button("Clear bullets"))
        {
            BasicBullet.CopyActive(bulletBuf);
            foreach (BasicBullet b in bulletBuf) if (b != null) b.Die();
            Msg("Removed " + (bulletBuf.Count + FakeBullets.ClearAll()) + " bullets");
        }
        GUILayout.EndHorizontal();
    }

    void SpawnEnemy(Vector2? at)
    {
        GameController gc = TargetService.GameController;
        if (gc == null || gc.enemyList == null || enemyIndex >= gc.enemyList.Length) return;
        GameObject prefab = gc.enemyList[enemyIndex];
        if (prefab == null) return;

        Vector2 land;
        if (at.HasValue)
        {
            Rect r = EnemyDropIn.PlayArea(); // 点哪生成哪：尊重点击位置，只夹到可玩区域（随机落点才走出生区域留边）
            land = new Vector2(Mathf.Clamp(at.Value.x, r.xMin, r.xMax), Mathf.Clamp(at.Value.y, r.yMin, r.yMax));
        }
        else land = EnemyDropIn.PickLanding(null);

        // 精英词缀在 Instantiate 里同步决定（BasicEnemy.SpawnInitialized），所以临时改 forcedAffix 再还原
        EnemyPageScaling sc = EnemyPageScaling.Instance;
        EliteAffixType oldAffix = sc != null ? sc.forcedAffix : EliteAffixType.None;
        if (sc != null) sc.forcedAffix = (EliteAffixType)affixIndex;
        try
        {
            GameObject go = Instantiate(prefab, land, Quaternion.identity);
            if (!(enemyDropIn && EnemyDropIn.Settings.enabled && EnemyDropIn.Begin(go, land)))
            {
                Enemy e = go.GetComponent<Enemy>();
                if (e != null) e.SetPosition(land);
            }
        }
        finally
        {
            if (sc != null) sc.forcedAffix = oldAffix;
        }
        if (sc == null && affixIndex != 0) Msg("No EnemyPageScaling: elite affix ignored");
    }

    bool FlipEnemy(BasicEnemy e)
    {
        float dur = InRun ? RunManager.Instance.Stats.flipDuration : 6f;
        return EnemyFaction.Flip(e, Mathf.Max(0.5f, dur)) != null;
    }

    BasicEnemy NearestEnemy(Vector2 p, float radius, bool hostileOnly)
    {
        TargetService.CopyEnemies(enemyBuf);
        BasicEnemy best = null;
        float bd = radius * radius;
        foreach (BasicEnemy e in enemyBuf)
        {
            if (e == null || e.IsDead || (hostileOnly && e.IsAlly)) continue;
            float d = ((Vector2)e.transform.position - p).sqrMagnitude;
            if (d <= bd) { bd = d; best = e; }
        }
        return best;
    }

    // ---------------- Boss ----------------

    void DrawBoss()
    {
        PageDirector pd = PageDirector.Instance;
        if (pd == null) { GUILayout.Label("No PageDirector."); return; }

        GUILayout.Label("Page " + (pd.PageIndex + 1) + "/" + pd.PageCount + "   Phase: " + pd.Phase);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Jump to boss of page:", GUILayout.Width(140f));
        for (int i = 0; i < pd.PageCount; i++)
            if (GUILayout.Button((i + 1).ToString(), GUILayout.Width(32f))) pd.JumpToPageBoss(i);
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        bool red = GUILayout.Toggle(Page4Options.RedPenBoss, "Page 4 boss = Red Pen Teacher");
        if (red != Page4Options.RedPenBoss)
        {
            Page4Options.RedPenBoss = red;
            if (PaperBackground.Instance != null) PaperBackground.Instance.Refresh(); // 试卷上的红笔痕迹
            Msg("Red Pen boss " + (red ? "ON" : "OFF") + " (until you quit)");
        }
        if (GUILayout.Button("Spawn Red Pen Teacher"))
            Msg(pd.DebugSpawnBoss(BossRegistry.RedPenGraderId) ? "Red Pen Teacher spawned" : "Not now (page is turning?)");
        GUILayout.EndHorizontal();

        PageBoss boss = pd.CurrentBoss;
        if (boss == null) { GUILayout.Label("No boss on the page."); return; }

        GUILayout.Space(6f);
        GUILayout.Label(boss.DisplayName + "   Body " + boss.BodyHealth + "/" + boss.MaxBodyHealth +
                        (boss.Enraged ? "   ENRAGED" : "") + (boss.IsAway ? "   (away)" : ""));
        BossWeakPointCycle cycle = boss.GetComponent<BossWeakPointCycle>();
        GUILayout.Label("Weak point: " + (cycle != null ? cycle.Current.ToString() +
                        (cycle.Current == BossWeakPointCycle.State.SelfHitStun ? " " + cycle.SelfHitStunLeft.ToString("0.0") + "s" : "") : "-"));

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Expose weak point now") && cycle != null) { cycle.DebugExpose(); Msg("Expose requested"); }
        if (GUILayout.Button("Self-hit stun") && cycle != null) { cycle.DebugSelfHit(); Msg("Self-hit (LaserReflected) requested"); }
        GUILayout.EndHorizontal();

        // T38：移动方式轮换
        GUILayout.BeginHorizontal();
        float moveLeft = boss.MoveModeTimeLeft;
        GUILayout.Label("Move: " + boss.MoveModeName + (moveLeft >= 0f ? " (" + moveLeft.ToString("0.0") + "s)" : "") + "   switches " + boss.MoveModeSwitches);
        if (boss.moveVariety != null) boss.moveVariety.enabled = GUILayout.Toggle(boss.moveVariety.enabled, "Vary", GUILayout.Width(55f));
        if (GUILayout.Button("Next move", GUILayout.Width(90f))) { boss.DebugNextMoveMode(); Msg("Move mode -> " + boss.MoveModeName); }
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("Body HP", GUILayout.Width(55f));
        bossHpText = GUILayout.TextField(bossHpText ?? "", GUILayout.Width(60f));
        int hp;
        if (GUILayout.Button("Set") && int.TryParse(bossHpText, out hp)) boss.DebugSetBodyHealth(hp);
        if (GUILayout.Button("50%")) boss.DebugSetBodyHealth(Mathf.CeilToInt(boss.MaxBodyHealth * 0.5f));
        if (GUILayout.Button("10%")) boss.DebugSetBodyHealth(Mathf.CeilToInt(boss.MaxBodyHealth * 0.1f));
        if (GUILayout.Button("1")) boss.DebugSetBodyHealth(1);
        if (GUILayout.Button("Kill")) boss.DebugSetBodyHealth(0);
        GUILayout.EndHorizontal();

        Inkling ink = boss as Inkling;
        if (ink != null)
        {
            InklingRageStep rs = ink.Rage;
            GUILayout.Label("Broken " + ink.BrokenTentacles + "   shoot every " + ink.CurrentShootInterval.ToString("0.0") + "s" +
                            (rs != null ? "  x" + rs.bulletsPerShot + (rs.bodyVolleyCount > 0 ? "   body volley " + rs.bodyVolleyCount + " / " + rs.bodyVolleyInterval + "s" : "") : ""));
            GUILayout.Label("Tentacles:");
            for (int i = 0; i < ink.Tentacles.Count; i++)
            {
                InklingTentacle t = ink.Tentacles[i];
                if (t == null) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label("#" + (i + 1) + (t.Broken ? "  broken" : "  HP " + t.Health));
                GUI.enabled = !t.Broken;
                if (GUILayout.Button("Break", GUILayout.Width(70f))) t.DebugBreak();
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
        }

        PencilCarrier pc = boss as PencilCarrier;
        if (pc != null)
        {
            GUILayout.Label("Turrets:");
            for (int i = 0; i < pc.Turrets.Count; i++)
            {
                PencilTurret t = pc.Turrets[i];
                if (t == null) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label("#" + (i + 1) + (t.Broken ? "  broken" : "  HP " + t.Health));
                GUI.enabled = !t.Broken;
                if (GUILayout.Button("Break", GUILayout.Width(70f))) t.DebugBreak();
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
        }

        RedPenGrader rp = boss as RedPenGrader;
        if (rp != null)
        {
            GUILayout.Label((rp.PhaseTwo ? "Phase two" : "Phase one") + "   ally rams " + rp.AllyRams + " / " + rp.allyRamsToExpose);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Cross")) Msg(rp.DebugCross() ? "Cross" : "Busy");
            if (GUILayout.Button("Check")) Msg(rp.DebugCheck() ? "Check" : "Busy");
            if (GUILayout.Button("Dots")) rp.DebugDots();
            if (GUILayout.Button("Zero")) Msg(rp.DebugZero() ? "Zero" : "Busy");
            GUI.enabled = !rp.PhaseTwo;
            if (GUILayout.Button("Phase two")) rp.DebugPhaseTwo();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            for (int i = 0; i < rp.Parts.Count; i++)
            {
                RedPenPart t = rp.Parts[i];
                if (t == null) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label(t.name + (t.Broken ? "  broken" : "  HP " + t.Health));
                GUI.enabled = !t.Broken;
                if (GUILayout.Button("Break", GUILayout.Width(70f))) t.DebugBreak();
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
        }

        EraserKing ek = boss as EraserKing;
        if (ek != null)
        {
            GUILayout.Label("Hits toward dash: " + ek.HitsSinceDash + " / " + ek.dashHitsToTrigger + (ek.Stunned ? "   STUNNED" : ""));
            if (GUILayout.Button("Dash into wall now")) ek.DebugDashNow();
        }
    }

    // ---------------- Timing ----------------

    void DrawTiming()
    {
        TeacherPatrol tp = TeacherPatrol.Instance;
        GUILayout.Label("Teacher: " + (tp != null ? tp.CurrentPhase + "   caught " + tp.CaughtCount + (tp.IsSuspended ? "   (suspended)" : "") : "-"));
        GUILayout.BeginHorizontal();
        GUILayout.Label("Erasers: " + catchStrikes, GUILayout.Width(70f));
        catchStrikes = Mathf.RoundToInt(GUILayout.HorizontalSlider(catchStrikes, 1f, 5f, GUILayout.Width(120f)));
        if (GUILayout.Button("Simulate catch") && tp != null) tp.DebugCatchStrikes(catchStrikes);
        if (GUILayout.Button("Teacher looks now") && tp != null)
        {
            if (tp.CurrentPhase != TeacherPatrol.Phase.Idle || tp.IsSuspended) Msg("Teacher is busy or suspended");
            tp.DebugLookNow();
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Level up now") && InRun) RunManager.Instance.DebugGainLevel();
        PageDirector pd = PageDirector.Instance;
        if (GUILayout.Button("Intermission now") && pd != null && !pd.DebugTurnPage(true)) Msg("Only in normal / clearing / boss phase");
        if (GUILayout.Button("Turn page (skip break)") && pd != null && !pd.DebugTurnPage(false)) Msg("Only in normal / clearing / boss phase");
        GUILayout.EndHorizontal();
        GUILayout.Label("(Intermission / turn page clear the enemies and the boss; on the last page they end the run.)");

        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Speed: " + speed + "x", GUILayout.Width(80f));
        foreach (float sp in Speeds)
            if (GUILayout.Button(sp + "x")) speed = sp;
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUI.enabled = Held;
        if (GUILayout.Button("Step 1 frame")) stepPending = true;
        if (GUILayout.Button("Step 10 frames")) StartCoroutine(StepFrames(10));
        GUI.enabled = true;
        GUILayout.Label("timeScale " + Time.timeScale.ToString("0.###"));
        GUILayout.EndHorizontal();
    }

    System.Collections.IEnumerator StepFrames(int n)
    {
        for (int i = 0; i < n && Held; i++)
        {
            stepPending = true;
            yield return null; // 本帧 Update 放开
            yield return null; // 下一帧 Update 停回去
        }
    }

    // ---------------- Player ----------------

    void DrawPlayer()
    {
        invincible = GUILayout.Toggle(invincible, "Invincible (teacher erasers and bullets ignored)");
        infiniteInk = GUILayout.Toggle(infiniteInk, "Infinite ink");

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Full heal"))
        {
            HealthManager hm = TargetService.HealthManager;
            if (hm != null) hm.AddMaxHealth(0, 999);
        }
        GameController gc = TargetService.GameController;
        if (GUILayout.Button("+10 coins") && gc != null) gc.AddMoney(10);
        if (GUILayout.Button("+100 coins") && gc != null) gc.AddMoney(100);
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+5 shavings") && InRun) RunManager.Instance.CollectShaving(5);
        if (GUILayout.Button("+50 shavings") && InRun) RunManager.Instance.CollectShaving(50);
        GUILayout.EndHorizontal();
    }

    // ---------------- Info ----------------

    void DrawInfoLines()
    {
        TargetService.CopyEnemies(enemyBuf);
        int allies = 0, hostile = 0;
        foreach (BasicEnemy e in enemyBuf)
        {
            if (e == null || e.IsDead) continue;
            if (e.IsAlly) allies++; else hostile++;
        }
        BasicBullet.CopyActive(bulletBuf);
        int allyBullets = 0;
        foreach (BasicBullet b in bulletBuf) if (b != null && b.IsAllyBullet) allyBullets++;

        int cap = InRun ? RunManager.Instance.Stats.flipCap : 0;
        GUILayout.Label("Allies " + allies + " / cap " + cap + "    Enemies " + hostile);
        GUILayout.Label("Bullets " + bulletBuf.Count + " (ally " + allyBullets + ")");

        PageDirector pd = PageDirector.Instance;
        if (pd != null)
        {
            GUILayout.Label("Page " + (pd.PageIndex + 1) + "/" + pd.PageCount + "  " + pd.Phase);
            PageBoss boss = pd.CurrentBoss;
            if (boss != null)
            {
                BossWeakPointCycle cycle = boss.GetComponent<BossWeakPointCycle>();
                GUILayout.Label(boss.DisplayName + " body " + boss.BodyHealth + "/" + boss.MaxBodyHealth + "  WP " + (cycle != null ? cycle.Current.ToString() : "-"));
            }
        }

        TeacherPatrol tp = TeacherPatrol.Instance;
        if (tp != null) GUILayout.Label("Teacher " + tp.CurrentPhase + "  caught " + tp.CaughtCount + (tp.IsSuspended ? " (suspended)" : ""));

        string lv = InRun ? "Lv " + RunManager.Instance.Level + "  " : "";
        string ink = InkSystem.Instance != null ? "Ink " + InkSystem.Instance.Ink.ToString("0.0") + "/" + InkSystem.Instance.maxInk.ToString("0.0") + "  " : "";
        GUILayout.Label(lv + ink + "timeScale " + Time.timeScale.ToString("0.###") + "  speed " + speed + "x");
    }
}
