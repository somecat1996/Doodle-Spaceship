using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PrismBullet : BasicBullet
{
    [HideInInspector] public float aimOffset = 0f; // 由散弹敌人在生成后设置（度）

    // Start is called before the first frame update
    protected void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        rigidbody2D = GetComponent<Rigidbody2D>();
        activate = false;
        lifeTimer = 0;
        if (GameObject.FindGameObjectWithTag("Bait"))
            currentSpeedVector = (GameObject.FindGameObjectWithTag("Bait").transform.position - transform.position).normalized;
        else
            currentSpeedVector = (player.transform.position - transform.position).normalized;
        // 散弹：在瞄准方向上偏转 aimOffset 度（默认 0，与原行为一致）
        if (aimOffset != 0f)
            currentSpeedVector = (Vector2)(Quaternion.Euler(0, 0, aimOffset) * currentSpeedVector);
        rigidbody2D.linearVelocity = currentSpeedVector * speed;
        Turning();
    }

    // Update is called once per frame
    protected virtual void Update()
    {
        CheckRange();
    }
}
