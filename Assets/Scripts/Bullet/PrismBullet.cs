using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PrismBullet : BasicBullet
{
    [HideInInspector] public float aimOffset = 0f; // 由散弹敌人在生成后设置（度）

    // 原 Start 的逻辑：生成时瞄准一次（诱饵优先），之后直线飞行。池复用时在第一次 Update 里执行
    protected override void InitBullet()
    {
        needsInit = false;
        CaptureBaseStats();
        player = TargetService.Player;
        rigidbody2D = GetComponent<Rigidbody2D>();
        // 新建实例在 Start 之前就被 Redirect 过（图钉怪爆开、分裂复制体）：保持那个方向和激活状态，不再瞄玩家
        if (reflected) return;
        lifeTimer = 0;
        if (ApplyLaunch()) return; // T13：编队弹幕，固定方向
        activate = false;
        if (ally)
        {
            // 策反子弹：瞄准最近的原阵营敌人
            currentSpeedVector = AllyAimDirection();
        }
        else
        {
            Transform target = TargetService.GetAimTarget(transform.position, AimSeed); // 有分身时按种子在玩家和分身之间二选一
            if (target != null)
                currentSpeedVector = (target.position - transform.position).normalized;
        }
        // 散弹：在瞄准方向上偏转 aimOffset 度（默认 0，与原行为一致）
        if (aimOffset != 0f)
            currentSpeedVector = (Vector2)(Quaternion.Euler(0, 0, aimOffset) * currentSpeedVector);
        rigidbody2D.linearVelocity = currentSpeedVector * speed;
        Turning();
    }

    // Update is called once per frame
    protected override void Update()
    {
        EnsureInit();
        if (ally && allyHoming && !reflected && !LaunchedStraight)
        {
            // Red Ink：策反的三棱弹也追踪敌人
            AllySteer();
            rigidbody2D.linearVelocity = currentSpeedVector * speed;
        }
        CheckRange();
    }

    protected override void ResetPooledState()
    {
        base.ResetPooledState();
        aimOffset = 0f; // 由散弹敌人在出池后重新设置
    }
}
