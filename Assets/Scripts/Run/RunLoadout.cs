using System.Collections.Generic;
using UnityEngine;

/// <summary>局内三个"文具槽"。前三次升级依次从这三个槽里选（没有可选项的槽跳过），之后才是普通模组。</summary>
public enum LoadoutSlot
{
    Pen,   // 笔：决定墨线效果
    Tool,  // 文具：右键技能（覆盖菜单里选的技能）
    Hull,  // 飞船特性：只影响本局
}

/// <summary>装备槽的可调数值（挂在 RunManager 的 Inspector 里）。</summary>
[System.Serializable]
public class LoadoutTuning
{
    [Tooltip("是否启用装备槽（关闭后升级直接抽普通模组）")]
    public bool enabled = true;
    [Tooltip("Pen 槽是否也给出 Pencil（保持默认笔）的卡片；默认只给三支新笔")]
    public bool offerPencil = false;

    [Header("Paper Plane")]
    public float paperPlaneInkMult = 1.3f;
    public int paperPlaneHealth = -1;

    [Header("UFO Mode")]
    [Tooltip("受击碰撞体缩放")]
    public float ufoHitboxScale = 0.6f;

    [Header("Pencil Tank")]
    public int pencilTankHealth = 2;
    public float pencilTankInkMult = 0.8f;
}

/// <summary>
/// 装备槽的卡片（复用 RunMod，带 slotLabel；不在 RunModLibrary 里，不会被当成普通模组抽到，也不进结算的 MODS 列表）。
/// 卡片文字走本地化表（mod.pen_xxx / mod.tool_xxx / mod.hull_xxx）；PenName / ToolName / HullName 是英文（日志用），
/// 界面显示用 PenLabel / ToolLabel / HullLabel。
/// </summary>
public static class RunLoadout
{
    public static readonly LoadoutSlot[] Order = { LoadoutSlot.Pen, LoadoutSlot.Tool, LoadoutSlot.Hull };

    public const string HullPaperPlane = "hull_paper_plane";
    public const string HullUfoMode = "hull_ufo_mode";
    public const string HullPencilTank = "hull_pencil_tank";

    static string[] T(params string[] s) { return s; }

    public static string SlotLabel(LoadoutSlot slot)
    {
        switch (slot)
        {
            case LoadoutSlot.Pen: return "PEN";
            case LoadoutSlot.Tool: return "TOOL";
            default: return "HULL";
        }
    }

    public static string SlotSubtitle(LoadoutSlot slot)
    {
        switch (slot)
        {
            case LoadoutSlot.Pen: return Loc.Get("slot.sub.pen", "Pick your pen");
            case LoadoutSlot.Tool: return Loc.Get("slot.sub.tool", "Pick your tool (right click)");
            default: return Loc.Get("slot.sub.hull", "Pick a hull trait for this run");
        }
    }

    /// <summary>某个槽的候选卡片。Tool 槽只列出 unlockedTools 里的技能；为空时返回空列表（该槽被跳过）。</summary>
    public static List<RunMod> Options(LoadoutSlot slot, LoadoutTuning tuning, IList<string> unlockedTools)
    {
        List<RunMod> list = new List<RunMod>();
        switch (slot)
        {
            case LoadoutSlot.Pen:
                if (tuning.offerPencil) list.Add(PenCard(PenType.Pencil));
                list.Add(PenCard(PenType.Fountain));
                list.Add(PenCard(PenType.Highlighter));
                list.Add(PenCard(PenType.CorrectionTape));
                break;

            case LoadoutSlot.Tool:
                if (unlockedTools != null)
                    foreach (string skill in unlockedTools)
                    {
                        string captured = skill;
                        list.Add(Card(new RunMod("tool_" + skill, ToolName(skill), ToolDescription(skill), T("tool"), null, 1,
                            s => { s.toolSkill = captured; s.loadoutStep++; }), LoadoutSlot.Tool));
                    }
                break;

            case LoadoutSlot.Hull:
                float pInk = tuning.paperPlaneInkMult;
                int pHp = tuning.paperPlaneHealth;
                list.Add(Args(Card(new RunMod(HullPaperPlane, "Paper Plane",
                    Percent(pInk) + " ink, " + Signed(pHp) + " max HP.", T("hull", "ink"), null, 1,
                    s => { s.hullTrait = HullPaperPlane; s.inkCapacityMult *= pInk; s.maxHealthBonus += pHp; if (pHp > 0) s.pendingHeal += pHp; s.loadoutStep++; }),
                    LoadoutSlot.Hull), Percent(pInk), Signed(pHp)));

                float hit = tuning.ufoHitboxScale;
                list.Add(Args(Card(new RunMod(HullUfoMode, "UFO Mode",
                    "Smaller hitbox (" + Percent(hit) + ").", T("hull", "defense"), null, 1,
                    s => { s.hullTrait = HullUfoMode; s.hitboxScale *= hit; s.loadoutStep++; }),
                    LoadoutSlot.Hull), Percent(hit)));

                float tInk = tuning.pencilTankInkMult;
                int tHp = tuning.pencilTankHealth;
                list.Add(Args(Card(new RunMod(HullPencilTank, "Pencil Tank",
                    Signed(tHp) + " max HP, " + Percent(tInk) + " ink.", T("hull", "defense"), null, 1,
                    s => { s.hullTrait = HullPencilTank; s.inkCapacityMult *= tInk; s.maxHealthBonus += tHp; if (tHp > 0) s.pendingHeal += tHp; s.loadoutStep++; }),
                    LoadoutSlot.Hull), Signed(tHp), Percent(tInk)));
                break;
        }
        return list;
    }

