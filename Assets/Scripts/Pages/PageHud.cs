using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 纸页 HUD（运行时创建的 uGUI，Screen Space Overlay，参考分辨率 1920×1080）：
///  - 顶部（经验条下方）：页码与阶段，例如 "PAGE 1 | 1:32"。
///  - Boss 名称与血条。
///  - 屏幕中央的大字横幅（"PAGE 2"、"ERASER KING"、"CLASS DISMISSED!"）。
///  - 翻页遮罩：一张带横线的白纸从右侧盖过来，再向左翻走。
/// 排序 250：高于墨水 HUD（50）和老师巡视（60），低于局内成长选卡（300）。
/// </summary>
public class PageHud : MonoBehaviour
{
    public const int SortingOrder = 250;
    const string FontName = "MEllybO0_fONt";

    PageDirector owner;
    Font font;

    Text pageText;
    RectTransform bossRoot;
    Text bossName;
    RectTransform bossFill;
    Image bossFillImage;
    float shownRatio = 1f;

    RectTransform cover;
    Text bannerText;
    float bannerTimer;
    float bannerDuration;
    bool bannerHold;

    public static PageHud Create(PageDirector owner)
    {
        GameObject go = new GameObject("PageHud");
        if (owner.gameObject.scene.IsValid())
            SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        PageHud hud = go.AddComponent<PageHud>();
        hud.owner = owner;
        hud.font = FindFont();
        hud.Build();
        return hud;
    }

