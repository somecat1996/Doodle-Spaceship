using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 菜单右上角的语言切换按钮（MenuController 在 Start 时代码生成，不改场景）。
/// 点击：中文 ⇄ English，写进存档，然后重新加载当前菜单场景，所有界面立即用新语言显示。
/// </summary>
public class LanguageToggle : MonoBehaviour
{
    public const string ObjectName = "LanguageToggle";

    public Vector2 size = new Vector2(240f, 56f);
    public Vector2 margin = new Vector2(24f, 24f);
    public int fontSize = 26;
    public Color paperColor = new Color(1f, 0.98f, 0.9f, 0.95f);
    public Color inkColor = new Color(0.08f, 0.12f, 0.38f, 1f);

    Text label;

    /// <summary>在 canvas 的根画布上生成按钮；已经有了就不重复生成。canvas 为 null 时找场景里第一个根画布。</summary>
    public static LanguageToggle Create(Canvas canvas)
    {
        if (canvas != null) canvas = canvas.rootCanvas;
        if (canvas == null)
        {
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas) { canvas = c; break; }
        }
        if (canvas == null) return null;

        Transform existing = canvas.transform.Find(ObjectName);
        if (existing != null) return existing.GetComponent<LanguageToggle>();

        GameObject go = new GameObject(ObjectName, typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        LanguageToggle t = go.AddComponent<LanguageToggle>();
        t.Build();
        return t;
    }

    void Build()
    {
        RectTransform rt = (RectTransform)transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-margin.x, -margin.y);
        rt.sizeDelta = size;
        rt.localRotation = Quaternion.Euler(0f, 0f, 1.5f); // 歪一点，像贴上去的便利贴
        transform.SetAsLastSibling();

        Image bg = gameObject.AddComponent<Image>();
        bg.color = paperColor;

        Outline outline = gameObject.AddComponent<Outline>();
        outline.effectColor = inkColor;
        outline.effectDistance = new Vector2(2f, -2f);

        Button btn = gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(OnClick);

        GameObject tgo = new GameObject("Label", typeof(RectTransform));
        tgo.transform.SetParent(transform, false);
        RectTransform trt = (RectTransform)tgo.transform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(8f, 4f);
        trt.offsetMax = new Vector2(-8f, -4f);
        label = tgo.AddComponent<Text>();
        label.font = UIFont.Default;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = inkColor;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.raycastTarget = false;
        Refresh();
    }

    void Refresh()
    {
        if (label != null) label.text = Loc.Get("ui.language");
    }

    void OnClick()
    {
        Loc.ToggleLanguage();
        Refresh();
        // 场景里写死的文字和已经生成的界面只在创建时翻译，重新加载菜单最省事，也保证全部立即生效
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
