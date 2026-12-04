using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// F9 调参面板（OnGUI）：显示当前页、时长、等级、同屏敌人和子弹数；滑动调整刷怪间隔倍率、敌人生命倍率、墨水上限倍率。
/// 改动只在本局有效（面板随 Main 场景创建，换局重置为 1）。面板打开时屏蔽画线输入（InkSystem.ExternalInputBlock），不暂停游戏。
/// 由 RunLogger 自动挂在 [RunLog] 物体上。
/// </summary>
public class TuningPanel : MonoBehaviour
{
    [Header("面板")]
    public KeyCode toggleKey = KeyCode.F9;
    [Tooltip("面板左上角位置（参考分辨率 1920×1080 下的像素）")]
    public Vector2 panelPosition = new Vector2(24f, 150f);
    public float panelWidth = 380f;
    [Tooltip("界面缩放，乘在按屏幕高度（/1080）的自动缩放上")]
    public float uiScale = 1.4f;
    [Tooltip("子弹计数的刷新间隔（真实时间，秒）")]
    public float countRefreshInterval = 0.25f;

    [Header("滑条范围")]
    public float minMultiplier = 0.25f;
    public float maxSpawnIntervalMultiplier = 4f;
    public float maxEnemyHealthMultiplier = 5f;
    public float maxInkCapacityMultiplier = 4f;

    [Header("当前倍率（本局）")]
    [Tooltip("刷怪间隔倍率：> 1 刷得更慢，< 1 刷得更快。作用于普通生成间隔和高峰内的生成间隔")]
    public float spawnIntervalMultiplier = 1f;
    [Tooltip("敌人生命倍率：作用于场上和之后生成的普通敌人（BasicEnemy），不含 Boss。" +
             "叠加顺序：先加每页整数加成和精英 Bold 的 +1（Pages/EnemyPageScaling，生成时），再乘这个倍率（四舍五入，至少 1）")]
    public float enemyHealthMultiplier = 1f;
    [Tooltip("墨水上限倍率：乘到本局的墨水上限上（与模组叠乘）")]
    public float inkCapacityMultiplier = 1f;

    public bool IsOpen { get; private set; }
    /// <summary>本局是否动过任何倍率。</summary>
    public bool EverChanged { get; private set; }

    float appliedInkMult = 1f;
    // 敌人 InstanceID → 第一次缩放时的生命（基准）和当前缩放后的生命上限；按"基准 × 倍率"换算，来回拖滑条不会累积误差
    struct ScaledHealth { public int baseMax; public int curMax; public float mult; }
    readonly Dictionary<int, ScaledHealth> appliedHealthMult = new Dictionary<int, ScaledHealth>();
    readonly List<int> seenIds = new List<int>();
    bool anyHealthScaled;

    int bulletCount;
    float countTimer;
    InkSystem blockedInk;

