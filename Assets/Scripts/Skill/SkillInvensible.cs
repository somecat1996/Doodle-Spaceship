using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SkillInvensible : MonoBehaviour, SkillController
{
    public Image coolingMask;

    float coolingTime;
    float coolingTimer;
    bool available;
    PlayerController player;
    int invensibleTime;
    // Start is called before the first frame update
    void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerController>();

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
            player.playerSprite.GetComponent<PlayerCollider>().SetInvensible(invensibleTime);
            available = false;
        }
    }

    public void Init(SkillSave settings)
    {
        coolingTime = settings.GetStat("cooling", coolingTime);
        invensibleTime = Mathf.RoundToInt(settings.GetStat("time", invensibleTime));
    }

    public bool Available()
    {
        return available;
    }
}
