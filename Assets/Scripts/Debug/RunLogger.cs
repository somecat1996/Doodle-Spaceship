using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 每局记录：只订阅事件（CombatEvents、TeacherPatrol）并轮询只读状态（PageDirector、InkSystem、GameController），不改玩法。
/// 一局结束（死亡或通关，GameController.IsEnded）时把 RunRecord 写成 JSON：persistentDataPath/runs/run_时间戳_结果.json。
/// 在名为 Main 的场景加载时自动创建（同一个物体上还挂 F9 调参面板 TuningPanel），不改场景文件。
/// </summary>
public class RunLogger : MonoBehaviour
{
    // ---------------- 自动创建 ----------------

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
        if (FindAnyObjectByType<RunLogger>() != null) return;
        GameObject go = new GameObject("[RunLog]");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<RunLogger>();
        go.AddComponent<TuningPanel>();
    }

    // ---------------- 参数 ----------------

    [Tooltip("是否在一局结束时写记录文件")]
    public bool writeLogs = true;
    [Tooltip("中途退出（回菜单、重开、关游戏）的局也写记录，结果记为 Abandoned")]
    public bool logAbandonedRuns = false;
    [Tooltip("短于这么多秒（游戏时间）的局不写记录，0 = 都写")]
    public float minDurationToLog = 0f;

    // ---------------- 状态 ----------------

    public static RunLogger Instance { get; private set; }

    /// <summary>本局已进行的游戏时间（不含暂停和选卡）。</summary>
    public float ElapsedGameTime { get { return (written ? endTime : Time.time) - startTime; } }
    public RunRecord Record { get { return rec; } }

    RunRecord rec;
    DateTime startLocal;
    float startTime, startReal, endTime;
    bool written;

    // 纸页
    int lastPageIndex = -1;
    PageRecord curPage;

    // 墨线
    InkSystem trackedInk;
    float lastInkTotal;
    bool wasDrawing;

    // 受伤
    string lastDamageSource;

    // 击杀来源：子弹打中目标后同步触发击杀事件，用"同一帧 + 同一目标"匹配
    GameObject hitTarget;
    int hitFrame = -1;
    bool hitReflected, hitAlly;

    enum KillCause { Reflected, Loop, EnemyBullet, AllyBullet, Other }
    struct FrameKill { public GameObject go; public KillCause cause; }
    readonly List<FrameKill> killsThisFrame = new List<FrameKill>();
    int killFrame = -1;

    // ---------------- 生命周期 ----------------

    void Awake()
    {
        Instance = this;
        rec = new RunRecord();
        startLocal = DateTime.Now;
        startTime = Time.time;
        startReal = Time.realtimeSinceStartup;

        CombatEvents.OnEnemyKilled += HandleEnemyKilled;
        CombatEvents.OnLevelUp += HandleLevelUp;
        CombatEvents.OnBulletReflected += HandleBulletReflected;
        CombatEvents.OnLoopClosed += HandleLoopClosed;
        CombatEvents.OnModPicked += HandleModPicked;
        CombatEvents.OnBulletHitTarget += HandleBulletHitTarget;
        CombatEvents.OnPlayerDamaged += HandlePlayerDamaged;
        CombatEvents.OnEnemyTurned += HandleEnemyTurned;
        CombatEvents.OnAllyDamage += HandleAllyDamage;
        CombatEvents.OnAllyKill += HandleAllyKill;
        CombatEvents.OnAllyBurst += HandleAllyBurst;
        TeacherPatrol.OnPatrolWarning += HandlePatrolWarning;
        TeacherPatrol.OnCaught += HandleCaught;
    }

    void Start()
    {
        FillRunInfo();
    }

    void OnDestroy()
    {
        CombatEvents.OnEnemyKilled -= HandleEnemyKilled;
        CombatEvents.OnLevelUp -= HandleLevelUp;
        CombatEvents.OnBulletReflected -= HandleBulletReflected;
        CombatEvents.OnLoopClosed -= HandleLoopClosed;
        CombatEvents.OnModPicked -= HandleModPicked;
        CombatEvents.OnBulletHitTarget -= HandleBulletHitTarget;
        CombatEvents.OnPlayerDamaged -= HandlePlayerDamaged;
        CombatEvents.OnEnemyTurned -= HandleEnemyTurned;
        CombatEvents.OnAllyDamage -= HandleAllyDamage;
        CombatEvents.OnAllyKill -= HandleAllyKill;
        CombatEvents.OnAllyBurst -= HandleAllyBurst;
        TeacherPatrol.OnPatrolWarning -= HandlePatrolWarning;
        TeacherPatrol.OnCaught -= HandleCaught;

        if (!written && logAbandonedRuns)
            Finish("Abandoned");
        if (Instance == this) Instance = null;
    }

    // 所有 Update 之后再轮询，确保拿到本帧最终状态
    void LateUpdate()
    {
        if (written) return;
        TrackPages();
        TrackInk();

        GameController gc = TargetService.GameController;
        if (gc != null && gc.IsEnded)
        {
            // GameController.End 只在两处调用：生命归零（HealthManager）和最后一页通关（PageDirector）。
            // 玩家死亡时 Destroy 要到帧末才生效，这里不能靠 Player == null 判断，所以非通关一律算死亡。
            PageDirector pd = PageDirector.Instance;
            bool victory = pd != null && pd.Phase == PageDirector.PagePhase.Finished;
            Finish(victory ? "Victory" : "Death");
        }
    }

    // ---------------- 轮询 ----------------

    void TrackPages()
    {
        PageDirector pd = PageDirector.Instance;
        float now = Now;
        if (pd == null)
        {
            if (curPage == null) OpenPage(1, now); // 没有纸页系统：整局记成一页
            return;
        }
        if (pd.PageIndex != lastPageIndex)
        {
            if (curPage != null) ClosePage(now, true); // 翻到下一页：上一页算通过
            lastPageIndex = pd.PageIndex;
            OpenPage(pd.PageNumber, now);
        }
        if (pd.Phase == PageDirector.PagePhase.Boss && curPage.bossStartTime < 0f)
            curPage.bossStartTime = now;
    }

    void OpenPage(int number, float now)
    {
        curPage = new PageRecord { page = number, startTime = now };
        rec.pages.Add(curPage);
    }

    void ClosePage(float now, bool cleared)
    {
        if (curPage == null) return;
        curPage.endTime = now;
        curPage.duration = now - curPage.startTime;
        curPage.cleared = cleared;
        curPage = null;
    }

    void TrackInk()
    {
        InkSystem ink = InkSystem.Instance;
        if (ink != trackedInk)
        {
            // 墨线系统换了（或刚创建）：从它当前的累计值开始算
            trackedInk = ink;
            lastInkTotal = ink != null ? ink.TotalInkDrawn : 0f;
            wasDrawing = false;
            return;
        }
        if (ink == null) return;
        float total = ink.TotalInkDrawn;
        if (total > lastInkTotal) rec.inkDrawn += total - lastInkTotal;
        lastInkTotal = total;
        bool drawing = ink.IsDrawing;
        if (drawing && !wasDrawing) rec.strokes++;
        wasDrawing = drawing;
    }

    float Now { get { return Time.time - startTime; } }

    // ---------------- 事件 ----------------

    void HandleEnemyKilled(Vector3 position, GameObject enemy)
    {
        if (written) return;
        rec.kills++;
        CountRecord.Add(rec.killsByType, EnemyTypeName(enemy), 1);

        KillCause cause = KillCause.Other;
        if (enemy != null && enemy == hitTarget && hitFrame == Time.frameCount)
            cause = hitReflected ? KillCause.Reflected : (hitAlly ? KillCause.AllyBullet : KillCause.EnemyBullet);
        AddCause(cause, 1);

        if (killFrame != Time.frameCount)
        {
            killsThisFrame.Clear();
            killFrame = Time.frameCount;
        }
        killsThisFrame.Add(new FrameKill { go = enemy, cause = cause });
    }

    void AddCause(KillCause cause, int n)
    {
        switch (cause)
        {
            case KillCause.Reflected: rec.killsByReflected += n; break;
            case KillCause.Loop: rec.killsByLoop += n; break;
            case KillCause.EnemyBullet: rec.killsByEnemyBullet += n; break;
            case KillCause.AllyBullet: rec.killsByAllyBullet += n; break;
            default: rec.killsByOther += n; break;
        }
    }

    // ---- 倒戈（T10）----
    void HandleEnemyTurned(BasicEnemy e)
    {
        if (written) return;
        rec.alliesTurned++;
    }

    void HandleAllyDamage(GameObject ally, GameObject target, int amount, bool boss)
    {
        if (written) return;
        if (boss) rec.allyDamageToBoss += amount;
        else rec.allyDamageToEnemies += amount;
    }

    // 在 OnEnemyKilled 之前触发（同一次死亡两个事件都会来；kills / killsByType 仍由 HandleEnemyKilled 统计）
    void HandleAllyKill(GameObject victim, GameObject ally)
    {
        if (written) return;
        rec.killsByAlly++;
        CountRecord.Add(rec.allyKillsByType, ally != null ? EnemyTypeName(ally) : "Unknown", 1);
    }

    void HandleAllyBurst(BasicEnemy e, Vector2 position, int hits)
    {
        if (written) return;
        rec.allyBursts++;
        rec.allyBurstHits += hits;
    }

    void HandleBulletHitTarget(GameObject target, BasicBullet bullet)
    {
        hitTarget = target;
        hitFrame = Time.frameCount;
        hitReflected = bullet != null && bullet.IsReflected;
        hitAlly = bullet != null && bullet.IsAllyBullet;
    }

    void HandleLoopClosed(List<Vector2> polygon, List<BasicEnemy> inside)
    {
        if (written) return;
        rec.loopsClosed++;
        if (inside == null) return;
        foreach (BasicEnemy e in inside)
        {
            if (e == null || e.IsAlly) continue; // 策反中的敌人画圈不伤害
            rec.loopEnemiesHit++;
            if (e.health > 0) continue;
            // 画圈结算时跳过了已死的敌人，所以这里 health ≤ 0 的都是被这个圈打死的
            rec.loopKills++;
            if (killFrame != Time.frameCount) continue;
            for (int i = 0; i < killsThisFrame.Count; i++)
            {
                FrameKill k = killsThisFrame[i];
                if (k.go != e.gameObject || k.cause != KillCause.Other) continue;
                AddCause(KillCause.Other, -1);
                AddCause(KillCause.Loop, 1);
                k.cause = KillCause.Loop;
                killsThisFrame[i] = k;
                break;
            }
        }
    }

    void HandleBulletReflected(BasicBullet bullet, bool first)
    {
        if (written) return;
        rec.reflectionsTotal++;
        if (first) rec.bulletsReflected++;
    }

    void HandleLevelUp(int level)
    {
        if (written) return;
        rec.levelUps.Add(new LevelRecord { level = level, time = Now });
    }

    void HandleModPicked(RunMod mod)
    {
        if (written || mod == null) return;
        RunManager run = RunManager.Instance;
        rec.mods.Add(new ModRecord { id = mod.id, name = mod.EnglishName, time = Now, level = run != null ? run.Level : 0 });
    }

    void HandlePlayerDamaged(int amount, string kind, GameObject source)
    {
        if (written) return;
        string key = DamageKey(kind, source);
        rec.damageTaken += amount;
        rec.hitsTaken++;
        CountRecord.Add(rec.damageBySource, key, amount);
        lastDamageSource = key;
    }

    void HandlePatrolWarning()
    {
        if (!written) rec.teacherPatrols++;
    }

    void HandleCaught()
    {
        if (!written) rec.teacherCaught++;
    }

    // ---------------- 命名 ----------------

    static string CleanName(string n)
    {
        if (string.IsNullOrEmpty(n)) return "Unknown";
        return n.Replace("(Clone)", "").Trim();
    }

    /// <summary>敌人类型名：普通敌人用预制体名；Eraser King 复用 Eraser 预制体，单独标出；其他非 BasicEnemy 记为 Boss。</summary>
    public static string EnemyTypeName(GameObject go)
    {
        if (go == null) return "Unknown";
        if (go.GetComponentInParent<EraserKing>() != null) return "Boss:EraserKing";
        BasicEnemy be = go.GetComponentInParent<BasicEnemy>();
        if (be != null) return CleanName(be.gameObject.name);
        return "Boss:" + CleanName(go.transform.root.name);
    }

    static string DamageKey(string kind, GameObject source)
    {
        switch (kind)
        {
            case "Bullet":
            {
                if (source == null) return "Bullet";
                BasicBullet b = source.GetComponentInParent<BasicBullet>();
                string n = CleanName(b != null ? b.gameObject.name : source.name);
                return "Bullet:" + n + (b != null && b.IsReflected ? "(reflected)" : "");
            }
            case "Collision":
                return "Collision:" + EnemyTypeName(source);
            case "Laser":
                return source != null ? "Laser:" + EnemyTypeName(source) : "Laser";
            default:
                return string.IsNullOrEmpty(kind) ? "Other" : kind;
        }
    }

    // ---------------- 基本信息 ----------------

    void FillRunInfo()
    {
        rec.date = startLocal.ToString("yyyy-MM-dd HH:mm:ss");
        rec.dateUtc = startLocal.ToUniversalTime().ToString("o");
        try
        {
            SaveData data = SaveSystem.Data;
            if (data == null) return;
            rec.ship = data.activeShip ?? "";
            rec.skill = data.activeSkill ?? "";
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("[RunLog] Could not read save: " + e.Message);
        }
    }

    /// <summary>局内装备槽（笔、文具、飞船特性）：一局结束时从 RunManager.Stats 读取。</summary>
    void CollectLoadout()
    {
        RunManager run = RunManager.Instance;
        RunStats st = run != null ? run.Stats : null;
        if (st == null) return;
        rec.pen = st.pen.ToString();
        rec.penChosen = st.penChosen;
        rec.tool = st.toolSkill ?? "";
        rec.hullTrait = string.IsNullOrEmpty(st.hullTrait) ? "" : RunLoadout.HullName(st.hullTrait);
    }

    // ---------------- 写文件 ----------------

    void Finish(string result)
    {
        if (written) return;
        written = true;
        endTime = Time.time;
        float now = endTime - startTime;
        PageDirector pd = PageDirector.Instance;
        bool victory = result == "Victory";
        ClosePage(now, victory);

        rec.result = result;
        CollectLoadout();
        rec.durationSeconds = now;
        rec.realSeconds = Time.realtimeSinceStartup - startReal;
        rec.pageReached = rec.pages.Count > 0 ? rec.pages[rec.pages.Count - 1].page : (pd != null ? pd.PageNumber : 1);
        int cleared = 0;
        foreach (PageRecord p in rec.pages) if (p.cleared) cleared++;
        rec.pagesCleared = cleared;
        RunManager run = RunManager.Instance;
        rec.finalLevel = run != null ? run.Level : (rec.levelUps.Count > 0 ? rec.levelUps[rec.levelUps.Count - 1].level : 0);
        rec.reflectKills = rec.killsByReflected;
        rec.deathCause = result == "Death" ? (lastDamageSource ?? "Unknown") : "";

        TuningPanel tuning = GetComponent<TuningPanel>();
        if (tuning != null)
        {
            rec.tuningChanged = tuning.EverChanged;
            rec.tuneSpawnInterval = tuning.spawnIntervalMultiplier;
            rec.tuneEnemyHealth = tuning.enemyHealthMultiplier;
            rec.tuneInkCapacity = tuning.inkCapacityMultiplier;
        }

        if (!writeLogs || now < minDurationToLog) return;
        Write();
    }

    void Write()
    {
        try
        {
            string folder = RunLogCsv.Folder;
            Directory.CreateDirectory(folder);
            string baseName = RunLogCsv.FilePrefix + startLocal.ToString("yyyyMMdd_HHmmss") + "_" + rec.result;
            string path = Path.Combine(folder, baseName + ".json");
            for (int i = 2; File.Exists(path); i++)
                path = Path.Combine(folder, baseName + "_" + i + ".json");
            File.WriteAllText(path, JsonUtility.ToJson(rec, true));
            UnityEngine.Debug.Log("[RunLog] Saved " + path);
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("[RunLog] Could not write run log: " + e.Message);
        }
    }
}
