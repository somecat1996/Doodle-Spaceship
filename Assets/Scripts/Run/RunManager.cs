using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 局内成长（MVP）：击杀掉落铅笔屑 → 经验 → 升级 → 便利贴三选一 → 模组写入 RunStats → 各系统读取。
/// 在名为 Main 的场景加载时自动创建，不改场景文件。
/// 选卡期间：Time.timeScale = 0，并临时禁用 InkSystem 和 SkillManager 组件，避免误画线、误放技能。
/// </summary>
public class RunManager : MonoBehaviour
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
        if (FindAnyObjectByType<RunManager>() != null) return;
        GameObject go = new GameObject("RunManager");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<RunManager>();
    }

    public static RunManager Instance { get; private set; }

    // ---------------- 可调参数 ----------------

    [Header("经验")]
    [Tooltip("从 n 级升到 n+1 级所需经验 = xpNeedBase + xpNeedPerLevel × n")]
    public int xpNeedBase = 10;
    public int xpNeedPerLevel = 6;
    [Tooltip("初始等级")]
    public int startLevel = 1;
    [Tooltip("每次击杀的经验 = xpPerKill + floor(敌人 money × xpPerMoney)")]
    public int xpPerKill = 1;
    public float xpPerMoney = 0.2f;
    [Tooltip("每次击杀最多掉几片铅笔屑（经验平分到各片）")]
    public int maxShavingsPerKill = 5;
    [Tooltip("场上铅笔屑上限，超过时直接加经验")]
    public int maxShavingsAlive = 150;

    [Header("铅笔屑")]
    [Tooltip("吸附半径（单位）")]
    public float magnetRadius = 2f;
    [Tooltip("拾取半径（单位）")]
    public float pickupRadius = 0.35f;
    [Tooltip("吸附初速度（单位/秒）")]
    public float magnetSpeed = 8f;
    [Tooltip("吸附速度随存在时间的增量（单位/秒²）")]
    public float magnetAcceleration = 4f;
    [Tooltip("掉落时向外散开的初速度")]
    public float shavingBurstSpeed = 2.5f;
    [Tooltip("散开后的减速系数")]
    public float shavingDrag = 5f;
    [Tooltip("铅笔屑存在时间（秒），0 = 永久")]
    public float shavingLifetime = 30f;
    public float shavingScale = 1.3f;
    public string shavingSortingLayer = "Gameobject";
    public int shavingSortingOrder = 5;

    [Header("升级选择")]
    [Tooltip("每次升级给出的卡片数")]
    public int choicesPerLevel = 3;
    [Tooltip("分裂子弹之间的夹角（度）")]
    public float splitAngle = 18f;
    [Tooltip("分裂出的子弹忽略墨线的时间（秒）")]
    public float splitReflectLock = 0.15f;

    [Header("涂鸦策反（Graffiti Turn）")]
    [Tooltip("一次画圈最多新策反几个（实际还受 RunStats.flipCap 同时上限限制）；0 = 不限")]
    public int maxFlipsPerLoop = 0;

    [Header("擦弹回墨（Graze Refill）")]
    [Tooltip("子弹离飞船多近算擦弹（世界单位）")]
    public float grazeRadius = 0.6f;
    [Tooltip("每次擦弹回复的墨水")]
    public float grazeInkPerBullet = 0.75f;
    [Tooltip("两次擦弹回墨之间的最短间隔（秒）")]
    public float grazeCooldown = 0.1f;
    [Tooltip("每秒最多通过擦弹回复多少墨水（滑动窗口 1 秒）")]
    public float grazeInkCapPerSecond = 3f;
    [Tooltip("只算已激活（离开发射者后）的敌方子弹；被墨线反弹过的、策反子弹都不算")]
    public bool grazeOnlyHostile = true;

    [Header("调试")]
    public bool debugKeys = true;
    public KeyCode debugLevelUpKey = KeyCode.F3;

    // ---------------- 运行时状态 ----------------

    public RunStats Stats { get; private set; }
    public int Level { get; private set; }
    public int Xp { get; private set; }
    public int XpToNext { get { return xpNeedBase + xpNeedPerLevel * Level; } }
    public int PendingLevelUps { get; private set; }
    public bool IsChoosing { get; private set; }
    public Transform PlayerTransform { get { return player; } }
    public int? SortingLayerId { get; private set; }

    Transform player;
    float playerSearchTimer;
    GameController gameController;
    HealthManager healthManager;
    RunUI ui;
    System.Random rng;
    int shavingsAlive;
    bool endLineShown;

    // 选卡期间临时禁用的组件及其原状态
    InkSystem blockedInk;
    bool inkWasEnabled;
    SkillManager blockedSkill;
    bool skillWasEnabled;
    int unblockAtFrame = -1;
    float savedTimeScale = 1f;

    // 已处理过的反弹子弹（每颗只加成一次；分裂出的子弹也记在这里，不会再分裂）
    readonly HashSet<BasicBullet> modifiedBullets = new HashSet<BasicBullet>();
    float pruneTimer;

    // 写入墨线系统的属性：记住"基础值"（GameController 按飞船设置的值），再乘本局加成
    class Tracked
    {
        float baseValue, lastApplied;
        bool has;
        /// <summary>当前值和上次写入的不同时（别处改过），把当前值当作新的基础值。</summary>
        public float Base(float current)
        {
            if (!has || Mathf.Abs(current - lastApplied) > 1e-4f)
            {
                baseValue = current;
                has = true;
            }
            return baseValue;
        }
        public void Mark(float applied) { lastApplied = applied; }
    }
    readonly Tracked trMaxInk = new Tracked();
    readonly Tracked trRegen = new Tracked();
    readonly Tracked trLifetime = new Tracked();
    readonly Tracked trLineWidth = new Tracked();
    readonly Tracked trEdgeRadius = new Tracked();
    readonly Tracked trLoopDamage = new Tracked();
    readonly Tracked trRefundRatio = new Tracked();
    readonly Tracked trRefundPerEnemy = new Tracked();
    int appliedMaxHealthBonus;

    // ---------------- 生命周期 ----------------

    void Awake()
    {
        Instance = this;
        Stats = new RunStats();
        Level = Mathf.Max(1, startLevel);
        rng = new System.Random(System.Environment.TickCount);

        foreach (SortingLayer l in SortingLayer.layers)
            if (l.name == shavingSortingLayer) { SortingLayerId = l.id; break; }

        CombatEvents.OnEnemyKilled += HandleEnemyKilled;
        CombatEvents.OnBulletReflected += HandleBulletReflected;
        CombatEvents.OnLoopClosed += HandleLoopClosed;
        CombatEvents.OnLevelUp += HandleLevelUpHeal;
    }

    void Start()
    {
        // 放在 Start：保证场景 UI（项目字体）已加载
        ui = RunUI.Create(this);
    }

    void OnDestroy()
    {
        CombatEvents.OnEnemyKilled -= HandleEnemyKilled;
        CombatEvents.OnBulletReflected -= HandleBulletReflected;
        CombatEvents.OnLoopClosed -= HandleLoopClosed;
        CombatEvents.OnLevelUp -= HandleLevelUpHeal;
        if (IsChoosing)
        {
            // 场景切换时正在选卡：恢复被禁用的组件（多数情况下它们也随场景销毁了）
            Unblock();
            Time.timeScale = savedTimeScale;
        }
        if (Instance == this) Instance = null;
        if (ui != null) Destroy(ui.gameObject);
    }

    void Update()
    {
        RefreshRefs();
        ApplyInkStats();
        UpdateGraze();

        if (unblockAtFrame >= 0 && Time.frameCount >= unblockAtFrame)
        {
            unblockAtFrame = -1;
            Unblock();
        }

        if (debugKeys && Input.GetKeyDown(debugLevelUpKey))
            GainLevel();

        if (IsChoosing)
        {
            // 键盘 1/2/3 也可以选
            if (ui != null && ui.IsVisible)
            {
                for (int i = 0; i < 9; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i)) ui.PickIndex(i);
            }
        }
        else if (PendingLevelUps > 0 && CanOpenChoice())
        {
            OpenChoice();
        }

        if (!endLineShown && EndPanelOpen())
        {
            endLineShown = true;
            if (ui != null) ui.ShowEndLine(EndSummary(), gameController != null ? gameController.scoreText : null);
        }

        pruneTimer += Time.unscaledDeltaTime;
        if (pruneTimer > 5f)
        {
            pruneTimer = 0f;
            modifiedBullets.RemoveWhere(b => b == null);
        }
    }

    void LateUpdate()
    {
        if (!IsChoosing) return;
        // Esc 暂停菜单关闭时会把 timeScale 设回 1；选卡还没结束，保持暂停
        Time.timeScale = 0f;
        // Esc 菜单打开时隐藏卡片，让暂停菜单可以点
        if (ui != null) ui.SetChoiceVisible(!PauseMenuOpen());
    }

    void RefreshRefs()
    {
        if (gameController == null)
            gameController = TargetService.GameController;
        if (player == null)
        {
            playerSearchTimer -= Time.unscaledDeltaTime;
            if (playerSearchTimer <= 0f)
            {
                playerSearchTimer = 0.25f;
                player = TargetService.PlayerTransform;
            }
        }
    }

    bool PauseMenuOpen()
    {
        return gameController != null && gameController.pausePanel != null && gameController.pausePanel.activeInHierarchy;
    }

    bool EndPanelOpen()
    {
        return gameController != null && gameController.endPanel != null && gameController.endPanel.activeInHierarchy;
    }

    bool CanOpenChoice()
    {
        return Time.timeScale > 0f && player != null && !PauseMenuOpen() && !EndPanelOpen();
    }

    // ---------------- 经验与升级 ----------------

    void HandleEnemyKilled(Vector3 position, GameObject enemy)
    {
        int money = 0;
        if (enemy != null)
        {
            BasicEnemy be = enemy.GetComponent<BasicEnemy>();
            if (be != null) money = be.money;
        }
        int xp = Mathf.Max(1, xpPerKill + Mathf.FloorToInt(money * xpPerMoney));
        // Yearbook：策反中的敌人死亡时铅笔屑（经验）翻倍
        if (enemy != null && Stats.allyXpMult > 1f)
        {
            BasicEnemy be = enemy.GetComponent<BasicEnemy>();
            if (be != null && be.IsAlly) xp = Mathf.Max(1, Mathf.RoundToInt(xp * Stats.allyXpMult));
        }

        if (shavingsAlive >= maxShavingsAlive)
        {
            AddXp(xp);
            return;
        }
        int n = Mathf.Clamp(xp, 1, Mathf.Max(1, maxShavingsPerKill));
        int each = xp / n;
        int rem = xp - each * n;
        for (int i = 0; i < n; i++)
        {
            PencilShaving.Spawn(this, position, each + (i < rem ? 1 : 0), rng);
            shavingsAlive++;
        }
    }

    /// <summary>铅笔屑被拾取时调用。</summary>
    public void CollectShaving(int amount)
    {
        shavingsAlive = Mathf.Max(0, shavingsAlive - 1);
        AddXp(amount);
    }

    public void AddXp(int amount)
    {
        if (amount <= 0) return;
        Xp += amount;
        while (Xp >= XpToNext)
        {
            Xp -= XpToNext;
            GainLevel();
        }
    }

    /// <summary>铅笔屑超时消失时调用（只维护计数）。</summary>
    public void OnShavingExpired()
    {
        shavingsAlive = Mathf.Max(0, shavingsAlive - 1);
    }

    void GainLevel()
    {
        Level++;
        PendingLevelUps++;
        CombatEvents.RaiseLevelUp(Level);
    }

    void OpenChoice()
    {
        List<RunMod> choices = RunModLibrary.Draw(Stats, Mathf.Max(1, choicesPerLevel), rng);
        if (choices.Count == 0)
        {
            // 模组全部拿满：不再弹窗
            PendingLevelUps = 0;
            return;
        }

        if (!IsChoosing)
        {
            IsChoosing = true;
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            unblockAtFrame = -1;
            Block();
        }
        if (ui != null) ui.ShowChoices(choices, PendingLevelUps, Stats, Pick);
    }

    void Pick(RunMod mod)
    {
        if (!IsChoosing || mod == null) return;
        mod.Apply(Stats);
        CombatEvents.RaiseModPicked(mod);
        ApplyInkStats();
        ApplyHealth();
        PendingLevelUps = Mathf.Max(0, PendingLevelUps - 1);

        if (PendingLevelUps > 0 && RunModLibrary.Draw(Stats, 1, rng).Count > 0)
        {
            OpenChoice(); // 还有排队的升级：直接换下一组卡片，保持暂停
            return;
        }

        PendingLevelUps = 0;
        IsChoosing = false;
        if (ui != null) ui.HideChoices();
        Time.timeScale = savedTimeScale;
        // 下一帧再恢复画线和技能：避免本帧的点击被当成游戏输入
        unblockAtFrame = Time.frameCount + 1;
    }

    void Block()
    {
        blockedInk = InkSystem.Instance;
        if (blockedInk != null)
        {
            inkWasEnabled = blockedInk.enabled;
            blockedInk.enabled = false;
        }
        blockedSkill = FindAnyObjectByType<SkillManager>();
        if (blockedSkill != null)
        {
            skillWasEnabled = blockedSkill.enabled;
            blockedSkill.enabled = false;
        }
    }

    void Unblock()
    {
        if (blockedInk != null) blockedInk.enabled = inkWasEnabled;
        if (blockedSkill != null) blockedSkill.enabled = skillWasEnabled;
        blockedInk = null;
        blockedSkill = null;
    }

    // ---------------- 属性写入各系统 ----------------

    /// <summary>
    /// 把 RunStats 写进墨线系统。每帧检查：若别处（GameController 按飞船设置）改了基础值，会以新值为基础重新相乘。
    /// </summary>
    void ApplyInkStats()
    {
        InkSystem ink = InkSystem.Instance;
        if (ink == null) return;
        RunStats s = Stats;

        float maxInk = trMaxInk.Base(ink.maxInk) * s.inkCapacityMult;
        float regen = trRegen.Base(ink.inkRegenPerSecond) * s.inkRegenMult;
        if (Mathf.Abs(ink.maxInk - maxInk) > 1e-4f || Mathf.Abs(ink.inkRegenPerSecond - regen) > 1e-4f)
            ink.SetInkStats(maxInk, regen, false);
        trMaxInk.Mark(ink.maxInk);
        trRegen.Mark(ink.inkRegenPerSecond);

        ink.strokeLifetime = trLifetime.Base(ink.strokeLifetime) + s.inkLifetimeBonus;
        trLifetime.Mark(ink.strokeLifetime);

        // 粗细只影响之后新画的笔画
        ink.lineWidth = trLineWidth.Base(ink.lineWidth) * s.inkThicknessMult;
        trLineWidth.Mark(ink.lineWidth);
        ink.edgeRadius = trEdgeRadius.Base(ink.edgeRadius) * s.inkThicknessMult;
        trEdgeRadius.Mark(ink.edgeRadius);

        ink.loopDamage = Mathf.RoundToInt(trLoopDamage.Base(ink.loopDamage)) + s.loopDamageBonus;
        trLoopDamage.Mark(ink.loopDamage);
        ink.loopInkRefundRatio = trRefundRatio.Base(ink.loopInkRefundRatio) * s.loopRefundMult;
        trRefundRatio.Mark(ink.loopInkRefundRatio);
        ink.loopInkRefundPerEnemy = trRefundPerEnemy.Base(ink.loopInkRefundPerEnemy) * s.loopRefundMult;
        trRefundPerEnemy.Mark(ink.loopInkRefundPerEnemy);
    }

    void ApplyHealth()
    {
        int add = Stats.maxHealthBonus - appliedMaxHealthBonus;
        int heal = Stats.pendingHeal;
        if (add <= 0 && heal <= 0) return;

        if (healthManager == null)
            healthManager = TargetService.HealthManager;
        if (healthManager == null) return;

        healthManager.AddMaxHealth(Mathf.Max(0, add), Mathf.Max(0, heal));
        appliedMaxHealthBonus = Stats.maxHealthBonus;
        Stats.pendingHeal = 0;
    }

    /// <summary>子弹第一次被墨线反弹：加速、加伤害、分裂。</summary>
    void HandleBulletReflected(BasicBullet bullet, bool first)
    {
        if (!first || bullet == null || modifiedBullets.Contains(bullet)) return;
        modifiedBullets.Add(bullet);

        RunStats s = Stats;
        if (Mathf.Abs(s.reflectSpeedMult - 1f) > 1e-4f)
            bullet.speed = Mathf.Max(1, Mathf.RoundToInt(bullet.speed * s.reflectSpeedMult));
        bullet.damage += s.reflectDamageBonus;

        Rigidbody2D rb = bullet.GetComponent<Rigidbody2D>();
        if (rb == null) return;
        Vector2 dir = rb.linearVelocity;
        if (dir.sqrMagnitude < 1e-8f) return;
        dir.Normalize();
        rb.linearVelocity = dir * bullet.speed;

        int count = Mathf.Max(1, s.reflectSplitCount);
        if (count <= 1) return;

        // 分裂：以反弹方向为中心对称展开；原子弹取第一个方向，其余为复制体
        for (int i = 0; i < count; i++)
        {
            float off = (i - (count - 1) * 0.5f) * splitAngle;
            Vector2 d = Quaternion.Euler(0, 0, off) * dir;
            if (i == 0)
            {
                bullet.Redirect(d, splitReflectLock);
                continue;
            }
            GameObject clone = Instantiate(bullet.gameObject, bullet.transform.position, bullet.transform.rotation);
            BasicBullet cb = clone.GetComponent<BasicBullet>();
            if (cb == null) continue;
            modifiedBullets.Add(cb); // 复制体不再加成、不再分裂
            cb.SetAlly(bullet.IsAllyBullet, bullet.AllyHoming); // 阵营是非序列化字段，Instantiate 不会复制
            StartCoroutine(RedirectAfterStart(cb, d));
        }
    }

    /// <summary>复制体的 Start 会重置方向（如 PrismBullet 重新瞄准玩家），所以等一帧后再设置方向。</summary>
    IEnumerator RedirectAfterStart(BasicBullet b, Vector2 dir)
    {
        if (b != null) b.Redirect(dir, splitReflectLock); // 先设一次，第一帧也大致朝对的方向
        yield return null;
        if (b != null) b.Redirect(dir, splitReflectLock);
    }

    // ---------------- 第二批模组 ----------------

    readonly List<BasicEnemy> flipCandidates = new List<BasicEnemy>();

    /// <summary>Graffiti Turn：画圈结算后，圈内没被擦掉的敌人被策反；已策反的刷新时间。</summary>
    void HandleLoopClosed(List<Vector2> poly, List<BasicEnemy> inside)
    {
        RunStats s = Stats;
        if (!s.flipOnLoop || inside == null || inside.Count == 0) return;

        Vector2 center = Vector2.zero;
        if (poly != null && poly.Count > 0)
        {
            foreach (Vector2 p in poly) center += p;
            center /= poly.Count;
        }

        flipCandidates.Clear();
        foreach (BasicEnemy e in inside)
        {
            if (e == null || e.health <= 0 || !e.canFlip) continue;
            if (e.IsAlly)
                EnemyFaction.Flip(e, s.flipDuration); // 已策反：刷新时间，不占新名额
            else
                flipCandidates.Add(e);
        }
        if (flipCandidates.Count == 0) return;

        int slots = Mathf.Max(0, s.flipCap) - CountAllies();
        if (maxFlipsPerLoop > 0) slots = Mathf.Min(slots, maxFlipsPerLoop);
        if (slots <= 0) return;

        // 名额不够时优先策反离圈中心近的
        flipCandidates.Sort((a, b) =>
            ((Vector2)a.transform.position - center).sqrMagnitude.CompareTo(((Vector2)b.transform.position - center).sqrMagnitude));
        for (int i = 0; i < flipCandidates.Count && i < slots; i++)
            EnemyFaction.Flip(flipCandidates[i], s.flipDuration);
        flipCandidates.Clear();
    }

    static int CountAllies()
    {
        int n = 0;
        foreach (EnemyFaction f in FindObjectsByType<EnemyFaction>(FindObjectsSortMode.None))
            if (f.enabled && f.Remaining > 0f) n++;
        return n;
    }

    /// <summary>Double Tape：每升 healEveryLevels 级回 1 血。</summary>
    void HandleLevelUpHeal(int level)
    {
        int every = Stats.healEveryLevels;
        if (every <= 0 || level % every != 0) return;
        Stats.pendingHeal += 1;
        ApplyHealth();
    }

    // 擦弹回墨状态
    readonly List<Collider2D> grazeHits = new List<Collider2D>();
    readonly Queue<KeyValuePair<float, float>> grazeHistory = new Queue<KeyValuePair<float, float>>(); // (时间, 回墨量)
    float grazeWindowSum;
    float nextGrazeTime;
    ContactFilter2D grazeFilter;
    bool grazeFilterReady;

    /// <summary>
    /// Graze Refill：子弹进入飞船 grazeRadius 范围时回墨。每颗子弹一生只触发一次（BasicBullet.Grazed，回池重置），
    /// 两次回墨至少间隔 grazeCooldown 秒，且 1 秒内最多回 grazeInkCapPerSecond 墨水。
    /// </summary>
    void UpdateGraze()
    {
        if (!Stats.grazeRefill || IsChoosing || Time.timeScale <= 0f || player == null) return;
        InkSystem ink = InkSystem.Instance;
        if (ink == null || !ink.inkEnabled) return;

        float now = Time.time;
        while (grazeHistory.Count > 0 && now - grazeHistory.Peek().Key > 1f)
            grazeWindowSum -= grazeHistory.Dequeue().Value;
        if (grazeHistory.Count == 0) grazeWindowSum = 0f;

        if (!grazeFilterReady)
        {
            grazeFilter = new ContactFilter2D();
            grazeFilter.useTriggers = true;
            grazeFilter.useLayerMask = false;
            grazeFilterReady = true;
        }
        grazeHits.Clear();
        Physics2D.OverlapCircle(player.position, grazeRadius, grazeFilter, grazeHits);

        foreach (Collider2D c in grazeHits)
        {
            if (c == null || !c.CompareTag("Bullet")) continue; // 只算已激活的子弹
            BasicBullet b = c.GetComponentInParent<BasicBullet>();
            if (b == null || b.Grazed) continue;
            if (grazeOnlyHostile && (b.IsAllyBullet || b.IsReflected)) continue;
            b.Grazed = true; // 即使本次因冷却/上限没回墨，这颗子弹也不再计入

            if (now < nextGrazeTime) continue;
            float amount = Mathf.Min(grazeInkPerBullet, grazeInkCapPerSecond - grazeWindowSum);
            if (amount <= 0f) continue;
            ink.AddInk(amount);
            grazeWindowSum += amount;
            grazeHistory.Enqueue(new KeyValuePair<float, float>(now, amount));
            nextGrazeTime = now + grazeCooldown;
        }
    }

    // ---------------- 结算 ----------------

    public string ModListText()
    {
        List<string> parts = new List<string>();
        foreach (string id in Stats.TakenIds)
        {
            RunMod m = RunModLibrary.Get(id);
            if (m == null) continue;
            int n = Stats.GetStacks(id);
            parts.Add(n > 1 ? m.displayName + " x" + n : m.displayName);
        }
        return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "none";
    }

    string EndSummary()
    {
        return "LEVEL " + Level + "   MODS: " + ModListText();
    }
}
