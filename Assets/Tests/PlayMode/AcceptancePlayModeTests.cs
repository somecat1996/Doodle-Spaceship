using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// PlayMode 自动验收测试（T27）：场景脚本在游戏程序集的 AcceptanceScenarios，失败记录和数据隔离沿用 SmokeScenarios。
/// 测试名前缀是 ACCEPTANCE 的节号。下面是冒烟测试（T23）原来的说明：
/// PlayMode 冒烟测试（T23）。测试程序集引用不到 Assembly-CSharp，所以通过反射调用游戏程序集里的 SmokeScenarios：
/// 每个测试跑一个场景脚本，期间收集所有 Error / Exception / Assert 日志，场景结束后有任何报错或 SmokeScenarios.Failures 就失败。
/// 存档等数据写到临时目录（SmokeScenarios.IsolateData），不碰真实存档。
/// </summary>
public class AcceptancePlayModeTests
{
    static Type Scenarios
    {
        get
        {
            Type t = Type.GetType("SmokeScenarios, Assembly-CSharp");
            Assert.IsNotNull(t, "SmokeScenarios not found in Assembly-CSharp");
            return t;
        }
    }

    readonly List<string> errors = new List<string>();

    void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            errors.Add(type + ": " + condition + "\n" + stackTrace);
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        errors.Clear();
        LogAssert.ignoreFailingMessages = true; // 自己收集，场景跑完一起报
        Application.logMessageReceived += OnLog;
        string dir = Path.Combine(Path.GetTempPath(), "DoodleSmoke", TestContext.CurrentContext.Test.Name);
        Scenarios.GetMethod("IsolateData").Invoke(null, new object[] { dir });
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Application.logMessageReceived -= OnLog;
        Scenarios.GetMethod("EndIsolation").Invoke(null, null);
        yield return null;
    }

    static Type Acceptance
    {
        get
        {
            Type t = Type.GetType("AcceptanceScenarios, Assembly-CSharp");
            Assert.IsNotNull(t, "AcceptanceScenarios not found in Assembly-CSharp");
            return t;
        }
    }

    IEnumerator Run(string name)
    {
        float start = Time.realtimeSinceStartup;
        IEnumerator e = (IEnumerator)Acceptance.GetMethod(name).Invoke(null, null);
        yield return e;
        var failures = (List<string>)Scenarios.GetField("Failures").GetValue(null);
        var notes = (List<string>)Scenarios.GetField("Notes").GetValue(null);
        TestContext.WriteLine(name + " took " + (Time.realtimeSinceStartup - start).ToString("0.0") + " s");
        foreach (string n in notes) TestContext.WriteLine("  " + n);
        List<string> all = new List<string>(failures);
        all.AddRange(errors);
        if (all.Count > 0) Assert.Fail(all.Count + " problem(s):\n" + string.Join("\n----\n", all));
    }

    [UnityTest, Timeout(300000)] public IEnumerator S20_BossDamageModel() { return Run("BossDamageModel"); }
    [UnityTest, Timeout(300000)] public IEnumerator S25_WeakPointRules() { return Run("WeakPointRules"); }
    [UnityTest, Timeout(300000)] public IEnumerator S40_InklingRules() { return Run("InklingRules"); }
    [UnityTest, Timeout(300000)] public IEnumerator S40_EraserKingDash() { return Run("EraserKingDash"); }
    [UnityTest, Timeout(300000)] public IEnumerator S23_TeacherStrikes() { return Run("TeacherStrikes"); }
    [UnityTest, Timeout(300000)] public IEnumerator S28_AllyRules() { return Run("AllyRules"); }
    [UnityTest, Timeout(300000)] public IEnumerator S38_ShootersDontHitThemselves() { return Run("ShootersDontHitThemselves"); }
    [UnityTest, Timeout(300000)] public IEnumerator S24_DropInRules() { return Run("DropInRules"); }
    [UnityTest, Timeout(300000)] public IEnumerator S21_CoinsSettleOnce() { return Run("CoinsSettleOnce"); }
    [UnityTest, Timeout(300000)] public IEnumerator S21_FallbackCards() { return Run("FallbackCards"); }
    [UnityTest, Timeout(300000)] public IEnumerator S32_CodexCounts() { return Run("CodexCounts"); }
    [UnityTest, Timeout(300000)] public IEnumerator T29_RedPenSwitch() { return Run("RedPenSwitch"); }
    [UnityTest, Timeout(300000)] public IEnumerator T29_RedPenFight() { return Run("RedPenFight"); }
    [UnityTest, Timeout(300000)] public IEnumerator T30_Page4EnemySwitch() { return Run("Page4EnemySwitch"); }
    [UnityTest, Timeout(300000)] public IEnumerator T30_Page4EnemyFight() { return Run("Page4EnemyFight"); }
    [UnityTest, Timeout(300000)] public IEnumerator P37_Page4Defaults() { return Run("Page4Defaults"); }
    [UnityTest, Timeout(300000)] public IEnumerator P48_AllyCoins() { return Run("AllyCoins"); }
    [UnityTest, Timeout(300000)] public IEnumerator P54_AllyCapReplace() { return Run("AllyCapReplace"); }
    [UnityTest, Timeout(300000)] public IEnumerator S44_SelfHitStun() { return Run("SelfHitStun"); }
    [UnityTest, Timeout(300000)] public IEnumerator S45_LoadoutPenOnly() { return Run("LoadoutPenOnly"); }
    [UnityTest, Timeout(300000)] public IEnumerator S46_SpicyStrip() { return Run("SpicyStrip"); }
    [UnityTest, Timeout(300000)] public IEnumerator S47_SpawnMargin() { return Run("SpawnMargin"); }
    [UnityTest, Timeout(300000)] public IEnumerator S48_BossMoveVariety() { return Run("BossMoveVariety"); }
}
