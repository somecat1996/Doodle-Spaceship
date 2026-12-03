using System.Globalization;
using System.IO;
using System.Xml;
using UnityEngine;

/// <summary>
/// 旧 XML 存档（data.xml）的只读解析。只在两种场合使用：
/// 1. 第一次启动、还没有 save.json 时，把旧存档迁移成 JSON；
/// 2. 读取 StreamingAssets/data.xml 作为默认值模板。
/// 这里永远不写 XML。
/// </summary>
public static class LegacySaveImporter
{
    /// <summary>读取并解析一个 XML 存档文件；文件不存在或解析失败时返回 null。</summary>
    public static SaveData TryLoadFile(string path)
    {
        try
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            return Parse(File.ReadAllText(path));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[SaveSystem] Failed to read legacy save " + path + ": " + e.Message);
            return null;
        }
    }

    /// <summary>把 XML 文本解析成 SaveData。旧结构（speed/acceleration）先在内存中迁移为 ink/inkRegen。</summary>
    public static SaveData Parse(string xmlText)
    {
        XmlDocument xml = new XmlDocument();
        xml.LoadXml(xmlText);
        ShipSaveData.Migrate(xml);

        XmlNode root = xml.SelectSingleNode("data");
        if (root == null) return null;

        SaveData data = new SaveData();

        XmlNode active = root.SelectSingleNode("ActiveSettings");
        if (active != null)
        {
            data.activeShip = Text(active.SelectSingleNode("ActiveShip")).Trim();
            data.activeSkill = Text(active.SelectSingleNode("ActiveSkill")).Trim(); // 旧存档里空技能是换行+空格
            data.coins = ParseInt(Text(active.SelectSingleNode("Money")), 0);
        }

        XmlNode shipSettings = root.SelectSingleNode("ShipSettings");
        if (shipSettings != null)
        {
            foreach (XmlNode node in shipSettings.ChildNodes)
            {
                XmlElement e = node as XmlElement;
                if (e != null) data.ships.Add(ParseShip(e));
            }
        }

        XmlNode skillSettings = root.SelectSingleNode("SkillSettings");
        if (skillSettings != null)
        {
            foreach (XmlNode node in skillSettings.ChildNodes)
            {
                XmlElement e = node as XmlElement;
                if (e != null) data.skills.Add(ParseSkill(e));
            }
        }
        return data;
    }

    static ShipSave ParseShip(XmlElement e)
    {
        ShipSave s = new ShipSave();
        s.name = NameOf(e);
        s.unlocked = e.GetAttribute("available") == "true";
        s.price = ParseInt(Text(e.SelectSingleNode("price")), 0);

        XmlElement rank = e.SelectSingleNode("level") as XmlElement;
        if (rank != null)
        {
            s.rank = ParseInt(rank.InnerText, 0);
            s.rankMax = ParseInt(rank.GetAttribute("max"), 0);
            s.rankResource = ParseInt(rank.GetAttribute("resource"), 0);
        }

        s.health = ParseStat(e, ShipSave.Health, new ShipSaveData.StatDefault(0f, 1f, 0));
        s.shield = ParseStat(e, ShipSave.Shield, new ShipSaveData.StatDefault(0f, 1f, 0));
        s.ink = ParseStat(e, ShipSave.Ink, ShipSaveData.GetDefault(s.name, ShipSaveData.InkNode));
        s.inkRegen = ParseStat(e, ShipSave.InkRegen, ShipSaveData.GetDefault(s.name, ShipSaveData.InkRegenNode));
        return s;
    }

    /// <summary>读一项飞船属性；节点缺失时用默认值（等级 0）。</summary>
    static StatSave ParseStat(XmlElement ship, string stat, ShipSaveData.StatDefault d)
    {
        XmlElement node = ship.SelectSingleNode(stat) as XmlElement;
        if (node == null) return new StatSave(0, d.max, d.upgrade, d.baseValue);
        int max = ParseInt(node.GetAttribute("max"), d.max);
        int level = ParseInt(node.GetAttribute("level"), 0);
        return new StatSave(
            level < 0 ? 0 : (level > max ? max : level),
            max,
            ParseFloat(node.GetAttribute("upgrade"), d.upgrade),
            ParseFloat(node.InnerText, d.baseValue));
    }

    static SkillSave ParseSkill(XmlElement e)
    {
        SkillSave s = new SkillSave();
        s.name = NameOf(e);
        s.unlocked = e.GetAttribute("available") == "true";
        s.price = ParseInt(e.GetAttribute("price"), 0); // 解锁价格在属性里；子节点 <price> 是旧的释放花费，已废弃

        XmlElement level = e.SelectSingleNode("level") as XmlElement;
        if (level != null)
        {
            s.level = ParseInt(level.InnerText, 1);
            s.maxLevel = ParseInt(level.GetAttribute("max"), s.level);
        }

        foreach (XmlNode node in e.ChildNodes)
        {
            XmlElement c = node as XmlElement;
            if (c == null || c.Name == "level" || c.Name == "price") continue;
            s.stats.Add(new SkillStat(c.Name, ParseFloat(c.InnerText, 0f), ParseFloat(c.GetAttribute("upgrade"), 0f)));
        }
        return s;
    }

    static string NameOf(XmlElement e)
    {
        string n = e.GetAttribute("name");
        return string.IsNullOrEmpty(n) ? e.Name : n;
    }

    static string Text(XmlNode n) => n != null ? n.InnerText : "";

    static int ParseInt(string s, int fallback)
    {
        int v;
        return int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
    }

    static float ParseFloat(string s, float fallback)
    {
        float v;
        return float.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
    }
}
