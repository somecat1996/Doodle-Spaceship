using System;
using System.Collections.Generic;

/// <summary>
/// 局内模组定义（纯 C#，不用 ScriptableObject）。
/// 名称和描述是游戏内文字，只用英文（字体只有 ASCII）。
/// </summary>
public class RunMod
{
    public readonly string id;
    public readonly string displayName;
    public readonly string description;
    public readonly string[] tags;
    public readonly string[] prerequisites; // 前置模组 id，需全部已获得
    public readonly int maxStacks;
    readonly Action<RunStats> apply;

    public RunMod(string id, string displayName, string description, string[] tags, string[] prerequisites, int maxStacks, Action<RunStats> apply)
    {
        this.id = id;
        this.displayName = displayName;
        this.description = description;
        this.tags = tags ?? new string[0];
        this.prerequisites = prerequisites ?? new string[0];
        this.maxStacks = Math.Max(1, maxStacks);
        this.apply = apply;
    }

    /// <summary>把效果写进本局属性，并记一层。</summary>
    public void Apply(RunStats stats)
    {
        if (apply != null) apply(stats);
        stats.AddStack(id);
    }

    /// <summary>是否可以被抽到：前置全部满足，且没到叠加上限。</summary>
    public bool IsAvailable(RunStats stats)
    {
        if (stats.GetStacks(id) >= maxStacks) return false;
        foreach (string p in prerequisites)
            if (!stats.Has(p)) return false;
        return true;
    }
}

/// <summary>模组库：第一批 8 个模组。</summary>
public static class RunModLibrary
{
    public const string LongRefill = "long_refill";
    public const string QuickDryInk = "quick_dry_ink";
    public const string ThickMarker = "thick_marker";
    public const string SpeedStrip = "speed_strip";
    public const string SplitNib = "split_nib";
    public const string LoopPractice = "loop_practice";
    public const string Blackout = "blackout";
    public const string PaperArmor = "paper_armor";

    static List<RunMod> all;

    public static IList<RunMod> All
    {
        get
        {
            if (all == null) all = Build();
            return all;
        }
    }

    public static RunMod Get(string id)
    {
        foreach (RunMod m in All)
            if (m.id == id) return m;
        return null;
    }

    static string[] T(params string[] s) { return s; }

    static List<RunMod> Build()
    {
        return new List<RunMod>
        {
            new RunMod(LongRefill, "Long Refill", "Ink capacity +30%.",
                T("ink"), null, 1, s => s.inkCapacityMult *= 1.3f),

            new RunMod(QuickDryInk, "Quick-Dry Ink", "Ink lines last 2s longer.",
                T("ink"), null, 1, s => s.inkLifetimeBonus += 2f),

            new RunMod(ThickMarker, "Thick Marker", "Thicker ink lines. Wider bounce area.",
                T("ink", "reflect"), null, 1, s => s.inkThicknessMult *= 1.6f),

            new RunMod(SpeedStrip, "Speed Strip", "Bounced bullets: +50% speed, +1 damage.",
                T("reflect"), T(ThickMarker), 1, s => { s.reflectSpeedMult *= 1.5f; s.reflectDamageBonus += 1; }),

            new RunMod(SplitNib, "Split Nib", "Bounced bullets split into 2.",
                T("reflect"), T(SpeedStrip), 1, s => s.reflectSplitCount += 1),

            new RunMod(LoopPractice, "Loop Practice", "Loops refund +50% ink.",
                T("loop", "ink"), null, 1, s => s.loopRefundMult *= 1.5f),

            new RunMod(Blackout, "Blackout", "Loop damage +1.",
                T("loop"), T(LoopPractice), 1, s => s.loopDamageBonus += 1),

            new RunMod(PaperArmor, "Paper Armor", "Max health +1 and heal 1.",
                T("defense"), null, 3, s => { s.maxHealthBonus += 1; s.pendingHeal += 1; }),
        };
    }

    /// <summary>不重复地随机抽最多 count 个可用模组。</summary>
    public static List<RunMod> Draw(RunStats stats, int count, Random rng)
    {
        List<RunMod> pool = new List<RunMod>();
        foreach (RunMod m in All)
            if (m.IsAvailable(stats)) pool.Add(m);

        // Fisher-Yates 洗牌后取前 count 个
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            RunMod tmp = pool[i];
            pool[i] = pool[j];
            pool[j] = tmp;
        }
        if (pool.Count > count) pool.RemoveRange(count, pool.Count - count);
        return pool;
    }
}
