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

    [Tooltip("释放技能的鼠标键：0 左 1 右 2 中（左键用于画线）")]
    public int skillMouseButton = 1;

    SkillController activeController;
    string activeName;

    /// <summary>放出技能（右键且技能可用）时触发，参数是技能名（新手引导用，T12）。</summary>
    public static event System.Action<string> SkillUsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { SkillUsed = null; }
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
        // 暂停时不放技能（选卡期间本组件会被 RunManager 禁用）
        if (activeController != null && Time.timeScale > 0f && Input.GetMouseButtonDown(skillMouseButton))
        {
            if (activeController.Available())
            {
                activeController.Enable();
                if (SkillUsed != null) SkillUsed(activeName);
            }
        }
    }

    public void ActiveSkill(string name)
    {
        GameObject go;
        if (!string.IsNullOrEmpty(name) && skillPrefabDict.TryGetValue(name, out go) && go != null)
        {
            activeController = skillPrefabDict[name].GetComponent<SkillController>();
            skillPrefabDict[name].SetActive(true);
            activeName = name;
        }
    }

    /// <summary>当前技能名（没有技能时为 null）。</summary>
    public string ActiveSkillName { get { return activeName; } }

    /// <summary>场景里是否配置了这个技能。</summary>
    public bool HasSkill(string name)
    {
        GameObject go;
        return !string.IsNullOrEmpty(name) && skillPrefabDict != null && skillPrefabDict.TryGetValue(name, out go) && go != null;
    }

    /// <summary>局内换技能（Tool 槽）：隐藏原技能的图标并启用新技能。名字无效时不变。</summary>
    public void SwitchSkill(string name)
    {
        if (!HasSkill(name) || name == activeName) return;
        GameObject old;
        if (!string.IsNullOrEmpty(activeName) && skillPrefabDict.TryGetValue(activeName, out old) && old != null)
            old.SetActive(false);
        ActiveSkill(name);
    }

    public void InitSkill(SkillSave settings)
    {
        GameObject go;
        if (settings == null || !skillPrefabDict.TryGetValue(settings.name, out go) || go == null) return;
        go.GetComponent<SkillController>().Init(settings);
    }
}
