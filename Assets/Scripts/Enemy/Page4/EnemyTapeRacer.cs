using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 涂改带小车 Correction Tape Racer（T30，第 4 页，默认关闭）：
/// 停 dashCountdown 秒 → 预警 telegraphTime 秒（箭头虚线，方向定死）→ 沿直线开到场地边缘，不追踪 → 再停。
/// 身后留涂改带（TapeTrail）：擦掉碰到的墨线（整笔）。
/// 倒戈：马上掉头开回去，之后朝最近的敌人开；涂改带变浅蓝，改为擦敌方子弹。
/// 字段名 dashSpeed / dashCountdown 和 Dog 一样，Sketchy 精英会自动加快它们。
/// </summary>
public class EnemyTapeRacer : Batch3Enemy
{
    [Header("开车")]
    [Tooltip("行驶速度（世界单位/秒）")]
    public float dashSpeed = 7f;
    [Tooltip("两趟之间停多久（秒）")]
    public float dashCountdown = 1.6f;
    [Tooltip("起步前箭头预警多久（秒）")]
    public float telegraphTime = 0.6f;
    [Tooltip("一趟最短开多远（世界单位）；朝目标开不了这么远就改朝场地中心")]
    public float minRun = 2f;
    public Color telegraphColor = new Color(0.9f, 0.25f, 0.2f, 0.8f);
    public Color allyTelegraphColor = new Color(0.25f, 0.5f, 0.95f, 0.8f);

    [Header("涂改带")]
    [Tooltip("涂改带保留多久（秒）")]
    public float tapeLife = 2f;
    [Tooltip("涂改带的半宽（世界单位，擦线 / 擦子弹的范围）")]
    public float tapeHalfWidth = 0.18f;
    [Tooltip("每隔多远贴一段（世界单位）")]
    public float tapeSpacing = 0.3f;

    enum Mode { Rest, Telegraph, Drive }
    Mode mode = Mode.Rest;
    float timer;
    Vector2 runDir = Vector2.right;
    float runLeft;
    float tapeDist;
    bool wasAlly;
    LineRenderer line;
    readonly List<Vector2> linePts = new List<Vector2>();
    static Material lineMat;

    public bool Driving { get { return mode == Mode.Drive; } }
    public bool Telegraphing { get { return mode == Mode.Telegraph; } }
    public Vector2 RunDirection { get { return runDir; } }

    protected override void Awake()
    {
        base.Awake();
        timer = dashCountdown * Random.Range(0.3f, 0.7f);
        Transform old = transform.Find("Telegraph"); // Layered 分身复制体已经带着一条
        if (old != null) line = old.GetComponent<LineRenderer>();
        if (line == null)
        {
            if (lineMat == null) lineMat = new Material(Shader.Find("Sprites/Default"));
            line = RedPenDoodle.NewLine(transform, "Telegraph", lineMat, sr != null ? sr.sortingLayerID : 0, sr != null ? sr.sortingOrder - 1 : 0);
        }
        line.enabled = false;
    }

    // 就位后不游走，移动都在 Tick 里
    protected override void Move()
    {
        if (!inPosition) base.Move();
        else CheckRange();
    }

    protected override void Tick(float dt)
    {
        if (IsAlly != wasAlly)
        {
            wasAlly = IsAlly;
            if (IsAlly) StartRun(-runDir, mode == Mode.Drive); // 倒戈：掉头
            else if (mode == Mode.Telegraph) { mode = Mode.Rest; timer = dashCountdown; }
        }
        switch (mode)
        {
            case Mode.Rest:
                timer -= dt;
                if (timer > 0f) break;
                Transform t = AttackTarget();
                Vector2 to = t != null ? (Vector2)t.position - (Vector2)transform.position : Random.insideUnitCircle;
                StartRun(to, false);
                break;
            case Mode.Telegraph:
                timer -= dt;
                if (timer <= 0f) { mode = Mode.Drive; tapeDist = 0f; }
                break;
            case Mode.Drive:
                float step = Mathf.Min(dashSpeed * dt, runLeft);
                Vector2 from = transform.position;
                transform.position += (Vector3)(runDir * step);
                runLeft -= step;
                tapeDist += step;
                float gap = Mathf.Max(0.05f, tapeSpacing);
                while (tapeDist >= gap)
                {
                    tapeDist -= gap;
                    TapeTrail.Add(from + runDir * (step - tapeDist), runDir, gap, tapeHalfWidth, tapeLife, IsAlly);
                }
                if (runLeft <= 1e-4f) { mode = Mode.Rest; timer = dashCountdown; }
                break;
        }
        ShowTelegraph();
    }

    /// <summary>定好方向和距离；now = true 不预警直接开（行驶中倒戈掉头）。</summary>
    void StartRun(Vector2 dir, bool now)
    {
        Rect area = Area();
        Vector2 pos = transform.position;
        runDir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.right;
        runLeft = DistanceToEdge(area, pos, runDir);
        if (runLeft < minRun)
        {
            // 已经贴着这一侧的边：改朝场地中心
            Vector2 c = area.center - pos;
            runDir = c.sqrMagnitude > 1e-4f ? c.normalized : Vector2.right;
            runLeft = Mathf.Max(DistanceToEdge(area, pos, runDir), minRun);
        }
        direction = runDir;
        Rotate(direction);
        if (sr != null) sr.flipY = runDir.x < 0f; // 朝左开时别倒着
        tapeDist = 0f;
        mode = now ? Mode.Drive : Mode.Telegraph;
        timer = Mathf.Max(0f, telegraphTime);
    }

    /// <summary>从 p 沿 d 走到 area 边缘的距离（p 在外面时是走到远侧边缘的距离）。</summary>
    static float DistanceToEdge(Rect area, Vector2 p, Vector2 d)
    {
        float best = float.MaxValue;
        if (d.x > 1e-4f) best = Mathf.Min(best, (area.xMax - p.x) / d.x);
        else if (d.x < -1e-4f) best = Mathf.Min(best, (area.xMin - p.x) / d.x);
        if (d.y > 1e-4f) best = Mathf.Min(best, (area.yMax - p.y) / d.y);
        else if (d.y < -1e-4f) best = Mathf.Min(best, (area.yMin - p.y) / d.y);
        return best < float.MaxValue ? Mathf.Max(0f, best) : 0f;
    }

    void ShowTelegraph()
    {
        if (line == null) return;
        if (mode != Mode.Telegraph) { line.enabled = false; return; }
        // 从车头伸出的箭头，越接近起步越长
        float k = 1f - Mathf.Clamp01(timer / Mathf.Max(0.01f, telegraphTime));
        Vector2 a = (Vector2)transform.position + runDir * 0.45f;
        Vector2 b = a + runDir * Mathf.Lerp(0.6f, Mathf.Min(2.4f, Mathf.Max(0.6f, runLeft)), k);
        Vector2 n = new Vector2(-runDir.y, runDir.x) * 0.2f;
        linePts.Clear();
        linePts.Add(a); linePts.Add(b);
        linePts.Add(b - runDir * 0.28f + n); linePts.Add(b);
        linePts.Add(b - runDir * 0.28f - n);
        RedPenDoodle.SetLine(line, linePts, IsAlly ? allyTelegraphColor : telegraphColor, 0.07f);
    }
}