    static RunMod PenCard(PenType pen)
    {
        PenType captured = pen;
        return Card(new RunMod("pen_" + pen.ToString().ToLowerInvariant(), PenName(pen), PenDescription(pen), T("pen"), null, 1,
            s => { s.pen = captured; s.penChosen = true; s.loadoutStep++; }), LoadoutSlot.Pen);
    }

    static RunMod Card(RunMod m, LoadoutSlot slot)
    {
        m.slotLabel = SlotLabel(slot);
        return m;
    }

    /// <summary>描述的格式参数（本地化表 mod.hull_xxx.desc 里的 {0} {1}）。</summary>
    static RunMod Args(RunMod m, params object[] args)
    {
        m.descArgs = args;
        return m;
    }

    // ---------------- 当前语言的名称（界面显示用） ----------------

    public static string PenLabel(PenType pen)
    {
        return Loc.Get("mod.pen_" + pen.ToString().ToLowerInvariant() + ".name", PenName(pen));
    }

    public static string ToolLabel(string skill)
    {
        if (string.IsNullOrEmpty(skill)) return Loc.Get("run.none", "none");
        return Loc.Get("mod.tool_" + skill + ".name", ToolName(skill));
    }

    public static string HullLabel(string id)
    {
        if (string.IsNullOrEmpty(id)) return Loc.Get("run.none", "none");
        return Loc.Get("mod." + id + ".name", HullName(id));
    }

    // ---------------- 英文名称（日志用） ----------------

    public static string PenName(PenType pen)
    {
        switch (pen)
        {
            case PenType.Fountain: return "Fountain Pen";
            case PenType.Highlighter: return "Highlighter";
            case PenType.CorrectionTape: return "Correction Tape";
            default: return "Pencil";
        }
    }

    public static string PenDescription(PenType pen)
    {
        switch (pen)
        {
            case PenType.Fountain: return "No bounce. Enemies touching the ink take 1 damage.";
            case PenType.Highlighter: return "Bullets slide along the line and fly out its end.";
            case PenType.CorrectionTape: return "Wall: stops enemies and bullets. Lasts longer, costs more ink.";
            default: return "Ink lines bounce bullets.";
        }
    }

    public static string ToolName(string skill)
    {
        switch (skill)
        {
            case "Bait": return "Paper Ball";
            case "Shield": return "Tape Shield";
            case "Invensible": return "Correction Fluid";
            default: return string.IsNullOrEmpty(skill) ? "none" : skill;
        }
    }

    static string ToolDescription(string skill)
    {
        switch (skill)
        {
            case "Bait": return "Throw a bait. Bullets and enemies chase it.";
            case "Shield": return "Gain shield points.";
            case "Invensible": return "Become invincible for a short time.";
            default: return Loc.Get("tool.generic_desc", "Use this skill with right click.");
        }
    }

    public static string HullName(string id)
    {
        switch (id)
        {
            case HullPaperPlane: return "Paper Plane";
            case HullUfoMode: return "UFO Mode";
            case HullPencilTank: return "Pencil Tank";
            default: return "none";
        }
    }

    /// <summary>倍率写成百分比变化：1.3 → "+30%"，0.8 → "-20%"。</summary>
    static string Percent(float mult)
    {
        int p = Mathf.RoundToInt((mult - 1f) * 100f);
        return (p >= 0 ? "+" : "") + p + "%";
    }

    static string Signed(int n)
    {
        return (n >= 0 ? "+" : "") + n;
    }
}
