using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss 的弱点流程（PLAYTEST 设计 B 节），PageBoss 启用时自动挂上。订阅 PageBoss.WeakPointExposeRequested。
///
///   Present（正常战斗）
///     ↓ 露出请求（部位被打掉 / 背面命中 / 撞墙发晕 / Dog 撞瓶身 / 激光反射 / 兜底计时 / 调试键）
///   SelfHitStun（T33，只有 PageBoss.SelfHitStunFor(原因) > 0 时，默认只有 LaserReflected）：被自己的激光 / 墨痕打中，
///         原地轻晃、头顶转星星、横幅"打到自己了！"。WeakPointBusy = true（不移动、不开始新攻击），但 IsAway = false（照常挨打），
///         已经在放的激光 / 叉照常播完。期间新的露出请求忽略；晕完直接进 LeaveWarning（不看 cooldown）。
///   LeaveWarning：Boss 原地发抖、横幅"要溜了"（Boss 的攻击、召唤、移动全部暂停，本体和部位仍能打）
///   Leaving：Boss 飞出画面上方（碰撞体关闭，本体和部位不能被打）
///   Away：场上只留弱点（原地不动、不攻击、无接触伤害），倒计时 weakPointDuration 秒。
///         只能圈一次：圈中 → 本体扣最大血量 × weakPointDamageFraction；圈空 / 没圈到弱点 / 超时 → 机会用掉。
///   Result：弱点的结果动画
///   ReturnWarning：回场位置出现标记、横幅"回来了"
///   Returning：Boss 从画面上方飞回原位
///     ↓ Present（恢复碰撞体，计时器继续）
///
/// 离场到回场期间（IsAway）本体、部位都不能被打（子弹、画圈、激光、冲撞、老师板擦）；整个流程中（WeakPointBusy）
/// Boss 的 Update 直接返回，攻击、召唤计时都停住；场上已有的小怪保留，期间不会有新的召唤。
/// 流程进行中再来的露出请求：忽略；Present 但 Boss 暂时不能离场（入场、铅笔转身）或刚回场时：排队一次，之后再露出。
/// 兜底：Present 状态下累计 forceExposeInterval 秒没露出过（换阶段时重新计）→ 强制露出一次。
/// </summary>
public class BossWeakPointCycle : MonoBehaviour
{
    /// <summary>Boss 开始离场、准备露出弱点（"它要溜了！"）时触发（新手引导用，T12）。</summary>
    public static event System.Action<PageBoss> LeaveStarted;

    /// <summary>弱点流程的关键阶段（T16 音效用）：LeaveWarning（要溜了）、Result（参数 hit = 圈中弱点）、ReturnWarning（要回来了）。</summary>
    public static event System.Action<PageBoss, State, bool> PhaseChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLeaveStarted() { LeaveStarted = null; PhaseChanged = null; }

    static void RaisePhase(PageBoss b, State s, bool hit)
    {
        if (PhaseChanged != null) PhaseChanged(b, s, hit);
    }

    /// <summary>流程上 SelfHitStun 在 Present 和 LeaveWarning 之间（T33）；放在枚举末尾是为了不改已有值。</summary>
    public enum State { Present, LeaveWarning, Leaving, Away, Result, ReturnWarning, Returning, SelfHitStun }

    public State Current { get { return state; } }

    PageBoss boss;
    WeakPointTuning cfg;
    State state = State.Present;
    float timer;
    float forceTimer;
    float cooldown;
    bool queued;
    BossExposeReason queuedReason;
    bool queuedSkipStun;          // 晕完但暂时不能离场（例如铅笔正在转身）而排队的：之后直接离场，不再晕一次
    float stunDuration;
    BossExposeReason stunReason;
    Transform stunStars;          // 头顶转圈的小星星（代码生成，晕完销毁）
    float stunStarHeight;
    bool lastEnraged;

    Vector3 homePosition;
    Vector3 offscreenPosition;
    Vector2 weakPointPos;
    BossWeakPoint weakPoint;
    bool weakPointHit;
    SpriteRenderer returnMarker;
    readonly List<Collider2D> disabledColliders = new List<Collider2D>();

