using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 每局记录的路径和 CSV 汇总（纯工具类，编辑器菜单 Tools/Doodle/Summarize Run Logs 调用）。
/// CSV 每局一行；按敌人类型的击杀和按来源的伤害展开成动态列（kill_xxx、dmg_xxx），取所有记录的并集。
/// </summary>
public static class RunLogCsv
{
    public const string FolderName = "runs";
    public const string FilePrefix = "run_";
    public const string SummaryFileName = "summary.csv";

    /// <summary>记录所在目录：persistentDataPath/runs。</summary>
    public static string Folder
    {
        get { return Path.Combine(Application.persistentDataPath, FolderName); }
    }

    /// <summary>读取目录下所有 run_*.json（按文件名排序，即按时间）。解析失败的跳过并记一条警告。</summary>
    public static List<KeyValuePair<string, RunRecord>> LoadAll(string folder)
    {
        List<KeyValuePair<string, RunRecord>> list = new List<KeyValuePair<string, RunRecord>>();
        if (!Directory.Exists(folder)) return list;
        string[] files = Directory.GetFiles(folder, FilePrefix + "*.json");
        Array.Sort(files, StringComparer.Ordinal);
        foreach (string f in files)
        {
            try
            {
                RunRecord r = JsonUtility.FromJson<RunRecord>(File.ReadAllText(f));
                if (r != null) list.Add(new KeyValuePair<string, RunRecord>(Path.GetFileName(f), r));
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[RunLog] Skip " + f + ": " + e.Message);
            }
        }
        return list;
    }

