using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 新手引导（T12）：便利贴风格的提示，贴在屏幕左侧的页边空白处，不暂停游戏。
/// - 基础引导（只在第 1 页，存档 tutorial.basicStep 记进度，看完不再出现）：
///   移动 → 左键画线反弹子弹 → 把子弹弹去打敌人 → 画闭合圈 → 右键技能（没有技能时跳过）→ 小心老师张望。
///   每条做到对应操作就打勾消失，或者超过 timeout 秒自动消失（都算看过），隔一小会儿出下一条。
/// - 情境提示（各只出现一次）：第一次 Boss 溜走露出弱点、第一次有敌人倒戈。出现时插队，基础引导暂停计时。
/// - 设置面板里的"重置引导"清空进度（SettingsPanel.ExtraButtons）。
/// 计时用 Time.deltaTime：暂停、选卡（timeScale = 0）时提示停住不走；动画用实时。
/// Main 场景自动创建（[Tutorial] 物体）。
/// </summary>
public class TutorialHints : MonoBehaviour
{
    // ---------------- 自动创建 ----------------

    const string TargetSceneName = "Main";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        RegisterSettingsButton();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { TryCreate(scene); }

    static void TryCreate(Scene scene)
    {
        if (!scene.IsValid() || scene.name != TargetSceneName) return;
        if (FindAnyObjectByType<TutorialHints>() != null) return;
        GameObject go = new GameObject("[Tutorial]");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<TutorialHints>();
    }

    const string ResetKey = "settings.reset_tutorial";

    static void RegisterSettingsButton()
    {
        foreach (KeyValuePair<string, Func<string>> kv in SettingsPanel.ExtraButtons)
            if (kv.Key == ResetKey) return;
        SettingsPanel.ExtraButtons.Add(new KeyValuePair<string, Func<string>>(ResetKey, () =>
        {
            ResetProgress();
            return Loc.Get("settings.tutorial_reset_done");
        }));
    }

    /// <summary>清空引导进度（下一局第 1 页重新开始；本局已经在跑的也从头来）。</summary>
    public static void ResetProgress()
    {
        SaveSystem.Data.tutorial = new TutorialSave();
        SaveSystem.Save();
        TutorialHints t = FindAnyObjectByType<TutorialHints>();
        if (t != null) t.Restart();
    }

    // ---------------- 参数 ----------------

    [Tooltip("关掉 = 不显示任何引导")]
    public bool enabledHints = true;
    [Tooltip("第 1 页开始后多久出第一条（秒，游戏时间）")]
    public float firstDelay = 1.5f;
    [Tooltip("两条提示之间的间隔（秒）")]
    public float gap = 1.2f;
    [Tooltip("移动多远（世界单位，累计）算学会移动")]
    public float moveDistance = 4f;
    [Tooltip("做到后打勾停留多久再消失（秒，实时）")]
    public float doneHold = 0.8f;
    [Tooltip("情境提示（弱点、倒戈）显示多久（秒）")]
    public float contextTimeout = 6f;

    public Vector2 noteSize = new Vector2(330f, 120f);
    public Vector2 noteOffset = new Vector2(24f, 90f); // 左边缘、垂直居中偏上
    public int fontSize = 24;

    // ---------------- 步骤 ----------------

    enum Step { Move, Reflect, Lure, Loop, Skill, Teacher, Count }

    static readonly string[] StepKeys = { "tut.move", "tut.reflect", "tut.lure", "tut.loop", "tut.skill", "tut.teacher" };
    static readonly float[] StepTimeouts = { 8f, 15f, 15f, 15f, 10f, 7f };

    class Hint
    {
        public string text;
        public float timeout;        // 游戏时间
        public bool context;
        public ContextKind kind;     // 情境提示的种类（真正显示出来时才记"看过"）
        public Step step;            // 基础引导的步骤（context = false 时）
        public bool done;
        public float elapsed;
    }

    enum ContextKind { None, WeakPoint, Ally }

    Hint current;
    Hint pausedBasic;               // 情境提示插队时暂存的基础提示
    readonly Queue<Hint> contextQueue = new Queue<Hint>();
    float waitTimer;
    float doneTimer;
    float alpha;
    bool restartRequested;

    Vector3 lastPlayerPos;
    bool hasLastPos;
    float moved;

    CanvasGroup group;
    RectTransform note;
    Text label;
    Text check;

    TutorialSave Save { get { SaveData d = SaveSystem.Data; if (d.tutorial == null) d.tutorial = new TutorialSave(); return d.tutorial; } }

    // ---------------- 生命周期 ----------------

    void Awake()
    {
        BuildUI();
        waitTimer = firstDelay;
    }