    static Font FindFont()
    {
        foreach (Font f in Resources.FindObjectsOfTypeAll<Font>())
            if (f != null && f.name == FontName) return f;
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    void Build()
    {
        // 页码
        pageText = NewText("PageLabel", transform, owner.pageLabelFontSize, TextAnchor.MiddleCenter);
        RectTransform pt = pageText.rectTransform;
        pt.anchorMin = pt.anchorMax = new Vector2(0.5f, 1f);
        pt.pivot = new Vector2(0.5f, 1f);
        pt.anchoredPosition = owner.pageLabelOffset;
        pt.sizeDelta = new Vector2(900f, owner.pageLabelFontSize + 10f);

        // Boss 血条
        bossRoot = NewRect("BossBar", transform);
        bossRoot.anchorMin = bossRoot.anchorMax = new Vector2(0.5f, 1f);
        bossRoot.pivot = new Vector2(0.5f, 1f);
        bossRoot.anchoredPosition = owner.bossBarOffset;
        bossRoot.sizeDelta = new Vector2(owner.bossBarSize.x, owner.bossBarSize.y + owner.bossNameFontSize + 8f);

        bossName = NewText("Name", bossRoot, owner.bossNameFontSize, TextAnchor.LowerCenter);
        RectTransform nt = bossName.rectTransform;
        nt.anchorMin = new Vector2(0f, 1f);
        nt.anchorMax = new Vector2(1f, 1f);
        nt.pivot = new Vector2(0.5f, 1f);
        nt.anchoredPosition = Vector2.zero;
        nt.sizeDelta = new Vector2(400f, owner.bossNameFontSize + 6f);

        RectTransform bg = NewRect("Bg", bossRoot);
        bg.anchorMin = bg.anchorMax = new Vector2(0.5f, 0f);
        bg.pivot = new Vector2(0.5f, 0f);
        bg.anchoredPosition = Vector2.zero;
        bg.sizeDelta = owner.bossBarSize;
        Image bgImg = bg.gameObject.AddComponent<Image>();
        bgImg.color = new Color(0.1f, 0.1f, 0.15f, 0.65f);
        bgImg.raycastTarget = false;

        bossFill = NewRect("Fill", bg);
        bossFill.anchorMin = Vector2.zero;
        bossFill.anchorMax = Vector2.one;
        bossFill.offsetMin = new Vector2(3f, 3f);
        bossFill.offsetMax = new Vector2(-3f, -3f);
        bossFillImage = bossFill.gameObject.AddComponent<Image>();
        bossFillImage.color = owner.bossBarColor;
        bossFillImage.raycastTarget = false;
        bossRoot.gameObject.SetActive(false);

        // 翻页遮罩：一张带横线的纸
        cover = NewRect("PageCover", transform);
        cover.pivot = new Vector2(0.5f, 0.5f);
        Image paper = cover.gameObject.AddComponent<Image>();
        paper.color = owner.paperColor;
        paper.raycastTarget = false;
        int lines = 14;
        for (int i = 1; i <= lines; i++)
        {
            RectTransform l = NewRect("Rule", cover);
            float y = (float)i / (lines + 1);
            l.anchorMin = new Vector2(0f, y);
            l.anchorMax = new Vector2(1f, y);
            l.sizeDelta = new Vector2(0f, 3f);
            Image li = l.gameObject.AddComponent<Image>();
            li.color = owner.paperLineColor;
            li.raycastTarget = false;
        }
        RectTransform margin = NewRect("Margin", cover);
        margin.anchorMin = new Vector2(0.1f, 0f);
        margin.anchorMax = new Vector2(0.1f, 1f);
        margin.sizeDelta = new Vector2(4f, 0f);
        Image mi = margin.gameObject.AddComponent<Image>();
        mi.color = owner.paperMarginColor;
        mi.raycastTarget = false;
        // 翻页的纸边阴影（贴在遮罩左边缘外侧）
        RectTransform edge = NewRect("Edge", cover);
        edge.anchorMin = new Vector2(0f, 0f);
        edge.anchorMax = new Vector2(0f, 1f);
        edge.pivot = new Vector2(1f, 0.5f);
        edge.sizeDelta = new Vector2(36f, 0f);
        Image ei = edge.gameObject.AddComponent<Image>();
        ei.color = new Color(0f, 0f, 0f, 0.18f);
        ei.raycastTarget = false;
        SetCover(0f, 0f);

        // 中央横幅（在遮罩之上）
        bannerText = NewText("Banner", transform, owner.bannerFontSize, TextAnchor.MiddleCenter);
        RectTransform bt = bannerText.rectTransform;
        bt.anchorMin = bt.anchorMax = new Vector2(0.5f, 0.5f);
        bt.anchoredPosition = new Vector2(0f, 60f);
        bt.sizeDelta = new Vector2(1600f, owner.bannerFontSize * 1.6f);
        Outline o = bannerText.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(1f, 1f, 1f, 0.8f);
        o.effectDistance = new Vector2(3f, -3f);
        bannerText.gameObject.SetActive(false);
    }

    // ---------------- 外部接口 ----------------

    public void SetPageLabel(string s)
    {
        if (pageText != null && pageText.text != s) pageText.text = s;
    }

    public void ShowBoss(string name)
    {
        bossRoot.gameObject.SetActive(true);
        bossName.text = name;
        shownRatio = 1f;
        bossFill.anchorMax = Vector2.one;
    }

    public void UpdateBoss(string name, float ratio, bool enraged)
    {
        if (!bossRoot.gameObject.activeSelf) return;
        bossName.text = enraged ? name + " - ENRAGED" : name;
        shownRatio = Mathf.MoveTowards(shownRatio, Mathf.Clamp01(ratio), Time.unscaledDeltaTime * 1.5f);
        bossFill.anchorMax = new Vector2(shownRatio, 1f);
        bossFillImage.color = enraged ? owner.bossBarEnragedColor : owner.bossBarColor;
    }

    public void HideBoss()
    {
        if (bossRoot != null) bossRoot.gameObject.SetActive(false);
    }

    /// <summary>显示横幅。duration <= 0 表示一直显示直到 HideBanner。</summary>
    public void ShowBanner(string s, float duration, Color color)
    {
        bannerText.text = s;
        bannerText.color = color;
        bannerText.gameObject.SetActive(true);
        bannerHold = duration <= 0f;
        bannerDuration = Mathf.Max(0.01f, duration);
        bannerTimer = bannerDuration;
    }

    public void HideBanner()
    {
        bannerText.gameObject.SetActive(false);
        bannerHold = false;
    }

    /// <summary>翻页遮罩：inAmount 0→1 从右侧盖上；outAmount 0→1 向左翻走。</summary>
    public void SetCover(float inAmount, float outAmount)
    {
        inAmount = Mathf.Clamp01(inAmount);
        outAmount = Mathf.Clamp01(outAmount);
        cover.anchorMin = new Vector2(1f - inAmount, 0f);
        cover.anchorMax = new Vector2(1f - outAmount, 1f);
        cover.offsetMin = cover.offsetMax = Vector2.zero;
        cover.gameObject.SetActive(inAmount > 0f && outAmount < 1f);
    }

    void Update()
    {
        if (!bannerText.gameObject.activeSelf || bannerHold) return;
        bannerTimer -= Time.deltaTime;
        // 最后 30% 时间淡出
        float k = Mathf.Clamp01(bannerTimer / (bannerDuration * 0.3f));
        Color c = bannerText.color;
        c.a = k;
        bannerText.color = c;
        if (bannerTimer <= 0f) bannerText.gameObject.SetActive(false);
    }

    // ---------------- 工具 ----------------

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    Text NewText(string name, Transform parent, int size, TextAnchor anchor)
    {
        RectTransform rt = NewRect(name, parent);
        Text t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = anchor;
        t.color = owner.textColor;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
