using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 翻页动画：旧的一页从右下角掀起、卷过去，露出新的一页（网格变形 + 截图）。
///
/// 时序（只订阅 PageDirector 的事件，不改它的流程）：
///  1. PageTurnStarted（"PAGE CLEAR!" 停顿结束）：把主镜头渲染进 RenderTexture（只含世界，不含 HUD），
///     用一张贴满镜头的网格显示这张截图——画面看起来冻结；同时让玩家短暂无敌（覆盖 PageDirector 的
///     turnInDuration），并趁画面冻结生成下一页的纸面纹理。PageHud 自带的翻页遮罩被隐藏（CanvasGroup alpha 0）。
///  2. PageCleared（PageDirector 已清掉墨线、子弹、敌人）：底下的背景换成新纸面，然后 Time.timeScale = 0，
///     用不受暂停影响的时间播放约 1 秒的卷页动画，揭开下面真实的新纸面（飞船、铅笔屑和 "PAGE n" 横幅都在）。
///     动画结束后恢复 timeScale，PageDirector 的流程继续。
///  Esc 暂停或升级选卡时，卷页动画也停住；结束时只有没有被别的系统暂停才恢复 timeScale。
///
/// 卷页模型：圆柱卷曲。折线垂直于掀起方向 D，从右下角向左上推进；越过折线的部分绕半径 R 的圆柱翻到背面，
/// 背面用纸色绘制，折线下方的已揭开区域画一条阴影。网格每帧重算（约 1400 个顶点）。
/// </summary>
public class PageCurlEffect : MonoBehaviour
{
    /// <summary>翻页效果进行中（从截图到卷页结束）。</summary>
    public static bool IsBusy { get; private set; }

    [Header("卷页动画")]
    [Tooltip("卷页动画时长（秒，不受暂停影响）")]
    public float curlDuration = 1f;
    [Tooltip("卷曲圆柱的半径（世界单位）")]
    public float curlRadius = 0.9f;
    [Tooltip("掀起方向（度，0 = 向右，逆时针）。默认约 150°：从右下角掀向左上")]
    public float curlAngle = 150f;
    [Tooltip("网格列数 / 行数（越高卷曲越圆滑）")]
    public int gridColumns = 64;
    public int gridRows = 36;
    [Tooltip("纸背面的颜色")]
    public Color backColor = new Color(0.95f, 0.94f, 0.9f, 1f);
    [Tooltip("卷起的正面变暗程度")]
    [Range(0f, 1f)] public float frontCurlShade = 0.35f;
    [Tooltip("卷页下方阴影的宽度（世界单位）")]
    public float shadowWidth = 0.6f;
    [Range(0f, 1f)] public float shadowStrength = 0.35f;

    [Header("行为")]
    [Tooltip("卷页动画期间暂停游戏（Time.timeScale = 0）")]
    public bool pauseDuringCurl = true;
    [Tooltip("截图到清场之间（画面冻结时）让玩家无敌，避免看不见的子弹打到")]
    public bool invulnerableDuringTurn = true;
    [Tooltip("无敌时间 = PageDirector.turnInDuration + 这个值")]
    public float extraInvulnerableTime = 0.2f;
    [Tooltip("隐藏 PageHud 原来的横线纸滑动遮罩（由卷页动画代替）")]
    public bool hideHudPageCover = true;

    [Header("排序")]
    [Tooltip("卷页覆盖层的排序层（在所有世界物体之上，HUD 之下）")]
    public string overlaySortingLayer = "UI";
    public int overlaySortingOrder = 32000;

    enum State { Idle, Frozen, Curling }
    State state = State.Idle;
    bool pausedByUs;

    RenderTexture shot;
    GameObject root;
    Camera overlayCam;
    Mesh frontMesh, backMesh, shadowMesh;
    Material frontMat, backMat, shadowMat;
    Vector3[] verts;
    Vector2[] uvs;
    Color[] frontColors, backColors;
    float[] thetas;
    readonly List<int> frontTris = new List<int>();
    readonly List<int> backTris = new List<int>();
    int builtCols, builtRows;

    void Awake()
    {
        PageDirector.PageTurnStarted += OnPageTurnStarted;
        PageDirector.PageCleared += OnPageCleared;
    }

