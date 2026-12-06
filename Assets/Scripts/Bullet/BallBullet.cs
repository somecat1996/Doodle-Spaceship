using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BallBullet : BasicBullet
{
    public float rotateSpeed = 7;
    protected override void Move()
    {
        lifeTimer += Time.deltaTime;

        if (ally)
        {
            AllySteer(); // 策反子弹：不追玩家/诱饵（Red Ink 时追敌人）
        }
        else if (!reflected && !LaunchedStraight && lifeTimer <= life) // 墨线：反弹后不再追踪；固定方向发射（LaunchStraight）的不追踪
        {
            // 有诱饵时追最近的诱饵，否则追玩家；都没有时保持原方向
            Transform target = TargetService.GetAimTarget(transform.position, AimSeed); // 有分身时按种子在玩家和分身之间二选一
            if (target != null)
                direction = (target.position - transform.position).normalized;
            targetSpeedVector = direction.normalized;

            //Change Speed Dircetion
            if ((targetSpeedVector - currentSpeedVector).magnitude < acceleration / speed * Time.deltaTime)
            {
                currentSpeedVector = targetSpeedVector;
            }
            else
            {
                currentSpeedVector += (targetSpeedVector - currentSpeedVector).normalized * acceleration / speed * Time.deltaTime;
            }
        }
        else
        {
            currentSpeedVector = currentSpeedVector.normalized;
        }

        rigidbody2D.linearVelocity = currentSpeedVector * speed;

        transform.rotation = Quaternion.Euler(0, 0, rotateSpeed * lifeTimer * 360);

        CheckRange();
    }


}
