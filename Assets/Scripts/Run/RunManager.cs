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

    [Header("倒戈名额（T35 起由辣条触发；原 Graffiti Turn）")]
    [Tooltip("一次画圈最多新策反几个（实际还受 RunStats.flipCap 同时上限限制）；0 = 不限")]
    public int maxFlipsPerLoop = 0;

    [Header("倒戈（T10）：统一标记、结束时墨水爆开、各敌人的倒戈行为")]
    public AllySettings ally = new AllySettings();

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

    [Header("兜底奖励卡（模组池耗尽时补满三选一）")]
    public FallbackCardTuning fallbackCards = new FallbackCardTuning();

    [Header("装备槽（T34 起只剩 Pen：第 1 次升级选笔；技能和飞机在主菜单选）")]
    public LoadoutTuning loadout = new LoadoutTuning();
    [Tooltip("局外飞机自带的特点（T34：UFO 受击判定缩小）")]
    public ShipTraitTuning shipTraits = new ShipTraitTuning();

    [Header("超级模组（第三批）")]
    [Tooltip("升到这些等级时，这次升级改为从超级模组里三选一")]
    public int[] superModLevels = { 10, 20, 30 };
    [Tooltip("超级模组选择时的副标题（实际显示本地化表 run.super_subtitle；表里没有时才用这里）")]
    public string superSubtitle = "SUPER MOD! Pick one pink note";

    [Header("调试")]
    public bool debugKeys = true;
    [Tooltip("直接给一次超级模组选择")]
    public KeyCode debugSuperModKey = KeyCode.F6;
    public KeyCode debugLevelUpKey = KeyCode.F3;
    [Tooltip("循环切换笔（Pencil → Fountain → Highlighter → Correction Tape）")]
    public KeyCode debugCyclePenKey = KeyCode.F5;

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

    // 选卡期间是否持有 GameplayInputBlock（禁用画线和技能）
    bool holdingInput;
    int unblockAtFrame = -1;
    float savedTimeScale = 1f;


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

    // 装备槽
    SkillManager skillManager;
    float skillSearchTimer;
    Transform hitboxAppliedTo;      // 已按 hitboxScale 缩放过碰撞体的飞船
    float hitboxApplied = 1f;       // 已应用的缩放
    /// <summary>已经应用到当前飞船受击碰撞体上的缩放（测试用，T34）。</summary>
    public float HitboxApplied { get { return hitboxApplied; } }
    /// <summary>当前这组卡片属于哪个装备槽（null = 普通模组）。</summary>
    public LoadoutSlot? CurrentSlot { get; private set; }

    // ---------------- 课间（Pages/Intermission）和精英（Pages/EnemyPageScaling）用的钩子 ----------------

    /// <summary>击杀经验（铅笔屑）倍率：返回值乘到这次击杀的经验上（精英 ×2）。null = 不改。</summary>
    public static System.Func<GameObject, float> KillXpMultiplier;
    /// <summary>本局累计拾取的铅笔屑（经验）总量；课间 Snack Shop 用它减去已花掉的数量作为余额。</summary>
    public int TotalShavingsCollected { get; private set; }

    // ---------------- 生命周期 ----------------

    void Awake()
    {
        Instance = this;
        Stats = new RunStats();
        ApplyShipTraits(Stats);
        Level = Mathf.Max(1, startLevel);
        rng = new System.Random(System.Environment.TickCount);

        foreach (SortingLayer l in SortingLayer.layers)
            if (l.name == shavingSortingLayer) { SortingLayerId = l.id; break; }

        CombatEvents.OnEnemyKilled += HandleEnemyKilled;
        CombatEvents.OnBulletReflected += HandleBulletReflected;
        CombatEvents.OnLoopClosed += HandleLoopClosed;
        CombatEvents.OnLevelUp += HandleLevelUpHeal;

        // 第三批模组：主题模组（老师巡视）和超级模组的运行时效果
        gameObject.AddComponent<ThemeMods>();
        gameObject.AddComponent<SuperModRunner>();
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
        Unblock(); // 正在选卡或还在等下一帧恢复：都要归还引用计数
        if (IsChoosing)
        {
            // 场景切换时正在选卡：恢复时间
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
        if (debugKeys && Input.GetKeyDown(debugCyclePenKey))
        {
            Stats.pen = InkPens.Next(Stats.pen); // 只影响之后新画的笔画
            Debug.Log("[RunManager] Pen -> " + RunLoadout.PenName(Stats.pen));
        }
        if (debugKeys && Input.GetKeyDown(debugSuperModKey) && !IsChoosing)
        {
            // 不升级，直接排一次超级模组选择
            Stats.pendingSuperPicks++;
            PendingLevelUps++;
        }

        ApplyLoadout();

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
        DropShavings(position, enemy);
    }

    /// <summary>
    /// 按"打死这个敌人"掉铅笔屑（经验）。击杀时由 OnEnemyKilled 调用；
    /// 倒戈结束墨水爆开、敌人消失时（不算击杀）由 AllyInkBurst 调用（T10，Yearbook 照常翻倍）。
    /// </summary>
    public void DropShavings(Vector3 position, GameObject enemy)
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
        if (enemy != null && KillXpMultiplier != null)
            xp = Mathf.Max(1, Mathf.RoundToInt(xp * KillXpMultiplier(enemy)));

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
        TotalShavingsCollected += amount;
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
        if (IsSuperLevel(Level)) Stats.pendingSuperPicks++; // 这次升级改为超级模组选择
        CombatEvents.RaiseLevelUp(Level);
    }

    /// <summary>
    /// 下一组卡片：装备槽（T34 起只有 Pen）还没选完时给当前槽的候选（没有候选的槽跳过），
    /// 否则抽普通模组。slot 为 null 表示普通模组。
    /// </summary>
    List<RunMod> NextChoices(out LoadoutSlot? slot)
    {
        slot = null;
        // 超级模组（第 10/20/30 级、F6）：替换这次的普通模组抽卡；没有可选的超级模组时退回普通抽卡
        CurrentIsSuper = false;
        if (Stats.pendingSuperPicks > 0)
        {
            List<RunMod> supers = RunSuperMods.Draw(Stats, Mathf.Max(1, choicesPerLevel), rng);
            if (supers.Count > 0)
            {
                CurrentIsSuper = true;
                return supers;
            }
            Stats.pendingSuperPicks = 0;
        }
        while (loadout.enabled && Stats.loadoutStep < RunLoadout.Order.Length)
        {
            LoadoutSlot s = RunLoadout.Order[Stats.loadoutStep];
            List<RunMod> options = RunLoadout.Options(s, loadout);
            if (options.Count > 0)
            {
                slot = s;
                return options;
            }
            Stats.loadoutStep++; // 这个槽没有可选项：跳过
        }
        // 普通模组：不够一组（包括全部拿满）时用兜底奖励卡补齐，保证升级总有卡可选
        List<RunMod> mods = RunModLibrary.Draw(Stats, Mathf.Max(1, choicesPerLevel), rng);
        RunFallbackCards.FillUp(mods, Mathf.Max(1, choicesPerLevel), fallbackCards);
        return mods;
    }

    SkillManager FindSkillManager()
    {
        if (skillManager == null)
            skillManager = FindAnyObjectByType<SkillManager>();
        return skillManager;
    }

    void OpenChoice()
    {
        LoadoutSlot? slot;
        List<RunMod> choices = NextChoices(out slot);
        CurrentSlot = slot;
        if (choices.Count == 0)
        {
            // 模组全部拿满且关闭了兜底奖励卡（fallbackCards.enabled = false）：不再弹窗
            PendingLevelUps = 0;
            return;
        }

        if (!IsChoosing)
        {
            IsChoosing = true;
            savedTimeScale = HitFeedback.UnstoppedTimeScale(); // 顿帧中（T17）也按 1 保存
            Time.timeScale = 0f;
            unblockAtFrame = -1;
            Block();
        }
        string subtitle = slot.HasValue ? RunLoadout.SlotSubtitle(slot.Value) : (CurrentIsSuper ? Loc.Get("run.super_subtitle", superSubtitle) : null);
        if (ui != null) ui.ShowChoices(choices, PendingLevelUps, Stats, Pick, subtitle);
    }

    /// <summary>当前这组卡片是否是超级模组。</summary>
    public bool CurrentIsSuper { get; private set; }

    bool IsSuperLevel(int level)
    {
        if (superModLevels == null) return false;
        foreach (int l in superModLevels)
            if (l == level) return true;
        return false;
    }

    /// <summary>还有没有可以弹出的卡片（超级模组、装备槽或普通模组）。</summary>
    bool HasMoreChoices()
    {
        if (Stats.pendingSuperPicks > 0 && RunSuperMods.Draw(Stats, 1, rng).Count > 0) return true;
        if (loadout.enabled && Stats.loadoutStep < RunLoadout.Order.Length)
        {
            LoadoutSlot? slot;
            if (NextChoices(out slot).Count > 0) return true;
        }
        if (fallbackCards != null && fallbackCards.enabled && RunFallbackCards.Build(fallbackCards).Count > 0) return true;
        return RunModLibrary.Draw(Stats, 1, rng).Count > 0;
    }

    void Pick(RunMod mod)
    {
        if (!IsChoosing || mod == null) return;
        mod.Apply(Stats);
        CombatEvents.RaiseModPicked(mod);
        ApplyInkStats();
        ApplyHealth();
        ApplyLoadout();
        PendingLevelUps = Mathf.Max(0, PendingLevelUps - 1);

        if (PendingLevelUps > 0 && HasMoreChoices())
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

    /// <summary>课间（Snack Shop 等）直接给一个模组：和选卡相同的结算，但不消耗升级次数。</summary>
    public void ApplyModExternally(RunMod mod)
    {
        if (mod == null) return;
        mod.Apply(Stats);
        CombatEvents.RaiseModPicked(mod);
        ApplyInkStats();
        ApplyHealth();
        ApplyLoadout();
    }

    // ---------------- 调试面板（T19）----------------

    /// <summary>调试：立即升一级（和 F3 相同）。</summary>
    public void DebugGainLevel() { GainLevel(); }

    /// <summary>调试：直接获得 / 叠一层模组（不发 OnModPicked，不计入图鉴）。装备卡不推进装备槽进度。</summary>
    public void DebugApplyMod(RunMod mod)
    {
        if (mod == null) return;
        int step = Stats.loadoutStep;
        bool loadoutCard = !string.IsNullOrEmpty(mod.slotLabel);
        mod.Apply(Stats);
        if (loadoutCard) Stats.loadoutStep = step;
        ApplyInkStats();
        ApplyHealth();
        ApplyLoadout();
    }

    /// <summary>
    /// 调试：移除一层模组。模组的效果没法单独撤销，所以用一份新的 RunStats 按获得顺序重放其余模组
    /// （不回血；装备槽进度、待选超级模组次数保留）。找不到定义的 id 只保留层数。
    /// </summary>
    public void DebugRemoveMod(string id)
    {
        RunStats old = Stats;
        if (string.IsNullOrEmpty(id) || old.GetStacks(id) <= 0) return;
        RunStats s = new RunStats();
        foreach (string tid in old.TakenIds)
        {
            int k = old.GetStacks(tid) - (tid == id ? 1 : 0);
            RunMod m = DebugFindMod(tid);
            for (int i = 0; i < k; i++)
            {
                if (m != null) m.Apply(s);
                else s.AddStack(tid);
            }
        }
        s.pendingHeal = 0;
        s.pendingSuperPicks = old.pendingSuperPicks;
        s.loadoutStep = old.loadoutStep;
        // 笔不一定来自卡片（F5 / 调试面板切笔，T36）：除非移除的就是笔卡，否则保留当前的笔，
        // 不然用 F5 切到辣条后移除任何模组都会退回铅笔（倒戈模组还在，画圈却不倒戈了）
        if (!id.StartsWith("pen_"))
        {
            s.pen = old.pen;
            s.penChosen = old.penChosen;
        }
        s.flipOnLoop = old.flipOnLoop; // 调试开关，不是模组
        ApplyShipTraits(s); // 飞机自带的特点不是模组，重放时补上（T34）
        Stats = s;
        ApplyInkStats();
        ApplyHealth();
        ApplyLoadout();
    }

    /// <summary>调试：按 id 找模组定义（普通、超级、装备卡）。</summary>
    public RunMod DebugFindMod(string id)
    {
        foreach (RunMod m in DebugAllMods()) if (m.id == id) return m;
        return null;
    }

    /// <summary>调试面板列出的全部模组：普通、超级、笔。</summary>
    public List<RunMod> DebugAllMods()
    {
        List<RunMod> list = new List<RunMod>();
        list.AddRange(RunModLibrary.All);
        list.AddRange(RunSuperMods.All);
        LoadoutTuning t = new LoadoutTuning();
        t.offerPencil = true;
        list.AddRange(RunLoadout.Options(LoadoutSlot.Pen, t));
        return list;
    }

    /// <summary>课间（Desk Mate）：额外给 n 次选卡（不涨等级），时间恢复后按普通升级弹出。</summary>
    public void GrantBonusChoices(int n)
    {
        if (n > 0) PendingLevelUps += n;
    }

    // 画线和技能的禁用走 GameplayInputBlock（引用计数，和课间 / 选卡共用）
    void Block()
    {
        if (holdingInput) return;
        holdingInput = true;
        GameplayInputBlock.Acquire();
    }

    void Unblock()
    {
        if (!holdingInput) return;
        holdingInput = false;
        GameplayInputBlock.Release();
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
        if (add == 0 && heal <= 0) return;

        if (healthManager == null)
            healthManager = TargetService.HealthManager;
        if (healthManager == null) return;

        if (add < 0)
            healthManager.RemoveMaxHealth(-add); // 飞船特性 Paper Plane：生命上限减少
        healthManager.AddMaxHealth(Mathf.Max(0, add), Mathf.Max(0, heal));
        appliedMaxHealthBonus = Stats.maxHealthBonus;
        Stats.pendingHeal = 0;
    }

    /// <summary>子弹第一次被墨线反弹：加速、加伤害、分裂。</summary>
    void HandleBulletReflected(BasicBullet bullet, bool first)
    {
        // 每颗子弹每次出池只加成一次（标记在子弹上，回池时清掉；以前记在 HashSet 里，池化子弹复用后再也拿不到加成）
        if (!first || bullet == null || bullet.ReflectBonusApplied) return;
        bullet.ReflectBonusApplied = true;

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
            cb.ReflectBonusApplied = true; // 复制体不再加成、不再分裂（属性不序列化，Instantiate 不会复制，要手动设）
            cb.SetAlly(bullet.IsAllyBullet, bullet.AllyHoming); // 阵营是非序列化字段，Instantiate 不会复制
            cb.CopySpeedScaleFrom(bullet); // 计算器 / 修正液怪的慢弹：复制体也保持慢速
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

    /// <summary>本局画圈会不会让圈住的敌人倒戈：拿着辣条（T35），或者调试开关 RunStats.flipOnLoop。</summary>
    public bool LoopFlipsEnemies { get { return Stats != null && (Stats.pen == PenType.SpicyStrip || Stats.flipOnLoop); } }

    /// <summary>
    /// 这次画圈的倒戈已经在 InkSystem.ResolveLoop 里（扣血之前）处理过了：随后的 OnLoopClosed 不再处理，避免同一个敌人被处理两次。
    /// 只在 ResolveLoop 结算这一个圈的期间为 true。
    /// </summary>
    public bool LoopFlipsResolved { get; set; }

    /// <summary>
    /// 挑倒戈名额并倒戈（T35 从 HandleLoopClosed 抽出来）：圈内能倒戈（canFlip）的普通敌人里，已倒戈的只刷新时间、不占名额；
    /// 其余按"离圈心近的优先"倒戈，一次最多 flipCap 个（再受 maxFlipsPerLoop 限制）。
    /// 名额满（12-11，PLAYTEST 第 54 条）：空名额 = flipCap − 现有倒戈数，不够时按倒戈先后（EnemyFaction.TurnOrder）挤掉最早倒戈的，
    /// 先倒戈新的，再让被挤掉的走 BreakAndBurst（墨水爆开、给一次金币、消失）；先后顺序只看倒戈时间，这次圈里刚刷新时间的旧倒戈也可能被挤掉。
    /// 圈住的超过 flipCap 个时，多出来的照常扣血（不挤掉这次新倒戈的）。
    /// 跳过已死（含本帧刚死的 IsDead）和降落中的敌人。newlyFlipped 不为 null 时把本次新倒戈的敌人加进去（不含只刷新时间的）。
    /// 不检查笔：调用方决定这次画圈要不要倒戈（见 LoopFlipsEnemies）。
    /// </summary>
    public void FlipEnemiesInLoop(List<Vector2> poly, List<BasicEnemy> inside, List<BasicEnemy> newlyFlipped)
    {
        RunStats s = Stats;
        if (s == null || inside == null || inside.Count == 0) return;

        Vector2 center = Vector2.zero;
        if (poly != null && poly.Count > 0)
        {
            foreach (Vector2 p in poly) center += p;
            center /= poly.Count;
        }

        flipCandidates.Clear();
        foreach (BasicEnemy e in inside)
        {
            if (e == null || e.health <= 0 || e.IsDead || e.IsDropping || !e.canFlip) continue;
            if (e.IsAlly)
                EnemyFaction.Flip(e, s.flipDuration); // 已策反：刷新时间，不占新名额
            else if (!flipCandidates.Contains(e))
                flipCandidates.Add(e);
        }
        if (flipCandidates.Count == 0) return;

        int cap = Mathf.Max(0, s.flipCap);
        int want = Mathf.Min(flipCandidates.Count, cap);
        if (maxFlipsPerLoop > 0) want = Mathf.Min(want, maxFlipsPerLoop);
        int free = Mathf.Max(0, cap - CountAllies());
        displaced.Clear();
        if (want > free) OldestAllies(want - free, displaced); // 名额满：挤掉最早倒戈的
        int slots = Mathf.Min(want, free + displaced.Count);
        if (slots <= 0) { flipCandidates.Clear(); displaced.Clear(); return; }

        // 名额不够时优先策反离圈中心近的
        flipCandidates.Sort((a, b) =>
            ((Vector2)a.transform.position - center).sqrMagnitude.CompareTo(((Vector2)b.transform.position - center).sqrMagnitude));
        for (int i = 0; i < flipCandidates.Count && i < slots; i++)
        {
            BasicEnemy e = flipCandidates[i];
            if (EnemyFaction.Flip(e, s.flipDuration) != null && newlyFlipped != null) newlyFlipped.Add(e);
        }
        flipCandidates.Clear();
        // 新的先倒戈、再爆开旧的：爆开只伤原阵营敌人，不会把刚倒戈的炸死
        foreach (EnemyFaction f in displaced)
            if (f != null) f.BreakAndBurst();
        displaced.Clear();
    }

    readonly List<EnemyFaction> displaced = new List<EnemyFaction>();

    /// <summary>按倒戈先后（TurnOrder 从小到大）挑出最早倒戈的 n 个（不足 n 个时全给）。</summary>
    static void OldestAllies(int n, List<EnemyFaction> result)
    {
        List<EnemyFaction> all = new List<EnemyFaction>();
        foreach (EnemyFaction f in FindObjectsByType<EnemyFaction>(FindObjectsSortMode.None))
            if (f.enabled && f.Remaining > 0f && f.Enemy != null && !f.Enemy.IsDead) all.Add(f);
        all.Sort((a, b) => a.TurnOrder.CompareTo(b.TurnOrder));
        for (int i = 0; i < all.Count && result.Count < n; i++) result.Add(all[i]);
    }

    /// <summary>
    /// 画圈结算之后（CombatEvents.OnLoopClosed）：拿着辣条或开了 flipOnLoop 时，圈内活着的敌人倒戈。
    /// 正常画圈时辣条的倒戈已经在 ResolveLoop 里先做了（LoopFlipsResolved），这里跳过；
    /// 走到这里的是别处直接发的 OnLoopClosed（测试、调试），或只开了 flipOnLoop 调试开关（旧规则：先扣血，活下来的倒戈）。
    /// </summary>
    void HandleLoopClosed(List<Vector2> poly, List<BasicEnemy> inside)
    {
        if (LoopFlipsResolved || !LoopFlipsEnemies) return;
        FlipEnemiesInLoop(poly, inside, null);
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

    // ---------------- 装备槽 ----------------

    /// <summary>
    /// 开局写入局外飞机带来的本局数值（T34）：hullTrait = 当前飞机名，hitboxScale = 这架飞机的受击碰撞体缩放（UFO 0.6）。
    /// </summary>
    void ApplyShipTraits(RunStats s)
    {
        SaveData data = SaveSystem.Data;
        string ship = data != null ? data.activeShip : null;
        s.hullTrait = string.IsNullOrEmpty(ship) ? null : ship;
        s.hitboxScale = shipTraits != null ? Mathf.Max(0.05f, shipTraits.HitboxScaleFor(ship)) : 1f;
    }

    /// <summary>把本局数值应用到飞船：受击碰撞体缩放（UFO）。每帧检查，飞船或技能管理器晚出现时也能补上。</summary>
    void ApplyLoadout()
    {
        if (skillManager == null)
        {
            skillSearchTimer -= Time.unscaledDeltaTime;
            if (skillSearchTimer <= 0f)
            {
                skillSearchTimer = 0.5f;
                FindSkillManager();
            }
        }
        ApplyHitbox();
    }

    /// <summary>UFO：按 RunStats.hitboxScale 缩放飞船的受击碰撞体（挂 PlayerCollider 的物体上的 Collider2D）。</summary>
    void ApplyHitbox()
    {
        if (player == null) return;
        if (hitboxAppliedTo != player)
        {
            hitboxAppliedTo = player; // 新飞船：碰撞体是预制体原始大小
            hitboxApplied = 1f;
        }
        float want = Mathf.Max(0.05f, Stats.hitboxScale);
        if (Mathf.Abs(want - hitboxApplied) < 1e-4f) return;
        float k = want / hitboxApplied;
        foreach (PlayerCollider pc in player.GetComponentsInChildren<PlayerCollider>(true))
            foreach (Collider2D c in pc.GetComponents<Collider2D>())
                ScaleCollider(c, k);
        hitboxApplied = want;
    }

    static void ScaleCollider(Collider2D c, float k)
    {
        CircleCollider2D circle = c as CircleCollider2D;
        if (circle != null) { circle.radius *= k; return; }
        CapsuleCollider2D capsule = c as CapsuleCollider2D;
        if (capsule != null) { capsule.size *= k; return; }
        BoxCollider2D box = c as BoxCollider2D;
        if (box != null) { box.size *= k; return; }
        PolygonCollider2D poly = c as PolygonCollider2D;
        if (poly != null)
        {
            for (int p = 0; p < poly.pathCount; p++)
            {
                Vector2[] path = poly.GetPath(p);
                Vector2 center = Vector2.zero;
                foreach (Vector2 v in path) center += v;
                if (path.Length > 0) center /= path.Length;
                for (int i = 0; i < path.Length; i++)
                    path[i] = center + (path[i] - center) * k; // 绕路径中心缩放
                poly.SetPath(p, path);
            }
        }
    }

    /// <summary>本局的笔 / 技能 / 飞机，例如 "PEN: Highlighter   SKILL: Tape Shield   SHIP: UFO"（T34：技能、飞机来自主菜单）。</summary>
    public string LoadoutText()
    {
        // 每帧被 HUD 调用：内容没变时返回缓存，避免每帧拼字符串
        string activeSkill = skillManager != null ? skillManager.ActiveSkillName : null;
        if (loadoutCache != null && cachedPen == Stats.pen && cachedHull == Stats.hullTrait && cachedActiveSkill == activeSkill)
            return loadoutCache;
        cachedPen = Stats.pen;
        cachedHull = Stats.hullTrait;
        cachedActiveSkill = activeSkill;
        loadoutCache = Loc.Format("run.loadout", RunLoadout.PenLabel(Stats.pen), RunLoadout.SkillLabel(activeSkill), RunLoadout.ShipLabel(Stats.hullTrait));
        return loadoutCache;
    }

    string loadoutCache, cachedHull, cachedActiveSkill;
    PenType cachedPen;

    // ---------------- 结算 ----------------

    public string ModListText()
    {
        List<string> parts = new List<string>();
        foreach (string id in Stats.TakenIds)
        {
            RunMod m = RunModLibrary.Get(id) ?? RunSuperMods.Get(id);
            if (m == null) continue;
            int n = Stats.GetStacks(id);
            parts.Add(n > 1 ? m.displayName + " x" + n : m.displayName);
        }
        return parts.Count > 0 ? string.Join(Loc.IsChinese ? "、" : ", ", parts.ToArray()) : Loc.Get("run.none");
    }

    string EndSummary()
    {
        FindSkillManager();
        return Loc.Format("run.summary", Level, LoadoutText(), ModListText());
    }
}
