using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 墨线系统的屏幕界面（uGUI，运行时代码创建，不改场景）：
/// 左下角一行状态文字 + 一根墨水条。墨水条平滑跟随墨水量，
/// 消耗时后面有一段浅色"拖尾"慢慢追上；墨水耗尽待松开右键时变红闪烁。
/// 字体优先使用项目里的手写字体（只含 ASCII，所以文字用英文）。
/// </summary>
public class InkHud : MonoBehaviour
{
    InkSystem owner;

    RectTransform barFill;
    RectTransform barTrail;
    Image fillImage;
    Image trailImage;
    Image barBg;
    GameObject barRoot;
    Text statusText;
    Outline barOutline;

    float shownRatio = 1f;   // 墨水条当前显示的比例（平滑）
    float trailRatio = 1f;   // 拖尾的比例（比 shownRatio 慢）
    float trailHold;         // 拖尾开始追赶前的停顿
    string lastStatus;

    /// <summary>创建 HUD（独立的根物体，与 InkSystem 在同一场景；不能做 InkSystem 的子物体，因为 F1 关闭时会清空子物体）。</summary>
    public static InkHud Create(InkSystem owner)
    {
        GameObject go = new GameObject("InkHud");
        if (owner.gameObject.scene.IsValid())
            SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = owner.hudSortingOrder;

        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = owner.hudReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        // 不加 GraphicRaycaster：HUD 不应拦截鼠标

        InkHud hud = go.AddComponent<InkHud>();
        hud.owner = owner;
        hud.Build(FindFont(owner));
        return hud;
    }

