using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 统一的存档入口。所有存档读写都走这里。
/// - 存档是 JSON：Application.persistentDataPath/save.json。
/// - 没有 save.json 时：第一次从旧 XML 迁移（StreamingAssets/data.xml，以及菜单曾经写到的 Application.dataPath/data.xml，
///   两者取并集、金币取较大值）；迁移过一次后（有标记文件）再没有存档就用默认值。
/// - 默认值以 StreamingAssets/data.xml 为只读模板（取价格、属性等配置，进度清零）；读不到模板时用代码内置默认值。
/// - 永远不再写 XML。
/// - 写入是原子的：先写 save.json.tmp，再替换 save.json（旧文件留作 save.json.bak）。
/// 菜单和战斗场景共用同一份内存数据（Data），改完调用 Save() 写盘。
/// </summary>
public static class SaveSystem
{
    public const string FileName = "save.json";
    public const string TempSuffix = ".tmp";
    public const string BackupSuffix = ".bak";
    /// <summary>旧 XML 已经迁移过的标记文件（与 save.json 同目录）。删除存档时保留它，这样不会再次从 XML 迁移。</summary>
    public const string MigratedMarkerName = "legacy_migrated";
    public const string LegacyXmlName = "data.xml";

    /// <summary>全新存档（没有可迁移的旧存档、或删除存档后）的初始金币。</summary>
    public static int DefaultCoins = 0;
    /// <summary>全新存档默认选中的飞船；不存在或未解锁时用第一艘已解锁的飞船。</summary>
    public static string DefaultShip = "Rocket";
    /// <summary>为 true 时 TryBuyShip / TryBuySkill 打印每一步的判断（前缀 [MenuBuy]）。由 MenuController.debugLog 设置。</summary>
    public static bool LogPurchases = false;

    static SaveData data;
    static SaveData defaults;

    public static string SaveFolder => Application.persistentDataPath;
    public static string SavePath => Path.Combine(SaveFolder, FileName);
    static string MarkerPath => Path.Combine(SaveFolder, MigratedMarkerName);
    static string StreamingXmlPath => Path.Combine(Application.streamingAssetsPath, LegacyXmlName);
    static string DataPathXmlPath => Path.Combine(Application.dataPath, LegacyXmlName);

    /// <summary>当前存档（第一次访问时从磁盘读取）。</summary>
    public static SaveData Data
    {
        get
        {
            if (data == null) data = LoadOrCreate();
            return data;
        }
    }

    public static bool HasSaveFile => File.Exists(SavePath);

