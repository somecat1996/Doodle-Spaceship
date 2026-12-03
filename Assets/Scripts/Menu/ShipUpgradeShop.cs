using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 菜单飞船面板上的属性升级按钮（墨水上限 / 墨水恢复）。
/// 不改场景：MenuController 在 Start 时把本组件挂到自己身上（场景里已经手动挂了就用现成的，方便在 Inspector 调参），
/// 然后按 Ships.shipPrefabs → AttributeController.ink / inkRegen 找到属性行，在每行星星右侧用代码生成一个 "+价格" 按钮。
/// - 满级显示 "MAX" 且不可点；金币不够时按钮变灰不可点；未解锁的飞船隐藏按钮。
/// - 购买走 SaveSystem.TryUpgradeShipStat（扣金币、等级加一、写盘），成功后立即点亮一颗星并刷新金币。
/// - 每帧对比存档状态（金币、解锁、等级），有变化才改 UI，所以切换飞船、购买飞船、金币变化都会自动刷新。
/// </summary>
public class ShipUpgradeShop : MonoBehaviour
{
    [Header("Price")]
    [Tooltip("升级价格 = pricePerLevel × (当前等级 + 1)")]
    [SerializeField] int pricePerLevel = 50;

    [Header("Layout (属性行的本地坐标，与 AttributeUI 的 startPosition / offset 同一坐标系)")]
    [SerializeField] Vector2 buttonSize = new Vector2(56f, 24f);
    [Tooltip("星星的半宽：按钮从最后一颗星的中心再往右这么远开始算")]
    [SerializeField] float starHalfWidth = 14f;
    [Tooltip("最后一颗星右边缘到按钮左边缘的间距")]
    [SerializeField] float gapAfterStars = 6f;
    [Tooltip("整体微调偏移")]
    [SerializeField] Vector2 extraOffset = Vector2.zero;
    [SerializeField] int fontSize = 16;

    [Header("Text")]
    [SerializeField] string maxLabel = "MAX";
    [SerializeField] string pricePrefix = "+";
    [Tooltip("金币不够 / 满级时文字的透明度")]
    [Range(0f, 1f)] [SerializeField] float disabledTextAlpha = 0.45f;

    const string ButtonName = "UpgradeButton";

    class Entry
    {
        public string ship;
        public string stat;
        public AttributeUI ui;
        public Button button;
        public Text label;
        public Color textColor;
        public int shownKey = int.MinValue; // 上次刷新时的状态，用来避免每帧重写 UI
    }

    readonly List<Entry> entries = new List<Entry>();
    MenuController menu;

    void Awake()
    {
        SaveSystem.UpgradePricePerLevel = pricePerLevel;
    }

    void OnValidate()
    {
        if (Application.isPlaying) SaveSystem.UpgradePricePerLevel = pricePerLevel;
    }

    /// <summary>为每艘飞船的墨水上限 / 墨水恢复行生成按钮。重复调用不会重复生成。</summary>
    public void Build(Ships ships, MenuController owner)
    {
        menu = owner;
        SaveSystem.UpgradePricePerLevel = pricePerLevel;
        if (ships == null || ships.shipPrefabs == null) return;

        Font fallbackFont = owner != null && owner.wallet != null ? owner.wallet.font : null;

        foreach (ShipPrefab sp in ships.shipPrefabs)
        {
            if (sp.prefab == null) continue;
            AttributeController controller = sp.prefab.GetComponent<AttributeController>();
            ShipSave save = SaveSystem.Data.GetShip(sp.name);
            if (controller == null || save == null) continue;

            // 同一艘飞船的两个按钮对齐到同一列：按两行中星星更多的那一行算
            int stars = Mathf.Max(MaxOf(save.ink), MaxOf(save.inkRegen));
            AddEntry(sp.name, ShipSave.Ink, controller.ink, controller, stars, fallbackFont);
            AddEntry(sp.name, ShipSave.InkRegen, controller.inkRegen, controller, stars, fallbackFont);
        }
        RefreshAll(true);
    }