    /// <summary>
    /// 找字体：Inspector 指定 > 已加载的同名项目字体（Main 场景的 UI 引用了它，所以运行时已在内存里）
    /// > Unity 内置 LegacyRuntime.ttf。
    /// </summary>
    static Font FindFont(InkSystem owner)
    {
        if (owner.hudFont != null) return owner.hudFont;
        if (!string.IsNullOrEmpty(owner.hudFontName))
        {
            foreach (Font f in Resources.FindObjectsOfTypeAll<Font>())
            {
                if (f != null && f.name == owner.hudFontName) return f;
            }
        }
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    void Build(Font font)
    {
        // 左下角容器
        RectTransform root = NewRect("Root", transform);
        root.anchorMin = root.anchorMax = Vector2.zero;
        root.pivot = Vector2.zero;
        root.anchoredPosition = owner.guiOffset;
        root.sizeDelta = new Vector2(Mathf.Max(owner.inkBarSize.x, 420f), owner.inkBarSize.y + owner.hudFontSize + 12f);

        // 墨水条
        RectTransform bar = NewRect("InkBar", root);
        bar.anchorMin = bar.anchorMax = Vector2.zero;
        bar.pivot = Vector2.zero;
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = owner.inkBarSize;
        barRoot = bar.gameObject;
        barBg = bar.gameObject.AddComponent<Image>();
        barBg.color = owner.hudBarBackColor;
        barBg.raycastTarget = false;
        // 描边：像圆珠笔勾的框
        barOutline = bar.gameObject.AddComponent<Outline>();
        barOutline.effectColor = owner.inkColor;
        barOutline.effectDistance = new Vector2(2f, -2f);

        trailImage = NewBarImage("Trail", bar, out barTrail);
        trailImage.color = owner.hudTrailColor;
        fillImage = NewBarImage("Fill", bar, out barFill);
        fillImage.color = owner.inkColor;

        // 状态文字（在墨水条上方）
        RectTransform textRect = NewRect("Status", root);
        textRect.anchorMin = textRect.anchorMax = Vector2.zero;
        textRect.pivot = Vector2.zero;
        textRect.anchoredPosition = new Vector2(0f, owner.inkBarSize.y + 6f);
        textRect.sizeDelta = new Vector2(800f, owner.hudFontSize + 8f);
        statusText = textRect.gameObject.AddComponent<Text>();
        statusText.font = font;
        statusText.fontSize = owner.hudFontSize;
        statusText.alignment = TextAnchor.LowerLeft;
        statusText.horizontalOverflow = HorizontalWrapMode.Overflow;
        statusText.verticalOverflow = VerticalWrapMode.Overflow;
        statusText.color = owner.hudTextColor;
        statusText.raycastTarget = false;
        // 浅色描边保证在深色背景/敌人身上也看得清
        Outline textOutline = textRect.gameObject.AddComponent<Outline>();
        textOutline.effectColor = new Color(1f, 1f, 1f, 0.55f);
        textOutline.effectDistance = new Vector2(1.5f, -1.5f);
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    /// <summary>条内的一层：左对齐拉伸，宽度用 anchorMax.x 表示比例（不依赖 Sprite，所以不用 Filled 类型）。</summary>
    static Image NewBarImage(string name, Transform parent, out RectTransform rt)
    {
        rt = NewRect(name, parent);
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.offsetMin = new Vector2(2f, 2f);   // 内边距
        rt.offsetMax = new Vector2(-2f, -2f);
        Image img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    static void SetRatio(RectTransform rt, float ratio)
    {
        Vector2 max = rt.anchorMax;
        max.x = Mathf.Clamp01(ratio);
        rt.anchorMax = max;
    }

    void LateUpdate()
    {
        if (owner == null) return;

        bool on = owner.inkEnabled;
        bool exhausted = owner.WaitingForRelease;
        bool drawing = owner.IsDrawing;
        float ratio = owner.maxInk > 0f ? Mathf.Clamp01(owner.Ink / owner.maxInk) : 0f;
        bool tooLow = !drawing && owner.Ink < owner.minInkToStart;

        // ---- 状态文字（只在内容变化时赋值，避免每帧重建网格）----
        string status;
        if (!on) status = "INK  OFF     F1  turn on";
        else if (exhausted) status = "OUT OF INK  -  release Left Mouse";
        else if (drawing) status = "INK  ON     drawing...";
        else status = "INK  ON     Left Mouse  draw     Right Mouse  skill     F1  off";
        if (status != lastStatus)
        {
            statusText.text = status;
            lastStatus = status;
        }
        statusText.color = exhausted ? owner.hudExhaustedColor : owner.hudTextColor;

        if (barRoot.activeSelf != on) barRoot.SetActive(on);
        if (!on)
        {
            shownRatio = trailRatio = ratio;
            return;
        }

        // ---- 墨水条 ----
        float dt = Time.unscaledDeltaTime;
        shownRatio = Mathf.Lerp(shownRatio, ratio, 1f - Mathf.Exp(-dt * 18f));
        if (ratio >= trailRatio)
        {
            trailRatio = shownRatio; // 恢复时拖尾直接跟上
            trailHold = 0f;
        }
        else
        {
            // 消耗时拖尾先停顿一下再追赶，看得出"刚用掉多少"
            if (drawing) trailHold = 0.25f;
            else trailHold -= dt;
            if (trailHold <= 0f)
                trailRatio = Mathf.MoveTowards(trailRatio, shownRatio, dt * 0.8f);
        }
        SetRatio(barFill, shownRatio);
        SetRatio(barTrail, Mathf.Max(trailRatio, shownRatio));

        Color fill;
        if (exhausted)
        {
            // 耗尽：红色闪烁，同时整根条的描边也变红
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f);
            fill = Color.Lerp(owner.hudExhaustedColor, Color.white, 0.35f * k);
            barOutline.effectColor = owner.hudExhaustedColor;
        }
        else
        {
            fill = tooLow ? Color.Lerp(owner.inkColor, Color.gray, 0.6f) : owner.inkColor;
            barOutline.effectColor = owner.inkColor;
        }
        fillImage.color = fill;
    }
}
