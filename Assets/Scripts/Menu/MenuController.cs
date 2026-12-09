using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuController : MonoBehaviour
{
    public Text wallet;
    public Ships shipsPanel;
    public Props propsPanel;

    [Tooltip("Start 时如果飞船 / 技能面板是隐藏的就先显示出来。Menu.unity 里两个面板被存成了未激活，不显示的话 Ships/Props 的 Awake 不会执行，初始化会空引用")]
    [SerializeField] bool showPanelsOnStart = true;
    [Tooltip("打印购买流程日志（前缀 [MenuBuy]），并在左键按下时打印 UI 射线命中的对象，排查按钮被挡住用")]
    [SerializeField] bool debugLog = false;

    int money;
    ShipUpgradeShop upgradeShop;
    private void Start()
    {
        LoadSave();
    }

    // 存档统一由 SaveSystem 读写（persistentDataPath/save.json）；菜单的购买、选择会立即写盘，战斗场景读的是同一份数据
    void LoadSave()
    {
        SaveSystem.LogPurchases = debugLog;
        // 面板未激活时 Ships/Props 的 Awake 不会执行（字典为空），下面的初始化会抛空引用并中断整个 LoadSave，
        // 结果是购买/选择按钮停留在场景里的默认状态、价格为 0、墨水升级按钮也不会生成。先把面板显示出来。
        if (showPanelsOnStart)
        {
            if (shipsPanel != null && !shipsPanel.gameObject.activeSelf) shipsPanel.gameObject.SetActive(true);
            if (propsPanel != null && !propsPanel.gameObject.activeSelf) propsPanel.gameObject.SetActive(true);
        }

        SaveData data = SaveSystem.Data;
        if (debugLog)
            Debug.Log("[MenuBuy] LoadSave: coins=" + data.coins + " shipsPanel active=" + (shipsPanel != null && shipsPanel.gameObject.activeInHierarchy)
                + " propsPanel active=" + (propsPanel != null && propsPanel.gameObject.activeInHierarchy) + " save=" + SaveSystem.SavePath);
        shipsPanel.InitShip(data.ships);
        propsPanel.InitProp(data.skills);

        shipsPanel.SetActiveShip(data.activeShip);
        shipsPanel.SetSelectedShip(data.activeShip);
        propsPanel.SetActiveProp(data.activeSkill);
        propsPanel.SetSelectedProp(data.activeSkill);
        RefreshWallet();

        // 墨水升级按钮：代码生成在飞船面板的属性行旁边（场景里手动挂了 ShipUpgradeShop 就用它的参数）
        upgradeShop = GetComponent<ShipUpgradeShop>();
        if (upgradeShop == null) upgradeShop = gameObject.AddComponent<ShipUpgradeShop>();
        upgradeShop.Build(shipsPanel, this);
        // 飞机自带特点的说明（T34：UFO「受击判定更小」），代码生成在属性行下面
        ShipTraitNote traitNote = GetComponent<ShipTraitNote>();
        if (traitNote == null) traitNote = gameObject.AddComponent<ShipTraitNote>();
        traitNote.Build(shipsPanel);

        // 语言切换按钮（代码生成在菜单右上角，点了立即切换并重新加载菜单）
        LanguageToggle.Create(wallet != null ? wallet.canvas : null);
        // 设置按钮（T11，语言按钮下面；切换语言重新加载后自动重新打开设置面板）
        SettingsPanel.CreateMenuButton(wallet != null ? wallet.canvas : null);
        // 涂鸦图鉴按钮（T14，设置按钮下面）
        CodexPanel.CreateMenuButton(wallet != null ? wallet.canvas : null);
    }

    // 调试：左键按下时打印 UI 射线命中的前几个对象（只在 debugLog 打开时）
    void Update()
    {
        if (!debugLog || !Input.GetMouseButtonDown(0)) return;
        EventSystem es = EventSystem.current;
        if (es == null) { Debug.Log("[MenuBuy] Click: no EventSystem"); return; }
        PointerEventData ped = new PointerEventData(es) { position = Input.mousePosition };
        List<RaycastResult> hits = new List<RaycastResult>();
        es.RaycastAll(ped, hits);
        string s = "[MenuBuy] Click at " + Input.mousePosition + " hits=" + hits.Count;
        for (int i = 0; i < hits.Count && i < 3; i++)
            s += " | #" + i + " " + PathOf(hits[i].gameObject.transform);
        Debug.Log(s);
    }

    static string PathOf(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }

    public void RefreshWallet()
    {
        money = SaveSystem.Coins;
        wallet.text = money.ToString();
    }

    public void StartGame()
    {
        SceneManager.LoadScene(1);
    }

    public void Quit()
    {
        Application.Quit();
    }

    public void SelectShip(string name)
    {
        SaveSystem.SelectShip(name);
    }

    public void BuyShip(string name)
    {
        bool ok = SaveSystem.TryBuyShip(name);
        if (debugLog) Debug.Log("[MenuBuy] BuyShip(" + name + ") -> " + (ok ? "ok" : "failed") + ", coins=" + SaveSystem.Coins);
        if (ok)
        {
            shipsPanel.Buy(name);
            RefreshWallet();
            if (upgradeShop != null) upgradeShop.RefreshAll(true);
        }
    }

    public void SelectSkill(string name)
    {
        SaveSystem.SelectSkill(name);
    }

    public void BuySkill(string name)
    {
        bool ok = SaveSystem.TryBuySkill(name);
        if (debugLog) Debug.Log("[MenuBuy] BuySkill(" + name + ") -> " + (ok ? "ok" : "failed") + ", coins=" + SaveSystem.Coins);
        if (ok)
        {
            propsPanel.Buy(name);
            RefreshWallet();
            if (upgradeShop != null) upgradeShop.RefreshAll(true);
        }
    }
}
