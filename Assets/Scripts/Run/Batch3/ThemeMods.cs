using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第三批主题模组（和老师巡视联动）的运行时效果。由 RunManager 在 Awake 时挂到自己身上。
/// 只订阅 TeacherPatrol 的静态事件（OnPatrolWarning / OnPatrolLookStart / OnPatrolLookEnd / OnCaught），不改它的判定逻辑。
///   Act Natural：注视期间、本次还没被抓时，飞船周围 actNaturalRadius 内的敌方子弹减速。
///   Desk Cover：被老师抓到时（扣血之前，CombatEvents.OnPlayerDamaged kind = "Teacher"），没有护盾就临时垫一层护盾，
///               让这次伤害扣护盾而不是生命；每页最多 deskCoverPerPage 次。本来就有护盾时照常扣护盾，不占次数。
///   Passing Notes：巡视期间（预警 + 注视）原阵营敌人停火（CombatRules.EnemyFireHeld）。
///   Passed Note Network（超级模组）：注视期间画线不会被抓；一旦在注视中画线，本次注视期间移动也不再算被抓
///               （飞船跟随鼠标，画线必然移动）。做法是临时改 TeacherPatrol 的公开参数 catchWhileDrawing / moveThresholdPerSecond，
///               注视结束时还原。
/// </summary>
public class ThemeMods : MonoBehaviour
{
    [Header("Act Natural")]
    [Tooltip("减速范围（世界单位，以飞船为中心）")]
    public float actNaturalRadius = 4f;
    [Tooltip("范围内敌方子弹的速度倍率")]
    [Range(0.05f, 1f)] public float actNaturalSlowFactor = 0.5f;
    [Tooltip("每帧刷新的减速持续时间（秒）：离开范围或注视结束后这么久恢复原速")]
    public float actNaturalLinger = 0.15f;

    [Header("Desk Cover")]
    [Tooltip("每页最多生效几次")]
    public int deskCoverPerPage = 1;

    [Header("Passed Note Network")]
    [Tooltip("在注视中画线后，本次注视的移动阈值临时改成这个值（单位/秒，足够大 = 不会因移动被抓）")]
    public float coveredMoveThreshold = 100000f;

    RunManager run;
    bool looking;
    bool caughtThisLook;
    int deskCoverUsed;

    // Passed Note Network：被临时修改的老师参数
    TeacherPatrol coverPatrol;
    bool coverActive;
    bool coverMoving;
    bool savedCatchWhileDrawing;
    float savedMoveThreshold;

    readonly List<BasicBullet> bullets = new List<BasicBullet>();

    RunStats Stats { get { return run != null ? run.Stats : null; } }