    void OnDestroy()
    {
        PageDirector.PageTurnStarted -= OnPageTurnStarted;
        PageDirector.PageCleared -= OnPageCleared;
        Cleanup();
        if (pausedByUs && Time.timeScale == 0f) Time.timeScale = 1f;
        pausedByUs = false;
        if (frontMat != null) Destroy(frontMat);
        if (backMat != null) Destroy(backMat);
        if (shadowMat != null) Destroy(shadowMat);
        if (frontMesh != null) Destroy(frontMesh);
        if (backMesh != null) Destroy(backMesh);
        if (shadowMesh != null) Destroy(shadowMesh);
        if (root != null) Destroy(root);
    }

    // ---------------- 事件 ----------------

    void OnPageTurnStarted(int fromPage)
    {
        if (hideHudPageCover) HideHudCover();

        Camera cam = Camera.main;
        if (cam != null && cam.orthographic && Capture(cam))
        {
            EnsureOverlay(cam);
            frontMat.mainTexture = shot;
            UpdateCurl(cam, 0f);
            root.SetActive(true);
            state = State.Frozen;
            IsBusy = true;
        }

        if (invulnerableDuringTurn) MakePlayerInvulnerable();

        // 画面冻结时生成下一页的纹理（这一帧的卡顿被截图挡住）
        if (PaperBackground.Instance != null) PaperBackground.Instance.Prepare(fromPage + 1);
    }

    void OnPageCleared(int nextPage)
    {
        if (PaperBackground.Instance != null) PaperBackground.Instance.ShowPage(nextPage);
        if (state != State.Frozen) return; // 没截到图：直接换纸，不播动画
        StartCoroutine(Curl());
    }

    void Update()
    {
        // 翻页被打断（玩家死亡、流程停止）时收起冻结画面，避免卡在截图上
        if (state == State.Frozen)
        {
            PageDirector pd = PageDirector.Instance;
            if (pd == null || pd.Phase != PageDirector.PagePhase.Turning) Cleanup();
        }
    }

    // ---------------- 卷页 ----------------

