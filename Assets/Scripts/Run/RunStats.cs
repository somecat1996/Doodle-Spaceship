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

    // ---- 涂鸦策反（第二批） ----
    public bool flipOnLoop = false;        // 画圈后圈内存活的敌人被策反（Graffiti Turn）
    public float flipDuration = 6f;        // 策反时长（秒）
    public int flipCap = 2;                // 同时策反的敌人上限
    public bool allyBulletsHome = false;   // 策反敌人的子弹追踪敌人（Red Ink）
    public float allyXpMult = 1f;          // 策反中的敌人死亡时的铅笔屑（经验）倍率（Yearbook）

    // ---- 装备槽（Pen / Tool / Hull，只影响本局） ----
    public PenType pen = PenType.Pencil;   // 当前的笔（InkSystem 读取；F5 循环切换）
    public bool penChosen = false;         // 是否已在 Pen 槽选过笔
    public string toolSkill = null;        // 局内选中的文具（技能名，覆盖菜单选的技能）；null = 没选
    public string hullTrait = null;        // 飞船特性 id（RunLoadout.HullXxx）；null = 没选
    public int loadoutStep = 0;            // 已完成（或跳过）的槽位数，见 RunLoadout.Order
    public float hitboxScale = 1f;         // 飞船受击碰撞体缩放（UFO Mode）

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
