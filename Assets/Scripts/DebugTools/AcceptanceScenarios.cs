#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 自动验收场景（T27）：把 ACCEPTANCE 里"能用规则判定"的条目写成检查，由 Assets/Tests 下的测试反射调用。
/// 和 SmokeScenarios 共用工具（加载场景、等待、无敌、自动选卡、失败记录），失败写进 SmokeScenarios.Failures。
/// 每个场景对应 ACCEPTANCE 的哪几节写在注释里；测试名也带节号。
/// </summary>
public static class AcceptanceScenarios
{
    static void Fail(string msg) { SmokeScenarios.Fail(msg); }
    static void Note(string msg) { SmokeScenarios.Note(msg); }
    static IEnumerator Wait(float s, Func<bool> until = null, float real = 60f, string what = null, bool failOnTimeout = true)
    {
        return SmokeScenarios.Wait(s, until, real, what, failOnTimeout);
    }

    static void Check(bool ok, string msg) { if (!ok) Fail(msg); }

    static IEnumerator ToBoss(int pageIndex)
    {
        PageDirector pd = PageDirector.Instance;
        yield return Wait(0f, () => pd.Phase == PageDirector.PagePhase.Normal, 30f, "normal phase");
        pd.JumpToPageBoss(pageIndex);
        yield return Wait(0f, () => pd.Phase == PageDirector.PagePhase.Boss && pd.CurrentBoss != null, 30f, "boss of page " + (pageIndex + 1));
        PageBoss b = pd.CurrentBoss;
        if (b == null) yield break;
        BossWeakPointCycle c = b.GetComponent<BossWeakPointCycle>();
        yield return Wait(0f, () => c == null || c.Current == BossWeakPointCycle.State.Present, 20f, "boss present");
        yield return Wait(2.5f); // 入场演出结束
    }

    static GameObject Prefab(string nameContains)
    {
        GameController gc = TargetService.GameController;
        if (gc == null) return null;
        foreach (GameObject p in gc.enemyList)
            if (p != null && p.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0) return p;
        return null;
    }

    static BossHitInfo Hit(int dmg, BossDamageSource src, Vector2 at)
    {
        return new BossHitInfo(dmg, src, null, Vector2.zero, at);
    }

    // ================= §20 Boss 伤害模型 =================

