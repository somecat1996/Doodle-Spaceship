using System.Collections;
using System.Collections.Generic;
using System.Xml;
using UnityEngine;
using UnityEngine.UI;

public class SkillBait : MonoBehaviour, SkillController
{
    public Image coolingMask;

    public GameObject bait;

    float coolingTime;
    float coolingTimer;
    bool available;
    GameObject player;
    int health;
    int price;
    // Start is called before the first frame update
    void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player");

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
            GameObject newBait = Instantiate(bait, player.transform.position, player.transform.rotation);
            Vector3 currentSpeed = player.GetComponent<PlayerController>().CurrentSpeed();
            Vector3 targetSpeed;
            if (Random.Range(0, 2) == 0)
                targetSpeed = new Vector3(currentSpeed.y, -currentSpeed.x, 0);
            else
                targetSpeed = new Vector3(-currentSpeed.y, currentSpeed.x, 0);
            newBait.GetComponent<Bait>().Init(targetSpeed, health, coolingTime);

            available = false;
        }
    }

    public void Init(XmlElement settings)
    {
        coolingTime = float.Parse(((XmlNode)settings.SelectSingleNode("cooling")).InnerText);
        health = int.Parse(((XmlNode)settings.SelectSingleNode("health")).InnerText);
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
