using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 单页（一张纸 = 一关）的难度参数。普通阶段沿用 SpawnDirector，每页开始时用这些参数在
/// GameController.spawnSettings 的基础上派生出一份新的 SpawnSettings 并从 0 秒重新开始刷怪。
/// </summary>
[Serializable]
public class PageConfig
{
    [Tooltip("普通阶段时长（秒），结束后停止刷普通怪，清场后出 Boss")]
    public float normalDuration = 150f;
    [Tooltip("生成间隔倍率（乘到 generateTime 和 minGenerateTime 上，越小越密）")]
    public float intervalScale = 1f;
    [Tooltip("解锁时间倍率（乘到每种敌人的解锁时间上，越小越早出现强敌）")]
    public float unlockTimeScale = 1f;
    [Tooltip("同屏上限加成（加到 maxAliveStart 和 maxAliveLimit 上）")]
    public int maxAliveBonus = 0;
    [Tooltip("第一次高峰的时间（秒），<=0 沿用基础设置")]
    public float firstSurgeTime = 75f;
    [Tooltip("每次高峰数量加成（加到最少/最多/上限上）")]
    public int surgeCountBonus = 0;
    [Tooltip("本页 Boss 的 id（见 BossRegistry：EraserKing、Inkling、PencilCarrier）；未知 id 退回 EraserKing")]
    public string bossId = BossRegistry.EraserKingId;

    public PageConfig() { }

    public PageConfig(float duration, float interval, float unlock, int aliveBonus, float firstSurge, int surgeBonus,
                      string boss = BossRegistry.EraserKingId)
    {
        bossId = boss;
        normalDuration = duration;
        intervalScale = interval;
        unlockTimeScale = unlock;
        maxAliveBonus = aliveBonus;
        firstSurgeTime = firstSurge;
        surgeCountBonus = surgeBonus;
    }

    /// <summary>
    /// 默认 4 页：越往后刷得越密、强敌越早解锁、同屏越多、高峰越早越大。
    /// Boss：第 2 页墨水瓶章鱼 Inkling，第 3 页铅笔母舰 Pencil Carrier，其余页暂时是 Eraser King。
    /// </summary>
    public static PageConfig[] CreateDefaults()
    {
        return new PageConfig[]
        {
            new PageConfig(150f, 1.00f, 1.00f, 0, 75f, 0),
            new PageConfig(150f, 0.85f, 0.60f, 1, 60f, 1, BossRegistry.InklingId),
            new PageConfig(150f, 0.72f, 0.35f, 2, 50f, 1, BossRegistry.PencilCarrierId),
            new PageConfig(150f, 0.60f, 0.15f, 3, 40f, 2),
        };
    }

    /// <summary>在基础刷怪设置上套用本页参数，返回新对象（不修改 baseSettings）。</summary>
    /// <param name="pageIndex">本页序号（从 0 开始）；SpawnSettings.MinPage 里的敌人在之前的页权重为 0。-1 = 不按页过滤。</param>
    public SpawnSettings BuildSpawnSettings(SpawnSettings baseSettings, int pageIndex = -1)
    {
        SpawnSettings b = baseSettings ?? new SpawnSettings();
        SpawnSettings s = JsonUtility.FromJson<SpawnSettings>(JsonUtility.ToJson(b));
        float u = Mathf.Max(0f, unlockTimeScale);

        // 解锁表：覆盖表 + 内置默认表合并后整体缩放，写回覆盖表（GetRule 优先查覆盖表）
        List<EnemySpawnRule> rules = new List<EnemySpawnRule>();
        HashSet<string> seen = new HashSet<string>();
        if (b.ruleOverrides != null)
            foreach (EnemySpawnRule r in b.ruleOverrides)
            {
                if (r.name == null || !seen.Add(r.name)) continue;
                rules.Add(new EnemySpawnRule(r.name, r.unlockTime * u, r.weight));
            }
        foreach (EnemySpawnRule r in SpawnSettings.DefaultRules)
            if (seen.Add(r.name))
                rules.Add(new EnemySpawnRule(r.name, r.unlockTime * u, r.weight));
        // T13：第三批敌人只从指定页开始出现
        if (pageIndex >= 0)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                int minPage;
                if (rules[i].name != null && SpawnSettings.MinPage.TryGetValue(rules[i].name, out minPage) && pageIndex + 1 < minPage)
                    rules[i] = new EnemySpawnRule(rules[i].name, rules[i].unlockTime, 0f);
            }
        }
        // T30：第 4 页的新敌人，开关打开才给权重（默认表里是 0）
        if (pageIndex + 1 >= Page4Enemies.minPage && Page4Options.Enemies)
        {
            for (int i = 0; i < rules.Count; i++)
                if (System.Array.IndexOf(Page4Enemies.Names, rules[i].name) >= 0 && rules[i].weight <= 0f)
                    rules[i] = new EnemySpawnRule(rules[i].name, rules[i].unlockTime, Page4Enemies.spawnWeight);
        }
        s.ruleOverrides = rules.ToArray();
        s.defaultUnlockTime = b.defaultUnlockTime * u;

        s.maxAliveStart = b.maxAliveStart + maxAliveBonus;
        s.maxAliveLimit = b.maxAliveLimit + maxAliveBonus;

        if (b.firstSurgeTime > 0f && firstSurgeTime > 0f)
            s.firstSurgeTime = firstSurgeTime;
        s.surgeMinCount = b.surgeMinCount + surgeCountBonus;
        s.surgeMaxCount = b.surgeMaxCount + surgeCountBonus;
        s.surgeCountLimit = b.surgeCountLimit + surgeCountBonus;
        return s;
    }
}