    public void Init(PageBoss owner)
    {
        if (boss == owner) return;
        if (boss != null) boss.WeakPointExposeRequested -= OnExposeRequested;
        boss = owner;
        cfg = owner.weakPoint ?? new WeakPointTuning();
        boss.WeakPointExposeRequested += OnExposeRequested;
        lastEnraged = boss.Enraged;
    }

    void OnDestroy()
    {
        if (boss != null) boss.WeakPointExposeRequested -= OnExposeRequested;
        CombatEvents.OnLoopClosed -= OnLoopClosed;
        CleanupWorldObjects();
    }

    void CleanupWorldObjects()
    {
        if (weakPoint != null) Destroy(weakPoint.gameObject);
        weakPoint = null;
        if (returnMarker != null) Destroy(returnMarker.gameObject);
        returnMarker = null;
        DestroyStunStars();
    }

    // ---------------- 露出请求 ----------------

    void OnExposeRequested(PageBoss b, BossExposeReason reason)
    {
        if (cfg == null || !cfg.enabled || boss == null || boss.IsDead) return;
        if (state != State.Present)
        {
            if (boss.logWeakPointEvents) Debug.Log("[Boss] " + boss.DisplayName + " expose ignored (busy: " + state + ")");
            return;
        }
        if (!boss.CanLeavePage || cooldown > 0f)
        {
            queued = true; // 排队一次（多次请求合并）
            queuedReason = reason;
            queuedSkipStun = false;
            return;
        }
        StartExpose(reason, false);
    }

    /// <summary>开始露出：需要先晕住的（T33）进 SelfHitStun，否则直接离场。</summary>
    void StartExpose(BossExposeReason reason, bool skipStun)
    {
        float stun = skipStun ? 0f : boss.SelfHitStunFor(reason);
        if (stun > 0f) BeginSelfHitStun(reason, stun);
        else BeginLeave(reason);
    }

    // ---------------- 被自己打中：晕住（T33） ----------------

    void BeginSelfHitStun(BossExposeReason reason, float duration)
    {
        queued = false;
        forceTimer = 0f;
        state = State.SelfHitStun;
        timer = 0f;
        stunDuration = duration;
        stunReason = reason;
        homePosition = boss.transform.position;
        boss.WeakPointBusy = true;   // 三个 Boss 的 Update 停止移动、新攻击和计时
        boss.SelfHitStunned = true;  // 但已经在放的激光 / 叉继续推进；IsAway 仍为 false，照常挨打
        boss.OnSelfHitStunStart();
        CreateStunStars();
        Banner(Loc.Get("boss.wp.selfhit"), duration);
        RaisePhase(boss, State.SelfHitStun, false);
        if (boss.logWeakPointEvents) Debug.Log("[Boss] " + boss.DisplayName + " self-hit stun " + duration.ToString("0.0") + "s (" + reason + ")");
    }

    void UpdateSelfHitStun(float dt)
    {
        timer += dt;
        Shake(homePosition, cfg.selfHitStunShake);
        UpdateStunStars();
        if (timer < stunDuration) return;
        EndSelfHitStun();
    }

    void EndSelfHitStun()
    {
        DestroyStunStars();
        boss.transform.position = homePosition;
        boss.SelfHitStunned = false;
        if (!boss.CanLeavePage)
        {
            // 晕住期间进了过场（例如激光扫掉最后一个炮台，铅笔要转身）：先回到正常状态让过场走完，再排队离场（不再晕）
            state = State.Present;
            boss.WeakPointBusy = false;
            queued = true;
            queuedReason = stunReason;
            queuedSkipStun = true;
            return;
        }
        BeginLeave(stunReason); // 不再检查 cooldown
    }

