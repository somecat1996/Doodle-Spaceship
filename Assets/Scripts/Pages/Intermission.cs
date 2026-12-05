using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>课间节点。</summary>
public enum BreakNode { SnackShop, DeskMate, SwapPaper, Nap }

/// <summary>下一页的敌人组合偏向（Swap Paper）。</summary>
public enum EnemyBias { None, Shooters, Chargers }

/// <summary>
/// 课间选路：每页 Boss 被击败、"PAGE CLEAR!" 停顿之后、翻页（PageTurnStarted / 卷页）之前，由 PageDirector 调用 Run()。
/// 暂停游戏（timeScale = 0，禁用 InkSystem 和 SkillManager，清掉场上敌方子弹），显示 "BREAK TIME" 和随机 3 个节点（便利贴）：
///  Snack Shop：花本局铅笔屑买 1 个模组（3 选 1，价格 = shopBasePrice + shopPricePerPage × 页序号；余额不够时不能选）
///  Desk Mate ：随机事件，二选一
///  Swap Paper：预览下一页的两种纸，二选一；决定下一页的纸面和敌人组合偏向（偏射手型 / 偏冲撞型）
///  Nap       ：回复 napHeal 点生命
/// 选完才返回，PageDirector 接着发 PageTurnStarted 播放卷页。最后一页 Boss 之后不调用（直接结算）。
///
/// 铅笔屑余额 = RunManager.TotalShavingsCollected（本局累计拾取的经验）- 已花掉的。花铅笔屑不扣经验和等级。
/// "下一页"的修正（敌人 +20%、敌人偏向、纸面、精英概率加成）记在这里，由 PageDirector.BeginPage / EnemyPageScaling 读取。
/// </summary>
public class Intermission : MonoBehaviour
{
    public static Intermission Instance { get; private set; }

    [Header("课间")]
    [Tooltip("关掉后 Boss 之后直接翻页（旧流程）")]
    public bool breakEnabled = true;
    [Tooltip("每次给出几个节点（最多 4 个）")]
    public int nodesOffered = 3;
    [Tooltip("开课间时清掉场上的敌方子弹")]
    public bool clearBulletsOnOpen = true;
    [Tooltip("课间结束后给玩家的无敌时间（秒，游戏时间）")]
    public float invulnerableAfterBreak = 0.5f;
    [Tooltip("返回上一层（节点列表）的按键")]
    public KeyCode backKey = KeyCode.Backspace;

    [Header("Snack Shop")]
    [Tooltip("第 1 页之后的课间价格")]
    public int shopBasePrice = 40;
    [Tooltip("之后每页涨价")]
    public int shopPricePerPage = 25;
    public int shopModChoices = 3;

    [Header("Desk Mate")]
    [Tooltip("\"下一页敌人 +20%\"：生成间隔除以 (1 + 该值)，同屏上限乘以 (1 + 该值)")]
    public float deskMateEnemyBoost = 0.2f;
    [Tooltip("\"gain n mods\" 给的额外选卡次数")]
    public int deskMateBonusMods = 2;
    public int deskMateMaxHealth = 1;
    [Tooltip("墨水上限加成（乘到本局 inkCapacityMult 上）")]
    public float deskMateInkCapacity = 0.15f;
    [Tooltip("下一页精英概率加成")]
    public float deskMateEliteBonus = 0.1f;
    [Tooltip("\"Let them copy\" 给的铅笔屑")]
    public int deskMateShavings = 40;

    [Header("Swap Paper")]
    [Tooltip("偏向的那一类敌人：权重倍率")]
    public float biasFavoredWeight = 2.5f;
    [Tooltip("偏向的那一类敌人：解锁时间倍率（越小越早出现）")]
    public float biasFavoredUnlockScale = 0.5f;
    [Tooltip("另一类敌人：权重倍率")]
    public float biasOtherWeight = 0.5f;
    [Tooltip("射手型（按预制体名称）")]
    public string[] shooterNames = { "BallShooter", "Prism", "SpreadShooter", "LaserShooter", "BookKnight", "InkShield" };
    [Tooltip("冲撞型（按预制体名称）")]
    public string[] chargerNames = { "Dog", "InkBlot", "Eraser", "ThumbtackMiner" };
    [Tooltip("纸面预览图的分辨率（每世界单位像素）")]
    public float previewPixelsPerUnit = 18f;

