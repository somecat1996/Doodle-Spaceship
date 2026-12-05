using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 普通敌人按页成长 + 精英词缀。由 PageDirector 挂在自己身上（Main 场景自动创建）。
///
/// 生命：敌人第一次启用时（BasicEnemy.SpawnInitialized，在 Instantiate 内同步执行）
///   生命 = 预制体/模板生命 + pageHealthBonus[页序号] (+ Bold 的 +1)。
///   F9 调参面板的"Enemy health"倍率在这之后才作用：它第一次看到敌人时把当时的生命（已含页加成和 Bold）当基准，
///   再乘倍率并四舍五入（至少 1）。即：最终生命 = round((基础 + 页加成 + Bold) × F9 倍率)。
///   覆盖所有继承 BasicEnemy 的敌人：普通刷怪、Dog、第二批（墨渍/课本骑士/图钉怪）、Boss 召唤的小怪。
///   Boss 本身不继承 BasicEnemy，不吃这个加成（Boss 血量仍按 PageDirector 的每页倍率）。
///   分身（墨渍分裂、Layered 分裂）是 Instantiate 场上敌人得到的，不再触发加成和精英判定。
///
/// 精英：从第 eliteStartPage 页起，每只新敌人有 eliteBaseChance + eliteChancePerPage × (页 - 起始页) 的概率成为精英，
///   另加课间 Desk Mate 给的加成；随机一个词缀（见 EliteAffix）。默认 Boss 战期间召唤的小怪不会成为精英。
///   精英击杀时的铅笔屑（经验）× eliteShavingMultiplier（通过 RunManager.KillXpMultiplier）。
///
/// 调试：F7 循环"强制词缀"（None → Bold → Sketchy → Layered → Crayon），强制时之后生成的每只普通敌人都带该词缀（不看页数）。
/// </summary>
public class EnemyPageScaling : MonoBehaviour
{
    public static EnemyPageScaling Instance { get; private set; }

    [Header("每页生命加成（整数，加在预制体生命上）")]
    [Tooltip("下标 = 页序号（第 1 页是 0）。超出数组的页用最后一个值。默认：第 1 页 +0，第 2 页 +1，第 3 页 +1，第 4 页 +2")]
    public int[] pageHealthBonus = { 0, 1, 1, 2 };

    [Header("精英")]
    [Tooltip("从第几页开始出精英（从 1 开始）")]
    public int eliteStartPage = 2;
    [Tooltip("起始页的精英概率")]
    [Range(0f, 1f)] public float eliteBaseChance = 0.10f;
    [Tooltip("之后每页增加的精英概率")]
    [Range(0f, 1f)] public float eliteChancePerPage = 0.05f;
    [Tooltip("精英概率上限")]
    [Range(0f, 1f)] public float eliteMaxChance = 0.6f;
    [Tooltip("Boss 战期间（Boss 召唤的小怪）是否也可能成为精英")]
    public bool eliteDuringBoss = false;
    [Tooltip("精英击杀时铅笔屑（经验）倍率")]
    public float eliteShavingMultiplier = 2f;

    [Header("Bold：线条加粗")]
    public int boldHealthBonus = 1;
    [Tooltip("描边宽度（世界单位）")]
    public float boldOutlineWidth = 0.045f;
    public Color boldOutlineColor = new Color(0.06f, 0.07f, 0.2f, 1f);

    [Header("Sketchy：线条抖动")]
    [Tooltip("移动速度倍率；射击/冲刺/放图钉间隔除以它")]
    public float sketchySpeedMultiplier = 1.3f;
    [Tooltip("抖动幅度（世界单位）")]
    public float sketchyJitterAmount = 0.07f;
    [Tooltip("抖动角度（度）")]
    public float sketchyJitterAngle = 7f;
    [Tooltip("每隔多久换一次抖动（秒）")]
    public float sketchyJitterInterval = 0.07f;
    public Color sketchyColor = new Color(0.25f, 0.25f, 0.32f, 0.6f);

    [Header("Layered：死亡分裂")]
    public int layeredSplitCount = 2;
    [Tooltip("分身的生命")]
    public int layeredSplitHealth = 1;
    [Tooltip("分身的体型倍率（相对本体）")]
    public float layeredSplitScale = 0.75f;
    [Tooltip("分身出现时离本体的距离（世界单位）")]
    public float layeredSplitSpread = 0.5f;
    [Tooltip("叠影的错位（世界单位）")]
    public Vector2 layeredOffset = new Vector2(0.07f, -0.07f);
    public Color layeredColor = new Color(0.35f, 0.4f, 0.65f, 0.55f);