    void CreateStunStars()
    {
        DestroyStunStars();
        int n = Mathf.Max(0, cfg.selfHitStunStars);
        if (n == 0) return;
        GameObject root = new GameObject("BossSelfHitStars");
        stunStars = root.transform;
        stunStarHeight = Mathf.Clamp(BossSize() * 0.35f, 0.6f, 2f);
        int layer = SortingLayer.NameToID("Gameobject");
        if (!SortingLayer.IsValid(layer)) layer = 0;
        for (int i = 0; i < n; i++)
        {
            GameObject g = new GameObject("Star" + i);
            g.transform.SetParent(stunStars, false);
            g.transform.localScale = new Vector3(0.35f, 0.35f, 1f);
            SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = AllyVisualPiece.StarSprite();
            sr.color = cfg.selfHitStarColor;
            sr.sortingLayerID = layer;
            sr.sortingOrder = 40;
        }
        UpdateStunStars();
    }

    void UpdateStunStars()
    {
        if (stunStars == null) return;
        Transform aim = boss.AimTransform;
        Vector2 c = aim != null ? (Vector2)aim.position : (Vector2)boss.transform.position;
        stunStars.position = new Vector3(c.x, c.y + stunStarHeight, 0f);
        int n = stunStars.childCount;
        float t = timer * 4f;
        for (int i = 0; i < n; i++)
        {
            // 扁椭圆轨道，看起来像绕着头顶转
            float a = t + i * Mathf.PI * 2f / Mathf.Max(1, n);
            Transform s = stunStars.GetChild(i);
            s.localPosition = new Vector3(Mathf.Cos(a) * 0.55f, Mathf.Sin(a) * 0.18f, 0f);
            s.localRotation = Quaternion.Euler(0f, 0f, -a * Mathf.Rad2Deg);
        }
    }

    void DestroyStunStars()
    {
        if (stunStars != null) Destroy(stunStars.gameObject);
        stunStars = null;
    }

    // ---------------- 离场 ----------------

    void BeginLeave(BossExposeReason reason)
    {
        queued = false;
        queuedSkipStun = false;
        forceTimer = 0f;
        state = State.LeaveWarning;
        timer = 0f;
        boss.WeakPointBusy = true;
        boss.OnLeavingPage();
        homePosition = boss.transform.position;
        // 弱点放在 Boss 当前所在位置（瞄准点），限制在可玩区域内
        Transform aim = boss.AimTransform;
        weakPointPos = ClampToArea(aim != null ? (Vector2)aim.position : (Vector2)homePosition);
        weakPointLook = boss.WeakPointLookFor(reason);
        Banner(Loc.Get("boss.wp.leaving"), cfg.leaveWarning + cfg.leaveDuration);
        if (LeaveStarted != null) LeaveStarted(boss);
        RaisePhase(boss, State.LeaveWarning, false);
        if (boss.logWeakPointEvents) Debug.Log("[Boss] " + boss.DisplayName + " weak point: leaving (" + reason + ")");
    }

    WeakPointLook weakPointLook;

    // ---------------- 每帧 ----------------

    void Update()
    {
        if (boss == null) return;
        if (boss.IsDead)
        {
            CleanupWorldObjects();
            boss.SelfHitStunned = false;
            enabled = false;
            return;
        }
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // 暂停 / 选卡

        if (cfg.enabled && cfg.debugExposeKey != KeyCode.None && Input.GetKeyDown(cfg.debugExposeKey))
            OnExposeRequested(boss, BossExposeReason.Forced);

        switch (state)
        {
            case State.Present: UpdatePresent(dt); break;
            case State.SelfHitStun: UpdateSelfHitStun(dt); break;
            case State.LeaveWarning:
                timer += dt;
                Shake(homePosition, cfg.warningShake);
                if (timer >= Mathf.Max(0f, cfg.leaveWarning)) StartLeaving();
                break;
            case State.Leaving:
            {
                timer += dt;
                float k = Mathf.Clamp01(timer / Mathf.Max(0.01f, cfg.leaveDuration));
                boss.transform.position = Vector3.LerpUnclamped(homePosition, offscreenPosition, k * k); // 加速飞走
                if (k >= 1f) StartAway();
                break;
            }
            case State.Away:
                timer += dt;
                if (weakPoint != null) weakPoint.SetTimeLeft(1f - timer / Mathf.Max(0.01f, cfg.weakPointDuration));
                if (timer >= Mathf.Max(0.01f, cfg.weakPointDuration)) Resolve(false, "boss.wp.timeout");
                break;
            case State.Result:
                timer += dt;
                if (timer >= Mathf.Max(0f, cfg.resultPause)) StartReturnWarning();
                break;
            case State.ReturnWarning:
                timer += dt;
                UpdateReturnMarker();
                if (timer >= Mathf.Max(0f, cfg.returnWarning)) StartReturning();
                break;
            case State.Returning:
            {
                timer += dt;
                float k = Mathf.Clamp01(timer / Mathf.Max(0.01f, cfg.returnDuration));
                float e = 1f - (1f - k) * (1f - k); // 减速落回
                boss.transform.position = Vector3.LerpUnclamped(offscreenPosition, homePosition, e);
                UpdateReturnMarker();
                if (k >= 1f) FinishReturn();
                break;
            }
        }
    }

