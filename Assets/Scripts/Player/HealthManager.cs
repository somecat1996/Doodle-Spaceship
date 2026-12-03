using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HealthManager : MonoBehaviour
{
    public GameObject healthPoint;
    public int maxHealth = 5;

    int health;
    int shield = 0;
    GameController gameController;
    List<GameObject> healthPoints;

    private void Start()
    {
        gameController = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();
        health = maxHealth;
        healthPoints = new List<GameObject>();
    }

    public void Initiate(int h = 5, int s = 0)
    {
        maxHealth = h;
        health = h;
        shield = s;
        for (int i = 0; i < health; i++)
        {
            GameObject tmp = Instantiate(healthPoint, Vector3.zero, Quaternion.Euler(0, 0, 0), transform);
            tmp.transform.localPosition = new Vector3(i * 50, 0, 0);
            tmp.GetComponent<Animator>().SetInteger("Status", 1);
            healthPoints.Add(tmp);
        }
        for (int i = 0; i < shield; i++)
        {
            GameObject tmp = Instantiate(healthPoint, Vector3.zero, Quaternion.Euler(0, 0, 0), transform);
            tmp.transform.localPosition = new Vector3((i + health) * 50, 0, 0);
            tmp.GetComponent<Animator>().SetInteger("Status", 2);
            healthPoints.Add(tmp);
        }
    }

    public void Damage(int d = 1)
    {
        for (int i = 0; i < d; i++)
        {
            if (shield > 0)
            {
                shield--;
                Destroy(healthPoints[maxHealth + shield]);
                healthPoints.RemoveAt(maxHealth + shield);
            }
            else
            {
                health--;
                healthPoints[health].GetComponent<Animator>().SetInteger("Status", 0);
                if (health <= 0)
                {
                    GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerController>().Die();
                    gameController.End();
                    return;
                }
            }
        }
    }

    public void AddShield(int s = 1)
    {
        for (int i = 0; i < s; i++)
        {
            GameObject tmp = Instantiate(healthPoint, Vector3.zero, Quaternion.Euler(0, 0, 0), transform);
            tmp.transform.localPosition = new Vector3((shield + maxHealth) * 50, 0, 0);
            tmp.GetComponent<Animator>().SetInteger("Status", 2);
            healthPoints.Add(tmp);
            shield++;
        }
    }
}
