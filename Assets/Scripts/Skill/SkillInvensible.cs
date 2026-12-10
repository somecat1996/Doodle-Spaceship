using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 无敌技能：飞船在一段时间内不受伤害（PlayerCollider.SetInvensible）。持续时间来自存档 "time"。
/// </summary>
public class SkillInvensible : SkillBase
{
    PlayerController player;
    int invensibleTime;

    protected override void Start()
    {
        // 飞船预制体的根和子物体 Sprite 都是 Player 标签：按标签找可能拿到没有 PlayerController 的子物体
        GameObject p = TargetService.Player;
        player = p != null ? p.GetComponent<PlayerController>() : null;
        base.Start();
    }

    protected override bool TryActivate()
    {
        if (player == null)
        {
            GameObject p = TargetService.Player; // Start 时飞船可能还没生成
            player = p != null ? p.GetComponent<PlayerController>() : null;
        }
        if (player == null || player.playerSprite == null) return false;

        player.playerSprite.GetComponent<PlayerCollider>().SetInvensible(invensibleTime);
        return true;
    }

    protected override void InitStats(SkillSave settings)
    {
        invensibleTime = Mathf.RoundToInt(settings.GetStat("time", invensibleTime));
    }
}