    /// <summary>本页 Desk Cover 已用次数（调试/HUD 用）。</summary>
    public int DeskCoverUsed { get { return deskCoverUsed; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        CombatRules.EnemyFireHeld = false;
    }

    void Awake()
    {
        run = GetComponent<RunManager>();
        CombatRules.EnemyFireHeld = false;
        TeacherPatrol.OnPatrolWarning += HandleWarning;
        TeacherPatrol.OnPatrolLookStart += HandleLookStart;
        TeacherPatrol.OnPatrolLookEnd += HandleLookEnd;
        TeacherPatrol.OnCaught += HandleCaught;
        CombatEvents.OnPlayerDamaged += HandlePlayerDamaged;
        PageDirector.PageStarted += HandlePageStarted;
    }

    void OnDestroy()
    {
        TeacherPatrol.OnPatrolWarning -= HandleWarning;
        TeacherPatrol.OnPatrolLookStart -= HandleLookStart;
        TeacherPatrol.OnPatrolLookEnd -= HandleLookEnd;
        TeacherPatrol.OnCaught -= HandleCaught;
        CombatEvents.OnPlayerDamaged -= HandlePlayerDamaged;
        PageDirector.PageStarted -= HandlePageStarted;
        EndCover();
        CombatRules.EnemyFireHeld = false;
    }

    // ---------------- 巡视事件 ----------------

    void HandleWarning()
    {
        RunStats s = Stats;
        if (s != null && s.passingNotes) CombatRules.EnemyFireHeld = true;
    }

    void HandleLookStart()
    {
        looking = true;
        caughtThisLook = false;
        RunStats s = Stats;
        if (s == null) return;
        if (s.passingNotes) CombatRules.EnemyFireHeld = true;
        if (s.passedNoteNetwork) BeginCover();
    }

    void HandleLookEnd(bool caught)
    {
        looking = false;
        CombatRules.EnemyFireHeld = false;
        EndCover();
    }

    void HandleCaught()
    {
        caughtThisLook = true;
    }

    void HandlePageStarted(int page)
    {
        deskCoverUsed = 0;
    }

    /// <summary>Desk Cover：老师造成的伤害在扣血前触发，没有足够护盾时临时补上，让这次扣护盾。</summary>
    void HandlePlayerDamaged(int amount, string kind, GameObject source)
    {
        if (kind != "Teacher") return;
        RunStats s = Stats;
        if (s == null || !s.deskCover || deskCoverUsed >= Mathf.Max(0, deskCoverPerPage)) return;
        HealthManager hm = TargetService.HealthManager;
        if (hm == null) return;
        int need = amount - hm.Shield;
        if (need <= 0) return; // 本来就有护盾：照常扣护盾，不占次数
        hm.AddShield(need);
        deskCoverUsed++;
    }

    // ---------------- 每帧 ----------------

    void Update()
    {
        RunStats s = Stats;
        if (s == null) return;

        // 防御：巡视在预警阶段被中止（F2、Boss 战挂起）时不会发 LookEnd，这里兜底解除停火
        if (CombatRules.EnemyFireHeld)
        {
            TeacherPatrol tp = TeacherPatrol.Instance;
            if (!s.passingNotes || tp == null || !tp.IsPatrolling) CombatRules.EnemyFireHeld = false;
        }

        if (coverActive) UpdateCover();

        if (looking && !caughtThisLook && s.actNatural && Time.timeScale > 0f)
            SlowNearbyBullets();
    }

    void SlowNearbyBullets()
    {
        Transform p = TargetService.PlayerTransform;
        if (p == null) return;
        Vector2 center = p.position;
        float r2 = actNaturalRadius * actNaturalRadius;
        BasicBullet.CopyActive(bullets);
        foreach (BasicBullet b in bullets)
        {
            if (b == null || b.IsAllyBullet || b.IsReflected) continue; // 只算敌方子弹
            if (((Vector2)b.transform.position - center).sqrMagnitude > r2) continue;
            b.Slow(actNaturalSlowFactor, actNaturalLinger);
        }
        bullets.Clear();
    }

    // ---------------- Passed Note Network ----------------

    void BeginCover()
    {
        TeacherPatrol tp = TeacherPatrol.Instance;
        if (tp == null || coverActive) return;
        coverPatrol = tp;
        coverActive = true;
        coverMoving = false;
        savedCatchWhileDrawing = tp.catchWhileDrawing;
        savedMoveThreshold = tp.moveThresholdPerSecond;
        tp.catchWhileDrawing = false;
        UpdateCover();
    }

    void UpdateCover()
    {
        if (coverPatrol == null)
        {
            coverActive = false;
            return;
        }
        if (coverMoving) return;
        InkSystem ink = InkSystem.Instance;
        if (ink != null && ink.inkEnabled && ink.IsDrawing)
        {
            coverMoving = true;
            coverPatrol.moveThresholdPerSecond = coveredMoveThreshold;
        }
    }

    void EndCover()
    {
        if (!coverActive) return;
        if (coverPatrol != null)
        {
            coverPatrol.catchWhileDrawing = savedCatchWhileDrawing;
            coverPatrol.moveThresholdPerSecond = savedMoveThreshold;
        }
        coverPatrol = null;
        coverActive = false;
        coverMoving = false;
    }
}
