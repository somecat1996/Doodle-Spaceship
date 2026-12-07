using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 单种敌人的刷怪规则：按预制体名称（GameObject.name）匹配。
/// </summary>
[Serializable]
public struct EnemySpawnRule
{
    [Tooltip("敌人预制体名称（GameObject.name），区分大小写")]
    public string name;
    [Tooltip("开局后多少秒解锁（秒）")]
    public float unlockTime;
    [Tooltip("已解锁敌人中的随机权重（<=0 表示不生成）")]
    public float weight;

    public EnemySpawnRule(string name, float unlockTime, float weight)
    {
        this.name = name;
        this.unlockTime = unlockTime;
        this.weight = weight;
    }
}

/// <summary>
/// 波次刷怪的全部可调参数（在 GameController 的 Inspector 里展开 Spawn Settings 修改）。
/// 基础生成间隔仍沿用 GameController.generateTime / spawnRampSeconds / minGenerateTime。
/// </summary>
[Serializable]
public class SpawnSettings
{
    // ===== 默认解锁表（代码内置）=====
    // 难度判断：
    //  BallShooter   追踪球速度 4、会拐弯，最容易引去误伤敌人，奖励最低(5) → 开局就有
    //  Prism         直线快弹（速度 20），有蓄力前摇，需要反应           → 40 秒
    //  Dog           不射击，靠近后蓄力直线冲刺，会撞死其他敌人；可用墨线反射 → 70 秒
    //  SpreadShooter 同 Prism 但一次 3 发扇形，覆盖面大                 → 90 秒
    //  LaserShooter  贯穿激光、瞬间命中、可被墨线反射，奖励最高(15)    → 150 秒
    //  第二批（代码生成，见 Enemy/Batch2/Batch2Enemies）：
    //  InkBlot        慢慢追玩家、无子弹，中弹分裂，吸墨线变大            → 60 秒
    //  BookKnight     正面 120° 挡子弹，只能打背面/侧面，擦墨线             → 100 秒
    //  ThumbtackMiner 随机游走、放图钉（碰到伤人，被子弹/墨线碰到弹 4 发）→ 130 秒
    //  第三批（代码生成，见 Enemy/Batch3/Batch3Enemies，T13；只从第 2 页开始出现，见 MinPage）：
    //  Calculator     数字点阵弹幕，慢、好认，适合引诱                        → 30 秒（第 2 页 ×0.6 = 18 秒）
    //  WhiteOut       喷修正液：擦墨线、不能画线；少量慢弹                     → 50 秒
    //  GlueStick      一路涂胶：飞船减速、子弹变慢                             → 70 秒
    // 不在表里的敌人（例如以后追加到 enemyList 末尾的新预制体）使用 defaultUnlockTime / defaultWeight。
    public static readonly EnemySpawnRule[] DefaultRules =
    {
        new EnemySpawnRule("BallShooter",   0f,   3f),
        new EnemySpawnRule("Prism",         40f,  3f),
        new EnemySpawnRule("Dog",           70f,  2f),
        new EnemySpawnRule("SpreadShooter", 90f,  2f),
        new EnemySpawnRule("LaserShooter",  150f, 1.5f),
        new EnemySpawnRule("InkBlot",        60f, 2f),
        new EnemySpawnRule("BookKnight",     100f, 2f),
        new EnemySpawnRule("ThumbtackMiner", 130f, 2f),
        new EnemySpawnRule("Calculator",     30f, 2f),
        new EnemySpawnRule("WhiteOut",       50f, 1.8f),
        new EnemySpawnRule("GlueStick",      70f, 1.8f),
        // 第 4 页敌人（T30，默认关闭）：这里权重必须是 0，开关打开时 PageConfig.BuildSpawnSettings 在第 4 页给权重
        new EnemySpawnRule("TapeRacer",      30f, 0f),
        new EnemySpawnRule("MultipleChoice", 50f, 0f),
    };

