using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 墨线玩法原型：按住右键时飞船变成一支笔，画出的墨线可以反弹子弹，
/// 画成闭合的圈可清除圈内子弹并伤害圈内敌人。F1 开关整个系统。
/// 在名为 Main 的场景加载时自动创建，无需修改场景文件。
/// </summary>
public class InkSystem : MonoBehaviour
{
    // ---------------- 自动创建 ----------------

    const string TargetSceneName = "Main";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
#if INK_DISABLED
        // 在 Player Settings 的 Scripting Define Symbols 中加入 INK_DISABLED 可完全不创建墨线系统（用于排查卡顿/对比）
        return;
#endif
        // 先取消再订阅，防止关闭 Domain Reload 时重复订阅
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreate(scene);
    }

    static void TryCreate(Scene scene)
    {
        if (!scene.IsValid() || scene.name != TargetSceneName) return;
        if (FindAnyObjectByType<InkSystem>() != null) return; // 已存在（例如手动放进了场景）就不重复创建
        GameObject go = new GameObject("InkSystem");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<InkSystem>();
    }

    // ---------------- 可调参数 ----------------

    [Header("开关")]
    [Tooltip("墨线系统是否开启（F1 切换）")]
    public bool inkEnabled = true;
    public KeyCode toggleKey = KeyCode.F1;
    [Tooltip("画线用的鼠标键：0 左 1 右 2 中（左键已被技能占用）")]
    public int drawMouseButton = 1;

    [Header("画线")]
    [Tooltip("相邻采样点间距（单位）")]
    public float pointSpacing = 0.2f;
    public float lineWidth = 0.08f;
    public Color inkColor = new Color(0.08f, 0.12f, 0.38f, 1f);
    [Tooltip("墨线的 Sorting Layer 名称，找不到时用默认层")]
    public string sortingLayerName = "Gameobject";
    public int sortingOrder = 10;

    [Header("墨水")]
    [Tooltip("墨水上限（按线长计）")]
    public float maxInk = 12f;
    [Tooltip("不画线时每秒恢复的墨水")]
    public float inkRegenPerSecond = 4f;
    [Tooltip("开始新的一笔所需的最少墨水")]
    public float minInkToStart = 0.2f;

    [Header("留存")]
    [Tooltip("一笔画完后的总留存时间（秒）")]
    public float strokeLifetime = 4f;
    [Tooltip("留存时间末尾的淡出时长（秒）")]
    public float fadeDuration = 1f;

    [Header("反弹")]
    [Tooltip("EdgeCollider2D 的边缘半径，略加粗以免高速子弹穿过")]
    public float edgeRadius = 0.05f;
    [Tooltip("子弹反弹后忽略墨线碰撞的时间（秒）")]
    public float reflectLockTime = 0.1f;
    [Tooltip("反弹后子弹中心离线的最小距离")]
    public float pushOutDistance = 0.05f;

    [Header("画圈")]
    [Tooltip("闭合多边形的最小面积，小于此值视为手抖，不触发")]
    public float minLoopArea = 0.3f;
    [Tooltip("自动闭合距离：笔尖回到本笔较早位置这么近时，即使没有真正交叉也算画圈（0 关闭）")]
    public float autoCloseDistance = 0.8f;
    [Tooltip("自动闭合时圈的最小\"圆度\"（4πA/P²，圆=1，细长条≈0），防止沿原路折返时误触发")]
    public float autoCloseMinRoundness = 0.25f;
    [Tooltip("敌人中心在圈外但离圈边小于此距离时也算圈中")]
    public float enemyLoopMargin = 0.3f;
    [Tooltip("一笔长度超过此值后，在起点显示自动闭合范围提示圈（0 不显示）")]
    public float closeHintMinLength = 2f;
    public Color closeHintColor = new Color(0.08f, 0.12f, 0.38f, 0.35f);
    [Tooltip("对圈内敌人造成的伤害")]
    public int loopDamage = 1;
    public Color loopFlashColor = new Color(0.25f, 0.45f, 1f, 0.9f);
    public float loopFlashDuration = 0.35f;

    [Header("界面")]
    public Vector2 guiOffset = new Vector2(16f, 16f); // 距屏幕左下角
    public Vector2 inkBarSize = new Vector2(180f, 14f);

    // ---------------- 运行时状态 ----------------

    float ink;
    InkStroke current;
    bool waitForRelease;     // 墨水耗尽后需要松开右键才能再画
    GameObject player;
    LineRenderer closeHint;  // 起点处的自动闭合提示圈
    Material lineMaterial;
    int? sortingLayerId;
    GameController gameController;

    readonly List<Vector2> polyBuffer = new List<Vector2>();

    public Material LineMaterial { get { return lineMaterial; } }
    public int? SortingLayerId { get { return sortingLayerId; } }
    public float Ink { get { return ink; } }

    /// <summary>当前场景中的墨线系统（可能为 null）。</summary>
    public static InkSystem Instance { get; private set; }

    /// <summary>
    /// 沿射线检测墨线（供激光等非刚体攻击使用）。
    /// 命中时返回 true，hitDist 为距离，normal 为朝向射线来向一侧的线段法线。
    /// </summary>
    public bool RaycastInk(Vector2 origin, Vector2 dir, float maxDist, out float hitDist, out Vector2 normal)
    {
        hitDist = maxDist;
        normal = Vector2.zero;
        if (!inkEnabled || maxDist <= 0f) return false;

        dir = dir.normalized;
        Vector2 end = origin + dir * maxDist;
        bool hit = false;
        for (int c = 0; c < transform.childCount; c++)
        {
            InkStroke s = transform.GetChild(c).GetComponent<InkStroke>();
            if (s == null || !s.IsSolid) continue;
            List<Vector2> pts = s.Points;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 p;
                float t;
                if (!InkGeometry.SegmentIntersect(origin, end, pts[i], pts[i + 1], out p, out t)) continue;
                float d = t * maxDist;
                if (d > 1e-3f && d < hitDist)
                {
                    hitDist = d;
                    Vector2 seg = pts[i + 1] - pts[i];
                    normal = new Vector2(-seg.y, seg.x).normalized;
                    hit = true;
                }
            }
        }
        if (hit && Vector2.Dot(normal, dir) > 0f)
            normal = -normal;
        return hit;
    }

    void Awake()
    {
        Instance = this;
        ink = maxInk;
        lineMaterial = new Material(Shader.Find("Sprites/Default"));

        sortingLayerId = null;
        foreach (SortingLayer l in SortingLayer.layers)
        {
            if (l.name == sortingLayerName)
            {
                sortingLayerId = l.id;
                break;
            }
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (lineMaterial != null) Destroy(lineMaterial);
    }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey))
            SetEnabled(!inkEnabled);

        if (!inkEnabled) return;

        if (player == null)
            player = GameObject.FindGameObjectWithTag("Player");

        UpdateStroke();
        UpdateCloseHint();
    }

    /// <summary>在当前这一笔的起点显示自动闭合范围，提示玩家"回到这里就能闭合"。</summary>
    void UpdateCloseHint()
    {
        bool show = current != null && autoCloseDistance > 0f && closeHintMinLength > 0f
                    && (current.Count - 1) * pointSpacing >= closeHintMinLength;
        if (!show)
        {
            if (closeHint != null) closeHint.enabled = false;
            return;
        }

        if (closeHint == null)
        {
            GameObject go = new GameObject("InkCloseHint");
            go.transform.SetParent(transform, false);
            closeHint = go.AddComponent<LineRenderer>();
            closeHint.useWorldSpace = true;
            closeHint.loop = true;
            closeHint.material = lineMaterial;
            closeHint.widthMultiplier = lineWidth * 0.6f;
            closeHint.startColor = closeHintColor;
            closeHint.endColor = closeHintColor;
            if (sortingLayerId.HasValue) closeHint.sortingLayerID = sortingLayerId.Value;
            closeHint.sortingOrder = sortingOrder - 1;
            closeHint.positionCount = 24;
        }

        closeHint.enabled = true;
        Vector2 c = current.Points[0];
        for (int i = 0; i < 24; i++)
        {
            float a = i * Mathf.PI * 2f / 24f;
            closeHint.SetPosition(i, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * autoCloseDistance);
        }
    }

    void UpdateStroke()
    {

        bool held = player != null && Input.GetMouseButton(drawMouseButton);
        if (!held) waitForRelease = false;

        if (current != null)
        {
            if (!held)
                EndStroke();
            else
                ExtendStroke(player.transform.position);
        }
        else if (held && !waitForRelease && ink >= minInkToStart)
        {
            current = InkStroke.Create(this, player.transform.position);
        }

        // 不画线时恢复墨水
        if (current == null)
            ink = Mathf.Min(maxInk, ink + inkRegenPerSecond * Time.deltaTime);
    }

    /// <summary>开/关墨线系统。关闭时清空场上所有墨线。</summary>
    public void SetEnabled(bool on)
    {
        inkEnabled = on;
        if (!on)
        {
            current = null;
            closeHint = null;       // 随子物体一起销毁
            waitForRelease = false;
            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);
            ink = maxInk;
        }
    }

    void EndStroke()
    {
        if (current != null)
            current.Finish(strokeLifetime, fadeDuration);
        current = null;
    }

    /// <summary>按固定间距沿飞船轨迹补点，扣墨水，并检测闭合。</summary>
    void ExtendStroke(Vector2 pen)
    {
        float spacing = Mathf.Max(0.01f, pointSpacing);
        int guard = 0;
        while (current != null && guard++ < 200)
        {
            Vector2 last = current.LastPoint;
            Vector2 delta = pen - last;
            float dist = delta.magnitude;
            if (dist < spacing) break;

            // 墨水不足一个间距时，用剩余墨水画最后一小段，然后结束这一笔
            float step = Mathf.Min(spacing, ink);
            if (step <= 1e-4f)
            {
                waitForRelease = true;
                EndStroke();
                return;
            }

            Vector2 next = last + delta / dist * step;
            ink -= step;

            if (CheckLoop(last, next))
                return; // 形成闭合，整笔已销毁

            current.AddPoint(next);

            if (ink <= 1e-4f)
            {
                ink = 0f;
                waitForRelease = true;
                EndStroke();
                return;
            }
        }

        if (current != null)
            current.SetTip(pen);
    }

    /// <summary>
    /// 检测新线段 a→b 是否与同一笔中较早的、不相邻的线段相交。
    /// 相交且面积足够时触发画圈效果并返回 true。
    /// </summary>
    bool CheckLoop(Vector2 a, Vector2 b)
    {
        List<Vector2> pts = current.Points;
        int n = pts.Count;
        // 最后一段 (n-2, n-1) 与新线段共用端点，排除；只检查 i <= n-3
        int hitIndex = -1;
        float hitT = float.MaxValue;
        Vector2 hitPoint = Vector2.zero;
        for (int i = 0; i <= n - 3; i++)
        {
            Vector2 p;
            float t;
            if (InkGeometry.SegmentIntersect(a, b, pts[i], pts[i + 1], out p, out t) && t < hitT)
            {
                // 取沿新线段最先碰到的交点
                hitT = t;
                hitIndex = i;
                hitPoint = p;
            }
        }
        bool closed = false;
        if (hitIndex >= 0)
        {
            // 闭合多边形：交点 → pts[hitIndex+1] … pts[n-1] →（沿新线段回到交点）
            polyBuffer.Clear();
            polyBuffer.Add(hitPoint);
            for (int i = hitIndex + 1; i < n; i++)
                polyBuffer.Add(pts[i]);
            // 太小视为手抖，继续当普通线画
            closed = polyBuffer.Count >= 3 && InkGeometry.PolygonArea(polyBuffer) >= minLoopArea;
        }

        if (!closed)
            closed = TryAutoClose(pts, b);

        if (!closed) return false;

        ResolveLoop(polyBuffer);

        // 整笔立即消失；若仍按住右键，下一帧从飞船位置开始新的一笔
        Destroy(current.gameObject);
        current = null;
        return true;
    }

    /// <summary>
    /// 自动闭合：新点 b 回到本笔较早某点附近（autoCloseDistance 内）时，
    /// 用 pts[i] … pts[n-1], b 构成闭合多边形（b→pts[i] 自动连上）。
    /// 结果写入 polyBuffer。
    /// </summary>
    bool TryAutoClose(List<Vector2> pts, Vector2 b)
    {
        if (autoCloseDistance <= 0f) return false;

        int n = pts.Count;
        // 排除最近画的一段（路径长度约 3 倍闭合距离），否则笔尖总是"靠近"刚画的点
        int gap = Mathf.CeilToInt(autoCloseDistance * 3f / Mathf.Max(0.01f, pointSpacing));
        int lastAllowed = n - 1 - gap;
        float maxD2 = autoCloseDistance * autoCloseDistance;

        int best = -1;
        float bestD2 = float.MaxValue;
        for (int i = 0; i <= lastAllowed; i++)
        {
            float d2 = (pts[i] - b).sqrMagnitude;
            if (d2 <= maxD2 && d2 < bestD2)
            {
                bestD2 = d2;
                best = i;
            }
        }
        if (best < 0) return false;

        polyBuffer.Clear();
        for (int i = best; i < n; i++)
            polyBuffer.Add(pts[i]);
        polyBuffer.Add(b);
        if (polyBuffer.Count < 3) return false;

        float area = InkGeometry.PolygonArea(polyBuffer);
        if (area < minLoopArea) return false;

        // 圆度检查：沿原路折返形成的细长条不算圈
        float perimeter = InkGeometry.PolygonPerimeter(polyBuffer);
        float roundness = perimeter > 1e-4f ? 4f * Mathf.PI * area / (perimeter * perimeter) : 0f;
        return roundness >= autoCloseMinRoundness;
    }

    /// <summary>圈内子弹销毁，圈内敌人受伤并给钱。</summary>
    void ResolveLoop(List<Vector2> poly)
    {
        InkStroke.CreateFlash(this, poly);

        BasicBullet[] bullets = FindObjectsByType<BasicBullet>(FindObjectsSortMode.None);
        foreach (BasicBullet b in bullets)
        {
            if (b != null && InkGeometry.PointInPolygon(b.transform.position, poly))
                b.Die();
        }

        if (gameController == null)
        {
            GameObject gc = GameObject.FindGameObjectWithTag("GameController");
            if (gc != null) gameController = gc.GetComponent<GameController>();
        }

        BasicEnemy[] enemies = FindObjectsByType<BasicEnemy>(FindObjectsSortMode.None);
        foreach (BasicEnemy e in enemies)
        {
            if (e == null || e.health <= 0) continue; // 本帧已死的跳过
            Vector2 ep = e.transform.position;
            bool inside = InkGeometry.PointInPolygon(ep, poly)
                          || (enemyLoopMargin > 0f && InkGeometry.DistanceToPolygonEdge(ep, poly) <= enemyLoopMargin);
            if (!inside) continue;
            int money = e.money;
            e.Hurt(loopDamage);
            if (gameController != null)
                gameController.AddMoney(money);
        }
    }

    // ---------------- 屏幕显示 ----------------

    GUIStyle labelStyle;

    void OnGUI()
    {
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = 14;
            labelStyle.normal.textColor = new Color(0.1f, 0.1f, 0.3f, 1f);
        }

        float x = guiOffset.x;
        float yBottom = Screen.height - guiOffset.y;

        // 状态
        string status = inkEnabled ? "墨线：开启 (F1 关闭，右键画线)" : "墨线：关闭 (F1 开启)";
        GUI.Label(new Rect(x, yBottom - inkBarSize.y - 26f, 320f, 22f), status, labelStyle);

        if (!inkEnabled) return;

        // 墨水条
        Rect bg = new Rect(x, yBottom - inkBarSize.y, inkBarSize.x, inkBarSize.y);
        float ratio = maxInk > 0f ? Mathf.Clamp01(ink / maxInk) : 0f;
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.35f);
        GUI.DrawTexture(bg, Texture2D.whiteTexture);
        GUI.color = waitForRelease ? new Color(0.6f, 0.2f, 0.2f, 0.9f) : inkColor;
        GUI.DrawTexture(new Rect(bg.x + 1, bg.y + 1, (bg.width - 2) * ratio, bg.height - 2), Texture2D.whiteTexture);
        GUI.color = old;
    }
}
