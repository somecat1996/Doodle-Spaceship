using System.Collections;
using System.Collections.Generic;
using System.Xml;
using UnityEngine;
using UnityEngine.UI;

public class SkillShield : MonoBehaviour, SkillController
{
    public Image coolingMask;

    float coolingTime;
    float coolingTimer;
    bool available;
    HealthManager health;
    int shieldNum;
    int price;
    // Start is called before the first frame update
    void Start()
    {
        health = GameObject.FindGameObjectWithTag("HealthManager").GetComponent<HealthManager>();

        coolingTimer = 0;
        available = true;
    }

    // Update is called once per frame
    void Update()
    {
        if (!available)
        {
            coolingTimer += Time.deltaTime;

            coolingMask.fillAmount = 1 - coolingTimer / coolingTime;

            if (coolingTimer >= coolingTime)
            {
                coolingTimer = 0;
                available = true;
            }
        }
    }

    public void Enable()
    {
        if (available)
        {
            health.AddShield(shieldNum);
            available = false;
        }
    }

    public void Init(XmlElement settings)
    {
        coolingTime = float.Parse(((XmlNode)settings.SelectSingleNode("cooling")).InnerText);
        shieldNum = int.Parse(((XmlNode)settings.SelectSingleNode("number")).InnerText);
        price = int.Parse(((XmlNode)settings.SelectSingleNode("price")).InnerText);
    }

    public int Price()
    {
        return price;
    }

    public bool Available()
    {
        return available;
    }
}
