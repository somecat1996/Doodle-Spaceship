using System;
using System.Collections.Generic;

/// <summary>
/// 超级模组（第三批）：升到第 10/20/30 级（RunManager.superModLevels）或按 F6 时，那次升级改为从这里三选一。
/// 不在 RunModLibrary 里，不会被普通抽卡抽到；每个只能选一次（maxStacks = 1）。
/// 卡片是粉色便利贴（noteColor），右上角标 "SUPER"。效果在 SuperModRunner / ThemeMods 里。
/// </summary>
public static class RunSuperMods
{
    public const string DoodleMaster = "doodle_master";
    public const string OneStrokeArt = "one_stroke_art";
    public const string RulerCompass = "ruler_compass";
    public const string CarbonCopy = "carbon_copy";
    public const string PassedNoteNetwork = "passed_note_network";

    public const string SlotLabel = "SUPER";
    /// <summary>超级模组便利贴的颜色（粉色）。</summary>
    public static UnityEngine.Color NoteColor = new UnityEngine.Color(1f, 0.66f, 0.8f, 1f);

    static List<RunMod> all;

    public static IList<RunMod> All
    {
        get
        {
            if (all == null) all = Build();
            return all;
        }
    }

    /// <summary>按 id 找超级模组；没有时 null。</summary>
    public static RunMod Get(string id)
    {
        return RunMod.Find(All, id);
    }

    static string[] T(params string[] s) { return s; }

    /// <summary>
    /// 超级模组：只能选一次，卡片是粉色便利贴、右上角标 SUPER；选中时除了自身效果，还消耗一次待弹出的超级模组选择。
    /// （RunMod 子类的示例：覆写 OnApply 加上一类模组共有的选中逻辑。）
    /// </summary>
    class SuperRunMod : RunMod
    {
        public SuperRunMod(string id, string name, string desc, string[] tags, string[] prereq, Action<RunStats> apply)
            : base(id, name, desc, tags, prereq, 1, apply)
        {
            slotLabel = SlotLabel;
            noteColor = NoteColor;
        }

        protected override void OnApply(RunStats s)
        {
            base.OnApply(s);
            if (s.pendingSuperPicks > 0) s.pendingSuperPicks--; // 消耗一次待弹出的超级模组选择
        }
    }

    static RunMod Super(string id, string name, string desc, string[] tags, string[] prereq, Action<RunStats> apply)
    {
        return new SuperRunMod(id, name, desc, tags, prereq, apply);
    }

    static List<RunMod> Build()
    {
        return new List<RunMod>
        {
            Super(DoodleMaster, "Doodle Master", "Bullets turn friendly after 1s. Enemies spawn 25% faster.",
                T("super", "bullet"), null, s => s.doodleMaster = true),

            Super(OneStrokeArt, "One-Stroke Art", "Loops stay 5s as zones that turn enemies.",
                T("super", "loop", "ally"), null, s => s.oneStrokeArt = true),

            Super(RulerCompass, "Ruler & Compass", "Strokes snap straight. Straight bounces deal 2x damage.",
                T("super", "ink", "reflect"), null, s => s.rulerCompass = true),

            Super(CarbonCopy, "Carbon Copy", "A mirrored twin copies your lines and draws fire.",
                T("super", "ink"), null, s => s.carbonCopy = true),

            Super(PassedNoteNetwork, "Passed Note Network", "Draw during patrols without getting caught.",
                T("super", "teacher"), T(RunModLibrary.PassingNotes), s => s.passedNoteNetwork = true),
        };
    }

    /// <summary>不重复地随机抽最多 count 个可用的超级模组（已选过的、前置不满足的不出现）。</summary>
    public static List<RunMod> Draw(RunStats stats, int count, Random rng)
    {
        return RunMod.DrawFrom(All, stats, count, rng);
    }
}