    IEnumerator Curl()
    {
        state = State.Curling;
        float t = 0f;
        while (t < curlDuration)
        {
            if (!ExternallyPaused())
            {
                if (pauseDuringCurl && Time.timeScale > 0f)
                {
                    Time.timeScale = 0f;
                    pausedByUs = true;
                }
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f); // 截断长帧，动画不跳
            }
            Camera cam = overlayCam != null ? overlayCam : Camera.main;
            if (cam != null) UpdateCurl(cam, Mathf.Clamp01(t / Mathf.Max(0.01f, curlDuration)));
            yield return null;
        }
        Cleanup(false);
        if (pausedByUs && !ExternallyPaused()) Time.timeScale = 1f;
        pausedByUs = false;
    }

    static bool ExternallyPaused()
    {
        GameController gc = TargetService.GameController;
        if (gc != null && gc.IsPaused) return true;
        RunManager rm = RunManager.Instance;
        return rm != null && rm.IsChoosing;
    }

    /// <summary>收起覆盖层并释放截图。stopCurl = false 用于卷页协程自己结束时（不能在协程里停掉自己）。</summary>
    void Cleanup(bool stopCurl = true)
    {
        if (stopCurl) StopAllCoroutines();
        if (root != null) root.SetActive(false);
        if (frontMat != null) frontMat.mainTexture = null;
        if (shot != null)
        {
            shot.Release();
            Destroy(shot);
            shot = null;
        }
        state = State.Idle;
        IsBusy = false;
    }

    bool Capture(Camera cam)
    {
        int w = Mathf.Max(16, cam.pixelWidth), h = Mathf.Max(16, cam.pixelHeight);
        shot = new RenderTexture(w, h, 24);
        shot.name = "PageCurlShot";
        RenderTexture prev = cam.targetTexture;
        cam.targetTexture = shot;
        cam.Render();
        cam.targetTexture = prev;
        return true;
    }

    // ---------------- 覆盖层 ----------------

    void EnsureOverlay(Camera cam)
    {
        if (root == null)
        {
            root = new GameObject("PageCurlOverlay");
            int layerId = SortingLayer.NameToID(overlaySortingLayer);
            if (!SortingLayer.IsValid(layerId))
                layerId = SortingLayer.layers.Length > 0 ? SortingLayer.layers[SortingLayer.layers.Length - 1].id : 0;

            Shader sh = Shader.Find("Sprites/Default");
            frontMat = new Material(sh) { name = "PageCurlFront" };
            backMat = new Material(sh) { name = "PageCurlBack", mainTexture = Texture2D.whiteTexture };
            shadowMat = new Material(sh) { name = "PageCurlShadow", mainTexture = Texture2D.whiteTexture };

            shadowMesh = NewPart("Shadow", shadowMat, layerId, overlaySortingOrder);
            frontMesh = NewPart("Front", frontMat, layerId, overlaySortingOrder + 1);
            backMesh = NewPart("Back", backMat, layerId, overlaySortingOrder + 2);
            root.SetActive(false);
        }

        // 挂在镜头下，跟着镜头走（含震屏）
        if (overlayCam != cam || root.transform.parent != cam.transform)
        {
            root.transform.SetParent(cam.transform, false);
            overlayCam = cam;
        }
        root.transform.localPosition = new Vector3(0f, 0f, cam.nearClipPlane + 0.5f);
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
    }

    Mesh NewPart(string name, Material mat, int layerId, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.sortingLayerID = layerId;
        mr.sortingOrder = order;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        Mesh m = new Mesh { name = "PageCurl" + name };
        m.MarkDynamic();
        mf.sharedMesh = m;
        return m;
    }

    /// <summary>按进度 t（0~1）重算卷页网格。坐标是镜头本地坐标（镜头中心为原点）。</summary>
    void UpdateCurl(Camera cam, float t)
    {
        int cols = Mathf.Max(2, gridColumns), rows = Mathf.Max(2, gridRows);
        int vc = (cols + 1) * (rows + 1);
        if (verts == null || builtCols != cols || builtRows != rows)
        {
            verts = new Vector3[vc];
            uvs = new Vector2[vc];
            frontColors = new Color[vc];
            backColors = new Color[vc];
            thetas = new float[vc];
            builtCols = cols;
            builtRows = rows;
            frontMesh.Clear();
            backMesh.Clear();
        }

        float hh = cam.orthographicSize, hw = hh * cam.aspect;
        Vector2 corner = new Vector2(hw, -hh); // 右下角
        float ang = curlAngle * Mathf.Deg2Rad;
        Vector2 D = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
        Vector2 P = new Vector2(-D.y, D.x);
        float R = Mathf.Max(0.05f, curlRadius);

        // 折线推进到最远角之外再多走一点，整张纸就完全翻出画面
        float L = 0f;
        L = Mathf.Max(L, Vector2.Dot(new Vector2(-hw, -hh) - corner, D));
        L = Mathf.Max(L, Vector2.Dot(new Vector2(-hw, hh) - corner, D));
        L = Mathf.Max(L, Vector2.Dot(new Vector2(hw, hh) - corner, D));
        float fEnd = L + R * 1.7f + 0.2f;
        float e = t * t * (3f - 2f * t);
        float f = Mathf.Lerp(-0.05f, fEnd, e);

        for (int j = 0; j <= rows; j++)
        {
            float v = (float)j / rows;
            for (int i = 0; i <= cols; i++)
            {
                float u = (float)i / cols;
                int k = j * (cols + 1) + i;
                Vector2 p0 = new Vector2(Mathf.Lerp(-hw, hw, u), Mathf.Lerp(-hh, hh, v));
                Vector2 rel = p0 - corner;
                float s = Vector2.Dot(rel, D), q = Vector2.Dot(rel, P);
                float x = s - f;
                float theta, s2;
                if (x >= 0f) { theta = 0f; s2 = s; }
                else
                {
                    float a = -x;
                    if (a < Mathf.PI * R) { theta = a / R; s2 = f - R * Mathf.Sin(theta); }
                    else { theta = Mathf.PI; s2 = f + (a - Mathf.PI * R); }
                }
                Vector2 pos = corner + D * s2 + P * q;
                verts[k] = new Vector3(pos.x, pos.y, 0f);
                uvs[k] = new Vector2(u, v);
                thetas[k] = theta;

                float cosT = Mathf.Cos(theta);
                float fb = 1f - frontCurlShade * Mathf.Clamp01(1f - cosT);
                frontColors[k] = new Color(fb, fb, fb, 1f);
                float bb = 0.8f + 0.17f * Mathf.Clamp01(-cosT); // θ = π（平铺的背面）时正好 0.97，明暗连续
                backColors[k] = new Color(backColor.r * bb, backColor.g * bb, backColor.b * bb, backColor.a);
            }
        }

        frontTris.Clear();
        backTris.Clear();
        for (int j = 0; j < rows; j++)
        {
            for (int i = 0; i < cols; i++)
            {
                int a0 = j * (cols + 1) + i, a1 = a0 + 1, b0 = a0 + cols + 1, b1 = b0 + 1;
                // 跨过圆柱轮廓线（θ = 90°）的格子同时放进正面和背面，背面画在上层，轮廓边缘就不会出现锯齿
                float tMin = Mathf.Min(Mathf.Min(thetas[a0], thetas[a1]), Mathf.Min(thetas[b0], thetas[b1]));
                float tMax = Mathf.Max(Mathf.Max(thetas[a0], thetas[a1]), Mathf.Max(thetas[b0], thetas[b1]));
                if (tMin <= Mathf.PI * 0.5f) AddQuad(frontTris, a0, a1, b0, b1);
                if (tMax > Mathf.PI * 0.5f) AddQuad(backTris, a0, a1, b0, b1);
            }
        }

        frontMesh.vertices = verts;
        frontMesh.uv = uvs;
        frontMesh.colors = frontColors;
        frontMesh.SetTriangles(frontTris, 0);
        frontMesh.bounds = new Bounds(Vector3.zero, new Vector3(hw * 6f, hh * 6f, 10f));

        backMesh.vertices = verts;
        backMesh.uv = uvs;
        backMesh.colors = backColors;
        backMesh.SetTriangles(backTris, 0);
        backMesh.bounds = frontMesh.bounds;

        // 阴影：卷起部分下方、已揭开一侧的一条渐变带
        float big = hw + hh + 2f;
        float s0 = f - R, s1 = f - R - Mathf.Max(0.01f, shadowWidth);
        Vector2 c0 = corner + D * s0, c1 = corner + D * s1;
        float alpha = shadowStrength * Mathf.Clamp01(t * 8f) * (t < 1f ? 1f : 0f);
        Vector3[] sv =
        {
            c0 - P * big, c0 + P * big, c1 - P * big, c1 + P * big
        };
        Color dark = new Color(0f, 0f, 0f, alpha), clear = new Color(0f, 0f, 0f, 0f);
        shadowMesh.Clear();
        shadowMesh.vertices = sv;
        shadowMesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.one };
        shadowMesh.colors = new[] { dark, dark, clear, clear };
        shadowMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        shadowMesh.bounds = frontMesh.bounds;
    }

    static void AddQuad(List<int> list, int a0, int a1, int b0, int b1)
    {
        list.Add(a0); list.Add(b0); list.Add(a1);
        list.Add(a1); list.Add(b0); list.Add(b1);
    }

    // ---------------- 其他 ----------------

    void MakePlayerInvulnerable()
    {
        GameObject p = TargetService.Player;
        if (p == null) return;
        PlayerCollider pc = p.GetComponentInChildren<PlayerCollider>();
        if (pc == null) return;
        float turnIn = PageDirector.Instance != null ? PageDirector.Instance.turnInDuration : 0.6f;
        pc.SetInvensible(turnIn + extraInvulnerableTime);
    }

    /// <summary>PageHud 原来的翻页遮罩改由卷页动画代替：给它加一个 alpha 为 0 的 CanvasGroup（不改 PageHud 代码）。</summary>
    static void HideHudCover()
    {
        PageHud hud = FindAnyObjectByType<PageHud>();
        if (hud == null) return;
        Transform cover = hud.transform.Find("PageCover");
        if (cover == null) return;
        CanvasGroup g = cover.GetComponent<CanvasGroup>();
        if (g == null) g = cover.gameObject.AddComponent<CanvasGroup>();
        g.alpha = 0f;
        g.blocksRaycasts = false;
        g.interactable = false;
    }
}
