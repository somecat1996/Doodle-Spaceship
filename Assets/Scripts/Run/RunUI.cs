using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 局内成长的界面（uGUI，代码创建）：屏幕顶部的经验条和等级，升级时的便利贴三选一，结算面板上的一行总结。
/// 游戏内文字只用英文（项目手写字体只有 ASCII）。
/// </summary>
public class RunUI : MonoBehaviour
{
    // ---------------- 可调参数（创建时的默认外观） ----------------

    public static Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
    public const int SortingOrder = 300;              // 高于墨水 HUD（50）
    public const string FontName = "MEllybO0_fONt";

    static readonly Color InkColor = new Color(0.08f, 0.12f, 0.38f, 1f);
    static readonly Color BarBack = new Color(1f, 1f, 1f, 0.55f);
    static readonly Color BarFill = new Color(0.33f, 0.33f, 0.38f, 1f); // 铅笔灰
    static readonly Color NoteYellow = new Color(1f, 0.92f, 0.42f, 1f);
    static readonly Color TapeColor = new Color(1f, 1f, 1f, 0.55f);
    static readonly Color SlotBadgeColor = new Color(0.08f, 0.12f, 0.38f, 0.85f); // 装备槽标签底色

    // ---------------- 运行时 ----------------

    RunManager owner;
    Font font;
    RectTransform xpFill;
    Text levelText;
    Text xpText;
    Text loadoutText;       // 经验条下方：本局的笔 / 文具 / 飞船特性
    string loadoutShown;
    string subtitleOverride; // 装备槽卡片的副标题（null = 普通模组）
    GameObject choiceRoot;
    Text subtitleText;
    RectTransform cardsRoot;
    readonly List<GameObject> cards = new List<GameObject>();
    List<RunMod> currentChoices;
    Action<RunMod> onPick;
    float shownRatio;
    int lastLevel = -1;

    public bool IsVisible { get { return choiceRoot != null && choiceRoot.activeSelf; } }

    public static RunUI Create(RunManager owner)
    {
        GameObject go = new GameObject("RunUI");
        if (owner.gameObject.scene.IsValid())
            SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>(); // 只有选卡面板的元素 raycastTarget = true

        RunUI ui = go.AddComponent<RunUI>();
        ui.owner = owner;
        ui.font = FindFont();
        ui.BuildHud();
        ui.BuildChoicePanel();
        return ui;
    }

