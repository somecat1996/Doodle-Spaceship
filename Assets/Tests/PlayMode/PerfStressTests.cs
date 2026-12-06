using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine.Profiling;
#endif

/// <summary>
/// 性能压力测试（T28）：场景脚本在游戏程序集的 StressScenarios（反射调用）。约 90 秒，不进 Run All（Explicit），
/// 需要时在 Test Runner 里单独选中运行，或命令行 -testFilter PerfStressTests。
/// 报告写到 系统临时目录/DoodleSmoke/perf-report.md（仓库外），同时打印到测试输出。
/// 不设帧时间门槛（编辑器里的数字只做相对比较），只检查过程中没有报错、压力确实到位（300+ 子弹、30+ 敌人、画圈 / 反弹 / 爆开都发生了）。
/// </summary>
public class PerfStressTests
{
    static Type Smoke { get { return Type.GetType("SmokeScenarios, Assembly-CSharp"); } }
    static Type Stress { get { return Type.GetType("StressScenarios, Assembly-CSharp"); } }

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
        LogAssert.ignoreFailingMessages = true;
        Application.logMessageReceived += OnLog;
        Assert.IsNotNull(Smoke, "SmokeScenarios not found");
        Assert.IsNotNull(Stress, "StressScenarios not found");
        Smoke.GetMethod("IsolateData").Invoke(null, new object[] { Path.Combine(Path.GetTempPath(), "DoodleSmoke", TestContext.CurrentContext.Test.Name) });
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (Stress != null)
        {
            Stress.GetField("ProfilePhase").SetValue(null, null);
            Stress.GetField("ProfileFrame").SetValue(null, null);
        }
#if UNITY_EDITOR
        Profiler.enabled = false;
        ProfilerDriver.enabled = false;
#endif
        Application.logMessageReceived -= OnLog;
        Smoke.GetMethod("EndIsolation").Invoke(null, null);
        yield return null;
    }

    [UnityTest, Explicit, Category("Perf"), Timeout(600000)]
    public IEnumerator Stress60()
    {
#if UNITY_EDITOR
        Stress.GetField("ProfilePhase").SetValue(null, (Action<bool>)OnProfilePhase);
        Stress.GetField("ProfileFrame").SetValue(null, (Action)OnProfileFrame);
#endif
        IEnumerator e = (IEnumerator)Stress.GetMethod("Stress60").Invoke(null, null);
        yield return e;
        string report = (string)Stress.GetField("LastReport").GetValue(null);
        if (!string.IsNullOrEmpty(report))
        {
            string path = Path.Combine(Path.GetTempPath(), "DoodleSmoke", "perf-report.md");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, report);
            TestContext.WriteLine("Report: " + path);
            TestContext.WriteLine(report);
        }
        foreach (string n in (List<string>)Smoke.GetField("Notes").GetValue(null)) TestContext.WriteLine("  " + n);
        var failures = (List<string>)Smoke.GetField("Failures").GetValue(null);
        List<string> all = new List<string>(failures);
        all.AddRange(errors);
        if (all.Count > 0) Assert.Fail(all.Count + " problem(s):\n" + string.Join("\n----\n", all));
    }

