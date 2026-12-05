using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 目标服务（全局单例，静态实现）：集中保存玩家、诱饵、GameController、HealthManager 的引用，
/// 取代各处每帧调用 GameObject.FindGameObjectWithTag。
///
/// 注册：PlayerController / Bait / GameController / HealthManager 在 OnEnable 注册、OnDisable 注销。
/// 兜底：某一项没有注册时（例如脚本执行顺序或场景里没放），按标签查找一次并缓存；
///       查不到时最多每 fallbackInterval 秒再查一次，不会退化成每帧查找。
/// 没有任何注册、场景里也没有对应对象时，各属性返回 null，调用方需要判空。
/// </summary>
public static class TargetService
{
    /// <summary>兜底查找的最小间隔（秒，不受 timeScale 影响）。</summary>
    public static float fallbackInterval = 0.5f;

    static GameObject player;
    static GameController gameController;
    static HealthManager healthManager;
    static readonly List<Bait> baits = new List<Bait>();
    static readonly List<BasicEnemy> enemies = new List<BasicEnemy>();
    static readonly List<IBossTarget> bossTargets = new List<IBossTarget>();

    static float nextPlayerLookup, nextControllerLookup, nextHealthLookup;

    // 关闭"进入播放模式时重载域"时，静态字段会残留上一次播放的值，这里清空
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        player = null;
        gameController = null;
        healthManager = null;
        baits.Clear();
        enemies.Clear();
        bossTargets.Clear();
        altAimTarget = null;
        nextPlayerLookup = nextControllerLookup = nextHealthLookup = 0f;
    }

    // ---------------- 注册 ----------------

    public static void RegisterPlayer(GameObject p) { if (p != null) player = p; }
    public static void UnregisterPlayer(GameObject p) { if (player == p) player = null; }

    public static void RegisterBait(Bait b) { if (b != null && !baits.Contains(b)) baits.Add(b); }
    public static void UnregisterBait(Bait b) { baits.Remove(b); }

    // 敌人在 BasicEnemy.OnEnable/OnDisable 注册/注销（用于"最近的敌对单位"查询）
    public static void RegisterEnemy(BasicEnemy e) { if (e != null && !enemies.Contains(e)) enemies.Add(e); }
    public static void UnregisterEnemy(BasicEnemy e) { enemies.Remove(e); }

    // Boss 本体和部位（以及 T2 的弱点）在 OnEnable/OnDisable 注册/注销（倒戈敌人找目标、画圈等区域伤害用）
    public static void RegisterBossTarget(IBossTarget t) { if (t != null && !bossTargets.Contains(t)) bossTargets.Add(t); }
    public static void UnregisterBossTarget(IBossTarget t) { bossTargets.Remove(t); }

    public static void RegisterGameController(GameController gc) { if (gc != null) gameController = gc; }
    public static void UnregisterGameController(GameController gc) { if (gameController == gc) gameController = null; }

    public static void RegisterHealthManager(HealthManager hm) { if (hm != null) healthManager = hm; }
    public static void UnregisterHealthManager(HealthManager hm) { if (healthManager == hm) healthManager = null; }

    // ---------------- 查询 ----------------

    /// <summary>玩家飞船根物体（带 PlayerController）；玩家死亡后为 null。</summary>
    public static GameObject Player
    {
        get
        {
            if (player == null && LookupAllowed(ref nextPlayerLookup))
            {
                GameObject go = GameObject.FindGameObjectWithTag("Player");
                if (go != null)
                {
                    // 飞船根物体和子物体 Sprite 都带 Player 标签，统一取带 PlayerController 的根物体
                    PlayerController pc = go.GetComponentInParent<PlayerController>();
                    player = pc != null ? pc.gameObject : go;
                }
            }
            return player;
        }
    }

    public static Transform PlayerTransform
    {
        get { GameObject p = Player; return p != null ? p.transform : null; }
    }

    public static GameController GameController
    {
        get
        {
            if (gameController == null && LookupAllowed(ref nextControllerLookup))
            {
                GameObject go = GameObject.FindGameObjectWithTag("GameController");
                if (go != null) gameController = go.GetComponent<GameController>();
            }
            return gameController;
        }
    }

    public static HealthManager HealthManager
    {
        get
        {
            if (healthManager == null && LookupAllowed(ref nextHealthLookup))
            {
                GameObject go = GameObject.FindGameObjectWithTag("HealthManager");
                if (go != null) healthManager = go.GetComponent<HealthManager>();
            }
            return healthManager;
        }
    }

    /// <summary>当前是否有诱饵。</summary>
    public static bool HasBait { get { return NearestBait(Vector3.zero) != null; } }

    /// <summary>距离 from 最近的诱饵；没有诱饵时返回 null。</summary>
    public static Transform NearestBait(Vector3 from)
    {
        Transform best = null;
        float bestSqr = float.PositiveInfinity;
        for (int i = baits.Count - 1; i >= 0; i--)
        {
            Bait b = baits[i];
            if (b == null) { baits.RemoveAt(i); continue; } // 理论上 OnDisable 已注销，这里防御
            float d = (b.transform.position - from).sqrMagnitude;
            if (d < bestSqr)
            {
                bestSqr = d;
                best = b.transform;
            }
        }
        return best;
    }

    /// <summary>
    /// 瞄准目标：有诱饵时返回离 from 最近的诱饵，否则返回玩家；都没有时返回 null。
    /// </summary>
    public static Transform GetAimTarget(Vector3 from)
    {
        Transform bait = NearestBait(from);
        if (bait != null) return bait;
        return PlayerTransform;
    }

    // ---------------- 备选瞄准目标（第三批超级模组 Carbon Copy 的分身） ----------------

    static Transform altAimTarget;

    /// <summary>设置备选瞄准目标（分身）；传 null 清除。只影响带种子的 GetAimTarget。</summary>
    public static void SetAltAimTarget(Transform t) { altAimTarget = t; }

    /// <summary>当前生效的备选瞄准目标（物体激活时）；没有时为 null。</summary>
    public static Transform AltAimTarget
    {
        get { return altAimTarget != null && altAimTarget.gameObject.activeInHierarchy ? altAimTarget : null; }
    }

    /// <summary>
    /// 带种子的瞄准：有诱饵时同 GetAimTarget；否则有分身且玩家还在时，按 seed 的奇偶在玩家和分身之间固定二选一
    /// （同一颗子弹的种子不变，所以不会来回换目标）。
    /// </summary>
    public static Transform GetAimTarget(Vector3 from, int seed)
    {
        Transform bait = NearestBait(from);
        if (bait != null) return bait;
        Transform p = PlayerTransform;
        Transform alt = AltAimTarget;
        if (p != null && alt != null && (seed & 1) == 1) return alt;
        return p;
    }

    /// <summary>
    /// 距离 from 最近的原阵营（Faction.Enemy）敌人，即策反单位眼中"最近的敌对单位"；
    /// 跳过 exclude、已死亡（health ≤ 0）的敌人，不区分敌人类型。没有时返回 null。
    /// 不影响 GetAimTarget（原阵营的子弹/敌人仍然瞄准诱饵或玩家）。
    /// </summary>
    public static BasicEnemy NearestHostileEnemy(Vector3 from, BasicEnemy exclude = null)
    {
        BasicEnemy best = null;
        float bestSqr = float.PositiveInfinity;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            BasicEnemy e = enemies[i];
            if (e == null) { enemies.RemoveAt(i); continue; }
            if (e == exclude || e.IsAlly || e.health <= 0 || e.IsDead || e.IsDropping) continue; // 降落中的不当目标
            float d = (e.transform.position - from).sqrMagnitude;
            if (d < bestSqr)
            {
                bestSqr = d;
                best = e;
            }
        }
        return best;
    }

    /// <summary>
    /// 距离 from 最近的"敌对目标"：原阵营的普通敌人（同 NearestHostileEnemy），以及能被打的 Boss 本体和部位
    /// （弱点不算，留给玩家画圈）。返回瞄准用的 Transform（Boss 目标是 AimTransform）；没有时返回 null。
    /// 策反敌人朝向、找冲撞目标，策反子弹瞄准都用它，这样倒戈的敌人也会去打 Boss。
    /// </summary>
    public static Transform NearestHostileTarget(Vector3 from, BasicEnemy exclude = null)
    {
        Transform best = null;
        float bestSqr = float.PositiveInfinity;
        BasicEnemy e = NearestHostileEnemy(from, exclude);
        if (e != null)
        {
            best = e.transform;
            bestSqr = (e.transform.position - from).sqrMagnitude;
        }
        for (int i = bossTargets.Count - 1; i >= 0; i--)
        {
            IBossTarget t = bossTargets[i];
            if (t == null || (t is Object && (Object)t == null)) { bossTargets.RemoveAt(i); continue; }
            if (!t.CanBeHit || t.Zone == BossHitZone.WeakPoint) continue;
            Transform a = t.AimTransform;
            if (a == null) continue;
            float d = (a.position - from).sqrMagnitude;
            if (d < bestSqr)
            {
                bestSqr = d;
                best = a;
            }
        }
        return best;
    }

    /// <summary>把当前已注册的 Boss 目标（本体、部位、弱点；跳过已销毁的，不过滤 CanBeHit）复制到 buffer（先清空）。</summary>
    public static void CopyBossTargets(List<IBossTarget> buffer)
    {
        buffer.Clear();
        for (int i = bossTargets.Count - 1; i >= 0; i--)
        {
            IBossTarget t = bossTargets[i];
            if (t == null || (t is Object && (Object)t == null)) { bossTargets.RemoveAt(i); continue; }
            buffer.Add(t);
        }
    }

    /// <summary>当前已注册的 Boss 目标数（本体 + 部位 + 弱点，含暂时不能被打的）。</summary>
    public static int BossTargetCount { get { return bossTargets.Count; } }

    /// <summary>当前已注册（激活中）的敌人数（含策反中的）。</summary>
    public static int EnemyCount { get { return enemies.Count; } }

    /// <summary>把当前已注册的敌人（跳过已销毁的、降落中的）复制到 buffer（先清空），供需要遍历全部敌人的系统使用（如笔的效果）。</summary>
    public static void CopyEnemies(List<BasicEnemy> buffer)
    {
        buffer.Clear();
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            BasicEnemy e = enemies[i];
            if (e == null) { enemies.RemoveAt(i); continue; }
            if (e.IsDropping) continue; // 降落中的敌人不参与（正常情况下降落期间也不会注册）
            buffer.Add(e);
        }
    }

    static bool LookupAllowed(ref float nextTime)
    {
        float now = Time.unscaledTime;
        // 切换场景后 unscaledTime 不会回退，但防御一下时间倒退的情况
        if (now < nextTime && nextTime - now <= fallbackInterval) return false;
        nextTime = now + Mathf.Max(0f, fallbackInterval);
        return true;
    }
}
