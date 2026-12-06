using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 涂鸦图鉴面板（T14，主菜单"图鉴"按钮打开，全部代码生成）。
/// 三个分类：敌人（含 Boss）、模组、笔 / 文具 / 机身。左边是格子（没解锁的显示问号），点一格在右边看详情：
/// 图、名字、一句描述；敌人另外显示累计击杀和倒戈次数。按 Esc 或"合上"关闭。
/// </summary>
public class CodexPanel : MonoBehaviour
{
    public static CodexPanel Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Current = null; }

    static readonly Color PaperColor = new Color(1f, 0.98f, 0.9f, 0.99f);
    static readonly Color InkColor = new Color(0.08f, 0.12f, 0.38f, 1f);
    static readonly Color CellColor = new Color(1f, 1f, 1f, 0.9f);
    static readonly Color LockedColor = new Color(0.86f, 0.86f, 0.84f, 0.9f);
    static readonly Color SelectedColor = new Color(0.8f, 0.88f, 1f, 1f);
    static readonly Color NoteYellow = new Color(1f, 0.93f, 0.55f, 1f);

    const float CellW = 128f, CellH = 150f;

    CodexData.Category category = CodexData.Category.Enemies;
    RectTransform paper, gridContent, detail;
    Text countText;
    readonly List<Button> tabButtons = new List<Button>();
    readonly List<Image> cellImages = new List<Image>();
    List<CodexData.Entry> entries;
    int selected = -1;

    // 详情
    Image detailIconBg;
    Image detailIcon;
    Text detailQuestion, detailName, detailDesc, detailStats;

    // ---------------- 入口 ----------------

    /// <summary>主菜单：在设置按钮下面生成"图鉴"便利贴按钮。</summary>
    public static void CreateMenuButton(Canvas root)
    {
        root = root != null ? root.rootCanvas : null;
        if (root == null || root.transform.Find("CodexButton") != null) return;
        Button b = SettingsPanel.StickyButton(root.transform, "CodexButton", Loc.Get("codex.button"), new Vector2(240f, 56f), 26);
        RectTransform rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-24f, -168f); // 设置按钮（-96）正下方
        rt.localRotation = Quaternion.Euler(0f, 0f, 1.6f);
        b.onClick.AddListener(() => Open(root));
    }

    public static CodexPanel Open(Canvas root)
    {
        if (Current != null || root == null) return Current;
        GameObject go = new GameObject("CodexPanel", typeof(RectTransform));
        go.transform.SetParent(root.transform, false);
        CodexPanel p = go.AddComponent<CodexPanel>();
        Current = p;
        p.Build();
        return p;
    }

    public void Close()
    {
        if (Current == this) Current = null;
        Destroy(gameObject);
    }

    void OnDestroy() { if (Current == this) Current = null; }

    void Update()
    {
        if (Input.GetKeyUp(KeyCode.Escape) && !SettingsPanel.IsOpen && SettingsPanel.ClosedByEscapeFrame != Time.frameCount) Close();
    }

    // ---------------- 界面 ----------------

    void Build()
    {
        RectTransform rt = (RectTransform)transform;
        Stretch(rt, 0f);
        transform.SetAsLastSibling();
        Canvas c = gameObject.AddComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = 450; // 低于设置面板（500）
        gameObject.AddComponent<GraphicRaycaster>();
        Image dim = gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.45f);

        GameObject p = new GameObject("Paper", typeof(RectTransform));
        p.transform.SetParent(transform, false);
        paper = (RectTransform)p.transform;
        Stretch(paper, 50f);
        paper.localRotation = Quaternion.Euler(0f, 0f, -0.4f);
        Image bg = p.AddComponent<Image>();
        bg.color = PaperColor;
        Outline o = p.AddComponent<Outline>();
        o.effectColor = InkColor;
        o.effectDistance = new Vector2(3f, -3f);

        Text title = SettingsPanel.MakeText(paper, "Title", Loc.Get("codex.title"), 42, TextAnchor.MiddleLeft);
        TopLeft(title.rectTransform, 40f, -20f, 400f, 60f);

        string[] tabKeys = { "codex.tab.enemies", "codex.tab.mods", "codex.tab.gear" };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            Button b = SettingsPanel.StickyButton(paper, "Tab" + i, Loc.Get(tabKeys[i]), new Vector2(200f, 52f), 24);
            TopLeft((RectTransform)b.transform, 380f + i * 215f, -24f, 200f, 52f);
            b.onClick.AddListener(() => SetCategory((CodexData.Category)idx));
            tabButtons.Add(b);
        }

        countText = SettingsPanel.MakeText(paper, "Count", "", 22, TextAnchor.MiddleLeft);
        TopLeft(countText.rectTransform, 40f, -80f, 400f, 30f);

        Button close = SettingsPanel.StickyButton(paper, "Close", Loc.Get("codex.close"), new Vector2(160f, 52f), 24);
        RectTransform cr = (RectTransform)close.transform;
        cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(1f, 1f);
        cr.anchoredPosition = new Vector2(-30f, -24f);
        close.onClick.AddListener(Close);

        BuildGrid();
        BuildDetail();
        SetCategory(CodexData.Category.Enemies);
    }

    void BuildGrid()
    {
        // 左边：可滚动的格子区（右边留 460 给详情）
        GameObject view = new GameObject("Grid", typeof(RectTransform));
        view.transform.SetParent(paper, false);
        RectTransform vr = (RectTransform)view.transform;
        vr.anchorMin = new Vector2(0f, 0f);
        vr.anchorMax = new Vector2(1f, 1f);
        vr.offsetMin = new Vector2(30f, 30f);
        vr.offsetMax = new Vector2(-490f, -120f);
        Image vImg = view.AddComponent<Image>();
        vImg.color = new Color(1f, 1f, 1f, 0.01f); // 接收滚轮
        view.AddComponent<RectMask2D>();
        ScrollRect sr = view.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 30f;

        GameObject content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(view.transform, false);
        gridContent = (RectTransform)content.transform;
        gridContent.anchorMin = new Vector2(0f, 1f);
        gridContent.anchorMax = new Vector2(1f, 1f);
        gridContent.pivot = new Vector2(0.5f, 1f);
        gridContent.offsetMin = gridContent.offsetMax = Vector2.zero;
        GridLayoutGroup g = content.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(CellW, CellH);
        g.spacing = new Vector2(14f, 14f);
        g.padding = new RectOffset(8, 8, 8, 8);
        ContentSizeFitter f = content.AddComponent<ContentSizeFitter>();
        f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.content = gridContent;
        sr.viewport = vr;
    }

    void BuildDetail()
    {
        GameObject d = new GameObject("Detail", typeof(RectTransform));
        d.transform.SetParent(paper, false);
        detail = (RectTransform)d.transform;
        detail.anchorMin = new Vector2(1f, 0f);
        detail.anchorMax = new Vector2(1f, 1f);
        detail.pivot = new Vector2(1f, 0.5f);
        detail.offsetMin = new Vector2(-460f, 30f);
        detail.offsetMax = new Vector2(-30f, -120f);
        Image bg = d.AddComponent<Image>();
        bg.color = NoteYellow;
        Outline o = d.AddComponent<Outline>();
        o.effectColor = new Color(0.08f, 0.12f, 0.38f, 0.6f);
        o.effectDistance = new Vector2(2f, -2f);

        GameObject ib = new GameObject("IconBg", typeof(RectTransform));
        ib.transform.SetParent(detail, false);
        RectTransform ibr = (RectTransform)ib.transform;
        ibr.anchorMin = ibr.anchorMax = ibr.pivot = new Vector2(0.5f, 1f);
        ibr.anchoredPosition = new Vector2(0f, -24f);
        ibr.sizeDelta = new Vector2(220f, 220f);
        detailIconBg = ib.AddComponent<Image>();
        detailIconBg.color = CellColor;

        GameObject ic = new GameObject("Icon", typeof(RectTransform));
        ic.transform.SetParent(ib.transform, false);
        Stretch((RectTransform)ic.transform, 14f);
        detailIcon = ic.AddComponent<Image>();
        detailIcon.preserveAspect = true;
        detailIcon.raycastTarget = false;

        detailQuestion = SettingsPanel.MakeText(ib.transform, "Q", "?", 120, TextAnchor.MiddleCenter);
        Stretch(detailQuestion.rectTransform, 0f);

        detailName = SettingsPanel.MakeText(detail, "Name", "", 32, TextAnchor.UpperCenter);
        Top(detailName.rectTransform, -260f, 400f, 46f);
        detailDesc = SettingsPanel.MakeText(detail, "Desc", "", 24, TextAnchor.UpperLeft);
        detailDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
        Top(detailDesc.rectTransform, -316f, 380f, 140f);
        detailStats = SettingsPanel.MakeText(detail, "Stats", "", 24, TextAnchor.UpperLeft);
        detailStats.horizontalOverflow = HorizontalWrapMode.Wrap;
        Top(detailStats.rectTransform, -470f, 380f, 80f);
    }

    void SetCategory(CodexData.Category c)
    {
        category = c;
        for (int i = 0; i < tabButtons.Count; i++)
        {
            Image img = tabButtons[i].GetComponent<Image>();
            if (img != null) img.color = i == (int)c ? SelectedColor : PaperColor;
        }
        for (int i = gridContent.childCount - 1; i >= 0; i--) Destroy(gridContent.GetChild(i).gameObject);
        cellImages.Clear();
        entries = CodexData.Entries(c);
        for (int i = 0; i < entries.Count; i++) BuildCell(i);
        int un, total;
        CodexData.Count(c, out un, out total);
        countText.text = Loc.Format("codex.count", un, total);
        Select(entries.Count > 0 ? 0 : -1);
    }

    void BuildCell(int index)
    {
        CodexData.Entry e = entries[index];
        bool unlocked = CodexData.IsUnlocked(e);
        GameObject go = new GameObject("Cell" + index, typeof(RectTransform));
        go.transform.SetParent(gridContent, false);
        Image bg = go.AddComponent<Image>();
        bg.color = unlocked ? CellColor : LockedColor;
        Outline o = go.AddComponent<Outline>();
        o.effectColor = new Color(0.08f, 0.12f, 0.38f, 0.5f);
        o.effectDistance = new Vector2(1.5f, -1.5f);
        Button b = go.AddComponent<Button>();
        b.targetGraphic = bg;
        b.onClick.AddListener(() => Select(index));
        cellImages.Add(bg);

        GameObject icon = new GameObject("Icon", typeof(RectTransform));
        icon.transform.SetParent(go.transform, false);
        RectTransform ir = (RectTransform)icon.transform;
        ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0.5f, 1f);
        ir.anchoredPosition = new Vector2(0f, -8f);
        ir.sizeDelta = new Vector2(96f, 96f);
        FillIcon(icon.transform, e, unlocked, 56);

        Text name = SettingsPanel.MakeText(go.transform, "Name", unlocked ? CodexData.Name(e) : "???", 18, TextAnchor.MiddleCenter);
        name.horizontalOverflow = HorizontalWrapMode.Wrap;
        RectTransform nr = name.rectTransform;
        nr.anchorMin = new Vector2(0f, 0f);
        nr.anchorMax = new Vector2(1f, 0f);
        nr.pivot = new Vector2(0.5f, 0f);
        nr.offsetMin = new Vector2(4f, 4f);
        nr.offsetMax = new Vector2(-4f, 42f);
    }

    /// <summary>格子里的图：敌人 = 存下的样子（没有时画个占位圈）；模组 / 装备 = 淡色便利贴 + 涂鸦图标；未解锁 = 问号。</summary>
    void FillIcon(Transform parent, CodexData.Entry e, bool unlocked, int questionSize)
    {
        if (!unlocked)
        {
            Text q = SettingsPanel.MakeText(parent, "Q", "?", questionSize, TextAnchor.MiddleCenter);
            q.color = new Color(0.08f, 0.12f, 0.38f, 0.55f);
            Stretch(q.rectTransform, 0f);
            return;
        }
        if (e.category == CodexData.Category.Enemies)
        {
            Sprite s = CodexData.Portrait(e.key);
            Image img = parent.gameObject.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (s != null) img.sprite = s;
            else img.color = new Color(0.08f, 0.12f, 0.38f, 0.15f); // 还没存图：淡色方块
            return;
        }
        // 模组 / 装备（T24）：淡色便利贴打底 + 代码画的黑色涂鸦
        Image note = parent.gameObject.AddComponent<Image>();
        note.raycastTarget = false;
        note.color = NoteTint(e);
        GameObject g = new GameObject("Doodle", typeof(RectTransform));
        g.transform.SetParent(parent, false);
        Stretch((RectTransform)g.transform, 6f);
        Image doodle = g.AddComponent<Image>();
        doodle.raycastTarget = false;
        doodle.preserveAspect = true;
        doodle.sprite = CodexIcons.Get(e.mod);
    }

    /// <summary>模组图标底色：便利贴颜色冲淡一半，让黑线更清楚。</summary>
    static Color NoteTint(CodexData.Entry e)
    {
        Color c = e.mod != null && e.mod.noteColor.HasValue ? e.mod.noteColor.Value : NoteYellow;
        c = Color.Lerp(Color.white, c, 0.5f);
        c.a = 1f;
        return c;
    }

    static string TagLabel(CodexData.Entry e)
    {
        if (e.mod == null) return "";
        if (!string.IsNullOrEmpty(e.mod.SlotLabelText)) return e.mod.SlotLabelText;
        if (e.mod.tags != null && e.mod.tags.Length > 0) return RunMod.TagText(e.mod.tags[0]);
        return "";
    }

    void Select(int index)
    {
        selected = index;
        for (int i = 0; i < cellImages.Count; i++)
        {
            bool un = CodexData.IsUnlocked(entries[i]);
            cellImages[i].color = i == index ? SelectedColor : (un ? CellColor : LockedColor);
        }
        if (index < 0 || index >= entries.Count)
        {
            detail.gameObject.SetActive(false);
            return;
        }
        detail.gameObject.SetActive(true);
        CodexData.Entry e = entries[index];
        bool unlocked = CodexData.IsUnlocked(e);
        detailQuestion.enabled = !unlocked;
        detailIcon.enabled = false;
        detailIcon.sprite = null;
        detailIconBg.color = unlocked ? CellColor : LockedColor;
        if (unlocked && e.category == CodexData.Category.Enemies)
        {
            Sprite s = CodexData.Portrait(e.key);
            detailIcon.sprite = s;
            detailIcon.enabled = s != null;
            detailIcon.color = Color.white;
        }
        else if (unlocked)
        {
            detailIconBg.color = NoteTint(e);
            detailIcon.sprite = CodexIcons.Get(e.mod);
            detailIcon.enabled = detailIcon.sprite != null;
            detailIcon.color = Color.white;
        }

        if (!unlocked)
        {
            detailName.text = "???";
            detailDesc.text = Loc.Get(e.category == CodexData.Category.Enemies ? "codex.locked_enemy" : "codex.locked_mod");
            detailStats.text = "";
            return;
        }
        detailName.text = CodexData.Name(e);
        detailDesc.text = CodexData.Description(e);
        if (e.category == CodexData.Category.Enemies)
        {
            CodexEnemySave s = CodexData.FindEnemy(e.key);
            int kills = s != null ? s.kills : 0, turned = s != null ? s.turned : 0;
            detailStats.text = e.boss ? Loc.Format("codex.stats_boss", kills) : Loc.Format("codex.stats", kills, turned);
        }
        else
        {
            string tag = TagLabel(e);
            detailStats.text = string.IsNullOrEmpty(tag) ? "" : "[" + tag + "]";
        }
    }

    // ---------------- 小工具 ----------------

    static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    static void TopLeft(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    static void Top(RectTransform rt, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(w, h);
    }
}
