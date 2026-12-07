using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 每页不同的纸面背景（只做视觉，不改玩法）。
///
/// - 运行时在 Main 场景自动创建 "PaperVisuals"（PaperBackground + PageCurlEffect），不改场景。
/// - 用 PaperTextureFactory 程序生成静态纹理（每页生成一次，缓存当前页和下一页），
///   铺在一张 SpriteRenderer 上，放在最底层的排序层（默认 "Default"，order -1000），
///   并隐藏场景里原来的 "Background" 精灵。
/// - 纸张边缘 = 飞船可活动范围的边界：镜头视野向内缩 PlayerController.screenMargin
///   （与 PlayerController.FollowMouse 的限制一致，只读取，不改判定）。纸外画下层纸页、投影和桌面。
/// - 订阅 PageDirector.PageStarted 切换纸面；翻页动画期间由 PageCurlEffect 调用 Prepare / ShowPage。
/// - 镜头视野（窗口比例）或 screenMargin 变化时重新生成当前页。
/// </summary>
public class PaperBackground : MonoBehaviour
{
    const string TargetSceneName = "Main";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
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
        if (FindAnyObjectByType<PaperBackground>() != null) return;
        GameObject go = new GameObject("PaperVisuals");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<PaperBackground>();
        go.AddComponent<PageCurlEffect>();
    }

    public static PaperBackground Instance { get; private set; }

    // ---------------- 可调参数 ----------------

    public PaperSettings settings = new PaperSettings();

    [Header("显示")]
    [Tooltip("背景所在的排序层（项目里最底层是 Default）")]
    public string sortingLayerName = "Default";
    public int sortingOrder = -1000;
    [Tooltip("背景的 z 坐标（镜头在 z = -100）")]
    public float backgroundZ = 10f;
    [Tooltip("隐藏场景里原有的背景精灵")]
    public bool hideSceneBackground = true;
    [Tooltip("场景里原有背景物体的名字（根物体，带 SpriteRenderer）")]
    public string sceneBackgroundName = "Background";
    [Tooltip("多久检查一次镜头视野 / screenMargin 是否变化（秒，不受暂停影响）")]
    public float viewCheckInterval = 0.5f;

    // ---------------- 状态 ----------------

    /// <summary>当前显示的页序号（-1 = 还没显示）。</summary>
    public int CurrentPage { get; private set; }
    /// <summary>纸张（可活动范围）的世界坐标矩形。</summary>
    public Rect SheetRect { get { return sheet; } }

    SpriteRenderer sr;
    Sprite sprite;
    Texture2D shownTex;
    readonly Dictionary<int, Texture2D> cache = new Dictionary<int, Texture2D>();
    Rect texWorld, sheet;
    float ppu;
    bool layoutValid;
    float checkTimer;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        CurrentPage = -1;

        GameObject go = new GameObject("PaperSheet");
        go.transform.SetParent(transform, false);
        sr = go.AddComponent<SpriteRenderer>();
        int layerId = SortingLayer.NameToID(sortingLayerName);
        if (!SortingLayer.IsValid(layerId)) layerId = SortingLayer.layers.Length > 0 ? SortingLayer.layers[0].id : 0;
        sr.sortingLayerID = layerId;
        sr.sortingOrder = sortingOrder;

        PageDirector.PageStarted += OnPageStarted;
    }

    void Start()
    {
        if (hideSceneBackground) HideSceneBackground();
        int page = PageDirector.Instance != null ? PageDirector.Instance.PageIndex : 0;
        ShowPage(page);
    }

    void OnDestroy()
    {
        PageDirector.PageStarted -= OnPageStarted;
        if (Instance == this) Instance = null;
        if (sprite != null) Destroy(sprite);
        if (shownTex != null && !cache.ContainsValue(shownTex)) Destroy(shownTex);
        foreach (Texture2D t in cache.Values) if (t != null) Destroy(t);
        cache.Clear();
    }

    void OnPageStarted(int page)
    {
        if (page != CurrentPage) ShowPage(page);
    }

    void Update()
    {
        checkTimer -= Time.unscaledDeltaTime;
        if (checkTimer > 0f) return;
        checkTimer = viewCheckInterval;
        if (PageCurlEffect.IsBusy || CurrentPage < 0) return; // 翻页过程中不重建，避免穿帮

        Rect t, s;
        if (ComputeLayout(out t, out s) && (!Approximately(t, texWorld) || !Approximately(s, sheet)))
        {
            ClearCache();
            ShowPage(CurrentPage);
        }
    }

    // ---------------- 外部接口 ----------------

    /// <summary>提前生成某页的纹理（翻页时在画面冻结的那一刻调用，生成的卡顿看不出来）。</summary>
    public void Prepare(int page)
    {
        EnsureLayout();
        GetTexture(page);
    }

    /// <summary>立刻换成某页的纸面。</summary>
    public void ShowPage(int page)
    {
        page = Mathf.Max(0, page);
        EnsureLayout();
        Texture2D tex = GetTexture(page);
        if (tex == null) return;

        if (sprite != null) Destroy(sprite);
        Texture2D old = shownTex;
        shownTex = tex;
        if (old != null && old != tex && !cache.ContainsValue(old)) Destroy(old); // 视野变化后被换掉的旧纹理
        float ppuX = tex.width / texWorld.width;
        sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppuX, 0, SpriteMeshType.FullRect);
        sprite.name = tex.name;
        sr.sprite = sprite;
        sr.transform.position = new Vector3(texWorld.center.x, texWorld.center.y, backgroundZ);
        float spriteH = tex.height / ppuX;
        sr.transform.localScale = new Vector3(1f, texWorld.height / Mathf.Max(0.001f, spriteH), 1f);
        CurrentPage = page;

        // 只保留当前页和下一页的纹理
        List<int> drop = null;
        foreach (int k in cache.Keys)
            if (k != page && k != page + 1) (drop ?? (drop = new List<int>())).Add(k);
        if (drop != null)
            foreach (int k in drop) { if (cache[k] != null) Destroy(cache[k]); cache.Remove(k); }
    }

    /// <summary>重新生成并显示当前页（红笔批改痕迹的开关变了，T29）。</summary>
    public void Refresh()
    {
        if (CurrentPage < 0 || PageCurlEffect.IsBusy) return;
        ClearCache();
        ShowPage(CurrentPage);
    }

    // ---------------- 内部 ----------------

    Texture2D GetTexture(int page)
    {
        Texture2D tex;
        if (cache.TryGetValue(page, out tex) && tex != null) return tex;
        int style = PaperTextureFactory.StyleForPage(page);
        tex = PaperTextureFactory.Generate(style, settings, texWorld, sheet, ppu, settings.seed + page * 7919);
        cache[page] = tex;
        return tex;
    }

    void ClearCache()
    {
        foreach (Texture2D t in cache.Values) if (t != null && t != shownTex) Destroy(t); // 正在显示的那张等换页后再销毁
        cache.Clear();
        layoutValid = false;
    }

    void EnsureLayout()
    {
        if (layoutValid) return;
        Rect t, s;
        if (!ComputeLayout(out t, out s))
        {
            // 没有正交镜头时的兜底：16:9，高 10
            Rect view = Rect.MinMaxRect(-8.89f, -5f, 8.89f, 5f);
            s = Inset(view, settings.fallbackEdgeInset);
            t = Inset(view, -settings.shakePadding);
        }
        texWorld = t;
        sheet = s;
        ppu = Mathf.Min(settings.pixelsPerUnit, PaperTextureFactory.MaxTextureSize / Mathf.Max(0.01f, texWorld.width));
        layoutValid = true;
    }

    /// <summary>按当前镜头和 PlayerController.screenMargin 计算纹理范围和纸张范围。</summary>
    bool ComputeLayout(out Rect tex, out Rect sheetRect)
    {
        tex = sheetRect = new Rect();
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic) return false;

        Vector2 c = StableCameraPosition(cam);
        float hh = cam.orthographicSize, hw = hh * cam.aspect;
        Rect view = Rect.MinMaxRect(c.x - hw, c.y - hh, c.x + hw, c.y + hh);

        float inset = settings.fallbackEdgeInset;
        GameObject p = TargetService.Player;
        PlayerController pc = p != null ? p.GetComponent<PlayerController>() : null;
        if (pc != null) inset = pc.screenMargin;

        sheetRect = Inset(view, inset);
        tex = Inset(view, -settings.shakePadding);
        return true;
    }

    /// <summary>与 PlayerController 相同：用 Cinemachine 的原始位置（不含震屏）。</summary>
    static Vector2 StableCameraPosition(Camera cam)
    {
        Cinemachine.CinemachineBrain brain = cam.GetComponent<Cinemachine.CinemachineBrain>();
        if (brain != null && brain.ActiveVirtualCamera != null)
            return brain.ActiveVirtualCamera.State.RawPosition;
        return cam.transform.position;
    }

    static Rect Inset(Rect r, float d)
    {
        return Rect.MinMaxRect(r.xMin + d, r.yMin + d, r.xMax - d, r.yMax - d);
    }

    static bool Approximately(Rect a, Rect b)
    {
        const float e = 0.02f;
        return Mathf.Abs(a.xMin - b.xMin) < e && Mathf.Abs(a.yMin - b.yMin) < e
            && Mathf.Abs(a.xMax - b.xMax) < e && Mathf.Abs(a.yMax - b.yMax) < e;
    }

    void HideSceneBackground()
    {
        Scene scene = gameObject.scene;
        if (!scene.IsValid()) return;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == gameObject || root.name != sceneBackgroundName) continue;
            SpriteRenderer r = root.GetComponent<SpriteRenderer>();
            if (r != null) r.enabled = false;
        }
    }
}
