using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>EditMode 检查（T23）：存档迁移、LocTable 完整性、构建场景列表、图鉴图标（T24）。游戏程序集里的检查通过反射调用 SmokeScenarios。</summary>
public class SmokeEditModeTests
{
    static string Call(string method, params object[] args)
    {
        Type t = Type.GetType("SmokeScenarios, Assembly-CSharp");
        Assert.IsNotNull(t, "SmokeScenarios not found in Assembly-CSharp");
        return (string)t.GetMethod(method).Invoke(null, args);
    }

    [Test]
    public void SaveMigration_OldSaveGetsDefaults()
    {
        string err = Call("CheckSaveMigration", Path.Combine(Path.GetTempPath(), "DoodleSmoke", "SaveMigration"));
        if (err != null) Assert.Fail(err);
    }

    [Test]
    public void LocTable_CompleteAndKeysExist()
    {
        string err = Call("CheckLocTable", Path.Combine(Application.dataPath, "Scripts"));
        if (err != null) Assert.Fail(err);
    }

    /// <summary>图鉴模组 / 装备图标（T24）：每个都有专门的涂鸦；PNG 导出到临时目录 DoodleSmoke/CodexIcons。</summary>
    [Test]
    public void CodexIcons_EveryModHasDoodle()
    {
        string err = Call("CheckCodexIcons", Path.Combine(Path.GetTempPath(), "DoodleSmoke", "CodexIcons"));
        if (err != null) Assert.Fail(err);
    }

    /// <summary>§22 §29 §30（T27）：语言、设置、新手引导进度存档往返一致。</summary>
    [Test]
    public void S29_SettingsLanguageTutorial_RoundTrip()
    {
        Type t = Type.GetType("AcceptanceScenarios, Assembly-CSharp");
        Assert.IsNotNull(t, "AcceptanceScenarios not found");
        string err = (string)t.GetMethod("CheckSettingsRoundTrip").Invoke(null, new object[] { Path.Combine(Path.GetTempPath(), "DoodleSmoke", "SettingsRoundTrip") });
        if (err != null) Assert.Fail(err);
    }

    /// <summary>代码里按序号加载场景：0 = Menu（MenuController 返回、GameController.Stop），1 = Main（开始游戏、Restart）。</summary>
    [Test]
    public void BuildScenes_MenuIs0_MainIs1()
    {
        EditorBuildSettingsScene[] s = EditorBuildSettings.scenes;
        Assert.GreaterOrEqual(s.Length, 2, "Build settings need Menu (0) and Main (1); got " + s.Length + " scene(s)");
        StringAssert.EndsWith("Menu.unity", s[0].path);
        StringAssert.EndsWith("Main.unity", s[1].path);
        Assert.IsTrue(s[0].enabled && s[1].enabled, "Menu / Main must be enabled");
    }
}
