using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>球形炮：蓄力动画结束时（动画事件 ShootBall）发射一颗子弹。</summary>
public class EnemyBallShooter : ChargeShooter
{
    /// <summary>动画事件：发射。</summary>
    public void ShootBall()
    {
        SpawnBullet();
    }
}
