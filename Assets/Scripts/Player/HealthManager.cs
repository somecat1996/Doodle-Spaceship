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
    // 声明时就创建：GameController.Start → Initiate 可能早于本组件的 Start（Start 之间的顺序不保证）
    readonly List<GameObject> healthPoints = new List<GameObject>();
    bool initiated;

    void OnEnable()
    {
        TargetService.RegisterHealthManager(this);
    }

    void OnDisable()
    {
        TargetService.UnregisterHealthManager(this);
    }

    private void Start()
    {
        gameController = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();
        if (!initiated) health = maxHealth; // Initiate 已经先跑过时不要覆盖
    }

    public void Initiate(int h = 5, int s = 0)
    {
        initiated = true;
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
                    GameObject p = TargetService.Player;
                    PlayerController pc = p != null ? p.GetComponent<PlayerController>() : null;
                    if (pc != null) pc.Die();
                    gameController.End();
                    return;
                }
            }
        }
    }

    /// <summary>
    /// 局内成长：生命上限 +add 并回复 heal 点生命。新生命格插在护盾格之前，之后重新排列所有格子。
    /// </summary>
    public void AddMaxHealth(int add, int heal)
    {
        if (healthPoints == null || health <= 0) return;
        for (int i = 0; i < add; i++)
        {
            GameObject tmp = Instantiate(healthPoint, Vector3.zero, Quaternion.Euler(0, 0, 0), transform);
            healthPoints.Insert(maxHealth, tmp);
            maxHealth++;
        }
        health = Mathf.Min(maxHealth, health + Mathf.Max(0, heal));
        for (int i = 0; i < healthPoints.Count; i++)
        {
            healthPoints[i].transform.localPosition = new Vector3(i * 50, 0, 0);
            if (i < maxHealth)
                healthPoints[i].GetComponent<Animator>().SetInteger("Status", i < health ? 1 : 0);
        }
    }

    /// <summary>局内飞船特性（Paper Plane）：生命上限 -remove（至少保留 1），当前生命不超过新上限。</summary>
    public void RemoveMaxHealth(int remove)
    {
        if (healthPoints == null || health <= 0 || remove <= 0) return;
        for (int i = 0; i < remove && maxHealth > 1; i++)
        {
            int idx = maxHealth - 1;
            Destroy(healthPoints[idx]);
            healthPoints.RemoveAt(idx);
            maxHealth--;
        }
        health = Mathf.Min(health, maxHealth);
        for (int i = 0; i < healthPoints.Count; i++)
        {
            healthPoints[i].transform.localPosition = new Vector3(i * 50, 0, 0);
            if (i < maxHealth)
                healthPoints[i].GetComponent<Animator>().SetInteger("Status", i < health ? 1 : 0);
        }
    }

    /// <summary>当前护盾层数（局内模组 Desk Cover 读取）。</summary>
    public int Shield { get { return shield; } }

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