    [Header("Nap")]
    public int napHeal = 2;

    // ---------------- 状态 ----------------

    public bool IsOpen { get; private set; }
    public int ShavingsSpent { get; private set; }
    /// <summary>可花的铅笔屑。</summary>
    public int ShavingsBalance
    {
        get
        {
            RunManager run = RunManager.Instance;
            return Mathf.Max(0, (run != null ? run.TotalShavingsCollected : 0) - ShavingsSpent);
        }
    }
    /// <summary>上一次课间的选择（统计/调试）。</summary>
    public string LastChoice { get; private set; }

    class PageModifier
    {
        public float enemyBoost;
        public EnemyBias bias;
        public float eliteBonus;
        public int paperStyle = -1;
    }
    readonly Dictionary<int, PageModifier> modifiers = new Dictionary<int, PageModifier>();

    IntermissionUI ui;
    System.Random rng;
    bool finished;
    int page;
    float savedTimeScale = 1f;
    InkSystem blockedInk;
    bool inkWasEnabled;
    SkillManager blockedSkill;
    bool skillWasEnabled;
    int unblockAtFrame = -1;

    // 本次课间的内容（进入节点后返回再进，内容不变）
    readonly List<BreakNode> offered = new List<BreakNode>();
    List<RunMod> shopMods;
    DeskEvent deskEvent;
    int[] paperStyles = new int[2];
    EnemyBias[] paperBiases = new EnemyBias[2];
    readonly List<Texture2D> previews = new List<Texture2D>();

    class DeskOption
    {
        public string title, body;
        public string logTitle; // 英文标题（日志用）
        public Action apply;
    }

    /// <summary>同桌事件的一个选项：文字取本地化表 key.title / key.body（body 带格式参数）。</summary>
    static DeskOption Opt(string key, Action apply, params object[] args)
    {
        return new DeskOption
        {
            title = Loc.Get(key + ".title"),
            logTitle = Loc.En(key + ".title"),
            body = Loc.Format(key + ".body", args),
            apply = apply,
        };
    }
    class DeskEvent
    {
        public string prompt;
        public DeskOption a, b;
    }

    static readonly Color SnackColor = new Color(1f, 0.72f, 0.78f, 1f);
    static readonly Color DeskColor = new Color(0.66f, 0.85f, 1f, 1f);
    static readonly Color PaperColor = new Color(0.72f, 0.95f, 0.7f, 1f);
    static readonly Color NapColor = new Color(0.85f, 0.78f, 1f, 1f);
    static readonly Color OptionColor = new Color(1f, 0.92f, 0.42f, 1f);

