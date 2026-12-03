using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>编辑器菜单：打开存档目录、删除存档。</summary>
public static class SaveSystemMenu
{
    [MenuItem("Tools/Doodle/Open Save Folder")]
    static void OpenSaveFolder()
    {
        string folder = SaveSystem.SaveFolder;
        Directory.CreateDirectory(folder);
        // 有存档时选中 save.json，没有时直接打开目录
        if (File.Exists(SaveSystem.SavePath))
            EditorUtility.RevealInFinder(SaveSystem.SavePath);
        else
            EditorUtility.OpenWithDefaultApp(folder);
    }

    [MenuItem("Tools/Doodle/Delete Save")]
    static void DeleteSave()
    {
        if (!EditorUtility.DisplayDialog("Delete Save",
            "Delete " + SaveSystem.SavePath + " ?\nThe next launch starts with default data.",
            "Delete", "Cancel"))
            return;
        SaveSystem.DeleteSave(false);
        Debug.Log("[SaveSystem] Save deleted. Next launch starts with default data.");
    }

    [MenuItem("Tools/Doodle/Delete Save And Re-migrate Legacy XML")]
    static void DeleteSaveAndRemigrate()
    {
        if (!EditorUtility.DisplayDialog("Delete Save",
            "Delete " + SaveSystem.SavePath + " ?\nThe next launch migrates data.xml again.",
            "Delete", "Cancel"))
            return;
        SaveSystem.DeleteSave(true);
        Debug.Log("[SaveSystem] Save deleted. Next launch migrates legacy data.xml again.");
    }
}