    /// <summary>§20：本体伤害 = round(原始 × 0.1)、最少 1；部位按原始伤害；打部位本体血不变。</summary>
    public static IEnumerator BossDamageModel()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        yield return ToBoss(1);
        Inkling ink = PageDirector.Instance.CurrentBoss as Inkling;
        if (ink == null) { Fail("Page 2 boss is not Inkling"); yield break; }
        int body = ink.BodyHealth;
        int got = ink.TakeBossHit(Hit(5, BossDamageSource.Loop, ink.transform.position));
        Check(got == ink.ScaleBodyDamage(5) && ink.BodyHealth == body - got, "§20 body hit 5 -> applied " + got + ", body " + body + " -> " + ink.BodyHealth);
        Check(ink.ScaleBodyDamage(1) == 1 && ink.ScaleBodyDamage(14) == 1, "§20 body damage 1..14 should all be 1 at x0.1 (got " + ink.ScaleBodyDamage(1) + "/" + ink.ScaleBodyDamage(14) + ")");
        body = ink.BodyHealth;
        InklingTentacle t = null;
        foreach (InklingTentacle x in ink.Tentacles) if (x != null && x.CanBeHit) { t = x; break; }
        if (t == null) Fail("§20 no hittable tentacle");
        else
        {
            int th = t.Health;
            int applied = t.TakeBossHit(Hit(2, BossDamageSource.Loop, t.transform.position));
            Check(applied == 2 && t.Health == th - 2, "§20 tentacle hit 2 -> applied " + applied + ", hp " + th + " -> " + t.Health);
            Check(ink.BodyHealth == body, "§20 hitting a tentacle changed body health " + body + " -> " + ink.BodyHealth);
        }
        Note("BossDamageModel done");
    }

    // ================= §25 / §27 弱点 =================

    /// <summary>§25 §27：圈中扣 25%、圈空 / 超时不扣；离场期间本体打不到；暂停时弱点倒计时停住；圈中后机会立即用掉。</summary>
    public static IEnumerator WeakPointRules()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        yield return ToBoss(0);
        PageBoss boss = PageDirector.Instance.CurrentBoss;
        BossWeakPointCycle c = boss != null ? boss.GetComponent<BossWeakPointCycle>() : null;
        if (c == null) { Fail("No boss / cycle"); yield break; }
        GameController gc = TargetService.GameController;

        // 圈中
        int before = boss.BodyHealth;
        int expect = boss.WeakPointDamage;
        Check(expect == Mathf.RoundToInt(boss.MaxBodyHealth * 0.25f) || expect == Mathf.CeilToInt(boss.MaxBodyHealth * 0.25f) || expect == Mathf.FloorToInt(boss.MaxBodyHealth * 0.25f),
              "§25 weak point damage " + expect + " is not ~25% of " + boss.MaxBodyHealth);
        c.DebugExpose();
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Away, 10f, "away");
        Check(!boss.CanBeHit, "§25 boss can be hit while away");
        Check(boss.TakeBossHit(Hit(5, BossDamageSource.Bullet, boss.transform.position)) == 0, "§25 body took damage while away");
        BossWeakPoint wp = UnityEngine.Object.FindAnyObjectByType<BossWeakPoint>();
        if (wp == null) Fail("§25 no weak point while away");
        else
        {
            // 子弹打弱点无效
            int bh = boss.BodyHealth;
            wp.TakeBossHit(Hit(3, BossDamageSource.Bullet, wp.transform.position));
            Check(boss.BodyHealth == bh, "§25 bullet damaged the weak point");
            wp.TakeBossHit(Hit(0, BossDamageSource.Loop, wp.transform.position));
            CombatEvents.RaiseLoopClosed(new List<Vector2>(), new List<BasicEnemy>());
            Check(boss.BodyHealth == before - expect, "§25 weak point hit: body " + before + " -> " + boss.BodyHealth + " (expected -" + expect + ")");
            // §27 圈中后机会立即用掉：再圈一次不扣血
            int after = boss.BodyHealth;
            if (wp != null) wp.TakeBossHit(Hit(0, BossDamageSource.Loop, wp.transform.position));
            Check(boss.BodyHealth == after, "§27 second loop on the same weak point damaged the boss again");
            Check(c.Current != BossWeakPointCycle.State.Away, "§27 cycle still Away right after the weak point was hit");
        }
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 20f, "back after hit");

        // 圈空
        before = boss.BodyHealth;
        c.DebugExpose();
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Away, 10f, "away (miss)");
        Rect a = EnemyDropIn.PlayArea();
        CombatEvents.RaiseLoopClosed(new List<Vector2> { new Vector2(a.xMin, a.yMin), new Vector2(a.xMin + 0.4f, a.yMin), new Vector2(a.xMin + 0.4f, a.yMin + 0.4f) }, new List<BasicEnemy>());
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 20f, "back after miss");
        Check(boss.BodyHealth == before, "§25 missed loop changed body health " + before + " -> " + boss.BodyHealth);

        // 超时 + 暂停时计时停住
        before = boss.BodyHealth;
        c.DebugExpose();
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Away, 10f, "away (timeout)");
        gc.Pause();
        float dur = boss.weakPoint != null ? boss.weakPoint.weakPointDuration : 4f;
        yield return SmokeScenarios.WaitReal(dur + 1f);
        Check(c.Current == BossWeakPointCycle.State.Away, "§25 weak point timed out while paused (state " + c.Current + ")");
        gc.Pause();
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 25f, "back after timeout");
        Check(boss.BodyHealth == before, "§25 timeout changed body health " + before + " -> " + boss.BodyHealth);
        Note("WeakPointRules done");
    }

    // ================= §40 墨水瓶 =================

    /// <summary>§40：第一阶段不断触手不露出弱点；断一根立刻露出；每档弹幕量（颗 / 秒）不下降。</summary>
    public static IEnumerator InklingRules()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        yield return ToBoss(1);
        Inkling ink = PageDirector.Instance.CurrentBoss as Inkling;
        if (ink == null) { Fail("Page 2 boss is not Inkling"); yield break; }
        BossWeakPointCycle c = ink.GetComponent<BossWeakPointCycle>();

        // 弹幕量表
        float prev = -1f;
        int n = ink.tentacleCount;
        for (int broken = 0; broken <= n; broken++)
        {
            InklingRageStep r = ink.rageByBroken[Mathf.Clamp(broken, 0, ink.rageByBroken.Length - 1)];
            float perSec = 0f;
            int alive = n - broken;
            if (alive > 0) perSec += alive * r.bulletsPerShot / Mathf.Max(0.01f, ink.shootInterval * r.shootIntervalMult);
            if (r.bodyVolleyInterval > 0f) perSec += r.bodyVolleyCount / r.bodyVolleyInterval;
            Note("Inkling broken " + broken + ": " + perSec.ToString("0.00") + " bullets/s");
            Check(perSec + 1e-3f >= prev, "§40 Inkling bullets/s dropped at " + broken + " broken (" + prev.ToString("0.00") + " -> " + perSec.ToString("0.00") + ")");
            prev = perSec;
        }

        // 不断触手：25 秒游戏时间不露出（兜底露出间隔默认 20 秒）
        bool left = false;
        yield return Wait(25f, () => { if (c.Current != BossWeakPointCycle.State.Present) left = true; return left; }, 40f, null, false);
        Check(!left, "§40 Inkling exposed its weak point in phase one without a broken tentacle");

        // 只打伤不打断：不露出
        InklingTentacle t = null;
        foreach (InklingTentacle x in ink.Tentacles) if (x != null && x.CanBeHit) { t = x; break; }
        if (t != null && t.Health > 1)
        {
            t.TakeBossHit(Hit(1, BossDamageSource.Bullet, t.transform.position));
            yield return Wait(1f);
            Check(c.Current == BossWeakPointCycle.State.Present, "§40 damaging (not breaking) a tentacle exposed the weak point");
        }
        // 断一根：立刻露出
        if (t != null)
        {
            t.DebugBreak();
            yield return Wait(0f, () => c.Current != BossWeakPointCycle.State.Present, 2f, "§40 expose right after a tentacle broke");
        }
        Note("InklingRules done");
    }

    // ================= §40 / §43 橡皮王 =================

    /// <summary>§40 §43：不打不冲刺；打 8 次后冲刺撞墙；弱点流程中挨打不计数、离场清零。</summary>
    public static IEnumerator EraserKingDash()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        yield return ToBoss(0);
        EraserKing ek = PageDirector.Instance.CurrentBoss as EraserKing;
        if (ek == null) { Fail("Page 1 boss is not EraserKing"); yield break; }
        BossWeakPointCycle c = ek.GetComponent<BossWeakPointCycle>();

        // 不打它：不冲刺（它召唤的小怪的子弹也会计数，见设计点 77，所以只要没攒满就不应冲刺）
        bool dashed = false;
        int need0 = Mathf.Max(1, ek.dashHitsToTrigger);
        yield return Wait(15f, () => { if (ek.Stunned && ek.HitsSinceDash < need0) dashed = true; return dashed; }, 30f, null, false);
        Note("EraserKing hits counted from its own minions in 15 s: " + ek.HitsSinceDash);
        Check(!dashed, "§40 EraserKing dashed without enough hits");
        // 清掉召唤的小怪，后面的计数只来自测试
        foreach (BasicEnemy m in SmokeScenarios.Enemies()) UnityEngine.Object.Destroy(m.gameObject);
        foreach (BasicBullet b in UnityEngine.Object.FindObjectsByType<BasicBullet>(FindObjectsSortMode.None)) if (b != null && b.isActiveAndEnabled) b.Die();
        TargetService.GameController.SpawningEnabled = false;
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present && !ek.Stunned, 20f, "eraser idle");

        // 弱点流程中挨打不计数
        c.DebugExpose();
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.LeaveWarning, 5f, "leave warning");
        for (int i = 0; i < 3; i++) ek.TakeBossHit(Hit(1, BossDamageSource.Loop, ek.transform.position));
        Check(ek.HitsSinceDash == 0, "§43 hits during the leave warning counted toward the dash (" + ek.HitsSinceDash + ")");
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 25f, "back");
        Check(ek.HitsSinceDash == 0, "§43 dash counter not reset after returning (" + ek.HitsSinceDash + ")");
        yield return Wait(1.5f);

        // 打 8 次 → 冲刺撞墙（发晕或直接开始弱点流程）
        int need = Mathf.Max(1, ek.dashHitsToTrigger);
        for (int i = 0; i < need - 1; i++) ek.TakeBossHit(Hit(1, BossDamageSource.Loop, ek.transform.position));
        Check(ek.HitsSinceDash == need - 1, "§40 hit counter " + ek.HitsSinceDash + " after " + (need - 1) + " hits");
        yield return Wait(2f);
        Check(!ek.Stunned && c.Current == BossWeakPointCycle.State.Present, "§40 dashed before reaching " + need + " hits");
        ek.TakeBossHit(Hit(1, BossDamageSource.Loop, ek.transform.position));
        yield return Wait(0f, () => ek.Stunned || c.Current != BossWeakPointCycle.State.Present, 12f, "§40 dash -> wall stun after " + need + " hits");
        Note("EraserKingDash done");
    }

    // ================= §23 / §27 老师 =================

    /// <summary>§23 §27：第 n 次被抓扔 min(n, 5) 个；跳 Boss 时老师挂起、空中的板擦取消。</summary>
    public static IEnumerator TeacherStrikes()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        TeacherPatrol tp = TeacherPatrol.Instance;
        TeacherStrike ts = tp != null ? tp.GetComponent<TeacherStrike>() : null;
        if (ts == null) ts = UnityEngine.Object.FindAnyObjectByType<TeacherStrike>();
        if (tp == null || ts == null) { Fail("No TeacherPatrol / TeacherStrike"); yield break; }
        yield return Wait(1f);
        for (int n = 1; n <= 6; n++)
        {
            int before = tp.CaughtCount;
            tp.DebugCatch();
            Check(tp.CaughtCount == before + 1, "§23 caught count did not increase");
            int expect = Mathf.Min(before + 1, ts.maxStrikes);
            Check(ts.ActiveCount == expect, "§23 catch #" + (before + 1) + " launched " + ts.ActiveCount + " erasers (expected " + expect + ")");
            yield return Wait(0f, () => ts.ActiveCount == 0, 15f, "erasers land after catch #" + (before + 1));
            yield return Wait(0.3f);
        }
        Check(tp.NextStrikeCount == ts.maxStrikes, "§23 next strike count " + tp.NextStrikeCount + " after 6 catches");

        tp.DebugCatch();
        Check(ts.ActiveCount > 0, "§27 no eraser in the air before jumping to the boss");
        PageDirector.Instance.JumpToPageBoss(0);
        yield return Wait(0.5f);
        Check(tp.IsSuspended, "§27 teacher not suspended after jumping to the boss");
        Check(ts.ActiveCount == 0, "§27 erasers still in the air after jumping to the boss (" + ts.ActiveCount + ")");
        Note("TeacherStrikes done");
    }

    // ================= §28 倒戈 =================

    /// <summary>§28：画圈同时倒戈最多 4 个；结束时墨水爆开消失；消失时每只给一次金币（= 它的 money，12-11 第 48 条）。</summary>
    public static IEnumerator AllyRules()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        RunManager rm = RunManager.Instance;
        if (gc == null || rm == null) { Fail("No GameController / RunManager"); yield break; }
        gc.SpawningEnabled = false;
        rm.Stats.pen = PenType.SpicyStrip; // T35：倒戈由辣条触发（原来是 Graffiti Turn 模组）
        foreach (string id in new[] { RunModLibrary.LoopPractice })
        {
            RunMod m = rm.DebugFindMod(id);
            if (m == null) Fail("Mod not found: " + id); else rm.DebugApplyMod(m);
        }
        yield return SmokeScenarios.WaitReal(0.3f);
        foreach (BasicEnemy e in SmokeScenarios.Enemies()) UnityEngine.Object.Destroy(e.gameObject);
        yield return null;

        GameObject prefab = Prefab("BallShooter") ?? gc.enemyList[0];
        Rect a = EnemyDropIn.PlayArea();
        List<BasicEnemy> spawned = new List<BasicEnemy>();
        // 7 只，彼此相距大于爆开半径（1.3），爆开打不到别人
        for (int i = 0; i < 7; i++)
        {
            Vector2 p = new Vector2(Mathf.Lerp(a.xMin + 0.5f, a.xMax - 0.5f, (i + 0.5f) / 7f), a.yMax - 0.6f);
            GameObject go = SmokeScenarios.SpawnNoDrop(prefab, p);
            BasicEnemy e = go != null ? go.GetComponent<BasicEnemy>() : null;
            if (e != null) { e.health = 99; spawned.Add(e); }
        }
        yield return Wait(0.5f);
        int cap = rm.Stats.flipCap;
        CombatEvents.RaiseLoopClosed(new List<Vector2> { new Vector2(a.xMin, a.yMin), new Vector2(a.xMax, a.yMin), new Vector2(a.xMax, a.yMax), new Vector2(a.xMin, a.yMax) }, new List<BasicEnemy>(spawned));
        yield return null;
        int allies = 0;
        foreach (BasicEnemy e in spawned) if (e != null && e.IsAlly) allies++;
        Check(allies == Mathf.Min(cap, spawned.Count), "§28 one loop turned " + allies + " enemies (cap " + cap + ")");
        int wallet = gc.Wallet;
        int expectCoins = 0;
        foreach (BasicEnemy e in spawned) if (e != null && e.IsAlly) expectCoins += e.money;
        float dur = rm.Stats.flipDuration;
        yield return Wait(dur + 1.5f);
        int still = 0, alive = 0;
        foreach (BasicEnemy e in spawned)
        {
            if (e == null || e.IsDead) continue;
            alive++;
            if (e.IsAlly) still++;
        }
        Check(still == 0, "§28 " + still + " allies still turned after " + (dur + 1.5f) + "s");
        Check(alive == spawned.Count - allies, "§28 turned enemies should burst and vanish: alive " + alive + ", expected " + (spawned.Count - allies));
        Check(gc.Wallet - wallet == expectCoins, "§28 bursting allies paid " + (gc.Wallet - wallet) + " coins (want " + expectCoins + ")");
        gc.SpawningEnabled = true;
        Note("AllyRules done");
    }

    // ================= §38 射手不伤自己 =================

    /// <summary>§38：课本骑士和其他射手连续开火不伤自己。</summary>
    public static IEnumerator ShootersDontHitThemselves()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        if (gc == null) { Fail("No GameController"); yield break; }
        gc.SpawningEnabled = false;
        yield return Wait(0.5f);
        foreach (BasicEnemy e in SmokeScenarios.Enemies()) UnityEngine.Object.Destroy(e.gameObject);
        Rect a = EnemyDropIn.PlayArea();
        if (TeacherPatrol.Instance != null) TeacherPatrol.Instance.SetEnabled(false); // 板擦会砸敌人，排除干扰
        // 每种射手单独测（同时放几只会互相误伤，那是正常规则）：飞船正下方，开火 8 秒
        string[] names = { "BookKnight", "BallShooter", "SpreadShooter", "Prism", "Calculator", "WhiteOut" };
        foreach (string n in names)
        {
            GameObject prefab = Prefab(n);
            if (prefab == null) { Note("No prefab for " + n); continue; }
            foreach (BasicEnemy old in SmokeScenarios.Enemies()) UnityEngine.Object.Destroy(old.gameObject);
            yield return null;
            // 上一只射出、还在飞的子弹会误伤新生成的这只（敌人子弹打敌人是正常规则），先清掉
            foreach (BasicBullet b in UnityEngine.Object.FindObjectsByType<BasicBullet>(FindObjectsSortMode.None)) if (b != null && b.isActiveAndEnabled) b.Die();
            yield return null;
            GameObject go = SmokeScenarios.SpawnNoDrop(prefab, new Vector2(a.center.x, a.yMax - 1f));
            BasicEnemy e = go != null ? go.GetComponent<BasicEnemy>() : null;
            if (e == null) { Fail("§38 cannot spawn " + n); continue; }
            int hp = e.health;
            int lastHp = hp; Vector3 lastPos = e.transform.position;
            float tt = 0f;
            while (tt < 8f && e != null && !e.IsDead)
            {
                SmokeScenarios.Tick();
                if (e.health != lastHp) { Note("DIAG " + prefab.name + " hp " + lastHp + " -> " + e.health + " at t=" + tt.ToString("0.00") + " pos " + e.transform.position); lastHp = e.health; }
                lastPos = e.transform.position;
                yield return null;
                tt += Time.deltaTime;
            }
            if (e == null || e.IsDead) Note("DIAG " + prefab.name + " gone at t=" + tt.ToString("0.00") + " last pos " + lastPos + " hp " + lastHp);
            if (e == null || e.IsDead) Fail("§38 " + prefab.name + " died while shooting alone at an invincible player");
            else Check(e.health == hp, "§38 " + prefab.name + " lost health from its own bullets (" + hp + " -> " + e.health + ")");
            if (e != null) UnityEngine.Object.Destroy(e.gameObject);
        }
        gc.SpawningEnabled = true;
        Note("Shooters done");
    }

    // ================= §24 / §39 入场 =================

    /// <summary>§24 §39：入场期间 IsDropping、不在目标列表里、不受伤；入场结束后正常。</summary>
    public static IEnumerator DropInRules()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        if (gc == null) { Fail("No GameController"); yield break; }
        gc.SpawningEnabled = false;
        yield return Wait(0.5f);
        GameObject prefab = Prefab("BallShooter") ?? gc.enemyList[0];
        Vector2 land = EnemyDropIn.PickLanding(null);
        GameObject go = EnemyDropIn.Spawn(prefab, land + Vector2.up * 10f, land);
        BasicEnemy e = go != null ? go.GetComponent<BasicEnemy>() : null;
        if (e == null) { Fail("§24 drop-in spawn failed"); yield break; }
        yield return null;
        Check(e.IsDropping, "§24 enemy is not dropping right after spawn");
        List<BasicEnemy> buf = new List<BasicEnemy>();
        TargetService.CopyEnemies(buf);
        Check(!buf.Contains(e), "§24 dropping enemy is in TargetService");
        int h = e.health;
        CombatEvents.RaiseLoopClosed(new List<Vector2>(), new List<BasicEnemy>());
        yield return Wait(0f, () => e == null || !e.IsDropping, 10f, "§24 drop-in finishes");
        if (e == null) { Fail("§24 enemy vanished during drop-in"); yield break; }
        Check(e.health == h, "§24 enemy lost health during drop-in");
        yield return null;
        TargetService.CopyEnemies(buf);
        Check(buf.Contains(e), "§24 landed enemy is not in TargetService");
        foreach (SpriteRenderer sr in e.GetComponentsInChildren<SpriteRenderer>())
            if (sr.enabled && sr.color.a < 0.99f && sr.gameObject.name.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) < 0)
                Note("Note: " + sr.name + " alpha " + sr.color.a.ToString("0.00") + " after drop-in");
        Check(Mathf.Abs(e.transform.localScale.x - prefab.transform.localScale.x) < 0.02f, "§39 scale not restored after drop-in (" + e.transform.localScale.x + ")");
        gc.SpawningEnabled = true;
        Note("DropInRules done");
    }

    // ================= §21 / §27 金币 =================

    /// <summary>§21 §27：暂停退出 / 重开时把本局金币存下，且只结算一次。</summary>
    public static IEnumerator CoinsSettleOnce()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        if (gc == null) { Fail("No GameController"); yield break; }
        int start = SaveSystem.Coins;
        gc.AddMoney(37);
        gc.Pause();
        gc.Back(); // 暂停菜单 → 返回菜单
        yield return SmokeScenarios.WaitReal(1.5f);
        SaveSystem.Reload();
        Check(SaveSystem.Coins == start + 37, "§21 pause -> back saved " + SaveSystem.Coins + " coins (expected " + (start + 37) + ")");

        yield return SmokeScenarios.Load("Main");
        gc = TargetService.GameController;
        gc.AddMoney(5);
        gc.End(); // 结算
        yield return SmokeScenarios.WaitReal(0.5f);
        gc.Restart(); // 结算后再重开：不能再加一次
        yield return SmokeScenarios.WaitReal(1.5f);
        SaveSystem.Reload();
        Check(SaveSystem.Coins == start + 42, "§21 end -> restart saved " + SaveSystem.Coins + " coins (expected " + (start + 42) + ")");
        Note("CoinsSettleOnce done");
    }

    // ================= §21 兜底卡 =================

    /// <summary>§21：普通模组全部拿满后，升级仍弹三选一，且都是兜底卡；选"午饭钱"金币 +20。</summary>
    public static IEnumerator FallbackCards()
    {
        SmokeScenarios.ResetFlags();
        SmokeScenarios.autoPick = false;
        yield return SmokeScenarios.Load("Main");
        RunManager rm = RunManager.Instance;
        GameController gc = TargetService.GameController;
        if (rm == null || gc == null) { Fail("No RunManager"); yield break; }
        // 先把装备槽选完
        RunUI ui = UnityEngine.Object.FindAnyObjectByType<RunUI>();
        for (int i = 0; i < 6; i++)
        {
            rm.DebugGainLevel();
            yield return SmokeScenarios.WaitReal(0.2f);
            ui = UnityEngine.Object.FindAnyObjectByType<RunUI>();
            for (int k = 0; k < 10 && rm.IsChoosing; k++) { if (ui != null) ui.PickIndex(0); yield return SmokeScenarios.WaitReal(0.1f); }
        }
        foreach (RunMod m in rm.DebugAllMods())
        {
            if (m == null || !string.IsNullOrEmpty(m.slotLabel) || m.id.StartsWith("fallback_")) continue;
            if (RunSuperModsContains(m.id)) continue;
            for (int s = 0; s < Mathf.Max(1, m.maxStacks); s++) rm.DebugApplyMod(m);
        }
        List<RunMod> draw = RunModLibrary.Draw(rm.Stats, 3, new System.Random(1));
        Check(draw.Count == 0, "§21 normal mods still drawable after maxing all (" + draw.Count + ")");
        RunFallbackCards.FillUp(draw, 3, rm.fallbackCards);
        Check(draw.Count == 3, "§21 fallback fill gave " + draw.Count + " cards");
        foreach (RunMod m in draw) Check(m != null && m.id.StartsWith("fallback_"), "§21 non-fallback card " + (m != null ? m.id : "null"));
        Note("FallbackCards done");
        SmokeScenarios.autoPick = true;
        yield return null;
    }

    static bool RunSuperModsContains(string id)
    {
        foreach (RunMod m in RunSuperMods.All) if (m.id == id) return true;
        return false;
    }

    // ================= §32 图鉴 =================

    /// <summary>§32：遇到的敌人解锁，打死后累计击杀 +1。</summary>
    public static IEnumerator CodexCounts()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        if (gc == null) { Fail("No GameController"); yield break; }
        gc.SpawningEnabled = false;
        GameObject prefab = Prefab("SpreadShooter") ?? gc.enemyList[0];
        Rect a = EnemyDropIn.PlayArea();
        GameObject go = SmokeScenarios.SpawnNoDrop(prefab, new Vector2(a.center.x, a.yMax - 1f));
        string key = CodexData.KeyOf(go);
        Note("Codex key " + key + " (prefab " + prefab.name + ")");
        int kills = 0; // 新的隔离存档：之前没有记录
        yield return Wait(1f);
        Check(CodexData.FindEnemy(key) != null, "§32 enemy '" + key + "' not unlocked after spawning");
        BasicEnemy e = go != null ? go.GetComponent<BasicEnemy>() : null;
        if (e != null) e.Hurt(999);
        yield return Wait(1f);
        CodexEnemySave after = CodexData.FindEnemy(key);
        Check(after != null && after.kills == kills + 1, "§32 kills for " + key + ": " + kills + " -> " + (after != null ? after.kills : -1));
        gc.SpawningEnabled = true;
        Note("CodexCounts done");
    }

    // ================= EditMode =================

    /// <summary>§22 §29 §30：语言、设置、新手引导进度写进存档后重新读出一致。</summary>
    public static string CheckSettingsRoundTrip(string dir)
    {
        try
        {
            SmokeScenarios.IsolateData(dir);
            GameSettings.SetMasterVolume(0.3f, false);
            GameSettings.SetMusicVolume(0.4f, false);
            GameSettings.SetSfxVolume(0.5f, false);
            GameSettings.SetShake(0.25f, false);
            SaveSystem.Data.language = "en";
            SaveSystem.Data.tutorial.basicStep = 3;
            SaveSystem.Save();
            SaveSystem.Reload();
            List<string> err = new List<string>();
            SaveData d = SaveSystem.Data;
            if (Mathf.Abs(d.settings.masterVolume - 0.3f) > 1e-4f) err.Add("masterVolume " + d.settings.masterVolume);
            if (Mathf.Abs(d.settings.musicVolume - 0.4f) > 1e-4f) err.Add("musicVolume " + d.settings.musicVolume);
            if (Mathf.Abs(d.settings.sfxVolume - 0.5f) > 1e-4f) err.Add("sfxVolume " + d.settings.sfxVolume);
            if (Mathf.Abs(d.settings.shake - 0.25f) > 1e-4f) err.Add("shake " + d.settings.shake);
            if (d.language != "en") err.Add("language " + d.language);
            if (d.tutorial.basicStep != 3) err.Add("tutorial.basicStep " + d.tutorial.basicStep);
            return err.Count == 0 ? null : "Round trip mismatch: " + string.Join(", ", err);
        }
        catch (Exception ex) { return ex.ToString(); }
        finally { SmokeScenarios.EndIsolation(); }
    }


    // ================= T29 红笔老师（12-11 起默认打开，第 37 条） =================

    /// <summary>T29：开关默认打开；在调试面板关掉后第 4 页还是橡皮王，图鉴里没有红笔老师；再打开后第 4 页是红笔老师。</summary>
    public static IEnumerator RedPenSwitch()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        Check(Page4Options.RedPenBoss, "T29 red pen switch is off by default (should be on since 12-11)");
        Page4Options.RedPenBoss = false; // 同调试面板的勾选框
        yield return SmokeScenarios.Load("Main"); // 重开一局：关掉的状态在本次运行里保持
        Check(!Page4Options.RedPenBoss, "T29 switch turned off but came back on after reload");
        foreach (CodexData.Entry e in CodexData.Entries(CodexData.Category.Enemies))
            Check(e.key != "Boss:RedPenGrader", "T29 codex lists Red Pen with the switch off");
        yield return ToBoss(3);
        Check(PageDirector.Instance.CurrentBoss is EraserKing, "T29 switch off: page 4 boss is " + PageDirector.Instance.CurrentBoss);

        Page4Options.RedPenBoss = true;
        yield return SmokeScenarios.Load("Main");
        yield return ToBoss(3);
        bool red = PageDirector.Instance.CurrentBoss is RedPenGrader;
        PageBoss got = PageDirector.Instance.CurrentBoss;
        Page4Options.RedPenBoss = true; // 恢复默认（开）
        Check(red, "T29 switch on: page 4 boss is " + got);
        Note("RedPenSwitch done");
    }

    static IEnumerator RedPenWeakPoint(RedPenGrader rp, BossWeakPointCycle c, string what)
    {
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Away, 15f, "T29 weak point away: " + what);
        if (c.Current != BossWeakPointCycle.State.Away) yield break;
        Check(!rp.Cross.Busy && !rp.Zero.Busy && rp.Cross != null, "T29 attacks still running while away: " + what);
        int before = rp.BodyHealth;
        BossWeakPoint wp = UnityEngine.Object.FindAnyObjectByType<BossWeakPoint>();
        if (wp == null) { Fail("T29 no weak point: " + what); yield break; }
        wp.TakeBossHit(Hit(0, BossDamageSource.Loop, wp.transform.position));
        Check(rp.BodyHealth == before - rp.WeakPointDamage, "T29 weak point hit " + before + " -> " + rp.BodyHealth + ": " + what);
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 20f, "T29 back: " + what);
    }

    /// <summary>T29：调试入口生成红笔老师 → 每种攻击 → 反射的叉露出弱点（第一阶段）→ 打掉卡扣进第二阶段 → 倒戈撞击露出弱点 → 击败。</summary>
    public static IEnumerator RedPenFight()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        PageDirector pd = PageDirector.Instance;
        yield return Wait(0f, () => pd.Phase == PageDirector.PagePhase.Normal, 30f, "normal phase");
        Check(pd.DebugSpawnBoss(BossRegistry.RedPenGraderId), "T29 DebugSpawnBoss failed");
        RedPenGrader rp = pd.CurrentBoss as RedPenGrader;
        if (rp == null) { Fail("T29 boss is not RedPenGrader"); yield break; }
        BossWeakPointCycle c = rp.GetComponent<BossWeakPointCycle>();
        rp.weakPoint.forceExposeInterval = 0f; // 测试自己控制露出
        yield return Wait(2.5f);
        Check(Loc.BossName(rp) == Loc.Get("boss.RedPenGrader", ""), "T29 boss name not localized: " + Loc.BossName(rp));

        // 自动攻击全部停掉，逐个手动触发
        rp.crossInterval = rp.checkInterval = rp.zeroInterval = rp.summonInterval = 0f;
        yield return Wait(0f, () => !rp.Cross.Busy && !rp.Checking, 15f, "T29 idle");
        Check(rp.DebugCross(), "T29 DebugCross refused");
        yield return Wait(0f, () => rp.Cross.Inked, 5f, "T29 cross inked");
        yield return Wait(0f, () => !rp.Cross.Busy, 5f, "T29 cross ends");
        Vector3 home = rp.transform.position;
        Check(rp.DebugCheck(), "T29 DebugCheck refused");
        yield return Wait(0f, () => !rp.Checking, 12f, "T29 check ends");
        Check(Mathf.Abs(rp.transform.position.y - home.y) < 0.2f, "T29 pen did not return to its height after the check");
        int bullets = 0;
        rp.DebugDots();
        yield return Wait(0f, () =>
        {
            bullets = 0;
            foreach (BasicBullet b in UnityEngine.Object.FindObjectsByType<BasicBullet>(FindObjectsSortMode.None))
                if (b != null && b.Shooter == rp.gameObject) bullets++;
            return bullets >= rp.dotCount;
        }, 5f, "T29 ink dots");

        // 没反射的墨点不伤自己；本体 ×0.1、部位按原始伤害
        int body = rp.BodyHealth;
        int got = rp.TakeBossHit(Hit(5, BossDamageSource.Bullet, rp.transform.position));
        Check(got == 1 && rp.BodyHealth == body - 1, "T29 body hit 5 -> " + got);
        RedPenPart latch = null;
        foreach (RedPenPart p in rp.Parts) if (p.IsLatch) { latch = p; break; }
        int lh = latch.Health;
        latch.TakeBossHit(Hit(2, BossDamageSource.Loop, latch.transform.position));
        Check(latch.Health == lh - 2 && c.Current == BossWeakPointCycle.State.Present, "T29 latch hit 2: " + lh + " -> " + latch.Health);

        // 第一阶段：反射的叉打中笔杆
        rp.OnReflectedInk(rp, rp.transform.position, Vector2.up);
        yield return RedPenWeakPoint(rp, c, "reflected cross");
        yield return Wait(1.5f);
        Check(!rp.PhaseTwo, "T29 phase two too early");

        // 打掉一个卡扣 → 露出；第二个 → 第二阶段 + 笔帽飞出 + 露出
        latch.DebugBreak();
        Check(!rp.PhaseTwo, "T29 phase two after one latch");
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Away, 15f, "T29 away after latch 1");
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 25f, "T29 back after latch 1");
        yield return Wait(1.5f);
        foreach (RedPenPart p in rp.Parts) if (p.IsLatch && !p.Broken) p.DebugBreak();
        Check(rp.PhaseTwo && rp.CapOnField != null && rp.Enraged, "T29 phase two did not start (cap " + rp.CapOnField + ")");
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Away, 15f, "T29 away after latch 2");
        Check(rp.CapOnField != null && !rp.CapOnField.CanBeHit, "T29 cap should be frozen while the boss is away");
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 25f, "T29 back after latch 2");
        yield return Wait(1.5f);
        if (rp.CapOnField != null)
        {
            RedPenCap cap = rp.CapOnField;
            cap.TakeBossHit(Hit(2, BossDamageSource.Loop, cap.transform.position));
            cap.TakeBossHit(Hit(2, BossDamageSource.Loop, cap.transform.position));
            yield return Wait(0.2f);
            Check(rp.CapOnField == null, "T29 cap not destroyed by two loops");
            Check(c.Current == BossWeakPointCycle.State.Present, "T29 destroying the cap exposed the weak point");
        }
        else Fail("T29 cap vanished during the weak point phase");
        Check(rp.DebugZero(), "T29 DebugZero refused");
        yield return Wait(0f, () => rp.Zero.Inked, 5f, "T29 zero inked");
        yield return Wait(0f, () => !rp.Zero.Busy, 6f, "T29 zero ends");

        // 倒戈敌人撞三次；没倒戈的不算
        GameObject prefab = Prefab("Dog");
        GameObject dogGo = SmokeScenarios.SpawnNoDrop(prefab, new Vector2(-4f, -2f));
        yield return Wait(0.5f);
        BasicEnemy dog = dogGo != null ? dogGo.GetComponent<BasicEnemy>() : null;
        if (dog == null) { Fail("T29 no dog"); yield break; }
        dog.health = 50;
        BossHitInfo ram = new BossHitInfo(1, BossDamageSource.Ram, dogGo, Vector2.up, rp.transform.position);
        rp.TakeBossHit(ram);
        Check(rp.AllyRams == 0, "T29 a hostile dog counted as an ally ram");
        EnemyFaction.Flip(dog, 60f);
        int need = rp.allyRamsToExpose;
        int start = rp.AllyRams;
        for (int i = start; i < need && c.Current == BossWeakPointCycle.State.Present; i++)
        {
            rp.TakeBossHit(ram);
            int counted = rp.AllyRams;
            if (c.Current == BossWeakPointCycle.State.Present) rp.TakeBossHit(ram); // 同一次冲撞碰到第二个碰撞体：不重复计
            Check(rp.AllyRams == counted, "T32 one ram counted twice");
            yield return Wait(0.6f);
            if (dog == null || rp == null) break;
        }
        yield return RedPenWeakPoint(rp, c, "ally rams");

        // 击败
        rp.DebugSetBodyHealth(1);
        rp.TakeBossHit(Hit(1, BossDamageSource.Loop, rp.transform.position));
        yield return Wait(0f, () => rp == null, 5f, "T29 boss destroyed");
        Check(pd.Phase == PageDirector.PagePhase.Turning, "T29 page did not turn after the kill (" + pd.Phase + ")");
        yield return Wait(0.5f);
        Check(GameObject.Find("RedPenMarks") == null && GameObject.Find("RedPenCap") == null, "T29 leftovers after death");
        Note("RedPenFight done");
    }


    // ================= §44 Boss 被自己打中：晕住再退场（T33） =================

    /// <summary>
    /// §44：铅笔母舰的直尺激光被反射回去打中本体 → ①这发激光照常播完（不被 Cancel）②晕住 selfHitStunDuration 秒，期间 IsAway = false、本体能受伤
    /// ③之后依次 LeaveWarning → Away。红笔老师的叉被反射回去打中笔杆同理。另查：晕住期间新的露出请求被忽略；时长设 0 时立即离场（可单独关掉）。
    /// </summary>
    public static IEnumerator SelfHitStun()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        yield return ToBoss(2);
        PencilCarrier pc = PageDirector.Instance.CurrentBoss as PencilCarrier;
        if (pc == null) { Fail("§44 page 3 boss is not PencilCarrier"); yield break; }
        BossWeakPointCycle c = pc.GetComponent<BossWeakPointCycle>();
        pc.weakPoint.forceExposeInterval = 0f; // 测试自己控制露出
        pc.turretShootInterval = 999f;
        yield return Wait(0f, () => pc.DebugFireLaser(), 15f, "§44 pencil laser ready");
        yield return Wait(0f, () => pc.Laser.Firing, 10f, "§44 pencil laser firing");
        pc.OnLaserHitBody(pc.transform.position, Vector2.up);
        yield return SelfHitFlow(pc, c, () => pc.Laser.Firing, pc.laserBeamDuration, "pencil");
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 25f, "§44 pencil back");

        // 关掉晕住（0）：立即进离场预警，和 T33 之前一样
        pc.weakPoint.selfHitStunDuration = 0f;
        yield return Wait(1.5f);
        pc.OnLaserHitBody(pc.transform.position, Vector2.up);
        Check(c.Current == BossWeakPointCycle.State.LeaveWarning, "§44 stun off: expected LeaveWarning right away, got " + c.Current);
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 25f, "§44 pencil back (stun off)");

        // 红笔老师：反射的叉打中笔杆
        PageDirector pd = PageDirector.Instance;
        pc.DebugSetBodyHealth(0);
        yield return Wait(0f, () => pd.Phase == PageDirector.PagePhase.Normal, 40f, "§44 next page");
        Check(pd.DebugSpawnBoss(BossRegistry.RedPenGraderId), "§44 DebugSpawnBoss(RedPen) failed");
        RedPenGrader rp = pd.CurrentBoss as RedPenGrader;
        if (rp == null) { Fail("§44 boss is not RedPenGrader"); yield break; }
        c = rp.GetComponent<BossWeakPointCycle>();
        rp.weakPoint.forceExposeInterval = 0f;
        yield return Wait(2.5f);
        rp.crossInterval = rp.checkInterval = rp.zeroInterval = rp.summonInterval = 0f;
        yield return Wait(0f, () => !rp.Cross.Busy && !rp.Checking, 15f, "§44 red pen idle");
        Check(rp.DebugCross(), "§44 DebugCross refused");
        yield return Wait(0f, () => rp.Cross.Inked, 5f, "§44 cross inked");
        rp.OnReflectedInk(rp, rp.transform.position, Vector2.up);
        yield return SelfHitFlow(rp, c, () => rp.Cross.Inked, rp.crossDuration, "red pen");
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 25f, "§44 red pen back");
        Note("SelfHitStun done");
    }

    static IEnumerator SelfHitFlow(PageBoss b, BossWeakPointCycle c, Func<bool> attackRunning, float attackDuration, string what)
    {
        float stun = b.weakPoint.selfHitStunDuration;
        Check(stun > 0f, "§44 selfHitStunDuration should default > 0 (" + stun + ")");
        Check(c.Current == BossWeakPointCycle.State.SelfHitStun, "§44 " + what + ": expected SelfHitStun right after the self-hit, got " + c.Current);
        Check(b.WeakPointBusy && b.SelfHitStunned && !b.IsAway, "§44 " + what + ": stun flags busy=" + b.WeakPointBusy + " stunned=" + b.SelfHitStunned + " away=" + b.IsAway);
        float t0 = Time.time;
        // ① 正在放的这一发照常播完：attackDuration 的大半时间里一直还在
        bool cancelled = false;
        yield return Wait(0f, () =>
        {
            if (Time.time - t0 >= attackDuration * 0.6f) return true;
            if (!attackRunning()) { cancelled = true; return true; }
            return false;
        }, 10f, "§44 " + what + " attack window");
        Check(!cancelled, "§44 " + what + ": attack ended " + (Time.time - t0).ToString("0.00") + "s after the self-hit (duration " + attackDuration + ")");
        // ② 晕住期间：不离场，本体照常受伤；新的露出请求忽略
        Check(c.Current == BossWeakPointCycle.State.SelfHitStun && !b.IsAway && b.CanBeHit, "§44 " + what + ": not hittable during stun (" + c.Current + ", away " + b.IsAway + ")");
        int hp = b.BodyHealth;
        int got = b.TakeBossHit(Hit(5, BossDamageSource.Bullet, b.transform.position));
        Check(got > 0 && b.BodyHealth == hp - got, "§44 " + what + ": body hit during stun applied " + got);
        c.DebugExpose();
        Check(c.Current == BossWeakPointCycle.State.SelfHitStun, "§44 " + what + ": expose request during stun was not ignored (" + c.Current + ")");
        // ③ 晕完 → LeaveWarning → Away
        yield return Wait(0f, () => c.Current != BossWeakPointCycle.State.SelfHitStun, 15f, "§44 " + what + " stun ends");
        float stunned = Time.time - t0;
        Check(stunned >= stun * 0.9f, "§44 " + what + ": stun lasted only " + stunned.ToString("0.00") + "s (want " + stun + ")");
        Check(c.Current == BossWeakPointCycle.State.LeaveWarning, "§44 " + what + ": after stun expected LeaveWarning, got " + c.Current);
        // 分开检查、带上细节：这一条在 12-09 的全量运行里失败过一次（之后单独跑 5 次、组合跑 2 次都通过，没能复现），下次失败时能看出是哪一样没清掉
        Check(!b.SelfHitStunned, "§44 " + what + ": stun flag still set after the stun (state " + c.Current + ", frame " + Time.frameCount + ")");
        GameObject leftStars = GameObject.Find("BossSelfHitStars");
        Check(leftStars == null, "§44 " + what + ": stun stars left after the stun" + (leftStars != null
            ? " (children " + leftStars.transform.childCount + ", at " + (Vector2)leftStars.transform.position + ", boss at " + (Vector2)b.transform.position + ", state " + c.Current + ", frame " + Time.frameCount + ")" : ""));
        yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Away, 10f, "§44 " + what + " away");
        Check(b.IsAway, "§44 " + what + ": IsAway false while Away");
    }

    // ================= §45 局内只选笔（T34） =================

    /// <summary>
    /// §45：开局连升 3 级：第 1 次是笔卡（PEN），第 2、3 次是普通模组（或兜底卡），全程没有 TOOL / HULL 卡；
    /// 技能 = 存档 activeSkill（局内不再覆盖）；activeShip = UFO 时受击碰撞体缩放 0.6，Rocket 时 1。
    /// </summary>
    public static IEnumerator LoadoutPenOnly()
    {
        SmokeScenarios.ResetFlags();
        SmokeScenarios.autoPick = false;
        SaveData data = SaveSystem.Data;
        ShipSave ufo = data.GetShip(RunLoadout.ShipUfo);
        SkillSave shield = data.GetSkill("Shield");
        if (ufo == null || shield == null) { Fail("§45 save has no UFO / Shield"); yield break; }
        ufo.unlocked = true;
        shield.unlocked = true;
        SaveSystem.SelectShip(RunLoadout.ShipUfo);
        SaveSystem.SelectSkill("Shield");
        yield return SmokeScenarios.Load("Main");
        RunManager rm = RunManager.Instance;
        if (rm == null) { Fail("§45 no RunManager"); yield break; }
        SkillManager sm = UnityEngine.Object.FindAnyObjectByType<SkillManager>();
        float want = rm.shipTraits.ufoHitboxScale;
        Check(rm.Stats.hullTrait == RunLoadout.ShipUfo, "§45 hullTrait should be the menu ship UFO, got " + rm.Stats.hullTrait);
        Check(Mathf.Abs(rm.Stats.hitboxScale - want) < 1e-3f && Mathf.Abs(want - 0.6f) < 1e-3f, "§45 UFO hitboxScale " + rm.Stats.hitboxScale + " (tuning " + want + ")");
        yield return Wait(0f, () => Mathf.Abs(rm.HitboxApplied - want) < 1e-3f, 10f, "§45 UFO hitbox applied to the collider");

        for (int i = 0; i < 3; i++)
        {
            rm.DebugGainLevel();
            yield return Wait(0f, () => rm.IsChoosing, 10f, "§45 level up " + (i + 1) + " opens cards");
            RunUI ui = UnityEngine.Object.FindAnyObjectByType<RunUI>();
            IList<RunMod> cards = ui != null ? ui.CurrentChoices : null;
            if (cards == null || cards.Count == 0) { Fail("§45 no cards on level up " + (i + 1)); yield break; }
            string ids = "";
            foreach (RunMod m in cards)
            {
                ids += m.id + " ";
                Check(!m.id.StartsWith("tool_") && !m.id.StartsWith("hull_") && m.slotLabel != "TOOL" && m.slotLabel != "HULL", "§45 TOOL / HULL card " + m.id + " on level up " + (i + 1));
                if (i == 0) Check(m.slotLabel == "PEN" && m.id.StartsWith("pen_"), "§45 first level up has a non-pen card " + m.id);
                else Check(m.slotLabel != "PEN", "§45 pen card again on level up " + (i + 1) + ": " + m.id);
            }
            Check(i == 0 ? rm.CurrentSlot == LoadoutSlot.Pen : !rm.CurrentSlot.HasValue, "§45 level up " + (i + 1) + " slot " + rm.CurrentSlot);
            Note("level up " + (i + 1) + ": " + ids);
            ui.PickIndex(0);
            yield return Wait(0f, () => !rm.IsChoosing, 10f, "§45 card " + (i + 1) + " picked");
            yield return SmokeScenarios.WaitReal(0.1f);
        }
        Check(rm.Stats.penChosen && rm.Stats.pen != PenType.Pencil, "§45 the first pick did not set the pen (" + rm.Stats.pen + ")");
        Check(sm != null && sm.ActiveSkillName == "Shield", "§45 skill should stay the menu skill Shield, got " + (sm != null ? sm.ActiveSkillName : "no SkillManager"));
        Check(rm.LoadoutText().Contains(RunLoadout.ShipLabel(RunLoadout.ShipUfo)), "§45 loadout text has no ship: " + rm.LoadoutText());

        // Rocket：不缩放
        SaveSystem.SelectShip("Rocket");
        yield return SmokeScenarios.Load("Main");
        rm = RunManager.Instance;
        Check(rm != null && rm.Stats.hullTrait == "Rocket" && Mathf.Abs(rm.Stats.hitboxScale - 1f) < 1e-4f, "§45 Rocket: hullTrait " + (rm != null ? rm.Stats.hullTrait + " scale " + rm.Stats.hitboxScale : "-"));
        yield return Wait(0.5f);
        Check(rm != null && Mathf.Abs(rm.HitboxApplied - 1f) < 1e-4f, "§45 Rocket hitbox applied " + (rm != null ? rm.HitboxApplied : 0f));
        SmokeScenarios.autoPick = true;
        Note("LoadoutPenOnly done");
    }

    // ================= §46 辣条 =================

    static List<Vector2> Square(Vector2 c, float half)
    {
        return new List<Vector2> { c + new Vector2(-half, -half), c + new Vector2(half, -half), c + new Vector2(half, half), c + new Vector2(-half, half) };
    }

    /// <summary>§46：辣条不反弹子弹；圈住的敌人倒戈且不掉血、不给钱；超出名额的照常扣血；Boss 部位照常掉血；倒戈模组需要辣条。</summary>
    public static IEnumerator SpicyStrip()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        RunManager rm = RunManager.Instance;
        InkSystem ink = InkSystem.Instance;
        if (gc == null || rm == null || ink == null) { Fail("§46 no GameController / RunManager / InkSystem"); yield break; }
        gc.SpawningEnabled = false;
        if (TeacherPatrol.Instance != null) TeacherPatrol.Instance.SetEnabled(false);
        rm.Stats.pen = PenType.SpicyStrip;
        yield return SmokeScenarios.WaitReal(0.3f);
        foreach (BasicEnemy e in SmokeScenarios.Enemies()) UnityEngine.Object.Destroy(e.gameObject);
        yield return null;
        Rect a = EnemyDropIn.PlayArea();
        Vector2 mid = a.center;

        // ① 墨线不反弹子弹
        InkStroke s = InkStroke.Create(ink, new Vector2(a.xMin + 0.5f, mid.y));
        s.AddPoint(new Vector2(mid.x, mid.y));
        s.AddPoint(new Vector2(a.xMax - 0.5f, mid.y));
        s.Finish(10f, 0.5f);
        Check(s.GetComponent<SpicyStripPenEffect>() != null, "§46 stroke has no SpicyStripPenEffect");
        Check(!s.ReflectsRaycasts, "§46 spicy stroke reflects raycasts");
        GameObject shooter = Prefab("BallShooter") ?? gc.enemyList[0];
        BasicShooter bs = shooter != null ? shooter.GetComponent<BasicShooter>() : null;
        if (bs == null || bs.bullet == null) Fail("§46 no shooter bullet prefab");
        else
        {
            GameObject bgo = ObjectPool.Spawn(bs.bullet, new Vector3(mid.x, mid.y + 1.2f, 0f), Quaternion.identity);
            BasicBullet b = bgo != null ? bgo.GetComponent<BasicBullet>() : null;
            if (b == null) Fail("§46 bullet has no BasicBullet");
            else
            {
                b.LaunchStraight(Vector2.down, 1f);
                bool reflected = false;
                yield return Wait(0f, () => { if (b.IsReflected) reflected = true; return reflected || !b.gameObject.activeInHierarchy || b.transform.position.y < mid.y - 0.5f; }, 5f, "§46 bullet crosses the spicy line");
                Check(!reflected, "§46 bullet bounced off the spicy line");
                if (b.gameObject.activeInHierarchy) b.Die();
            }
        }
        if (s != null) UnityEngine.Object.Destroy(s.gameObject);
        yield return null;

        GameObject prefab = Prefab("BallShooter") ?? gc.enemyList[0];
        // ② 一个 3 血敌人：倒戈、血量不变
        GameObject go1 = SmokeScenarios.SpawnNoDrop(prefab, mid);
        BasicEnemy e1 = go1 != null ? go1.GetComponent<BasicEnemy>() : null;
        if (e1 == null) { Fail("§46 spawn failed"); yield break; }
        e1.health = 3;
        yield return Wait(0.3f);
        ink.DebugResolveLoop(Square(e1.transform.position, 0.8f));
        yield return null;
        Check(e1 != null && e1.IsAlly, "§46 a looped enemy did not turn");
        Check(e1 != null && e1.health == 3, "§46 turned enemy lost HP: " + (e1 != null ? e1.health : -1));
        if (e1 != null) UnityEngine.Object.Destroy(e1.gameObject);
        yield return null;

        // ③ 上限 4，圈住 6 个：4 个倒戈不掉血，2 个掉 loopDamage，只有这 2 个给钱
        rm.Stats.flipCap = 4;
        List<BasicEnemy> six = new List<BasicEnemy>();
        for (int i = 0; i < 6; i++)
        {
            Vector2 p = new Vector2(Mathf.Lerp(a.xMin + 0.8f, a.xMax - 0.8f, (i + 0.5f) / 6f), a.yMax - 0.8f);
            GameObject go = SmokeScenarios.SpawnNoDrop(prefab, p);
            BasicEnemy e = go != null ? go.GetComponent<BasicEnemy>() : null;
            if (e != null) { e.health = 10; six.Add(e); }
        }
        yield return Wait(0.3f);
        if (six.Count != 6) Fail("§46 spawned " + six.Count + " of 6");
        int moneyOfHurt = 0;
        int wallet = gc.Wallet;
        ink.DebugResolveLoop(new List<Vector2> { new Vector2(a.xMin, a.yMin), new Vector2(a.xMax, a.yMin), new Vector2(a.xMax, a.yMax), new Vector2(a.xMin, a.yMax) });
        int turned = 0, hurt = 0;
        foreach (BasicEnemy e in six)
        {
            if (e == null) continue;
            if (e.IsAlly) { turned++; Check(e.health == 10, "§46 turned enemy lost HP: " + e.health); }
            else { hurt++; moneyOfHurt += e.money; Check(e.health == 10 - ink.loopDamage, "§46 non-turned enemy HP " + e.health + " (want " + (10 - ink.loopDamage) + ")"); }
        }
        Check(turned == 4 && hurt == 2, "§46 cap 4 with 6 looped: turned " + turned + ", hurt " + hurt);
        Check(gc.Wallet - wallet == moneyOfHurt, "§46 loop money " + (gc.Wallet - wallet) + " (want " + moneyOfHurt + ", turned ones give none)");
        foreach (BasicEnemy e in six) if (e != null) UnityEngine.Object.Destroy(e.gameObject);
        yield return null;

        // ⑤ 倒戈模组需要辣条
        string[] allyMods = { RunModLibrary.RedInk, RunModLibrary.WholeClass, RunModLibrary.Overtime, RunModLibrary.StudyGroup, RunModLibrary.LeakyPen };
        RunStats plain = new RunStats();
        plain.pen = PenType.Pencil;
        List<RunMod> draw = RunModLibrary.Draw(plain, 999, new System.Random(1));
        foreach (RunMod m in draw) Check(Array.IndexOf(allyMods, m.id) < 0, "§46 ally mod " + m.id + " drawable without Spicy Strip");
        RunStats spicy = new RunStats();
        spicy.pen = PenType.SpicyStrip;
        draw = RunModLibrary.Draw(spicy, 999, new System.Random(1));
        foreach (string id in allyMods)
        {
            bool found = false;
            foreach (RunMod m in draw) if (m.id == id) { found = true; break; }
            Check(found, "§46 ally mod " + id + " not drawable with Spicy Strip");
        }
