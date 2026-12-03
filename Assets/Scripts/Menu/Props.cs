using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Xml;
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

    public void InitProp(XmlNode settings)
    {
        foreach (XmlNode setting in settings.ChildNodes)
        {
            Debug.Log(setting);
            propPrefabDict[setting.Name].SetActive(true);
            propPrefabDict[setting.Name].GetComponent<PropController>().Init(setting);
        }
    }

    public void SetActiveProp(string name)
    {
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
        return propPrefabDict[name].GetComponent<PropController>().Price();
    }

    public void Buy(string name)
    {
        propPrefabDict[name].GetComponent<PropController>().Buy();
    }
}
