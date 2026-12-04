using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 课间界面（uGUI，代码创建）：标题 + 副标题 + 一排便利贴卡片 + 可选的 "BACK" 按钮。
/// 外观仿照 RunUI 的升级便利贴（不改 RunUI）。排序高于 RunUI（300）和 PageHud（250）。游戏内文字只用英文。
/// </summary>
public class IntermissionUI : MonoBehaviour
{
    public const int SortingOrder = 320;
    const string FontName = "MEllybO0_fONt";

    static readonly Color InkColor = new Color(0.08f, 0.12f, 0.38f, 1f);
    static readonly Color TapeColor = new Color(1f, 1f, 1f, 0.55f);
    static readonly Color DisabledColor = new Color(0.72f, 0.72f, 0.72f, 1f);

    /// <summary>一张卡片的内容。</summary>
    public class CardSpec
    {
        public string title;
        public string body;
        public string footer;
        public Color color = new Color(1f, 0.92f, 0.42f, 1f);
        public bool enabled = true;
        public Texture preview; // 可选：纸面预览图
    }

    Font font;
    GameObject root;
    Text titleText;
    Text subtitleText;
    RectTransform cardsRoot;
    GameObject backButton;
    readonly List<GameObject> cards = new List<GameObject>();
    List<CardSpec> specs;
    Action<int> onPick;
    Action onBack;

    public bool IsVisible { get { return root != null && root.activeSelf; } }

    public static IntermissionUI Create(Scene scene)
    {
        GameObject go = new GameObject("IntermissionUI");
        if (scene.IsValid()) SceneManager.MoveGameObjectToScene(go, scene);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        IntermissionUI ui = go.AddComponent<IntermissionUI>();
        ui.font = FindFont();
        ui.Build();
        return ui;
    }