    void OnEnable()
    {
        CombatEvents.OnBulletReflected += HandleReflected;
        CombatEvents.OnBulletHitTarget += HandleBulletHit;
        CombatEvents.OnLoopClosed += HandleLoop;
        CombatEvents.OnEnemyTurned += HandleTurned;
        SkillManager.SkillUsed += HandleSkill;
        TeacherPatrol.OnPatrolWarning += HandlePatrolWarning;
        BossWeakPointCycle.LeaveStarted += HandleBossLeave;
    }

    void OnDisable()
    {
        CombatEvents.OnBulletReflected -= HandleReflected;
        CombatEvents.OnBulletHitTarget -= HandleBulletHit;
        CombatEvents.OnLoopClosed -= HandleLoop;
        CombatEvents.OnEnemyTurned -= HandleTurned;
        SkillManager.SkillUsed -= HandleSkill;
        TeacherPatrol.OnPatrolWarning -= HandlePatrolWarning;
        BossWeakPointCycle.LeaveStarted -= HandleBossLeave;
    }

    void Restart()
    {
        restartRequested = true;
    }

    void Update()
    {
        if (restartRequested)
        {
            restartRequested = false;
            current = null;
            pausedBasic = null;
            contextQueue.Clear();
            waitTimer = firstDelay;
            moved = 0f;
            hasLastPos = false;
        }

        TrackMove();
        GameController gc = TargetService.GameController;
        bool ended = gc != null && gc.IsEnded;
        if (!enabledHints || ended)
        {
            current = null;
            pausedBasic = null;
            contextQueue.Clear();
        }
        else
        {
            Advance(Time.deltaTime);
        }
        Animate();
    }

    void Advance(float dt)
    {
        if (current != null)
        {
            if (current.done)
            {
                doneTimer -= Time.unscaledDeltaTime;
                if (doneTimer <= 0f) Finish();
                return;
            }
            current.elapsed += dt;
            if (!current.context && current.step == Step.Move && moved >= moveDistance) MarkDone(Step.Move);
            if (current != null && !current.done && current.elapsed >= current.timeout) Finish();
            return;
        }

        if (dt <= 0f) return; // 暂停 / 选卡时不开始新提示（提示也看不见）

        // 情境提示优先
        if (contextQueue.Count > 0)
        {
            Show(contextQueue.Dequeue());
            return;
        }
        if (pausedBasic != null)
        {
            Hint h = pausedBasic;
            pausedBasic = null;
            Show(h);
            return;
        }

        if (waitTimer > 0f) { waitTimer -= dt; return; }
        Hint next = NextBasic();
        if (next != null) Show(next);
    }

    Hint NextBasic()
    {
        PageDirector pd = PageDirector.Instance;
        if (pd != null && pd.PageIndex != 0) return null; // 只在第 1 页
        TutorialSave s = Save;
        while (s.basicStep < (int)Step.Count)
        {
            Step step = (Step)s.basicStep;
            if (step == Step.Skill && !HasSkill())
            {
                s.basicStep++; // 没有技能：跳过这一步
                continue;
            }
            string text = Loc.Get(StepKeys[(int)step]);
            if (step == Step.Move) { moved = 0f; hasLastPos = false; }
            return new Hint { text = text, timeout = StepTimeouts[(int)step], step = step };
        }
        return null;
    }

    static bool HasSkill()
    {
        SkillManager sm = FindAnyObjectByType<SkillManager>();
        return sm != null && !string.IsNullOrEmpty(sm.ActiveSkillName);
    }

    void Show(Hint h)
    {
        current = h;
        doneTimer = 0f;
        if (h.context) MarkContextSeen(h.kind);
        if (label != null) label.text = h.text;
        if (check != null) check.enabled = false;
    }

    /// <summary>当前提示结束（做到或超时）：基础步骤记进度，隔一会儿出下一条。</summary>
    void Finish()
    {
        if (current == null) return;
        if (!current.context)
        {
            TutorialSave s = Save;
            if (s.basicStep <= (int)current.step)
            {
                s.basicStep = (int)current.step + 1;
                SaveSystem.Save();
            }
        }
        current = null;
        waitTimer = gap;
    }

    void MarkDone(Step step)
    {
        if (current == null || current.context || current.done || current.step != step) return;
        current.done = true;
        doneTimer = doneHold;
        if (check != null) check.enabled = true;
    }

    /// <summary>情境提示真正显示出来时才记进存档（排队时一局结束了就不算看过）。</summary>
    void MarkContextSeen(ContextKind kind)
    {
        TutorialSave s = Save;
        if (kind == ContextKind.WeakPoint && !s.weakPointSeen) s.weakPointSeen = true;
        else if (kind == ContextKind.Ally && !s.allySeen) s.allySeen = true;
        else return;
        SaveSystem.Save();
    }

    bool IsQueued(ContextKind kind)
    {
        if (current != null && current.context && current.kind == kind) return true;
        foreach (Hint q in contextQueue) if (q.kind == kind) return true;
        return false;
    }

