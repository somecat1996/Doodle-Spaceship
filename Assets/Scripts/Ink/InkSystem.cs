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
    [Tooltip("画线用的鼠标键：0 左 1 右 2 中（右键用于技能）")]
    public int drawMouseButton = 0;
    [Tooltip("鼠标在可点击的 UI（按钮等）上时不开始画线")]
    public bool blockOverUI = true;

    [Header("画线")]
    [Tooltip("相邻采样点间距（单位）")]
    public float pointSpacing = 0.2f;
    public float lineWidth = 0.08f;
    public Color inkColor = new Color(0.08f, 0.12f, 0.38f, 1f);
    [Tooltip("墨线的 Sorting Layer 名称，找不到时用默认层")]
    public string sortingLayerName = "Gameobject";
    [Tooltip("墨线所在的物理层。默认 2（Ignore Raycast）：不触发飞船的 Cinemachine 碰撞震动，且 2D 碰撞矩阵中与子弹所在的 Default 层可碰撞")]
    public int strokeLayer = 2;
    public int sortingOrder = 10;

    [Header("笔迹质感")]
    [Tooltip("是否给墨线贴程序生成的墨迹纹理（颗粒/断墨）")]
    public bool useInkTexture = true;
    [Tooltip("墨迹颗粒强度：0 纯色，1 很粗糙")]
    [Range(0f, 1f)] public float inkGrain = 0.55f;
    [Tooltip("纹理沿线平铺一次对应的长度（单位）")]
    public float inkTextureTileLength = 0.4f;
    [Tooltip("线宽随飞船移动速度变化（快细慢粗，只影响显示，不影响碰撞）")]
    public bool widthBySpeed = true;
    [Tooltip("速度低于此值时为最粗（单位/秒）")]
    public float slowPenSpeed = 3f;
    [Tooltip("速度高于此值时为最细（单位/秒）")]
    public float fastPenSpeed = 30f;
    [Tooltip("慢速时的线宽倍率")]
    public float slowWidthScale = 1.2f;
    [Tooltip("快速时的线宽倍率")]
    public float fastWidthScale = 0.7f;
    [Tooltip("起笔/收笔收细的比例（0 不收细）")]
    [Range(0f, 1f)] public float strokeTaper = 0.45f;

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

    [Tooltip("闭合多边形的最小面积，小于此值视为手抖，不触发")]
    public float minLoopArea = 0.3f;
    [Tooltip("拐角处反弹法线的混合半径：子弹最近点离拐点小于此距离时，与相邻线段的法线混合（拐点处为两者平均）")]
    public float cornerBlendRadius = 0.15f;

    [Header("画圈")]
    [Tooltip("自动闭合距离：笔尖回到本笔较早位置这么近时，即使没有真正交叉也算画圈（0 关闭）")]
    public float autoCloseDistance = 1.2f;
    [Tooltip("自动闭合时圈的最小\"圆度\"（4πA/P²，圆=1，细长条≈0），防止沿原路折返时误触发")]
    public float autoCloseMinRoundness = 0.25f;
    [Tooltip("敌人中心在圈外但离圈边小于此距离时也算圈中")]
    public float enemyLoopMargin = 0.5f;
    [Tooltip("一笔长度超过此值后，在起点显示自动闭合范围提示圈（0 不显示）")]
    public float closeHintMinLength = 2f;
    public Color closeHintColor = new Color(0.08f, 0.12f, 0.38f, 0.35f);
    [Tooltip("对圈内敌人造成的伤害")]
    public int loopDamage = 2;
    [Tooltip("画圈成功时返还的墨水 = 圈周长 × 此比例（鼓励连续画圈）")]
    public float loopInkRefundRatio = 0.5f;
    [Tooltip("每圈到一个敌人额外返还的墨水")]
    public float loopInkRefundPerEnemy = 2f;
    [Tooltip("一个圈里圈到的 Boss 目标（本体、部位）最多按几个敌人算返还墨水（防止圈住整个 Boss 刷墨水）")]
    public int loopInkRefundBossTargetsMax = 1;
    [Tooltip("自动闭合时排除最近画过的路径长度 = 闭合距离 × 此倍数（越小越容易闭合小圈）")]
    public float autoCloseRecentPathFactor = 2f;
    [Tooltip("画圈成功时轮廓的颜色")]
    public Color loopFlashColor = new Color(0.25f, 0.45f, 1f, 0.9f);
    [Tooltip("（旧版轮廓闪光时长，现由 loopFillDuration 控制整个画圈特效；保留字段以兼容）")]
    public float loopFlashDuration = 0.35f;
    [Tooltip("画圈成功时圈内填充的颜色（半透明）")]
    public Color loopFillColor = new Color(0.3f, 0.5f, 1f, 0.35f);
    [Tooltip("画圈特效（填充 + 轮廓）的总时长（秒）")]
    public float loopFillDuration = 0.55f;
    [Tooltip("画圈特效向外扩张的比例（0.12 = 放大 12%）")]
    public float loopPulseScale = 0.12f;
    [Tooltip("画圈成功时的屏幕震动幅度（单位），0 关闭")]
    public float loopShakeAmplitude = 0.08f;
    [Tooltip("每伤到一个敌人额外增加的震动幅度")]
    public float loopShakePerEnemy = 0.04f;
    [Tooltip("震动幅度上限")]
    public float loopShakeMax = 0.25f;
    [Tooltip("震动时长（秒）")]
    public float loopShakeDuration = 0.2f;

    [Header("界面（uGUI，按 hudReferenceResolution 缩放）")]
    [Tooltip("距屏幕左下角的偏移（参考分辨率下的像素）")]
    public Vector2 guiOffset = new Vector2(28f, 24f);
    public Vector2 inkBarSize = new Vector2(300f, 22f);
    public Vector2 hudReferenceResolution = new Vector2(1920f, 1080f);
    public int hudSortingOrder = 50;
    public int hudFontSize = 30;
    [Tooltip("已停用：运行时 UI 统一用 Unity 自带 LegacyRuntime 字体（UIFont）")]
    public Font hudFont;
    [Tooltip("已停用（保留字段兼容场景数据）")]
    public string hudFontName = "MEllybO0_fONt";
    public Color hudTextColor = new Color(0.08f, 0.12f, 0.38f, 1f);
    public Color hudBarBackColor = new Color(1f, 1f, 1f, 0.55f);
    public Color hudTrailColor = new Color(0.45f, 0.55f, 0.85f, 0.7f);
    [Tooltip("墨水耗尽、等待松开右键时的颜色")]
    public Color hudExhaustedColor = new Color(0.8f, 0.15f, 0.15f, 1f);

    // ---------------- 运行时状态 ----------------

    float ink;
    InkStroke current;
    bool waitForRelease;     // 墨水耗尽后需要松开画线键才能再画
    bool waitForInputRelease; // 被 UI / 暂停 / 选卡挡住时按下的画线键：松开后才允许落笔
    GameObject player;
    LineRenderer closeHint;  // 起点处的自动闭合提示圈
    Material lineMaterial;   // 纯色线材质（提示圈、画圈特效）
    Material inkMaterial;    // 带墨迹纹理的墨线材质
    Texture2D inkTexture;
    InkHud hud;
    InkCameraShake shake;
    Vector2 lastPenPos;
    bool hasLastPen;
    float penSpeed;          // 平滑后的笔速（单位/秒）
    int? sortingLayerId;
    GameController gameController;

    InkPens pens;

    readonly List<Vector2> polyBuffer = new List<Vector2>();

    /// <summary>四支笔的参数（Awake 时挂在本物体上）。</summary>
    public InkPens Pens { get { return pens; } }

    /// <summary>当前的笔：本局 RunStats.pen（局内 Pen 槽，F5 循环切换）；没有 RunManager 时为 Pencil。</summary>
    public PenType CurrentPen
    {
        get
        {
            RunManager run = RunManager.Instance;
            return run != null && run.Stats != null ? run.Stats.pen : PenType.Pencil;
        }
    }

    public Material LineMaterial { get { return lineMaterial; } }
    /// <summary>墨线（可碰撞的笔画）使用的带纹理材质；关闭纹理时等于 LineMaterial。</summary>
    public Material InkMaterial { get { return inkMaterial; } }
    /// <summary>墨水耗尽、等待玩家松开画线键。</summary>
    public bool WaitingForRelease { get { return waitForRelease; } }
    /// <summary>当前是否正在画一笔。</summary>
    public bool IsDrawing { get { return current != null; } }
    /// <summary>正在画的这一笔（没在画时为 null）；局内模组（Ruler &amp; Compass、Carbon Copy）读取。</summary>
    public InkStroke CurrentStroke { get { return current; } }
    public int? SortingLayerId { get { return sortingLayerId; } }
    public float Ink { get { return ink; } }
    /// <summary>本墨线系统创建以来画出的墨线总长度（世界单位，统计用）。</summary>
    public float TotalInkDrawn { get; private set; }
    /// <summary>外部（如 F9 调参面板）要求屏蔽画线输入：为 true 时不能开始新的一笔，正在画的一笔立即结束；
    /// 屏蔽期间按下的画线键要松开后才能再画。</summary>
    public bool ExternalInputBlock { get; set; }

    /// <summary>
    /// 设置墨水上限和每秒恢复量（例如由飞船升级决定）。
    /// refill 为 true 时把当前墨水装满到新上限，否则只把当前墨水截断到新上限以内。
    /// </summary>
    public void SetInkStats(float newMaxInk, float newRegenPerSecond, bool refill)
    {
        maxInk = Mathf.Max(0.1f, newMaxInk);
        inkRegenPerSecond = Mathf.Max(0f, newRegenPerSecond);
        ink = refill ? maxInk : Mathf.Min(ink, maxInk);
    }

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
            if (s == null || !s.IsSolid || !s.ReflectsRaycasts) continue; // 钢笔墨线不挡激光和 Dog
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
        if (useInkTexture)
        {
            inkTexture = InkTexture.CreateStrokeTexture(64, 16, inkGrain, 12345);
            inkMaterial = new Material(lineMaterial);
            inkMaterial.name = "InkStrokeMaterial";
            inkMaterial.mainTexture = inkTexture;
        }
        else
        {
            inkMaterial = lineMaterial;
        }

        sortingLayerId = null;
        foreach (SortingLayer l in SortingLayer.layers)
        {
            if (l.name == sortingLayerName)
            {
                sortingLayerId = l.id;
                break;
            }
        }

        shake = gameObject.AddComponent<InkCameraShake>();
        pens = GetComponent<InkPens>();
        if (pens == null) pens = gameObject.AddComponent<InkPens>();
    }

    void Start()
    {
        // 放在 Start：保证场景里的 UI（引用了项目字体）已加载
        hud = InkHud.Create(this);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (hud != null) Destroy(hud.gameObject);
        if (inkMaterial != null && inkMaterial != lineMaterial) Destroy(inkMaterial);
        if (lineMaterial != null) Destroy(lineMaterial);
        if (inkTexture != null) Destroy(inkTexture);
    }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey))
            SetEnabled(!inkEnabled);

        if (!inkEnabled) return;

        if (player == null)
            player = TargetService.Player; // 玩家死亡后不再每帧按标签查找

        UpdatePenSpeed();
        UpdateStroke();
        UpdateCloseHint();
    }

    /// <summary>平滑估计飞船（笔尖）的移动速度，用于线宽变化。</summary>
    void UpdatePenSpeed()
    {
        if (player == null)
        {
            hasLastPen = false;
            return;
        }
        Vector2 p = player.transform.position;
        float dt = Time.deltaTime;
        if (hasLastPen && dt > 1e-5f)
        {
            float inst = (p - lastPenPos).magnitude / dt;
            penSpeed = Mathf.Lerp(penSpeed, inst, 1f - Mathf.Exp(-dt * 12f));
        }
        lastPenPos = p;
        hasLastPen = true;
    }

    /// <summary>当前笔速对应的线宽倍率。</summary>
    float CurrentWidthScale()
    {
        if (!widthBySpeed) return 1f;
        float k = Mathf.InverseLerp(slowPenSpeed, fastPenSpeed, penSpeed);
        return Mathf.Lerp(slowWidthScale, fastWidthScale, k);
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

    void OnEnable()
    {
        // 选卡面板关闭后 RunManager 会重新启用本组件：若画线键仍按着（刚点完卡片），等松开再落笔
        waitForInputRelease = Input.GetMouseButton(drawMouseButton);
    }

    /// <summary>当前是否禁止开始新的一笔：暂停、选卡，或鼠标在可点击的 UI 上。</summary>
    bool StartBlocked()
    {
        if (Time.timeScale <= 0f) return true;
        if (ExternalInputBlock) return true;
        RunManager run = RunManager.Instance;
        if (run != null && run.IsChoosing) return true;
        return blockOverUI && PointerOverClickableUI();
    }

    static readonly List<UnityEngine.EventSystems.RaycastResult> uiHits = new List<UnityEngine.EventSystems.RaycastResult>();
    static UnityEngine.EventSystems.PointerEventData uiPointer;
    static UnityEngine.EventSystems.EventSystem uiPointerOwner;

    /// <summary>
    /// 鼠标是否在可交互的 UI 上。只认 Selectable（按钮、滑条等），
    /// 避免 HUD 上某张 raycastTarget 的装饰图片把整个画面挡住导致永远画不了线。
    /// </summary>
    static bool PointerOverClickableUI()
    {
        UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null || !es.IsPointerOverGameObject()) return false;
        if (uiPointer == null || uiPointerOwner != es) { uiPointer = new UnityEngine.EventSystems.PointerEventData(es); uiPointerOwner = es; }
        uiPointer.position = Input.mousePosition;
        uiHits.Clear();
        es.RaycastAll(uiPointer, uiHits);
        for (int i = 0; i < uiHits.Count; i++)
        {
            GameObject go = uiHits[i].gameObject;
            if (go == null) continue;
            UnityEngine.UI.Selectable sel = go.GetComponentInParent<UnityEngine.UI.Selectable>();
            if (sel != null && sel.IsInteractable()) return true;
        }
        return false;
    }

    void UpdateStroke()
    {

        bool held = player != null && (Input.GetMouseButton(drawMouseButton) || (DebugSteer.Active && DebugSteer.PenHeld));
        if (!held)
        {
            waitForRelease = false;
            waitForInputRelease = false;
        }
        else if (current == null && !waitForInputRelease && StartBlocked())
        {
            // 在 UI / 暂停 / 选卡时按着画线键：这次按住都不落笔，松开后才能画
            waitForInputRelease = true;
        }

        if (current != null && ExternalInputBlock)
        {
            // 外部屏蔽（调参面板打开）：结束当前这一笔，按着的键要松开后才能再画
            EndStroke();
            waitForInputRelease = held;
        }

        // T13：笔尖在修正液里不能画线：当前这一笔在边缘断开，离开修正液后（仍按着）重新起笔
        bool whitedOut = player != null && WhiteOutPuddle.BlocksDrawing(player.transform.position);
        if (current != null && whitedOut) EndStroke();

        if (current != null)
        {
            if (!held)
                EndStroke();
            else
                ExtendStroke(player.transform.position);
        }
        else if (held && !whitedOut && !waitForRelease && !waitForInputRelease && ink >= minInkToStart)
        {
            current = InkStroke.Create(this, player.transform.position);
        }

        // 不画线时恢复墨水
        if (current == null)
            ink = Mathf.Min(maxInk, ink + inkRegenPerSecond * Time.deltaTime);
    }

    /// <summary>增加墨水（不超过上限），供局内模组（擦弹回墨等）使用。</summary>
    public void AddInk(float amount)
    {
        if (amount <= 0f) return;
        ink = Mathf.Min(maxInk, ink + amount);
    }

    readonly List<BasicEnemy> loopEnemies = new List<BasicEnemy>(); // 画圈结算时的圈内敌人（复用）
    readonly List<BasicEnemy> loopFlipped = new List<BasicEnemy>(); // 辣条：这次画圈新倒戈的敌人（复用）
    readonly List<IBossTarget> loopBossTargets = new List<IBossTarget>(); // 画圈结算时遍历 Boss 目标（复用）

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
        {
            PenStyle st = current.Style;
            current.Finish(strokeLifetime * (st != null ? Mathf.Max(0.1f, st.lifetimeMult) : 1f), fadeDuration);
        }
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
            // 每单位长度消耗 cost 墨水（修正带更费墨）
            float cost = current.Style != null ? Mathf.Max(0.01f, current.Style.inkCostMult) : 1f;
            float step = Mathf.Min(spacing, ink / cost);
            if (step <= 1e-4f)
            {
                waitForRelease = true;
                EndStroke();
                return;
            }

            Vector2 next = last + delta / dist * step;
            ink = Mathf.Max(0f, ink - step * cost);
            TotalInkDrawn += step; // 统计的是画线长度，不是墨水消耗

            if (CheckLoop(last, next))
                return; // 形成闭合，整笔已销毁

            current.AddPoint(next, CurrentWidthScale());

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
        int gap = Mathf.CeilToInt(autoCloseDistance * autoCloseRecentPathFactor / Mathf.Max(0.01f, pointSpacing));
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

    /// <summary>调试 / 自动验收用：直接按给定多边形结算一次画圈（不扣墨水、不检查圆度）。</summary>
    public void DebugResolveLoop(List<Vector2> poly)
    {
        if (poly == null || poly.Count < 3) return;
        ResolveLoop(poly);
    }

    /// <summary>圈内子弹销毁，圈内敌人受伤并给钱。</summary>
    void ResolveLoop(List<Vector2> poly)
    {
        InkLoopEffect.Create(this, poly, lineMaterial);

        BasicBullet[] bullets = FindObjectsByType<BasicBullet>(FindObjectsSortMode.None);
        foreach (BasicBullet b in bullets)
        {
            if (b != null && InkGeometry.PointInPolygon(b.transform.position, poly))
                b.Die();
        }

        if (gameController == null)
            gameController = TargetService.GameController;

        int enemiesHit = 0;
        loopEnemies.Clear();
        BasicEnemy[] enemies = FindObjectsByType<BasicEnemy>(FindObjectsSortMode.None);
        foreach (BasicEnemy e in enemies)
        {
            if (e == null || e.health <= 0 || e.IsDead || e.IsDropping) continue; // 本帧已死的、降落中的跳过
            Vector2 ep = e.transform.position;
            bool inside = InkGeometry.PointInPolygon(ep, poly)
                          || (enemyLoopMargin > 0f && InkGeometry.DistanceToPolygonEdge(ep, poly) <= enemyLoopMargin);
            if (inside) loopEnemies.Add(e);
        }

        // 辣条（T35）：先挑倒戈名额（扣血之前），被选中的敌人这次不受画圈伤害、不给画圈金币；没轮到名额的照常扣血
        RunManager run = RunManager.Instance;
        loopFlipped.Clear();
        bool flipFirst = CurrentPen == PenType.SpicyStrip && run != null;
        if (flipFirst)
        {
            run.FlipEnemiesInLoop(poly, loopEnemies, loopFlipped);
            run.LoopFlipsResolved = true; // 随后的 OnLoopClosed 不再处理倒戈
            enemiesHit += loopFlipped.Count; // 墨水返还：倒戈的也算圈到的敌人
        }

        foreach (BasicEnemy e in loopEnemies)
        {
            if (e == null || e.health <= 0 || e.IsDead) continue; // 圈里别的敌人死时连带打死的
            if (e.IsAlly) continue; // 策反中的敌人（含刚被辣条倒戈的）是自己人：画圈不伤害（只刷新策反时间）
            int money = e.money;
            e.Hurt(loopDamage);
            enemiesHit++;
            if (gameController != null)
                gameController.AddMoney(money);
        }

        // Boss 本体和部位（PageBoss 伤害模型）：圈住就按画圈伤害结算，本体由 Boss 自己乘本体倍率
        int bossHit = 0;
        TargetService.CopyBossTargets(loopBossTargets);
        for (int i = 0; i < loopBossTargets.Count; i++)
        {
            IBossTarget t = loopBossTargets[i];
            if (t == null || !t.CanBeHit || !t.OverlapsLoop(poly, enemyLoopMargin)) continue;
            Transform at = t.AimTransform;
            Vector2 p = at != null ? (Vector2)at.position : InkGeometry.PolygonCenter(poly);
            if (t.TakeBossHit(new BossHitInfo(loopDamage, BossDamageSource.Loop, gameObject, Vector2.zero, p)) > 0) bossHit++;
        }
        loopBossTargets.Clear();
        enemiesHit += Mathf.Min(bossHit, Mathf.Max(0, loopInkRefundBossTargetsMax));

        // 返还墨水：圈越大、圈到的敌人越多返还越多，便于连续画圈
        float refund = InkGeometry.PolygonPerimeter(poly) * loopInkRefundRatio + loopInkRefundPerEnemy * enemiesHit;
        ink = Mathf.Min(maxInk, ink + Mathf.Max(0f, refund));

        // 局内模组钩子：圈内敌人列表（含本次被画圈打死的、被辣条倒戈的，订阅方自行按 health / IsAlly 过滤）
        try
        {
            CombatEvents.RaiseLoopClosed(poly, loopEnemies);
        }
        finally
        {
            if (flipFirst) run.LoopFlipsResolved = false;
            loopFlipped.Clear();
        }

        // 屏幕震动：圈到的敌人越多越强
        if (shake != null && loopShakeAmplitude > 0f)
            shake.Shake(Mathf.Min(loopShakeMax, loopShakeAmplitude + loopShakePerEnemy * enemiesHit), loopShakeDuration);
    }

    // 屏幕显示（墨水条、状态文字）见 InkHud.cs（uGUI）
}