    static Font FindFont()
    {
        foreach (Font f in Resources.FindObjectsOfTypeAll<Font>())
            if (f != null && f.name == FontName) return f;
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    void Build()
    {
        RectTransform r = NewRect("BreakPanel", transform);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        Image dim = r.gameObject.AddComponent<Image>();
        dim.color = new Color(0.05f, 0.06f, 0.12f, 0.55f);
        dim.raycastTarget = true; // 挡住后面的点击
        root = r.gameObject;

        titleText = NewText("Title", r, 80, TextAnchor.MiddleCenter);
        titleText.color = Color.white;
        Center(titleText.rectTransform, new Vector2(0f, 340f), new Vector2(1200f, 110f));

        subtitleText = NewText("Subtitle", r, 32, TextAnchor.MiddleCenter);
        subtitleText.color = new Color(1f, 1f, 1f, 0.88f);
        Center(subtitleText.rectTransform, new Vector2(0f, 268f), new Vector2(1400f, 54f));

        cardsRoot = NewRect("Cards", r);
        Center(cardsRoot, new Vector2(0f, -20f), new Vector2(1400f, 420f));

        // BACK 按钮（子页面才显示）
        RectTransform b = NewRect("Back", r);
        Center(b, new Vector2(0f, -330f), new Vector2(220f, 64f));
        Image bImg = b.gameObject.AddComponent<Image>();
        bImg.color = new Color(1f, 1f, 1f, 0.85f);
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = bImg;
        btn.onClick.AddListener(Back);
        Text bt = NewText("Label", b, 30, TextAnchor.MiddleCenter);
        bt.text = "BACK";
        Stretch(bt.rectTransform);
        backButton = b.gameObject;

        root.SetActive(false);
    }

    /// <summary>显示一组卡片。back 不为 null 时显示 BACK 按钮（也可按 Backspace）。</summary>
    public void Show(string title, string subtitle, List<CardSpec> list, Action<int> pick, Action back)
    {
        EnsureEventSystem();
        specs = list;
        onPick = pick;
        onBack = back;
        titleText.text = title;
        subtitleText.text = subtitle;
        backButton.SetActive(back != null);

        foreach (GameObject c in cards) Destroy(c);
        cards.Clear();
        float spacing = list.Count > 3 ? 330f : 390f;
        float[] tilts = { -2.5f, 2f, -1.5f, 2.5f };
        for (int i = 0; i < list.Count; i++)
        {
            float x = (i - (list.Count - 1) * 0.5f) * spacing;
            cards.Add(BuildCard(list[i], i, new Vector2(x, 0f), tilts[i % tilts.Length]));
        }
        root.SetActive(true);
    }

    GameObject BuildCard(CardSpec spec, int index, Vector2 pos, float tilt)
    {
        bool hasPreview = spec.preview != null;
        RectTransform card = NewRect("Card_" + index, cardsRoot);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = pos;
        card.sizeDelta = new Vector2(330f, hasPreview ? 400f : 340f);
        card.localRotation = Quaternion.Euler(0f, 0f, tilt);

        Image bg = card.gameObject.AddComponent<Image>();
        bg.color = spec.enabled ? spec.color : DisabledColor;
        bg.raycastTarget = true;
        Shadow sh = card.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.35f);
        sh.effectDistance = new Vector2(6f, -8f);

        Button btn = card.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.interactable = spec.enabled;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 1f, 0.85f, 1f);
        cb.pressedColor = new Color(0.85f, 0.8f, 0.6f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        int captured = index;
        btn.onClick.AddListener(() => PickIndex(captured));

        RectTransform tape = NewRect("Tape", card);
        tape.anchorMin = tape.anchorMax = new Vector2(0.5f, 1f);
        tape.anchoredPosition = Vector2.zero;
        tape.sizeDelta = new Vector2(130f, 36f);
        tape.localRotation = Quaternion.Euler(0f, 0f, -tilt * 1.5f);
        Image tapeImg = tape.gameObject.AddComponent<Image>();
        tapeImg.color = TapeColor;
        tapeImg.raycastTarget = false;

        Color soft = new Color(InkColor.r, InkColor.g, InkColor.b, 0.55f);
        Text key = NewText("Key", card, 24, TextAnchor.UpperLeft);
        key.text = "[" + (index + 1) + "]";
        key.color = soft;
        Place(key.rectTransform, new Vector2(16f, -12f), new Vector2(80f, 34f), new Vector2(0f, 1f));

        float y = -48f;
        Text name = NewText("Name", card, 38, TextAnchor.MiddleCenter);
        name.text = spec.title;
        Place(name.rectTransform, new Vector2(0f, y), new Vector2(306f, 70f), new Vector2(0.5f, 1f));
        y -= 74f;

        if (hasPreview)
        {
            RectTransform pr = NewRect("Preview", card);
            Place(pr, new Vector2(0f, y), new Vector2(270f, 152f), new Vector2(0.5f, 1f));
            RawImage img = pr.gameObject.AddComponent<RawImage>();
            img.texture = spec.preview;
            img.raycastTarget = false;
            Outline ol = pr.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.4f);
            y -= 160f;
        }

        Text body = NewText("Body", card, 27, TextAnchor.UpperCenter);
        body.text = spec.body;
        Place(body.rectTransform, new Vector2(0f, y), new Vector2(290f, hasPreview ? 90f : 150f), new Vector2(0.5f, 1f));

        if (!string.IsNullOrEmpty(spec.footer))
        {
            Text foot = NewText("Footer", card, 24, TextAnchor.LowerCenter);
            foot.text = spec.footer;
            foot.color = spec.enabled ? soft : new Color(0.6f, 0.1f, 0.1f, 0.9f);
            Place(foot.rectTransform, new Vector2(0f, 14f), new Vector2(300f, 34f), new Vector2(0.5f, 0f));
        }
        return card.gameObject;
    }

    public void PickIndex(int i)
    {
        if (!IsVisible || specs == null || i < 0 || i >= specs.Count || !specs[i].enabled || onPick == null) return;
        onPick(i);
    }

    public void Back()
    {
        if (!IsVisible || onBack == null) return;
        onBack();
    }

    public void SetVisible(bool visible)
    {
        if (specs == null) return;
        if (root.activeSelf != visible) root.SetActive(visible);
    }

    public void Hide()
    {
        specs = null;
        onPick = null;
        onBack = null;
        foreach (GameObject c in cards) Destroy(c);
        cards.Clear();
        root.SetActive(false);
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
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

    static void Center(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void Place(RectTransform rt, Vector2 pos, Vector2 size, Vector2 anchor)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
