using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 轻量本地化：Loc.Get("key") / Loc.Format("key", args)。语言表在 LocTable（代码内字典，每个 key 一行中文 + 英文）。
///
/// 语言：zh-CN（默认）和 en，存在存档 SaveData.language 里（旧存档没有这个字段 → 默认中文）。
/// 查找顺序：当前语言 → 英文 → 调用方给的 fallback → key 本身（并打一次警告）。
/// 切换语言：Loc.SetLanguage 写存档并触发 LanguageChanged；菜单里的切换按钮会重新加载菜单场景，所有界面立即生效。
/// 战斗场景里的界面在创建 / 刷新文字时读当前语言（战斗中没有切换入口）。
/// 场景、预制体里写死的英文文字（"Buy"、"Game Over" 等）由 UIFont 的扫描按 LocTable.StaticTexts 替换，不改 YAML。
/// </summary>
public static class Loc
{
    public const string Chinese = "zh-CN";
    public const string English = "en";

    /// <summary>语言改变（已写存档）。</summary>
    public static event Action LanguageChanged;

    static string language;
    static readonly HashSet<string> warned = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        language = null;
        warned.Clear();
    }

    /// <summary>当前语言（zh-CN / en）；第一次访问时从存档读。</summary>
    public static string Language
    {
        get
        {
            if (language == null) language = Normalize(SaveSystem.Data != null ? SaveSystem.Data.language : null);
            return language;
        }
    }

    public static bool IsChinese { get { return Language == Chinese; } }

    public static string Normalize(string lang)
    {
        if (string.Equals(lang, English, StringComparison.OrdinalIgnoreCase)) return English;
        return Chinese; // 空、旧存档、未知值一律中文
    }

    /// <summary>切换语言并写存档。</summary>
    public static void SetLanguage(string lang)
    {
        lang = Normalize(lang);
        if (SaveSystem.Data != null && SaveSystem.Data.language != lang)
        {
            SaveSystem.Data.language = lang;
            SaveSystem.Save();
        }
        if (language == lang) return;
        language = lang;
        Action h = LanguageChanged;
        if (h != null) h();
    }

    /// <summary>在中文和英文之间切换。</summary>
    public static void ToggleLanguage()
    {
        SetLanguage(IsChinese ? English : Chinese);
    }

    public static string Get(string key)
    {
        return Get(key, null);
    }

    /// <summary>取当前语言的文字；表里没有这个 key 时返回 fallback（为 null 时返回 key 并警告一次）。</summary>
    public static string Get(string key, string fallback)
    {
        string[] row;
        if (key != null && LocTable.Rows.TryGetValue(key, out row))
        {
            string s = IsChinese ? row[0] : row[1];
            if (string.IsNullOrEmpty(s)) s = row[1];
            if (!string.IsNullOrEmpty(s)) return s;
        }
        if (fallback != null) return fallback;
        if (key != null && warned.Add(key)) Debug.LogWarning("[Loc] Missing key: " + key);
        return key ?? "";
    }

    /// <summary>英文文字（日志、存档记录用，不随语言变化）。</summary>
    public static string En(string key, string fallback = null)
    {
        string[] row;
        if (key != null && LocTable.Rows.TryGetValue(key, out row) && !string.IsNullOrEmpty(row[1])) return row[1];
        return fallback ?? key ?? "";
    }

    public static string Format(string key, params object[] args)
    {
        return SafeFormat(Get(key), args);
    }

    /// <summary>带格式参数；表里没有时直接返回 fallback（fallback 不再格式化）。</summary>
    public static string FormatOr(string key, string fallback, params object[] args)
    {
        string[] row;
        if (key == null || !LocTable.Rows.TryGetValue(key, out row)) return fallback;
        return SafeFormat(Get(key), args);
    }

    static string SafeFormat(string format, object[] args)
    {
        if (args == null || args.Length == 0) return format;
        try { return string.Format(format, args); }
        catch (FormatException) { return format; }
    }

    /// <summary>场景里写死的英文文字 → 当前语言；不在表里时返回 null。</summary>
    public static string TranslateStatic(string english)
    {
        if (string.IsNullOrEmpty(english)) return null;
        string key;
        if (!LocTable.StaticTexts.TryGetValue(english.Trim(), out key)) return null;
        return Get(key);
    }

    /// <summary>Boss 名字（按类型名找 boss.XXX，找不到用 Boss 自己的 DisplayName）。</summary>
    public static string BossName(PageBoss boss)
    {
        if (boss == null) return "";
        return Get("boss." + boss.GetType().Name, boss.DisplayName);
    }
}