    void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            IsOpen = !IsOpen;
            countTimer = 0f;
        }

        UpdateInputBlock();
        ApplySpawnInterval();
        ApplyInkCapacity();
        ApplyEnemyHealth();

        if (IsOpen)
        {
            countTimer -= Time.unscaledDeltaTime;
            if (countTimer <= 0f)
            {
                countTimer = Mathf.Max(0.05f, countRefreshInterval);
                bulletCount = FindObjectsByType<BasicBullet>(FindObjectsSortMode.None).Length; // 只数激活的（池中闲置的不算）
            }
        }
    }

    void OnDestroy()
    {
        if (blockedInk != null) blockedInk.ExternalInputBlock = false;
    }

    // ---------------- 输入屏蔽 ----------------

    void UpdateInputBlock()
    {
        InkSystem ink = InkSystem.Instance;
        if (blockedInk != null && blockedInk != ink) blockedInk.ExternalInputBlock = false;
        blockedInk = ink;
        if (ink != null) ink.ExternalInputBlock = IsOpen;
    }

    // ---------------- 应用倍率 ----------------

    void ApplySpawnInterval()
    {
        GameController gc = TargetService.GameController;
        if (gc != null && Mathf.Abs(gc.SpawnIntervalMultiplier - spawnIntervalMultiplier) > 1e-4f)
            gc.SpawnIntervalMultiplier = spawnIntervalMultiplier;
    }

    void ApplyInkCapacity()
    {
        float target = Mathf.Max(0.05f, inkCapacityMultiplier);
        if (Mathf.Abs(target - appliedInkMult) < 1e-4f) return;
        float ratio = target / appliedInkMult;

        RunManager run = RunManager.Instance;
        if (run != null && run.Stats != null)
        {
            // 模组对墨水上限都是乘法（inkCapacityMult *= x），这里同样乘上比例，RunManager 每帧写进 InkSystem
            run.Stats.inkCapacityMult *= ratio;
        }
        else
        {
            InkSystem ink = InkSystem.Instance;
            if (ink == null) return; // 还没有墨线系统：下一帧再试
            ink.SetInkStats(ink.maxInk * ratio, ink.inkRegenPerSecond, false);
        }
        appliedInkMult = target;
    }

    void ApplyEnemyHealth()
    {
        float target = Mathf.Max(0.05f, enemyHealthMultiplier);
        bool isOne = Mathf.Abs(target - 1f) < 1e-4f;
        if (isOne && !anyHealthScaled) return; // 没调过：什么都不做

        seenIds.Clear();
        foreach (BasicEnemy e in FindObjectsByType<BasicEnemy>(FindObjectsSortMode.None))
        {
            if (e == null || e.health <= 0) continue;
            int id = e.GetInstanceID();
            seenIds.Add(id);
            ScaledHealth sh;
            if (!appliedHealthMult.TryGetValue(id, out sh))
                sh = new ScaledHealth { baseMax = e.health, curMax = e.health, mult = 1f }; // 第一次见到：当前生命当基准
            if (Mathf.Abs(sh.mult - target) < 1e-4f) continue;
            int newMax = Mathf.Max(1, Mathf.RoundToInt(sh.baseMax * target));
            // 按剩余生命比例换算
            e.health = Mathf.Max(1, Mathf.RoundToInt((float)e.health * newMax / Mathf.Max(1, sh.curMax)));
            sh.curMax = newMax;
            sh.mult = target;
            appliedHealthMult[id] = sh;
        }
        // 清掉已经不在场上的敌人
        if (appliedHealthMult.Count > seenIds.Count)
        {
            List<int> stale = null;
            foreach (int id in appliedHealthMult.Keys)
                if (!seenIds.Contains(id)) (stale ?? (stale = new List<int>())).Add(id);
            if (stale != null) foreach (int id in stale) appliedHealthMult.Remove(id);
        }
        anyHealthScaled = !isOne;
    }

    // ---------------- 界面 ----------------

    void OnGUI()
    {
        if (!IsOpen) return;

        float scale = Mathf.Max(0.5f, Screen.height / 1080f * uiScale);
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        EnemyPageScaling eps = EnemyPageScaling.Instance;
        Rect area = new Rect(panelPosition.x, panelPosition.y, panelWidth, eps != null ? 380f : 330f);
        GUI.Box(area, "TUNING  (" + toggleKey + " to close)");
        GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 24f, area.width - 20f, area.height - 30f));

        GUILayout.Label(PageText());
        RunLogger logger = RunLogger.Instance;
        GUILayout.Label("Run time: " + FormatTime(logger != null ? logger.ElapsedGameTime : Time.timeSinceLevelLoad));
        RunManager run = RunManager.Instance;
        GUILayout.Label(run != null ? "Level: " + run.Level + "   XP " + run.Xp + "/" + run.XpToNext : "Level: -");
        GUILayout.Label("Enemies: " + TargetService.EnemyCount + "   Bullets: " + bulletCount);
        if (eps != null) GUILayout.Label(eps.Describe()); // 每页生命加成在前，下面的 Enemy health 倍率在后

        GUILayout.Space(6f);
        float s = Slider("Spawn interval", spawnIntervalMultiplier, maxSpawnIntervalMultiplier);
        float h = Slider("Enemy health", enemyHealthMultiplier, maxEnemyHealthMultiplier);
        float k = Slider("Ink capacity", inkCapacityMultiplier, maxInkCapacityMultiplier);
        if (!Mathf.Approximately(s, spawnIntervalMultiplier) || !Mathf.Approximately(h, enemyHealthMultiplier) || !Mathf.Approximately(k, inkCapacityMultiplier))
        {
            spawnIntervalMultiplier = s;
            enemyHealthMultiplier = h;
            inkCapacityMultiplier = k;
            EverChanged = true;
        }

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Reset"))
        {
            spawnIntervalMultiplier = 1f;
            enemyHealthMultiplier = 1f;
            inkCapacityMultiplier = 1f;
        }
        if (GUILayout.Button("Close")) IsOpen = false;
        GUILayout.EndHorizontal();
        GUILayout.Label("This run only. Drawing is off while open.");

        GUILayout.EndArea();
        GUI.matrix = old;
    }

    float Slider(string label, float value, float max)
    {
        GUILayout.Label(label + "  x" + value.ToString("0.00"));
        float v = GUILayout.HorizontalSlider(value, minMultiplier, Mathf.Max(minMultiplier + 0.01f, max));
        return Mathf.Round(v * 20f) / 20f; // 0.05 一档
    }

    static string PageText()
    {
        PageDirector pd = PageDirector.Instance;
        if (pd == null) return "Page: -";
        string t = "Page: " + pd.PageNumber + "/" + pd.PageCount + "   " + pd.Phase;
        if (pd.Phase == PageDirector.PagePhase.Normal) t += "   " + FormatTime(pd.PhaseTimeLeft) + " left";
        return t;
    }

    static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return (s / 60) + ":" + (s % 60).ToString("00");
    }
}
