using System;
using System.Collections.Generic;

// 存档的数据结构（JsonUtility 序列化，字段必须是 public 且类型可序列化）。
// 兼容规则：新增字段一律给默认值；读取旧版本 JSON 时缺少的字段保持默认，
// 再由 SaveSystem.Normalize 按默认模板补齐。不要重命名或删除已有字段。

/// <summary>整个存档。</summary>
[Serializable]
public class SaveData
{
    /// <summary>当前存档格式版本。结构有不兼容的改动时加一，并在 SaveSystem.Upgrade 里写迁移。</summary>
    public const int CurrentVersion = 1;

    public int version = CurrentVersion;
    public int coins = 0;
    public string activeShip = "";
    public string activeSkill = "";   // 空字符串 = 未选择技能
    public string language = "zh-CN"; // 界面语言：zh-CN / en（旧存档没有这个字段 → 默认中文，见 Loc）
    public SettingsSave settings = new SettingsSave(); // 设置（T11，旧存档没有 → 默认值，见 GameSettings）
    public TutorialSave tutorial = new TutorialSave(); // 新手引导进度（T12，旧存档没有 → 从头开始）
    public CodexSave codex = new CodexSave();          // 涂鸦图鉴（T14，旧存档没有 → 全部未解锁，只有铅笔）
    public List<ShipSave> ships = new List<ShipSave>();
    public List<SkillSave> skills = new List<SkillSave>();

    public ShipSave GetShip(string name)
    {
        if (ships == null || string.IsNullOrEmpty(name)) return null;
        for (int i = 0; i < ships.Count; i++)
            if (ships[i] != null && ships[i].name == name) return ships[i];
        return null;
    }

    public SkillSave GetSkill(string name)
    {
        if (skills == null || string.IsNullOrEmpty(name)) return null;
        for (int i = 0; i < skills.Count; i++)
            if (skills[i] != null && skills[i].name == name) return skills[i];
        return null;
    }
}

/// <summary>玩家设置（T11，GameSettings 读写）。</summary>
[Serializable]
public class SettingsSave
{
    public float masterVolume = 1f;
    public float musicVolume = 1f;     // 目前没有音乐，先存着
    public float sfxVolume = 1f;       // 目前没有音效，先存着
    public float shake = 1f;           // 震屏强度 0~1
    public int fullscreen = -1;        // -1 = 没设置过（不改窗口模式），0 = 窗口，1 = 全屏
}

/// <summary>涂鸦图鉴（T14，CodexData 读写）。</summary>
[Serializable]
public class CodexSave
{
    public List<CodexEnemySave> enemies = new List<CodexEnemySave>(); // 遇到过的敌人（含 Boss）和累计统计
    public List<string> mods = new List<string>();                    // 拿到过的模组 / 笔 / 文具 / 机身（RunMod.id）
}

[Serializable]
public class CodexEnemySave
{
    public string key = "";            // 预制体名（BallShooter、InkBlot…）或 "Boss:类型名"
    public int kills;
    public int turned;
}

/// <summary>新手引导进度（T12，TutorialHints 读写）。</summary>
[Serializable]
public class TutorialSave
{
    public int basicStep = 0;          // 第 1 页基础引导走到第几步（>= 步数 = 看完了）
    public bool weakPointSeen;         // 看过"Boss 溜了，圈弱点"提示
    public bool allySeen;              // 看过"敌人倒戈"提示
}

/// <summary>一项可升级的属性：最终值 = baseValue + upgrade × level。</summary>
[Serializable]
public class StatSave
{
    public int level = 0;
    public int max = 0;
    public float upgrade = 0f;
    public float baseValue = 0f;

    public StatSave() { }

    public StatSave(int level, int max, float upgrade, float baseValue)
    {
        this.level = level;
        this.max = max;
        this.upgrade = upgrade;
        this.baseValue = baseValue;
    }

    public int ClampedLevel => level < 0 ? 0 : (level > max ? max : level);

    public float Value => baseValue + upgrade * ClampedLevel;

    public StatSave Clone() => new StatSave(level, max, upgrade, baseValue);
}

/// <summary>一艘飞船。</summary>
[Serializable]
public class ShipSave
{
    public string name = "";
    public bool unlocked = false;
    public int price = 0;            // 解锁价格

    // 旧 XML 中的 <level resource max>：目前没有代码使用，原样保留
    public int rank = 0;
    public int rankMax = 0;
    public int rankResource = 0;

    public StatSave health;
    public StatSave shield;
    public StatSave ink;             // 墨水上限
    public StatSave inkRegen;        // 每秒墨水恢复

    public const string Health = "health";
    public const string Shield = "shield";
    public const string Ink = "ink";
    public const string InkRegen = "inkRegen";

    public StatSave GetStat(string stat)
    {
        switch (stat)
        {
            case Health: return health;
            case Shield: return shield;
            case Ink: return ink;
            case InkRegen: return inkRegen;
        }
        return null;
    }
}

/// <summary>一个技能。技能释放不再花金币，price 只是解锁价格。</summary>
[Serializable]
public class SkillSave
{
    public string name = "";
    public bool unlocked = false;
    public int price = 0;            // 解锁价格
    public int level = 1;
    public int maxLevel = 1;
    public List<SkillStat> stats = new List<SkillStat>();

    public SkillStat FindStat(string statName)
    {
        if (stats == null) return null;
        for (int i = 0; i < stats.Count; i++)
            if (stats[i] != null && stats[i].name == statName) return stats[i];
        return null;
    }

    /// <summary>读取技能参数的基础值（与原 XML 读法一致：只取节点文本，不叠加等级）。</summary>
    public float GetStat(string statName, float fallback)
    {
        SkillStat s = FindStat(statName);
        return s != null ? s.value : fallback;
    }
}

/// <summary>技能的一项参数（cooling / number / health / time 等）。</summary>
[Serializable]
public class SkillStat
{
    public string name = "";
    public float value = 0f;
    public float upgrade = 0f;

    public SkillStat() { }

    public SkillStat(string name, float value, float upgrade)
    {
        this.name = name;
        this.value = value;
        this.upgrade = upgrade;
    }
}