    /// <summary>调试面板（T19）：立即请求露出弱点（和 F10 相同）。</summary>
    public void DebugExpose() { OnExposeRequested(boss, BossExposeReason.Forced); }

    /// <summary>调试面板（T33）：模拟被自己的激光打中（以 LaserReflected 原因请求露出，会先晕住）。</summary>
    public void DebugSelfHit() { OnExposeRequested(boss, BossExposeReason.LaserReflected); }

    /// <summary>当前这次晕住还剩多少秒（不在晕住时 0）。</summary>
    public float SelfHitStunLeft { get { return state == State.SelfHitStun ? Mathf.Max(0f, stunDuration - timer) : 0f; } }

    void UpdatePresent(float dt)
    {
        if (cooldown > 0f) cooldown -= dt;

        // 换阶段（Enraged 变化）时兜底计时重新开始
        if (boss.Enraged != lastEnraged)
        {
            lastEnraged = boss.Enraged;
            forceTimer = 0f;
        }
        if (!boss.CanLeavePage) return;

        if (queued && cooldown <= 0f)
        {
            StartExpose(queuedReason, queuedSkipStun);
            return;
        }
        if (cfg.forceExposeInterval > 0f && boss.AllowForcedExpose)
        {
            forceTimer += dt;
            if (forceTimer >= cfg.forceExposeInterval) BeginLeave(BossExposeReason.Forced);
        }
    }

    void Shake(Vector3 center, float amplitude)
    {
        Vector2 s = Random.insideUnitCircle * GameSettings.Shake(Mathf.Max(0f, amplitude));
        boss.transform.position = center + new Vector3(s.x, s.y, 0f);
    }

    void StartLeaving()
    {
        state = State.Leaving;
        timer = 0f;
        boss.transform.position = homePosition;
        boss.IsAway = true; // 本体和部位从现在起不能被打
        SetCollidersEnabled(false);
        Camera cam = Camera.main;
        float top = cam != null && cam.orthographic ? cam.transform.position.y + cam.orthographicSize : homePosition.y + 6f;
        offscreenPosition = new Vector3(homePosition.x, top + Mathf.Max(0f, cfg.offscreenMargin) + 2f, homePosition.z);
        if (offscreenPosition.y < homePosition.y + 2f) offscreenPosition.y = homePosition.y + 2f;
    }

    void StartAway()
    {
        state = State.Away;
        timer = 0f;
        weakPointHit = false;
        boss.transform.position = offscreenPosition;
        weakPoint = BossWeakPoint.Create(boss, weakPointLook, weakPointPos, cfg, OnWeakPointHit);
        weakPoint.SetTimeLeft(1f);
        CombatEvents.OnLoopClosed += OnLoopClosed;
        Banner(Loc.Get("boss.wp.circle_it"), cfg.weakPointDuration);
    }

    void OnWeakPointHit(bool hit)
    {
        weakPointHit = hit;
        // 伤害已结算；Boss 可能已经死了（Update 里会清理）
        if (boss != null && !boss.IsDead) Resolve(true, "boss.wp.hit");
        else CombatEvents.OnLoopClosed -= OnLoopClosed;
    }

    /// <summary>画完一个圈（伤害结算之后）：没圈到弱点也算用掉这次机会。</summary>
    void OnLoopClosed(List<Vector2> polygon, List<BasicEnemy> inside)
    {
        if (state != State.Away || weakPointHit) return;
        Resolve(false, "boss.wp.miss");
    }

