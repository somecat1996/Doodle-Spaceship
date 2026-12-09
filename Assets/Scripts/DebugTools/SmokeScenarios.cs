#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 自动化冒烟测试的场景脚本（T23）。放在游戏程序集里（测试程序集引用不到 Assembly-CSharp），
/// 由 Assets/Tests 下的 NUnit 测试通过反射调用：每个 public static IEnumerator 是一个 PlayMode 场景，
/// 每个 public static string Check* 是一个 EditMode 检查（返回 null = 通过，否则是失败原因）。
/// 只在编辑器和 Development Build 里编译。所有存档 / 记录写到 DataPaths.RootOverride 指向的临时目录。
/// </summary>
public static class SmokeScenarios
{
    /// <summary>测试期间的游戏速度（只在正常游戏、timeScale = 1 时覆盖）。</summary>
    public static float Speed = 3f;
    /// <summary>失败原因（场景脚本发现不对时写这里，测试据此判失败）。</summary>
    public static readonly List<string> Failures = new List<string>();
    /// <summary>进度日志（测试结束时打印）。</summary>
    public static readonly List<string> Notes = new List<string>();

    internal static bool invincible = true;
    internal static bool autoPick = true;
    internal static bool speedUp = true;
    static int intermissionPicks;

    // ================= 公共准备 =================

