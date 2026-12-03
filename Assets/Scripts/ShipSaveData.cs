using System.Collections.Generic;
using System.Globalization;
using System.Xml;

/// <summary>
/// 存档（data.xml）中飞船属性的读取与旧结构迁移。
/// 旧存档的每艘飞船有 speed / acceleration 两项，玩家移动改为实时跟随鼠标后已无效，
/// 现改为墨水相关的 ink（墨水上限）和 inkRegen（每秒墨水恢复）。
/// 加载存档后先调用 Migrate：缺少新节点时按默认表补上，并把旧节点删掉。
/// 菜单和游戏场景都会调用，所以无论读到新旧哪种存档都不会报错。
/// </summary>
public static class ShipSaveData
{
    public const string InkNode = "ink";
    public const string InkRegenNode = "inkRegen";

    /// <summary>一项属性的默认配置：最终值 = baseValue + upgrade × level。</summary>
    public struct StatDefault
    {
        public float baseValue;
        public float upgrade;
        public int max;

        public StatDefault(float b, float u, int m)
        {
            baseValue = b;
            upgrade = u;
            max = m;
        }
    }

    // 各飞船的墨水默认值（与 data.xml 中写入的值保持一致）
    // Rocket：均衡；Plane：墨水少但恢复快；UFO：墨水多但恢复慢
    static readonly Dictionary<string, StatDefault> InkDefaults = new Dictionary<string, StatDefault>
    {
        { "Rocket", new StatDefault(10f, 1.5f, 4) },
        { "Plane",  new StatDefault(8f,  1f,   6) },
        { "UFO",    new StatDefault(16f, 2f,   6) },
    };

    static readonly Dictionary<string, StatDefault> InkRegenDefaults = new Dictionary<string, StatDefault>
    {
        { "Rocket", new StatDefault(3.5f, 0.5f,  4) },
        { "Plane",  new StatDefault(5f,   0.5f,  6) },
        { "UFO",    new StatDefault(2.5f, 0.25f, 6) },
    };

    // 未知飞船（例如以后新增但忘了写存档）使用的兜底值，等于 InkSystem 的默认值
    static readonly StatDefault FallbackInk = new StatDefault(12f, 1f, 4);
    static readonly StatDefault FallbackInkRegen = new StatDefault(4f, 0.5f, 4);

    public static StatDefault GetDefault(string shipName, string stat)
    {
        StatDefault d;
        if (stat == InkNode)
            return InkDefaults.TryGetValue(shipName, out d) ? d : FallbackInk;
        return InkRegenDefaults.TryGetValue(shipName, out d) ? d : FallbackInkRegen;
    }

    /// <summary>
    /// 把整个存档迁移到新结构（只改内存中的 XmlDocument，不写盘）。
    /// 返回是否有改动。
    /// </summary>
    public static bool Migrate(XmlDocument xml)
    {
        XmlNode root = xml.SelectSingleNode("data");
        if (root == null) return false;
        XmlNode shipSettings = root.SelectSingleNode("ShipSettings");
        if (shipSettings == null) return false;

        bool changed = false;
        foreach (XmlNode node in shipSettings.ChildNodes)
        {
            XmlElement ship = node as XmlElement;
            if (ship == null) continue;
            changed |= MigrateStat(ship, InkNode, "speed");
            changed |= MigrateStat(ship, InkRegenNode, "acceleration");
        }
        return changed;
    }

    /// <summary>
    /// 迁移一项属性：新节点不存在时按默认表创建，等级沿用旧节点的等级（不超过新上限）；
    /// 旧节点若是不可升级的（upgrade 为 0，例如 UFO 的 acceleration），等级从 0 开始。
    /// 最后删除旧节点。
    /// </summary>
    static bool MigrateStat(XmlElement ship, string newName, string oldName)
    {
        bool changed = false;
        XmlElement newNode = ship.SelectSingleNode(newName) as XmlElement;
        XmlElement oldNode = ship.SelectSingleNode(oldName) as XmlElement;
        StatDefault d = GetDefault(ShipName(ship), newName);

        if (newNode == null)
        {
            int level = 0;
            if (oldNode != null && ParseFloat(oldNode.GetAttribute("upgrade"), 0f) != 0f)
                level = ParseInt(oldNode.GetAttribute("level"), 0);

            newNode = ship.OwnerDocument.CreateElement(newName);
            newNode.SetAttribute("level", Clamp(level, 0, d.max).ToString(CultureInfo.InvariantCulture));
            newNode.SetAttribute("max", d.max.ToString(CultureInfo.InvariantCulture));
            newNode.SetAttribute("upgrade", d.upgrade.ToString(CultureInfo.InvariantCulture));
            newNode.InnerText = d.baseValue.ToString(CultureInfo.InvariantCulture);

            if (oldNode != null)
                ship.InsertBefore(newNode, oldNode);
            else
                ship.AppendChild(newNode);
            changed = true;
        }
        else
        {
            // 新节点存在但缺少属性时补齐，避免后续解析出错
            if (!newNode.HasAttribute("max")) { newNode.SetAttribute("max", d.max.ToString(CultureInfo.InvariantCulture)); changed = true; }
            if (!newNode.HasAttribute("level")) { newNode.SetAttribute("level", "0"); changed = true; }
            if (!newNode.HasAttribute("upgrade")) { newNode.SetAttribute("upgrade", d.upgrade.ToString(CultureInfo.InvariantCulture)); changed = true; }
        }

        if (oldNode != null)
        {
            ship.RemoveChild(oldNode);
            changed = true;
        }
        return changed;
    }

    /// <summary>读取一项属性的最终值：基础值 + 每级增量 × 等级。节点缺失或格式错误时用默认表。</summary>
    public static float ReadStat(XmlElement ship, string stat)
    {
        StatDefault d = GetDefault(ShipName(ship), stat);
        XmlElement node = ship.SelectSingleNode(stat) as XmlElement;
        if (node == null) return d.baseValue;

        float baseValue = ParseFloat(node.InnerText, d.baseValue);
        float upgrade = ParseFloat(node.GetAttribute("upgrade"), d.upgrade);
        int max = ParseInt(node.GetAttribute("max"), d.max);
        int level = Clamp(ParseInt(node.GetAttribute("level"), 0), 0, max);
        return baseValue + upgrade * level;
    }

    /// <summary>读取一项属性的等级和最大等级（菜单显示星星用）。</summary>
    public static void ReadLevel(XmlElement ship, string stat, out int level, out int max)
    {
        StatDefault d = GetDefault(ShipName(ship), stat);
        XmlElement node = ship.SelectSingleNode(stat) as XmlElement;
        max = node != null ? ParseInt(node.GetAttribute("max"), d.max) : d.max;
        level = node != null ? Clamp(ParseInt(node.GetAttribute("level"), 0), 0, max) : 0;
    }

    static string ShipName(XmlElement ship)
    {
        string n = ship.GetAttribute("name");
        return string.IsNullOrEmpty(n) ? ship.Name : n;
    }

    static int ParseInt(string s, int fallback)
    {
        int v;
        return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
    }

    static float ParseFloat(string s, float fallback)
    {
        float v;
        return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
    }

    static int Clamp(int v, int min, int max)
    {
        return v < min ? min : (v > max ? max : v);
    }
}
