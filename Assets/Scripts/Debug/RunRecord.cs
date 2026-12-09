using System;
using System.Collections.Generic;

/// <summary>
/// 一局的记录（JsonUtility 序列化，字段必须 public）。由 RunLogger 填写，
/// 写到 persistentDataPath/runs/run_yyyyMMdd_HHmmss_结果.json；RunLogCsv 把所有记录汇总成 CSV。
/// 时间单位都是秒；"游戏时间"不含暂停和选卡（timeScale = 0）。
/// </summary>
[Serializable]
public class RunRecord
{
    public const int CurrentVersion = 1;
    public int version = CurrentVersion;

    // ---- 基本信息 ----
    public string date = "";            // 本地时间，yyyy-MM-dd HH:mm:ss
    public string dateUtc = "";         // ISO 8601
    public string result = "";          // Death / Victory / Abandoned
    public string ship = "";
    public string skill = "";           // 菜单里选的技能
    // ---- 局内装备槽（结束时读取 RunManager.Stats；没选的槽为空）----
    public string pen = "";             // 结束时的笔（F5 切换过就记最后一支）
    public bool penChosen;              // 是否在 Pen 槽正式选过笔（false = 一直是默认 Pencil）
    public string tool = "";            // 本局的技能（T34 起 = 菜单选的技能；之前是局内选的文具）
    public string hullTrait = "";       // 本局的飞机（T34 起 = 菜单选的飞机名，例如 "UFO"；之前是局内机身特性）

    // ---- 时长与页数 ----
    public float durationSeconds;       // 游戏时间
    public float realSeconds;           // 真实时间（含暂停、选卡）
    public int pageReached;             // 到达的页数（从 1 开始）
    public int pagesCleared;
    public List<PageRecord> pages = new List<PageRecord>();

    // ---- 等级与模组 ----
    public int finalLevel;
    public List<LevelRecord> levelUps = new List<LevelRecord>();
    public List<ModRecord> mods = new List<ModRecord>();

    // ---- 击杀 ----
    public int kills;
    public List<CountRecord> killsByType = new List<CountRecord>();
    public int killsByReflected;        // 被墨线反弹过的子弹打死
    public int killsByLoop;             // 画圈打死
    public int killsByEnemyBullet;      // 敌方子弹误伤（未反弹）
    public int killsByAllyBullet;       // 策反敌人的子弹打死
    public int killsByOther;            // 激光、Dog 冲撞、撞玩家等

    // ---- 倒戈（T10，旧记录没有这些字段时为 0）----
    public int alliesTurned;            // 被画圈策反的次数（同一只重新倒戈不重复算）
    public int killsByAlly;             // 倒戈敌人造成的击杀（子弹 / 冲撞 / 激光 / 图钉 / 墨水爆开，和上面的死因分类可重叠）
    public List<CountRecord> allyKillsByType = new List<CountRecord>(); // 按"出手的倒戈敌人"类型
    public int allyDamageToEnemies;     // 倒戈敌人对普通敌人造成的伤害
    public int allyDamageToBoss;        // 倒戈敌人对 Boss 本体 / 部位造成的伤害
    public int allyBursts;              // 倒戈结束时墨水爆开的次数
    public int allyBurstHits;           // 墨水爆开炸到的目标数

    // ---- 受到的伤害 ----
    public int damageTaken;
    public int hitsTaken;
    public List<CountRecord> damageBySource = new List<CountRecord>();

    // ---- 墨线 ----
    public float inkDrawn;              // 画线总长（世界单位）
    public int strokes;                 // 画线笔数
    public int loopsClosed;             // 画圈次数
    public int loopKills;               // 画圈击杀
    public int loopEnemiesHit;          // 画圈圈到并造成伤害的敌人次数

    // ---- 反弹 ----
    public int bulletsReflected;        // 被反弹的子弹数（每颗只算一次）
    public int reflectionsTotal;        // 反弹总次数（同一颗子弹多次反弹各算一次）
    public int reflectKills;            // 反弹击杀（= killsByReflected）

    // ---- 老师 ----
    public int teacherPatrols;
    public int teacherCaught;

    // ---- 结局 ----
    public string deathCause = "";      // 最后一次受伤的来源；通关为空

    // ---- 调参（F9 面板，结束时的值） ----
    public bool tuningChanged;
    public float tuneSpawnInterval = 1f;
    public float tuneEnemyHealth = 1f;
    public float tuneInkCapacity = 1f;
}

[Serializable]
public class PageRecord
{
    public int page;                    // 从 1 开始
    public float startTime;             // 本局游戏时间
    public float bossStartTime = -1f;   // -1 = 没到 Boss
    public float endTime;
    public float duration;
    public bool cleared;
}

[Serializable]
public class LevelRecord
{
    public int level;
    public float time;
}

[Serializable]
public class ModRecord
{
    public string id;
    public string name;
    public float time;
    public int level;                   // 选卡时的等级
}

[Serializable]
public class CountRecord
{
    public string key;
    public int count;

    public static void Add(List<CountRecord> list, string key, int amount)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].key == key)
            {
                list[i].count += amount;
                return;
            }
        }
        list.Add(new CountRecord { key = key, count = amount });
    }
}