#pragma warning disable 618
        Check(RunModLibrary.Get(RunModLibrary.GraffitiTurn) == null, "§46 Graffiti Turn mod still exists");
#pragma warning restore 618
        Check(RunLoadout.Options(LoadoutSlot.Pen, rm.loadout).Count == 4, "§46 pen slot should offer 4 cards");

        // ④ Boss 部位被圈照常掉血
        yield return ToBoss(1);
        Inkling boss = PageDirector.Instance.CurrentBoss as Inkling;
        if (boss == null) { Fail("§46 page 2 boss is not Inkling"); yield break; }
        InklingTentacle t = null;
        foreach (InklingTentacle x in boss.Tentacles) if (x != null && x.CanBeHit) { t = x; break; }
        if (t == null) { Fail("§46 no hittable tentacle"); yield break; }
        int before = t.Health;
        ink.DebugResolveLoop(Square(t.AimTransform.position, 0.6f));
        Check(t.Health < before, "§46 looped tentacle took no damage (" + before + " -> " + t.Health + ")");
        gc.SpawningEnabled = true;
        Note("SpicyStrip done");
    }

    // ================= §47 出生点离边缘留白 =================

    static float EdgeDistance(Rect raw, Vector2 p)
    {
        return Mathf.Min(Mathf.Min(p.x - raw.xMin, raw.xMax - p.x), Mathf.Min(p.y - raw.yMin, raw.yMax - p.y));
    }

    /// <summary>§47：随机落点、Boss 召唤（贴角的首选落点）、正常刷怪的出生点都离可玩区域边缘至少 spawnEdgeMargin。</summary>
    public static IEnumerator SpawnMargin()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        if (gc == null) { Fail("§47 no GameController"); yield break; }
        if (TeacherPatrol.Instance != null) TeacherPatrol.Instance.SetEnabled(false);
        DropInSettings s = EnemyDropIn.Settings;
        float margin = Mathf.Max(s.areaInset, s.spawnEdgeMargin) - 1e-3f;
        Check(s.spawnEdgeMargin >= 1.2f - 1e-4f, "§47 spawnEdgeMargin default " + s.spawnEdgeMargin);
        Rect raw = EnemyDropIn.RawArea();

        // ① 随机落点
        float worst = float.MaxValue;
        for (int i = 0; i < 500; i++) worst = Mathf.Min(worst, EdgeDistance(raw, EnemyDropIn.PickLanding(null)));
        Check(worst >= margin, "§47 random landing " + worst.ToString("0.00") + " from the edge (want >= " + margin.ToString("0.00") + ")");

        // ② 首选落点贴边 / 在外面（Boss 召唤、旧落点）：修正到留白之内
        gc.SpawningEnabled = false;
        yield return SmokeScenarios.WaitReal(0.3f);
        foreach (BasicEnemy e in SmokeScenarios.Enemies()) UnityEngine.Object.Destroy(e.gameObject);
        yield return null;
        GameObject prefab = Prefab("Dog") ?? gc.enemyList[0];
        Vector2[] prefs =
        {
            new Vector2(raw.xMin, raw.yMax), new Vector2(raw.xMax, raw.yMax), new Vector2(raw.xMin, raw.yMin), new Vector2(raw.xMax, raw.yMin),
            new Vector2(raw.xMin - 3f, raw.center.y), new Vector2(raw.center.x, raw.yMax + 3f), new Vector2(raw.xMax - 0.1f, raw.center.y),
        };
        foreach (Vector2 p in prefs)
        {
            GameObject go = EnemyDropIn.Spawn(prefab, p, p);
            if (go == null) { Fail("§47 spawn failed at " + p); continue; }
            float d = EdgeDistance(raw, go.transform.position);
            Check(d >= margin, "§47 preferred landing " + p + " -> " + (Vector2)go.transform.position + " is " + d.ToString("0.00") + " from the edge");
        }
        yield return Wait(1.5f);
        foreach (BasicEnemy e in SmokeScenarios.Enemies()) UnityEngine.Object.Destroy(e.gameObject);
        yield return null;

        // ③ 正常刷怪：记下每只敌人降落时的位置
        HashSet<int> seen = new HashSet<int>();
        int bad = 0;
        // 刷快一点，25 秒内看足够多的出生点。要改调参面板（F9）上的倍率：TuningPanel 每帧把自己的倍率写回 GameController，
        // 直接设 gc.SpawnIntervalMultiplier 下一帧就被改回 1
        TuningPanel tuning = UnityEngine.Object.FindAnyObjectByType<TuningPanel>();
        if (tuning != null) tuning.spawnIntervalMultiplier = 0.15f;
        gc.SpawnIntervalMultiplier = 0.15f;
        gc.SpawningEnabled = true;
        float until = Time.time + 25f;
        float realEnd = Time.realtimeSinceStartup + 40f;
        while (Time.time < until && Time.realtimeSinceStartup < realEnd && seen.Count < 40)
        {
            // 降落中的敌人不在 TargetService 里（脚本被禁用），所以直接找 EnemyDropIn 组件；FadeScale 方式下它就在落点
            foreach (EnemyDropIn d in UnityEngine.Object.FindObjectsByType<EnemyDropIn>(FindObjectsSortMode.None))
            {
                if (d == null || !seen.Add(d.gameObject.GetInstanceID())) continue;
                float dist = EdgeDistance(raw, d.transform.position);
                if (dist < margin) { bad++; Fail("§47 " + d.name + " spawned " + dist.ToString("0.00") + " from the edge at " + (Vector2)d.transform.position); }
            }
            foreach (BasicEnemy e in SmokeScenarios.Enemies())
                if (e != null && seen.Contains(e.gameObject.GetInstanceID())) UnityEngine.Object.Destroy(e.gameObject); // 看过的落地就移除，免得场上敌人上限挡住刷怪
            SmokeScenarios.Tick(); // 无敌 + 加速（和 Wait 一样；手写的循环不调就没有无敌）
            yield return null;
        }
        if (tuning != null) tuning.spawnIntervalMultiplier = 1f;
        gc.SpawnIntervalMultiplier = 1f;
        Check(seen.Count >= 5, "§47 only " + seen.Count + " enemies spawned in 25s");
        Note("SpawnMargin: " + seen.Count + " spawns checked, worst random " + worst.ToString("0.00") + ", bad " + bad);
    }

    // ================= §48 Boss 移动方式轮换 =================

    /// <summary>§48：四个 Boss 各跑一段（轮换间隔调短）：位置始终在活动范围内（墨水瓶、铅笔在上半区），移动方式至少换过一次，弱点流程照常走完。</summary>
    public static IEnumerator BossMoveVariety()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        PageDirector pd = PageDirector.Instance;
        if (gc == null || pd == null) { Fail("§48 no GameController / PageDirector"); yield break; }
        gc.SpawningEnabled = false;
        if (TeacherPatrol.Instance != null) TeacherPatrol.Instance.SetEnabled(false);
        yield return Wait(0f, () => pd.Phase == PageDirector.PagePhase.Normal, 30f, "§48 normal phase");
        Rect area = EnemyDropIn.RawArea();
        string[] ids = { BossRegistry.EraserKingId, BossRegistry.InklingId, BossRegistry.PencilCarrierId, BossRegistry.RedPenGraderId };
        foreach (string id in ids)
        {
            if (!pd.DebugSpawnBoss(id)) { Fail("§48 cannot spawn " + id); continue; }
            PageBoss b = pd.CurrentBoss;
            BossWeakPointCycle c = b != null ? b.GetComponent<BossWeakPointCycle>() : null;
            if (b == null || c == null) { Fail("§48 " + id + " has no boss / weak point cycle"); continue; }
            // 入场结束前就调短（第一次计时在入场结束后才开始）
            b.moveVariety.enabled = true;
            b.moveVariety.minDuration = 1.5f;
            b.moveVariety.maxDuration = 2.5f;
            yield return Wait(0f, () => c.Current == BossWeakPointCycle.State.Present, 20f, "§48 " + id + " present");
            yield return Wait(2.5f); // 入场
            if (b == null) { Fail("§48 " + id + " gone after entry"); continue; }
            bool upperHalf = id == BossRegistry.InklingId || id == BossRegistry.PencilCarrierId;
            float worstOut = 0f, lowest = float.MaxValue;
            float until = Time.time + 16f;
            float realEnd = Time.realtimeSinceStartup + 40f;
            while (b != null && !b.IsDead && Time.time < until && Time.realtimeSinceStartup < realEnd)
            {
                if (c.Current == BossWeakPointCycle.State.Present)
                {
                    Vector2 p = b.transform.position;
                    float outX = Mathf.Max(area.xMin - p.x, p.x - area.xMax, 0f);
                    float outY = Mathf.Max(area.yMin - p.y, p.y - area.yMax, 0f);
                    worstOut = Mathf.Max(worstOut, Mathf.Max(outX, outY));
                    lowest = Mathf.Min(lowest, p.y);
                }
                SmokeScenarios.Tick(); // 无敌 + 加速：不调的话玩家 16 秒没有无敌，会被 Boss 打死，之后 PageDirector 停止、后面的 Boss 生成不了
                yield return null;
            }
            if (b == null || b.IsDead) { Fail("§48 " + id + " died / vanished while moving"); continue; }
            Check(worstOut <= 0.05f, "§48 " + id + " left the play area by " + worstOut.ToString("0.00"));
            if (upperHalf) Check(lowest >= area.center.y, "§48 " + id + " went down to y " + lowest.ToString("0.00") + " (below the middle " + area.center.y + ")");
            Check(b.MoveModeSwitches >= 1, "§48 " + id + " never switched move mode (now " + b.MoveModeName + ")");
            Note(id + ": switches " + b.MoveModeSwitches + ", mode " + b.MoveModeName + ", lowest y " + lowest.ToString("0.00"));

            // 弱点流程照常走完：露出 → 离场 → 超时 → 回场 → Present
            c.DebugExpose();
            yield return Wait(0f, () => c.Current != BossWeakPointCycle.State.Present, 15f, "§48 " + id + " starts leaving");
            yield return Wait(0f, () => b == null || c.Current == BossWeakPointCycle.State.Present, 60f, "§48 " + id + " weak point flow finishes");
            if (b == null) { Fail("§48 " + id + " vanished in the weak point flow"); continue; }
            Vector2 back = b.transform.position;
            Check(area.Contains(back), "§48 " + id + " returned outside the play area at " + back);
            int before = b.MoveModeSwitches;
            yield return Wait(8f);
            Check(b != null && b.MoveModeSwitches > before, "§48 " + id + " move mode stopped switching after the weak point flow");
        }
        gc.SpawningEnabled = true;
        Note("BossMoveVariety done");
    }

    // ================= T30 第 4 页敌人 =================

    /// <summary>T30：开关默认开（12-11，第 37 条）；关掉时各页刷怪表里两种敌人权重为 0；打开后只有第 4 页多出它们，其他规则一条不变。</summary>
    public static IEnumerator Page4EnemySwitch()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        Check(Page4Options.Enemies, "T30 switch is off by default (should be on since 12-11)");
        GameController gc = TargetService.GameController;
        PageDirector pd = PageDirector.Instance;
        for (int page = 0; page < pd.PageCount; page++)
        {
            PageConfig cfg = new PageConfig();
            Page4Options.Enemies = false;
            SpawnSettings off = cfg.BuildSpawnSettings(gc.spawnSettings, page);
            Page4Options.Enemies = true; // 恢复默认（开）
            SpawnSettings on = cfg.BuildSpawnSettings(gc.spawnSettings, page);
            foreach (GameObject p in gc.enemyList)
            {
                if (p == null) continue;
                bool isNew = Array.IndexOf(Page4Enemies.Names, p.name) >= 0;
                EnemySpawnRule a = off.GetRule(p.name), b = on.GetRule(p.name);
                if (isNew) Check(a.weight == 0f && (b.weight > 0f) == (page == 3), "T30 page " + (page + 1) + " " + p.name + " weight off " + a.weight + " on " + b.weight);
                else Check(a.weight == b.weight && a.unlockTime == b.unlockTime, "T30 switch changes " + p.name + " on page " + (page + 1));
            }
        }
        foreach (string n in Page4Enemies.Names)
        {
            Check(Prefab(n) != null, "T30 " + n + " not in the enemy list (debug panel)");
            Check(Loc.Get("codex." + n + ".name", "") != "", "T30 no codex name for " + n);
        }
        Note("Page4EnemySwitch done");
    }

    // ================= P48 倒戈敌人给钱（12-11） =================

    /// <summary>
    /// PLAYTEST 第 48 条：辣条圈住的敌人倒戈那一刻不给钱；倒戈结束墨水爆开消失时每只给一次 money（和普通敌人一样），之后不再给。
    /// 课本骑士护盾碎掉那种提前爆开（BreakAndBurst）也给一次。
    /// </summary>
    public static IEnumerator AllyCoins()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        RunManager rm = RunManager.Instance;
        InkSystem ink = InkSystem.Instance;
        if (gc == null || rm == null || ink == null) { Fail("P48 no GameController / RunManager / InkSystem"); yield break; }
        gc.SpawningEnabled = false;
        if (TeacherPatrol.Instance != null) TeacherPatrol.Instance.SetEnabled(false);
        rm.Stats.pen = PenType.SpicyStrip;
        rm.Stats.flipCap = 4;
        rm.Stats.flipDuration = 2f;
        yield return SmokeScenarios.WaitReal(0.3f);
        foreach (BasicEnemy e in SmokeScenarios.Enemies()) UnityEngine.Object.Destroy(e.gameObject);
        yield return null;

        Rect a = EnemyDropIn.PlayArea();
        GameObject prefab = Prefab("BallShooter") ?? gc.enemyList[0];
        List<BasicEnemy> turned = new List<BasicEnemy>();
        for (int i = 0; i < 3; i++)
        {
            // 彼此相距大于爆开半径，场上没有原阵营敌人，倒戈的不开火
            Vector2 p = new Vector2(Mathf.Lerp(a.xMin + 1f, a.xMax - 1f, i / 2f), a.yMax - 0.8f);
            GameObject go = SmokeScenarios.SpawnNoDrop(prefab, p);
            BasicEnemy e = go != null ? go.GetComponent<BasicEnemy>() : null;
            if (e != null) { e.health = 50; e.money = 7 + i; turned.Add(e); }
        }
        if (turned.Count != 3) { Fail("P48 spawned " + turned.Count + " of 3"); yield break; }
        yield return Wait(0.3f);
        int wallet = gc.Wallet;
        ink.DebugResolveLoop(new List<Vector2> { new Vector2(a.xMin, a.yMin), new Vector2(a.xMax, a.yMin), new Vector2(a.xMax, a.yMax), new Vector2(a.xMin, a.yMax) });
        yield return null;
        foreach (BasicEnemy e in turned) Check(e != null && e.IsAlly, "P48 looped enemy did not turn");
        Check(gc.Wallet == wallet, "P48 turning paid coins at turn time (" + wallet + " -> " + gc.Wallet + ")");

        // 第三只提前爆开（同课本骑士护盾碎掉）：马上给它那一份
        BasicEnemy early = turned[2];
        EnemyFaction ef = early.GetComponent<EnemyFaction>();
        if (ef == null) { Fail("P48 no EnemyFaction on a turned enemy"); yield break; }
        ef.BreakAndBurst();
        Check(gc.Wallet - wallet == early.money, "P48 early burst paid " + (gc.Wallet - wallet) + " (want " + early.money + ")");
        ef.BreakAndBurst(); // 再调一次不重复给
        Check(gc.Wallet - wallet == early.money, "P48 second BreakAndBurst paid again (" + (gc.Wallet - wallet) + ")");

        int expect = turned[0].money + turned[1].money + early.money;
        yield return Wait(0f, () => (turned[0] == null || turned[0].IsDead) && (turned[1] == null || turned[1].IsDead), 8f, "P48 allies burst");
        Check(gc.Wallet - wallet == expect, "P48 bursting allies paid " + (gc.Wallet - wallet) + " in total (want " + expect + ")");
        yield return Wait(1f);
        Check(gc.Wallet - wallet == expect, "P48 coins changed after the burst: " + (gc.Wallet - wallet) + " (want " + expect + ")");
        rm.Stats.flipDuration = new RunStats().flipDuration;
        gc.SpawningEnabled = true;
        Note("AllyCoins done");
    }

    // ================= P54 倒戈名额满：挤掉最早倒戈的（12-11） =================

    /// <summary>
    /// PLAYTEST 第 54 条：名额（4）满时，辣条再圈新敌人，按倒戈先后挤掉最早倒戈的（墨水爆开、给一次金币、消失），新圈的倒戈、不掉血、不给画圈金币。
    /// </summary>
    public static IEnumerator AllyCapReplace()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        RunManager rm = RunManager.Instance;
        InkSystem ink = InkSystem.Instance;
        if (gc == null || rm == null || ink == null) { Fail("P54 no GameController / RunManager / InkSystem"); yield break; }
        gc.SpawningEnabled = false;
        if (TeacherPatrol.Instance != null) TeacherPatrol.Instance.SetEnabled(false);
        rm.Stats.pen = PenType.SpicyStrip;
        rm.Stats.flipCap = 4;
        rm.Stats.flipDuration = 60f; // 测试期间不会自己到时
        yield return SmokeScenarios.WaitReal(0.3f);
        foreach (BasicEnemy e in SmokeScenarios.Enemies()) UnityEngine.Object.Destroy(e.gameObject);
        yield return null;

        Rect a = EnemyDropIn.PlayArea();
        GameObject prefab = Prefab("BallShooter") ?? gc.enemyList[0];
        // 上排 4 只依次单独圈（倒戈先后 = 0,1,2,3），彼此相距大于爆开半径
        List<BasicEnemy> old = new List<BasicEnemy>();
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = new Vector2(Mathf.Lerp(a.xMin + 1f, a.xMax - 1f, i / 3f), a.yMax - 0.8f);
            GameObject go = SmokeScenarios.SpawnNoDrop(prefab, p);
            BasicEnemy e = go != null ? go.GetComponent<BasicEnemy>() : null;
            if (e == null) { Fail("P54 spawn failed"); yield break; }
            e.health = 50; e.money = 10 + i;
            NoFire(e);
            old.Add(e);
        }
        yield return Wait(0.3f);
        foreach (BasicEnemy e in old)
        {
            ink.DebugResolveLoop(Square(e.transform.position, 0.6f));
            yield return null;
            Check(e != null && e.IsAlly, "P54 old enemy did not turn");
        }

        // 下排 2 只一起圈：挤掉最早的两只（old[0]、old[1]），它们各给一次金币；新的两只倒戈、不掉血
        List<BasicEnemy> fresh = new List<BasicEnemy>();
        for (int i = 0; i < 2; i++)
        {
            Vector2 p = new Vector2(Mathf.Lerp(a.xMin + 2f, a.xMax - 2f, i), a.yMin + 1.2f);
            GameObject go = SmokeScenarios.SpawnNoDrop(prefab, p);
            BasicEnemy e = go != null ? go.GetComponent<BasicEnemy>() : null;
            if (e == null) { Fail("P54 spawn failed"); yield break; }
            e.health = 50; e.money = 3;
            NoFire(e);
            fresh.Add(e);
        }
        yield return Wait(0.3f);
        int wallet = gc.Wallet;
        int expect = old[0].money + old[1].money;
        ink.DebugResolveLoop(new List<Vector2> { new Vector2(a.xMin, a.yMin), new Vector2(a.xMax, a.yMin), new Vector2(a.xMax, a.yMin + 2.4f), new Vector2(a.xMin, a.yMin + 2.4f) });
        Check(old[0] == null || old[0].IsDead, "P54 earliest ally was not replaced");
        Check(old[1] == null || old[1].IsDead, "P54 second earliest ally was not replaced");
        Check(old[2] != null && !old[2].IsDead && old[2].IsAlly, "P54 third ally should stay turned");
        Check(old[3] != null && !old[3].IsDead && old[3].IsAlly, "P54 newest old ally should stay turned");
        foreach (BasicEnemy e in fresh)
        {
            Check(e != null && e.IsAlly, "P54 new looped enemy did not turn with the cap full");
            Check(e != null && e.health == 50, "P54 new ally lost HP: " + (e != null ? e.health : -1));
        }
        Check(gc.Wallet - wallet == expect, "P54 replacing paid " + (gc.Wallet - wallet) + " (want " + expect + ": once per replaced ally, nothing for the new ones)");
        yield return null;
        int allies = 0;
        foreach (EnemyFaction f in UnityEngine.Object.FindObjectsByType<EnemyFaction>(FindObjectsSortMode.None))
            if (f.enabled && f.Remaining > 0f) allies++;
        Check(allies == 4, "P54 allies after replacing: " + allies + " (want 4)");

        // 再圈一只：挤掉剩下最早的 old[2]
        GameObject go2 = SmokeScenarios.SpawnNoDrop(prefab, new Vector2(a.center.x, a.center.y));
        BasicEnemy one = go2 != null ? go2.GetComponent<BasicEnemy>() : null;
        if (one == null) { Fail("P54 spawn failed"); yield break; }
        one.health = 50;
        NoFire(one);
        yield return Wait(0.3f);
        wallet = gc.Wallet;
        int m2 = old[2].money;
        ink.DebugResolveLoop(Square(one.transform.position, 0.6f));
        Check(one.IsAlly, "P54 single new enemy did not turn");
        Check(old[2] == null || old[2].IsDead, "P54 next earliest ally was not replaced");
        Check(old[3] != null && !old[3].IsDead && old[3].IsAlly, "P54 newer ally was replaced out of order");
        Check(gc.Wallet - wallet == m2, "P54 second replace paid " + (gc.Wallet - wallet) + " (want " + m2 + ")");
        yield return Wait(0.5f);
        Check(gc.Wallet - wallet == m2, "P54 coins changed after replacing: " + (gc.Wallet - wallet));

        foreach (BasicEnemy e in SmokeScenarios.Enemies()) if (e != null) UnityEngine.Object.Destroy(e.gameObject);
        rm.Stats.flipDuration = new RunStats().flipDuration;
        gc.SpawningEnabled = true;
        Note("AllyCapReplace done");
    }

    /// <summary>不让这只射手开火（流弹打中别的敌人会给钱，干扰金币检查）。</summary>
    static void NoFire(BasicEnemy e)
    {
        BasicShooter s = e as BasicShooter;
        if (s != null) s.shootTime = 9999f;
    }

    // ================= P37 第 4 页默认内容（12-11） =================

    /// <summary>
    /// PLAYTEST 第 37 条：新开一局不碰任何开关，第 4 页 Boss 是红笔阅卷老师，刷怪表里有涂改带小车和选择题方框，
    /// 图鉴列出它们；调试面板的两个开关仍然能关掉、再打开。
    /// </summary>
    public static IEnumerator Page4Defaults()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        Check(Page4Options.RedPenBoss, "P37 red pen boss is not on by default");
        Check(Page4Options.Enemies, "P37 page 4 enemies are not on by default");
        PageDirector pd = PageDirector.Instance;
        Check(pd != null && !pd.useRedPenBoss && !pd.usePage4Enemies, "P37 PageDirector force-on fields should stay off (defaults come from Page4Options)");
        GameController gc = TargetService.GameController;
        SpawnSettings p4 = new PageConfig().BuildSpawnSettings(gc.spawnSettings, 3);
        foreach (string n in Page4Enemies.Names)
        {
            Check(p4.GetRule(n).weight > 0f, "P37 page 4 spawn weight of " + n + " is " + p4.GetRule(n).weight);
            bool listed = false;
            foreach (CodexData.Entry e in CodexData.Entries(CodexData.Category.Enemies)) if (e.key == n) listed = true;
            Check(listed, "P37 codex does not list " + n);
        }
        bool redListed = false;
        foreach (CodexData.Entry e in CodexData.Entries(CodexData.Category.Enemies)) if (e.key == "Boss:RedPenGrader") redListed = true;
        Check(redListed, "P37 codex does not list the Red Pen Teacher");

        // 调试面板的两个开关：关掉、再打开
        Page4Options.RedPenBoss = false;
        Page4Options.Enemies = false;
        Check(!Page4Options.RedPenBoss && !Page4Options.Enemies, "P37 debug switches cannot turn the page 4 content off");
        Check(new PageConfig().BuildSpawnSettings(gc.spawnSettings, 3).GetRule(Page4Enemies.Names[0]).weight == 0f, "P37 page 4 enemies still spawn with the switch off");
        Page4Options.RedPenBoss = true;
        Page4Options.Enemies = true;
        Check(Page4Options.RedPenBoss && Page4Options.Enemies, "P37 debug switches cannot turn the page 4 content back on");

        yield return ToBoss(3);
        PageBoss got = PageDirector.Instance.CurrentBoss;
        Check(got is RedPenGrader, "P37 page 4 boss by default is " + got);
        Note("Page4Defaults done");
    }

    static EnemyTapeRacer SpawnRacer(Vector2 at)
    {
        return SmokeScenarios.SpawnNoDrop(Prefab(Page4Enemies.RacerName), at).GetComponent<EnemyTapeRacer>();
    }

    /// <summary>T30：小车预警 → 直线开 → 留带子 → 倒戈掉头 → 被打死；选择题一真三假 → 倒戈四颗真 → 被打死；每种精英词缀都生成一次。</summary>
    public static IEnumerator Page4EnemyFight()
    {
        SmokeScenarios.ResetFlags();
        yield return SmokeScenarios.Load("Main");
        GameController gc = TargetService.GameController;
        gc.SpawningEnabled = false;
        yield return Wait(0.5f);
        foreach (BasicEnemy e in SmokeScenarios.Enemies()) e.Vanish();
        Rect area = EnemyDropIn.PlayArea();

        EnemyTapeRacer r = SpawnRacer(new Vector2(area.xMin + 1f, area.yMax - 1f));
        r.health = 50;
        yield return Wait(0f, () => r.Telegraphing, 5f, "T30 racer telegraph");
        Vector2 dir = r.RunDirection;
        yield return Wait(0f, () => r.Driving, 5f, "T30 racer drives");
        Check(r.RunDirection == dir, "T30 racer changed direction after the telegraph");
        yield return Wait(0.5f);
        Check(TapeTrail.Count > 0, "T30 no tape trail");
        if (r.Driving)
        {
            dir = r.RunDirection;
            EnemyFaction.Flip(r, 30f);
            yield return null;
            yield return null;
            Check(Vector2.Dot(r.RunDirection, dir) < 0f, "T30 turned racer did not turn around");
        }
        else Fail("T30 racer already stopped");
        yield return Wait(3f);
        r.health = 1;
        r.Hurt(1);
        yield return Wait(0f, () => r == null, 3f, "T30 racer dies");

        EnemyMultipleChoice m = SmokeScenarios.SpawnNoDrop(Prefab(Page4Enemies.ChoiceName), new Vector2(area.center.x, area.yMax - 1f)).GetComponent<EnemyMultipleChoice>();
        m.health = 50;
        yield return Wait(0f, () => m.Volleys == 1, 10f, "T30 first volley");
        Check(FakeBullets.Flying == 3 && CountFrom(m.gameObject) == 1, "T30 volley: " + CountFrom(m.gameObject) + " real, " + FakeBullets.Flying + " fake");
        yield return Wait(0f, () => FakeBullets.Flying == 0, 12f, "T30 fake bullets go away");
        BasicEnemy target = SmokeScenarios.SpawnNoDrop(Prefab(Page4Enemies.ChoiceName), new Vector2(area.xMin + 1f, area.yMin + 1f)).GetComponent<BasicEnemy>();
        target.health = 50;
        EnemyFaction.Flip(m, 30f);
        ((EnemyMultipleChoice)target).shootTime = 999f;
        int v = m.Volleys;
        yield return Wait(0f, () => m.Volleys > v, 10f, "T30 ally volley");
        Check(CountFrom(m.gameObject) == 4, "T30 ally volley: " + CountFrom(m.gameObject) + " real");
        foreach (BasicEnemy e in SmokeScenarios.Enemies()) { e.health = 1; e.Hurt(1); }
        yield return Wait(0f, () => m == null && target == null, 3f, "T30 choices die");

        // 墨线：假子弹碰到就散掉、线还在；涂改带碰到整笔擦掉
        InkStroke stroke = null;
        DebugSteer.Active = true;
        try
        {
            DebugSteer.Target = area.center + new Vector2(-3f, -2f);
            yield return Wait(1.5f);
            DebugSteer.PenHeld = true;
            DebugSteer.Target = area.center + new Vector2(2f, -2f);
            yield return Wait(1f);
            DebugSteer.PenHeld = false;
            DebugSteer.Target = area.center + new Vector2(5f, 2f);
            yield return Wait(0.3f);
            foreach (InkStroke s in UnityEngine.Object.FindObjectsByType<InkStroke>(FindObjectsSortMode.None))
                if (s.IsSolid && s.Points.Count > 4) stroke = s;
            if (stroke == null) Fail("T30 could not draw a test stroke");
            else
            {
                Vector2 mid = stroke.Points[stroke.Points.Count / 2];
                FakeBullets.Fire(mid + Vector2.up * 0.8f, Vector2.down * 4f);
                yield return Wait(0.35f);
                Check(FakeBullets.Flying == 0 && stroke != null, "T30 fake bullet vs ink: flying " + FakeBullets.Flying + ", stroke alive " + (stroke != null));
                TapeTrail.Add(mid, Vector2.up, 0.3f, 0.18f, 2f, true);
                yield return Wait(0.2f);
                Check(stroke != null, "T30 ally tape erased ink");
                TapeTrail.Add(mid, Vector2.up, 0.3f, 0.18f, 2f, false);
                yield return Wait(0.2f);
                Check(stroke == null, "T30 tape did not erase ink");
            }
        }
        finally { DebugSteer.Active = false; DebugSteer.PenHeld = false; }

        // 四种精英词缀各一只，倒戈一下，打死（Layered 会分裂）
        EnemyPageScaling sc = EnemyPageScaling.Instance;
        foreach (EliteAffixType a in new[] { EliteAffixType.Bold, EliteAffixType.Sketchy, EliteAffixType.Layered, EliteAffixType.Crayon })
        {
            sc.forcedAffix = a;
            SpawnRacer(area.center + Vector2.up);
            SmokeScenarios.SpawnNoDrop(Prefab(Page4Enemies.ChoiceName), area.center + Vector2.left * 3f);
            sc.forcedAffix = EliteAffixType.None;
            yield return Wait(2f);
            foreach (BasicEnemy e in SmokeScenarios.Enemies()) EnemyFaction.Flip(e, 1f);
            yield return Wait(1.5f);
            foreach (BasicEnemy e in SmokeScenarios.Enemies()) { e.health = 1; e.Hurt(1); }
            yield return Wait(1f);
            foreach (BasicEnemy e in SmokeScenarios.Enemies()) e.Vanish();
        }
        gc.SpawningEnabled = true;
        Note("Page4EnemyFight done");
    }

    static int CountFrom(GameObject shooter)
    {
        int n = 0;
        foreach (BasicBullet b in UnityEngine.Object.FindObjectsByType<BasicBullet>(FindObjectsSortMode.None))
            if (b != null && b.isActiveAndEnabled && b.Shooter == shooter) n++;
        return n;
    }
}
#endif
