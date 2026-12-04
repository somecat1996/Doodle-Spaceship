using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Props : MonoBehaviour
{
    public ShipPrefab[] propPrefabs;
    public Button next;
    public Button previous;

    Dictionary<string, GameObject> propPrefabDict;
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
        if (propPrefabDict != null) return;
        propPrefabDict = new Dictionary<string, GameObject>();
        names = new List<string>();
        for (int i = 0; i < propPrefabs.Length; i++)
        {
            if (!propPrefabDict.ContainsKey(propPrefabs[i].name))
            {
                propPrefabDict.Add(propPrefabs[i].name, propPrefabs[i].prefab);
                names.Add(propPrefabs[i].name);
            }
        }
    }

    // Update is called once per frame
    void Update()
    {

    }

    public void InitProp(List<SkillSave> skills)
    {
        EnsureInit();
        foreach (SkillSave skill in skills)
        {
            GameObject go;
            if (!propPrefabDict.TryGetValue(skill.name, out go) || go == null) continue; // 菜单里没有对应 UI 的技能跳过
            go.SetActive(true);
            go.GetComponent<PropController>().Init(skill);
        }
    }

    public void SetActiveProp(string name)
    {
        EnsureInit();
        if (name.Length == 0)
            name = names[0];
        for (int i = 0; i < names.Count; i++)
        {
            if (name == names[i])
            {
                propPrefabDict[name].SetActive(true);
                index = i;
            }
            else
            {
                propPrefabDict[names[i]].SetActive(false);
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

    public void SetSelectedProp(string name)
    {
        EnsureInit();
        for (int i = 0; i < names.Count; i++)
        {
            if (name == names[i])
            {
                propPrefabDict[name].GetComponent<PropController>().Selected();
            }
            else
            {
                propPrefabDict[names[i]].GetComponent<PropController>().UnSelected();
            }
        }
    }

    public void ChangeIndex(int d)
    {
        EnsureInit();
        propPrefabDict[names[index]].SetActive(false);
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

        propPrefabDict[names[index]].SetActive(true);
    }

    public int GetPrice(string name)
    {
        EnsureInit();
        return propPrefabDict[name].GetComponent<PropController>().Price();
    }

    public void Buy(string name)
    {
        EnsureInit();
        propPrefabDict[name].GetComponent<PropController>().Buy();
    }
}
