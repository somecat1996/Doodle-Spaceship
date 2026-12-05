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
        // 飞船预制体的根和子物体 Sprite 都是 Player 标签：按标签找可能拿到没有 PlayerController 的子物体
        GameObject p = TargetService.Player;
        player = p != null ? p.GetComponent<PlayerController>() : null;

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
        if (player == null)
        {
            GameObject p = TargetService.Player; // Start 时飞船可能还没生成
            player = p != null ? p.GetComponent<PlayerController>() : null;
        }
        if (available && player != null && player.playerSprite != null)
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
