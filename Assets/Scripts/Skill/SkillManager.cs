using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 技能释放只看冷却（Available），不再花金币；技能的解锁价格在 SkillSave.price 里，只在菜单购买时使用
interface SkillController
{
    public void Enable();
    public void Init(SkillSave settings);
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
    // Start is called before the first frame update
    void Awake()
    {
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
            if (activeController.Available())
                activeController.Enable();
        }
    }

    public void ActiveSkill(string name)
    {
        GameObject go;
        if (!string.IsNullOrEmpty(name) && skillPrefabDict.TryGetValue(name, out go) && go != null)
        {
            activeController = skillPrefabDict[name].GetComponent<SkillController>();
            skillPrefabDict[name].SetActive(true);
        }
    }

    public void InitSkill(SkillSave settings)
    {
        GameObject go;
        if (settings == null || !skillPrefabDict.TryGetValue(settings.name, out go) || go == null) return;
        go.GetComponent<SkillController>().Init(settings);
    }
}
