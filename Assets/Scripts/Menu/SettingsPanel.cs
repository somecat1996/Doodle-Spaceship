using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 设置面板（T11）：主音量、震屏强度、全屏、语言，以及其他系统往里加的按钮（例如"重置引导"）。
/// 全部代码生成，不改场景：
///  - 主菜单：MenuController 在语言按钮下面生成"设置"便利贴按钮（CreateMenuButton）。
///  - 暂停菜单：GameController 在暂停面板里复制一个 Restart 按钮改成"设置"（CreatePauseButton）。
/// 面板盖在最上层（独立 Canvas，sortingOrder 高），按 Esc 或"好了"关闭；滑条拖动时立即生效，关闭时写存档。
/// 语言：菜单里切换后重新加载菜单场景并自动重新打开面板；战斗中切换只影响之后新生成的文字（回菜单后全部生效）。
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    public const string ObjectName = "SettingsPanel";

    /// <summary>当前打开的面板（没有时为 null）。</summary>
    public static SettingsPanel Current { get; private set; }
    public static bool IsOpen { get { return Current != null; } }
    /// <summary>面板在这一帧被 Esc 关掉（GameController 据此不再切换暂停）。</summary>
    public static int ClosedByEscapeFrame { get; private set; } = -1;

    /// <summary>
    /// 其他系统往面板里加的额外按钮（标签 key、点击回调）。按注册顺序显示在语言下面。
    /// 例如新手引导注册"重置引导"。回调返回要显示的提示文字（null = 不提示）。
    /// </summary>
    public static readonly List<KeyValuePair<string, Func<string>>> ExtraButtons = new List<KeyValuePair<string, Func<string>>>();

    static bool reopenAfterReload;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Current = null;
        ClosedByEscapeFrame = -1;
        reopenAfterReload = false;
        ExtraButtons.Clear();
    }

    public static readonly Color PaperColor = new Color(1f, 0.98f, 0.9f, 0.98f);
    public static readonly Color InkColor = new Color(0.08f, 0.12f, 0.38f, 1f);
    static readonly Color DimColor = new Color(0f, 0f, 0f, 0.45f);
    static readonly Color AccentColor = new Color(0.22f, 0.45f, 1f, 1f);

    const float Width = 620f;
    const float RowHeight = 64f;

    Canvas canvas;
    RectTransform paper;
    Text hint;
    float hintTimer;
    bool dirty;
    readonly List<Action> refreshers = new List<Action>();

    // ================= 入口 =================

    /// <summary>主菜单：在语言按钮下面生成"设置"按钮；如果是切换语言后重新加载的菜单，自动重新打开面板。</summary>
    public static void CreateMenuButton(Canvas root)
    {
        root = RootCanvas(root);
        if (root == null) return;
        if (root.transform.Find("SettingsButton") == null)
        {
            Button b = StickyButton(root.transform, "SettingsButton", Loc.Get("settings.button"), new Vector2(240f, 56f), 26);
            RectTransform rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-24f, -96f); // 语言按钮（-24, -24，高 56）正下方
            rt.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            b.onClick.AddListener(() => Open(root));
        }
        if (reopenAfterReload)
        {
            reopenAfterReload = false;
            Open(root);
        }
    }

    /// <summary>暂停菜单：复制暂停面板里的一个按钮（优先 Restart）改成"设置"，放在下方中间。</summary>
    public static void CreatePauseButton(GameObject pausePanel)
    {
        if (pausePanel == null || pausePanel.transform.Find("Settings") != null) return;
        Transform template = pausePanel.transform.Find("Restart");
        if (template == null)
        {
            Button any = pausePanel.GetComponentInChildren<Button>(true);
            template = any != null ? any.transform : null;
        }
        Button btn;
        if (template != null)
        {
            GameObject go = Instantiate(template.gameObject, pausePanel.transform, false);
            go.name = "Settings";
            btn = go.GetComponent<Button>();
            if (btn == null) btn = go.AddComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent(); // 去掉复制来的 Restart 回调（场景里的持久回调）
            RectTransform rt = (RectTransform)go.transform;
            rt.anchoredPosition = new Vector2(0f, -165f); // Resume 正下方、Restart 和 Stop 中间偏下
            Text t = go.GetComponentInChildren<Text>(true);
            if (t != null)
            {
                t.text = Loc.Get("settings.button");
                t.font = UIFont.Default;
            }
        }
        else
        {
            btn = StickyButton(pausePanel.transform, "Settings", Loc.Get("settings.button"), new Vector2(200f, 56f), 26);
            ((RectTransform)btn.transform).anchoredPosition = new Vector2(0f, -165f);
        }
        GameObject panel = pausePanel;
        btn.onClick.AddListener(() =>
        {
            Canvas c = panel.GetComponentInParent<Canvas>();
            Open(c);
        });
    }

    public static SettingsPanel Open(Canvas root)
    {
        if (Current != null) return Current;
        root = RootCanvas(root);
        if (root == null) return null;
        GameObject go = new GameObject(ObjectName, typeof(RectTransform));
        go.transform.SetParent(root.transform, false);
        SettingsPanel p = go.AddComponent<SettingsPanel>();
        p.Build();
        Current = p;
        return p;
    }

    public void Close()
    {
        if (dirty) GameSettings.Save();
        dirty = false;
        if (Current == this) Current = null;
        Destroy(gameObject);
    }

    static Canvas RootCanvas(Canvas c)
    {
        if (c != null) return c.rootCanvas;
        foreach (Canvas x in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (x.isRootCanvas && x.renderMode != RenderMode.WorldSpace) return x;
        return null;
    }

    // ================= 生命周期 =================

    void Update()
    {
        if (((RectTransform)transform).rect.size != fittedFor) FitPaper(); // 改分辨率 / 全屏切换后重新适配
        if (Input.GetKeyUp(KeyCode.Escape))
        {
            ClosedByEscapeFrame = Time.frameCount;
            Close();
            return;
        }
        if (hint != null && hintTimer > 0f)
        {
            hintTimer -= Time.unscaledDeltaTime;
            if (hintTimer <= 0f) hint.text = "";
        }
    }

    void OnDestroy()
    {
        if (dirty) GameSettings.Save();
        if (Current == this) Current = null;
    }

    // ================= 界面 =================

    void Build()
    {
        RectTransform rt = (RectTransform)transform;
        Stretch(rt);
        transform.SetAsLastSibling();

        canvas = gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        // T20：战斗场景的 Canvas 是 Screen Space - Camera、排在 "UI" 排序层。子 Canvas 自己开 overrideSorting 时排序层默认是
        // Default，会排在背景 / 游戏物体后面，点击也被暂停面板（UI 层）的底图抢走 → 暂停里的设置看得见点不动。跟随根 Canvas 的排序层。
        Canvas parentCanvas = transform.parent != null ? transform.parent.GetComponentInParent<Canvas>() : null;
        if (parentCanvas != null) canvas.sortingLayerID = parentCanvas.rootCanvas.sortingLayerID;
        canvas.sortingOrder = 500;
        gameObject.AddComponent<GraphicRaycaster>();

        // 变暗的底：挡住后面的按钮，点空白处不关闭（避免误触）
        Image dim = gameObject.AddComponent<Image>();
        dim.color = DimColor;

        int extra = ExtraButtons.Count;
        int rows = 6 + extra; // 主音量、音乐、音效、震屏、全屏、语言 + 额外按钮
        float height = 120f + rows * RowHeight + 110f;

        GameObject p = new GameObject("Paper", typeof(RectTransform));
        p.transform.SetParent(transform, false);
        paper = (RectTransform)p.transform;
        paper.anchorMin = paper.anchorMax = paper.pivot = new Vector2(0.5f, 0.5f);
        paper.sizeDelta = new Vector2(Width, height);
        paperHeight = height;
        paper.localRotation = Quaternion.Euler(0f, 0f, 0.8f);
        Image bg = p.AddComponent<Image>();
        bg.color = PaperColor;
        Outline o = p.AddComponent<Outline>();
        o.effectColor = InkColor;
        o.effectDistance = new Vector2(3f, -3f);

        float y = -24f;
        Text title = MakeText(paper, "Title", Loc.Get("settings.title"), 40, TextAnchor.MiddleCenter);
        Place(title.rectTransform, 0f, y, Width - 40f, 60f);
        y -= 84f;

        SliderRow(ref y, "settings.master", () => GameSettings.MasterVolume, v => { GameSettings.SetMasterVolume(v, false); dirty = true; });
        SliderRow(ref y, "settings.music", () => GameSettings.MusicVolume, v => { GameSettings.SetMusicVolume(v, false); dirty = true; });
        SliderRow(ref y, "settings.sfx", () => GameSettings.SfxVolume, v => { GameSettings.SetSfxVolume(v, false); dirty = true; });
        SliderRow(ref y, "settings.shake", () => GameSettings.ShakeScale, v => { GameSettings.SetShake(v, false); dirty = true; });
        ToggleRow(ref y, "settings.fullscreen", () => GameSettings.Fullscreen, v => GameSettings.SetFullscreen(v));
        LanguageRow(ref y);
        for (int i = 0; i < extra; i++)
        {
            KeyValuePair<string, Func<string>> kv = ExtraButtons[i];
            Button b = StickyButton(paper, "Extra" + i, Loc.Get(kv.Key), new Vector2(320f, 50f), 24);
            Place((RectTransform)b.transform, 0f, y - 6f, 320f, 50f);
            Func<string> cb = kv.Value;
            b.onClick.AddListener(() =>
            {
                string msg = cb != null ? cb() : null;
                if (!string.IsNullOrEmpty(msg)) ShowHint(msg);
            });
            y -= RowHeight;
        }

        hint = MakeText(paper, "Hint", "", 20, TextAnchor.MiddleCenter);
        Place(hint.rectTransform, 0f, y - 4f, Width - 40f, 30f);
        y -= 40f;

        Button close = StickyButton(paper, "Close", Loc.Get("settings.close"), new Vector2(200f, 56f), 28);
        Place((RectTransform)close.transform, 0f, y - 6f, 200f, 56f);
        close.onClick.AddListener(Close);
        FitPaper();
    }

    float paperHeight;
    Vector2 fittedFor;

    /// <summary>纸比画布大时整体缩小放得下（两个场景的 CanvasScaler 都按 800×600、按宽度适配，16:9 下画布只有 450 高）。</summary>
    void FitPaper()
    {
        if (paper == null) return;
        Rect r = ((RectTransform)transform).rect;
        if (r.width <= 1f || r.height <= 1f) return;
        fittedFor = r.size;
        float s = Mathf.Min(1f, (r.width - 24f) / Width, (r.height - 24f) / Mathf.Max(1f, paperHeight));
        paper.localScale = new Vector3(s, s, 1f);
    }

    void ShowHint(string msg)
    {
        if (hint == null) return;
        hint.text = msg;
        hintTimer = 3f;
    }

    void SliderRow(ref float y, string key, Func<float> get, Action<float> set)
    {
        Text label = MakeText(paper, key, Loc.Get(key), 26, TextAnchor.MiddleLeft);
        Place(label.rectTransform, -Width * 0.5f + 40f + 100f, y, 200f, RowHeight, 0f);

        GameObject sgo = DefaultControls.CreateSlider(new DefaultControls.Resources());
        sgo.name = key + ".Slider";
        sgo.transform.SetParent(paper, false);
        Place((RectTransform)sgo.transform, 50f, y - RowHeight * 0.5f + 10f, 220f, 20f);
        Slider s = sgo.GetComponent<Slider>();
        Tint(sgo);
        s.minValue = 0f;
        s.maxValue = 1f;
        s.value = get();

        Text pct = MakeText(paper, key + ".Value", "", 24, TextAnchor.MiddleRight);
        Place(pct.rectTransform, Width * 0.5f - 40f - 50f, y, 100f, RowHeight, 1f);
        Action refresh = () => pct.text = Mathf.RoundToInt(get() * 100f) + "%";
        refresh();
        s.onValueChanged.AddListener(v => { set(v); refresh(); });
        refreshers.Add(refresh);
        y -= RowHeight;
    }

    void ToggleRow(ref float y, string key, Func<bool> get, Action<bool> set)
    {
        Text label = MakeText(paper, key, Loc.Get(key), 26, TextAnchor.MiddleLeft);
        Place(label.rectTransform, -Width * 0.5f + 40f + 100f, y, 200f, RowHeight, 0f);
        Button b = StickyButton(paper, key + ".Button", "", new Vector2(200f, 48f), 24);
        Place((RectTransform)b.transform, 60f, y - 8f, 200f, 48f);
        Text t = b.GetComponentInChildren<Text>();
        Action refresh = () => t.text = Loc.Get(get() ? "settings.on" : "settings.off");
        refresh();
        b.onClick.AddListener(() => { set(!get()); refresh(); });
        y -= RowHeight;
    }

    void LanguageRow(ref float y)
    {
        Text label = MakeText(paper, "settings.language", Loc.Get("settings.language"), 26, TextAnchor.MiddleLeft);
        Place(label.rectTransform, -Width * 0.5f + 40f + 100f, y, 200f, RowHeight, 0f);
        LangButton(ref y, Loc.Chinese, "中文", 0f);
        LangButton(ref y, Loc.English, "English", 175f);
        y -= RowHeight;
    }

    void LangButton(ref float y, string lang, string text, float x)
    {
        Button b = StickyButton(paper, "Lang." + lang, text, new Vector2(160f, 48f), 24);
        Place((RectTransform)b.transform, x, y - 8f, 160f, 48f);
        bool current = Loc.Language == lang;
        Image img = b.GetComponent<Image>();
        if (current && img != null) img.color = new Color(0.8f, 0.88f, 1f, 1f);
        b.onClick.AddListener(() => SwitchLanguage(lang));
    }

    void SwitchLanguage(string lang)
    {
        if (Loc.Language == lang) return;
        Loc.SetLanguage(lang);
        if (FindAnyObjectByType<MenuController>() != null)
        {
            // 菜单：重新加载场景，所有文字立即换语言，加载后自动重新打开设置
            reopenAfterReload = true;
            if (dirty) GameSettings.Save();
            dirty = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }
        // 战斗中：重建面板（面板自己的文字立即换），其余界面之后新生成的文字才换
        Canvas root = canvas != null && transform.parent != null ? transform.parent.GetComponentInParent<Canvas>() : null;
        Close();
        SettingsPanel p = Open(root);
        if (p != null) p.ShowHint(Loc.Get("settings.lang_in_game"));
    }

    // ================= 小工具 =================

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    /// <summary>在纸上放一个元素：x 是中心横坐标（相对纸中心），y 是行顶（相对纸顶边）；pivotX 决定 x 对齐的是左、中还是右。</summary>
    static void Place(RectTransform rt, float x, float yTop, float w, float h, float pivotX = 0.5f)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(pivotX, 1f);
        if (pivotX == 0f) x -= w * 0.5f;
        else if (pivotX == 1f) x += w * 0.5f;
        rt.anchoredPosition = new Vector2(x, yTop);
        rt.sizeDelta = new Vector2(w, h);
    }

    static void Tint(GameObject slider)
    {
        foreach (Image img in slider.GetComponentsInChildren<Image>(true))
        {
            switch (img.gameObject.name)
            {
                case "Background": img.color = new Color(0.08f, 0.12f, 0.38f, 0.25f); break;
                case "Fill": img.color = AccentColor; break;
                case "Handle": img.color = InkColor; break;
            }
        }
    }

    public static Text MakeText(Transform parent, string name, string text, int size, TextAnchor align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = UIFont.Default;
        t.fontSize = size;
        t.alignment = align;
        t.color = InkColor;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.text = text;
        return t;
    }

    /// <summary>便利贴风格按钮（和语言按钮同一套颜色）。</summary>
    public static Button StickyButton(Transform parent, string name, string text, Vector2 size, int fontSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        ((RectTransform)go.transform).sizeDelta = size;
        Image bg = go.AddComponent<Image>();
        bg.color = PaperColor;
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = InkColor;
        outline.effectDistance = new Vector2(2f, -2f);
        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;
        Text t = MakeText(go.transform, "Label", text, fontSize, TextAnchor.MiddleCenter);
        Stretch(t.rectTransform);
        return btn;
    }
}
