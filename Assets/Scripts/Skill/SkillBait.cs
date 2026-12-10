using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 诱饵技能：在飞船位置放出一个诱饵（Bait），沿飞船移动方向的垂直方向飞出并绕圈。
/// 敌人、子弹优先瞄准诱饵（TargetService.NearestBait）。诱饵血量来自存档 "health"，存在时间 = 冷却时间。
/// </summary>
public class SkillBait : SkillBase
{
    [Tooltip("诱饵预制体（带 Bait 组件）")]
    public GameObject bait;

    GameObject player;
    int health;

    protected override void Start()
    {
        player = TargetService.Player; // 飞船预制体的根和子物体 Sprite 都是 Player 标签：按标签找可能拿到子物体
        base.Start();
    }

    protected override bool TryActivate()
    {
        if (player == null) player = TargetService.Player; // Start 时飞船可能还没生成
        if (player == null) return false;

        GameObject newBait = Instantiate(bait, player.transform.position, player.transform.rotation);
        PlayerController pc = player.GetComponent<PlayerController>();
        Vector3 currentSpeed = pc != null ? pc.CurrentSpeed() : Vector3.zero;
        // 随机朝飞船速度的左侧或右侧飞出
        Vector3 targetSpeed;
        if (Random.Range(0, 2) == 0)
            targetSpeed = new Vector3(currentSpeed.y, -currentSpeed.x, 0);
        else
            targetSpeed = new Vector3(-currentSpeed.y, currentSpeed.x, 0);
        newBait.GetComponent<Bait>().Init(targetSpeed, health, coolingTime);
        return true;
    }

    protected override void InitStats(SkillSave settings)
    {
        health = Mathf.RoundToInt(settings.GetStat("health", health));
    }
}