    [Header("Crayon：子弹绕开")]
    [Tooltip("多近的子弹会被推开并忽略碰撞（世界单位）")]
    public float crayonAvoidRadius = 1.1f;
    [Tooltip("推开的力度（越大拐得越急）")]
    public float crayonPushStrength = 14f;
    public float crayonOutlineWidth = 0.05f;
    public Color crayonColor = new Color(1f, 0.5f, 0.1f, 0.95f);

    [Header("调试")]
    public KeyCode debugForceAffixKey = KeyCode.F7; // F6 留给超级模组
    public EliteAffixType forcedAffix = EliteAffixType.None;

    /// <summary>本局生成的精英数量（调试/统计）。</summary>
    public int ElitesSpawned { get; private set; }

    readonly List<EliteAffixType> pool = new List<EliteAffixType>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        BasicEnemy.SpawnInitialized -= OnEnemySpawned;
        BasicEnemy.SpawnInitialized += OnEnemySpawned;
        CombatEvents.OnEnemyKilled += OnEnemyKilled;
        RunManager.KillXpMultiplier = KillXpMultiplier;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        BasicEnemy.SpawnInitialized -= OnEnemySpawned;
        CombatEvents.OnEnemyKilled -= OnEnemyKilled;
        if (RunManager.KillXpMultiplier == (System.Func<GameObject, float>)KillXpMultiplier) RunManager.KillXpMultiplier = null;
    }

    void Update()
    {
        if (Input.GetKeyDown(debugForceAffixKey))
        {
            forcedAffix = (EliteAffixType)(((int)forcedAffix + 1) % 5);
            Debug.Log("[EnemyPageScaling] Forced elite affix -> " + EliteAffix.AffixName(forcedAffix));
        }
    }

    void OnGUI()
    {
        if (forcedAffix == EliteAffixType.None) return;
        GUI.color = new Color(1f, 0.5f, 0.1f, 1f);
        GUI.Label(new Rect(10f, Screen.height - 30f, 400f, 24f), "ELITE TEST: " + EliteAffix.AffixName(forcedAffix) + "  (" + debugForceAffixKey + " to cycle)");
    }

    // ---------------- 查询 ----------------

    /// <summary>某页（从 0 开始）的生命加成。</summary>
    public int HealthBonusForPage(int pageIndex)
    {
        if (pageHealthBonus == null || pageHealthBonus.Length == 0) return 0;
        return pageHealthBonus[Mathf.Clamp(pageIndex, 0, pageHealthBonus.Length - 1)];
    }

    /// <summary>某页（从 0 开始）新敌人成为精英的概率（含课间加成）。</summary>
    public float EliteChanceForPage(int pageIndex)
    {
        int start = Mathf.Max(1, eliteStartPage) - 1;
        if (pageIndex < start) return 0f;
        float c = eliteBaseChance + eliteChancePerPage * (pageIndex - start);
        Intermission im = Intermission.Instance;
        if (im != null) c += im.EliteBonusForPage(pageIndex);
        return Mathf.Clamp(c, 0f, Mathf.Clamp01(eliteMaxChance));
    }

    static int CurrentPage(out PageDirector pd)
    {
        pd = PageDirector.Instance;
        return pd != null ? pd.PageIndex : 0;
    }

    /// <summary>给 F9 面板显示的一行说明。</summary>
    public string Describe()
    {
        PageDirector pd;
        int page = CurrentPage(out pd);
        return "Enemy HP: base +" + HealthBonusForPage(page) + " (page) +" + boldHealthBonus + " (Bold), then x slider"
             + "\nElite chance: " + Mathf.RoundToInt(EliteChanceForPage(page) * 100f) + "%   elites: " + ElitesSpawned;
    }

    // ---------------- 生成时 ----------------

    void OnEnemySpawned(BasicEnemy e)
    {
        if (e == null || !isActiveAndEnabled) return;
        PageDirector pd;
        int page = CurrentPage(out pd);

        int bonus = HealthBonusForPage(page);
        if (bonus != 0) e.health = Mathf.Max(1, e.health + bonus);

        EliteAffixType type = RollAffix(e, page, pd);
        if (type == EliteAffixType.None) return;
        EliteAffix a = e.gameObject.AddComponent<EliteAffix>();
        a.Init(type, this);
        ElitesSpawned++;
    }

    EliteAffixType RollAffix(BasicEnemy e, int page, PageDirector pd)
    {
        bool isBlot = e is EnemyInkBlot; // 墨渍自己会分裂，不给 Layered
        if (forcedAffix != EliteAffixType.None)
        {
            if (forcedAffix == EliteAffixType.Layered && isBlot) return EliteAffixType.Bold;
            return forcedAffix;
        }
        if (pd == null) return EliteAffixType.None;
        if (!eliteDuringBoss && pd.Phase == PageDirector.PagePhase.Boss) return EliteAffixType.None;
        float chance = EliteChanceForPage(page);
        if (chance <= 0f || Random.value >= chance) return EliteAffixType.None;

        pool.Clear();
        pool.Add(EliteAffixType.Bold);
        pool.Add(EliteAffixType.Sketchy);
        if (!isBlot) pool.Add(EliteAffixType.Layered);
        pool.Add(EliteAffixType.Crayon);
        return pool[Random.Range(0, pool.Count)];
    }

    // ---------------- 击杀时 ----------------

    float KillXpMultiplier(GameObject enemy)
    {
        return EliteAffix.IsElite(enemy) ? Mathf.Max(0f, eliteShavingMultiplier) : 1f;
    }

    void OnEnemyKilled(Vector3 position, GameObject enemy)
    {
        if (enemy == null) return;
        EliteAffix a = enemy.GetComponent<EliteAffix>();
        if (a == null || !a.IsActiveElite || a.Affix != EliteAffixType.Layered) return;
        SpawnLayeredSplits(enemy);
    }

    /// <summary>
    /// Layered 死亡分裂：在未激活的临时父物体下复制本体（这时不会跑 Awake/OnEnable），去掉倒戈组件、缩小，
    /// 再脱离父物体激活。复制体的 EliteAffix 在 Awake 里自行还原并移除；BasicEnemy 的分身标记阻止再次加血和掷词缀。
    /// </summary>
    void SpawnLayeredSplits(GameObject source)
    {
        int n = Mathf.Max(0, layeredSplitCount);
        if (n == 0) return;
        GameObject holder = new GameObject("[LayeredSplitHolder]");
        holder.SetActive(false);
        Vector3 pos = source.transform.position;
        float baseAngle = Random.value * 360f;
        for (int i = 0; i < n; i++)
        {
            float ang = (baseAngle + i * 360f / n) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
            GameObject c = Instantiate(source, pos, source.transform.rotation, holder.transform);
            c.name = source.name;
            c.transform.localScale = source.transform.localScale * Mathf.Max(0.05f, layeredSplitScale);
            EnemyFaction sourceFaction = source.GetComponent<EnemyFaction>();
            if (sourceFaction != null) sourceFaction.RestoreOriginalColorsOn(c); // 倒戈本体的复制体别带着倒戈色（看着像自己人）
            foreach (EnemyFaction f in c.GetComponents<EnemyFaction>()) DestroyImmediate(f);
            BasicEnemy be = c.GetComponent<BasicEnemy>();
            if (be != null) be.health = Mathf.Max(1, layeredSplitHealth);

            c.transform.SetParent(null, true); // 激活：Awake/OnEnable 此时执行
            if (be != null)
            {
                be.health = Mathf.Max(1, layeredSplitHealth);
                be.Faction = Faction.Enemy;
            }
            Enemy mover = c.GetComponent<Enemy>();
            if (mover != null) mover.SetPosition(ClampToArea(pos + dir * layeredSplitSpread));
        }
        Destroy(holder);
    }

    static Vector3 ClampToArea(Vector3 p)
    {
        GameController gc = TargetService.GameController;
        if (gc != null && gc.endRange != null && gc.endRange.Length >= 2)
        {
            Vector2 a = gc.endRange[0], b = gc.endRange[1];
            p.x = Mathf.Clamp(p.x, Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x));
            p.y = Mathf.Clamp(p.y, Mathf.Min(a.y, b.y), Mathf.Max(a.y, b.y));
        }
        p.z = 0f;
        return p;
    }
}
