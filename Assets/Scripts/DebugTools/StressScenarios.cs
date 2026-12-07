#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>
/// 性能压力测试（T28）：同屏 300+ 子弹、30+ 敌人，飞船（DebugSteer 假鼠标）不停画线 / 画圈 / 挡子弹反弹，
/// 定时策反 4 个敌人（倒戈到期墨水爆开连锁），老师定时扔板擦，模组全拿，打击反馈和音效保持默认（全开）。
///
/// 分三段：热身 5 秒（不统计）→ 测量 measureSeconds 秒（只记帧时间和 GC，不开额外的 Profiler 记录器）
/// → 热点 profileSeconds 秒（对所有脚本 Update / 引擎主要阶段开 ProfilerRecorder，按每帧平均耗时排序）。
/// 结果写进 LastReport（Markdown），由 Tests/PlayMode/PerfStressTests 输出到仓库外的文件。
/// 场景脚本自己每帧不分配内存（复用列表、不用 lambda / 字符串拼接），免得算进游戏的 GC。
/// </summary>
public static class StressScenarios
{
    public static string LastReport;

    const int TargetBullets = 320;
    const int TargetEnemies = 32;

    static readonly List<BasicEnemy> enemyBuf = new List<BasicEnemy>(128);
    static readonly List<BasicBullet> bulletBuf = new List<BasicBullet>(1024);
    static readonly List<GameObject> bulletPrefabs = new List<GameObject>();
    static readonly List<GameObject> enemyPrefabs = new List<GameObject>();

    static int loops, reflects, bursts, kills, levelUps;
    static void CountLoop(List<Vector2> p, List<BasicEnemy> e) { loops++; }
    static void CountReflect(BasicBullet b, bool byInk) { reflects++; }
    static void CountBurst(BasicEnemy e, Vector2 p, int n) { bursts++; }
    static void CountKill(Vector3 p, GameObject g) { kills++; }
    static void CountLevel(int l) { levelUps++; }

    /// <summary>默认的压力测试：测量 60 秒 + 热点 20 秒。</summary>
    public static IEnumerator Stress60() { return Stress(60f, 20f); }
    /// <summary>找大块分配用（T31）：不热身、不测量，热点段 120 秒。</summary>
    public static IEnumerator AllocHunt() { return Stress(0f, 120f); }

    /// <summary>热点段开始（true）/ 结束（false）时调用；测试在编辑器里用它开关 Profiler 并逐帧读取逐脚本耗时。</summary>
    public static Action<bool> ProfilePhase;
    /// <summary>热点段每帧调用。</summary>
    public static Action ProfileFrame;
    /// <summary>测试填写的逐脚本热点（Markdown），附在报告末尾。</summary>
    public static string ExtraReport;

