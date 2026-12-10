using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 技能释放只看冷却（Available），不再花金币；技能的解锁价格在 SkillSave.price 里，只在菜单购买时使用
/// <summary>SkillManager 调用技能的接口。新技能一般继承 SkillBase，不必直接实现它。</summary>
interface SkillController
{
    /// <summary>释放技能（不可用时什么都不做）。</summary>
    public void Enable();
    /// <summary>开局按存档设置技能数值。</summary>
    public void Init(SkillSave settings);
    /// <summary>是否可以释放（不在冷却中）。</summary>
    public bool Available();
}

/// <summary>场景里配置的一个技能：名字（与存档 SkillSave.name 对应）和技能图标物体。</summary>
[System.Serializable]
public struct SkillPrefab
{
    public string name;
    public GameObject prefab;
}

/// <summary>
/// 战斗场景的技能管理：按名字启用本局技能（菜单里选的），右键时释放（只看冷却）。
/// 技能本身见 SkillBase 及其子类。
/// </summary>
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

    /// <summary>启用名为 name 的技能（显示图标，之后右键释放它）。</summary>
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

    /// <summary>按存档设置对应技能的数值（冷却、持续时间等）。</summary>
    public void InitSkill(SkillSave settings)
    {
        GameObject go;
        if (settings == null || !skillPrefabDict.TryGetValue(settings.name, out go) || go == null) return;
        go.GetComponent<SkillController>().Init(settings);
    }
}
