using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 局内的装备槽。T34 起只剩 Pen（第一次升级选笔），之后就是普通模组；
/// 技能和飞机都在主菜单选（技能 = 存档 activeSkill，飞机 = activeShip，飞机自带的特点见 ShipTraitTuning）。
/// </summary>
public enum LoadoutSlot
{
    Pen,   // 笔：决定墨线效果
}

/// <summary>装备槽的可调数值（挂在 RunManager 的 Inspector 里）。</summary>
[System.Serializable]
public class LoadoutTuning
{
    [Tooltip("是否启用装备槽（关闭后升级直接抽普通模组）")]
    public bool enabled = true;
    [Tooltip("Pen 槽是否也给出 Pencil（保持默认笔）的卡片；默认只给新笔")]
    public bool offerPencil = false;
}

/// <summary>局外飞机自带的特点（T34，原来局内"机身"槽的 UFO Mode 挪到这里），挂在 RunManager 的 Inspector 里。</summary>
[System.Serializable]
public class ShipTraitTuning
{
    [Tooltip("UFO 飞机自带：受击碰撞体缩放（开局写进 RunStats.hitboxScale，1 = 不变）")]
    public float ufoHitboxScale = 0.6f;

    /// <summary>这架飞机开局的受击碰撞体缩放。</summary>
    public float HitboxScaleFor(string ship)
    {
        return ship == RunLoadout.ShipUfo ? ufoHitboxScale : 1f;
    }
}

/// <summary>
/// 装备槽的卡片（复用 RunMod，带 slotLabel；不在 RunModLibrary 里，不会被当成普通模组抽到，也不进结算的 MODS 列表）。
/// 卡片文字走本地化表（mod.pen_xxx）；PenName 是英文（日志用），界面显示用 PenLabel。
/// 另有菜单技能 / 飞机的显示名（SkillLabel / ShipLabel），结算和 HUD 的"笔 / 技能 / 飞机"一行用。
/// </summary>
public static class RunLoadout
{
    public static readonly LoadoutSlot[] Order = { LoadoutSlot.Pen };

    /// <summary>菜单里 UFO 飞机的存档名（SaveData.activeShip）。</summary>
    public const string ShipUfo = "UFO";

    static string[] T(params string[] s) { return s; }

    public static string SlotLabel(LoadoutSlot slot)
    {
        return "PEN";
    }

    public static string SlotSubtitle(LoadoutSlot slot)
    {
        return Loc.Get("slot.sub.pen", "Pick your pen");
    }

    /// <summary>某个槽的候选卡片。</summary>
    public static List<RunMod> Options(LoadoutSlot slot, LoadoutTuning tuning)
    {
        List<RunMod> list = new List<RunMod>();
        if (tuning.offerPencil) list.Add(PenCard(PenType.Pencil));
        list.Add(PenCard(PenType.Fountain));
        list.Add(PenCard(PenType.Highlighter));
        list.Add(PenCard(PenType.CorrectionTape));
        list.Add(PenCard(PenType.SpicyStrip));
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

    // ---------------- 当前语言的名称（界面显示用） ----------------

    public static string PenLabel(PenType pen)
    {
        return Loc.Get("mod.pen_" + pen.ToString().ToLowerInvariant() + ".name", PenName(pen));
    }

    /// <summary>菜单技能的显示名（skill.&lt;技能名&gt;.name）。</summary>
    public static string SkillLabel(string skill)
    {
        if (string.IsNullOrEmpty(skill)) return Loc.Get("run.none", "none");
        return Loc.Get("skill." + skill + ".name", SkillName(skill));
    }

    /// <summary>菜单飞机的显示名（ship.&lt;飞机名&gt;.name）。</summary>
    public static string ShipLabel(string ship)
    {
        if (string.IsNullOrEmpty(ship)) return Loc.Get("run.none", "none");
        return Loc.Get("ship." + ship + ".name", ship);
    }

    /// <summary>飞机自带特点的一行说明（菜单属性面板用）；没有特点返回 null。</summary>
    public static string ShipTraitText(string ship)
    {
        switch (ship)
        {
            case ShipUfo: return Loc.Get("ship.ufo.trait");
            default: return null;
        }
    }

    // ---------------- 英文名称（日志用） ----------------

    public static string PenName(PenType pen)
    {
        switch (pen)
        {
            case PenType.Fountain: return "Fountain Pen";
            case PenType.Highlighter: return "Highlighter";
            case PenType.CorrectionTape: return "Correction Tape";
            case PenType.SpicyStrip: return "Spicy Strip";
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
            case PenType.SpicyStrip: return "No bounce. Enemies in a loop switch sides instead of taking damage.";
            default: return "Ink lines bounce bullets.";
        }
    }

    /// <summary>技能的英文名（日志 / 兜底用）。</summary>
    public static string SkillName(string skill)
    {
        switch (skill)
        {
            case "Bait": return "Paper Ball";
            case "Shield": return "Tape Shield";
            case "Invensible": return "Correction Fluid";
            default: return string.IsNullOrEmpty(skill) ? "none" : skill;
        }
    }
}
