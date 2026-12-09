using System.Collections.Generic;

/// <summary>
/// 本局可变属性的唯一来源。模组只改这里的数值，各系统（墨线、子弹、生命）从这里读取。
/// 每局（每次进入 Main 场景）新建一份。
/// </summary>
public class RunStats
{
    // ---- 墨水 ----
    public float inkCapacityMult = 1f;     // 墨水上限倍率
    public float inkRegenMult = 1f;        // 墨水恢复倍率
    public float inkLifetimeBonus = 0f;    // 墨线留存时间加成（秒）
    public float inkThicknessMult = 1f;    // 墨线粗细倍率（显示线宽 + 反弹碰撞半径）

    // ---- 反弹子弹 ----
    public float reflectSpeedMult = 1f;    // 被墨线反弹的子弹速度倍率
    public int reflectDamageBonus = 0;     // 被墨线反弹的子弹伤害加成
    public int reflectSplitCount = 1;      // 反弹后分裂成几颗（1 = 不分裂）

    // ---- 画圈 ----
    public int loopDamageBonus = 0;        // 画圈伤害加成
    public float loopRefundMult = 1f;      // 画圈返还墨水倍率

    // ---- 生命 ----
    public int maxHealthBonus = 0;         // 生命上限加成
    public int pendingHeal = 0;            // 待执行的回血量（由 RunManager 消费后清零）
    public int healEveryLevels = 0;        // 每升 n 级回 1 血（0 = 无；Double Tape）

    // ---- 子弹误伤（第二批） ----
    public int bulletEnemyDamageBonus = 0; // 子弹误伤敌人时的额外伤害（Heavy Ink）
    public int bulletPierce = 0;           // 子弹打中敌人后还能再穿透几个（Bleed Through）

    // ---- 擦弹回墨（第二批） ----
    public bool grazeRefill = false;       // Graze Refill

    // ---- 倒戈（第二批；T35 起由辣条触发） ----
    public bool flipOnLoop = false;        // 调试开关：不拿辣条也让画圈倒戈（先扣血，活下来的倒戈，旧 Graffiti Turn 规则）；T35 起没有模组会打开它
    public float flipDuration = 6f;        // 策反时长（秒）
    public int flipCap = 4;                // 同时策反的敌人上限（T10：默认 2 → 4）
    public int allyBurstDamageBonus = 0;   // 倒戈结束墨水爆开的额外伤害（Leaky Pen）
    public float allyBurstRadiusMult = 1f; // 倒戈结束墨水爆开的范围倍率（Leaky Pen）
    public bool allyBulletsHome = false;   // 策反敌人的子弹追踪敌人（Red Ink）
    public float allyXpMult = 1f;          // 策反中的敌人死亡时的铅笔屑（经验）倍率（Yearbook）

    // ---- 装备槽（T34 起局内只选 Pen；技能、飞机在主菜单选） ----
    public PenType pen = PenType.Pencil;   // 当前的笔（InkSystem 读取；F5 循环切换）
    public bool penChosen = false;         // 是否已在 Pen 槽选过笔
    public string hullTrait = null;        // 本局的飞机（开局写成存档 activeShip，例如 "UFO"；T34 前是局内机身特性 id）
    public int loadoutStep = 0;            // 已完成（或跳过）的槽位数，见 RunLoadout.Order
    public float hitboxScale = 1f;         // 飞船受击碰撞体缩放（开局按飞机写入：UFO = RunManager.shipTraits.ufoHitboxScale）

    // ---- 第三批：主题模组（和老师巡视联动，见 Run/Batch3/ThemeMods.cs） ----
    public bool actNatural = false;        // 注视期间没被抓：周围的敌方子弹减速（Act Natural）
    public bool deskCover = false;         // 被老师抓到时扣护盾而不是生命，每页 1 次（Desk Cover）
    public bool passingNotes = false;      // 巡视期间敌人停火（Passing Notes）

    // ---- 第三批：超级模组（第 10/20/30 级，见 Run/Batch3/SuperMods.cs） ----
    public int pendingSuperPicks = 0;      // 待弹出的超级模组选择次数（升到第 10/20/30 级或 F6 时 +1，选完 -1）
    public bool doodleMaster = false;      // 敌方子弹飞行 1 秒后变友方并追踪敌人
    public bool oneStrokeArt = false;      // 画圈后留下持续的倒戈区域
    public bool rulerCompass = false;      // 松开画线键时把这一笔拉直；直线反弹的子弹伤害翻倍
    public bool carbonCopy = false;        // 镜像分身
    public bool passedNoteNetwork = false; // 巡视时画线不会被抓

    // ---- 已获得的模组 ----
    readonly Dictionary<string, int> stacks = new Dictionary<string, int>();
    readonly List<string> order = new List<string>(); // 获得顺序（用于结算显示）

    public int GetStacks(string id)
    {
        int n;
        return stacks.TryGetValue(id, out n) ? n : 0;
    }

    /// <summary>
    /// 是否已获得某个模组。也支持"需要某支笔"的前置条件：id 形如 "pen:highlighter"（见 PenRequirement），
    /// 当前的笔一致时为 true。
    /// </summary>
    public bool Has(string id)
    {
        if (id != null && id.StartsWith(PenPrefix))
            return id == PenRequirement(pen);
        return GetStacks(id) > 0;
    }

    public const string PenPrefix = "pen:";

    /// <summary>"需要某支笔"的前置条件 id，用在 RunMod 的 prerequisites 里，例如 PenRequirement(PenType.Highlighter) = "pen:highlighter"。</summary>
    public static string PenRequirement(PenType p)
    {
        return PenPrefix + p.ToString().ToLowerInvariant();
    }

    /// <summary>按首次获得顺序列出已获得的模组 id。</summary>
    public IList<string> TakenIds { get { return order; } }

    public void AddStack(string id)
    {
        int n = GetStacks(id);
        if (n == 0) order.Add(id);
        stacks[id] = n + 1;
    }
}
