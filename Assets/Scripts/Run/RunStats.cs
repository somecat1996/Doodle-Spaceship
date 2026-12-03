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

    // ---- 已获得的模组 ----
    readonly Dictionary<string, int> stacks = new Dictionary<string, int>();
    readonly List<string> order = new List<string>(); // 获得顺序（用于结算显示）

    public int GetStacks(string id)
    {
        int n;
        return stacks.TryGetValue(id, out n) ? n : 0;
    }

    public bool Has(string id)
    {
        return GetStacks(id) > 0;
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