    static Font FindFont()
    {
        foreach (Font f in Resources.FindObjectsOfTypeAll<Font>())
            if (f != null && f.name == FontName) return f;
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    // ---------------- 顶部经验条 ----------------

    void BuildHud()
    {
        RectTransform root = NewRect("XpHud", transform);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(0f, -14f);
        root.sizeDelta = new Vector2(640f, 40f);

        levelText = NewText("Level", root, 32, TextAnchor.MiddleRight);
        RectTransform lt = levelText.rectTransform;
        lt.anchorMin = new Vector2(0f, 0f);
        lt.anchorMax = new Vector2(0f, 1f);
        lt.pivot = new Vector2(1f, 0.5f);
        lt.anchoredPosition = new Vector2(100f, 0f);
        lt.sizeDelta = new Vector2(100f, 0f);

        RectTransform bar = NewRect("Bar", root);
        bar.anchorMin = new Vector2(0f, 0.5f);
        bar.anchorMax = new Vector2(1f, 0.5f);
        bar.pivot = new Vector2(0f, 0.5f);
        bar.offsetMin = new Vector2(112f, -8f);
        bar.offsetMax = new Vector2(-80f, 8f);
        Image back = bar.gameObject.AddComponent<Image>();
        back.color = BarBack;
        back.raycastTarget = false;
        Outline ol = bar.gameObject.AddComponent<Outline>();
        ol.effectColor = InkColor;
        ol.effectDistance = new Vector2(2f, -2f);

        xpFill = NewRect("Fill", bar);
        xpFill.anchorMin = Vector2.zero;
        xpFill.anchorMax = new Vector2(0f, 1f);
        xpFill.pivot = new Vector2(0f, 0.5f);
        xpFill.offsetMin = Vector2.zero;
        xpFill.offsetMax = Vector2.zero;
        Image fill = xpFill.gameObject.AddComponent<Image>();
        fill.color = BarFill;
        fill.raycastTarget = false;

        xpText = NewText("Xp", root, 22, TextAnchor.MiddleLeft);
        RectTransform xt = xpText.rectTransform;
        xt.anchorMin = new Vector2(1f, 0f);
        xt.anchorMax = new Vector2(1f, 1f);
        xt.pivot = new Vector2(1f, 0.5f);
        xt.anchoredPosition = Vector2.zero;
        xt.sizeDelta = new Vector2(72f, 0f);

        // 本局装备放在屏幕右下角（顶部中间已有页码和 Boss 血条，左下角是墨水条）
        loadoutText = NewText("Loadout", transform, 24, TextAnchor.LowerRight);
        loadoutText.color = new Color(InkColor.r, InkColor.g, InkColor.b, 0.8f);
        RectTransform lo = loadoutText.rectTransform;
        lo.anchorMin = lo.anchorMax = new Vector2(1f, 0f);
        lo.pivot = new Vector2(1f, 0f);
        lo.anchoredPosition = new Vector2(-28f, 20f);
        lo.sizeDelta = new Vector2(900f, 34f);
    }

    void Update()
    {
        if (owner == null) return;

        float ratio = owner.XpToNext > 0 ? Mathf.Clamp01((float)owner.Xp / owner.XpToNext) : 0f;
        if (owner.Level != lastLevel)
        {
            lastLevel = owner.Level;
            levelText.text = "LV " + owner.Level;
            shownRatio = 0f; // 升级后从头涨
        }
        shownRatio = Mathf.MoveTowards(shownRatio, ratio, Time.unscaledDeltaTime * 2f);
        xpFill.anchorMax = new Vector2(shownRatio, 1f);
        xpText.text = owner.Xp + "/" + owner.XpToNext;

        string lo = owner.LoadoutText();
        if (lo != loadoutShown)
        {
            loadoutShown = lo;
            loadoutText.text = lo;
        }

        if (IsVisible) UpdateSubtitle();
    }

    // ---------------- 便利贴三选一 ----------------

    void BuildChoicePanel()
    {
        RectTransform root = NewRect("LevelUpPanel", transform);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        Image dim = root.gameObject.AddComponent<Image>();
        dim.color = new Color(0.05f, 0.06f, 0.12f, 0.5f);
        dim.raycastTarget = true; // 挡住面板后面的点击
        choiceRoot = root.gameObject;

        Text title = NewText("Title", root, 72, TextAnchor.MiddleCenter);
        title.text = "LEVEL UP!";
        title.color = Color.white;
        RectTransform tr = title.rectTransform;
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
        tr.anchoredPosition = new Vector2(0f, 330f);
        tr.sizeDelta = new Vector2(900f, 100f);

        subtitleText = NewText("Subtitle", root, 30, TextAnchor.MiddleCenter);
        subtitleText.color = new Color(1f, 1f, 1f, 0.85f);
        RectTransform st = subtitleText.rectTransform;
        st.anchorMin = st.anchorMax = new Vector2(0.5f, 0.5f);
        st.anchoredPosition = new Vector2(0f, 262f);
        st.sizeDelta = new Vector2(900f, 50f);

        cardsRoot = NewRect("Cards", root);
        cardsRoot.anchorMin = cardsRoot.anchorMax = new Vector2(0.5f, 0.5f);
        cardsRoot.anchoredPosition = new Vector2(0f, -20f);
        cardsRoot.sizeDelta = new Vector2(1200f, 400f);

        choiceRoot.SetActive(false);
    }

    /// <summary>显示一组卡片。subtitle 不为空时替换副标题（装备槽："Pick your pen" 等）。</summary>
    public void ShowChoices(List<RunMod> choices, int pending, RunStats stats, Action<RunMod> pick, string subtitle = null)
    {
        EnsureEventSystem();
        currentChoices = choices;
        onPick = pick;
        subtitleOverride = subtitle;

        foreach (GameObject c in cards) Destroy(c);
        cards.Clear();

        float spacing = 380f;
        float[] tilts = { -3f, 2f, -1.5f, 2.5f, -2f };
        for (int i = 0; i < choices.Count; i++)
        {
            float x = (i - (choices.Count - 1) * 0.5f) * spacing;
            cards.Add(BuildCard(choices[i], i, new Vector2(x, 0f), tilts[i % tilts.Length], stats));
        }
        choiceRoot.SetActive(true);
        UpdateSubtitle();
    }

    void UpdateSubtitle()
    {
        int more = owner != null ? owner.PendingLevelUps - 1 : 0;
        string main = string.IsNullOrEmpty(subtitleOverride) ? "Pick one sticky note" : subtitleOverride;
        subtitleText.text = more > 0 ? main + "  (+" + more + " more)" : main;
    }

    GameObject BuildCard(RunMod mod, int index, Vector2 pos, float tilt, RunStats stats)
    {
        RectTransform card = NewRect("Card_" + mod.id, cardsRoot);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = pos;
        card.sizeDelta = new Vector2(320f, 320f);
        card.localRotation = Quaternion.Euler(0f, 0f, tilt);

        Image bg = card.gameObject.AddComponent<Image>();
        bg.color = mod.noteColor.HasValue ? mod.noteColor.Value : NoteYellow; // 超级模组：粉色便利贴
        bg.raycastTarget = true;
        Shadow sh = card.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.35f);
        sh.effectDistance = new Vector2(6f, -8f);

        Button btn = card.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 1f, 0.8f, 1f);
        cb.pressedColor = new Color(0.85f, 0.8f, 0.6f, 1f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        RunMod captured = mod;
        btn.onClick.AddListener(() => Choose(captured));

        // 顶部胶带
        RectTransform tape = NewRect("Tape", card);
        tape.anchorMin = tape.anchorMax = new Vector2(0.5f, 1f);
        tape.anchoredPosition = new Vector2(0f, 0f);
        tape.sizeDelta = new Vector2(130f, 36f);
        tape.localRotation = Quaternion.Euler(0f, 0f, -tilt * 1.5f);
        Image tapeImg = tape.gameObject.AddComponent<Image>();
        tapeImg.color = TapeColor;
        tapeImg.raycastTarget = false;

        // 编号提示（键盘 1/2/3）
        Text key = NewText("Key", card, 24, TextAnchor.UpperLeft);
        key.text = "[" + (index + 1) + "]";
        key.color = new Color(InkColor.r, InkColor.g, InkColor.b, 0.55f);
        Place(key.rectTransform, new Vector2(16f, -12f), new Vector2(80f, 34f), new Vector2(0f, 1f));

        // 装备槽标签（右上角）
        if (!string.IsNullOrEmpty(mod.slotLabel))
        {
            RectTransform badge = NewRect("Slot", card);
            Place(badge, new Vector2(-14f, -12f), new Vector2(96f, 34f), new Vector2(1f, 1f));
            Image badgeImg = badge.gameObject.AddComponent<Image>();
            badgeImg.color = SlotBadgeColor;
            badgeImg.raycastTarget = false;
            Text slot = NewText("SlotText", badge, 24, TextAnchor.MiddleCenter);
            slot.text = mod.slotLabel;
            slot.color = NoteYellow;
            RectTransform srt = slot.rectTransform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = srt.offsetMax = Vector2.zero;
        }

        Text name = NewText("Name", card, 40, TextAnchor.MiddleCenter);
        name.text = mod.displayName;
        Place(name.rectTransform, new Vector2(0f, -52f), new Vector2(296f, 90f), new Vector2(0.5f, 1f));

        Text desc = NewText("Desc", card, 28, TextAnchor.UpperCenter);
        desc.text = mod.description;
        Place(desc.rectTransform, new Vector2(0f, -150f), new Vector2(280f, 110f), new Vector2(0.5f, 1f));

        Text tags = NewText("Tags", card, 22, TextAnchor.LowerLeft);
        tags.text = string.Join(" / ", mod.tags).ToUpperInvariant();
        tags.color = new Color(InkColor.r, InkColor.g, InkColor.b, 0.6f);
        Place(tags.rectTransform, new Vector2(18f, 14f), new Vector2(200f, 34f), new Vector2(0f, 0f));

        if (mod.maxStacks > 1)
        {
            Text stack = NewText("Stacks", card, 24, TextAnchor.LowerRight);
            stack.text = (stats.GetStacks(mod.id) + 1) + "/" + mod.maxStacks;
            stack.color = tags.color;
            Place(stack.rectTransform, new Vector2(-18f, 14f), new Vector2(100f, 34f), new Vector2(1f, 0f));
        }

        return card.gameObject;
    }

