using System.Collections;
using System.Collections.Generic;
using System.Xml;
using UnityEngine;

interface SkillController
{
    public void Enable();
    public void Init(XmlElement settings);
    public int Price();
    public bool Available();
}

[System.Serializable]
public struct SkillPrefab
{
    public string name;
    public GameObject prefab;
}

public class SkillManager : MonoBehaviour
{
    public SkillPrefab[] skillList;

    SkillController activeController;
    Dictionary<string, GameObject> skillPrefabDict;
    GameController gameController;
    // Start is called before the first frame update
    void Awake()
    {
        gameController = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();
        skillPrefabDict = new Dictionary<string, GameObject>();
        for (int i = 0; i < skillList.Length; i++)
        {
            if (!skillPrefabDict.ContainsKey(skillList[i].name))
            {
                skillPrefabDict.Add(skillList[i].name, skillList[i].prefab);
            }
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (activeController != null && Input.GetKeyDown(KeyCode.Mouse0))
        {
            if (activeController.Available() && gameController.UseSkill(activeController.Price()))
                activeController.Enable();
        }
    }

    public void ActiveSkill(string name)
    {
        if (name.Length > 0)
        {
            activeController = skillPrefabDict[name].GetComponent<SkillController>();
            skillPrefabDict[name].SetActive(true);
        }
    }

    public void InitSkill(XmlElement settings)
    {
        skillPrefabDict[settings.GetAttribute("name")].GetComponent<SkillController>().Init(settings);
    }
}
