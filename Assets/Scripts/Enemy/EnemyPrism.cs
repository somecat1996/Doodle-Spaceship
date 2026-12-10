using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 三棱镜：蓄力动画结束时（动画事件 ShootPrism）发射一颗直线子弹。
/// 散弹 / 激光 / 橡皮 / 墨盾敌人都复用它的预制体和蓄力动画，覆写 ShootPrism 改变开火方式。
/// </summary>
public class EnemyPrism : ChargeShooter
{
    /// <summary>动画事件：开火（扩展点）。散弹、激光敌人在这里各自开火。</summary>
    public virtual void ShootPrism()
    {
        SpawnBullet();
    }
}
