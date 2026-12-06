using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// PlayMode 冒烟测试（T23）。测试程序集引用不到 Assembly-CSharp，所以通过反射调用游戏程序集里的 SmokeScenarios：
/// 每个测试跑一个场景脚本，期间收集所有 Error / Exception / Assert 日志，场景结束后有任何报错或 SmokeScenarios.Failures 就失败。
/// 存档等数据写到临时目录（SmokeScenarios.IsolateData），不碰真实存档。
/// </summary>
public class SmokePlayModeTests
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

    IEnumerator Run(string name)
    {
        float start = Time.realtimeSinceStartup;
        IEnumerator e = (IEnumerator)Scenarios.GetMethod(name).Invoke(null, null);
        yield return e;
        var failures = (List<string>)Scenarios.GetField("Failures").GetValue(null);
        var notes = (List<string>)Scenarios.GetField("Notes").GetValue(null);
        TestContext.WriteLine(name + " took " + (Time.realtimeSinceStartup - start).ToString("0.0") + " s");
        foreach (string n in notes) TestContext.WriteLine("  " + n);
        List<string> all = new List<string>(failures);
        all.AddRange(errors);
        if (all.Count > 0) Assert.Fail(all.Count + " problem(s):\n" + string.Join("\n----\n", all));
    }

    [UnityTest, Timeout(300000)] public IEnumerator MenuFlow() { return Run("MenuFlow"); }
    [UnityTest, Timeout(300000)] public IEnumerator Battle60() { return Run("Battle60"); }
    [UnityTest, Timeout(300000)] public IEnumerator AllyAll() { return Run("AllyAll"); }
    [UnityTest, Timeout(600000)] public IEnumerator Bosses() { return Run("Bosses"); }
    [UnityTest, Timeout(300000)] public IEnumerator TimeScaleInterleave() { return Run("TimeScaleInterleave"); }
}