    /// <summary>把存档等数据目录指到 dir（清空后重建），丢弃内存里的存档。</summary>
    public static void IsolateData(string dir)
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        DataPaths.RootOverride = dir;
        SaveSystem.Reload();
        Failures.Clear();
        Notes.Clear();
    }

    public static void EndIsolation()
    {
        Time.timeScale = 1f;
        DataPaths.RootOverride = null;
        SaveSystem.Reload();
    }

    internal static void Fail(string msg)
    {
        Failures.Add(msg);
        Debug.LogWarning("[Smoke] FAIL: " + msg);
    }

    internal static void Note(string msg)
    {
        Notes.Add(Time.realtimeSinceStartup.ToString("0.0") + "s " + msg);
        Debug.Log("[Smoke] " + msg);
    }

    internal static IEnumerator Load(string scene)
    {
        Time.timeScale = 1f;
        AsyncOperation op = SceneManager.LoadSceneAsync(scene);
        if (op == null) { Fail("Cannot load scene " + scene); yield break; }
        while (!op.isDone) yield return null;
        for (int i = 0; i < 5; i++) yield return null;
        Note("Loaded " + scene);
    }

    /// <summary>每帧的自动操作：无敌、自动选卡、课间自动选、加速。</summary>
    internal static void Tick()
    {
        if (invincible)
        {
            GameObject p = TargetService.Player;
            PlayerCollider pc = p != null ? p.GetComponentInChildren<PlayerCollider>() : null; // 受击碰撞体在子物体上
            if (pc == null) pc = UnityEngine.Object.FindAnyObjectByType<PlayerCollider>();
            if (pc != null) pc.SetInvensible(0.5f);
        }
        if (autoPick)
        {
            RunUI ui = UnityEngine.Object.FindAnyObjectByType<RunUI>();
            if (ui != null && ui.IsVisible && Time.frameCount % 10 == 0) ui.PickIndex(0);
            IntermissionUI iu = UnityEngine.Object.FindAnyObjectByType<IntermissionUI>();
            if (iu != null && iu.IsVisible && Time.frameCount % 10 == 0)
            {
                // 依次尝试第 0、1、2、3 张卡（买不起 / 不可选的卡点了没反应）；每 9 次返回上一层，换个节点
                intermissionPicks++;
                if (intermissionPicks % 9 == 0) iu.Back();
                else iu.PickIndex(intermissionPicks % 4);
            }
        }
        if (speedUp && Time.timeScale > 0.99f && Time.timeScale < Speed)
        {
            GameController gc = TargetService.GameController;
            if (gc != null && !gc.IsPaused && !gc.IsEnded) Time.timeScale = Speed;
        }
    }

    /// <summary>等 seconds 秒游戏时间，或 until 成立；超过 realTimeout 秒真实时间算失败（failOnTimeout）。</summary>
    internal static IEnumerator Wait(float seconds, Func<bool> until = null, float realTimeout = 60f, string what = null, bool failOnTimeout = true)
    {
        float t = 0f;
        float start = Time.realtimeSinceStartup;
        while (true)
        {
            Tick();
            if (until != null && until()) yield break;
            if (until == null && t >= seconds) yield break;
            if (Time.realtimeSinceStartup - start > realTimeout)
            {
                if (failOnTimeout) Fail("Timeout: " + (what ?? "wait"));
                yield break;
            }
            yield return null;
            t += Time.deltaTime;
        }
    }

    internal static IEnumerator WaitReal(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) { Tick(); yield return null; }
    }

    static readonly List<BasicEnemy> enemyBuf = new List<BasicEnemy>();

    internal static List<BasicEnemy> Enemies()
    {
        TargetService.CopyEnemies(enemyBuf);
        List<BasicEnemy> list = new List<BasicEnemy>();
        foreach (BasicEnemy e in enemyBuf) if (e != null && !e.IsDead) list.Add(e);
        return list;
    }

    internal static GameObject SpawnNoDrop(GameObject prefab, Vector2 at)
    {
        GameObject go = UnityEngine.Object.Instantiate(prefab, at, Quaternion.identity);
        Enemy e = go.GetComponent<Enemy>();
        if (e != null) e.SetPosition(at);
        return go;
    }

    internal static void ResetFlags()
    {
        invincible = true;
        autoPick = true;
        speedUp = true;
        intermissionPicks = 0;
    }

    // ================= PlayMode 场景 =================

    /// <summary>菜单：开关设置面板和图鉴、切语言（重载菜单）、点开始进入战斗场景。</summary>
    public static IEnumerator MenuFlow()
    {
        ResetFlags();
        yield return Load("Menu");
        if (UnityEngine.Object.FindAnyObjectByType<MenuController>() == null) Fail("No MenuController in Menu");

        SettingsPanel sp = SettingsPanel.Open(null);
        if (sp == null) Fail("SettingsPanel.Open returned null");
        yield return WaitReal(0.5f);
        if (SettingsPanel.Current != null) SettingsPanel.Current.Close();
        yield return null;

        Canvas anyCanvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        CodexPanel cp = CodexPanel.Open(anyCanvas != null ? anyCanvas.rootCanvas : null);
        if (cp == null) Fail("CodexPanel.Open returned null");
        yield return WaitReal(0.5f);
        if (CodexPanel.Current != null) UnityEngine.Object.Destroy(CodexPanel.Current.gameObject);
        yield return null;

        string before = Loc.Language;
        Loc.SetLanguage(Loc.English);
        yield return Load("Menu");
        SettingsPanel.Open(null);
        yield return WaitReal(0.3f);
        if (SettingsPanel.Current != null) SettingsPanel.Current.Close();
        Loc.SetLanguage(Loc.Chinese);
        yield return Load("Menu");
        if (Loc.Language != Loc.Chinese) Fail("Language did not switch back to Chinese (was " + before + ")");

        MenuController mc = UnityEngine.Object.FindAnyObjectByType<MenuController>();
        if (mc != null)
        {
            mc.StartGame();
            yield return Wait(0f, () => SceneManager.GetActiveScene().name == "Main", 15f, "Menu StartGame -> Main");
            yield return WaitReal(2f);
            if (TargetService.GameController == null) Fail("No GameController after StartGame");
        }
    }

    /// <summary>战斗 60 秒：正常刷怪（含降落）、老师巡视、板擦 1~5 个、自动选卡。</summary>
    public static IEnumerator Battle60()
    {
        ResetFlags();
        yield return Load("Main");
        GameController gc = TargetService.GameController;
        if (gc == null) { Fail("No GameController in Main"); yield break; }
        int strikes = 1;
        float nextStrike = 5f;
        float t = 0f;
        float start = Time.realtimeSinceStartup;
        bool looked = false;
        int maxEnemies = 0;
        while (t < 60f && Time.realtimeSinceStartup - start < 90f)
        {
            Tick();
            if (t >= nextStrike && TeacherPatrol.Instance != null)
            {
                TeacherPatrol.Instance.DebugCatchStrikes(strikes);
                Note("Teacher strikes x" + strikes);
                strikes = strikes % 5 + 1;
                nextStrike += 8f;
            }
            if (!looked && t > 20f && TeacherPatrol.Instance != null)
            {
                looked = true;
                TeacherPatrol.Instance.DebugLookNow();
            }
            maxEnemies = Mathf.Max(maxEnemies, TargetService.EnemyCount);
            yield return null;
            t += Time.deltaTime;
        }
        Note("Battle60: game time " + t.ToString("0") + "s, max enemies " + maxEnemies);
        if (gc == null || gc.IsEnded) Fail("Run ended during Battle60 (should be invincible)");
        if (maxEnemies == 0) Fail("No enemy spawned in 60 s");
    }

    /// <summary>倒戈：拿倒戈模组，生成每种敌人并让它们倒戈，等到全部墨水爆开。</summary>
    public static IEnumerator AllyAll()
    {
        ResetFlags();
        yield return Load("Main");
        GameController gc = TargetService.GameController;
        RunManager rm = RunManager.Instance;
        if (gc == null || rm == null) { Fail("No GameController / RunManager"); yield break; }
        gc.SpawningEnabled = false;
        rm.Stats.pen = PenType.SpicyStrip; // T35：倒戈由辣条触发（原来是 Graffiti Turn 模组），倒戈模组都要先拿辣条
        foreach (string id in new[] { RunModLibrary.LoopPractice, RunModLibrary.RedInk, RunModLibrary.Overtime, RunModLibrary.StudyGroup, RunModLibrary.LeakyPen })
        {
            RunMod m = rm.DebugFindMod(id);
            if (m == null) Fail("Mod not found: " + id);
            else rm.DebugApplyMod(m);
        }
        yield return WaitReal(0.5f);

        Rect area = EnemyDropIn.PlayArea();
        int n = 0;
        foreach (GameObject prefab in gc.enemyList)
        {
            if (prefab == null) continue;
            Vector2 p = new Vector2(Mathf.Lerp(area.xMin, area.xMax, (n % 6 + 0.5f) / 6f), Mathf.Lerp(area.yMin, area.yMax, 0.55f + 0.3f * (n / 6)));
            SpawnNoDrop(prefab, p);
            n++;
        }
        Note("Spawned " + n + " enemy types");
        yield return Wait(1f);
        int flipped = 0;
        foreach (BasicEnemy e in Enemies())
            if (!e.IsAlly && EnemyFaction.Flip(e, 4f) != null) flipped++;
        Note("Flipped " + flipped);
        if (flipped == 0) Fail("No enemy could be flipped");
        yield return Wait(8f);
        int allies = 0;
        foreach (BasicEnemy e in Enemies()) if (e.IsAlly) allies++;
        if (allies > 0) Fail(allies + " allies still alive 8 s after a 4 s flip");
        gc.SpawningEnabled = true;
    }

    /// <summary>
    /// Boss：依次跳到每一页的 Boss，弱点圈中 / 圈空 / 超时各一次，打部位（触手 / 炮台 / 冲刺），打死 → 翻页 → 课间 → 下一页；
    /// 最后一页打完本局结束。
    /// </summary>
    public static IEnumerator Bosses()
    {
        ResetFlags();
        yield return Load("Main");
        PageDirector pd = PageDirector.Instance;
        if (pd == null) { Fail("No PageDirector"); yield break; }
        int pages = pd.PageCount;
        for (int page = 0; page < pages; page++)
        {
            yield return Wait(0f, () => pd.Phase == PageDirector.PagePhase.Normal || pd.Phase == PageDirector.PagePhase.Clearing, 60f, "page " + (page + 1) + " normal phase");
            pd.JumpToPageBoss(page);
            yield return Wait(0f, () => pd.Phase == PageDirector.PagePhase.Boss && pd.CurrentBoss != null, 30f, "boss of page " + (page + 1));
            PageBoss boss = pd.CurrentBoss;
            if (boss == null) yield break;
            Note("Boss " + boss.DisplayName + " on page " + (page + 1));
            yield return Wait(3f); // 入场
            BossWeakPointCycle cycle = boss.GetComponent<BossWeakPointCycle>();

            // 弱点：圈中 / 圈空 / 超时
            for (int round = 0; round < 3 && cycle != null && boss != null && !boss.IsDead; round++)
            {
                yield return Wait(0f, () => boss == null || cycle.Current == BossWeakPointCycle.State.Present, 20f, "weak point present");
                if (boss == null || boss.IsDead) break;
                yield return Wait(1.2f);
                cycle.DebugExpose();
                yield return Wait(0f, () => boss == null || cycle.Current == BossWeakPointCycle.State.Away, 15f, "weak point away (round " + round + ")");
                if (boss == null || boss.IsDead) break;
                yield return Wait(0.5f);
                if (round == 0)
                {
                    BossWeakPoint wp = UnityEngine.Object.FindAnyObjectByType<BossWeakPoint>();
                    if (wp == null) Fail("No BossWeakPoint while away");
                    else wp.TakeBossHit(new BossHitInfo(0, BossDamageSource.Loop, null, Vector2.zero, wp.transform.position));
                    CombatEvents.RaiseLoopClosed(new List<Vector2>(), new List<BasicEnemy>());
                }
                else if (round == 1)
                {
                    Rect a = EnemyDropIn.PlayArea();
                    List<Vector2> far = new List<Vector2> { new Vector2(a.xMin, a.yMin), new Vector2(a.xMin + 0.5f, a.yMin), new Vector2(a.xMin + 0.5f, a.yMin + 0.5f) };
                    CombatEvents.RaiseLoopClosed(far, new List<BasicEnemy>());
                }
                // round 2：什么都不做，等超时
                yield return Wait(0f, () => boss == null || boss.IsDead || cycle.Current == BossWeakPointCycle.State.Present, 20f, "boss back (round " + round + ")");
                Note("Weak point round " + round + " done, body " + (boss != null ? boss.BodyHealth + "/" + boss.MaxBodyHealth : "-"));
            }
            if (boss == null || boss.IsDead) { Fail("Boss died during weak point rounds"); }

            // 部位
            Inkling ink = boss as Inkling;
            if (ink != null)
            {
                for (int i = 0; i < ink.Tentacles.Count; i++)
                {
                    yield return Wait(0f, () => cycle == null || cycle.Current == BossWeakPointCycle.State.Present, 20f, "inkling present before break");
                    ink.Tentacles[i].DebugBreak();
                    Note("Inkling tentacle " + (i + 1) + " broken, rage x" + (ink.Rage != null ? ink.Rage.bulletsPerShot : 0));
                    yield return Wait(4f); // 吃一轮升级后的攻击（离场 / 回场期间也在走）
                }
                if (!ink.PhaseTwo) Fail("Inkling not in phase two after all tentacles broke");
                yield return Wait(0f, () => cycle == null || cycle.Current == BossWeakPointCycle.State.Present, 25f, "inkling present after breaks");
                yield return Wait(6f);
            }
            PencilCarrier pc = boss as PencilCarrier;
            if (pc != null)
            {
                for (int i = 0; i < pc.Turrets.Count; i++)
                {
                    yield return Wait(0f, () => cycle == null || cycle.Current == BossWeakPointCycle.State.Present, 20f, "pencil present before break");
                    pc.Turrets[i].DebugBreak();
                    yield return Wait(3f);
                }
                if (!pc.PhaseTwo) Fail("PencilCarrier not in phase two after all turrets broke");
                yield return Wait(0f, () => cycle == null || cycle.Current == BossWeakPointCycle.State.Present, 25f, "pencil present after breaks");
                yield return Wait(8f);
            }
            EraserKing ek = boss as EraserKing;
            if (ek != null)
            {
                yield return Wait(0f, () => cycle == null || cycle.Current == BossWeakPointCycle.State.Present, 20f, "eraser present");
                ek.DebugDashNow();
                // 撞墙后会立即发晕并请求露出弱点（离场），所以"发晕"或"弱点流程开始"都算到达
                yield return Wait(0f, () => ek == null || ek.Stunned || (cycle != null && cycle.Current != BossWeakPointCycle.State.Present), 15f, "eraser dash -> stun");
                yield return Wait(0f, () => cycle == null || cycle.Current == BossWeakPointCycle.State.Present, 25f, "eraser back after stun");
            }

            // 打死 → 翻页 → 课间
            if (boss != null && !boss.IsDead) boss.DebugSetBodyHealth(0);
            int expectPage = page + 1;
            if (page < pages - 1)
            {
                yield return Wait(0f, () => pd.PageIndex == expectPage && pd.Phase == PageDirector.PagePhase.Normal, 60f, "turn to page " + (expectPage + 1));
                Note("Now on page " + (pd.PageIndex + 1) + ", intermission picks " + intermissionPicks);
                if (Time.timeScale < 0.99f) Fail("timeScale " + Time.timeScale + " after intermission");
            }
            else
            {
                yield return Wait(0f, () => pd.Phase == PageDirector.PagePhase.Finished, 30f, "run finished");
                GameController gc = TargetService.GameController;
                if (gc == null || !gc.IsEnded) Fail("Run not ended after last boss");
            }
        }
    }

    /// <summary>暂停 / 选卡 / 课间和顿帧交错：最后 timeScale 必须回到 1。</summary>
    public static IEnumerator TimeScaleInterleave()
    {
        ResetFlags();
        speedUp = false;
        yield return Load("Main");
        GameController gc = TargetService.GameController;
        RunManager rm = RunManager.Instance;
        PageDirector pd = PageDirector.Instance;
        if (gc == null || rm == null || pd == null) { Fail("Missing managers"); yield break; }
        gc.SpawningEnabled = false;
        Rect a = EnemyDropIn.PlayArea();

        for (int round = 0; round < 4; round++)
        {
            // 一排敌人，同一帧全部打死（顿帧）+ 同一帧触发另一个暂停源
            for (int i = 0; i < 6; i++)
                SpawnNoDrop(gc.enemyList[i % gc.enemyList.Length], new Vector2(Mathf.Lerp(a.xMin, a.xMax, (i + 0.5f) / 6f), a.center.y + 1f));
            yield return Wait(0.5f);
            foreach (BasicEnemy e in Enemies()) e.Hurt(999);
            switch (round)
            {
                case 0: rm.DebugGainLevel(); break;                 // 选卡
                case 1: gc.Pause(); break;                          // Esc 暂停
                case 2: pd.DebugTurnPage(true); break;              // 课间 + 翻页
                case 3: rm.DebugGainLevel(); gc.Pause(); break;     // 选卡中再暂停
            }
            yield return WaitReal(0.3f);
            if (gc.IsPaused) gc.Pause();                             // 继续
            yield return Wait(0f, () => !rm.IsChoosing && (Intermission.Instance == null || !Intermission.Instance.IsOpen)
                                         && pd.Phase != PageDirector.PagePhase.Turning, 30f, "resume after round " + round);
            yield return WaitReal(0.5f);
            if (!Mathf.Approximately(Time.timeScale, 1f)) Fail("Round " + round + ": timeScale = " + Time.timeScale + " (expected 1)");
            Note("Interleave round " + round + " ok, timeScale " + Time.timeScale);
        }
        gc.SpawningEnabled = true;
    }

    // ================= EditMode 检查 =================

    /// <summary>旧存档（没有 T11 之后的字段）读进来后，新字段是默认值。</summary>
    public static string CheckSaveMigration(string dir)
    {
        try
        {
            IsolateData(dir);
            string old = "{\"version\":1,\"coins\":123,\"activeShip\":\"Rocket\",\"activeSkill\":\"\",\"ships\":[],\"skills\":[]}";
            File.WriteAllText(SaveSystem.SavePath, old);
            SaveSystem.Reload();
            SaveData d = SaveSystem.Data;
            List<string> errors = new List<string>();
            if (d.coins != 123) errors.Add("coins " + d.coins);
            if (d.language != "zh-CN") errors.Add("language '" + d.language + "'");
            if (d.settings == null) errors.Add("settings null");
            else
            {
                if (!Mathf.Approximately(d.settings.masterVolume, 1f)) errors.Add("masterVolume " + d.settings.masterVolume);
                if (!Mathf.Approximately(d.settings.musicVolume, 1f)) errors.Add("musicVolume " + d.settings.musicVolume);
                if (!Mathf.Approximately(d.settings.sfxVolume, 1f)) errors.Add("sfxVolume " + d.settings.sfxVolume);
                if (!Mathf.Approximately(d.settings.shake, 1f)) errors.Add("shake " + d.settings.shake);
            }
            if (d.tutorial == null) errors.Add("tutorial null");
            else if (d.tutorial.basicStep != 0) errors.Add("tutorial.basicStep " + d.tutorial.basicStep);
            if (d.codex == null || d.codex.enemies == null || d.codex.mods == null) errors.Add("codex null");
            if (d.ships == null || d.ships.Count == 0) errors.Add("ships empty (defaults not merged)");
            // 再存一次、再读一次不丢字段
            SaveSystem.Save();
            SaveSystem.Reload();
            if (SaveSystem.Data.coins != 123) errors.Add("coins lost after save/reload");
            return errors.Count == 0 ? null : string.Join("; ", errors);
        }
        catch (Exception ex)
        {
            return ex.ToString();
        }
        finally
        {
            EndIsolation();
        }
    }

    /// <summary>LocTable 每一行中英文都有；代码里 Loc.Get / Format("key") 用到的 key 都在表里。</summary>
    public static string CheckLocTable(string scriptsRoot)
    {
        List<string> errors = new List<string>();
        foreach (KeyValuePair<string, string[]> kv in LocTable.Rows)
        {
            string[] v = kv.Value;
            if (v == null || v.Length < 2) { errors.Add(kv.Key + ": less than 2 columns"); continue; }
            if (string.IsNullOrEmpty(v[0])) errors.Add(kv.Key + ": empty Chinese");
            if (string.IsNullOrEmpty(v[1])) errors.Add(kv.Key + ": empty English");
        }
        if (!string.IsNullOrEmpty(scriptsRoot) && Directory.Exists(scriptsRoot))
        {
            System.Text.RegularExpressions.Regex re = new System.Text.RegularExpressions.Regex("Loc\\.(?:Get\\(\"([A-Za-z0-9_.]+)\"\\s*\\)|Format\\(\"([A-Za-z0-9_.]+)\"\\s*,)"); // Get(key, 英文兜底) 不算
            foreach (string file in Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                foreach (string line in File.ReadAllLines(file))
                foreach (System.Text.RegularExpressions.Match m in re.Matches(line))
                {
                    if (line.TrimStart().StartsWith("//")) continue; // 注释里的示例不算
                    string key = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                    if (!LocTable.Rows.ContainsKey(key)) errors.Add("missing key '" + key + "' used in " + Path.GetFileName(file));
                }
            }
        }
        errors = new List<string>(new HashSet<string>(errors));
        errors.Sort();
        return errors.Count == 0 ? null : errors.Count + " problems:\n" + string.Join("\n", errors);
    }

    /// <summary>图鉴的模组 / 装备都有专门画的涂鸦图标（T24），且图上确实有线条；dumpDir 不为空时把每张图存成 PNG 方便目测。</summary>
    public static string CheckCodexIcons(string dumpDir)
    {
        List<string> errors = new List<string>();
        List<Texture2D> sheetItems = new List<Texture2D>();
        if (!string.IsNullOrEmpty(dumpDir))
        {
            if (Directory.Exists(dumpDir)) Directory.Delete(dumpDir, true);
            Directory.CreateDirectory(dumpDir);
        }
        foreach (CodexData.Category c in new[] { CodexData.Category.Mods, CodexData.Category.Gear })
        {
            foreach (CodexData.Entry e in CodexData.Entries(c))
            {
                if (e.mod == null) { errors.Add(e.key + ": no mod"); continue; }
                if (!CodexIcons.HasCustom(e.mod.id)) errors.Add(e.mod.id + ": no custom doodle (falls back to tag icon)");
                Sprite s = CodexIcons.Get(e.mod);
                if (s == null) { errors.Add(e.mod.id + ": null sprite"); continue; }
                Color32[] px = s.texture.GetPixels32();
                int inked = 0;
                foreach (Color32 p in px) if (p.a > 128) inked++;
                float cover = inked / (float)px.Length;
                if (cover < 0.02f || cover > 0.6f) errors.Add(e.mod.id + ": ink coverage " + cover.ToString("0.000"));
                if (!string.IsNullOrEmpty(dumpDir)) File.WriteAllBytes(Path.Combine(dumpDir, e.mod.id + ".png"), s.texture.EncodeToPNG());
                sheetItems.Add(s.texture);
            }
        }
        // 总览图：每行 8 个，按图鉴顺序（模组在前、装备在后），浅黄底
        if (!string.IsNullOrEmpty(dumpDir) && sheetItems.Count > 0)
        {
            const int cell = 136, cols = 8;
            int rows = (sheetItems.Count + cols - 1) / cols;
            Texture2D sheet = new Texture2D(cols * cell, rows * cell, TextureFormat.RGBA32, false);
            Color32[] bg = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < bg.Length; i++) bg[i] = new Color32(255, 246, 205, 255);
            for (int n = 0; n < sheetItems.Count; n++)
            {
                Color32[] src = sheetItems[n].GetPixels32();
                int w = sheetItems[n].width, h = sheetItems[n].height;
                int ox = (n % cols) * cell + 4, oy = (rows - 1 - n / cols) * cell + 4;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Color32 p = src[y * w + x];
                        int k = (oy + y) * sheet.width + ox + x;
                        Color32 b = bg[k];
                        float a = p.a / 255f;
                        bg[k] = new Color32((byte)(b.r + (p.r - b.r) * a), (byte)(b.g + (p.g - b.g) * a), (byte)(b.b + (p.b - b.b) * a), 255);
                    }
            }
            sheet.SetPixels32(bg);
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(dumpDir, "_sheet.png"), sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
        }
        return errors.Count == 0 ? null : errors.Count + " problems:\n" + string.Join("\n", errors);
    }
}
#endif