    /// <summary>
    /// 从第几页（从 1 开始）才出现的敌人（T13）。纸页系统按页生成刷怪设置时，之前的页把它们的权重设为 0。
    /// 没有纸页系统（PageDirector）时不生效，按解锁时间出现。
    /// </summary>
    public static readonly Dictionary<string, int> MinPage = new Dictionary<string, int>
    {
        { "Calculator", 2 },
        { "WhiteOut", 2 },
        { "GlueStick", 2 },
    };

    [Header("解锁与权重")]
    [Tooltip("按名称覆盖内置默认表（可留空）。同名条目以这里为准")]
    public EnemySpawnRule[] ruleOverrides = new EnemySpawnRule[0];
    [Tooltip("表里查不到的敌人：解锁时间（秒）")]
    public float defaultUnlockTime = 120f;
    [Tooltip("表里查不到的敌人：权重")]
    public float defaultWeight = 1.5f;
    [Tooltip("新敌人解锁后，下一次生成必定是它（让玩家看到新面孔）")]
    public bool introduceNewEnemies = true;

    [Header("开局")]
    [Tooltip("开局后第一只敌人的生成延迟（秒）")]
    public float firstSpawnDelay = 1f;

    [Header("小高峰")]
    [Tooltip("第一次高峰的时间（秒）。<=0 关闭高峰")]
    public float firstSurgeTime = 75f;
    [Tooltip("两次高峰之间的间隔下限（秒，从上次喘息结束算起）")]
    public float surgeIntervalMin = 60f;
    [Tooltip("两次高峰之间的间隔上限（秒）")]
    public float surgeIntervalMax = 80f;
    [Tooltip("高峰前的预警时长（秒），期间暂停普通刷怪并在倒计时 UI 上提示")]
    public float surgeWarningSeconds = 3f;
    [Tooltip("每次高峰最少生成数量")]
    public int surgeMinCount = 2;
    [Tooltip("每次高峰最多生成数量（含）")]
    public int surgeMaxCount = 4;
    [Tooltip("每经过一次高峰，数量额外增加多少（可为小数，向下取整）")]
    public float surgeCountGrowth = 0.34f;
    [Tooltip("高峰数量的绝对上限")]
    public int surgeCountLimit = 6;
    [Tooltip("高峰内相邻两只的间隔（秒）")]
    public float surgeSpawnInterval = 0.8f;
    [Tooltip("高峰结束后的喘息时间（秒），期间不刷怪")]
    public float restSeconds = 10f;

    [Header("同屏上限")]
    [Tooltip("开局时的同屏敌人上限")]
    public int maxAliveStart = 4;
    [Tooltip("每经过这么多秒，上限 +1。<=0 表示不增长")]
    public float maxAliveGrowthSeconds = 60f;
    [Tooltip("同屏上限的最大值")]
    public int maxAliveLimit = 8;
    [Tooltip("高峰期间允许额外超出上限的数量")]
    public int surgeExtraAlive = 2;
    [Tooltip("达到上限时，隔多久再尝试生成（秒）")]
    public float capRetryDelay = 1f;

    [Header("预警表现（复用 countdown UI）")]
    public Color warningColor = new Color(0.9f, 0.15f, 0.15f, 1f);

    /// <summary>按名称查规则：覆盖表 → 默认表 → 默认值。</summary>
    public EnemySpawnRule GetRule(string prefabName)
    {
        string n = CleanName(prefabName);
        if (ruleOverrides != null)
            foreach (EnemySpawnRule r in ruleOverrides)
                if (r.name == n) return r;
        foreach (EnemySpawnRule r in DefaultRules)
            if (r.name == n) return r;
        return new EnemySpawnRule(n, defaultUnlockTime, defaultWeight);
    }

    static string CleanName(string n)
    {
        if (string.IsNullOrEmpty(n)) return "";
        const string clone = "(Clone)";
        n = n.Trim();
        if (n.EndsWith(clone)) n = n.Substring(0, n.Length - clone.Length).Trim();
        return n;
    }
}
