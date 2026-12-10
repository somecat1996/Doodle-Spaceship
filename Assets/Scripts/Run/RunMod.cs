using System;
using System.Collections.Generic;

/// <summary>
/// 局内模组定义（纯 C#，不用 ScriptableObject），也是所有模组 / 升级卡的基类。
/// 名称和描述走本地化表：key 为 mod.<id>.name / mod.<id>.desc（LocTable），表里没有时用构造时给的英文。
/// 描述里的数字（机身、兜底卡）放在 descArgs，表里用 {0} {1} 占位。
///
/// 模组分两半：
///  - 数据和"选中时做什么"：本类。选中时 Apply 把效果写进 RunStats（一般只是改倍率、打开开关），并记一层。
///  - 持续生效的运行时逻辑（需要每帧跑、订阅事件的）：写成 RunModEffect 的子类，挂在 RunManager 上，读 RunStats 的开关。
///
/// 扩展点：
///  - 简单模组：直接 new RunMod(id, 英文名, 英文描述, 标签, 前置, 叠加上限, s => 改 RunStats)，加进模组库的 Build 列表。
///  - 需要额外选中逻辑的一类模组：继承本类覆写 OnApply（参考 RunSuperMods.SuperRunMod），
///    或覆写 IsAvailable 加额外的出现条件（覆写时先调 base）。
/// </summary>
public class RunMod
{
    public readonly string id;
    readonly string nameEn;
    readonly string descEn;
    /// <summary>描述的格式参数（本地化表里的 {0} {1}）；null = 无参数。</summary>
    public object[] descArgs;
    public readonly string[] tags;
    public readonly string[] prerequisites; // 前置模组 id，需全部已获得；也可以是 RunStats.PenRequirement(pen)（需要某支笔）
    public readonly int maxStacks;
    readonly Action<RunStats> apply;

    /// <summary>装备槽卡片的槽位标签（"PEN" / "TOOL" / "HULL"）；普通模组为 null。卡片上显示在右上角（显示用 SlotLabelText）。</summary>
    public string slotLabel;

    /// <summary>当前语言的名字。</summary>
    public string displayName { get { return Loc.Get("mod." + id + ".name", nameEn); } }

    /// <summary>当前语言的描述。</summary>
    public string description { get { return Loc.FormatOr("mod." + id + ".desc", descEn, descArgs); } }

    /// <summary>英文名（日志用，不随语言变化）。</summary>
    public string EnglishName { get { return nameEn; } }

    /// <summary>当前语言的槽位标签；普通模组为 null。</summary>
    public string SlotLabelText
    {
        get { return string.IsNullOrEmpty(slotLabel) ? slotLabel : Loc.Get("slot." + slotLabel.ToLowerInvariant(), slotLabel); }
    }

    /// <summary>标签的显示文字（tag.&lt;tag&gt;，表里没有就原样大写）。</summary>
    public static string TagText(string tag)
    {
        if (string.IsNullOrEmpty(tag)) return tag;
        return Loc.Get("tag." + tag.ToLowerInvariant(), tag.ToUpperInvariant());
    }

    /// <summary>便利贴底色；null = 默认黄色。超级模组用粉色。</summary>
    public UnityEngine.Color? noteColor;

    public RunMod(string id, string displayName, string description, string[] tags, string[] prerequisites, int maxStacks, Action<RunStats> apply)
    {
        this.id = id;
        nameEn = displayName;
        descEn = description;
        this.tags = tags ?? new string[0];
        this.prerequisites = prerequisites ?? new string[0];
        this.maxStacks = Math.Max(1, maxStacks);
        this.apply = apply;
    }

    /// <summary>把效果写进本局属性（OnApply），并记一层。</summary>
    public void Apply(RunStats stats)
    {
        OnApply(stats);
        stats.AddStack(id);
    }

    /// <summary>选中时的效果（扩展点）。默认执行构造时给的 apply 委托。</summary>
    protected virtual void OnApply(RunStats stats)
    {
        if (apply != null) apply(stats);
    }

    /// <summary>是否可以被抽到（扩展点）：前置全部满足，且没到叠加上限。</summary>
    public virtual bool IsAvailable(RunStats stats)
    {
        if (stats.GetStacks(id) >= maxStacks) return false;
        foreach (string p in prerequisites)
            if (!stats.Has(p)) return false;
        return true;
    }

    // ---------------- 模组库共用的工具（RunModLibrary、RunSuperMods） ----------------

    /// <summary>在 list 里按 id 找模组；没有时 null。</summary>
    public static RunMod Find(IList<RunMod> list, string id)
    {
        foreach (RunMod m in list)
            if (m.id == id) return m;
        return null;
    }