    void Resolve(bool hit, string bannerKey)
    {
        if (state != State.Away) return;
        CombatEvents.OnLoopClosed -= OnLoopClosed;
        state = State.Result;
        timer = 0f;
        if (weakPoint != null)
        {
            if (!hit) weakPoint.Miss();
            weakPoint.PlayResult(hit, Mathf.Max(0.1f, cfg.resultPause));
            weakPoint = null; // 结果动画结束后自行销毁
        }
        Banner(Loc.Get(bannerKey), Mathf.Max(0.6f, cfg.resultPause + 0.4f));
        RaisePhase(boss, State.Result, hit);
        if (boss.logWeakPointEvents) Debug.Log("[Boss] " + boss.DisplayName + " weak point: " + (hit ? "hit" : bannerKey));
    }

    void StartReturnWarning()
    {
        state = State.ReturnWarning;
        timer = 0f;
        Banner(Loc.Get("boss.wp.returning"), cfg.returnWarning + cfg.returnDuration);
        RaisePhase(boss, State.ReturnWarning, false);
        // 回场位置的标记（红色虚线圈，大小按 Boss 尺寸）
        GameObject m = new GameObject("BossReturnMarker");
        m.transform.position = new Vector3(homePosition.x, homePosition.y, 0f);
        returnMarker = m.AddComponent<SpriteRenderer>();
        returnMarker.sprite = ChalkSprites.Ring();
        returnMarker.color = cfg.timerRingColor;
        returnMarker.sortingOrder = -4;
        float s = Mathf.Max(1.5f, BossSize() * 1.1f);
        m.transform.localScale = new Vector3(s, s, 1f);
    }

    void UpdateReturnMarker()
    {
        if (returnMarker == null) return;
        Color c = cfg.timerRingColor;
        c.a *= 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 10f));
        returnMarker.color = c;
    }

    void StartReturning()
    {
        state = State.Returning;
        timer = 0f;
    }

    void FinishReturn()
    {
        boss.transform.position = homePosition;
        if (returnMarker != null) Destroy(returnMarker.gameObject);
        returnMarker = null;
        SetCollidersEnabled(true);
        boss.IsAway = false;
        boss.WeakPointBusy = false;
        state = State.Present;
        forceTimer = 0f;
        cooldown = Mathf.Max(0f, cfg.requestCooldownAfterReturn);
        boss.OnReturnedToPage();
    }

    // ---------------- 工具 ----------------

    void SetCollidersEnabled(bool on)
    {
        if (!on)
        {
            disabledColliders.Clear();
            foreach (Collider2D c in boss.GetComponentsInChildren<Collider2D>(true))
                if (c != null && c.enabled) { c.enabled = false; disabledColliders.Add(c); }
        }
        else
        {
            foreach (Collider2D c in disabledColliders)
                if (c != null) c.enabled = true;
            disabledColliders.Clear();
        }
    }

    float BossSize()
    {
        float s = 0f;
        foreach (SpriteRenderer sr in boss.GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr == null || !sr.enabled || sr.sprite == null) continue;
            Vector3 e = sr.bounds.extents;
            s = Mathf.Max(s, Mathf.Max(e.x, e.y) * 2f);
        }
        return s > 0f ? Mathf.Min(s, 6f) : 2f;
    }

    Vector2 ClampToArea(Vector2 p)
    {
        Rect r = EnemyDropIn.PlayArea();
        float inset = Mathf.Max(0f, cfg.areaInset);
        if (r.width > inset * 2f && r.height > inset * 2f)
            r = Rect.MinMaxRect(r.xMin + inset, r.yMin + inset, r.xMax - inset, r.yMax - inset);
        return new Vector2(Mathf.Clamp(p.x, r.xMin, r.xMax), Mathf.Clamp(p.y, r.yMin, r.yMax));
    }

    void Banner(string text, float duration)
    {
        PageDirector d = PageDirector.Instance;
        if (d != null) d.ShowBossBanner(text, duration, cfg.bannerColor);
    }
}
