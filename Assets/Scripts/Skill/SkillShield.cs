using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 护盾技能：给飞船加若干层护盾（HealthManager.AddShield）。层数来自存档 "number"。
/// </summary>
public class SkillShield : SkillBase
{
    HealthManager health;
    int shieldNum;

    protected override void Start()
    {
        health = GameObject.FindGameObjectWithTag("HealthManager").GetComponent<HealthManager>();
        base.Start();
    }

    protected override bool TryActivate()
    {
        health.AddShield(shieldNum);
        return true;
    }

    protected override void InitStats(SkillSave settings)
    {
        shieldNum = Mathf.RoundToInt(settings.GetStat("number", shieldNum));
    }
}