    /// <summary>从 list 里不重复地随机抽最多 count 个当前可用（IsAvailable）的模组：Fisher-Yates 洗牌后取前 count 个。</summary>
    public static List<RunMod> DrawFrom(IList<RunMod> list, RunStats stats, int count, Random rng)
    {
        List<RunMod> pool = new List<RunMod>();
        foreach (RunMod m in list)
            if (m.IsAvailable(stats)) pool.Add(m);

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

/// <summary>
/// 普通模组库（升级三选一、课间商店从这里抽）。新增模组：加一个 id 常量，在 Build 里 new RunMod(...)，
/// 再在 LocTable 里填 mod.&lt;id&gt;.name / mod.&lt;id&gt;.desc 的中英文。
/// </summary>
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
    // 第二批
    /// <summary>已废弃（T35）：涂鸦策反模组已删除，倒戈改由辣条（PenType.SpicyStrip）触发。只留常量，旧存档 / 记录里可能还有这个 id。</summary>
    [System.Obsolete("T35：Graffiti Turn 已删除，倒戈由辣条触发（RunStats.pen == PenType.SpicyStrip）")]
    public const string GraffitiTurn = "graffiti_turn";
    public const string RedInk = "red_ink";
    public const string WholeClass = "whole_class";
    public const string Yearbook = "yearbook";
    // 倒戈扩充（T10）
    public const string Overtime = "overtime";
    public const string StudyGroup = "study_group";
    public const string LeakyPen = "leaky_pen";
    public const string HeavyInk = "heavy_ink";
    public const string BleedThrough = "bleed_through";
    public const string GrazeRefill = "graze_refill";
    public const string DoubleTape = "double_tape";
    // 第三批：主题模组（老师巡视）
    public const string ActNatural = "act_natural";
    public const string DeskCover = "desk_cover";
    public const string PassingNotes = "passing_notes";

    static List<RunMod> all;

    public static IList<RunMod> All
    {
        get
        {
            if (all == null) all = Build();
            return all;
        }
    }

    /// <summary>按 id 找普通模组；没有时 null。</summary>
    public static RunMod Get(string id)
    {
        return RunMod.Find(All, id);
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

            // ---- 第二批：倒戈流派（T35 起要先拿辣条；原来要 Graffiti Turn） ----
            new RunMod(RedInk, "Extra Spicy", "Turned enemies' bullets seek enemies.",
                T("ally"), T(PenReq(PenType.SpicyStrip)), 1, s => s.allyBulletsHome = true),

            new RunMod(WholeClass, "Whole Class", "Turn time +3s. Turn 2 more enemies at once.",
                T("ally"), T(PenReq(PenType.SpicyStrip)), 1, s => { s.flipDuration += 3f; s.flipCap += 2; }),

            new RunMod(Yearbook, "Yearbook", "Turned enemies drop 2x shavings on death.",
                T("ally", "xp"), T(WholeClass), 1, s => s.allyXpMult *= 2f),

            // ---- T10：倒戈扩充（时长、上限、结束时的墨水爆开） ----
            new RunMod(Overtime, "Overtime", "Turned enemies stay turned 2s longer.",
                T("ally"), T(PenReq(PenType.SpicyStrip)), 2, s => s.flipDuration += 2f),

            new RunMod(StudyGroup, "Study Group", "Turn 1 more enemy at once.",
                T("ally"), T(PenReq(PenType.SpicyStrip)), 2, s => s.flipCap += 1),

            new RunMod(LeakyPen, "Leaky Pen", "Turned enemies' final ink burst: +1 damage, +25% radius.",
                T("ally"), T(PenReq(PenType.SpicyStrip)), 2, s => { s.allyBurstDamageBonus += 1; s.allyBurstRadiusMult *= 1.25f; }),

            // ---- 第二批：误伤 / 生存 ----
            new RunMod(HeavyInk, "Heavy Ink", "Bullets deal +1 damage to enemies.",
                T("bullet"), null, 1, s => s.bulletEnemyDamageBonus += 1),

            new RunMod(BleedThrough, "Bleed Through", "Bullets pierce 1 more enemy.",
                T("bullet"), T(HeavyInk), 1, s => s.bulletPierce += 1),

            new RunMod(GrazeRefill, "Graze Refill", "Bullets grazing you refill ink.",
                T("ink"), null, 1, s => s.grazeRefill = true),

            new RunMod(DoubleTape, "Double Tape", "Heal 1 every 5 levels.",
                T("defense"), T(PaperArmor), 1, s => s.healEveryLevels = 5),

            // ---- 第三批：主题模组（和老师巡视联动，效果在 ThemeMods 里） ----
            new RunMod(ActNatural, "Act Natural", "Teacher looking, not caught: nearby bullets slow 50%.",
                T("teacher"), null, 1, s => s.actNatural = true),

            new RunMod(DeskCover, "Desk Cover", "Caught: lose a shield, not health. Once per page.",
                T("teacher", "defense"), T(ActNatural), 1, s => s.deskCover = true),

            new RunMod(PassingNotes, "Passing Notes", "During patrols, enemies stop shooting too.",
                T("teacher"), T(DeskCover), 1, s => s.passingNotes = true),
        };
    }

    /// <summary>"需要某支笔"的前置条件（写进 prerequisites），例如 T(PenReq(PenType.Highlighter))。</summary>
    public static string PenReq(PenType pen) { return RunStats.PenRequirement(pen); }

    /// <summary>不重复地随机抽最多 count 个可用模组。</summary>
    public static List<RunMod> Draw(RunStats stats, int count, Random rng)
    {
        return RunMod.DrawFrom(All, stats, count, rng);
    }
}
