using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SensorCollider : MonoBehaviour
{
    public GameObject entity;
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.tag == "Player")
        {
            entity.GetComponent<Sensor>().Activate(collision.transform.position);
            gameObject.SetActive(false);
        }
    }
}
