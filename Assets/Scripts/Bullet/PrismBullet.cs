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
        activate = false;
        lifeTimer = 0;
        Transform target = TargetService.GetAimTarget(transform.position);
        if (target != null)
            currentSpeedVector = (target.position - transform.position).normalized;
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
        CheckRange();
    }

    protected override void ResetPooledState()
    {
        base.ResetPooledState();
        aimOffset = 0f; // 由散弹敌人在出池后重新设置
    }
}