    /// <summary>把目录下所有记录汇总成 folder/summary.csv，返回写出的路径；runCount 为汇总的局数。</summary>
    public static string WriteSummary(string folder, out int runCount)
    {
        List<KeyValuePair<string, RunRecord>> runs = LoadAll(folder);
        runCount = runs.Count;
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, SummaryFileName);
        File.WriteAllText(path, BuildCsv(runs), new UTF8Encoding(true)); // 带 BOM，方便 Excel 直接打开
        return path;
    }

    public static string BuildCsv(List<KeyValuePair<string, RunRecord>> runs)
    {
        // 动态列：页数上限、敌人类型、伤害来源
        int maxPages = 0;
        SortedSet<string> killTypes = new SortedSet<string>(StringComparer.Ordinal);
        SortedSet<string> dmgSources = new SortedSet<string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, RunRecord> kv in runs)
        {
            RunRecord r = kv.Value;
            if (r.pages != null) maxPages = Math.Max(maxPages, r.pages.Count);
            if (r.killsByType != null) foreach (CountRecord c in r.killsByType) killTypes.Add(c.key ?? "");
            if (r.damageBySource != null) foreach (CountRecord c in r.damageBySource) dmgSources.Add(c.key ?? "");
        }

        List<string> header = new List<string>
        {
            "file", "date", "result", "ship", "skill", "pen", "penChosen", "tool", "hullTrait",
            "durationSeconds", "realSeconds", "pageReached", "pagesCleared",
        };
        for (int i = 1; i <= maxPages; i++)
        {
            header.Add("page" + i + "_seconds");
            header.Add("page" + i + "_bossAt");
        }
        header.AddRange(new[] { "finalLevel", "levelUps", "modCount", "mods",
            "kills", "killsByReflected", "killsByLoop", "killsByEnemyBullet", "killsByAllyBullet", "killsByOther",
            "alliesTurned", "killsByAlly", "allyDamageToEnemies", "allyDamageToBoss", "allyBursts", "allyBurstHits" });
        foreach (string k in killTypes) header.Add("kill_" + k);
        header.Add("damageTaken");
        header.Add("hitsTaken");
        foreach (string k in dmgSources) header.Add("dmg_" + k);
        header.AddRange(new[] { "inkDrawn", "strokes", "loopsClosed", "loopKills", "loopEnemiesHit",
            "bulletsReflected", "reflectionsTotal", "reflectKills", "teacherPatrols", "teacherCaught", "deathCause",
            "tuningChanged", "tuneSpawnInterval", "tuneEnemyHealth", "tuneInkCapacity" });

        StringBuilder sb = new StringBuilder();
        AppendRow(sb, header);

        List<string> row = new List<string>();
        foreach (KeyValuePair<string, RunRecord> kv in runs)
        {
            RunRecord r = kv.Value;
            row.Clear();
            row.Add(kv.Key);
            row.Add(r.date);
            row.Add(r.result);
            row.Add(r.ship);
            row.Add(r.skill);
            row.Add(r.pen);
            row.Add(r.penChosen ? "1" : "0");
            row.Add(r.tool);
            row.Add(r.hullTrait);
            row.Add(F(r.durationSeconds));
            row.Add(F(r.realSeconds));
            row.Add(I(r.pageReached));
            row.Add(I(r.pagesCleared));
            for (int i = 0; i < maxPages; i++)
            {
                PageRecord p = r.pages != null && i < r.pages.Count ? r.pages[i] : null;
                row.Add(p != null ? F(p.duration) : "");
                row.Add(p != null && p.bossStartTime >= 0f ? F(p.bossStartTime - p.startTime) : "");
            }
            row.Add(I(r.finalLevel));
            row.Add(JoinLevels(r.levelUps));
            row.Add(I(r.mods != null ? r.mods.Count : 0));
            row.Add(JoinMods(r.mods));
            row.Add(I(r.kills));
            row.Add(I(r.killsByReflected));
            row.Add(I(r.killsByLoop));
            row.Add(I(r.killsByEnemyBullet));
            row.Add(I(r.killsByAllyBullet));
            row.Add(I(r.killsByOther));
            row.Add(I(r.alliesTurned));
            row.Add(I(r.killsByAlly));
            row.Add(I(r.allyDamageToEnemies));
            row.Add(I(r.allyDamageToBoss));
            row.Add(I(r.allyBursts));
            row.Add(I(r.allyBurstHits));
            foreach (string k in killTypes) row.Add(I(Lookup(r.killsByType, k)));
            row.Add(I(r.damageTaken));
            row.Add(I(r.hitsTaken));
            foreach (string k in dmgSources) row.Add(I(Lookup(r.damageBySource, k)));
            row.Add(F(r.inkDrawn));
            row.Add(I(r.strokes));
            row.Add(I(r.loopsClosed));
            row.Add(I(r.loopKills));
            row.Add(I(r.loopEnemiesHit));
            row.Add(I(r.bulletsReflected));
            row.Add(I(r.reflectionsTotal));
            row.Add(I(r.reflectKills));
            row.Add(I(r.teacherPatrols));
            row.Add(I(r.teacherCaught));
            row.Add(r.deathCause);
            row.Add(r.tuningChanged ? "1" : "0");
            row.Add(F(r.tuneSpawnInterval));
            row.Add(F(r.tuneEnemyHealth));
            row.Add(F(r.tuneInkCapacity));
            AppendRow(sb, row);
        }
        return sb.ToString();
    }

    static int Lookup(List<CountRecord> list, string key)
    {
        if (list == null) return 0;
        foreach (CountRecord c in list)
            if (c.key == key) return c.count;
        return 0;
    }

    static string JoinLevels(List<LevelRecord> list)
    {
        if (list == null || list.Count == 0) return "";
        StringBuilder sb = new StringBuilder();
        foreach (LevelRecord l in list)
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(I(l.level)).Append('@').Append(F(l.time));
        }
        return sb.ToString();
    }

    static string JoinMods(List<ModRecord> list)
    {
        if (list == null || list.Count == 0) return "";
        StringBuilder sb = new StringBuilder();
        foreach (ModRecord m in list)
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(m.id).Append('@').Append(F(m.time));
        }
        return sb.ToString();
    }

    static string F(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
    static string I(int v) { return v.ToString(CultureInfo.InvariantCulture); }

    static void AppendRow(StringBuilder sb, List<string> cells)
    {
        for (int i = 0; i < cells.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(Escape(cells[i]));
        }
        sb.Append("\r\n");
    }

    static string Escape(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
}
