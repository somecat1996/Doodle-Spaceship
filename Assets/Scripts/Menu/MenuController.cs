using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuController : MonoBehaviour
{
    public Text wallet;
    public Ships shipsPanel;
    public Props propsPanel;

    int money;
    private void Start()
    {
        LoadSave();
    }

    // 存档统一由 SaveSystem 读写（persistentDataPath/save.json）；菜单的购买、选择会立即写盘，战斗场景读的是同一份数据
    void LoadSave()
    {
        SaveData data = SaveSystem.Data;
        shipsPanel.InitShip(data.ships);
        propsPanel.InitProp(data.skills);

        shipsPanel.SetActiveShip(data.activeShip);
        shipsPanel.SetSelectedShip(data.activeShip);
        propsPanel.SetActiveProp(data.activeSkill);
        propsPanel.SetSelectedProp(data.activeSkill);
        RefreshWallet();
    }

    void RefreshWallet()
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
        if (SaveSystem.TryBuyShip(name))
        {
            shipsPanel.Buy(name);
            RefreshWallet();
        }
    }

    public void SelectSkill(string name)
    {
        SaveSystem.SelectSkill(name);
    }

    public void BuySkill(string name)
    {
        if (SaveSystem.TryBuySkill(name))
        {
            propsPanel.Buy(name);
            RefreshWallet();
        }
    }
}
