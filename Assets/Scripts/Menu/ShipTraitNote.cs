using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 菜单飞船属性面板上的"飞机特点"说明（T34）：例如 UFO 面板多一行「受击判定更小」。
/// 不改场景：MenuController 在 Start 时把本组件挂到自己身上并调 Build，按 Ships.shipPrefabs 找到每架飞机的属性面板，
/// 在最后一行属性（墨水恢复）下面用代码生成一行文字。文字由 RunLoadout.ShipTraitText(飞机名) 决定，没有特点的飞机不加。
/// 位置按「墨水上限 → 墨水恢复」两行的间距往下推一行；不合适时调 extraOffset。
/// </summary>
public class ShipTraitNote : MonoBehaviour
{
    [Tooltip("相对「再往下一行」位置的微调（属性行的本地坐标）")]
    [SerializeField] Vector2 extraOffset = Vector2.zero;
    [Tooltip("找不到两行属性来推算行距时用的行距（往下为负）")]
    [SerializeField] float fallbackRowStep = -32f;
    [SerializeField] Vector2 size = new Vector2(320f, 28f);
    [SerializeField] int fontSize = 18;
    [SerializeField] FontStyle fontStyle = FontStyle.Italic;

    const string NoteName = "ShipTraitNote";

    /// <summary>为每架有特点的飞机生成说明文字。重复调用不会重复生成。</summary>
    public void Build(Ships ships)
    {
        if (ships == null || ships.shipPrefabs == null) return;
        foreach (ShipPrefab sp in ships.shipPrefabs)
        {
            if (sp.prefab == null) continue;
            string text = RunLoadout.ShipTraitText(sp.name);
            if (string.IsNullOrEmpty(text)) continue;
            AttributeController ac = sp.prefab.GetComponent<AttributeController>();
            if (ac == null) continue;
            AddNote(ac, text);
        }
    }

    void AddNote(AttributeController ac, string text)
    {
        AttributeUI last = ac.inkRegen != null ? ac.inkRegen : ac.ink;
        if (last == null) return;
        RectTransform row = last.transform as RectTransform;
        Transform parent = last.transform.parent;
        if (row == null || parent == null || parent.Find(NoteName) != null) return;

        // 行距：墨水上限 → 墨水恢复两行的距离
        Vector2 step = new Vector2(0f, fallbackRowStep);
        RectTransform prev = ac.ink != null && ac.ink != last ? ac.ink.transform as RectTransform : null;
        if (prev != null && prev.parent == parent)
        {
            Vector2 d = row.anchoredPosition - prev.anchoredPosition;
            if (d.sqrMagnitude > 1f) step = d;
        }

        // 字体颜色照抄这一行的标签
        Text rowLabel = last.GetComponentInChildren<Text>(true);
        Color color = rowLabel != null ? rowLabel.color : Color.black;

        GameObject go = new GameObject(NoteName, typeof(RectTransform), typeof(Text));
        go.layer = last.gameObject.layer;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = row.anchorMin;
        rt.anchorMax = row.anchorMax;
        rt.pivot = row.pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = row.anchoredPosition + step + extraOffset;
        rt.SetSiblingIndex(row.GetSiblingIndex() + 1);

        Text t = go.GetComponent<Text>();
        t.font = UIFont.Default;
        t.fontSize = fontSize;
        t.fontStyle = fontStyle;
        t.alignment = TextAnchor.MiddleLeft;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.color = color;
        t.text = "* " + text;
    }
}