    // 关闭 Domain Reload 时静态字段会跨 Play 保留，进入 Play 前清空缓存
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        data = null;
        defaults = null;
    }

    /// <summary>丢弃内存中的存档，下次访问 Data 时重新读盘。</summary>
    public static void Reload()
    {
        data = null;
    }

    // ===== 常用操作 =====

    public static int Coins => Data.coins;

    public static void SetCoins(int coins)
    {
        Data.coins = Mathf.Max(0, coins);
        Save();
    }

    /// <summary>金币够就扣款并解锁飞船，写盘后返回 true。已解锁时直接返回 true，不扣钱。</summary>
    public static bool TryBuyShip(string name)
    {
        ShipSave ship = Data.GetShip(name);
        if (ship == null) { LogBuy("TryBuyShip(" + name + "): not found in save"); return false; }
        LogBuy("TryBuyShip(" + name + "): coins=" + Data.coins + " price=" + ship.price + " unlocked=" + ship.unlocked);
        if (ship.unlocked) return true;
        if (Data.coins < ship.price) return false;
        Data.coins -= ship.price;
        ship.unlocked = true;
        Save();
        LogBuy("TryBuyShip(" + name + "): bought, coins left=" + Data.coins);
        return true;
    }

    /// <summary>金币够就扣款并解锁技能，写盘后返回 true。已解锁时直接返回 true，不扣钱。</summary>
    public static bool TryBuySkill(string name)
    {
        SkillSave skill = Data.GetSkill(name);
        if (skill == null) { LogBuy("TryBuySkill(" + name + "): not found in save"); return false; }
        LogBuy("TryBuySkill(" + name + "): coins=" + Data.coins + " price=" + skill.price + " unlocked=" + skill.unlocked);
        if (skill.unlocked) return true;
        if (Data.coins < skill.price) return false;
        Data.coins -= skill.price;
        skill.unlocked = true;
        Save();
        LogBuy("TryBuySkill(" + name + "): bought, coins left=" + Data.coins);
        return true;
    }

    static void LogBuy(string msg)
    {
        if (LogPurchases) Debug.Log("[MenuBuy] " + msg);
    }

    // ===== 飞船属性升级（菜单商店） =====

    /// <summary>升级价格 = UpgradePricePerLevel × (当前等级 + 1)。菜单里的 ShipUpgradeShop 会用自己的 Inspector 值覆盖它。</summary>
    public static int UpgradePricePerLevel = 50;

    /// <summary>下一级的价格；属性不存在或已满级时返回 -1。</summary>
    public static int GetUpgradePrice(StatSave stat)
    {
        if (stat == null || stat.ClampedLevel >= stat.max) return -1;
        return Mathf.Max(0, UpgradePricePerLevel) * (stat.ClampedLevel + 1);
    }

    /// <summary>
    /// 购买飞船某项属性的下一级（stat 用 ShipSave.Ink / InkRegen 等常量）。
    /// 飞船必须已解锁、属性未满级、金币足够；成功时扣款、等级加一并写盘，返回 true。
    /// </summary>
    public static bool TryUpgradeShipStat(string shipName, string stat)
    {
        ShipSave ship = Data.GetShip(shipName);
        if (ship == null || !ship.unlocked) return false;
        StatSave s = ship.GetStat(stat);
        int price = GetUpgradePrice(s);
        if (price < 0 || Data.coins < price) return false;
        Data.coins -= price;
        s.level = s.ClampedLevel + 1;
        Save();
        return true;
    }

    public static void SelectShip(string name)
    {
        Data.activeShip = name ?? "";
        Save();
    }

    public static void SelectSkill(string name)
    {
        Data.activeSkill = name ?? "";
        Save();
    }

    // ===== 读取 =====

    static SaveData LoadOrCreate()
    {
        SaveData loaded = TryLoadJson(SavePath);
        if (loaded == null && File.Exists(SavePath + BackupSuffix))
        {
            loaded = TryLoadJson(SavePath + BackupSuffix);
            if (loaded != null) Debug.LogWarning("[SaveSystem] save.json missing or corrupt, restored from backup.");
        }
        if (loaded != null)
        {
            Normalize(loaded);
            return loaded;
        }

        SaveData created = null;
        if (!File.Exists(MarkerPath))
        {
            created = MigrateFromLegacyXml();
            if (created != null) Debug.Log("[SaveSystem] Migrated legacy data.xml to " + SavePath);
        }
        if (created == null) created = CreateDefault();

        Normalize(created);
        Save(created);
        WriteMarker();
        return created;
    }

    static SaveData TryLoadJson(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return null;
            SaveData d = JsonUtility.FromJson<SaveData>(json);
            if (d == null) return null;
            Upgrade(d);
            return d;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] Failed to read " + path + ": " + e.Message);
            return null;
        }
    }

    /// <summary>按版本号升级旧格式的 JSON（目前只有版本 1）。</summary>
    static void Upgrade(SaveData d)
    {
        if (d.version < 1) d.version = 1;
        // 以后：if (d.version < 2) { ...; d.version = 2; }
        if (d.version < SaveData.CurrentVersion) d.version = SaveData.CurrentVersion;
    }

    // ===== 旧 XML 迁移 =====

    /// <summary>
    /// 读取旧 XML。以 StreamingAssets/data.xml 为主；若 Application.dataPath/data.xml（旧菜单写入的位置）也存在，
    /// 两者合并：解锁状态取并集，金币和等级取较大值，选择优先用后者（菜单写的才是最新选择）。
    /// 两个都没有时返回 null。
    /// </summary>
    static SaveData MigrateFromLegacyXml()
    {
        SaveData primary = LegacySaveImporter.TryLoadFile(StreamingXmlPath);
        SaveData menu = null;
        if (!SamePath(StreamingXmlPath, DataPathXmlPath))
            menu = LegacySaveImporter.TryLoadFile(DataPathXmlPath);

        if (primary == null) return menu;
        if (menu == null) return primary;

        primary.coins = Mathf.Max(primary.coins, menu.coins);

        foreach (ShipSave m in menu.ships)
        {
            ShipSave p = primary.GetShip(m.name);
            if (p == null) { primary.ships.Add(m); continue; }
            p.unlocked |= m.unlocked;
            MaxLevel(p.health, m.health);
            MaxLevel(p.shield, m.shield);
            MaxLevel(p.ink, m.ink);
            MaxLevel(p.inkRegen, m.inkRegen);
        }
        foreach (SkillSave m in menu.skills)
        {
            SkillSave p = primary.GetSkill(m.name);
            if (p == null) { primary.skills.Add(m); continue; }
            p.unlocked |= m.unlocked;
            p.level = Mathf.Max(p.level, m.level);
        }

        if (!string.IsNullOrEmpty(menu.activeShip)) primary.activeShip = menu.activeShip;
        if (!string.IsNullOrEmpty(menu.activeSkill)) primary.activeSkill = menu.activeSkill;
        return primary;
    }

    static void MaxLevel(StatSave into, StatSave other)
    {
        if (into == null || other == null) return;
        into.level = Mathf.Max(into.level, other.level);
    }

    static bool SamePath(string a, string b)
    {
        try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    // ===== 默认值 =====

    /// <summary>新建一份默认存档：配置来自模板，进度清零（金币 = DefaultCoins，只解锁免费飞船，不解锁技能）。</summary>
    public static SaveData CreateDefault()
    {
        SaveData d = CloneData(GetDefaults());
        d.coins = DefaultCoins;
        foreach (ShipSave s in d.ships) s.unlocked = s.price <= 0;
        foreach (SkillSave s in d.skills) s.unlocked = false;
        d.activeShip = DefaultShip;
        d.activeSkill = "";
        return d;
    }

    /// <summary>默认模板：StreamingAssets/data.xml（只读），读不到时用内置默认值。结果缓存。</summary>
    static SaveData GetDefaults()
    {
        if (defaults == null)
        {
            defaults = LegacySaveImporter.TryLoadFile(StreamingXmlPath);
            if (defaults == null || defaults.ships.Count == 0) defaults = BuiltInDefaults();
        }
        return defaults;
    }

    /// <summary>内置默认值，与 Assets/dataClean.xml 一致（模板读不到时使用，例如 Android 包内的 StreamingAssets 不能直接读）。</summary>
    static SaveData BuiltInDefaults()
    {
        SaveData d = new SaveData();
        d.activeShip = "Rocket";
        d.ships.Add(Ship("Rocket", true, 0, 0, 7, 5,
            new StatSave(3, 5, 1, 0), new StatSave(0, 3, 1, 0),
            new StatSave(2, 4, 1.5f, 10), new StatSave(2, 4, 0.5f, 3.5f)));
        d.ships.Add(Ship("Plane", false, 100, 0, 7, 10,
            new StatSave(2, 4, 1, 0), new StatSave(1, 4, 1, 0),
            new StatSave(4, 6, 1, 8), new StatSave(4, 6, 0.5f, 5)));
        d.ships.Add(Ship("UFO", false, 500, 1, 12, 20,
            new StatSave(1, 5, 1, 0), new StatSave(1, 5, 1, 0),
            new StatSave(2, 6, 2, 16), new StatSave(0, 6, 0.25f, 2.5f)));
        d.skills.Add(Skill("Shield", 100, new SkillStat("cooling", 10, 5), new SkillStat("number", 1, 2)));
        d.skills.Add(Skill("Bait", 200, new SkillStat("cooling", 5, 5), new SkillStat("health", 1, 1)));
        d.skills.Add(Skill("Invensible", 400, new SkillStat("cooling", 10, 5), new SkillStat("time", 2, 2)));
        return d;
    }

    static ShipSave Ship(string name, bool unlocked, int price, int rank, int rankMax, int rankResource,
        StatSave health, StatSave shield, StatSave ink, StatSave inkRegen)
    {
        return new ShipSave
        {
            name = name, unlocked = unlocked, price = price,
            rank = rank, rankMax = rankMax, rankResource = rankResource,
            health = health, shield = shield, ink = ink, inkRegen = inkRegen,
        };
    }

    static SkillSave Skill(string name, int price, params SkillStat[] stats)
    {
        SkillSave s = new SkillSave { name = name, unlocked = false, price = price, level = 1, maxLevel = 3 };
        s.stats.AddRange(stats);
        return s;
    }

    static SaveData CloneData(SaveData d) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d));

    /// <summary>
    /// 补齐和修正存档：缺少的飞船/技能/属性按默认模板补上（新飞船按价格决定是否解锁），
    /// 当前选择无效时退回到可用的选项。这样旧版本存档和以后新增内容都能正常读取。
    /// </summary>
    static void Normalize(SaveData d)
    {
        SaveData def = GetDefaults();
        if (d.ships == null) d.ships = new System.Collections.Generic.List<ShipSave>();
        if (d.skills == null) d.skills = new System.Collections.Generic.List<SkillSave>();
        d.ships.RemoveAll(s => s == null || string.IsNullOrEmpty(s.name));
        d.skills.RemoveAll(s => s == null || string.IsNullOrEmpty(s.name));
        if (d.activeShip == null) d.activeShip = "";
        if (d.activeSkill == null) d.activeSkill = "";
        d.language = Loc.Normalize(d.language); // 旧存档没有 language → 中文
        if (d.settings == null) d.settings = new SettingsSave(); // 旧存档没有设置 → 默认值
        if (d.tutorial == null) d.tutorial = new TutorialSave(); // 旧存档没有引导进度 → 从头开始
        if (d.tutorial.basicStep < 0) d.tutorial.basicStep = 0;
        if (d.codex == null) d.codex = new CodexSave(); // 旧存档没有图鉴 → 全部未解锁
        if (d.codex.enemies == null) d.codex.enemies = new System.Collections.Generic.List<CodexEnemySave>();
        if (d.codex.mods == null) d.codex.mods = new System.Collections.Generic.List<string>();
        d.codex.enemies.RemoveAll(e => e == null || string.IsNullOrEmpty(e.key));
        d.settings.masterVolume = Mathf.Clamp01(d.settings.masterVolume);
        d.settings.musicVolume = Mathf.Clamp01(d.settings.musicVolume);
        d.settings.sfxVolume = Mathf.Clamp01(d.settings.sfxVolume);
        d.settings.shake = Mathf.Clamp01(d.settings.shake);
        if (d.settings.fullscreen > 1 || d.settings.fullscreen < -1) d.settings.fullscreen = -1;
        d.activeShip = d.activeShip.Trim();
        d.activeSkill = d.activeSkill.Trim();
        if (d.coins < 0) d.coins = 0;

        foreach (ShipSave ds in def.ships)
        {
            ShipSave s = d.GetShip(ds.name);
            if (s == null)
            {
                s = CloneData(new SaveData { ships = { ds } }).ships[0];
                s.unlocked = s.price <= 0;
                d.ships.Add(s);
                continue;
            }
            s.health = FixStat(s.health, ds.health);
            s.shield = FixStat(s.shield, ds.shield);
            s.ink = FixStat(s.ink, ds.ink);
            s.inkRegen = FixStat(s.inkRegen, ds.inkRegen);
        }
        foreach (ShipSave s in d.ships)
        {
            // 模板里没有的飞船（理论上不会出现）按墨水默认表兜底
            s.health = FixStat(s.health, new StatSave(0, 0, 1, 0));
            s.shield = FixStat(s.shield, new StatSave(0, 0, 1, 0));
            s.ink = FixStat(s.ink, FromDefault(ShipSaveData.GetDefault(s.name, ShipSaveData.InkNode)));
            s.inkRegen = FixStat(s.inkRegen, FromDefault(ShipSaveData.GetDefault(s.name, ShipSaveData.InkRegenNode)));
        }

        foreach (SkillSave ds in def.skills)
        {
            SkillSave s = d.GetSkill(ds.name);
            if (s == null)
            {
                s = CloneData(new SaveData { skills = { ds } }).skills[0];
                s.unlocked = false;
                d.skills.Add(s);
                continue;
            }
            if (s.stats == null) s.stats = new System.Collections.Generic.List<SkillStat>();
            foreach (SkillStat st in ds.stats)
                if (s.FindStat(st.name) == null) s.stats.Add(new SkillStat(st.name, st.value, st.upgrade));
            if (s.maxLevel <= 0) s.maxLevel = ds.maxLevel;
        }

        // 当前飞船必须存在且已解锁
        ShipSave active = d.GetShip(d.activeShip);
        if (active == null || !active.unlocked)
        {
            ShipSave fallback = d.GetShip(DefaultShip);
            if (fallback == null || !fallback.unlocked) fallback = d.ships.Find(s => s.unlocked);
            if (fallback == null && d.ships.Count > 0) { fallback = d.ships[0]; fallback.unlocked = true; }
            d.activeShip = fallback != null ? fallback.name : "";
        }

        // 当前技能为空或必须已解锁
        if (d.activeSkill.Length > 0)
        {
            SkillSave skill = d.GetSkill(d.activeSkill);
            if (skill == null || !skill.unlocked) d.activeSkill = "";
        }
        d.version = SaveData.CurrentVersion;
    }

    static StatSave FixStat(StatSave s, StatSave def)
    {
        if (s == null) return def != null ? def.Clone() : new StatSave();
        if (s.max <= 0 && def != null && def.max > 0) s.max = def.max;
        if (s.level < 0) s.level = 0;
        if (s.level > s.max) s.level = s.max;
        return s;
    }

    static StatSave FromDefault(ShipSaveData.StatDefault d) => new StatSave(0, d.max, d.upgrade, d.baseValue);

    // ===== 写入 =====

    /// <summary>把当前存档写盘。</summary>
    public static void Save()
    {
        if (data == null) return; // 还没读过就没有改动
        Save(data);
    }

    /// <summary>原子写入：先写临时文件，再替换正式文件（旧文件保存为 .bak）。失败只打日志，不抛异常。</summary>
    static void Save(SaveData d)
    {
        string path = SavePath;
        string tmp = path + TempSuffix;
        string bak = path + BackupSuffix;
        try
        {
            Directory.CreateDirectory(SaveFolder);
            d.version = SaveData.CurrentVersion;
            File.WriteAllText(tmp, JsonUtility.ToJson(d, true));

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmp, path, bak);
                }
                catch (Exception)
                {
                    // 个别平台不支持 File.Replace：退回到 复制备份 + 删除 + 移动
                    File.Copy(path, bak, true);
                    File.Delete(path);
                    File.Move(tmp, path);
                }
            }
            else
            {
                File.Move(tmp, path);
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[SaveSystem] Failed to write " + path + ": " + e.Message);
        }
    }

    static void WriteMarker()
    {
        try
        {
            if (!File.Exists(MarkerPath))
                File.WriteAllText(MarkerPath, "Legacy data.xml has been migrated to " + FileName + ". Delete this file to migrate again.");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] Failed to write marker: " + e.Message);
        }
    }

    // ===== 删除（编辑器菜单用） =====

    /// <summary>删除存档（含临时文件和备份）。reimportLegacy 为 true 时同时删掉迁移标记，下次启动会重新从 XML 迁移。</summary>
    public static void DeleteSave(bool reimportLegacy)
    {
        TryDelete(SavePath);
        TryDelete(SavePath + TempSuffix);
        TryDelete(SavePath + BackupSuffix);
        if (reimportLegacy) TryDelete(MarkerPath);
        data = null;
        defaults = null;
    }

    static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception e) { Debug.LogWarning("[SaveSystem] Failed to delete " + path + ": " + e.Message); }
    }
}