#if UNITY_EDITOR
    // ===== 逐脚本热点：编辑器 Profiler 的原始帧数据（只在热点段打开） =====

    class Agg { public double incl; public double self; public long gc; public int calls; }
    readonly Dictionary<string, Agg> agg = new Dictionary<string, Agg>();
    int nextFrame = -1, framesRead;

    Agg Get(string name)
    {
        Agg a;
        if (!agg.TryGetValue(name, out a)) { a = new Agg(); agg[name] = a; }
        return a;
    }

    static bool IsScript(string n) { return n.Contains("[Invoke]") || n.Contains("[Coroutine"); }

    void OnProfilePhase(bool on)
    {
        if (on)
        {
            agg.Clear();
            framesRead = 0;
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.enabled = true;
            Profiler.enabled = true;
            nextFrame = -1;
        }
        else
        {
            ReadFrames();
            Profiler.enabled = false;
            ProfilerDriver.enabled = false;
            Stress.GetField("ExtraReport").SetValue(null, BuildReport());
        }
    }

    int profileTick;

    // 每 200 帧读一次（Profiler 默认保留最近 300 帧）；读数据本身很慢，只算在测试协程里，下面的表格把它排除了
    void OnProfileFrame() { if (++profileTick % 200 == 0) ReadFrames(); }

    void ReadFrames()
    {
        int last = ProfilerDriver.lastFrameIndex;
        if (last < 0) return;
        if (nextFrame < 0) nextFrame = Mathf.Max(ProfilerDriver.firstFrameIndex, 0) + 2; // 跳过刚打开时的不完整帧
        if (nextFrame < ProfilerDriver.firstFrameIndex) nextFrame = ProfilerDriver.firstFrameIndex;
        for (; nextFrame < last; nextFrame++) ReadFrame(nextFrame);
    }

    readonly List<int> stackIdx = new List<int>();
    readonly List<int> stackLeft = new List<int>();
    readonly List<double> stackChild = new List<double>();
    readonly List<string> stackName = new List<string>();

    void ReadFrame(int frame)
    {
        using (RawFrameDataView v = ProfilerDriver.GetRawFrameDataView(frame, 0))
        {
            if (v == null || !v.valid) return;
            framesRead++;
            int gcId = v.GetMarkerId("GC.Alloc");
            stackIdx.Clear(); stackLeft.Clear(); stackChild.Clear(); stackName.Clear();
            int n = v.sampleCount;
            for (int i = 0; i < n; i++)
            {
                // 弹出已经处理完子节点的祖先
                while (stackLeft.Count > 0 && stackLeft[stackLeft.Count - 1] == 0) Pop(v);
                if (stackLeft.Count > 0) stackLeft[stackLeft.Count - 1]--;

                int marker = v.GetSampleMarkerId(i);
                double ms = v.GetSampleTimeMs(i);
                if (stackChild.Count > 0) stackChild[stackChild.Count - 1] += ms;
                if (marker == gcId)
                {
                    long bytes = v.GetSampleMetadataCount(i) > 0 ? v.GetSampleMetadataAsLong(i, 0) : 0;
                    // 归到最近的脚本入口；没有就归到直接父节点
                    string owner = null;
                    for (int k = stackName.Count - 1; k >= 0; k--) if (IsScript(stackName[k])) { owner = stackName[k]; break; }
                    if (owner == null) owner = stackName.Count > 0 ? stackName[stackName.Count - 1] : "(root)";
                    Get(owner).gc += bytes;
                }
                string name = v.GetSampleName(i);
                stackIdx.Add(i);
                stackLeft.Add(v.GetSampleChildrenCount(i));
                stackChild.Add(0);
                stackName.Add(name);
            }
            while (stackLeft.Count > 0) Pop(v);
        }
    }

    void Pop(RawFrameDataView v)
    {
        int top = stackIdx.Count - 1;
        int i = stackIdx[top];
        string name = stackName[top];
        double ms = v.GetSampleTimeMs(i);
        Agg a = Get(name);
        // 同名嵌套（递归）时内含时间会重复计，脚本入口不会嵌套，可以接受
        a.incl += ms;
        a.self += ms - stackChild[top];
        a.calls++;
        stackIdx.RemoveAt(top); stackLeft.RemoveAt(top); stackChild.RemoveAt(top); stackName.RemoveAt(top);
    }

    string BuildReport()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("## 逐脚本热点（编辑器 Profiler 原始帧数据，" + framesRead + " 帧，Profiler 开着所以绝对值偏大，只看排序；测试脚本自己读 Profiler 数据的耗时已排除）");
        sb.AppendLine();
        if (framesRead == 0) { sb.AppendLine("（没有读到 Profiler 帧数据）"); return sb.ToString(); }
        List<KeyValuePair<string, Agg>> list = new List<KeyValuePair<string, Agg>>(agg);

        sb.AppendLine("### 脚本入口，按每帧耗时（含子调用）");
        sb.AppendLine();
        sb.AppendLine("| 脚本 | 每帧 ms | 每帧调用 | 每帧 GC |");
        sb.AppendLine("|---|---|---|---|");
        list.Sort((x, y) => y.Value.incl.CompareTo(x.Value.incl));
        int shown = 0;
        foreach (var kv in list)
        {
            if (!IsScript(kv.Key) || kv.Key.Contains("TestRunner")) continue;
            sb.AppendLine("| " + kv.Key.Replace("|", "/") + " | " + (kv.Value.incl / framesRead).ToString("0.000") + " | " + ((float)kv.Value.calls / framesRead).ToString("0.0") + " | " + Bytes((double)kv.Value.gc / framesRead) + " |");
            if (++shown >= 30) break;
        }
        sb.AppendLine();
        sb.AppendLine("### 按每帧 GC 分配");
        sb.AppendLine();
        sb.AppendLine("| 归属（脚本入口或父节点） | 每帧 GC |");
        sb.AppendLine("|---|---|");
        list.Sort((x, y) => y.Value.gc.CompareTo(x.Value.gc));
        shown = 0;
        foreach (var kv in list)
        {
            if (kv.Value.gc <= 0) break;
            if (kv.Key.Contains("TestRunner")) continue;
            sb.AppendLine("| " + kv.Key.Replace("|", "/") + " | " + Bytes((double)kv.Value.gc / framesRead) + " |");
            if (++shown >= 20) break;
        }
        sb.AppendLine();
        sb.AppendLine("### 按自身耗时（不含子调用）");
        sb.AppendLine();
        sb.AppendLine("| 标记 | 每帧 ms |");
        sb.AppendLine("|---|---|");
        list.Sort((x, y) => y.Value.self.CompareTo(x.Value.self));
        shown = 0;
        foreach (var kv in list)
        {
            if (kv.Key == "PlayerLoop" || kv.Key.StartsWith("EditorLoop") || kv.Key.Contains("TestRunner") || kv.Key.StartsWith("Profiler.")) continue;
            sb.AppendLine("| " + kv.Key.Replace("|", "/") + " | " + (kv.Value.self / framesRead).ToString("0.000") + " |");
            if (++shown >= 25) break;
        }
        return sb.ToString();
    }

    static string Bytes(double b) { return b >= 1024 ? (b / 1024).ToString("0.0") + " KB" : b.ToString("0") + " B"; }
#endif
}