    /// <summary>以卡片的某个角/边为锚点摆放子元素。</summary>
    static void Place(RectTransform rt, Vector2 pos, Vector2 size, Vector2 anchor)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public void PickIndex(int i)
    {
        if (currentChoices != null && i >= 0 && i < currentChoices.Count)
            Choose(currentChoices[i]);
    }

    void Choose(RunMod mod)
    {
        if (!IsVisible || onPick == null) return;
        onPick(mod);
    }

    public void SetChoiceVisible(bool visible)
    {
        if (currentChoices == null) return;
        if (choiceRoot.activeSelf != visible) choiceRoot.SetActive(visible);
    }

    public void HideChoices()
    {
        currentChoices = null;
        onPick = null;
        subtitleOverride = null;
        choiceRoot.SetActive(false);
        foreach (GameObject c in cards) Destroy(c);
        cards.Clear();
    }

    /// <summary>场景里没有 EventSystem 时补一个，否则按钮点不了。</summary>
    static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }

    // ---------------- 结算面板 ----------------

    /// <summary>在结算面板的分数下方加一行：等级和获得的模组。没有分数文字时放在屏幕下方。</summary>
    public void ShowEndLine(string content, Text anchor)
    {
        Text t;
        if (anchor != null)
        {
            t = NewText("RunSummary", anchor.transform, Mathf.Max(20, Mathf.RoundToInt(anchor.fontSize * 0.5f)), TextAnchor.UpperCenter);
            if (anchor.font != null) t.font = anchor.font;
            t.color = anchor.color;
            RectTransform rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -6f);
            rt.sizeDelta = new Vector2(1200f, 140f);
        }
        else
        {
            t = NewText("RunSummary", transform, 30, TextAnchor.LowerCenter);
            RectTransform rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 40f);
            rt.sizeDelta = new Vector2(1400f, 120f);
        }
        t.text = content;
    }

    // ---------------- 工具 ----------------

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    Text NewText(string name, Transform parent, int size, TextAnchor align)
    {
        RectTransform rt = NewRect(name, parent);
        Text t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = InkColor;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
