using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>编辑器菜单：打开每局记录目录、把所有记录汇总成 CSV。</summary>
public static class RunLogMenu
{
    [MenuItem("Tools/Doodle/Open Run Logs")]
    static void OpenRunLogs()
    {
        string folder = RunLogCsv.Folder;
        Directory.CreateDirectory(folder);
        EditorUtility.OpenWithDefaultApp(folder);
    }

    [MenuItem("Tools/Doodle/Summarize Run Logs")]
    static void SummarizeRunLogs()
    {
        string folder = RunLogCsv.Folder;
        int count;
        string path = RunLogCsv.WriteSummary(folder, out count);
        Debug.Log("[RunLog] Summarized " + count + " run(s) into " + path);
        if (count == 0)
            EditorUtility.DisplayDialog("Summarize Run Logs", "No run logs found in\n" + folder + "\nThe CSV only has a header row.", "OK");
        EditorUtility.RevealInFinder(path);
    }
}
