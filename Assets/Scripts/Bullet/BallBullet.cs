using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BallBullet : BasicBullet
{
    public float rotateSpeed = 7;
    protected override void Move()
    {
        lifeTimer += Time.deltaTime;

        if (!reflected && lifeTimer <= life) // 墨线：反弹后不再追踪
        {
            if (GameObject.FindGameObjectWithTag("Bait"))
                direction = (GameObject.FindGameObjectWithTag("Bait").transform.position - transform.position).normalized;
            else
                direction = (player.transform.position - transform.position).normalized;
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
