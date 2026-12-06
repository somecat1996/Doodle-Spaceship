using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SensorCollider : MonoBehaviour
{
    public GameObject entity;
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            // 策反中的狗不被玩家触发（它自己在 EnemyDog.Update 里找原阵营敌人冲刺）；感应器保留，恢复原阵营后照常生效
            BasicEnemy be = entity != null ? entity.GetComponent<BasicEnemy>() : null;
            if (be != null && be.IsAlly) return;
            entity.GetComponent<Sensor>().Activate(collision.transform.position);
            gameObject.SetActive(false);
        }
    }
}
