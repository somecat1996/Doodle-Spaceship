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

    int money;
    ShipUpgradeShop upgradeShop;
    private void Start()
    {
        LoadSave();
    }

    // 存档统一由 SaveSystem 读写（persistentDataPath/save.json）；菜单的购买、选择会立即写盘，战斗场景读的是同一份数据
    void LoadSave()
    {
        SaveData data = SaveSystem.Data;
        // [临时诊断] 面板激活状态和存档内容
        Debug.Log("[MenuBuy] LoadSave: coins=" + data.coins
            + " shipsPanel=" + (shipsPanel != null ? ("activeSelf=" + shipsPanel.gameObject.activeSelf + " activeInHierarchy=" + shipsPanel.gameObject.activeInHierarchy) : "null")
            + " propsPanel=" + (propsPanel != null ? ("activeSelf=" + propsPanel.gameObject.activeSelf + " activeInHierarchy=" + propsPanel.gameObject.activeInHierarchy) : "null")
            + " save=" + SaveSystem.SavePath);
        foreach (ShipSave s in data.ships) Debug.Log("[MenuBuy]   ship " + s.name + " price=" + s.price + " unlocked=" + s.unlocked);
        foreach (SkillSave s in data.skills) Debug.Log("[MenuBuy]   skill " + s.name + " price=" + s.price + " unlocked=" + s.unlocked);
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
        Debug.Log("[MenuBuy] LoadSave finished");
    }

    // [临时诊断] 左键按下时打印 UI 射线命中的前几个对象，确认购买按钮有没有被挡住
    void Update()
    {
        if (!Input.GetMouseButtonDown(0)) return;
        EventSystem es = EventSystem.current;
        if (es == null) { Debug.Log("[MenuBuy] Click: no EventSystem"); return; }
        PointerEventData ped = new PointerEventData(es) { position = Input.mousePosition };
        List<RaycastResult> hits = new List<RaycastResult>();
        es.RaycastAll(ped, hits);
        string s = "[MenuBuy] Click at " + Input.mousePosition + " hits=" + hits.Count;
        for (int i = 0; i < hits.Count && i < 4; i++)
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
        Debug.Log("[MenuBuy] BuyShip(" + name + ") clicked, coins=" + SaveSystem.Coins);
        if (SaveSystem.TryBuyShip(name))
        {
            Debug.Log("[MenuBuy] BuyShip(" + name + ") ok, coins now=" + SaveSystem.Coins);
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
        Debug.Log("[MenuBuy] BuySkill(" + name + ") clicked, coins=" + SaveSystem.Coins);
        if (SaveSystem.TryBuySkill(name))
        {
            Debug.Log("[MenuBuy] BuySkill(" + name + ") ok, coins now=" + SaveSystem.Coins);
            propsPanel.Buy(name);
            RefreshWallet();
            if (upgradeShop != null) upgradeShop.RefreshAll(true);
        }
    }
}