    public static IEnumerator Stress(float measureSeconds, float profileSeconds)
    {
        LastReport = null;
        SmokeScenarios.ResetFlags();
        SmokeScenarios.speedUp = false; // 按正常速度跑，帧时间才有意义
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        RunManager rm = RunManager.Instance;
        InkSystem ink = InkSystem.Instance;
        if (gc == null || rm == null || ink == null) { SmokeScenarios.Fail("Stress: missing GameController / RunManager / InkSystem"); yield break; }

        UnityEngine.Random.InitState(28);
        gc.SpawningEnabled = false; // 敌人数量由脚本补，保持 30+
        int modCount = 0;
        // 普通 + 超级模组全拿；笔 / 文具 / 机身不换（保持默认铅笔，换成修正带等会改变墨线对子弹的作用）
        List<RunMod> mods = new List<RunMod>(RunModLibrary.All);
        mods.AddRange(RunSuperMods.All);
        foreach (RunMod m in mods)
        {
            if (m == null) continue;
            rm.DebugApplyMod(m);
            modCount++;
        }
        ink.SetInkStats(60f, 30f, true); // 墨水给足，保证一直在画

        bulletPrefabs.Clear();
        enemyPrefabs.Clear();
        foreach (GameObject p in gc.enemyList)
        {
            if (p == null || System.Array.IndexOf(Page4Enemies.Names, p.name) >= 0) continue; // 第 4 页新敌人默认关闭，不算进来（和 T28 的结果可比）
            enemyPrefabs.Add(p);
            BasicShooter s = p.GetComponent<BasicShooter>();
            if (s != null && s.bullet != null && !bulletPrefabs.Contains(s.bullet)) bulletPrefabs.Add(s.bullet);
        }
        if (bulletPrefabs.Count == 0 || enemyPrefabs.Count == 0) { SmokeScenarios.Fail("Stress: no bullet / enemy prefabs"); yield break; }

        loops = reflects = bursts = kills = levelUps = 0;
        CombatEvents.OnLoopClosed += CountLoop;
        CombatEvents.OnBulletReflected += CountReflect;
        CombatEvents.OnAllyBurst += CountBurst;
        CombatEvents.OnEnemyKilled += CountKill;
        CombatEvents.OnLevelUp += CountLevel;
        DebugSteer.Active = true;

        Pen pen = new Pen();
        Feeder feed = new Feeder();
        try
        {
            // ---------- 热身 ----------
            float t = 0f;
            while (t < 5f && measureSeconds > 0f)
            {
                Step(pen, feed, gc);
                yield return null;
                t += Time.unscaledDeltaTime;
            }

            // ---------- 测量 ----------
            int cap = 200000;
            List<float> frameMs = new List<float>(cap);
            List<float> cpuMs = new List<float>(cap);
            List<long> gcBytes = new List<long>(cap);
            List<float> slowFrameT = new List<float>(cap);
            int pausedFrames = 0, bulletsMin = int.MaxValue, enemiesMin = int.MaxValue;
            long bulletsSum = 0, enemiesSum = 0;
            int bulletsMax = 0, enemiesMax = 0;
            ProfilerRecorder gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            ProfilerRecorder mainRec = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            int gc0 = GC.CollectionCount(0);
            long monoStart = Profiler.GetMonoUsedSizeLong();
            long heapStart = Profiler.GetMonoHeapSizeLong();
            int loops0 = loops, reflects0 = reflects, bursts0 = bursts, kills0 = kills, levels0 = levelUps;
            float start = Time.realtimeSinceStartup;
            yield return null; // 让记录器先有一帧数据
            while (Time.realtimeSinceStartup - start < measureSeconds)
            {
                Step(pen, feed, gc);
                bool paused = Time.timeScale <= 0f || rm.IsChoosing || gc.IsPaused;
                if (paused) pausedFrames++;
                else
                {
                    frameMs.Add(Time.unscaledDeltaTime * 1000f);
                    cpuMs.Add(mainRec.Valid ? mainRec.LastValue / 1e6f : 0f);
                    gcBytes.Add(gcRec.Valid ? gcRec.LastValue : 0);
                    slowFrameT.Add(Time.realtimeSinceStartup - start);
                    int b = feed.bullets, e = feed.enemies;
                    bulletsSum += b; enemiesSum += e;
                    if (b < bulletsMin) bulletsMin = b;
                    if (e < enemiesMin) enemiesMin = e;
                    if (b > bulletsMax) bulletsMax = b;
                    if (e > enemiesMax) enemiesMax = e;
                }
                yield return null;
            }
            float measured = Time.realtimeSinceStartup - start;
            int gcCount = GC.CollectionCount(0) - gc0;
            long monoEnd = Profiler.GetMonoUsedSizeLong();
            long heapEnd = Profiler.GetMonoHeapSizeLong();
            gcRec.Dispose();
            mainRec.Dispose();

            // ---------- 热点 ----------
            List<ProfilerRecorderHandle> handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            List<ProfilerRecorder> recs = new List<ProfilerRecorder>();
            List<string> recNames = new List<string>();
            foreach (ProfilerRecorderHandle h in handles)
            {
                ProfilerRecorderDescription d = ProfilerRecorderHandle.GetDescription(h);
                if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                if (!WantMarker(d.Name)) continue;
                recs.Add(new ProfilerRecorder(h, 1));
                recNames.Add(d.Name);
            }
            for (int i = 0; i < recs.Count; i++) recs[i].Start();
            ExtraReport = null;
            if (ProfilePhase != null) ProfilePhase(true);
            double[] sums = new double[recs.Count];
            int profFrames = 0;
            start = Time.realtimeSinceStartup;
            yield return null;
            while (Time.realtimeSinceStartup - start < profileSeconds)
            {
                Step(pen, feed, gc);
                if (Time.timeScale > 0f && !rm.IsChoosing)
                {
                    profFrames++;
                    for (int i = 0; i < recs.Count; i++) sums[i] += recs[i].LastValue;
                }
                if (ProfileFrame != null) ProfileFrame();
                yield return null;
            }
            for (int i = 0; i < recs.Count; i++) recs[i].Dispose();
            if (ProfilePhase != null) ProfilePhase(false);

            // ---------- 报告 ----------
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# 性能压力测试报告（T28）");
            sb.AppendLine();
            sb.AppendLine("- 时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "；Unity " + Application.unityVersion + "；" + (Application.isEditor ? "编辑器 PlayMode" : "Player") + (Application.isBatchMode ? "（batchmode）" : ""));
            sb.AppendLine("- 设备：" + SystemInfo.processorType + " ×" + SystemInfo.processorCount + "，" + SystemInfo.graphicsDeviceName + "，" + Screen.width + "×" + Screen.height);
            sb.AppendLine("- 设置：模组全拿（" + modCount + " 个），墨水上限 60 / 回复 30，刷怪关掉由脚本补到 " + TargetEnemies + " 个，子弹补到 " + TargetBullets + " 颗；每 2.5 秒策反 4 个（2 秒后墨水爆开），每 12 秒老师扔板擦；飞船轮流画圈（绕敌人）、横扫挡子弹、折线");
            sb.AppendLine();
            sb.AppendLine("## 测量段（" + measured.ToString("0.0") + " 秒真实时间）");
            sb.AppendLine();
            sb.AppendLine("| 指标 | 数值 |");
            sb.AppendLine("|---|---|");
            sb.AppendLine("| 统计帧数（不含暂停 / 选卡） | " + frameMs.Count + "（另有暂停帧 " + pausedFrames + "） |");
            sb.AppendLine("| 帧时间 平均 / 中位 / P95 / P99 / 最差 | " + Stats(frameMs) + " |");
            sb.AppendLine("| 主线程 CPU 平均 / 中位 / P95 / P99 / 最差 | " + Stats(cpuMs) + " |");
            sb.AppendLine("| 每帧 GC 分配 平均 / 最大 | " + AvgMax(gcBytes) + " |");
            sb.AppendLine("| 有分配的帧占比 | " + NonZero(gcBytes) + " |");
            sb.AppendLine("| GC 次数 | " + gcCount + " |");
            sb.AppendLine("| Mono 已用 开始 → 结束 | " + Kb(monoStart) + " → " + Kb(monoEnd) + "（堆 " + Kb(heapStart) + " → " + Kb(heapEnd) + "） |");
            sb.AppendLine("| 子弹数 平均 / 最少 / 最多 | " + (frameMs.Count > 0 ? (bulletsSum / frameMs.Count).ToString() : "-") + " / " + bulletsMin + " / " + bulletsMax + " |");
            sb.AppendLine("| 敌人数 平均 / 最少 / 最多 | " + (frameMs.Count > 0 ? (enemiesSum / frameMs.Count).ToString() : "-") + " / " + enemiesMin + " / " + enemiesMax + " |");
            sb.AppendLine("| 画圈 / 反弹 / 倒戈爆开 / 击杀 / 升级 | " + (loops - loops0) + " / " + (reflects - reflects0) + " / " + (bursts - bursts0) + " / " + (kills - kills0) + " / " + (levelUps - levels0) + " |");
            sb.AppendLine();
            sb.AppendLine("最慢的 5 帧（测量开始后的秒数：帧时间 ms，GC 分配）：");
            AppendWorst(sb, frameMs, gcBytes, slowFrameT, 5);
            sb.AppendLine();
            sb.AppendLine("## 热点（" + profFrames + " 帧，每帧平均耗时，含子调用）");
            sb.AppendLine();
            AppendTop(sb, recNames, sums, profFrames, true, 25);
            sb.AppendLine();
            sb.AppendLine("## 引擎阶段");
            sb.AppendLine();
            AppendTop(sb, recNames, sums, profFrames, false, 20);
            if (!string.IsNullOrEmpty(ExtraReport)) { sb.AppendLine(); sb.Append(ExtraReport); }
            LastReport = sb.ToString();

            if (measureSeconds <= 0f) yield break; // 只找分配，不看压力够不够
            if (bulletsMax < 300) SmokeScenarios.Fail("Stress: bullets never reached 300 (max " + bulletsMax + ")");
            if (enemiesMax < 30) SmokeScenarios.Fail("Stress: enemies never reached 30 (max " + enemiesMax + ")");
            if (loops - loops0 == 0) SmokeScenarios.Fail("Stress: no loop closed");
            if (reflects - reflects0 == 0) SmokeScenarios.Fail("Stress: no bullet reflected");
            if (bursts - bursts0 == 0) SmokeScenarios.Fail("Stress: no ally burst");
        }
        finally
        {
            DebugSteer.Active = false;
            DebugSteer.PenHeld = false;
            CombatEvents.OnLoopClosed -= CountLoop;
            CombatEvents.OnBulletReflected -= CountReflect;
            CombatEvents.OnAllyBurst -= CountBurst;
            CombatEvents.OnEnemyKilled -= CountKill;
            CombatEvents.OnLevelUp -= CountLevel;
        }
    }

    static readonly string[] enginePrefixes =
    {
        "PlayerLoop", "Update.", "FixedUpdate.", "PreLateUpdate.", "PostLateUpdate.", "PreUpdate.", "EarlyUpdate.",
        "Physics2D.", "GC.", "Camera.Render", "Canvas.", "Gfx.", "Render", "Animator", "Audio"
    };

    static bool IsScript(string n) { return n.EndsWith("[Invoke]", StringComparison.Ordinal) || n.EndsWith("[Coroutine: InvokeMoveNext]", StringComparison.Ordinal); }

    static bool WantMarker(string n)
    {
        if (string.IsNullOrEmpty(n)) return false;
        if (n.IndexOf("[Invoke]", StringComparison.Ordinal) >= 0 || n.IndexOf("[Coroutine", StringComparison.Ordinal) >= 0) return true;
        foreach (string p in enginePrefixes) if (n.StartsWith(p, StringComparison.Ordinal)) return true;
        return false;
    }

    // ===== 每帧的自动操作 =====

    class Pen
    {
        public int mode = -1;
        public float t, len;
        public Vector2 a, b;
        public float phase;
    }

    class Feeder
    {
        public int bullets, enemies;
        public float nextFlip = 1f, nextStrike = 4f, clock;
        public int strikes = 1;
    }

    static readonly ProfilerMarker stepMarker = new ProfilerMarker("StressScenarios.Step [Invoke]");

    static void Step(Pen pen, Feeder f, GameController gc)
    {
        using (stepMarker.Auto()) StepInner(pen, f, gc);
    }

    static void StepInner(Pen pen, Feeder f, GameController gc)
    {
        SmokeScenarios.Tick(); // 无敌、自动选卡
        RunManager rm = RunManager.Instance;
        if (rm != null && rm.Stats != null) rm.Stats.pen = PenType.Pencil; // 自动选卡可能选到别的笔（钢笔不反弹），固定用铅笔
        float dt = Time.deltaTime;
        f.clock += dt;

        Camera cam = Camera.main;
        Vector2 c = cam != null ? (Vector2)cam.transform.position : Vector2.zero;
        float h = cam != null ? cam.orthographicSize - 0.6f : 4.4f;
        float w = cam != null ? cam.orthographicSize * cam.aspect - 0.6f : 8f;
        Rect area = EnemyDropIn.PlayArea();

        // 敌人：补到 TargetEnemies 个（每帧最多 2 个）
        TargetService.CopyEnemies(enemyBuf);
        int alive = 0;
        for (int i = 0; i < enemyBuf.Count; i++) if (enemyBuf[i] != null && !enemyBuf[i].IsDead) alive++;
        for (int k = 0; k < 2 && alive < TargetEnemies; k++, alive++)
        {
            GameObject p = enemyPrefabs[UnityEngine.Random.Range(0, enemyPrefabs.Count)];
            Vector2 at = new Vector2(UnityEngine.Random.Range(area.xMin, area.xMax), UnityEngine.Random.Range(Mathf.Lerp(area.yMin, area.yMax, 0.3f), area.yMax));
            SmokeScenarios.SpawnNoDrop(p, at);
        }
        f.enemies = alive;

        // 子弹：补到 TargetBullets 颗（每帧最多 24 颗），从屏幕上沿射向下半屏
        BasicBullet.CopyActive(bulletBuf);
        int live = bulletBuf.Count;
        for (int k = 0; k < 24 && live < TargetBullets; k++, live++)
        {
            GameObject prefab = bulletPrefabs[UnityEngine.Random.Range(0, bulletPrefabs.Count)];
            Vector2 from = new Vector2(UnityEngine.Random.Range(c.x - w, c.x + w), c.y + h + 0.3f);
            Vector2 to = new Vector2(UnityEngine.Random.Range(c.x - w, c.x + w), UnityEngine.Random.Range(c.y - h, c.y));
            GameObject go = ObjectPool.Spawn(prefab, from, Quaternion.identity);
            if (go == null) continue;
            BasicBullet bb = go.GetComponent<BasicBullet>();
            if (bb == null) continue;
            bb.SetAlly(false, false);
            bb.Shooter = null;
            bb.LaunchStraight(to - from, 1f);
        }
        f.bullets = live;

        // 倒戈：每 2.5 秒策反 4 个，2 秒后墨水爆开
        if (f.clock >= f.nextFlip)
        {
            f.nextFlip += 2.5f;
            int flipped = 0;
            for (int i = 0; i < enemyBuf.Count && flipped < 4; i++)
            {
                BasicEnemy e = enemyBuf[i];
                if (e == null || e.IsDead || e.IsAlly || e.IsDropping) continue;
                if (EnemyFaction.Flip(e, 2f) != null) flipped++;
            }
        }

        // 老师：每 12 秒扔 1~5 个板擦
        if (f.clock >= f.nextStrike && TeacherPatrol.Instance != null)
        {
            f.nextStrike += 12f;
            TeacherPatrol.Instance.DebugCatchStrikes(f.strikes);
            f.strikes = f.strikes % 5 + 1;
        }

        // 飞船 / 笔：画圈（绕一个敌人）→ 横扫（挡子弹）→ 折线，轮流
        pen.t += dt;
        if (pen.mode < 0 || pen.t >= pen.len)
        {
            pen.mode = (pen.mode + 1) % 3;
            pen.t = 0f;
            if (pen.mode == 0)
            {
                Vector2 target = new Vector2(c.x, c.y + h * 0.4f);
                for (int i = 0; i < enemyBuf.Count; i++)
                {
                    BasicEnemy e = enemyBuf[(i + Time.frameCount) % enemyBuf.Count];
                    if (e != null && !e.IsDead && !e.IsDropping) { target = e.transform.position; break; }
                }
                pen.a = new Vector2(Mathf.Clamp(target.x, c.x - w + 1.8f, c.x + w - 1.8f), Mathf.Clamp(target.y, c.y - h + 1.8f, c.y + h - 1.8f));
                pen.phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                pen.len = 1.2f;
            }
            else if (pen.mode == 1)
            {
                float y = c.y - h * UnityEngine.Random.Range(0.1f, 0.5f);
                pen.a = new Vector2(c.x - w, y);
                pen.b = new Vector2(c.x + w, y + UnityEngine.Random.Range(-1f, 1f));
                pen.len = 1.1f;
            }
            else
            {
                pen.a = new Vector2(c.x - w * 0.7f, c.y - h * 0.6f);
                pen.b = new Vector2(c.x + w * 0.7f, c.y + h * 0.1f);
                pen.len = 1.3f;
            }
        }
        DebugSteer.PenHeld = pen.t > 0.05f; // 每段开头松开一下，分成单独的笔画
        Vector2 pos;
        if (pen.mode == 0)
        {
            float ang = pen.phase + pen.t / 0.9f * Mathf.PI * 2f;
            pos = pen.a + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 1.8f;
        }
        else if (pen.mode == 1)
        {
            pos = Vector2.Lerp(pen.a, pen.b, pen.t / pen.len) + new Vector2(0f, Mathf.Sin(pen.t * 9f) * 0.4f);
        }
        else
        {
            float k = pen.t / pen.len;
            float zig = Mathf.PingPong(k * 6f, 1f) * 2f - 1f;
            pos = Vector2.Lerp(pen.a, pen.b, k) + new Vector2(zig * 0.6f, -zig * 0.6f);
        }
        DebugSteer.Target = pos;
    }

    // ===== 统计 =====

    static string Stats(List<float> v)
    {
        if (v.Count == 0) return "-";
        List<float> s = new List<float>(v);
        s.Sort();
        double sum = 0;
        for (int i = 0; i < s.Count; i++) sum += s[i];
        return (sum / s.Count).ToString("0.00") + " / " + Pct(s, 0.5f) + " / " + Pct(s, 0.95f) + " / " + Pct(s, 0.99f) + " / " + s[s.Count - 1].ToString("0.00") + " ms";
    }

    static string Pct(List<float> sorted, float p)
    {
        int i = Mathf.Clamp(Mathf.CeilToInt(p * sorted.Count) - 1, 0, sorted.Count - 1);
        return sorted[i].ToString("0.00");
    }

    static string AvgMax(List<long> v)
    {
        if (v.Count == 0) return "-";
        double sum = 0; long max = 0;
        for (int i = 0; i < v.Count; i++) { sum += v[i]; if (v[i] > max) max = v[i]; }
        return Bytes(sum / v.Count) + " / " + Bytes(max);
    }

    static string NonZero(List<long> v)
    {
        if (v.Count == 0) return "-";
        int n = 0;
        for (int i = 0; i < v.Count; i++) if (v[i] > 0) n++;
        return (100f * n / v.Count).ToString("0") + "%";
    }

    static string Bytes(double b) { return b >= 1024 ? (b / 1024).ToString("0.0") + " KB" : b.ToString("0") + " B"; }
    static string Kb(long b) { return (b / 1024f / 1024f).ToString("0.0") + " MB"; }

    static void AppendWorst(StringBuilder sb, List<float> ms, List<long> gcb, List<float> at, int n)
    {
        List<int> idx = new List<int>();
        for (int i = 0; i < ms.Count; i++) idx.Add(i);
        idx.Sort((x, y) => ms[y].CompareTo(ms[x]));
        for (int k = 0; k < n && k < idx.Count; k++)
        {
            int i = idx[k];
            sb.AppendLine("- " + at[i].ToString("0.0") + " s：" + ms[i].ToString("0.0") + " ms，" + Bytes(gcb[i]));
        }
    }

    static void AppendTop(StringBuilder sb, List<string> names, double[] sums, int frames, bool scripts, int n)
    {
        if (frames <= 0) { sb.AppendLine("（没有数据）"); return; }
        List<int> idx = new List<int>();
        for (int i = 0; i < names.Count; i++) if (IsScript(names[i]) == scripts && sums[i] > 0) idx.Add(i);
        idx.Sort((x, y) => sums[y].CompareTo(sums[x]));
        sb.AppendLine("| 标记 | 每帧 ms |");
        sb.AppendLine("|---|---|");
        for (int k = 0; k < n && k < idx.Count; k++)
        {
            int i = idx[k];
            sb.AppendLine("| " + names[i].Replace("|", "/") + " | " + (sums[i] / frames / 1e6).ToString("0.000") + " |");
        }
        if (idx.Count == 0) sb.AppendLine("| （没有记录到，可能是这个环境不支持标记记录器） | - |");
    }
}
#endif