    // ---------------- 生命周期 ----------------

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        rng = new System.Random(Environment.TickCount ^ 0x5eed);
        PaperTextureFactory.StyleOverride = PaperStyleFor;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        if (IsOpen)
        {
            Unblock();
            Time.timeScale = savedTimeScale;
        }
        if (PaperTextureFactory.StyleOverride == (Func<int, int>)PaperStyleFor) PaperTextureFactory.StyleOverride = null;
        ClearPreviews();
        if (ui != null) Destroy(ui.gameObject);
        Instance = null;
    }

    void Update()
    {
        if (unblockAtFrame >= 0 && Time.frameCount >= unblockAtFrame)
        {
            unblockAtFrame = -1;
            Unblock();
        }
        if (IsOpen)
        {
            // 流程被打断（PageDirector 停止、回菜单等）时收起课间，恢复时间和输入
            GameController gc = TargetService.GameController;
            PageDirector pd = PageDirector.Instance;
            if (gc == null || gc.IsEnded || pd == null || pd.Phase != PageDirector.PagePhase.Turning)
            {
                finished = true;
                Close();
                return;
            }
        }
        if (!IsOpen || ui == null || !ui.IsVisible) return;
        for (int i = 0; i < 4; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) ui.PickIndex(i);
        if (Input.GetKeyDown(backKey)) ui.Back();
    }

    void LateUpdate()
    {
        if (!IsOpen) return;
        // Esc 暂停菜单关闭时会把 timeScale 设回 1；课间还没结束，保持暂停
        Time.timeScale = 0f;
        if (ui != null) ui.SetVisible(!PauseMenuOpen());
    }

    static bool PauseMenuOpen()
    {
        GameController gc = TargetService.GameController;
        return gc != null && gc.pausePanel != null && gc.pausePanel.activeInHierarchy;
    }

    // ---------------- 流程 ----------------

    /// <summary>课间主流程（PageDirector 的翻页协程里 yield return）。pageIndex = 刚打完的这一页。</summary>
    public IEnumerator Run(int pageIndex)
    {
        if (!breakEnabled) yield break;
        // 等升级选卡和 Esc 暂停结束
        GameController gc = TargetService.GameController;
        while ((RunManager.Instance != null && RunManager.Instance.IsChoosing) || (gc != null && gc.IsPaused))
            yield return null;
        if (gc == null || gc.IsEnded) yield break;

        page = pageIndex;
        Open();
        PrepareContent();
        ShowNodes();
        while (!finished)
        {
            if (gc == null || gc.IsEnded) break;
            yield return null;
        }
        Close();
    }

    void Open()
    {
        if (ui == null) ui = IntermissionUI.Create(gameObject.scene);
        IsOpen = true;
        finished = false;
        savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        unblockAtFrame = -1;
        Block();
        if (clearBulletsOnOpen)
            foreach (BasicBullet b in FindObjectsByType<BasicBullet>(FindObjectsSortMode.None))
                if (b != null && b.isActiveAndEnabled) b.Die();
    }

    void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (ui != null) ui.Hide();
        ClearPreviews();
        Time.timeScale = savedTimeScale;
        unblockAtFrame = Time.frameCount + 1; // 下一帧再恢复画线和技能：避免这一帧的点击变成游戏输入
        GameObject p = TargetService.Player;
        if (p != null && invulnerableAfterBreak > 0f)
            foreach (PlayerCollider pc in p.GetComponentsInChildren<PlayerCollider>())
                pc.SetInvensible(invulnerableAfterBreak);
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

    void Finish(string choice)
    {
        LastChoice = choice;
        Debug.Log("[Intermission] Page " + (page + 1) + " break: " + choice);
        finished = true;
    }

    /// <summary>随机 nodesOffered 个节点，并准备好每个节点的内容。</summary>
    void PrepareContent()
    {
        offered.Clear();
        List<BreakNode> all = new List<BreakNode> { BreakNode.SnackShop, BreakNode.DeskMate, BreakNode.SwapPaper, BreakNode.Nap };
        for (int i = all.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            BreakNode t = all[i]; all[i] = all[j]; all[j] = t;
        }
        int n = Mathf.Clamp(nodesOffered, 1, all.Count);
        for (int i = 0; i < n; i++) offered.Add(all[i]);
        offered.Sort(); // 固定顺序，便于找

        RunManager run = RunManager.Instance;
        shopMods = run != null ? RunModLibrary.Draw(run.Stats, Mathf.Max(1, shopModChoices), rng) : new List<RunMod>();
        deskEvent = RollDeskEvent();

        int next = page + 1;
        paperStyles[0] = PaperTextureFactory.StyleForPage(next);
        int other = rng.Next(3);
        paperStyles[1] = (paperStyles[0] + 1 + other) % 4;
        bool swap = rng.Next(2) == 0;
        paperBiases[0] = swap ? EnemyBias.Chargers : EnemyBias.Shooters;
        paperBiases[1] = swap ? EnemyBias.Shooters : EnemyBias.Chargers;
        ClearPreviews();
    }

    int ShopPrice { get { return Mathf.Max(0, shopBasePrice + shopPricePerPage * page); } }

    // ---------------- 节点列表 ----------------

    void ShowNodes()
    {
        List<IntermissionUI.CardSpec> cards = new List<IntermissionUI.CardSpec>();
        foreach (BreakNode node in offered) cards.Add(NodeCard(node));
        ui.Show(Loc.Get("break.title"), Loc.Format("break.sub", ShavingsBalance), cards, i => EnterNode(offered[i]), null);
    }

    IntermissionUI.CardSpec NodeCard(BreakNode node)
    {
        IntermissionUI.CardSpec c = new IntermissionUI.CardSpec();
        switch (node)
        {
            case BreakNode.SnackShop:
                c.title = Loc.Get("node.shop.title");
                c.body = Loc.Format("node.shop.body", shopMods.Count);
                c.color = SnackColor;
                c.footer = Loc.Format("node.shop.cost_have", ShopPrice, ShavingsBalance);
                if (shopMods.Count == 0) { c.enabled = false; c.footer = Loc.Get("node.shop.sold_out"); }
                else c.enabled = ShavingsBalance >= ShopPrice;
                if (!c.enabled && shopMods.Count > 0) c.footer = Loc.Format("node.shop.need_have", ShopPrice, ShavingsBalance);
                break;
            case BreakNode.DeskMate:
                c.title = Loc.Get("node.desk.title");
                c.body = Loc.Get("node.desk.body");
                c.color = DeskColor;
                c.footer = Loc.Get("node.desk.footer");
                c.enabled = true;
                break;
            case BreakNode.SwapPaper:
                c.title = Loc.Get("node.paper.title");
                c.body = Loc.Get("node.paper.body");
                c.color = PaperColor;
                c.footer = Loc.Get("node.paper.footer");
                c.enabled = true;
                break;
            default:
                c.title = Loc.Get("node.nap.title");
                c.body = Loc.Format("node.nap.body", napHeal);
                c.color = NapColor;
                c.footer = Loc.Get("node.nap.footer");
                c.enabled = true;
                break;
        }
        return c;
    }

    void EnterNode(BreakNode node)
    {
        switch (node)
        {
            case BreakNode.SnackShop: ShowShop(); break;
            case BreakNode.DeskMate: ShowDeskMate(); break;
            case BreakNode.SwapPaper: ShowSwapPaper(); break;
            default:
                HealthManager hm = TargetService.HealthManager;
                if (hm != null) hm.AddMaxHealth(0, Mathf.Max(0, napHeal));
                Finish("Nap");
                break;
        }
    }

    // ---------------- Snack Shop ----------------

    void ShowShop()
    {
        int price = ShopPrice;
        int have = ShavingsBalance;
        List<IntermissionUI.CardSpec> cards = new List<IntermissionUI.CardSpec>();
        foreach (RunMod m in shopMods)
        {
            cards.Add(new IntermissionUI.CardSpec
            {
                title = m.displayName,
                body = m.description,
                footer = Loc.Format("shop.cost", price),
                color = OptionColor,
                enabled = have >= price,
            });
        }
        ui.Show(Loc.Get("shop.title"), Loc.Format("shop.sub", have, price), cards, i =>
        {
            if (i < 0 || i >= shopMods.Count || ShavingsBalance < price) return;
            RunManager run = RunManager.Instance;
            if (run == null) return;
            ShavingsSpent += price;
            run.ApplyModExternally(shopMods[i]);
            Finish("Snack Shop: " + shopMods[i].EnglishName + " (-" + price + ")");
        }, ShowNodes);
    }

    // ---------------- Desk Mate ----------------

    DeskEvent RollDeskEvent()
    {
        int pct = Mathf.RoundToInt(deskMateEnemyBoost * 100f);
        int elitePct = Mathf.RoundToInt(deskMateEliteBonus * 100f);
        int inkPct = Mathf.RoundToInt(deskMateInkCapacity * 100f);
        switch (rng.Next(3))
        {
            case 0:
                return new DeskEvent
                {
                    prompt = Loc.Get("desk.e0.prompt"),
                    a = Opt("desk.e0.a", () => AddMaxHp(deskMateMaxHealth), deskMateMaxHealth),
                    b = Opt("desk.e0.b", () => { NextPage().enemyBoost += deskMateEnemyBoost; GrantMods(deskMateBonusMods); }, pct, deskMateBonusMods),
                };
            case 1:
                return new DeskEvent
                {
                    prompt = Loc.Get("desk.e1.prompt"),
                    a = Opt("desk.e1.a", () => { RunManager r = RunManager.Instance; if (r != null) r.Stats.inkCapacityMult *= 1f + deskMateInkCapacity; }, inkPct),
                    b = Opt("desk.e1.b", () => { NextPage().eliteBonus += deskMateEliteBonus; GrantMods(1); }, elitePct),
                };
            default:
                return new DeskEvent
                {
                    prompt = Loc.Get("desk.e2.prompt"),
                    a = Opt("desk.e2.a", () => ShavingsSpent -= deskMateShavings, deskMateShavings),
                    b = Opt("desk.e2.b", () => { PageModifier m = NextPage(); m.enemyBoost += deskMateEnemyBoost; m.eliteBonus += deskMateEliteBonus; GrantMods(deskMateBonusMods); }, pct, elitePct, deskMateBonusMods),
                };
        }
    }

    void ShowDeskMate()
    {
        DeskOption[] opts = { deskEvent.a, deskEvent.b };
        List<IntermissionUI.CardSpec> cards = new List<IntermissionUI.CardSpec>();
        foreach (DeskOption o in opts)
            cards.Add(new IntermissionUI.CardSpec { title = o.title, body = o.body, footer = Loc.Get("desk.footer"), color = OptionColor, enabled = true });
        ui.Show(Loc.Get("desk.title"), deskEvent.prompt, cards, i =>
        {
            if (i < 0 || i >= opts.Length) return;
            if (opts[i].apply != null) opts[i].apply();
            Finish("Desk Mate: " + opts[i].logTitle);
        }, ShowNodes);
    }

    static void AddMaxHp(int n)
    {
        HealthManager hm = TargetService.HealthManager;
        if (hm != null && n > 0) hm.AddMaxHealth(n, n);
    }

    static void GrantMods(int n)
    {
        RunManager r = RunManager.Instance;
        if (r != null) r.GrantBonusChoices(n);
    }

    // ---------------- Swap Paper ----------------

    /// <summary>纸的名字（当前语言，界面用）。</summary>
    static string PaperLabel(int style)
    {
        return Loc.Get("paper.style" + Mathf.Clamp(style, 0, 3), PaperName(style));
    }

    /// <summary>纸的英文名（日志 / F9 面板用）。</summary>
    static string PaperName(int style)
    {
        switch (style)
        {
            case 0: return "Graph Paper";
            case 1: return "Lined Paper";
            case 2: return "Scratch Paper";
            default: return "Exam Sheet";
        }
    }

    static string BiasText(EnemyBias b)
    {
        switch (b)
        {
            case EnemyBias.Shooters: return Loc.Get("paper.bias.shooters");
            case EnemyBias.Chargers: return Loc.Get("paper.bias.chargers");
            default: return Loc.Get("paper.bias.normal");
        }
    }

    void ShowSwapPaper()
    {
        if (previews.Count == 0)
            for (int i = 0; i < 2; i++) previews.Add(MakePreview(paperStyles[i], page + 1));

        List<IntermissionUI.CardSpec> cards = new List<IntermissionUI.CardSpec>();
        for (int i = 0; i < 2; i++)
        {
            cards.Add(new IntermissionUI.CardSpec
            {
                title = PaperLabel(paperStyles[i]),
                body = BiasText(paperBiases[i]),
                footer = Loc.Get(paperBiases[i] == EnemyBias.Shooters ? "paper.footer.shooters" : "paper.footer.chargers"),
                color = OptionColor,
                enabled = true,
                preview = previews[i],
            });
        }
        ui.Show(Loc.Get("paper.title"), Loc.Format("paper.sub", page + 2), cards, i =>
        {
            if (i < 0 || i > 1) return;
            PageModifier m = NextPage();
            m.paperStyle = paperStyles[i];
            m.bias = paperBiases[i];
            Finish("Swap Paper: " + PaperName(paperStyles[i]) + " / " + paperBiases[i]);
        }, ShowNodes);
    }

    Texture2D MakePreview(int style, int pageIndex)
    {
        PaperSettings s = PaperBackground.Instance != null ? PaperBackground.Instance.settings : new PaperSettings();
        Rect view = Rect.MinMaxRect(-8.89f, -5f, 8.89f, 5f);
        Rect sheet = Rect.MinMaxRect(view.xMin + 0.3f, view.yMin + 0.3f, view.xMax - 0.3f, view.yMax - 0.3f);
        try
        {
            Texture2D t = PaperTextureFactory.Generate(style, s, view, sheet, Mathf.Max(4f, previewPixelsPerUnit), s.seed + pageIndex * 7919);
            return t;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Intermission] Paper preview failed: " + e.Message);
            return null;
        }
    }

    void ClearPreviews()
    {
        foreach (Texture2D t in previews) if (t != null) Destroy(t);
        previews.Clear();
    }

    // ---------------- 下一页修正（PageDirector / EnemyPageScaling / 纸面读取） ----------------

    PageModifier NextPage()
    {
        return Get(page + 1, true);
    }

    PageModifier Get(int pageIndex, bool create)
    {
        PageModifier m;
        if (!modifiers.TryGetValue(pageIndex, out m) && create)
        {
            m = new PageModifier();
            modifiers[pageIndex] = m;
        }
        return m;
    }

    /// <summary>某页的精英概率加成（Desk Mate）。</summary>
    public float EliteBonusForPage(int pageIndex)
    {
        PageModifier m = Get(pageIndex, false);
        return m != null ? m.eliteBonus : 0f;
    }

    /// <summary>某页的敌人偏向（Swap Paper）。</summary>
    public EnemyBias BiasForPage(int pageIndex)
    {
        PageModifier m = Get(pageIndex, false);
        return m != null ? m.bias : EnemyBias.None;
    }

    int PaperStyleFor(int pageIndex)
    {
        PageModifier m = Get(pageIndex, false);
        return m != null ? m.paperStyle : -1;
    }

    /// <summary>
    /// PageDirector.BeginPage 调用：在本页派生出的刷怪设置上套用课间的修正。
    /// 敌人 +x%：生成间隔 ÷ (1 + x)，同屏上限 × (1 + x)（向上取整）；偏向：一类敌人权重 × biasFavoredWeight、解锁提前，另一类权重 × biasOtherWeight。
    /// </summary>
    public void ApplyToPage(int pageIndex, SpawnSettings s, ref float intervalScale)
    {
        PageModifier m = Get(pageIndex, false);
        if (m == null || s == null) return;
        if (m.enemyBoost > 0f)
        {
            float k = 1f + m.enemyBoost;
            intervalScale /= k;
            s.maxAliveStart = Mathf.CeilToInt(s.maxAliveStart * k);
            s.maxAliveLimit = Mathf.CeilToInt(s.maxAliveLimit * k);
        }
        if (m.bias != EnemyBias.None)
        {
            string[] favored = m.bias == EnemyBias.Shooters ? shooterNames : chargerNames;
            string[] other = m.bias == EnemyBias.Shooters ? chargerNames : shooterNames;
            List<EnemySpawnRule> rules = new List<EnemySpawnRule>(s.ruleOverrides ?? new EnemySpawnRule[0]);
            EnsureRules(rules, favored, s);
            EnsureRules(rules, other, s);
            for (int i = 0; i < rules.Count; i++)
            {
                EnemySpawnRule r = rules[i];
                if (Contains(favored, r.name))
                {
                    r.weight *= biasFavoredWeight;
                    r.unlockTime *= biasFavoredUnlockScale;
                }
                else if (Contains(other, r.name))
                {
                    r.weight *= biasOtherWeight;
                }
                rules[i] = r;
            }
            s.ruleOverrides = rules.ToArray();
        }
    }

    static void EnsureRules(List<EnemySpawnRule> rules, string[] names, SpawnSettings s)
    {
        if (names == null) return;
        foreach (string n in names)
        {
            bool found = false;
            foreach (EnemySpawnRule r in rules) if (r.name == n) { found = true; break; }
            if (!found) rules.Add(s.GetRule(n)); // 表外的敌人：按默认解锁时间/权重补一条
        }
    }

    static bool Contains(string[] arr, string n)
    {
        if (arr == null) return false;
        foreach (string a in arr) if (a == n) return true;
        return false;
    }

    /// <summary>某页的修正说明（F9 面板 / 日志用）。</summary>
    public string DescribePage(int pageIndex)
    {
        PageModifier m = Get(pageIndex, false);
        if (m == null) return "none";
        List<string> parts = new List<string>();
        if (m.enemyBoost > 0f) parts.Add("enemies +" + Mathf.RoundToInt(m.enemyBoost * 100f) + "%");
        if (m.bias != EnemyBias.None) parts.Add("bias " + m.bias);
        if (m.eliteBonus > 0f) parts.Add("elites +" + Mathf.RoundToInt(m.eliteBonus * 100f) + "%");
        if (m.paperStyle >= 0) parts.Add(PaperName(m.paperStyle));
        return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "none";
    }
}