    static int MaxOf(StatSave s) => s != null ? s.max : 0;

    void AddEntry(string ship, string stat, AttributeUI ui, AttributeController controller, int stars, Font fallbackFont)
    {
        if (ui == null) return;
        if (ui.transform.Find(ButtonName) != null) return; // 已经生成过

        Text rowLabel = ui.GetComponentInChildren<Text>(true);
        Font font = rowLabel != null && rowLabel.font != null ? rowLabel.font : fallbackFont;
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Color textColor = rowLabel != null ? rowLabel.color : Color.black;

        // 按钮本体：外观照抄同面板的 Select 按钮
        GameObject go = new GameObject(ButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = ui.gameObject.layer;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(ui.transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f); // 左边缘对齐到星星右侧
        rt.sizeDelta = buttonSize;
        float lastStarX = ui.startPosition + Mathf.Max(0, stars - 1) * ui.offset;
        rt.anchoredPosition = new Vector2(lastStarX + starHalfWidth + gapAfterStars, 0f) + extraOffset;

        Image image = go.GetComponent<Image>();
        Button button = go.GetComponent<Button>();
        Button template = controller.select != null ? controller.select : controller.buy;
        if (template != null)
        {
            Image src = template.targetGraphic as Image;
            if (src == null) src = template.GetComponent<Image>();
            if (src != null)
            {
                image.sprite = src.sprite;
                image.type = src.type;
                image.color = src.color;
                image.material = src.material;
                image.pixelsPerUnitMultiplier = src.pixelsPerUnitMultiplier;
            }
            button.transition = template.transition;
            button.colors = template.colors;
            button.spriteState = template.spriteState;
        }
        button.targetGraphic = image;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;

        // 文字
        GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
        textGo.layer = go.layer;
        RectTransform trt = (RectTransform)textGo.transform;
        trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        Text label = textGo.GetComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.color = textColor;

        Entry e = new Entry { ship = ship, stat = stat, ui = ui, button = button, label = label, textColor = textColor };
        button.onClick.AddListener(() => OnClick(e));
        entries.Add(e);
    }

    void OnClick(Entry e)
    {
        if (!SaveSystem.TryUpgradeShipStat(e.ship, e.stat)) return;
        e.ui.Upgrade();                       // 立即点亮下一颗星
        if (menu != null) menu.RefreshWallet();
        RefreshAll(true);
    }

    void Update()
    {
        RefreshAll(false);
    }

    /// <summary>按存档刷新所有按钮。force 为 false 时只改状态有变化的按钮。</summary>
    public void RefreshAll(bool force)
    {
        if (entries.Count == 0) return;
        SaveData data = SaveSystem.Data;
        int coins = data.coins;
        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            if (e.button == null) continue;
            ShipSave ship = data.GetShip(e.ship);
            StatSave stat = ship != null ? ship.GetStat(e.stat) : null;

            int key;
            int price = -1;
            if (ship == null || !ship.unlocked || stat == null) key = -1;          // 隐藏
            else
            {
                price = SaveSystem.GetUpgradePrice(stat);
                if (price < 0) key = -2;                                          // 满级
                else key = price * 2 + (coins >= price ? 1 : 0);                 // 价格 + 是否买得起
            }
            if (!force && key == e.shownKey) continue;
            e.shownKey = key;

            if (key == -1)
            {
                e.button.gameObject.SetActive(false);
                continue;
            }
            e.button.gameObject.SetActive(true);

            bool interactable;
            if (key == -2)
            {
                e.label.text = maxLabel;
                interactable = false;
            }
            else
            {
                e.label.text = pricePrefix + price;
                interactable = coins >= price;
            }
            e.button.interactable = interactable;
            Color c = e.textColor;
            if (!interactable) c.a *= disabledTextAlpha;
            e.label.color = c;
        }
    }
}
