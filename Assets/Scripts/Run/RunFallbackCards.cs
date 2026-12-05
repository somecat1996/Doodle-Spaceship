using System.Collections.Generic;
using UnityEngine;

/// <summary>兜底奖励卡的可调参数（RunManager.fallbackCards）。</summary>
[System.Serializable]
public class FallbackCardTuning
{
    [Tooltip("普通模组不够填满一组卡片（包括全部拿满）时，用兜底奖励卡补齐；关掉则恢复原行为（拿满后不再弹卡）")]
    public bool enabled = true;
    [Tooltip("\"Snack Break\"：回复几点生命（不超过上限）；0 = 不出这张")]
    public int healAmount = 1;
    [Tooltip("\"Lunch Money\"：给多少金币；0 = 不出这张")]
    public int coins = 20;
    [Tooltip("\"Spare Cartridge\"：墨水上限倍率增加多少（0.1 = +10%）；0 = 不出这张")]
    public float inkCapacityBonus = 0.1f;
    [Tooltip("兜底卡的便利贴底色（和普通黄色区分）")]
    public Color noteColor = new Color(0.78f, 0.9f, 1f, 1f);
}

/// <summary>
/// 兜底奖励卡：模组池耗尽（或剩下的不够一组）时补进三选一，可以无限次选。
/// 不在 RunModLibrary 里（不会被普通抽卡抽到，也不会出现在结算的 MODS 列表里）。
/// 卡片文字走本地化表（mod.fallback_xxx），数字放在 descArgs。
/// </summary>
public static class RunFallbackCards
{
    public const string HealId = "fallback_heal";
    public const string CoinsId = "fallback_coins";
    public const string InkId = "fallback_ink";

    /// <summary>按参数生成可用的兜底卡（顺序固定：回血、金币、墨水上限）。每次调用都新建，数值改了立即生效。</summary>
    public static List<RunMod> Build(FallbackCardTuning t)
    {
        List<RunMod> list = new List<RunMod>();
        if (t == null || !t.enabled) return list;

        if (t.healAmount > 0)
        {
            int heal = t.healAmount;
            list.Add(Card(new RunMod(HealId, "Snack Break",
                "Restore " + heal + " health.", new[] { "bonus" }, null, 1,
                s => s.pendingHeal += heal), t, heal)); // RunManager.Pick 之后的 ApplyHealth 会结算
        }
        if (t.coins > 0)
        {
            int coins = t.coins;
            list.Add(Card(new RunMod(CoinsId, "Lunch Money",
                "+" + coins + " coins.", new[] { "bonus" }, null, 1,
                s =>
                {
                    GameController gc = TargetService.GameController;
                    if (gc != null) gc.AddMoney(coins); // 进本局钱包，结算 / 退出时随本局金币一起存档
                }), t, coins));
        }
        if (t.inkCapacityBonus > 0f)
        {
            float bonus = t.inkCapacityBonus;
            list.Add(Card(new RunMod(InkId, "Spare Cartridge",
                "Max ink +" + Mathf.RoundToInt(bonus * 100f) + "%.", new[] { "bonus", "ink" }, null, 1,
                s => s.inkCapacityMult += bonus), t, Mathf.RoundToInt(bonus * 100f)));
        }
        return list;
    }

    /// <summary>把 choices 用兜底卡补到 count 张（不重复同一张兜底卡）；兜底卡不够时能补几张补几张。</summary>
    public static void FillUp(List<RunMod> choices, int count, FallbackCardTuning t)
    {
        if (choices == null || choices.Count >= count) return;
        foreach (RunMod m in Build(t))
        {
            if (choices.Count >= count) break;
            choices.Add(m);
        }
    }

    static RunMod Card(RunMod m, FallbackCardTuning t, params object[] descArgs)
    {
        m.noteColor = t.noteColor;
        m.descArgs = descArgs;
        return m;
    }
}