    void PushContext(string text, ContextKind kind)
    {
        if (IsQueued(kind)) return;
        Hint h = new Hint { text = text, timeout = contextTimeout, context = true, kind = kind };
        if (current != null && !current.context && !current.done)
        {
            // 基础提示让位：保留它已经过的时间，情境提示结束后接着显示
            pausedBasic = current;
            current = null;
        }
        contextQueue.Enqueue(h);
    }

    void TrackMove()
    {
        GameObject p = TargetService.Player;
        if (p == null) { hasLastPos = false; return; }
        Vector3 pos = p.transform.position;
        if (hasLastPos && Time.timeScale > 0f) moved += (pos - lastPlayerPos).magnitude;
        lastPlayerPos = pos;
        hasLastPos = true;
    }

    // ---------------- 事件 ----------------

    void HandleReflected(BasicBullet b, bool first) { MarkDone(Step.Reflect); }

    void HandleBulletHit(GameObject target, BasicBullet b)
    {
        if (b != null && b.IsReflected) MarkDone(Step.Lure);
    }

    void HandleLoop(List<Vector2> polygon, List<BasicEnemy> inside) { MarkDone(Step.Loop); }

    void HandleSkill(string name) { MarkDone(Step.Skill); }

    void HandlePatrolWarning() { MarkDone(Step.Teacher); }

    void HandleBossLeave(PageBoss boss)
    {
        if (!enabledHints) return;
        TutorialSave s = Save;
        if (s.weakPointSeen) return;
        PushContext(Loc.Get("tut.weak_point"), ContextKind.WeakPoint);
    }

    void HandleTurned(BasicEnemy e)
    {
        if (!enabledHints) return;
        TutorialSave s = Save;
        if (s.allySeen) return;
        PushContext(Loc.Get("tut.ally"), ContextKind.Ally);
    }

    // ---------------- 界面 ----------------

    void BuildUI()
    {
        GameObject root = new GameObject("TutorialCanvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        Canvas c = root.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 150; // 盖在 HUD 上，低于设置面板（500）；没有 GraphicRaycaster，不挡鼠标
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = root.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        GameObject n = new GameObject("Note", typeof(RectTransform));
        n.transform.SetParent(root.transform, false);
        note = (RectTransform)n.transform;
        note.anchorMin = note.anchorMax = new Vector2(0f, 0.5f);
        note.pivot = new Vector2(0f, 0.5f);
        note.anchoredPosition = noteOffset;
        note.sizeDelta = noteSize;
        note.localRotation = Quaternion.Euler(0f, 0f, 2f);
        Image bg = n.AddComponent<Image>();
        bg.color = new Color(1f, 0.95f, 0.55f, 0.96f); // 黄色便利贴
        bg.raycastTarget = false;
        Outline o = n.AddComponent<Outline>();
        o.effectColor = new Color(0.08f, 0.12f, 0.38f, 0.8f);
        o.effectDistance = new Vector2(2f, -2f);

        // 顶上一条胶带
        GameObject tape = new GameObject("Tape", typeof(RectTransform));
        tape.transform.SetParent(note, false);
        RectTransform tr = (RectTransform)tape.transform;
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 1f);
        tr.sizeDelta = new Vector2(90f, 22f);
        tr.anchoredPosition = new Vector2(0f, 2f);
        tr.localRotation = Quaternion.Euler(0f, 0f, -4f);
        Image ti = tape.AddComponent<Image>();
        ti.color = new Color(0.85f, 0.9f, 1f, 0.7f);
        ti.raycastTarget = false;

        label = SettingsPanel.MakeText(note, "Text", "", fontSize, TextAnchor.MiddleLeft);
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        RectTransform lr = label.rectTransform;
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = Vector2.one;
        lr.offsetMin = new Vector2(16f, 10f);
        lr.offsetMax = new Vector2(-40f, -14f);

        check = SettingsPanel.MakeText(note, "Check", "√", 44, TextAnchor.MiddleCenter);
        check.color = new Color(0.1f, 0.55f, 0.2f, 1f);
        RectTransform cr = check.rectTransform;
        cr.anchorMin = cr.anchorMax = new Vector2(1f, 0.5f);
        cr.sizeDelta = new Vector2(50f, 50f);
        cr.anchoredPosition = new Vector2(-24f, 0f);
        check.enabled = false;
    }

    void Animate()
    {
        // 暂停、选卡（timeScale = 0）时先藏起来，不挡便利贴卡片
        float target = current != null && Time.timeScale > 0f ? 1f : 0f;
        alpha = Mathf.MoveTowards(alpha, target, Time.unscaledDeltaTime * 4f);
        if (group != null) group.alpha = alpha;
        if (note != null)
        {
            // 出现时从左边滑进来
            float slide = (1f - alpha) * -60f;
            note.anchoredPosition = noteOffset + new Vector2(slide, 0f);
        }
    }
}
