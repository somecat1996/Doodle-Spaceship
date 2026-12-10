using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 主菜单的飞船选择面板：按名字管理每艘飞船的属性卡（AttributeController），左右翻页、选中、购买。
/// shipPrefabs 里的 name 要和存档里的飞船名（ShipSave.name，例如 "Rocket"）一致。
/// </summary>
public class Ships : MonoBehaviour
{
    public ShipPrefab[] shipPrefabs;
    public Button next;
    public Button previous;

    Dictionary<string, GameObject> shipPrefabDict;
    List<string> names;
    int index;
    // Start is called before the first frame update
    void Awake()
    {
        EnsureInit();
    }

    // 字典按需建立：面板在场景里是未激活时 Awake 不会执行，MenuController 先调用 Init 也不会空引用
    void EnsureInit()
    {
        if (shipPrefabDict != null) return;
        shipPrefabDict = new Dictionary<string, GameObject>();
        names = new List<string>();
        for (int i = 0; i < shipPrefabs.Length; i++)
        {
            if (!shipPrefabDict.ContainsKey(shipPrefabs[i].name))
            {
                shipPrefabDict.Add(shipPrefabs[i].name, shipPrefabs[i].prefab);
                names.Add(shipPrefabs[i].name);
            }
        }
    }

    // Update is called once per frame
    void Update()
    {

    }

    public void InitShip(List<ShipSave> ships)
    {
        EnsureInit();
        foreach (ShipSave ship in ships)
        {
            GameObject go;
            if (!shipPrefabDict.TryGetValue(ship.name, out go) || go == null) continue; // 菜单里没有对应 UI 的飞船跳过
            go.SetActive(true);
            go.GetComponent<AttributeController>().Init(ship);
        }
    }

    public void SetActiveShip(string name)
    {
        EnsureInit();
        for (int i = 0; i < names.Count; i++)
        {
            if (name == names[i])
            {
                shipPrefabDict[name].SetActive(true);
                index = i;
            }
            else
            {
                shipPrefabDict[names[i]].SetActive(false);
            }
        }
        if (index == 0)
        {
            previous.interactable = false;
        }
        else
        {
            previous.interactable = true;
        }

        if (index == names.Count - 1)
        {
            next.interactable = false;
        }
        else
        {
            next.interactable = true;
        }
    }

    public void SetSelectedShip(string name)
    {
        EnsureInit();
        for (int i = 0; i < names.Count; i++)
        {
            if (name == names[i])
            {
                shipPrefabDict[name].GetComponent<AttributeController>().Selected();
            }
            else
            {
                shipPrefabDict[names[i]].GetComponent<AttributeController>().UnSelected();
            }
        }
    }

    public void ChangeIndex(int d)
    {
        EnsureInit();
        shipPrefabDict[names[index]].SetActive(false);
        index += d;
        if (index == 0)
        {
            previous.interactable = false;
        }
        else
        {
            previous.interactable = true;
        }

        if (index == names.Count - 1)
        {
            next.interactable = false;
        }
        else
        {
            next.interactable = true;
        }

        shipPrefabDict[names[index]].SetActive(true);
    }

    public int GetPrice(string name)
    {
        EnsureInit();
        return shipPrefabDict[name].GetComponent<AttributeController>().Price();
    }

    public void Buy(string name)
    {
        EnsureInit();
        shipPrefabDict[name].GetComponent<AttributeController>().Buy();
    }
}
